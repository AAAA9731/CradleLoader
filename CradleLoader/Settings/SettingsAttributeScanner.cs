using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace CradleLoader.Settings
{
    /// <summary>
    /// 扫描已加载模组里标了 <see cref="CLSettingGroupAttribute"/> 的类，把 <see cref="CLSettingAttribute"/> 字段注册成设置项。
    /// 作用域是插件加 CradleLoader 组件（<see cref="Infra.TypesAPI.InModulesWith{TAttr}"/>），避免遍历整个 AppDomain；
    /// 组件必须包含在内——它们不带 <c>BepInPlugin</c>，只看插件程序集会让 CradleLoader 自己的模块一个设置项都注册不上。
    /// </summary>
    internal static class SettingsAttributeScanner
    {
        static bool scanned;

        /// <summary>由 <c>Plugin.Start</c> 在全部组件 Start 之后调用一次（此时所有插件已 Awake，各组件的文案 resolver 也已注册）。</summary>
        internal static void ScanAll()
        {
            if (scanned)
            {
                return;
            }

            scanned = true;

            // 分类先于分区扫描：分区引用分类时，声明过的分类须已在表里，否则会被当成未声明的自动分类。
            foreach ((Type type, CLSettingCategoryAttribute categoryAttr)
                     in CLAPI.Types.InModulesWith<CLSettingCategoryAttribute>())
            {
                try
                {
                    SettingsCategories.Declare(categoryAttr.Id, categoryAttr.DisplayName, categoryAttr.Icon,
                        categoryAttr.Description, categoryAttr.Order, type);
                }
                catch (Exception e)
                {
                    Plugin.Logger.LogError($"[CradleLoader.Settings] The category declaration on {type.FullName} is invalid; skipped: {e.Message}");
                }
            }

            int typeCount = 0;
            foreach ((Type type, CLSettingGroupAttribute groupAttr)
                     in CLAPI.Types.InModulesWith<CLSettingGroupAttribute>())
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

            SettingGroup group;
            try
            {
                group = CLAPI.Settings.BuildFor(groupAttr.ModId, groupAttr.DisplayName, groupAttr.Order, groupAttr.Category, type.Assembly);
            }
            catch (Exception e)
            {
                Plugin.Logger.LogError($"[CradleLoader.Settings] The section declaration on {type.FullName} is invalid; the whole group is skipped: {e.Message}");
                return false;
            }

            int added = 0;
            foreach ((FieldInfo field, CLSettingAttribute attr) in fields)
            {
                if (field.IsInitOnly || field.IsLiteral)
                {
                    Plugin.Logger.LogWarning(
                        $"[CradleLoader.Settings] {type.FullName}.{field.Name} is readonly/const and cannot be written back; skipped.");
                    continue;
                }

                ValueSettingDefinition setting;
                try
                {
                    setting = AddField(group, field, attr);
                }
                catch (Exception e)
                {
                    Plugin.Logger.LogError($"[CradleLoader.Settings] Failed to register {type.FullName}.{field.Name}; skipped: {e.Message}");
                    continue;
                }

                if (setting == null)
                {
                    continue;
                }

                // 须在 Register 前挂好：Register 会立刻绑定配置并靠 FieldSetter 回灌上次存的值（notify: false，不触发 OnChanged）。
                Type fieldType = field.FieldType;
                setting.FieldSetter = v => field.SetValue(null, ConvertTo(v, fieldType));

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

            if (added == 0)
            {
                return false;
            }

            CLAPI.Settings.Register(group);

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

            Plugin.Logger.LogError(
                $"[CradleLoader.Settings] Could not find the static method {methodName} named by OnChanged in {owner.FullName}. " +
                "The signature must be static void M() or static void M(T value). The change callback for this entry will not take effect.");
            return null;
        }

        static void InvokeLoaded(Type owner, string methodName)
        {
            MethodInfo m = owner.GetMethod(
                methodName, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic,
                binder: null, types: Type.EmptyTypes, modifiers: null);

            if (m == null)
            {
                Plugin.Logger.LogError(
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
                CLAPI.Errors.Report(inner, $"calling {method.DeclaringType?.FullName}.{method.Name}", method.DeclaringType?.Assembly);
                Plugin.Logger.LogError(
                    $"[CradleLoader.Settings] {method.DeclaringType?.FullName}.{method.Name} threw an exception; ignored.");
            }
        }

        /// <summary>
        /// 按字段类型构造设置项并挂进分组；字段类型不受支持时记警告并返回 null。
        /// 取值范围与默认值的裁剪也在这里完成。
        /// </summary>
        static ValueSettingDefinition AddField(SettingGroup group, FieldInfo field, CLSettingAttribute attr)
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

                return Add(group, toggle, attr.Desc);
            }

            if (t.IsEnum)
            {
                return Add(group, NewEnum(group, t, id, label, current, attr.Choices), attr.Desc);
            }

            if (t == typeof(int))
            {
                if (attr.Choices is { Length: > 0 })
                {
                    int index = Math.Min(Math.Max((int)current, 0), attr.Choices.Length - 1);
                    return Add(group, new ChoiceSetting(id, label, attr.Choices, index), attr.Desc);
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
                }, attr.Desc);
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
                }, attr.Desc);
            }

            if (t == typeof(string))
            {
                // 文本行的 DsnDataInput 无 fnHover 字段，说明框弹不出来，须警告避免作者以为 Desc 丢了。
                if (!string.IsNullOrEmpty(attr.Desc))
                {
                    Plugin.Logger.LogWarning(
                        $"[CradleLoader.Settings] {field.DeclaringType?.FullName}.{field.Name} is a text entry, and " +
                        "the game's input-box control does not support hover descriptions, so Desc will not be shown.");
                }

                return Add(group, new TextSetting(id, label, (string)current) { MaxLength = attr.MaxLength }, attr.Desc);
            }

            Plugin.Logger.LogWarning(
                $"[CradleLoader.Settings] The type {t.Name} of {field.DeclaringType?.FullName}.{field.Name} is not supported; skipped. " +
                "Supported types: bool / int / float / double / string / enum.");
            return null;
        }

        /// <summary>写入说明并挂进分组。</summary>
        static T Add<T>(SettingGroup group, T setting, string desc) where T : ValueSettingDefinition
        {
            setting.Description = desc;
            group.Add(setting);
            return setting;
        }

        /// <summary>
        /// 构造 <c>EnumSetting&lt;TEnum&gt;</c>。扫描器只拿到 <see cref="Type"/>，没有编译期的类型实参，故用 <see cref="Activator"/> 按运行时类型建。
        /// 选项文案与枚举成员数不一致时回退到枚举名。
        /// </summary>
        static ValueSettingDefinition NewEnum(SettingGroup group, Type enumType, string id, string label, object current, string[] choices)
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

            return (ValueSettingDefinition)Activator.CreateInstance(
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
