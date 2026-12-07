using CradleLoader.Res.Pxls;

namespace CradleLoader.Res.Import
{
    /// <summary>
    /// PXLS 导入设置，对应旁路 JSON 元数据里的 <c>"pxls"</c> 节；字段默认值即内置默认值。
    /// 类型公开，因为 <c>ModResources.Pxls(string, PxlsImportSettings)</c> 把它作为代码级覆盖参数暴露给模组作者。
    /// </summary>
    public sealed class PxlsImportSettings
    {
        /// <summary>每个 Unity 单位对应的像素数，传给原版 <c>PxlsLoader.loadCharacterASync</c>，缺省 64（与原版一致）。</summary>
        public float PixelsPerUnit = 64f;
        /// <summary>原样传给原版 <c>PxlsLoader.loadCharacterASync</c> 的 <c>autoFlipX</c>，缺省 <c>true</c>。</summary>
        public bool AutoFlipX = true;
        /// <summary>帧名怎么注册进原版全局帧表，缺省 <see cref="FrameNamePolicy.Prefixed"/>。</summary>
        public FrameNamePolicy FrameNamePolicy = FrameNamePolicy.Prefixed;

        /// <summary><c>null</c> 表示用默认前缀 <c>"&lt;modId&gt;/&lt;path&gt;/"</c>（需解析出资源 path 后才能算出，故不能写成常量）。</summary>
        public string FrameNamePrefix = null;
    }
}
