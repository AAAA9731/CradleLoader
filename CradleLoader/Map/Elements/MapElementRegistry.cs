#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using CradleLoader.Events;
using m2d;
using XX;

namespace CradleLoader.Map.Elements
{
    /// <summary>
    /// 扫描并登记模组的 <see cref="MapElement"/> 子类，按标记点 key 的前缀创建原件。
    /// <see cref="Initialize"/> 在启动时调用一次。
    /// </summary>
    internal static class MapElementRegistry
    {
        private const string Tag = "[CradleLoader.Map.Elements]";

        /// <summary>内部事件命令名，调查事件用它回到原件。</summary>
        internal const string CheckCommandName = "CL_MAP_ELEMENT_CHECK";

        private static readonly Regex PrefixPattern = new Regex("^[A-Za-z0-9_]+$", RegexOptions.CultureInvariant);

        // 原版 NelLp.NelCreateLabelPoint 与 M2LabelPoint.CreateLpDefault 用 TX.headerIs 判定的前缀（0.29 与 0.30 的并集）。
        private static readonly string[] VanillaHeaders =
        {
            "Breakable", "THunt", "Effector", "Particle", "PuzzBarrier", "SwitchContainer", "Treasure", "Check",
            "Thunder", "Supply", "ThroughTuto", "Extender", "Carrier", "Hame", "PuzzMato", "WaterSlicer", "Water",
            "Timer", "Wind", "Activator", "DrawBridgeContainer", "Branko", "WarpConnection", "Summon", "CheckDecline",
            "Museum", "MuseumEvac", "SacredMist", "SneakingMG", "Cannon", "Syabon", "SGWall", "Libra", "SubMapFade",
            "Decline", "WalkDecline", "FootTypeRepl", "Tuto", "FakeDeclare", "Focus", "ChipSw",
        };

        // 原版用 TX.isStart 或完全相等判定的前缀，不要求 '_' 分隔。Exit 的判定同样属于这一类。
        private static readonly string[] VanillaStartOrExact =
        {
            "Exit", "SmnC_", "FishPond", "MgmBunny", "LaboStealth", "LaboGen", "MGFarm", "start", "Ev_",
        };

        private static readonly List<Registration> registrations = new List<Registration>();
        private static bool commandRegistered;

        /// <summary>登记的原件，按前缀排序。</summary>
        internal static IReadOnlyList<Registration> Registered
            => registrations.OrderBy(r => r.Prefix, StringComparer.Ordinal).ToArray();

        /// <summary>当前在该地图上进图中的原件。</summary>
        internal static IReadOnlyList<MapElement> LiveElements(Map2d map)
            => MapElementLp.Live
                .Where(lp => lp.Mp == map && lp.Element != null)
                .Select(lp => lp.Element!)
                .ToArray();

        internal static void Initialize()
        {
            registrations.Clear();
            foreach (System.Reflection.Assembly assembly in CLAPI.Modules.PluginAssemblies)
            {
                string source = Loader.ModulesAPI.ModNameOf(assembly) ?? assembly.GetName().Name;
                foreach (Type type in CLAPI.Types.Of(assembly))
                {
                    try
                    {
                        CLMapElementAttribute? attribute = type.GetCustomAttribute<CLMapElementAttribute>(false);
                        if (attribute != null)
                        {
                            TryRegister(type, attribute, source);
                        }
                    }
                    catch (Exception ex)
                    {
                        CLAPI.Errors.Report(ex, $"scanning map element class {type.FullName} from {source}");
                    }
                }
            }

            if (!commandRegistered)
            {
                commandRegistered = EventCommandRegistry.Add(
                    CheckCommandName,
                    new Func<string[], EventCommandResult>(HandleCheck),
                    "CradleLoader.Map",
                    Tag + " " + CheckCommandName);
            }

            Plugin.Logger.LogInfo($"{Tag} Registered {registrations.Count} map element(s).");
        }

        /// <summary>
        /// 标记点 key 匹配某个登记前缀时建原件，否则返回 null。由 <see cref="Patch_NelM2DBase_ctor_MapElements"/> 挂在 <c>FnCreateLp</c> 前面。
        /// </summary>
        internal static M2LabelPoint? TryCreate(string? key, M2MapLayer lay)
        {
            if (key == null || registrations.Count == 0) return null;

            foreach (Registration registration in registrations)
            {
                if (TX.headerIs(key, registration.Prefix))
                {
                    return new MapElementLp(key, lay, registration);
                }
            }
            return null;
        }

        private static EventCommandResult HandleCheck(string[] args)
        {
            if (args == null || args.Length == 0
                || !int.TryParse(args[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int id))
            {
                return EventCommandResult.Error;
            }

            MapElementLp? lp = MapElementLp.Find(id);
            return lp != null && lp.InvokeCheck() ? EventCommandResult.Done : EventCommandResult.Error;
        }

        private static void TryRegister(Type type, CLMapElementAttribute attribute, string source)
        {
            string who = "[CLMapElement] " + type.FullName + " (" + source + ")";
            if (!typeof(MapElement).IsAssignableFrom(type))
            {
                Errors.ErrorLog.ReportContent(source, $"{Tag} {who} is rejected: it must derive from MapElement.");
                return;
            }
            if (type.IsAbstract)
            {
                Errors.ErrorLog.ReportContent(source, $"{Tag} {who} is rejected: the class is abstract.");
                return;
            }
            if (type.GetConstructor(Type.EmptyTypes) == null)
            {
                Errors.ErrorLog.ReportContent(source, $"{Tag} {who} is rejected: it needs a public parameterless constructor.");
                return;
            }

            string prefix = attribute.Prefix ?? "";
            if (!PrefixPattern.IsMatch(prefix))
            {
                Errors.ErrorLog.ReportContent(source, $"{Tag} {who} is rejected: the prefix '{prefix}' must be letters, digits or underscores.");
                return;
            }
            if (prefix.StartsWith("Exit", StringComparison.Ordinal))
            {
                Errors.ErrorLog.ReportContent(source, $"{Tag} {who} is rejected: the prefix '{prefix}' cannot start with Exit.");
                return;
            }

            string? vanilla = FindVanillaConflict(prefix);
            if (vanilla != null)
            {
                Errors.ErrorLog.ReportContent(source, $"{Tag} {who} is rejected: the prefix '{prefix}' conflicts with the vanilla prefix '{vanilla}'.");
                return;
            }

            foreach (Registration other in registrations)
            {
                if (Overlaps(prefix, other.Prefix))
                {
                    Errors.ErrorLog.ReportContent(source, $"{Tag} {who} is rejected: the prefix '{prefix}' conflicts with '{other.Prefix}' from {other.ModName}.");
                    return;
                }
            }

            registrations.Add(new Registration(
                type,
                prefix,
                source,
                attribute.DisplayName ?? type.Name,
                attribute.Category ?? "Mod",
                attribute.Description,
                attribute.PreviewPxls,
                attribute.PreviewPose,
                ScanParams(type, who, source)));
        }

        private static IReadOnlyList<ParamInfo> ScanParams(Type type, string who, string source)
        {
            var result = new List<ParamInfo>();
            var keys = new HashSet<string>(StringComparer.Ordinal);
            foreach (PropertyInfo property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                CLElementParamAttribute? attribute = property.GetCustomAttribute<CLElementParamAttribute>(true);
                if (attribute == null)
                {
                    continue;
                }

                string paramKey = attribute.Key ?? "";
                if (paramKey.Length == 0)
                {
                    Errors.ErrorLog.ReportContent(source, $"{Tag} {who}: parameter on '{property.Name}' is skipped: the key is empty.");
                    continue;
                }
                if (property.GetIndexParameters().Length > 0 || !property.CanRead || property.GetSetMethod() == null)
                {
                    Errors.ErrorLog.ReportContent(source, $"{Tag} {who}: parameter '{paramKey}' is skipped: it needs a public getter and setter.");
                    continue;
                }
                if (!IsSupportedParamType(property.PropertyType))
                {
                    Errors.ErrorLog.ReportContent(source, $"{Tag} {who}: parameter '{paramKey}' is skipped: type {property.PropertyType.Name} is not supported.");
                    continue;
                }
                if (!keys.Add(paramKey))
                {
                    Errors.ErrorLog.ReportContent(source, $"{Tag} {who}: parameter '{paramKey}' is skipped: the key is used twice.");
                    continue;
                }

                result.Add(new ParamInfo(property, paramKey, attribute.Description));
            }
            return result;
        }

        private static bool IsSupportedParamType(Type type)
            => type == typeof(string) || type == typeof(int) || type == typeof(float) || type == typeof(bool) || type.IsEnum;

        /// <summary>
        /// 与原版前缀冲突时返回该原版前缀。头部前缀按 '_' 分隔判定；原版用 TX.isStart 或完全相等判定的那组前缀，字符串前缀关系也算冲突。
        /// </summary>
        private static string? FindVanillaConflict(string prefix)
        {
            foreach (string vanilla in VanillaHeaders)
            {
                if (Overlaps(prefix, vanilla)) return vanilla;
            }
            foreach (string vanilla in VanillaStartOrExact)
            {
                if (Overlaps(prefix, vanilla)) return vanilla;
                if (prefix.StartsWith(vanilla, StringComparison.Ordinal) || vanilla.StartsWith(prefix, StringComparison.Ordinal))
                {
                    return vanilla;
                }
            }
            return null;
        }

        /// <summary>两个前缀会匹配到同一个标记点 key。</summary>
        private static bool Overlaps(string a, string b)
            => a == b
                || a.StartsWith(b + "_", StringComparison.Ordinal)
                || b.StartsWith(a + "_", StringComparison.Ordinal);

        /// <summary>登记的原件类。</summary>
        internal sealed class Registration
        {
            internal Registration(Type type, string prefix, string modName, string displayName, string category,
                string? description, string? previewPxls, string? previewPose, IReadOnlyList<ParamInfo> parameters)
            {
                Type = type;
                Prefix = prefix;
                ModName = modName;
                DisplayName = displayName;
                Category = category;
                Description = description;
                PreviewPxls = previewPxls;
                PreviewPose = previewPose;
                Params = parameters;
            }

            internal Type Type { get; }

            internal string Prefix { get; }

            /// <summary>登记者：模组名，取不到时为程序集名。</summary>
            internal string ModName { get; }

            internal string DisplayName { get; }

            internal string Category { get; }

            internal string? Description { get; }

            internal string? PreviewPxls { get; }

            internal string? PreviewPose { get; }

            internal IReadOnlyList<ParamInfo> Params { get; }
        }

        /// <summary>原件的一个参数，对应一个带 <see cref="CLElementParamAttribute"/> 的属性。</summary>
        internal sealed class ParamInfo
        {
            internal ParamInfo(PropertyInfo property, string key, string? description)
            {
                Property = property;
                Key = key;
                Description = description;
            }

            internal PropertyInfo Property { get; }

            internal string Key { get; }

            internal string? Description { get; }
        }
    }
}
