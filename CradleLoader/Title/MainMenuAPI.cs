using System;
using System.Collections.Generic;
using System.Linq;
using nel.title;
using UnityEngine;
using XX;
using CradleLoader.UI;

namespace CradleLoader.Title
{
    public class MainMenuAPI
    {
        // 术语约定：name 是调用方给出的按钮名称，key 是 ResolveKey(name) 之后的实际按钮键。
        // 所有以按钮为索引的字典一律用 key 存取，只有 buttonNames 保存原始 name。

        /// <summary>默认按钮名称与游戏内部按钮键的映射，用于保留原版按钮的原生行为。</summary>
        static readonly Dictionary<string, string> reservedKeyMap = new()
        {
            ["startgame"] = "&&btn_new_game",
            ["continue"] = "&&btn_continue",
            ["settings"] = "&&btn_option",
            ["quit"] = "&&btn_quit",
        };

        /// <summary>原版按钮的初始顺序；名称需与 <see cref="reservedKeyMap"/> 的键一致。</summary>
        static readonly string[] defaultButtonNames = ["startgame", "continue", "settings", "quit"];

        readonly List<string> buttonNames = [];
        readonly Dictionary<string, FnBtnBindings> callbacks = [];

        internal MainMenuAPI()
        {
            buttonNames.AddRange(defaultButtonNames);
        }

        /// <summary>将按钮名称解析为实际写入游戏按钮数组、参与本地化查找的键。</summary>
        public static string ResolveKey(string name)
        {
            return reservedKeyMap.TryGetValue(name, out string key) ? key : name;
        }

        /// <summary>在初始菜单添加按钮。名称不可与已有按钮重复（既不能与名称列表重复，也不能与解析后的按钮键重复）。</summary>
        /// <param name="name">按钮名称，可用本地序列化键</param>
        /// <param name="callback">点下按钮后的回调</param>
        /// <param name="insertIndex">添加位置，-1为在最后追加（默认为-1）</param>
        /// <exception cref="ArgumentException">当插入位置非法，或名称已存在时抛出；抛出时不做任何修改</exception>
        public void AddButton(string name, FnBtnBindings callback, int insertIndex = -1)
        {
            // 先全部校验，再修改：抛异常时按钮名称列表与回调表保持一致，不会留下只进了一半的按钮。
            if (insertIndex != -1 && (insertIndex < 0 || insertIndex > buttonNames.Count))
            {
                throw new ArgumentException("Illegal button insert position", nameof(insertIndex));
            }

            string key = ResolveKey(name);
            if (buttonNames.Contains(name) || callbacks.ContainsKey(key))
            {
                throw new ArgumentException($"A button named \"{name}\" already exists", nameof(name));
            }

            if (insertIndex == -1)
            {
                buttonNames.Add(name);
            }
            else
            {
                buttonNames.Insert(insertIndex, name);
            }
            callbacks.Add(key, callback);
        }

        /// <summary>在初始菜单删除按钮。原版内置按钮同样可以删除（删的是名称，它的原生回调不在本表内）。</summary>
        /// <param name="name">按钮名称，可用本地序列化键</param>
        /// <returns>返回true则名称确实存在并已移除，false则按钮不存在</returns>
        public bool RemoveButton(string name)
        {
            bool removed = buttonNames.Remove(name);
            callbacks.Remove(ResolveKey(name));
            return removed;
        }

        /// <summary>返回当前初始菜单按钮的副本；修改返回值不会影响已注册的按钮。</summary>
        /// <returns>按钮键名字符串</returns>
        public IEnumerable<string> GetCurrentButtonList()
        {
            return buttonNames.ToArray();
        }

        /// <summary>按当前注册顺序构建实际写入游戏按钮数组的键列表。</summary>
        internal string[] BuildButtonKeys()
        {
            return buttonNames.Select(ResolveKey).ToArray();
        }

        // ================== 顶部按钮换行布局 ==================
        /// <summary>根据按钮实际键取出注册的回调。</summary>
        internal bool TryGetCallback(string key, out FnBtnBindings callback)
        {
            return callbacks.TryGetValue(key, out callback);
        }

        // ================== 标题状态机集成 ==================
        // 每个"打开窗口"的按钮分配一个专属 STATE 哨兵值（负数），借用游戏状态机阻止标题菜单
        // 在窗口打开期间响应点击。切换必须走 changeState 方法本身而非直接写字段，因为按钮行
        // 隐藏/显示是 changeState 收尾动作的副作用。

        /// <summary>当前标题场景实例，由 Patch_SceneTitleTemp_initButtons 在场景初始化时写入。</summary>
        internal SceneTitleTemp Current { get; set; }

        readonly Dictionary<string, SceneTitleTemp.STATE> buttonStates = [];
        readonly Dictionary<string, Func<bool>> windowOpenCheckers = [];
        int nextStateSeed = -9000;

        /// <summary>当前处于"打开状态"的按钮解析键；null 表示菜单处于正常（TOP）状态。</summary>
        public string CurrentOpenButton { get; private set; }

        /// <summary>按下 ESC 且存在 <see cref="CurrentOpenButton"/> 时触发，参数为该按钮解析键。</summary>
        public event Action<string> Escaped;

        /// <summary>为一个"打开窗口"的按钮分配专属状态值；重复调用同一按钮是安全的（幂等）。</summary>
        /// <param name="name">按钮名称，规则与 <see cref="AddButton"/> 一致</param>
        public void AllocateButtonState(string name)
        {
            string key = ResolveKey(name);
            if (buttonStates.ContainsKey(key))
            {
                return;
            }

            buttonStates[key] = (SceneTitleTemp.STATE)nextStateSeed--;
        }

        /// <summary>切换到指定按钮的专属状态，并记录为当前打开的按钮；应在按钮回调即将打开窗口时调用。</summary>
        /// <param name="name">按钮名称，规则与 <see cref="AddButton"/> 一致</param>
        public void EnterButtonState(string name)
        {
            string key = ResolveKey(name);
            CurrentOpenButton = key;
            if (buttonStates.TryGetValue(key, out SceneTitleTemp.STATE value))
            {
                TrySetState(value);
            }
            ApplyCommandBarAndHint(key);
        }

        /// <summary>走原版"退出游戏"流程（与点标题菜单退出按钮同路径）。先清空 <see cref="CurrentOpenButton"/>，否则每帧的窗口关闭检查会把状态拨回 TOP、覆盖掉 QUIT；场景未初始化或切换失败时退化为直接调用 <c>IN.quitGame()</c>。</summary>
        public void QuitGame()
        {
            CurrentOpenButton = null;
            if (Current == null || !TrySetState(SceneTitleTemp.STATE.QUIT))
            {
                IN.quitGame();
            }
        }

        /// <summary>把标题状态机切回 TOP 并清空 <see cref="CurrentOpenButton"/>；窗口关闭方可随时调用。</summary>
        public void ReturnToTop()
        {
            CurrentOpenButton = null;
            // changeState(TOP) 已会隐藏 DsBlack 并恢复提示文本；不能再调用 ApplyCommandButton(false,false)，
            // 那会通过 remakeSumitCancelButton 把刚隐藏的 DsBlack 重新显示出来。
            TrySetState(SceneTitleTemp.STATE.TOP);
        }

        /// <summary>为指定按钮注册"窗口是否仍打开"的探测函数；未注册时视为始终打开（只能靠手动归位或 ESC）。</summary>
        public void SetWindowOpenChecker(string name, Func<bool> isOpen)
        {
            windowOpenCheckers[ResolveKey(name)] = isOpen;
        }

        internal bool IsCurrentWindowStillOpen()
        {
            if (CurrentOpenButton == null)
            {
                return true;
            }

            return !windowOpenCheckers.TryGetValue(CurrentOpenButton, out Func<bool> checker) || checker();
        }

        internal void RaiseEscaped()
        {
            if (CurrentOpenButton != null)
            {
                Escaped?.Invoke(CurrentOpenButton);
            }
        }

        /// <summary>判断玩家本帧是否触发了"取消"输入：ESC 任何时候都算；X 只在焦点不处于输入模式时算，见 <see cref="InputFocus"/>。</summary>
        public static bool IsCancelInputPressed()
        {
            return Input.GetKeyDown(KeyCode.Escape) || InputFocus.IsCancelKeyPressed();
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

        readonly Dictionary<string, TitleCommandBar.Side> submitConfigs = [];
        readonly Dictionary<string, TitleCommandBar.Side> cancelConfigs = [];
        readonly Dictionary<string, string> hintConfigs = [];

        Dictionary<string, TitleCommandBar.Side> ConfigsFor(bool submit) => submit ? submitConfigs : cancelConfigs;

        /// <summary>配置指定按钮的窗口打开期间，底部确定/取消按钮条中一侧的文案与点击回调（配置后默认可见）。</summary>
        /// <param name="name">按钮名称，规则与 <see cref="AddButton"/> 一致</param>
        /// <param name="submit">true 配置"确定"侧，false 配置"取消"侧</param>
        /// <param name="label">按钮文案</param>
        /// <param name="callback">点击回调</param>
        public void SetCommandButton(string name, bool submit, string label, FnBtnBindings callback)
        {
            string key = ResolveKey(name);
            ConfigsFor(submit)[key] = new TitleCommandBar.Side(label, callback, true);
            RefreshIfCurrent(key);
        }

        /// <summary>切换指定按钮已配置的确定/取消按钮条某一侧的显隐，不影响已登记的文案与回调。</summary>
        public void SetCommandButtonVisible(string name, bool submit, bool visible)
        {
            string key = ResolveKey(name);
            Dictionary<string, TitleCommandBar.Side> configs = ConfigsFor(submit);
            if (configs.TryGetValue(key, out TitleCommandBar.Side side))
            {
                configs[key] = new TitleCommandBar.Side(side.Label, side.Callback, visible);
                RefreshIfCurrent(key);
            }
        }

        /// <summary>移除指定按钮为确定/取消按钮条配置的某一侧内容，恢复为默认隐藏。</summary>
        public void ClearCommandButton(string name, bool submit)
        {
            string key = ResolveKey(name);
            ConfigsFor(submit).Remove(key);
            RefreshIfCurrent(key);
        }

        /// <summary>配置指定按钮的窗口打开期间，底部操作提示行显示的文本（可用 <see cref="KeyHint"/> 拼接键位图标）。</summary>
        public void SetOperationHint(string name, string hintText)
        {
            string key = ResolveKey(name);
            hintConfigs[key] = hintText;
            RefreshIfCurrent(key);
        }

        /// <summary>若指定按钮当前正是打开状态，立即重新应用其按钮条与提示行。</summary>
        void RefreshIfCurrent(string key)
        {
            if (CurrentOpenButton == key)
            {
                ApplyCommandBarAndHint(key);
            }
        }

        void ApplyCommandBarAndHint(string key)
        {
            // 没配置过的一侧取到 default，Visible 为 false，正好等于"该侧不显示"。
            submitConfigs.TryGetValue(key, out TitleCommandBar.Side submit);
            cancelConfigs.TryGetValue(key, out TitleCommandBar.Side cancel);
            hintConfigs.TryGetValue(key, out string hint);
            TitleCommandBar.Apply(Current, submit, cancel, hint);
        }
    }
}
