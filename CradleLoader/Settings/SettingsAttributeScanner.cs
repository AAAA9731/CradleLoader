using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace CradleLoader.Settings
{
    /// <summary>
    /// 扫描已加载模组里标了 <see cref="CLSettingGroupAttribute"/> 的类，把 <see cref="CLSettingAttribute"/> 字段注册成设置项。
    /// 作用域是已加载插件（<see cref="Infra.TypesAPI.InPluginsWith{TAttr}"/>，含 CradleLoader 自己），避免遍历整个 AppDomain。
    /// </summary>
    internal static class SettingsAttributeScanner
    {
        /// <summary>由 <c>Plugin.Start</c> 在各模块初始化之后调用（所有插件都已 Awake）。</summary>
        internal static void ScanAll()
        {
            int typeCount = 0;
            foreach ((Type type, CLSettingGroupAttribute groupAttr)
                     in CLAPI.Types.InPluginsWith<CLSettingGroupAttribute>())
            {
                if (ScanType(type, groupAttr))
                {
                    typeCount++;
                }
            }

            // 分区数与类数不一定相等：一个模组的设置项可分散在多个类中。
            if (typeCount > 0)
            {
                Plugin.Logger.LogMessage(
                    $"[CradleLoader.Settings] Registered {CLAPI.Settings.Groups.Count} setting groups from {typeCount} classes.");
            }
        }

        /// <summary>返回是否真的注册了至少一个设置项。</summary>
        static bool ScanType(Type type, CLSettingGroupAttribute groupAttr)
        {
            // 按 Order 再按声明顺序排（MetadataToken 同类型内单调递增，代理声明顺序）。
            List<(FieldInfo Field, CLSettingAttribute Attr)> fields =
                type.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)
                    .Select(f => (Field: f, Attr: (CLSettingAttribute)Attribute.GetCustomAttribute(
                        f, typeof(CLSettingAttribute))))
                    .Where(x => x.Attr != null)
                    .OrderBy(x => x.Attr.Order)
                    .ThenBy(x => x.Field.MetadataToken)
                    .ToList();

            if (fields.Count == 0)
            {
                Plugin.Logger.LogWarning(
                    $"[CradleLoader.Settings] {type.FullName} is marked CLSettingGroup but has no CLSetting fields.");
                return false;
            }

            // 字段在 populate 里加进分组；Declare 随后登记分组并立刻把配置文件里存的值灌进字段。
            int AddFields(SettingGroup group)
            {
                int added = 0;
                foreach ((FieldInfo field, CLSettingAttribute attr) in fields)
                {
                    if (field.IsInitOnly || field.IsLiteral)
                    {
                        Plugin.Logger.LogWarning(
                            $"[CradleLoader.Settings] {type.FullName}.{field.Name} is readonly/const and cannot be written back; skipped.");
                        continue;
                    }

                    SettingDefinition setting;
                    try
                    {
                        setting = AddField(group, field, attr);
                    }
                    catch (Exception e)
                    {
                        Errors.ErrorLog.ReportContent(OwnerOf(type), $"[CradleLoader.Settings] Failed to register {type.FullName}.{field.Name}; skipped: {e.Message}");
                        continue;
                    }

                    if (setting == null)
                    {
                        continue;
                    }

                    // 字段就是值本身，设置项的读写都直接落在字段上。须在 Declare 绑定存储前挂好：绑定时会立刻把配置文件里存的值灌进字段。
                    Type fieldType = field.FieldType;
                    setting.ReadField = fieldType == typeof(double)
                        ? () => Convert.ToSingle(field.GetValue(null))
                        : () => field.GetValue(null);
                    setting.WriteField = v => field.SetValue(null, ConvertTo(v, fieldType));

                    if (!string.IsNullOrEmpty(attr.OnChanged))
                    {
                        Action<object> handler = ResolveChangeHandler(type, attr.OnChanged, fieldType);
                        if (handler != null)
                        {
                            setting.Changed += handler;
                        }
                    }

                    added++;
                }

                return added;
            }

            int count;
            try
            {
                count = CLAPI.Settings.Declare(groupAttr.ModId, groupAttr.DisplayName, groupAttr.Order, type.Assembly, AddFields);
            }
            catch (Exception e)
            {
                Errors.ErrorLog.ReportContent(OwnerOf(type), $"[CradleLoader.Settings] The section declaration on {type.FullName} is invalid; the whole group is skipped: {e.Message}");
                return false;
            }

            if (count == 0)
            {
                return false;
            }

            // 此时该组的值已全部落进字段，可安全应用到运行状态。
            if (!string.IsNullOrEmpty(groupAttr.OnLoaded))
            {
                InvokeLoaded(type, groupAttr.OnLoaded);
            }

            return true;
        }

        /// <summary>
        /// 解析 <see cref="CLSettingAttribute.OnChanged"/>：优先 <c>static void M(T value)</c>，否则 <c>static void M()</c>；找不到只记错误不抛，避免拖垮其它模组注册。
        /// 委托在这里一次建好，之后每次改值只调委托，不再走反射 Invoke。
        /// </summary>
        static Action<object> ResolveChangeHandler(Type owner, string methodName, Type valueType)
        {
            MethodInfo noArg = null;
            MethodInfo oneArg = null;

            foreach (MethodInfo m in owner.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic))
            {
                // 委托类型是 Action，只认 void 返回值，与报错信息里的签名一致。
                if (m.Name != methodName || m.ReturnType != typeof(void))
                {
                    continue;
                }

                ParameterInfo[] ps = m.GetParameters();
                if (ps.Length == 0)
                {
                    noArg ??= m;
                }
                else if (ps.Length == 1 && ps[0].ParameterType.IsAssignableFrom(valueType))
                {
                    oneArg ??= m;
                }
            }

            if (oneArg != null)
            {
                Type paramType = oneArg.GetParameters()[0].ParameterType;
                // 事件带的是存储类型（如 double 字段实际存 float），需按形参类型转一次。
                Action<object> bound = (Action<object>)typeof(SettingsAttributeScanner)
                    .GetMethod(nameof(BindOneArg), BindingFlags.Static | BindingFlags.NonPublic)
                    .MakeGenericMethod(paramType)
                    .Invoke(null, [oneArg]);
                return v => Invoke(oneArg, () => bound(v));
            }

            if (noArg != null)
            {
                Action call = (Action)Delegate.CreateDelegate(typeof(Action), noArg);
                return _ => Invoke(noArg, call);
            }

            Errors.ErrorLog.ReportContent(OwnerOf(owner),
                $"[CradleLoader.Settings] Could not find the static method {methodName} named by OnChanged in {owner.FullName}. " +
                "The signature must be static void M() or static void M(T value). The change callback for this entry will not take effect.");
            return null;
        }

        /// <summary>报错用的模组名：程序集属于已加载插件时取模组名，否则用程序集名。</summary>
        static string OwnerOf(Type type) => Loader.ModulesAPI.ModNameOf(type.Assembly) ?? type.Assembly.GetName().Name;

        static void InvokeLoaded(Type owner, string methodName)
        {
            MethodInfo m = owner.GetMethod(
                methodName, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic,
                binder: null, types: Type.EmptyTypes, modifiers: null);

            if (m == null)
            {
                Errors.ErrorLog.ReportContent(OwnerOf(owner),
                    $"[CradleLoader.Settings] Could not find the static method {methodName}() named by OnLoaded in {owner.FullName}.");
                return;
            }

            Invoke(m, () => m.Invoke(null, null));
        }

        /// <summary>把单参回调绑成 <c>Action&lt;object&gt;</c>：形参类型在解析时定下（由 <see cref="ResolveChangeHandler"/> 经 MakeGenericMethod 调用一次），之后每次只做值转换。</summary>
        static Action<object> BindOneArg<TParam>(MethodInfo m)
        {
            var typed = (Action<TParam>)Delegate.CreateDelegate(typeof(Action<TParam>), m);
            return v => typed((TParam)ConvertTo(v, typeof(TParam)));
        }

        /// <summary>调模组的回调并兜住异常。反射调用会把异常包成 TargetInvocationException，这里拆开再报，以保留有效堆栈。</summary>
        static void Invoke(MethodInfo method, Action call)
        {
            try
            {
                call();
            }
            catch (Exception e)
            {
                Exception inner = e is TargetInvocationException { InnerException: not null } wrapped ? wrapped.InnerException : e;
                CLAPI.Errors.Report(inner, $"calling the setting callback {method.DeclaringType?.FullName}.{method.Name} (exception ignored)");
            }
        }

        /// <summary>
        /// 按字段类型构造设置项并挂进分组；字段类型不受支持时记警告并返回 null。
        /// 取值范围与默认值的裁剪也在这里完成。
        /// </summary>
        static SettingDefinition AddField(SettingGroup group, FieldInfo field, CLSettingAttribute attr)
        {
            string id = string.IsNullOrEmpty(attr.Id) ? field.Name : attr.Id;
            string label = string.IsNullOrEmpty(attr.Label) ? field.Name : attr.Label;
            object current = field.GetValue(null);
            Type t = field.FieldType;

            if (t == typeof(bool))
            {
                var toggle = new ToggleSetting(id, label, (bool)current);
                if (attr.Choices is { Length: 2 })
                {
                    toggle.StateLabels = attr.Choices;
                }

                return Add(group, toggle, attr);
            }

            if (t.IsEnum)
            {
                return Add(group, NewEnum(group, t, id, label, current, attr.Choices), attr);
            }

            if (t == typeof(int))
            {
                if (attr.Choices is { Length: > 0 })
                {
                    int index = Math.Min(Math.Max((int)current, 0), attr.Choices.Length - 1);
                    return Add(group, new ChoiceSetting(id, label, attr.Choices, index), attr);
                }

                int min = (int)attr.Min;
                int max = double.IsNaN(attr.Max) ? 100 : (int)attr.Max;
                int step = double.IsNaN(attr.Step) ? 1 : (int)attr.Step;
                int def = Math.Min(Math.Max((int)current, min), max);
                return Add(group, new IntSetting(id, label, def)
                {
                    Min = min,
                    Max = max,
                    Step = step <= 0 ? 1 : step,
                }, attr);
            }

            if (t == typeof(float) || t == typeof(double))
            {
                float min = (float)attr.Min;
                float max = double.IsNaN(attr.Max) ? 1f : (float)attr.Max;
                float step = double.IsNaN(attr.Step) ? 0.1f : (float)attr.Step;
                float def = Math.Min(Math.Max(Convert.ToSingle(current), min), max);
                return Add(group, new SliderSetting(id, label, def)
                {
                    Min = min,
                    Max = max,
                    Step = step <= 0f ? 0.1f : step,
                }, attr);
            }

            if (t == typeof(string))
            {
                // 文本行的 DsnDataInput 无 fnHover 字段，说明框弹不出来，须警告避免作者以为 Description 丢了。
                if (!string.IsNullOrEmpty(attr.Description))
                {
                    Plugin.Logger.LogWarning(
                        $"[CradleLoader.Settings] {field.DeclaringType?.FullName}.{field.Name} is a text entry, and " +
                        "the game's input-box control does not support hover descriptions, so Description will not be shown.");
                }

                return Add(group, new TextSetting(id, label, (string)current) { MaxLength = attr.MaxLength }, attr);
            }

            Plugin.Logger.LogWarning(
                $"[CradleLoader.Settings] The type {t.Name} of {field.DeclaringType?.FullName}.{field.Name} is not supported; skipped. " +
                "Supported types: bool / int / float / double / string / enum.");
            return null;
        }

        /// <summary>写入说明与配置注释并挂进分组。</summary>
        static T Add<T>(SettingGroup group, T setting, CLSettingAttribute attr) where T : SettingDefinition
        {
            setting.Description = attr.Description;
            setting.Comment = string.IsNullOrEmpty(attr.Comment) ? null : attr.Comment;
            group.Add(setting);
            return setting;
        }

        /// <summary>
        /// 构造 <c>EnumSetting&lt;TEnum&gt;</c>。扫描器只拿到 <see cref="Type"/>，没有编译期的类型实参，故用 <see cref="Activator"/> 按运行时类型建。
        /// 选项文案与枚举成员数不一致时回退到枚举名。
        /// </summary>
        static SettingDefinition NewEnum(SettingGroup group, Type enumType, string id, string label, object current, string[] choices)
        {
            int memberCount = Enum.GetValues(enumType).Length;

            // 空枚举会让 meter 拿到 mx = -1 画坏，提前拦下。
            if (memberCount == 0)
            {
                throw new ArgumentException($"The enum {enumType.Name} of setting {id} has no members");
            }

            if (choices != null && choices.Length != memberCount)
            {
                Plugin.Logger.LogWarning(
                    $"[CradleLoader.Settings] The Choices length ({choices.Length}) of {group.ModId}.{id} does not match the enum member count" +
                    $" ({memberCount}); falling back to enum names.");
                choices = null;
            }

            return (SettingDefinition)Activator.CreateInstance(
                typeof(EnumSetting<>).MakeGenericType(enumType),
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, [id, label, current, choices], null);
        }

        /// <summary>只有 <c>double</c> 需要转换（走 float 滑条，存值窄一档）；其余类型原样回写。</summary>
        static object ConvertTo(object value, Type target)
        {
            if (value == null || target.IsInstanceOfType(value))
            {
                return value;
            }

            return target == typeof(double) ? Convert.ChangeType(value, target) : value;
        }

    }
}
