using System.Collections.Generic;
using System.IO;

namespace CradleLoader.Res.Pxls
{
    /// <summary>PXLS titles and candidate file names for external textures; string and path operations only.</summary>
    internal static class PxlsNaming
    {
        /// <summary><c>PxlsLoader</c>'s title dictionary is process-global; the <c>"pr:"</c> prefix + modId avoids collisions with the game and between mods.</summary>
        internal static string BuildTitle(string modId, string normalizedPath) => "pr:" + modId + "/" + normalizedPath;

        /// <summary>While an old load of the same path is still being torn down, its title is taken; retry with a generation suffix, up to this generation.</summary>
        internal const int MaxTitleGenerations = 4;

        /// <summary>Generation 1 uses the original title; later ones append <c>"#generation"</c>. The suffix is only for <c>PxlsLoader</c>'s dictionary key; the path and mod id always come from <see cref="ResourceId"/>, never parsed back from the title.</summary>
        internal static string BuildTitleGeneration(string baseTitle, int generation) => generation <= 1 ? baseTitle : baseTitle + "#" + generation;

        /// <summary>Three-level candidate file name chain, first hit wins: (1) friendly names (<c>name.png</c>/<c>.parts.png</c>/<c>.&lt;i&gt;.png</c>) (2) transitional names (3) compatibility aliases matching the game's AssetBundle naming.</summary>
        internal static IReadOnlyList<string> ExternalTextureCandidates(string pxlsAbsolutePath, int index)
        {
            string directory = Path.GetDirectoryName(pxlsAbsolutePath) ?? "";
            string baseName = Path.GetFileNameWithoutExtension(pxlsAbsolutePath);
            string pxlsFileName = Path.GetFileName(pxlsAbsolutePath);

            string friendly = index switch
            {
                0 => baseName + ".png",
                1 => baseName + ".parts.png",
                _ => baseName + "." + index + ".png",
            };

            return new[]
            {
                Path.Combine(directory, friendly),
                Path.Combine(directory, pxlsFileName + ".texture_" + index + ".png"),
                Path.Combine(directory, pxlsFileName + ".bytes.texture_" + index + ".png"),
            };
        }

        /// <summary>Finds the first existing file in <see cref="ExternalTextureCandidates"/> order; logs an ambiguity warning when more than one candidate exists.</summary>
        internal static string ResolveExternalTexturePath(string pxlsAbsolutePath, int index, string title)
        {
            IReadOnlyList<string> candidates = ExternalTextureCandidates(pxlsAbsolutePath, index);
            string hit = null;
            int existingCount = 0;

            foreach (string candidate in candidates)
            {
                if (File.Exists(candidate))
                {
                    existingCount++;
                    if (hit == null)
                    {
                        hit = candidate;
                    }
                }
            }

            if (existingCount > 1)
            {
                Plugin.Logger.LogWarning(
                    $"[CradleLoader.Res] External texture #{index} of {title} has several candidate names at once; using the first match \"{hit}\". Keeping only one copy is recommended.");
            }

            return hit;
        }
    }
}
