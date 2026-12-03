using System;
using System.Collections.Generic;

namespace CradleLoader.Res
{
    /// <summary>模组素材（图片、音频、视频、PXLS 等）的入口，从 <see cref="CLAPI.Res"/> 取。游戏自己的资源是否就绪看 <see cref="CLAPI.Game.Assets"/>。</summary>
    public sealed class ResAPI
    {
        internal ResAPI() { }

        private readonly Dictionary<string, ModResources> registry = new Dictionary<string, ModResources>();

        /// <summary>取得（或创建）某模组的资源句柄；同一个 <paramref name="modId"/> 永远返回同一实例，PXLS 的全局 title 命名空间依赖这个单例性质避免撞车。</summary>
        public ModResources For(string modId)
        {
            if (string.IsNullOrEmpty(modId))
            {
                throw new ArgumentException("modId cannot be empty.", nameof(modId));
            }

            if (!registry.TryGetValue(modId, out ModResources resources))
            {
                resources = new ModResources(modId);
                registry[modId] = resources;
            }

            return resources;
        }

        /// <summary>已注册的其它模组句柄，用于跨模组借用资源；未注册返回 false。</summary>
        public bool TryGet(string modId, out ModResources resources) => registry.TryGetValue(modId, out resources);
    }
}
