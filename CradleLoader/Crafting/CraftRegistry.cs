using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using CradleLoader.Crafting.Authoring;

namespace CradleLoader.Crafting
{
    /// <summary>State of a recipe. Scanning only determines whether the file is usable; installing into the game waits for <see cref="RecipeInstaller"/> to finish.</summary>
    internal enum CraftState
    {
        /// <summary>Passed scanning, waiting to be installed.</summary>
        Pending,
        /// <summary>Installed into the game's recipe table.</summary>
        Installed,
        /// <summary>Scanning or installation failed; <see cref="CraftEntry.Reason"/> gives the reason.</summary>
        Failed,
    }

    /// <summary>One recipe in a table, used by the debug page and installation.</summary>
    internal sealed class CraftEntry
    {
        public string ModId;
        public Assembly Owner;
        /// <summary>Full class name of the table, used to identify the table in errors.</summary>
        public string TableName;
        public string RecipeId;
        /// <summary>Runtime key; empty when the Id is invalid.</summary>
        public string Key;
        public CctRecipe Recipe;
        public readonly List<string> Warnings = new();
        public CraftState State;
        public string Reason;
        /// <summary>Rejected at scan time (format or validation errors, duplicate Ids). These entries are not installed.</summary>
        public bool Rejected;
    }

    /// <summary>
    /// At startup scans all mod assemblies for classes with <see cref="CLCraftTableAttribute"/> and reads their <c>Xml</c> property (.cct source).
    /// Follows <see cref="Map.Internal.MapRegistry"/>: types come from <c>CLAPI.Types</c>. Recipe keys must match those VS computes from the Id in Main.cminfo,
    /// so the mod Id comes from <c>ModIdOf</c> (not the display name ModNameOf), falling back to the assembly name.
    /// </summary>
    internal static class CraftRegistry
    {
        const string Tag = "[CradleLoader.Crafting]";
        const string XmlProperty = "Xml";

        static readonly List<CraftEntry> entries = new();
        static readonly List<string> tableErrors = new();
        static readonly Dictionary<string, HashSet<string>> idsByMod = new(StringComparer.Ordinal);
        static bool scanned;

        /// <summary>All recipe entries, including those rejected at scan time, in scan order.</summary>
        internal static IReadOnlyList<CraftEntry> Entries => entries;

        /// <summary>Reasons reading a table itself failed (not a single recipe), one sentence each.</summary>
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
                    // An error in one type skips only that type and does not break the whole scan.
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
            // Validate each recipe separately: Validate looks at one file, so putting one recipe in at a time maps diagnostics to that recipe (two recipes with the same Id do not drag each other down).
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

        /// <summary>Table-level failure (Xml unreadable, parse failure): recorded in <see cref="TableErrors"/> and reported in the log and on the error page.</summary>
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
