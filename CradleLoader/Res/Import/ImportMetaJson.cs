using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace CradleLoader.Res.Import
{
    /// <summary>
    /// Newtonsoft.Json references the game's bundled version rather than NuGet, to avoid assembly identity conflicts.
    /// <see cref="JContainer.Merge(object, JsonMergeSettings)"/> + <see cref="MergeNullValueHandling.Merge"/> give three-state semantics: a missing JSON key = no override, explicit <c>null</c> = reset to the built-in default, a value = override.
    /// </summary>
    internal static class ImportMetaJson
    {
        /// <summary>Known section names, including audio and video which have no settings type yet; these do not trigger the "unknown section" warning.</summary>
        private static readonly HashSet<string> ReservedSectionNames =
            new HashSet<string>(StringComparer.Ordinal) { "texture", "pxls", "audio", "video" };

        private static readonly JsonSerializer StrictSerializer = new JsonSerializer
        {
            MissingMemberHandling = MissingMemberHandling.Error,
        };

        private static readonly JsonMergeSettings MergeSettings = new JsonMergeSettings
        {
            MergeArrayHandling = MergeArrayHandling.Replace,
            MergeNullValueHandling = MergeNullValueHandling.Merge,
        };

        /// <summary>The built-in defaults document; each section is serialized from a default instance of its Settings type (defaults live only in the Settings classes).</summary>
        internal static readonly JObject BuiltInDefaults = new JObject
        {
            ["$schema"] = "clres/import/1",
            ["texture"] = JObject.FromObject(new TextureImportSettings()),
            ["pxls"] = JObject.FromObject(new PxlsImportSettings()),
        };

        /// <summary>
        /// Reads, parses and validates one <c>.import.json</c> file; returns <c>null</c> if missing; syntax errors or misspelled keys are logged and return <c>null</c> (the whole override is dropped; other loads continue).
        /// Validation must happen right after <see cref="JObject.Parse(string)"/>: validating after merging loses line/column diagnostics.
        /// </summary>
        internal static JObject TryLoad(string jsonFilePath)
        {
            if (!File.Exists(jsonFilePath))
            {
                return null;
            }

            JObject document;
            try
            {
                // JObject.Parse uses JsonTextReader internally, which keeps line info by default.
                document = JObject.Parse(File.ReadAllText(jsonFilePath));
            }
            catch (Exception ex)
            {
                Errors.ErrorLog.ReportContent(null,
                    $"[CradleLoader.Res] Failed to parse import metadata ({jsonFilePath}): {ex.Message}. Ignoring this file (treated as no overrides).");
                return null;
            }

            return ValidateKnownSections(document, jsonFilePath) ? document : null;
        }

        private static bool ValidateKnownSections(JObject document, string sourcePath)
        {
            bool allValid = true;

            foreach (JProperty property in document.Properties())
            {
                if (string.Equals(property.Name, "$schema", StringComparison.Ordinal))
                {
                    continue;
                }

                Type dtoType = ResolveSectionType(property.Name);
                if (dtoType == null)
                {
                    if (!ReservedSectionNames.Contains(property.Name))
                    {
                        Plugin.Logger.LogWarning(
                            $"[CradleLoader.Res] Section \"{property.Name}\" in {sourcePath} is not a known kind and is not on the reserved list " +
                            "(texture/pxls/audio/video); ignored -- check for a misspelled section name.");
                    }
                    // Reserved section with no settings type yet: skip, no validation, no warning.
                    continue;
                }

                if (property.Value.Type == JTokenType.Null)
                {
                    // Whole section explicitly null: valid; means "reset this section to the previous layer's defaults at this layer".
                    continue;
                }

                if (!(property.Value is JObject sectionObject))
                {
                    Errors.ErrorLog.ReportContent(null,
                        $"[CradleLoader.Res] Section \"{property.Name}\" of {sourcePath} must be a JSON object; ignoring this override.");
                    allValid = false;
                    continue;
                }

                try
                {
                    // Validate fields on a copy with nulls stripped; the original sectionObject is what takes effect.
                    StripNullProperties(sectionObject).ToObject(dtoType, StrictSerializer);
                }
                catch (JsonSerializationException ex)
                {
                    Errors.ErrorLog.ReportContent(null,
                        $"[CradleLoader.Res] Section \"{property.Name}\" of {sourcePath} is malformed: {ex.Message}" +
                        $" (line {ex.LineNumber}, column {ex.LinePosition}); ignoring this override.");
                    allValid = false;
                }
            }

            return allValid;
        }

        private static Type ResolveSectionType(string sectionName)
        {
            switch (sectionName)
            {
                case "texture":
                    return typeof(TextureImportSettings);
                case "pxls":
                    return typeof(PxlsImportSettings);
                default:
                    return null;
            }
        }

        /// <summary>Merges <paramref name="overlay"/> into <paramref name="target"/> in place; the caller <c>DeepClone</c>s first when needed.</summary>
        internal static void MergeInto(JObject target, JObject overlay) => target.Merge(overlay, MergeSettings);

        /// <summary>Reads the <paramref name="sectionName"/> section from the merged document and deserializes it as <typeparamref name="T"/>; a missing or explicit <c>null</c> section returns a default instance.</summary>
        internal static T DeserializeSection<T>(JObject document, string sectionName) where T : new()
        {
            JToken section = document[sectionName];
            if (section == null || section.Type == JTokenType.Null)
            {
                return new T();
            }

            return StripNullProperties((JObject)section).ToObject<T>(StrictSerializer);
        }

        /// <summary>Removes top-level keys whose value is JSON <c>null</c> (returns a new object), so value-type fields do not throw on <c>null</c>; equivalent to resetting the field to its default.</summary>
        private static JObject StripNullProperties(JObject section)
        {
            JObject stripped = new JObject();
            foreach (JProperty property in section.Properties())
            {
                if (property.Value.Type != JTokenType.Null)
                {
                    stripped[property.Name] = property.Value.DeepClone();
                }
            }

            return stripped;
        }
    }
}
