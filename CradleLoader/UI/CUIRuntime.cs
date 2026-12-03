using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using nel;
using UnityEngine;

namespace CradleLoader.UI
{
    /// <summary>单个 <see cref="ICUI"/> 的运行时实例，持有专属 GameObject 并以状态机驱动构建/显示/隐藏/销毁的生命周期。</summary>
    public class CUIRuntime
    {
        private static readonly ConditionalWeakTable<ICUI, CUIRuntime> handlerIndex = new ConditionalWeakTable<ICUI, CUIRuntime>();

        // 用于语言切换时枚举所有已构建实例；ConditionalWeakTable 不可枚举，故单独维护弱引用列表，扫描时顺手清理死条目。
        private static readonly List<WeakReference<CUIRuntime>> liveInstances = new List<WeakReference<CUIRuntime>>();

        public ICUI Handler { get; }

        public CUIState State { get; private set; } = CUIState.Unbuilt;

        private GameObject host;
        private UiBoxDesignerFamily family;
        private UiBoxDesigner window;

        private List<CUISolution> owners;

        public CUIRuntime(ICUI handler)
        {
            Handler = handler ?? throw new ArgumentNullException(nameof(handler));

            // Add 在键已存在时会抛异常，天然禁止同一个 ICUI 被重复包裹。
            handlerIndex.Add(handler, this);
            liveInstances.Add(new WeakReference<CUIRuntime>(this));
        }

        /// <summary>推荐的创建入口；不涉及名字表注册。</summary>
        public static CUIRuntime Create(ICUI handler)
        {
            if (handler == null)
            {
                throw new ArgumentNullException(nameof(handler));
            }

            return new CUIRuntime(handler);
        }

        /// <summary>反查某个 <see cref="ICUI"/> 对应的 <see cref="CUIRuntime"/>；未被 <see cref="Create"/> 包裹过时为 null。</summary>
        public static CUIRuntime Of(ICUI handler)
        {
            if (handler == null)
            {
                return null;
            }

            return handlerIndex.TryGetValue(handler, out CUIRuntime runtime) ? runtime : null;
        }

        /// <summary>触发一次状态迁移；非法迁移（例如已销毁后继续操作）会抛出异常。</summary>
        public void Show() => Fire(CUITrigger.Show);

        /// <summary>隐藏（不销毁，可再次 Show）。</summary>
        public void Hide() => Fire(CUITrigger.Hide);

        /// <summary>销毁；销毁后不可再显示。</summary>
        public void Destroy() => Fire(CUITrigger.Destroy);

        /// <summary>让这个 CUI 抢占引擎输入焦点。未构建（Unbuilt/Destroyed）时什么都不做。</summary>
        public void Focus()
        {
            if (window == null)
            {
                return;
            }

            window.Focusable();
            window.Focus();
        }

        /// <summary>当前是否拿到引擎焦点；未构建（Unbuilt/Destroyed）时视为未聚焦。</summary>
        public bool IsFocused => window != null && window.isFocused();

        /// <summary>当前"拥有"本实例、接收 <see cref="RaiseEvent"/> 路由的 <see cref="CUISolution"/>；未加入任何图或未被设为当前节点时为 null。</summary>
        internal CUISolution Controller { get; set; }

        internal void Attach(CUISolution solution)
        {
            owners ??= new List<CUISolution>();
            if (!owners.Contains(solution))
            {
                owners.Add(solution);
            }
        }

        internal void Detach(CUISolution solution)
        {
            owners?.Remove(solution);
            if (Controller == solution)
            {
                Controller = null;
            }
        }

        /// <summary>把触发键路由给 <see cref="Controller"/>（若为空则路由给唯一加入的 <see cref="CUISolution"/>）；无法确定归属时记日志并忽略。</summary>
        public void RaiseEvent(string triggerKey)
        {
            if (string.IsNullOrEmpty(triggerKey) || State == CUIState.Destroyed)
            {
                return;
            }

            CUISolution target = Controller;

            if (target == null && owners != null)
            {
                if (owners.Count == 1)
                {
                    target = owners[0];
                }
                else if (owners.Count > 1)
                {
                    Plugin.Logger.LogWarning(
                        $"[CUI] \"{Handler.Name}\" belongs to {owners.Count} CUISolutions at once and has no current " +
                        $"Controller, so there is no way to decide who the trigger key \"{triggerKey}\" should go to; ignored.");
                    return;
                }
            }

            target?.Fire(this, triggerKey);
        }

        internal void Fire(CUITrigger trigger)
        {
            CUIState from = State;
            CUIState to = Transition(from, trigger);
            ApplyEntryAction(from, to);
            State = to;
        }

        private static CUIState Transition(CUIState current, CUITrigger trigger)
        {
            if (current == CUIState.Destroyed)
            {
                throw new InvalidOperationException($"The CUI has been destroyed; cannot run {trigger}");
            }

            switch (trigger)
            {
                case CUITrigger.Show:
                    return CUIState.Shown;
                case CUITrigger.Hide:
                    return current == CUIState.Shown ? CUIState.Hidden : current;
                case CUITrigger.Destroy:
                    return CUIState.Destroyed;
                default:
                    throw new ArgumentOutOfRangeException(nameof(trigger), trigger, null);
            }
        }

        /// <summary>执行迁移到 <paramref name="to"/> 的入口动作；状态没有真正变化时什么都不做。</summary>
        private void ApplyEntryAction(CUIState from, CUIState to)
        {
            if (from == to)
            {
                return;
            }

            switch (to)
            {
                case CUIState.Shown:
                    if (from == CUIState.Unbuilt)
                    {
                        Build();
                    }
                    Activate();
                    break;

                case CUIState.Hidden:
                    if (from == CUIState.Shown)
                    {
                        Deactivate();
                    }
                    break;

                case CUIState.Destroyed:
                    if (from != CUIState.Unbuilt)
                    {
                        Teardown();
                    }
                    break;
            }
        }

        private void Build()
        {
            host = CreateHostObject($"CUI.{Handler.Name}");
            family = host.AddComponent<UiBoxDesignerFamily>();
            window = Handler.GetUIWindow(family);
            try
            {
                Handler.BuildUI(window);
            }
            catch (Exception)
            {
                Teardown(); //构建异常则直接删除，让调用方抛出异常
            }
        }

        /// <summary>新建一个挂在 <see cref="CUIManager.Root"/> 下的宿主 GameObject；须保持启用状态，因为 <see cref="UiBoxDesignerFamily"/> 依赖 OnEnable 初始化，提前禁用会导致 NullReferenceException。</summary>
        private static GameObject CreateHostObject(string name)
        {
            var hostObject = new GameObject(name);
            if (CUIManager.Root != null)
            {
                hostObject.transform.SetParent(CUIManager.Root.transform, false);
            }

            return hostObject;
        }

        private void Activate()
        {
            family.activate();
        }

        private void Deactivate()
        {
            family.deactivate();
        }

        private void Teardown()
        {
            family.destruct();
            UnityEngine.Object.Destroy(host);
            host = null;
            family = null;
            window = null;
        }

        /// <summary>语言切换后重建所有已构建实例以刷新词条，返回受影响的个数（因文本只在 <see cref="Build"/> 时求值一次）。</summary>
        internal static int RefreshAllForLocaleChange()
        {
            int affected = 0;

            // 倒着走以便顺手移除已被 GC 回收的死条目。
            for (int i = liveInstances.Count - 1; i >= 0; i--)
            {
                if (!liveInstances[i].TryGetTarget(out CUIRuntime runtime))
                {
                    liveInstances.RemoveAt(i);
                    continue;
                }

                // 单个 CUI 重建失败不应影响其它 CUI。
                try
                {
                    if (runtime.RefreshForLocaleChange())
                    {
                        affected++;
                    }
                }
                catch (Exception ex)
                {
                    Plugin.Logger.LogError($"[CradleLoader.UI] Failed to rebuild CUI \"{runtime.Handler.Name}\" after the language change: {ex}");
                }
            }

            return affected;
        }

        /// <summary>Shown 的立刻重建并恢复显示/焦点；Hidden 的只拆掉打回 Unbuilt，下次 Show 时再建；其它状态不处理。</summary>
        private bool RefreshForLocaleChange()
        {
            switch (State)
            {
                case CUIState.Shown:
                    bool wasFocused = IsFocused;
                    Teardown();
                    Build();
                    Activate();
                    if (wasFocused)
                    {
                        Focus();
                    }
                    return true;

                case CUIState.Hidden:
                    Teardown();
                    State = CUIState.Unbuilt;
                    return true;

                default:
                    return false;
            }
        }
    }
}
