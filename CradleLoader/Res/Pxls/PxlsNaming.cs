using System.Collections.Generic;
using System.IO;

namespace CradleLoader.Res.Pxls
{
    /// <summary>PXLS 的 title 和外置贴图的候选文件名，只做字符串和路径运算。</summary>
    internal static class PxlsNaming
    {
        /// <summary><c>PxlsLoader</c> 的 title 字典是进程级全局的；<c>"pr:"</c> 前缀 + modId 避免撞原版和跨模组撞车。</summary>
        internal static string BuildTitle(string modId, string normalizedPath) => "pr:" + modId + "/" + normalizedPath;

        /// <summary>同一路径的旧加载还没拆完时，title 会被占住；换代次后缀重试，最多试到这个代次。</summary>
        internal const int MaxTitleGenerations = 4;

        /// <summary>第 1 代用原 title，之后追加 <c>"#代次"</c>。后缀只用于 <c>PxlsLoader</c> 的字典键，路径和模组 id 始终从 <see cref="ResourceId"/> 取，不从 title 反推。</summary>
        internal static string BuildTitleGeneration(string baseTitle, int generation) => generation <= 1 ? baseTitle : baseTitle + "#" + generation;

        /// <summary>三级候选文件名链，首个命中为准：①友好命名（<c>name.png</c>/<c>.parts.png</c>/<c>.&lt;i&gt;.png</c>）②过渡命名③与原版 AssetBundle 命名一致的兼容别名。</summary>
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

        /// <summary>按 <see cref="ExternalTextureCandidates"/> 顺序找第一个存在的文件；不止一个候选存在时记一条歧义警告。</summary>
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
