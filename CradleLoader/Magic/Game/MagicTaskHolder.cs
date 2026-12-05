using nel;

namespace CradleLoader.Magic.Game
{
    /// <summary>
    /// 一种自定义魔法在单个 <c>MGContainer</c> 里的 holder，每个容器一个实例，不做全局单例。
    /// 原版 <c>MGContainer.destruct</c> 会逐个调用 holder 的 <c>destruct</c>，共享实例会让先销毁的地图清掉另一张地图的状态。
    /// 正式态的运行状态由中间层接管，原版只负责提供和回收 <c>MagicItem</c>。
    /// </summary>
    internal sealed class MagicTaskHolder : MgFDHolder
    {
        private readonly MagicRegistration registration;
        private readonly MGContainer container;

        internal MagicTaskHolder(MagicRegistration registration, MGContainer container)
        {
            this.registration = registration;
            this.container = container;
        }

        public override bool run(MagicItem Mg, float fcnt) => MagicRuntimeHost.Run(registration, Mg, fcnt);

        /// <summary>
        /// 不使用原版绘制通道。表现走 CradleLoader 的 Drawing（Map 空间、地图生命周期），切图时自动回收。
        /// </summary>
        public override bool draw(MagicItem Mg, float fcnt) => true;

        /// <summary>
        /// 只装运行委托。绘制委托非空时 <c>MagicItem</c> 会建一个原版 <c>M2DrawBinder</c>，这里用不到。
        /// </summary>
        public override MagicItem initFunc(MagicItem Mg)
        {
            Mg.initFunc(FD_Run);
            return Mg;
        }

        public override MagicNotifiear GetNotifiear() => registration.NotifierTemplate;

        public override void destruct()
        {
            MagicRuntimeHost.DropContainer(container);
            base.destruct();
        }
    }
}
