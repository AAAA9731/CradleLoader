using System;
using System.Collections.Generic;
using nel.title;
using XX;
using CradleLoader.Infra;

namespace CradleLoader.Title
{
    /// <summary>
    /// 标题画面主菜单按钮，从 <see cref="CLAPI.MainMenu"/> 取。普通按钮用 <see cref="AddButton"/>；
    /// 点下后打开窗口的按钮用 <see cref="AddWindowButton"/>，标题状态机、取消键、底部按钮条与提示行都由它接好。
    /// </summary>
    public sealed class MainMenuAPI
    {
        // 术语约定：name 是调用方给出的按钮名称，key 是 ResolveKey(name) 之后的实际按钮键。
        // 所有以按钮为索引的表一律用 key 存取。

        /// <summary>原版按钮的别名，解析到原版按钮键；用于重名检查（这些名字不能再拿来注册）。</summary>
        static readonly Dictionary<string, string> reservedKeyMap = new()
        {
            ["startgame"] = "&&btn_new_game",
            ["continue"] = "&&btn_continue",
            ["settings"] = "&&btn_option",
            ["quit"] = "&&btn_quit",
        };

        /// <summary>原版按钮键与初始顺序，同原版 <c>SceneTitleTemp.Atop_btn_keys</c>。</summary>
        static readonly string[] vanillaButtonKeys = ["&&btn_new_game", "&&btn_continue", "&&btn_option", "&&btn_quit"];

        /// <summary>原版按下标 0/1 写死了"新游戏""继续"（如进入菜单时的默认选中项），新按钮不能插在它们前面。</summary>
        const int FirstInsertableIndex = 2;

        readonly List<string> buttonKeys = [.. vanillaButtonKeys];
        readonly Dictionary<string, Action> callbacks = [];

        internal MainMenuAPI() { }

        /// <summary>在主菜单添加一个按钮。</summary>
        /// <param name="name">按钮名称；写 <c>&amp;&amp;key</c> 按当前语言显示（原版按钮也是这么写的），key 只能由字母、数字和下划线组成</param>
        /// <param name="onClick">点下按钮后的回调</param>
        /// <param name="insertIndex">插入位置，-1（默认）为追加到最后；否则取 2 到当前按钮数（不能插在原版写死的前两个按钮之前）</param>
        /// <exception cref="ArgumentException">名称为空</exception>
        /// <exception cref="ArgumentNullException"><paramref name="onClick"/> 为 null</exception>
        /// <exception cref="ArgumentOutOfRangeException">插入位置非法</exception>
        /// <exception cref="InvalidOperationException">与已登记的按钮或原版按钮重名</exception>
        public void AddButton(string name, Action onClick, int insertIndex = -1)
        {
            if (onClick == null)
            {
                throw new ArgumentNullException(nameof(onClick));
            }

            string key = ValidateNewButton(name, insertIndex);
            InsertButton(key, onClick, insertIndex);
        }

        /// <summary>
        /// 在主菜单添加一个点下后打开窗口的按钮。窗口打开期间标题菜单不响应点击，底部显示 <paramref name="window"/> 描述的确定/取消按钮条与提示行；
        /// 玩家按下游戏的取消键（跟随改键与手柄，打字时不算）或点"取消"时调用 <see cref="MainMenuWindow.OnCancel"/>；
        /// <see cref="MainMenuWindow.IsOpen"/> 变为 false 后菜单自动归位。
        /// </summary>
        /// <param name="name">按钮名称，规则同 <see cref="AddButton"/></param>
        /// <param name="window">窗口描述</param>
        /// <param name="insertIndex">插入位置，规则同 <see cref="AddButton"/></param>
        /// <exception cref="ArgumentNullException"><paramref name="window"/> 为 null</exception>
        /// <exception cref="ArgumentException">同 <see cref="AddButton"/></exception>
        /// <exception cref="ArgumentOutOfRangeException">同 <see cref="AddButton"/></exception>
        /// <exception cref="InvalidOperationException">同 <see cref="AddButton"/></exception>
        public void AddWindowButton(string name, MainMenuWindow window, int insertIndex = -1)
        {
            if (window == null)
            {
                throw new ArgumentNullException(nameof(window));
            }

            string key = ValidateNewButton(name, insertIndex);
            windows.Add(key, new WindowEntry(window, (SceneTitleTemp.STATE)nextStateSeed--));
            InsertButton(key, () => OpenWindow(key), insertIndex);
        }

        /// <summary>将按钮名称解析为实际写入游戏按钮数组、参与本地化查找的键。</summary>
        static string ResolveKey(string name)
        {
            return reservedKeyMap.TryGetValue(name, out string key) ? key : name;
        }

        /// <summary>先全部校验再改：抛异常时不留下只登记了一半的按钮。返回解析后的按钮键。</summary>
        string ValidateNewButton(string name, int insertIndex)
        {
            if (string.IsNullOrEmpty(name))
            {
                throw new ArgumentException("Main menu button name cannot be empty", nameof(name));
            }

            if (insertIndex != -1 && (insertIndex < FirstInsertableIndex || insertIndex > buttonKeys.Count))
            {
                string message = $"Main menu button \"{name}\" has an illegal insert index {insertIndex}; "
                                 + $"use -1 to append or {FirstInsertableIndex}..{buttonKeys.Count}.";
                Errors.ErrorLog.ReportContent(null, $"[CradleLoader] {message} The button was not added.");
                throw new ArgumentOutOfRangeException(nameof(insertIndex), insertIndex, message);
            }

            string key = ResolveKey(name);
            if (buttonKeys.Contains(key))
            {
                string message = $"A main menu button named \"{name}\" already exists.";
                Errors.ErrorLog.ReportContent(null, $"[CradleLoader] {message} The button was not added.");
                throw new InvalidOperationException(message);
            }

            return key;
        }

        void InsertButton(string key, Action onClick, int insertIndex)
        {
            if (insertIndex == -1)
            {
                buttonKeys.Add(key);
            }
            else
            {
                buttonKeys.Insert(insertIndex, key);
            }
            callbacks.Add(key, onClick);
        }

        /// <summary>按当前注册顺序构建实际写入游戏按钮数组的键列表。</summary>
        internal string[] BuildButtonKeys()
        {
            return buttonKeys.ToArray();
        }

        /// <summary>根据按钮实际键取出注册的回调。</summary>
        internal bool TryGetCallback(string key, out Action callback)
        {
            return callbacks.TryGetValue(key, out callback);
        }

        // ================== 标题状态机集成 ==================
        // 每个"打开窗口"的按钮分配一个专属 STATE 哨兵值（负数），借用游戏状态机阻止标题菜单
        // 在窗口打开期间响应点击。切换必须走 changeState 方法本身而非直接写字段，因为按钮行
        // 隐藏/显示是 changeState 收尾动作的副作用。

        /// <summary>一个窗口按钮登记的窗口描述与专属状态值。</summary>
        readonly struct WindowEntry
        {
            internal WindowEntry(MainMenuWindow window, SceneTitleTemp.STATE state)
            {
                Window = window;
                State = state;
            }

            internal MainMenuWindow Window { get; }

            internal SceneTitleTemp.STATE State { get; }
        }

        readonly Dictionary<string, WindowEntry> windows = [];
        int nextStateSeed = -9000;

        /// <summary>当前标题场景实例，由 Patch_SceneTitleTemp_initButtons 在场景初始化时写入。</summary>
        internal SceneTitleTemp Current { get; set; }

        /// <summary>当前处于"打开状态"的按钮键；null 表示菜单处于正常（TOP）状态。</summary>
        internal string CurrentOpenButton { get; private set; }

        /// <summary>按钮条是否被 <see cref="SuppressCommandBar"/> 临时收起，以及收起期间的提示行。</summary>
        bool commandBarSuppressed;
        string suppressedHint;

        /// <summary>窗口按钮的点击回调：切到专属状态、显示按钮条与提示行，再打开窗口。</summary>
        void OpenWindow(string key)
        {
            WindowEntry entry = windows[key];
            CurrentOpenButton = key;
            commandBarSuppressed = false;
            suppressedHint = null;
            TrySetState(entry.State);
            ApplyCommandBarAndHint();

            // 抛出的异常由按钮点击分发处上报；窗口没打开的话下一帧 IsOpen 为 false，菜单自动归位。
            entry.Window.Open();
        }

        /// <summary>由 <c>Patch_SceneTitleTemp_runIRD</c> 在窗口打开期间每帧调用：窗口已关就归位，否则把取消键转给窗口。</summary>
        internal void PollOpenWindow()
        {
            if (CurrentOpenButton == null || !windows.TryGetValue(CurrentOpenButton, out WindowEntry entry))
            {
                return;
            }

            MainMenuWindow window = entry.Window;
            string key = CurrentOpenButton;

            // 探测抛异常按"已关"处理：否则每帧都抛，菜单也永远回不来。
            if (!CLAPI.Errors.Guard(window.IsOpen, false, $"checking whether the window of main menu button \"{key}\" is open"))
            {
                ReturnToTop();
                return;
            }

            if (IsCancelInputPressed())
            {
                CLAPI.Errors.Guard(window.OnCancel, $"the cancel handler of main menu button \"{key}\"");
            }
        }

        /// <summary>
        /// 玩家本帧是否按下了取消：用原版标题菜单同款的 <c>IN.isCancelPD()</c>（键盘 X / Esc 与手柄，跟随改键），
        /// 焦点处于文字输入模式时不算，见 <see cref="InputFocus"/>；CUI 确认框开着（或这一帧刚用掉取消键）时也不算，取消键归确认框。
        /// </summary>
        static bool IsCancelInputPressed()
        {
            return !InputFocus.IsTyping && !UI.CuiDialog.HoldsCancel && IN.isCancelPD();
        }

        /// <summary>走原版"退出游戏"流程（与点标题菜单退出按钮同路径）。先清空 <see cref="CurrentOpenButton"/>，否则每帧的窗口关闭检查会把状态拨回 TOP、覆盖掉 QUIT；场景未初始化或切换失败时退化为直接调用 <c>IN.quitGame()</c>。</summary>
        internal void QuitGame()
        {
            CurrentOpenButton = null;
            if (Current == null || !TrySetState(SceneTitleTemp.STATE.QUIT))
            {
                IN.quitGame();
            }
        }

        /// <summary>把标题状态机切回 TOP 并清空 <see cref="CurrentOpenButton"/>。</summary>
        internal void ReturnToTop()
        {
            CurrentOpenButton = null;
            commandBarSuppressed = false;
            suppressedHint = null;
            // changeState(TOP) 已会隐藏 DsBlack 并恢复提示文本；不能再调用 remakeSumitCancelButton(false,false)，
            // 那会把刚隐藏的 DsBlack 重新显示出来。
            TrySetState(SceneTitleTemp.STATE.TOP);
        }

        /// <summary>切换标题状态机；返回是否真的切成功（场景未初始化或 changeState 抛异常都算失败）。</summary>
        bool TrySetState(SceneTitleTemp.STATE state)
        {
            if (Current == null)
            {
                return false;
            }

            try
            {
                Current.changeState(state);
                return true;
            }
            catch (Exception ex)
            {
                Plugin.Logger.LogWarning($"[CradleLoader] SceneTitleTemp.changeState call failed; ignored: {ex.Message}");
                return false;
            }
        }

        // ================== 确定/取消按钮条 + 操作提示行（场景侧见 TitleCommandBar） ==================

        /// <summary>
        /// 临时收起当前窗口的底部按钮条，提示行改为 <paramref name="hint"/>（显示用文本，不再解析）；
        /// 用于窗口内再弹出自带按钮的确认框，避免两对按钮并排。<see cref="RestoreCommandBar"/> 恢复，窗口关闭时自动恢复。
        /// </summary>
        internal void SuppressCommandBar(string hint)
        {
            if (CurrentOpenButton == null)
            {
                return;
            }

            commandBarSuppressed = true;
            suppressedHint = hint;
            ApplyCommandBarAndHint();
        }

        /// <summary>恢复被 <see cref="SuppressCommandBar"/> 收起的按钮条与提示行。</summary>
        internal void RestoreCommandBar()
        {
            if (!commandBarSuppressed)
            {
                return;
            }

            commandBarSuppressed = false;
            suppressedHint = null;
            if (CurrentOpenButton != null)
            {
                ApplyCommandBarAndHint();
            }
        }

        /// <summary>按当前打开的窗口显示按钮条与提示行；文案此刻才解析，跟随玩家可能已切换的语言。</summary>
        void ApplyCommandBarAndHint()
        {
            if (CurrentOpenButton == null || !windows.TryGetValue(CurrentOpenButton, out WindowEntry entry))
            {
                return;
            }

            if (commandBarSuppressed)
            {
                // default 的 Visible 为 false，两侧都不显示。
                TitleCommandBar.Apply(Current, default, default, suppressedHint);
                return;
            }

            MainMenuWindow window = entry.Window;
            string submitText = window.OnSubmit != null
                ? CLAPI.Localization.Text(window.SubmitLabel ?? MainMenuWindow.DefaultSubmitLabel)
                : null;
            string cancelText = window.HideCancelButton
                ? null
                : CLAPI.Localization.Text(window.CancelLabel ?? MainMenuWindow.DefaultCancelLabel);

            TitleCommandBar.Side submit = submitText != null ? new TitleCommandBar.Side(submitText, window.OnSubmit, true) : default;
            TitleCommandBar.Side cancel = cancelText != null ? new TitleCommandBar.Side(cancelText, window.OnCancel, true) : default;
            string hint = window.Hint != null ? CLAPI.Localization.Text(window.Hint) : DefaultHint(submitText, cancelText);
            TitleCommandBar.Apply(Current, submit, cancel, hint);
        }

        /// <summary>按显示的确定/取消按钮拼出提示行（键位图标 + 按钮文案）。</summary>
        static string DefaultHint(string submitText, string cancelText)
        {
            string submitHint = submitText != null ? $"{KeyHint.Submit} {submitText}   " : "";
            string cancelHint = cancelText != null ? $"{KeyHint.Cancel} {cancelText}" : "";
            return submitHint + cancelHint;
        }
    }
}
