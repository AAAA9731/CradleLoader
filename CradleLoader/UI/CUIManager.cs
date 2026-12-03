using System;
using System.Collections.Generic;
using CradleLoader.Infra;
using UnityEngine;

namespace CradleLoader.UI
{
    /// <summary>CUI 的根节点和按名字共享的实例表；启动时自动注册标了 <see cref="CUIAutoRegistrationAttribute"/> 的实现。</summary>
    internal static class CUIManager
    {
        private static readonly Dictionary<string, CUIRuntime> namedInstances = new Dictionary<string, CUIRuntime>();

        private static bool initialized;

        /// <summary>所有 CUI 的 GameObject 都挂在它下面。</summary>
        internal static GameObject Root { get; private set; }

        internal static void Init()
        {
            if (initialized)
            {
                return;
            }

            initialized = true;

            Root = new GameObject("CradleLoader.UI.Root");

            // 根节点的 z 避开标题画面 z=0 的版本号文本，取值见 UiDepth。
            XX.IN.setZ(Root.transform, UiDepth.Window);

            UnityEngine.Object.DontDestroyOnLoad(Root);

            int registered = 0;
            foreach (ICUI cui in DiscoverAutoRegistered())
            {
                try
                {
                    Register(cui);
                    registered++;
                }
                catch (Exception ex)
                {
                    Plugin.Logger.LogError($"[CradleLoader.UI] Failed to auto-register CUI {cui.GetType().FullName}; skipped: {ex}");
                }
            }

            // 先行订阅：同一次派发里先于模组的 LocaleChanged 回调执行，模组回调看到的已经是新文案。
            API.GameCallbackChannels.LocaleChanged.AddEarly(OnLocaleChanged);

            Plugin.Logger.LogMessage($"[CradleLoader.UI] Registered {registered} CUIs.");
        }

        private static void OnLocaleChanged(object sender, API.LocaleChangedEventArgs e)
        {
            int affected = CUIRuntime.RefreshAllForLocaleChange();
            if (affected > 0)
            {
                Plugin.Logger.LogMessage($"[CradleLoader.UI] Language changed to {e.Current}; refreshed text for {affected} CUIs.");
            }
        }

        /// <exception cref="ArgumentException">同名 CUI 已注册。</exception>
        internal static CUIRuntime Register(ICUI cui)
        {
            if (cui == null)
            {
                throw new ArgumentNullException(nameof(cui));
            }

            if (namedInstances.ContainsKey(cui.Name))
            {
                throw new ArgumentException($"Duplicate CUI name: {cui.Name}", nameof(cui));
            }

            var runtime = new CUIRuntime(cui);
            namedInstances[cui.Name] = runtime;
            return runtime;
        }

        /// <exception cref="ArgumentException"><paramref name="name"/> 没有注册。</exception>
        internal static CUIRuntime Get(string name)
        {
            if (!namedInstances.TryGetValue(name, out CUIRuntime runtime))
            {
                throw new ArgumentException($"Unregistered CUI name: {name}", nameof(name));
            }

            return runtime;
        }

        internal static bool TryGet(string name, out CUIRuntime runtime) => namedInstances.TryGetValue(name, out runtime);

        // 扫整个 AppDomain：CUI 实现类可以放在模组的附属 dll 里，不一定在插件程序集。
        private static IEnumerable<ICUI> DiscoverAutoRegistered()
        {
            foreach ((Type type, _) in CLAPI.Types.InAppDomainWith<CUIAutoRegistrationAttribute>())
            {
                if (type.IsAbstract || type.IsInterface || !typeof(ICUI).IsAssignableFrom(type))
                {
                    continue;
                }

                ICUI instance;
                try
                {
                    instance = (ICUI)Activator.CreateInstance(type);
                }
                catch (Exception ex)
                {
                    Plugin.Logger.LogError($"[CradleLoader.UI] Failed to construct auto-registered CUI type {type.FullName}; skipped: {ex}");
                    continue;
                }

                yield return instance;
            }
        }
    }
}
