using System;
using PixelLiner;

namespace CradleLoader.Res.Pxls
{
    /// <summary>
    /// 借用一个原版 PXLS 的只读句柄。<see cref="PxlsCharacterHandle"/> 是 CradleLoader 自己加载、自己释放的模组资源；这个只把原版当前加载着的 <see cref="PxlCharacter"/> 投影出来。
    /// 每次读 <see cref="Character"/>、<see cref="Image"/>、<see cref="IsReady"/> 都重新查原版字典：原版按需加载、也会卸载，借用时还没加载的资源，之后读到的就是加载好的。
    /// 释放本句柄只撤销这次借用，不调用 <c>disposeCharacter</c> 或 <c>releaseMI</c>，原版对象的生命周期归游戏管。
    /// </summary>
    public sealed class GamePxlsLease
    {
        private bool released;
        private PxlCharacter character;
        private XX.MImage image;

        /// <summary>借用的原版 PXLS 标识。</summary>
        public GamePxlsId Id { get; }

        /// <summary>最近一次命中的 <c>PxlsLoader</c> title，诊断时能看出命中的是哪个键；还没命中过时为 <c>null</c>。</summary>
        public string Title { get; internal set; }

        /// <summary>原版当前加载着的角色；还没加载、已被原版卸载或借用已撤销时为 <c>null</c>。</summary>
        public PxlCharacter Character
        {
            get
            {
                GamePxlsBridge.Refresh(this);
                return character;
            }
        }

        /// <summary>原版给这个角色建好的 MImage；原版还没建时为 <c>null</c>。</summary>
        public XX.MImage Image
        {
            get
            {
                GamePxlsBridge.Refresh(this);
                return image;
            }
        }

        /// <summary>原版当前是否已加载这个角色，即 <see cref="Character"/> 不为 <c>null</c>；每次读取都重新查。</summary>
        public bool IsReady => Character != null;

        /// <summary>借用已经撤销；此后 <see cref="IsReady"/> 恒为 false。</summary>
        public bool IsReleased => released;

        internal GamePxlsLease(GamePxlsId id) => Id = id;

        internal void Bind(PxlCharacter character, XX.MImage image)
        {
            if (released)
                return;

            this.character = character;
            this.image = image;
        }

        /// <summary>按名字取原版角色里的姿势；未就绪或没有这个姿势时返回 <c>null</c>。不要跨帧缓存返回值。</summary>
        public PxlPose GetPose(string name) => Character?.getPoseByName(name);

        /// <summary>按原版帧名从全局帧表取帧，未就绪时返回 <c>null</c>。原版帧名直接就是全局键，不像模组资源那样需要加前缀。</summary>
        public PxlFrame GetFrame(string frameName) => IsReady ? XX.MTRX.getPF(frameName) : null;

        /// <summary>
        /// 撤销借用。幂等；只把本句柄对原版对象的引用置空，不动原版自己的引用计数。
        /// </summary>
        public void Release()
        {
            if (released)
                return;

            released = true;
            character = null;
            image = null;
            GamePxlsBridge.Forget(this);
        }

        public override string ToString()
        {
            if (released)
                return $"{Id} (released)";

            return IsReady ? $"{Id} (ready)" : $"{Id} (loading)";
        }
    }
}
