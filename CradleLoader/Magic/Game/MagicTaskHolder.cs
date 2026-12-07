using nel;

namespace CradleLoader.Magic.Game
{
    /// <summary>
    /// Holder of one custom magic kind in a single <c>MGContainer</c>; one instance per container, not a global singleton.
    /// Vanilla <c>MGContainer.destruct</c> calls <c>destruct</c> on each holder, so a shared instance would let the map destroyed first clear another map's state.
    /// Active-state runtime is taken over by the middle layer; vanilla only provides and recycles <c>MagicItem</c>.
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
        /// Does not use the vanilla draw channel. Visuals go through CradleLoader's Drawing (Map space, map lifetime) and are recycled on map change.
        /// </summary>
        public override bool draw(MagicItem Mg, float fcnt) => true;

        /// <summary>
        /// Installs only the run delegate. A non-null draw delegate makes <c>MagicItem</c> create a vanilla <c>M2DrawBinder</c>, which is not needed here.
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
