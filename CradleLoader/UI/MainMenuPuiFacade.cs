using System;
using CradleLoader.Title;

namespace CradleLoader.UI
{
    /// <summary>
    /// 把主菜单按钮 API（<see cref="CLAPI.MainMenu"/>）与 PUI 窗口/状态机绑定起来，
    /// 让业务代码直接「注册按钮 -&gt; 点击后打开 PUI」，标题状态机的进入/退出由 <see cref="MainMenuAPI.AddWindowButton"/> 负责。
    /// 文案参数与 <see cref="MainMenuWindow"/> 的同名属性一样，在显示时才解析（可写 <c>&amp;&amp;key</c>）。
    /// </summary>
    public sealed class MainMenuPuiFacade
    {
        internal MainMenuPuiFacade() { }

        /// <summary>
        /// 在主菜单添加一个按钮，点击后显示指定名称的 PUI，或驱动指定名称的 PUI 状态机（图）；
        /// 先按 PUI 名解析，再按图名解析，两者都没有则抛出。
        /// </summary>
        /// <param name="name">按钮名称，规则与 <see cref="MainMenuAPI.AddButton"/> 一致</param>
        /// <param name="puiOrGraphName">目标 PUI 的 <see cref="IPUI.Name"/>，或目标图（.cuisln）的名字；需已完成注册</param>
        /// <param name="insertIndex">添加位置，规则与 <see cref="MainMenuAPI.AddButton"/> 一致</param>
        /// <param name="submitLabel">底部确定按钮文案；为 null（默认）则不显示确定按钮</param>
        /// <param name="onSubmit">确定按钮点击回调，仅在 <paramref name="submitLabel"/> 非 null 时使用</param>
        /// <param name="cancelLabel">底部取消按钮文案；默认为游戏自带的"取消"，传 null 则不显示取消按钮</param>
        /// <param name="onCancel">取消回调；为 null（默认）则关闭当前 PUI 窗口 / 状态机</param>
        /// <param name="hint">底部操作提示行文本；为 null（默认）则按是否配置了确定/取消给出对应默认提示</param>
        public void AddButton(
            string name,
            string puiOrGraphName,
            int insertIndex = -1,
            string submitLabel = null,
            Action onSubmit = null,
            string cancelLabel = MainMenuWindow.DefaultCancelLabel,
            Action onCancel = null,
            string hint = null)
        {
            if (string.IsNullOrEmpty(puiOrGraphName))
            {
                throw new ArgumentException("PUI / state machine name cannot be empty", nameof(puiOrGraphName));
            }

            if (UIAPI.Pui.TryGet(puiOrGraphName, out PUIRuntime pui))
            {
                AddButton(name, pui, insertIndex, submitLabel, onSubmit, cancelLabel, onCancel, hint);
                return;
            }

            if (UIAPI.Pui.TryGetGraph(puiOrGraphName, out _))
            {
                AddButton(name, UIAPI.Pui.GetDefaultSolution(puiOrGraphName), insertIndex, submitLabel, onSubmit, cancelLabel, onCancel, hint);
                return;
            }

            throw new ArgumentException($"\"{puiOrGraphName}\" is neither a registered PUI nor a registered PUI state machine (graph)", nameof(puiOrGraphName));
        }

        /// <summary>在主菜单添加一个按钮，点击后显示指定的 PUI 运行时实例。</summary>
        /// <param name="name">按钮名称，规则与 <see cref="MainMenuAPI.AddButton"/> 一致</param>
        /// <param name="pui">要展示的 PUI 运行时实例</param>
        /// <param name="insertIndex">添加位置，规则与 <see cref="MainMenuAPI.AddButton"/> 一致</param>
        /// <param name="submitLabel">底部确定按钮文案；为 null（默认）则不显示确定按钮</param>
        /// <param name="onSubmit">确定按钮点击回调，仅在 <paramref name="submitLabel"/> 非 null 时使用</param>
        /// <param name="cancelLabel">底部取消按钮文案；默认为游戏自带的"取消"，传 null 则不显示取消按钮</param>
        /// <param name="onCancel">取消键与取消按钮的回调；为 null（默认）则关闭当前 PUI 窗口</param>
        /// <param name="hint">底部操作提示行文本；为 null（默认）则按是否配置了确定/取消给出对应默认提示</param>
        public void AddButton(
            string name,
            PUIRuntime pui,
            int insertIndex = -1,
            string submitLabel = null,
            Action onSubmit = null,
            string cancelLabel = MainMenuWindow.DefaultCancelLabel,
            Action onCancel = null,
            string hint = null)
        {
            if (pui == null)
            {
                throw new ArgumentNullException(nameof(pui));
            }

            AddButtonCore(
                name,
                isShown: () => pui.State == PUIState.Shown,
                show: () => pui.Show(),
                defaultCancel: () => pui.Hide(),
                cancelInputHandledByWindow: false,
                insertIndex, submitLabel, onSubmit, cancelLabel, onCancel, hint);
        }

        /// <summary>
        /// 在主菜单添加一个按钮，点击后驱动指定的 PUI 状态机（图）：打开即 <see cref="PUISolution.Start"/>。
        /// 关闭/取消不会强制 <see cref="PUISolution.Stop"/> 整张图，而是走图内 Cancel 边，交由图自身决定
        /// 退一级还是退出；需要强制整图退出可自行传入 <paramref name="onCancel"/> 覆盖默认行为。
        /// 取消键由状态机自己处理（见 <see cref="PUISolution.CancelTriggerKey"/>），<paramref name="onCancel"/> 只管底部取消按钮。
        /// </summary>
        /// <param name="name">按钮名称，规则与 <see cref="MainMenuAPI.AddButton"/> 一致</param>
        /// <param name="solution">要驱动的 PUI 状态机实例</param>
        /// <param name="insertIndex">添加位置，规则与 <see cref="MainMenuAPI.AddButton"/> 一致</param>
        /// <param name="submitLabel">底部确定按钮文案；为 null（默认）则不显示确定按钮</param>
        /// <param name="onSubmit">确定按钮点击回调，仅在 <paramref name="submitLabel"/> 非 null 时使用</param>
        /// <param name="cancelLabel">底部取消按钮文案；默认为游戏自带的"取消"，传 null 则不显示取消按钮</param>
        /// <param name="onCancel">取消按钮点击回调；为 null（默认）则在当前节点触发一次 <see cref="PUISolution.CancelTriggerKey"/></param>
        /// <param name="hint">底部操作提示行文本；为 null（默认）则按是否配置了确定/取消给出对应默认提示</param>
        public void AddButton(
            string name,
            PUISolution solution,
            int insertIndex = -1,
            string submitLabel = null,
            Action onSubmit = null,
            string cancelLabel = MainMenuWindow.DefaultCancelLabel,
            Action onCancel = null,
            string hint = null)
        {
            if (solution == null)
            {
                throw new ArgumentNullException(nameof(solution));
            }

            AddButtonCore(
                name,
                isShown: () => solution.Current != null && solution.Current.State == PUIState.Shown,
                show: () => solution.Start(),
                defaultCancel: () => solution.Fire(solution.CurrentNodeKey, PUISolution.CancelTriggerKey),
                cancelInputHandledByWindow: true,
                insertIndex, submitLabel, onSubmit, cancelLabel, onCancel, hint);
        }

        /// <param name="cancelInputHandledByWindow">打开的东西自己处理取消键时为 true，主菜单不再重复转发。</param>
        private static void AddButtonCore(
            string name,
            Func<bool> isShown,
            Action show,
            Action defaultCancel,
            bool cancelInputHandledByWindow,
            int insertIndex,
            string submitLabel,
            Action onSubmit,
            string cancelLabel,
            Action onCancel,
            string hint)
        {
            var window = new MainMenuWindow(show, isShown, onCancel ?? defaultCancel)
            {
                // 给了确定文案就显示确定按钮，没给回调时点了什么也不做。
                OnSubmit = submitLabel != null ? onSubmit ?? (() => { }) : null,
                SubmitLabel = submitLabel,
                CancelLabel = cancelLabel,
                Hint = hint,
                HideCancelButton = cancelLabel == null,
                CancelInputHandledByWindow = cancelInputHandledByWindow,
            };

            CLAPI.MainMenu.AddWindowButton(name, window, insertIndex);
        }

        /// <summary>
        /// 在主菜单添加一个按钮，点击后显示指定的 PUI 实例；若该实例尚未按名字注册会自动注册。
        /// </summary>
        /// <param name="name">按钮名称，规则与 <see cref="MainMenuAPI.AddButton"/> 一致</param>
        /// <param name="pui">要展示的 PUI 实例</param>
        /// <param name="insertIndex">添加位置，规则与 <see cref="MainMenuAPI.AddButton"/> 一致</param>
        /// <returns>该 PUI 对应的运行时实例</returns>
        public PUIRuntime AddButton(string name, IPUI pui, int insertIndex = -1)
        {
            if (pui == null)
            {
                throw new ArgumentNullException(nameof(pui));
            }

            PUIRuntime runtime = UIAPI.Pui.IsRegistered(pui.Name)
                ? UIAPI.Pui.Get(pui.Name)
                : UIAPI.Pui.Register(pui);

            AddButton(name, runtime, insertIndex);
            return runtime;
        }
    }
}
