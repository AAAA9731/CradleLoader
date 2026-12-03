using nel;
using nel.gm;
using CradleLoader.API;

namespace CradleLoader.EscMenu
{
    /// <summary>
    /// <see cref="GameMenuAPI.SetWorldPause"/> 的运行时内核：跟踪 PauseMem/ResumeMem 的归属。
    /// 只在 Unity 主线程读写。
    /// 自定义策略依赖两个转译补丁都生效（见 <see cref="PatchesComplete"/>）：只有一个生效时打开与关闭无法配对，
    /// 此时整个类退回原版行为（见 <see cref="CustomPauseEnabled"/>）。
    /// </summary>
    internal static class GameMenuPauseRuntime
    {
        /// <summary>标识 <see cref="ReportPatchApplied"/> 汇报的是哪一个 Harmony 转译补丁。</summary>
        internal enum PatchTarget
        {
            Activate,
            Deactivate
        }

        /// <summary><c>UiGameMenu.activate()</c> 里的转译补丁是否成功找到并替换了它的目标调用。</summary>
        internal static bool ActivatePatchApplied { get; private set; }

        /// <summary><c>UiGameMenu.deactivate()</c> 里的转译补丁是否成功找到并替换了它的目标调用。</summary>
        internal static bool DeactivatePatchApplied { get; private set; }

        /// <summary>由对应的转译补丁在成功替换目标调用后回报，供 <see cref="PatchesComplete"/> 判断两个补丁是否都生效。</summary>
        internal static void ReportPatchApplied(PatchTarget target)
        {
            switch (target)
            {
                case PatchTarget.Activate:
                    ActivatePatchApplied = true;
                    break;
                case PatchTarget.Deactivate:
                    DeactivatePatchApplied = true;
                    break;
            }
        }

        /// <summary>两个转译补丁都已生效，自定义策略才能成立：打开与关闭必须成对，否则要么世界一直停着，要么打开与关闭走的逻辑不一致。</summary>
        internal static bool PatchesComplete => ActivatePatchApplied && DeactivatePatchApplied;

        /// <summary>已经为"补丁不完整"记过一条警告，之后不再重复记。</summary>
        static bool incompleteWarned;

        /// <summary>
        /// 自定义暂停策略是否启用，即 <see cref="PatchesComplete"/>。不完整时返回 false，所有入口都退回原版行为，
        /// 并且只在第一次遇到时记一条警告。
        /// </summary>
        static bool CustomPauseEnabled()
        {
            if (PatchesComplete)
            {
                return true;
            }

            if (!incompleteWarned)
            {
                incompleteWarned = true;
                Plugin.Logger.LogWarning(
                    $"[CradleLoader] ESC menu world pause patches are incomplete (activate: {ActivatePatchApplied}, deactivate: {DeactivatePatchApplied}); " +
                    "the pause policy is disabled and the vanilla pause/resume is used instead.");
            }

            return false;
        }

        /// <summary>ESC 菜单打开时是否暂停世界；默认 <c>true</c>，与原版行为一致。补丁不完整时 <see cref="SetPolicy"/> 无效，它恒为 <c>true</c>。</summary>
        internal static bool PauseWorldWhileOpen = true;

        /// <summary>这次菜单打开是否是由 CradleLoader（经 <see cref="OnMenuPauseMemory"/>）真正执行过 <c>PauseMem</c>。
        /// 只有这个标志为真，关闭/切换时才有资格配对调用 <c>ResumeMem</c>。</summary>
        internal static bool MenuPauseApplied;

        /// <summary>上一次比对时外部暂停（转场/冻结器）是否处于活动状态，用于认出它结束的那一刻。</summary>
        internal static bool ExternalStopWasActive;

        /// <summary>设置打开菜单时是否暂停世界；补丁不完整时无效，仍是原版的暂停。</summary>
        internal static void SetPolicy(bool enabled)
        {
            if (!CustomPauseEnabled() || PauseWorldWhileOpen == enabled)
            {
                return;
            }

            PauseWorldWhileOpen = enabled;
            Reconcile();
        }

        /// <summary>替换 <c>UiGameMenu.activate()</c> 里原本的 <c>M2D.PauseMem(true)</c> 调用；补丁不完整时照原版执行。</summary>
        internal static void OnMenuPauseMemory(NelM2DBase m2d, bool particleSetterStop)
        {
            if (!CustomPauseEnabled() || PauseWorldWhileOpen)
            {
                m2d.PauseMem(particleSetterStop);
                MenuPauseApplied = true;
                return;
            }

            MenuPauseApplied = false;
        }

        /// <summary>替换 <c>UiGameMenu.deactivate()</c> 里原本的 <c>M2D.ResumeMem(true)</c> 调用；补丁不完整时照原版执行。</summary>
        internal static void OnMenuResumeMemory(NelM2DBase m2d, bool particleSetterResume)
        {
            if (!CustomPauseEnabled() || (MenuPauseApplied && !IsExternalStopActive()))
            {
                m2d.ResumeMem(particleSetterResume);
            }

            MenuPauseApplied = false;
        }

        /// <summary>替换 <c>NelM2DBase.run()</c>/<c>runPostForDraw()</c> 里原本的 <c>GM.isStoppingGame()</c> 调用；补丁不完整时直接返回原版结果。</summary>
        internal static bool ShouldStopWorld(UiGameMenu gm)
        {
            bool vanilla = gm.isStoppingGame();
            if (!vanilla || !CustomPauseEnabled())
            {
                return vanilla;
            }

            // 真正的终止/关闭状态一律照原版停；只解除"菜单打开且策略为 false"造成的停止。
            if (gm.isClosingGame() || GAMEOVER.isActive())
            {
                return true;
            }

            return PauseWorldWhileOpen;
        }

        static bool IsExternalStopActive()
        {
            NelM2DBase m2d = GameBinding.NelM2D;
            if (m2d == null)
            {
                return false;
            }

            return m2d.transferring_game_stopping || m2d.Freezer.isPausing();
        }

        /// <summary>
        /// 由 <see cref="ExternalStopWatch"/> 在原版改转场模式、启停冻结器之后调用：外部暂停从活动变为不活动时补一次对账，
        /// 让菜单重新拿回本应属于自己的 PauseMem/ResumeMem。
        /// 对账本身排进回调队列，不在原版改状态的调用栈里当场 PauseMem/ResumeMem。
        /// 补丁不完整或场景未就绪时不读取基线，返回 false。
        /// </summary>
        internal static bool ObserveExternalStop(bool publish)
        {
            if (!CustomPauseEnabled() || GameBinding.NelM2D == null)
            {
                ExternalStopWasActive = false;
                return false;
            }

            bool externalActive = IsExternalStopActive();
            if (publish && ExternalStopWasActive && !externalActive)
            {
                Infra.CallbackRuntime.Enqueue(Reconcile);
            }

            ExternalStopWasActive = externalActive;
            return true;
        }

        static void Reconcile()
        {
            NelM2DBase m2d = GameBinding.NelM2D;
            UiGameMenu gm = m2d?.GM;
            if (gm == null || !gm.isActive() || IsExternalStopActive())
            {
                return;
            }

            if (PauseWorldWhileOpen && !MenuPauseApplied)
            {
                m2d.PauseMem(true);
                MenuPauseApplied = true;
            }
            else if (!PauseWorldWhileOpen && MenuPauseApplied)
            {
                m2d.ResumeMem(true);
                MenuPauseApplied = false;
            }
        }

        /// <summary>进程退出时调用，只清零本地标志，不触发任何 PauseMem/ResumeMem 副作用。</summary>
        internal static void Reset()
        {
            PauseWorldWhileOpen = true;
            MenuPauseApplied = false;
            ExternalStopWasActive = false;
        }
    }
}
