using System;
using nel.gm;
using CradleLoader.EscMenu;

namespace CradleLoader.API
{
    /// <summary>
    /// 游戏内 ESC 菜单的一次打开，入口是 <c>CLAPI.Game.Menu</c> 与 <see cref="CLAPI.Game.Callbacks.GameMenuOpened"/> 事件
    /// （注意与菜单分类扩展注册表 <c>CLAPI.GameMenu</c> 区分，名字接近但不是一回事）。
    /// 同一个包装器覆盖"请求已接受但菜单尚未激活"到"已激活"的整个生命周期：底层 <c>UiGameMenu</c> 是复用单例，
    /// 激活前 <c>state</c> 仍是 <c>OFFLINE</c>，所以待处理阶段单独用一个标志位（<see cref="requestPending"/>）追踪。
    /// </summary>
    public sealed class GameMenu : GameInstance<UiGameMenu>
    {
        // ── 事件（处理函数的 sender 是这个实例）────────────────────────────────

        internal GameCallbackChannel<GameMenuClosedEventArgs> closedChannel;

        /// <summary>该菜单实例关闭完成后触发。</summary>
        public event EventHandler<GameMenuClosedEventArgs> Closed
        {
            add => Subscribe(ref closedChannel, value, "GameMenu.Closed");
            remove => closedChannel?.Remove(value);
        }

        static readonly InstanceTable<UiGameMenu, GameMenu> Table = new();

        /// <summary>请求已被 <c>menu_open = OPEN</c> 接受，但原版还没有真正调用 <c>activate()</c>。</summary>
        bool requestPending;

        GameMenu(UiGameMenu menu) : base(menu)
        {
        }

        internal static GameMenu Wrap(UiGameMenu native) => Table.Get(native, static n => new GameMenu(n));

        /// <summary>为一次刚被接受的打开请求取得（或复用）包装器，标记为"待激活"。</summary>
        internal static GameMenu WrapForPendingRequest(UiGameMenu native)
        {
            GameMenu menu = Table.Get(native, static n => new GameMenu(n));
            if (menu != null)
            {
                menu.requestPending = true;
            }

            return menu;
        }

        internal static GameMenu Peek(UiGameMenu native) => Table.Peek(native);

        internal static void Invalidate(UiGameMenu native) => Table.Invalidate(native);

        internal static void SweepMenus() => Table.Sweep();

        /// <summary>由 <c>UiGameMenu.activate()</c> 的 Harmony postfix 调用：请求真正兑现，转入"已激活"阶段。</summary>
        internal void ConfirmActivated() => requestPending = false;

        /// <summary>用状态而不是 Unity 销毁判定：菜单对象会被复用，销毁判定要等很久才为真。</summary>
        private protected override bool IsNativeAlive
            => native != null && (requestPending || native.state != UiGameMenu.STATE.OFFLINE);

        private protected override string Describe() => "GameMenu";

        /// <summary>判断该菜单当前是否可以处理输入。</summary>
        public bool CanHandleInput => Read(static m => m.general_button_handleable);

        /// <summary>获取或设置该菜单是否应退出当前分类。</summary>
        public bool ShouldQuitCategory
        {
            get => Read(static m => m.category_to_quit);
            set => Act(m => m.category_to_quit = value);
        }

        /// <summary>
        /// 获取或设置该菜单的输入处理开关。实际是游戏里的全局静态开关，关掉后记得开回来，
        /// 否则下一次打开的菜单也不响应输入。
        /// </summary>
        public bool IsInputHandlingEnabled
        {
            get => Read(static _ => UiGameMenu.handle);
            set => Act(_ => UiGameMenu.handle = value);
        }

        /// <summary>
        /// 关闭该菜单实例（<paramref name="immediate"/> 为真时跳过关闭动画）：待激活的包装器会取消尚未兑现的打开请求，
        /// 已激活的包装器走原版 <c>deactivate()</c> 流程。两种情况下包装器随后都失效。
        /// </summary>
        public void Close(bool immediate = false)
        {
            if (requestPending)
            {
                ThrowIfInvalid();
                CancelPendingRequest();
                return;
            }

            Act(m => m.deactivate(immediate));
        }

        /// <summary>
        /// 取消一次尚未激活的打开请求：只有在请求仍然待处理（原版还没抢先接管/激活）时才撤回
        /// <c>menu_open</c>，随后无条件让包装器失效——不管撤回是否发生，这次"请求→关闭"的生命周期都结束了。
        /// </summary>
        void CancelPendingRequest()
        {
            requestPending = false;

            nel.NelM2DBase m2d = GameBinding.NelM2D;
            if (m2d != null && m2d.menu_open_ == nel.NelM2DBase.MENU_OPEN.OPEN && !native.isActive())
            {
                m2d.menu_open = nel.NelM2DBase.MENU_OPEN.NONE;
            }

            Invalidate(native);
        }

        /// <summary>判断该菜单是否正在关闭。</summary>
        public bool IsClosing => Read(static m => m.isClosingGame());

        /// <summary>判断该菜单是否正在暂停世界运行。</summary>
        public bool IsStoppingWorld => Read(static m => GameMenuPauseRuntime.ShouldStopWorld(m));

        /// <summary>判断该菜单是否处于长椅菜单状态。</summary>
        public bool IsBenchMenuActive => Read(static m => m.isBenchMenuActive(false));

        /// <summary>判断该菜单是否正在编辑指定分类；<paramref name="categoryKey"/> 为游戏分类名，不分大小写，不认识时返回 <c>false</c>。</summary>
        public bool IsEditingCategory(string categoryKey)
            => Read(m => !string.IsNullOrEmpty(categoryKey)
                         && Enum.TryParse(categoryKey, true, out CATEG category)
                         && m.isEditState()
                         && m.edit_categ == category);
    }
}
