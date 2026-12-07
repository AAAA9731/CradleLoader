using System;
using System.Reflection;
using CradleLoader.Res;
using UnityEngine;

namespace CradleLoader.Magic.Runtime
{
    /// <summary>资源 Id 解析或加载失败时抛出，结束当前施法，不影响其它魔法。</summary>
    public sealed class MagicResourceException : Exception
    {
        /// <summary>用说明文字和可选的内层异常新建。</summary>
        public MagicResourceException(string message, Exception inner = null) : base(message, inner) { }
    }

    /// <summary>
    /// <c>AttachImage</c> 与动画规格里 <c>resourceId</c> 的解析规则。
    ///
    /// 两种写法：
    /// <list type="bullet">
    ///   <item><c>"effects/fireball.png"</c>：挂在声明这条魔法的模组名下（程序集简名即 modId）。</item>
    ///   <item><c>"othermod:shared/spark.png"</c>：显式指定 modId，用于借用别的模组已挂载的资源。</item>
    /// </list>
    /// 挂载点、导入设置与缓存都归 CradleLoader.Res，这里只负责拆分和报错。
    /// </summary>
    internal static class MagicResourceId
    {
        internal static IResourceLease<Texture2D> LoadTexture(string resourceId, Assembly owner)
        {
            if (string.IsNullOrEmpty(resourceId))
            {
                throw new MagicResourceException("The resource id is empty.");
            }

            Split(resourceId, owner, out string modId, out string path);

            try
            {
                // 没写前缀：自己模组的 Res 目录，单独的命名空间挂一次（同 Map/Internal/MapCustomImages）。带前缀借用别的模组时按原样取。
                if (resourceId.IndexOf(':') < 0 && owner != null)
                {
                    return OwnResources(owner).Texture(path);
                }

                return CLAPI.Res.For(modId).Texture(path);
            }
            catch (Exception ex)
            {
                throw new MagicResourceException(
                    "Failed to load the magic texture '" + path + "' of mod '" + modId + "'.", ex);
            }
        }

        static readonly System.Collections.Generic.Dictionary<Assembly, ModResources> ownResources =
            new System.Collections.Generic.Dictionary<Assembly, ModResources>();

        /// <summary>模组自己的 Res 目录（模组包的 Res/），挂在"程序集名#magic"下，不和模组自己 CLAPI.Res.For(...) 的挂载混在一起。</summary>
        static ModResources OwnResources(Assembly owner)
        {
            if (!ownResources.TryGetValue(owner, out ModResources result))
            {
                result = CLAPI.Res.For(owner.GetName().Name + "#magic").Mount(CLAPI.Paths.DefaultResRootOf(owner));
                ownResources[owner] = result;
            }

            return result;
        }

        internal static void Split(string resourceId, Assembly owner, out string modId, out string path)
        {
            int separator = resourceId.IndexOf(':');
            if (separator < 0)
            {
                modId = owner?.GetName().Name
                    ?? throw new MagicResourceException(
                        "The resource id '" + resourceId + "' has no mod prefix and the owning assembly is unknown.");
                path = resourceId;
                return;
            }

            modId = resourceId.Substring(0, separator);
            path = resourceId.Substring(separator + 1);

            if (modId.Length == 0 || path.Length == 0)
            {
                throw new MagicResourceException(
                    "The resource id '" + resourceId + "' must be written as 'modId:path' or just 'path'.");
            }
        }
    }
}
