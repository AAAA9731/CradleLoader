using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;

namespace CradleLoader.Res.Import
{
    /// <summary>
    /// Inheritance resolution for sidecar JSON import metadata: built-in defaults → each folder's <c>_import.json</c> from the mount root down to the file's folder → the file's own <c>.import.json</c>; the nearest wins.
    /// Two caches (per folder, per file path) only grow, and their keys include the mount root that matched: the folder chain starts at the mount root, so the same file resolved through a parent root and a child root can differ,
    /// and without the root in the key the result would depend on which loaded first. Metadata files do not change at runtime, so there is no invalidation.
    /// </summary>
    internal static class ImportMetaResolver
    {
        private const string DirectoryDefaultFileName = "_import.json";

        private static readonly Dictionary<string, JObject> directoryChains =
            new Dictionary<string, JObject>(StringComparer.OrdinalIgnoreCase);

        private static readonly Dictionary<string, TextureImportSettings> textureResults =
            new Dictionary<string, TextureImportSettings>(StringComparer.OrdinalIgnoreCase);

        private static readonly Dictionary<string, PxlsImportSettings> pxlsResults =
            new Dictionary<string, PxlsImportSettings>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Resolves the effective import settings of a texture file; <paramref name="mountRoot"/> must be the mount root that matched the file; the folder chain never looks above the root.</summary>
        internal static TextureImportSettings ResolveTexture(string mountRoot, string absoluteFilePath) =>
            ResolveSection(textureResults, "texture", mountRoot, absoluteFilePath);

        /// <summary>Resolves the effective import settings of a PXLS file; a non-null <paramref name="over"/> replaces the JSON result entirely (no per-field merge) and is not cached.</summary>
        internal static PxlsImportSettings ResolvePxls(string mountRoot, string absoluteFilePath, PxlsImportSettings over) =>
            over ?? ResolveSection(pxlsResults, "pxls", mountRoot, absoluteFilePath);

        /// <summary>Resolution shared by all resource kinds: check the cache; on a miss, merge the folder chain and file-level override, then deserialize the <paramref name="sectionName"/> section.</summary>
        private static T ResolveSection<T>(
            Dictionary<string, T> cache, string sectionName, string mountRoot, string absoluteFilePath)
            where T : new()
        {
            string cacheKey = NormalizeDirectory(mountRoot) + "|" + absoluteFilePath;
            if (cache.TryGetValue(cacheKey, out T cached))
            {
                return cached;
            }

            JObject merged = BuildDirectoryChain(mountRoot, Path.GetDirectoryName(absoluteFilePath));

            JObject fileOverride = ImportMetaJson.TryLoad(absoluteFilePath + ".import.json");
            if (fileOverride != null)
            {
                merged = (JObject)merged.DeepClone();
                ImportMetaJson.MergeInto(merged, fileOverride);
            }

            T settings;
            try
            {
                settings = ImportMetaJson.DeserializeSection<T>(merged, sectionName);
            }
            catch (Exception ex)
            {
                // Misspelled key/type mismatch: report, but fall back to built-in defaults rather than failing the whole load.
                Errors.ErrorLog.ReportContent(null,
                    $"[CradleLoader.Res] Section \"{sectionName}\" in the import metadata is malformed (used for {absoluteFilePath}): {ex.Message}. Falling back to built-in defaults.");
                settings = new T();
            }

            cache[cacheKey] = settings;
            return settings;
        }

        /// <summary>Recursively builds the merged document applying <c>_import.json</c> at each level from the mount root to <paramref name="directory"/>; ancestors first, so the nearest wins.</summary>
        private static JObject BuildDirectoryChain(string mountRoot, string directory)
        {
            string normalizedDirectory = NormalizeDirectory(directory);
            string normalizedRoot = NormalizeDirectory(mountRoot);
            if (directoryChains.TryGetValue(normalizedRoot + "|" + normalizedDirectory, out JObject cached))
            {
                return cached;
            }

            JObject parentChain;

            // The length check covers both "exactly the mount root" and "unexpectedly outside the root": a subfolder of the root is always longer.
            bool atOrAboveRoot = normalizedDirectory == null || normalizedDirectory.Length <= normalizedRoot.Length;

            if (atOrAboveRoot)
            {
                // Reached the mount root (or the folder is unexpectedly outside it; treated as the root defensively): start from built-in defaults.
                parentChain = (JObject)ImportMetaJson.BuiltInDefaults.DeepClone();
                normalizedDirectory = normalizedRoot;
            }
            else
            {
                parentChain = BuildDirectoryChain(mountRoot, Path.GetDirectoryName(directory));
            }

            JObject ownDefault = ImportMetaJson.TryLoad(Path.Combine(directory ?? mountRoot, DirectoryDefaultFileName));
            JObject merged = (JObject)parentChain.DeepClone();
            if (ownDefault != null)
            {
                ImportMetaJson.MergeInto(merged, ownDefault);
            }

            directoryChains[normalizedRoot + "|" + normalizedDirectory] = merged;
            return merged;
        }

        private static string NormalizeDirectory(string directory) =>
            directory == null ? null : Path.GetFullPath(directory).TrimEnd(Path.DirectorySeparatorChar);
    }
}
