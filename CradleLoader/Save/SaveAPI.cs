using System;

namespace CradleLoader.Save
{
    /// <summary>Mod save data, from <see cref="CLAPI.Save"/>; data classes are declared with <see cref="CLSaveDataAttribute"/>. To request a vanilla autosave use <c>CLAPI.Game.Save</c>.</summary>
    public sealed class SaveAPI
    {
        internal SaveAPI() { }

        /// <summary>
        /// Gets this run's instance of <typeparamref name="T"/>, never <c>null</c>. New game and load both replace it with a new instance,
        /// so do not cache it across runs: get it again in <c>CLAPI.Game.Callbacks.WorldStarted</c>, when the data has been read.
        /// Usable only after all plugins load and CradleLoader has scanned; mod packages get it in <c>OnDataLoaded</c> or later.
        /// </summary>
        /// <exception cref="InvalidOperationException"><typeparamref name="T"/> is not registered: the attribute is missing, the declaration is invalid (reason in the log), or the scan has not run yet.</exception>
        public T Get<T>() where T : class => SaveRuntime.Get<T>();
    }
}
