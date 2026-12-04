using System;
using CradleLoader.Infra;
using CradleLoader.Localization;
using CradleLoader.Loader.Packages;
using CradleLoader.Title;
using CradleLoader.UI;
using nel;
using XX;

namespace CradleLoader.Loader
{
    /// <summary>标题菜单"设置"按钮后的"CradleLoader"模组管理页：列出 <c>Mods/</c> 下各模组包的启停状态并可切换。界面由 <c>ModManager.cui</c> 描述（生成类 <see cref="MODMANAGER"/>），数据和逻辑在 <see cref="ModManagerViewModel"/>。启停改动只缓存在内存里，点"确定"才改名落盘并重启游戏；"取消"放弃改动。</summary>
    internal static class CLManagementUI
    {
        /// <summary>按钮键就是产品名的 <c>&amp;&amp;key</c>：原版按钮经 <c>TX.getTX</c> 查表，由 <see cref="Localization.Patch.Patch_TX_getTX"/> 按当前语言给出产品名（中文为"摇篮模组"）。</summary>
        const string ButtonName = CLStrings.Name;

        /// <summary>确认窗弹着时的操作提示行：此刻取消键的含义是"退回列表"。每次用时现拼，玩家可能随时在标题画面换语言。</summary>
        static string PromptHint =>
            $"{KeyHint.Cancel} {CLAPI.Localization.Text(ModManagerStrings.CmdBack)}";

        /// <summary>页面实例，第一次打开时建出来，之后复用（视图模型跟着留着）。</summary>
        static MODMANAGER cui;

        /// <summary>页面的运行时：显示、隐藏、构建都经它。</summary>
        static CUIRuntime runtime;

        /// <summary>"需要重启"确认框；没弹过或已经关掉时为 null 或 <see cref="CuiDialogHandle.IsOpen"/> 为 false。</summary>
        static CuiDialogHandle prompt;

        static bool isOpen;

        /// <summary>登记标题菜单入口按钮；<c>insertIndex: 3</c> 把它放在"设置"后面，与其它模组何时注册按钮无关。</summary>
        internal static void RegisterButton()
        {
            // 文案传本地化键，由主菜单在显示时解析，跟随玩家可能已切换的语言；提示行按这两个按钮自动拼出。
            CLAPI.MainMenu.AddWindowButton(ButtonName, new MainMenuWindow(Open, () => isOpen, OnCancel)
            {
                OnSubmit = RequestApply,
                SubmitLabel = ModManagerStrings.CmdSubmit,
                CancelLabel = ModManagerStrings.CmdCancel,
            }, insertIndex: 3);
        }

        /// <summary>取消键与底部"取消"按钮。确认窗弹着时只作用于确认窗本身（此时底部按钮条已收起，只可能是取消键），不越过它去关页面。</summary>
        static void OnCancel()
        {
            if (prompt?.IsOpen == true)
            {
                prompt.Close();
                BackToList();
                return;
            }

            CancelAll();
        }

        /// <summary>第一次打开时建出页面；每次打开都从磁盘现状重新开始，不继承上次被放弃的改动。</summary>
        static void Open()
        {
            if (cui == null)
            {
                cui = new MODMANAGER();
                runtime = new CUIRuntime(cui);
            }

            cui.ViewModel.Reset();
            runtime.Show();
            isOpen = true;
        }

        /// <summary>底部"确定"：有要重启才生效的改动（含之前确定时已经改好名的）就弹确认窗，否则直接关页面。</summary>
        static void RequestApply()
        {
            if (cui.ViewModel.RestartCount == 0)
            {
                Close();
                return;
            }

            ShowRestartPrompt();
        }

        /// <summary>底部"取消"（以及取消键）：无条件放弃本次全部改动并关页面，不反问。</summary>
        static void CancelAll()
        {
            cui.ViewModel.Reset();
            Close();
        }

        static void Close()
        {
            prompt?.Close();
            prompt = null;

            // 搜索留到下次打开会让玩家对着半过滤的列表发懵。
            cui.ViewModel.Query = "";
            if (runtime.State == CUIState.Shown)
            {
                runtime.Hide();
            }

            isOpen = false;

            // 不必通知主菜单：它每帧探测 IsOpen，isOpen 变 false 后自动归位（按钮条也随之恢复）。
        }

        /// <summary>弹出确认框前收起主列表（确认框只拦住自己，下面的按钮仍能点），并把底部按钮条收起，只留确认框自己的两个按钮。</summary>
        static void ShowRestartPrompt()
        {
            runtime.Hide();
            CLAPI.MainMenu.SuppressCommandBar(PromptHint);

            prompt = CuiDialog.Confirm(
                string.Format(CLAPI.Localization.Text(ModManagerStrings.PromptMessage), cui.ViewModel.RestartCount),
                ConfirmRestartPrompt,
                BackToList,
                ModManagerStrings.PromptConfirm,
                ModManagerStrings.PromptCancel);
        }

        /// <summary>确认框"确定"：把缓存的改动落到磁盘，成功就关页面并退出游戏。</summary>
        static void ConfirmRestartPrompt()
        {
            if (!cui.ViewModel.ApplyPending())
            {
                // 有改名失败的：不能吞掉错误退出游戏，退回列表把失败原因展示出来，让玩家能重试。
                BackToList();
                return;
            }

            Close();
            CLAPI.MainMenu.QuitGame();
        }

        /// <summary>收起确认框之后把主列表和底部按钮条放回来（确认框"取消"也走这里，缓存的改动原样留着）。</summary>
        static void BackToList()
        {
            CLAPI.MainMenu.RestoreCommandBar();
            runtime.Show();
        }

        /// <summary>列表行与详情浮窗共用的标题：展示名，有版本号时后缀 <c>  v版本</c>。</summary>
        internal static string Headline(ModPackage package)
        {
            return package.Version == null ? package.Name : $"{package.Name}  v{package.Version}";
        }

        /// <summary>本次启动没加载上、需要向玩家说明原因的状态；单纯禁用不算，那是玩家自己关的。</summary>
        internal static bool HasProblem(ModPackage package)
        {
            return package.State is ModPackageState.Invalid
                or ModPackageState.Failed or ModPackageState.NotLoaded;
        }
    }
}
