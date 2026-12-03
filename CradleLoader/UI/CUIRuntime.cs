using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using nel;
using UnityEngine;

namespace CradleLoader.UI
{
    /// <summary>
    /// 一个 <see cref="ICUI"/> 的运行时实例：持有自己的 GameObject，管构建、显示、隐藏、销毁。
    /// 第一次 <see cref="Show"/> 时才构建；文案在构建时求值，切换语言后会重建（见 <see cref="RefreshAllForLocaleChange"/>）。
    /// </summary>
    public class CUIRuntime
    {
        private static readonly ConditionalWeakTable<ICUI, CUIRuntime> handlerIndex = new ConditionalWeakTable<ICUI, CUIRuntime>();

        // 切换语言时要枚举全部实例；ConditionalWeakTable 不能枚举，另存一份弱引用列表，扫描时顺手清掉已回收的。
        private static readonly List<WeakReference<CUIRuntime>> liveInstances = new List<WeakReference<CUIRuntime>>();

        public ICUI Handler { get; }

        public CUIState State { get; private set; } = CUIState.Unbuilt;

        private GameObject host;
        private UiBoxDesignerFamily family;
        private UiBoxDesigner window;

        /// <exception cref="ArgumentException">这个 <paramref name="handler"/> 已经有运行时实例。</exception>
        public CUIRuntime(ICUI handler)
        {
            Handler = handler ?? throw new ArgumentNullException(nameof(handler));
            handlerIndex.Add(handler, this);
            liveInstances.Add(new WeakReference<CUIRuntime>(this));
        }

        /// <summary>查某个 <see cref="ICUI"/> 的运行时实例；没有时为 null。</summary>
        public static CUIRuntime Of(ICUI handler)
        {
            if (handler == null)
            {
                return null;
            }

            return handlerIndex.TryGetValue(handler, out CUIRuntime runtime) ? runtime : null;
        }

        /// <summary>显示；还没构建时先构建（GetUIWindow + BuildUI）。构建抛异常时拆掉已建的部分、保持未构建，异常照常抛出。</summary>
        /// <exception cref="InvalidOperationException">已销毁。</exception>
        public void Show()
        {
            ThrowIfDestroyed(nameof(Show));
            if (State == CUIState.Shown)
            {
                return;
            }

            if (State == CUIState.Unbuilt)
            {
                Build();
            }

            family.activate();
            State = CUIState.Shown;
        }

        /// <summary>隐藏，不销毁，可以再 <see cref="Show"/>。没在显示时什么都不做。</summary>
        /// <exception cref="InvalidOperationException">已销毁。</exception>
        public void Hide()
        {
            ThrowIfDestroyed(nameof(Hide));
            if (State != CUIState.Shown)
            {
                return;
            }

            family.deactivate();
            State = CUIState.Hidden;
        }

        /// <summary>销毁，之后不能再显示。</summary>
        /// <exception cref="InvalidOperationException">已销毁。</exception>
        public void Destroy()
        {
            ThrowIfDestroyed(nameof(Destroy));
            if (State != CUIState.Unbuilt)
            {
                Teardown();
            }

            State = CUIState.Destroyed;
        }

        /// <summary>让这个 CUI 拿到原版的输入焦点；没构建时什么都不做。</summary>
        public void Focus()
        {
            if (window == null)
            {
                return;
            }

            window.Focusable();
            window.Focus();
        }

        /// <summary>当前是否拿着输入焦点；没构建时为 false。</summary>
        public bool IsFocused => window != null && window.isFocused();

        private void ThrowIfDestroyed(string operation)
        {
            if (State == CUIState.Destroyed)
            {
                throw new InvalidOperationException($"CUI \"{Handler.Name}\" has been destroyed; cannot {operation}.");
            }
        }

        private void Build()
        {
            // 宿主要保持启用：UiBoxDesignerFamily 在 OnEnable 里初始化，提前禁用会 NullReferenceException。
            host = new GameObject($"CUI.{Handler.Name}");
            if (CUIManager.Root != null)
            {
                host.transform.SetParent(CUIManager.Root.transform, false);
            }

            try
            {
                family = host.AddComponent<UiBoxDesignerFamily>();
                window = Handler.GetUIWindow(family);
                Handler.BuildUI(window);
            }
            catch
            {
                Teardown();
                throw;
            }
        }

        private void Teardown()
        {
            if (family != null)
            {
                family.destruct();
            }

            if (host != null)
            {
                UnityEngine.Object.Destroy(host);
            }

            host = null;
            family = null;
            window = null;
        }

        /// <summary>切换语言后重建所有已构建的实例，返回重建的个数。单个重建失败只记日志。</summary>
        internal static int RefreshAllForLocaleChange()
        {
            int affected = 0;

            // 倒着走，顺手移除已被回收的条目。
            for (int i = liveInstances.Count - 1; i >= 0; i--)
            {
                if (!liveInstances[i].TryGetTarget(out CUIRuntime runtime))
                {
                    liveInstances.RemoveAt(i);
                    continue;
                }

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

        /// <summary>显示中的立即重建并恢复显示和焦点；隐藏的只拆掉，下次 Show 时再建。重建失败时回到未构建。</summary>
        private bool RefreshForLocaleChange()
        {
            switch (State)
            {
                case CUIState.Shown:
                    bool wasFocused = IsFocused;
                    Teardown();
                    State = CUIState.Unbuilt;
                    Build();
                    family.activate();
                    State = CUIState.Shown;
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
