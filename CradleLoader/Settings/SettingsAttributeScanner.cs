using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace CradleLoader.Settings
{
    /// <summary>
    /// Scans loaded mods for classes marked with <see cref="CLSettingGroupAttribute"/> and registers their <see cref="CLSettingAttribute"/> fields as settings.
    /// The scope is loaded plugins (<see cref="Infra.TypesAPI.InPluginsWith{TAttr}"/>, CradleLoader included), so the whole AppDomain is not walked.
    /// </summary>
    internal static class SettingsAttributeScanner
    {
        /// <summary>Called by <c>Plugin.Start</c> after the modules initialize (all plugins have run Awake).</summary>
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

            // The number of sections need not equal the number of classes: a mod's settings can be spread over several classes.
            if (typeCount > 0)
            {
                Plugin.Logger.LogMessage(
                    $"[CradleLoader.Settings] Registered {CLAPI.Settings.Groups.Count} setting groups from {typeCount} classes.");
            }
        }

        /// <summary>Returns whether at least one setting was actually registered.</summary>
        static bool ScanType(Type type, CLSettingGroupAttribute groupAttr)
        {
            // Sort by Order, then by declaration order (MetadataToken increases monotonically within a type and stands in for declaration order).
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

            // Fields are added to the group in populate; Declare then registers the group and immediately loads the values saved in the config file into the fields.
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

                    // The field is the value itself; setting reads and writes go straight to the field. Must be attached before Declare binds storage, which immediately loads the saved values into the fields.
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

            // By now all of the group's values are in the fields and can safely be applied to runtime state.
            if (!string.IsNullOrEmpty(groupAttr.OnLoaded))
            {
                InvokeLoaded(type, groupAttr.OnLoaded);
            }

            return true;
        }

        /// <summary>
        /// Resolves <see cref="CLSettingAttribute.OnChanged"/>: prefers <c>static void M(T value)</c>, otherwise <c>static void M()</c>; if not found it only logs an error without throwing, so other mods' registration is not affected.
        /// The delegate is built once here; later changes only invoke the delegate instead of reflection Invoke.
        /// </summary>
        static Action<object> ResolveChangeHandler(Type owner, string methodName, Type valueType)
        {
            MethodInfo noArg = null;
            MethodInfo oneArg = null;

            foreach (MethodInfo m in owner.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic))
            {
                // The delegate type is Action, so only void return types qualify, matching the signature in the error message.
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
                // The event carries the storage type (a double field actually stores float), so convert once to the parameter type.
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

        /// <summary>Mod name for error messages: the mod name if the assembly belongs to a loaded plugin, otherwise the assembly name.</summary>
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

        /// <summary>Binds a one-parameter callback as <c>Action&lt;object&gt;</c>: the parameter type is fixed at resolve time (<see cref="ResolveChangeHandler"/> calls this once through MakeGenericMethod), and each call afterwards only converts the value.</summary>
        static Action<object> BindOneArg<TParam>(MethodInfo m)
        {
            var typed = (Action<TParam>)Delegate.CreateDelegate(typeof(Action<TParam>), m);
            return v => typed((TParam)ConvertTo(v, typeof(TParam)));
        }

        /// <summary>Calls the mod's callback and catches exceptions. Reflection calls wrap exceptions in TargetInvocationException; it is unwrapped here before reporting to keep a useful stack trace.</summary>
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
        /// Builds a setting by field type and adds it to the group; logs a warning and returns null for an unsupported field type.
        /// Range and default value clamping also happen here.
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
                // The DsnDataInput of a text row has no fnHover field, so the description box cannot pop up; warn so authors do not think Description was lost.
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

        /// <summary>Sets the description and config comment and adds the setting to the group.</summary>
        static T Add<T>(SettingGroup group, T setting, CLSettingAttribute attr) where T : SettingDefinition
        {
            setting.Description = attr.Description;
            setting.Comment = string.IsNullOrEmpty(attr.Comment) ? null : attr.Comment;
            group.Add(setting);
            return setting;
        }

        /// <summary>
        /// Builds an <c>EnumSetting&lt;TEnum&gt;</c>. The scanner only has a <see cref="Type"/>, not a compile-time type argument, so <see cref="Activator"/> creates it from the runtime type.
        /// Falls back to the enum names when the option texts do not match the member count.
        /// </summary>
        static SettingDefinition NewEnum(SettingGroup group, Type enumType, string id, string label, object current, string[] choices)
        {
            int memberCount = Enum.GetValues(enumType).Length;

            // An empty enum would give the meter mx = -1 and break drawing; reject it early.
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

        /// <summary>Only <c>double</c> needs converting (it uses a float slider and is stored one size narrower); other types are written back as is.</summary>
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
