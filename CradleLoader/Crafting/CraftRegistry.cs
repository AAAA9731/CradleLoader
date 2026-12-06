using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using CradleLoader.Crafting.Authoring;

namespace CradleLoader.Crafting
{
    /// <summary>一条配方的状态。扫描只能确定"这份文件能不能用"，装进原版要等 <see cref="RecipeInstaller"/> 跑完。</summary>
    internal enum CraftState
    {
        /// <summary>扫描通过，等待安装。</summary>
        Pending,
        /// <summary>已经装进原版的配方表。</summary>
        Installed,
        /// <summary>扫描或安装失败，<see cref="CraftEntry.Reason"/> 写了原因。</summary>
        Failed,
    }

    /// <summary>一张表里的一条配方，调试页和安装都用它。</summary>
    internal sealed class CraftEntry
    {
        public string ModId;
        public Assembly Owner;
        /// <summary>表的类名（全名），用来在错误里指明是哪张表。</summary>
        public string TableName;
        public string RecipeId;
        /// <summary>运行时 key；Id 不合法时为空。</summary>
        public string Key;
        public CctRecipe Recipe;
        public readonly List<string> Warnings = new();
        public CraftState State;
        public string Reason;
        /// <summary>扫描时就被拒绝的（格式或校验错误、Id 重复）。这些条目不参与安装。</summary>
        public bool Rejected;
    }

    /// <summary>
    /// 启动时扫描所有模组程序集里带 <see cref="CLCraftTableAttribute"/> 的类，读它们的 <c>Xml</c> 属性（.cct 原文）。
    /// 照 <see cref="Map.Internal.MapRegistry"/> 的做法：类型用 <c>CLAPI.Types</c> 取。配方 key 要和 VS 里按 Main.cminfo 的 Id 算的一致，
    /// 所以模组 Id 用 <c>ModIdOf</c>（不是显示名 ModNameOf），读不到时用程序集名。
    /// </summary>
    internal static class CraftRegistry
    {
        const string Tag = "[CradleLoader.Crafting]";
        const string XmlProperty = "Xml";

        static readonly List<CraftEntry> entries = new();
        static readonly List<string> tableErrors = new();
        static readonly Dictionary<string, HashSet<string>> idsByMod = new(StringComparer.Ordinal);
        static bool scanned;

        /// <summary>所有配方条目，包括扫描时就被拒绝的，按扫描顺序。</summary>
        internal static IReadOnlyList<CraftEntry> Entries => entries;

        /// <summary>读表本身失败（不是某条配方）的原因，每条一句。</summary>
        internal static IReadOnlyList<string> TableErrors => tableErrors;

        internal static void EnsureScanned()
        {
            if (!scanned)
            {
                ScanAll();
            }
        }

        internal static void ScanAll()
        {
            entries.Clear();
            tableErrors.Clear();
            idsByMod.Clear();
            scanned = true;

            foreach (Assembly assembly in CLAPI.Modules.PluginAssemblies)
            {
                string modId = Loader.ModulesAPI.ModIdOf(assembly) ?? assembly.GetName().Name;
                foreach (Type type in CLAPI.Types.Of(assembly))
                {
                    // 一个类型出错只跳过它，不拖垮整次扫描。
                    try
                    {
                        if (type.GetCustomAttribute<CLCraftTableAttribute>(false) == null)
                        {
                            continue;
                        }

                        ReadTable(type, assembly, modId);
                    }
                    catch (Exception ex)
                    {
                        CLAPI.Errors.Report(ex, $"scanning {type.FullName} from {modId}");
                    }
                }
            }

            int accepted = entries.Count(e => !e.Rejected);
            Plugin.Logger.LogInfo($"{Tag} Found {accepted} custom recipe(s) in {entries.Select(e => e.TableName).Distinct().Count()} table(s); {entries.Count - accepted} rejected, {tableErrors.Count} table(s) unreadable.");
        }

        static void ReadTable(Type type, Assembly assembly, string modId)
        {
            string who = $"[CLCraftTable] {type.FullName} ({modId})";
            string xml = ReadXml(type, who);
            if (xml == null)
            {
                return;
            }

            CctDocument document;
            try
            {
                document = CctDocument.Parse(xml, type.Name + CctDocument.Extension);
            }
            catch (Exception ex)
            {
                Fail(who + ": the table does not parse", ex.Message, ex);
                return;
            }

            foreach (CctRecipe recipe in document.Recipes)
            {
                var entry = new CraftEntry
                {
                    ModId = modId,
                    Owner = assembly,
                    TableName = type.FullName,
                    RecipeId = recipe.Id,
                    Recipe = recipe,
                    Key = CctDocument.IsValidId(recipe.Id) ? CctDocument.RuntimeKey(modId, recipe.Id) : null,
                };
                entries.Add(entry);
                ValidateEntry(entry, who);
            }
        }

        static void ValidateEntry(CraftEntry entry, string who)
        {
            // 逐条校验：Validate 只看一份文件，单独放一条进去，诊断就一一对应到这条配方上（同 Id 的两条不会互相连坐）。
            var single = new CctDocument();
            single.Recipes.Add(entry.Recipe);
            List<CctDiagnostic> diagnostics = single.Validate();
            string label = $"{who} recipe '{entry.RecipeId}'";

            foreach (CctDiagnostic warning in diagnostics.Where(d => d.Severity == CctSeverity.Warning))
            {
                entry.Warnings.Add(warning.Message);
                Plugin.Logger.LogWarning($"{Tag} {label}: {warning.Message}");
            }

            List<string> errors = diagnostics.Where(d => d.Severity == CctSeverity.Error).Select(d => d.Message).ToList();
            if (errors.Count > 0)
            {
                Reject(entry, label, string.Join(" ", errors));
                return;
            }

            if (entry.Key == null)
            {
                Reject(entry, label, "the Id is not usable");
                return;
            }

            if (!idsByMod.TryGetValue(entry.ModId, out HashSet<string> ids))
            {
                ids = new HashSet<string>(StringComparer.Ordinal);
                idsByMod[entry.ModId] = ids;
            }

            if (!ids.Add(entry.Key))
            {
                Reject(entry, label, $"the Id '{entry.RecipeId}' is already used by another recipe of mod '{entry.ModId}'; this one is skipped");
                return;
            }
        }

        static void Reject(CraftEntry entry, string label, string reason)
        {
            entry.Rejected = true;
            entry.State = CraftState.Failed;
            entry.Reason = reason;
            CLAPI.Errors.Report(new InvalidDataException(reason), "custom recipe " + label);
        }

        /// <summary>表级的失败（读不出 Xml、解析失败）：记进 <see cref="TableErrors"/>，日志和错误页都报。</summary>
        internal static void Fail(string who, string reason, Exception exception = null)
        {
            tableErrors.Add(who + ": " + reason);
            CLAPI.Errors.Report(exception ?? new InvalidDataException(reason), "custom recipe table " + who);
        }

        static string ReadXml(Type type, string who)
        {
            PropertyInfo property = type.GetProperty(XmlProperty, BindingFlags.Public | BindingFlags.Static);
            if (property == null || property.PropertyType != typeof(string))
            {
                Fail(who, "it needs a public static string " + XmlProperty + " property.");
                return null;
            }

            try
            {
                string xml = property.GetValue(null) as string;
                if (xml == null)
                {
                    Fail(who, XmlProperty + " returned null.");
                }
                return xml;
            }
            catch (Exception ex)
            {
                Fail(who, "reading " + XmlProperty + " failed: " + ex.Message, ex);
                return null;
            }
        }
    }
}
