using System;

namespace CradleLoader.Res.Core
{
    /// <summary><see cref="ResourceCache"/> 主表里的一条记录。</summary>
    internal sealed class ResourceCacheEntry
    {
        internal ResourceId Id;

        /// <summary>加载好的对象：byte[]、Texture2D、MImage、PxlsCharacterHandle、AudioClip 或 VideoHandle。</summary>
        internal object Value;

        internal int RefCount;

        /// <summary>引用计数归零时调用的清理动作（比如销毁 Texture2D）。</summary>
        internal Action Unloader;
    }
}
