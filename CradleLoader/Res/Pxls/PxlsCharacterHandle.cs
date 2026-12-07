using System;
using PixelLiner;

namespace CradleLoader.Res.Pxls
{
    /// <summary>
    /// 模组加载的 PXLS 句柄。解析要跨帧完成，所以取用时立即返回句柄，结果看 <see cref="Ready"/>/<see cref="Faulted"/> 事件或 <see cref="IsReady"/>/<see cref="IsFaulted"/>。
    /// <see cref="Character"/>/<see cref="Image"/> 在就绪前为 <c>null</c>，不会提前拿到还没填好的纹理。
    /// </summary>
    public sealed class PxlsCharacterHandle
    {
        private readonly FrameNamePolicy framePolicy;
        private readonly string framePrefix;
        private Action<PxlsCharacterHandle> ready;
        private Action<PxlsCharacterHandle> faulted;

        /// <summary>这个 PXLS 的资源身份。</summary>
        public ResourceId Id { get; }

        /// <summary><c>PxlsLoader</c> 全局 title 字典里的键，见 <see cref="PxlsNaming.BuildTitle"/>。</summary>
        public string Title { get; }

        /// <summary>加载已完成，<see cref="Character"/>、<see cref="Image"/> 可用。</summary>
        public bool IsReady { get; private set; }
        /// <summary>加载已失败，原因见 <see cref="Error"/>；与 <see cref="IsReady"/> 不会同时为 <c>true</c>。</summary>
        public bool IsFaulted { get; private set; }
        /// <summary>加载失败的原因；没失败时为 <c>null</c>。</summary>
        public ResourceLoadException Error { get; private set; }
        /// <summary>这个 PXLS 引用的外部 PNG 贴图张数，就绪后才有值；0 表示贴图内嵌在 PXLS 里。</summary>
        public int ExternalTextureCount { get; private set; }

        /// <summary>未就绪为 <c>null</c>。</summary>
        public PxlCharacter Character { get; private set; }

        /// <summary>未就绪为 <c>null</c>。</summary>
        public XX.MImage Image { get; private set; }

        /// <summary>加载完成时调用；订阅时已经完成的话当场调用一次（同一路径的句柄是共用的，别人可能先加载好了）。</summary>
        public event Action<PxlsCharacterHandle> Ready
        {
            add
            {
                if (IsReady) Raise(value, nameof(Ready));
                else if (!IsFaulted) ready += value;
            }
            remove => ready -= value;
        }

        /// <summary>加载失败时调用；订阅时已经失败的话当场调用一次。</summary>
        public event Action<PxlsCharacterHandle> Faulted
        {
            add
            {
                if (IsFaulted) Raise(value, nameof(Faulted));
                else if (!IsReady) faulted += value;
            }
            remove => faulted -= value;
        }

        internal PxlsCharacterHandle(ResourceId id, string title, FrameNamePolicy framePolicy, string framePrefix)
        {
            Id = id;
            Title = title;
            this.framePolicy = framePolicy;
            this.framePrefix = framePrefix ?? "";
        }

        /// <summary>按名字取角色里的姿势；未就绪或没有这个姿势时返回 <c>null</c>。不要跨帧缓存返回值。</summary>
        public PxlPose GetPose(string name) => Character?.getPoseByName(name);

        /// <summary>按 <see cref="QualifiedFrameName"/> 从全局 <c>XX.MTRX.getPF</c> 取当前注册的帧；<see cref="FrameNamePolicy.None"/> 下恒返回 <c>null</c>。</summary>
        public PxlFrame GetFrame(string frameName) => XX.MTRX.getPF(QualifiedFrameName(frameName));

        /// <summary>裸帧名 → 实际注册进 <c>OMeshImages</c> 的键。</summary>
        public string QualifiedFrameName(string frameName) =>
            framePolicy == FrameNamePolicy.Prefixed ? framePrefix + frameName : frameName;

        internal void MarkReady(PxlCharacter character, XX.MImage image, int externalTextureCount)
        {
            Character = character;
            Image = image;
            ExternalTextureCount = externalTextureCount;
            IsReady = true;
            Action<PxlsCharacterHandle> callbacks = ready;
            ready = null;
            faulted = null;
            Raise(callbacks, nameof(Ready));
        }

        internal void MarkFaulted(ResourceLoadException error)
        {
            Error = error;
            IsFaulted = true;
            Action<PxlsCharacterHandle> callbacks = faulted;
            ready = null;
            faulted = null;
            Raise(callbacks, nameof(Faulted));
        }

        /// <summary>逐个调用；回调抛的异常只记日志，不影响其它回调和其它在途 PXLS 的收尾。</summary>
        private void Raise(Action<PxlsCharacterHandle> callbacks, string callbackName)
        {
            if (callbacks == null)
            {
                return;
            }

            foreach (Delegate callback in callbacks.GetInvocationList())
            {
                try
                {
                    ((Action<PxlsCharacterHandle>)callback)(this);
                }
                catch (Exception ex)
                {
                    CLAPI.Errors.Report(ex, $"running the {callbackName} callback of {Title}");
                }
            }
        }
    }
}
