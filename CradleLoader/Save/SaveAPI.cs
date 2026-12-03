using System;

namespace CradleLoader.Save
{
    /// <summary>模组存档数据，从 <see cref="CLAPI.Save"/> 取；数据类用 <see cref="CLSaveDataAttribute"/> 声明。请求原版自动存档用 <c>CLAPI.Game.Save</c>。</summary>
    public sealed class SaveAPI
    {
        internal SaveAPI() { }

        /// <summary>
        /// 取 <typeparamref name="T"/> 在这一局的实例，不会是 <c>null</c>。新游戏和读档都会换成新实例，
        /// 不要跨局缓存：在 <c>CLAPI.Game.Callbacks.WorldStarted</c> 里重新取，那时数据已经读好。
        /// 所有插件加载完、CradleLoader 扫描之后才能用；模组包在 <c>OnDataLoaded</c> 里或之后取。
        /// </summary>
        /// <exception cref="InvalidOperationException"><typeparamref name="T"/> 没有登记：没标特性、声明不合格（原因在日志里），或者还没扫描。</exception>
        public T Get<T>() where T : class => SaveRuntime.Get<T>();
    }
}
