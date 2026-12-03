using System;
using System.Collections.Generic;
using CradleLoader.Event.Game;
using CradleLoader.Event.Game.Debugging;
using CradleLoader.Pevt.Registration;
using CradleLoader.Pevt.Runtime;

namespace CradleLoader.Event
{
    /// <summary>高级事件（PEVT）：注册表、调度器与调试页。</summary>
    internal static class EventModule
    {
        private static PevtGameRuntime _runtime;

        /// <summary>
        /// 注册：建注册表、扫描模组程序集（含 CradleLoader 自己的内置事件）里的事件与人物 registrar，然后封闭注册。
        /// 必须在 Plugin.Start 而不是 Awake：Awake 阶段 BepInEx 还没加载排在 CradleLoader 之后的模组，扫描会漏掉它们的事件。
        /// 重复调用无副作用。
        /// </summary>
        internal static void Initialize()
        {
            if (_runtime != null) return;

            // 设置项文案须早于设置项扫描注册（Plugin.Start 里排在本方法之后），绑定配置时要用说明文字查表。
            PevtDebugStrings.Register();

            _runtime = new PevtGameRuntime();

            // 只扫模组程序集，不扫整个 AppDomain：registrar 只可能出现在这里，没必要连游戏本体和 Unity 一起反射。
            _runtime.Scan(CLAPI.Modules.PluginAssemblies);

            PevtScanReport report = _runtime.Seal();
            if (report.HasFatalConflicts)
                CLAPI.Errors.Report(new InvalidOperationException(report.DescribeFatalConflicts()), "CradleLoader.Event.Registration");

            PevtDebugPage.Start();
        }

        /// <summary>
        /// 每帧唯一的更新点，按固定顺序推进调度器。
        /// 调试页排在调度器之后：这一帧刚推进出来的状态就是它要显示的那一份。
        /// </summary>
        internal static void Update()
        {
            _runtime?.Update();
            PevtDebugPage.Update();
        }

        /// <summary>最后应用镜头震动，避免本帧后续的原版摄像机定位覆盖震动偏移。</summary>
        internal static void LateUpdate()
        {
            _runtime?.LateUpdate();
        }

        internal static void Shutdown()
        {
            PevtDebugPage.Shutdown();
            _runtime?.Shutdown();
            _runtime = null;
        }

        // ---- 公开入口 ----

        /// <summary>游戏侧运行时；尚未初始化时为 null。</summary>
        internal static PevtGameRuntime Runtime => _runtime;

        /// <summary>当前根事件的只读视图；没有事件在跑时为 null。</summary>
        internal static PevtEventInstance Current => _runtime?.Current;

        /// <summary>按事件 ID 启动一个已注册的 PEVT 事件。</summary>
        internal static PevtEventInstance Start(string eventId) =>
            Require().Start(eventId);

        /// <summary>用另一个事件替换当前根事件；旧事件先完整清理。</summary>
        internal static PevtEventInstance Change(string eventId) =>
            Require().Change(eventId);

        /// <summary>停止当前根事件并级联清理。</summary>
        internal static IReadOnlyList<Exception> Stop() =>
            _runtime == null ? Array.AsReadOnly(Array.Empty<Exception>()) : _runtime.Stop();

        private static PevtGameRuntime Require() =>
            _runtime ?? throw new InvalidOperationException("CradleLoader.Event has not been initialized yet; events cannot be started.");
    }
}
