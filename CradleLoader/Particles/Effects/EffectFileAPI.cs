using System.Collections.Generic;
using System.Reflection;

namespace CradleLoader.Particles.Effects
{
    /// <summary>.ceffect 文件登记入口。通常无需手动调用：CradleLoader 会自动扫描模组程序集里的 EmbeddedResource。</summary>
    public sealed class EffectFileAPI
    {
        internal EffectFileAPI() { }

        /// <summary>
        /// 显式登记一份内嵌 .ceffect。须在 CradleLoader 的 Start 阶段封存目录之前调用（模组 Awake 中即可）。封存之后调用抛 InvalidOperationException。
        /// virtualName 为空时取资源名最后一段（去掉 .ceffect）作为文件名。
        /// </summary>
        public void RegisterEmbedded(Assembly owner, string resourceName, string virtualName = null) =>
            EffectFileRegistry.Instance.RegisterEmbedded(owner, resourceName, virtualName);

        /// <summary>已封存、送入原版加载器的文件目录；封存之前为空。</summary>
        public IReadOnlyList<EffectFileRecord> Registered => EffectFileRegistry.Instance.Files;

        /// <summary>目录是否已封存。封存后不能再登记。</summary>
        public bool IsSealed => EffectFileRegistry.Instance.IsSealed;
    }
}
