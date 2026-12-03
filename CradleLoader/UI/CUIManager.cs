using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace CradleLoader.UI
{
    /// <summary>CUI 运行时的根节点持有者 + 类型/图目录 + 便捷封装；负责 Root 生命周期、按名字的共享实例、图定义目录。</summary>
    internal static class CUIManager
    {
        /// <summary>按名字的进程级共享 CUI 实例；图节点各自创建独立实例，不占用此表。</summary>
        private static readonly Dictionary<string, CUIRuntime> namedInstances = new Dictionary<string, CUIRuntime>();

        /// <summary>CuiName -&gt; 类型目录，来自 [CUIAutoRegistration] 扫描结果。</summary>
        private static readonly Dictionary<string, Type> cuiTypes = new Dictionary<string, Type>();

        private static readonly Dictionary<string, CUIGraphDefinition> graphCatalog = new Dictionary<string, CUIGraphDefinition>();

        /// <summary>Init() 时为每份发现的图自动创建的默认共享实例。</summary>
        private static readonly Dictionary<string, CUISolution> defaultSolutions = new Dictionary<string, CUISolution>();

        private static bool initialized;

        /// <summary>所有 CUI 专属 GameObject 的挂载根节点。</summary>
        internal static GameObject Root { get; private set; }

        /// <summary>初始化：创建根节点，扫描并注册所有 <see cref="ICUI"/> 自动注册实现与状态机图类，各建立目录并为图创建默认共享解决方案。</summary>
        internal static void Init()
        {
            if (initialized)
            {
                return;
            }

            initialized = true;

            Root = new GameObject("CradleLoader.UI.Root");

            // 设置根节点 z，避免与标题场景里同为 z=0 的版本号文本重叠；取值见 UiDepth。
            XX.IN.setZ(Root.transform, UiDepth.Window);

            UnityEngine.Object.DontDestroyOnLoad(Root);

            foreach (ICUI cui in DiscoverAutoRegistered())
            {
                // 单个 Mod 的注册失败不应中止整个 Init() 及后续扫描。
                try
                {
                    cuiTypes[cui.Name] = cui.GetType();
                    Register(cui);
                }
                catch (Exception ex)
                {
                    Plugin.Logger.LogError($"[CradleLoader.UI] Failed to auto-register CUI {cui.GetType().FullName}; skipped: {ex}");
                }
            }

            foreach (Type graphType in DiscoverSolutionGraphs())
            {
                try
                {
                    PropertyInfo prop = graphType.GetProperty("Definition", BindingFlags.Public | BindingFlags.Static);
                    if (prop?.GetValue(null) is CUIGraphDefinition definition)
                    {
                        graphCatalog[definition.Name] = definition;
                        defaultSolutions[definition.Name] = definition.CreateSolution();
                    }
                }
                catch (Exception ex)
                {
                    Plugin.Logger.LogError($"[CradleLoader.UI] Failed to register CUI state machine graph {graphType.FullName}; skipped: {ex}");
                }
            }

            // 切语言时需重新取词，详见 CUIRuntime.RefreshAllForLocaleChange。
            // 用先行订阅：同一次派发里先于模组的公开 LocaleChanged 回调执行，模组回调看到的已是新文案。
            API.GameCallbackChannels.LocaleChanged.AddEarly(OnLocaleChanged);

            Plugin.Logger.LogMessage(
                $"[CradleLoader.UI] Registered {cuiTypes.Count} CUIs and {graphCatalog.Count} CUI state machine graphs.");
        }

        private static void OnLocaleChanged(object sender, API.LocaleChangedEventArgs e)
        {
            int affected = CUIRuntime.RefreshAllForLocaleChange();
            if (affected > 0)
            {
                Plugin.Logger.LogMessage($"[CradleLoader.UI] Language changed to {e.Current}; refreshed text for {affected} CUIs.");
            }
        }

        /// <summary>手动注册一个 CUI 实例为按名字的进程级共享实例。</summary>
        internal static CUIRuntime Register(ICUI cui)
        {
            if (cui == null)
            {
                throw new ArgumentNullException(nameof(cui));
            }

            if (namedInstances.ContainsKey(cui.Name))
            {
                throw new ArgumentException($"Duplicate cui name: {cui.Name}", nameof(cui));
            }

            CUIRuntime runtime = CUIRuntime.Create(cui);
            namedInstances[cui.Name] = runtime;
            return runtime;
        }

        /// <summary>查询按名字共享注册的 CUI 运行时实例；未注册则抛出。</summary>
        /// <exception cref="ArgumentException">name 未注册</exception>
        internal static CUIRuntime Get(string name)
        {
            if (!namedInstances.TryGetValue(name, out CUIRuntime runtime))
            {
                throw new ArgumentException($"Unregistered CUI name: {name}", nameof(name));
            }

            return runtime;
        }

        internal static bool TryGet(string name, out CUIRuntime runtime) => namedInstances.TryGetValue(name, out runtime);

        /// <summary>查询指定名称的 cui 是否已按名字注册（自动注册或手动注册）。</summary>
        internal static bool IsRegistered(string name) => namedInstances.ContainsKey(name);

        /// <summary>查询一份已编译 .cuisln 图的不可变蓝图。</summary>
        internal static bool TryGetGraph(string graphName, out CUIGraphDefinition definition) =>
            graphCatalog.TryGetValue(graphName, out definition);

        /// <summary>Init() 时为该图自动创建的默认共享 <see cref="CUISolution"/> 实例。</summary>
        /// <exception cref="ArgumentException">graphName 未注册</exception>
        internal static CUISolution GetDefaultSolution(string graphName)
        {
            if (!defaultSolutions.TryGetValue(graphName, out CUISolution solution))
            {
                throw new ArgumentException($"Unregistered CUI state machine (graph) name: {graphName}", nameof(graphName));
            }

            return solution;
        }

        /// <summary>显示指定按名字共享的 cui；若尚未构建会先构建（GetUIWindow + BuildUI），再激活。</summary>
        /// <exception cref="ArgumentException">name 未注册</exception>
        internal static void ShowUI(string name) => Get(name).Show();

        /// <summary>隐藏指定按名字共享的 cui（不销毁，可再次 ShowUI）。</summary>
        /// <exception cref="ArgumentException">name 未注册</exception>
        internal static void HideUI(string name) => Get(name).Hide();

        /// <summary>销毁指定按名字共享的 cui 的运行时对象；销毁后不可再显示。</summary>
        /// <exception cref="ArgumentException">name 未注册</exception>
        internal static void CloseUI(string name) => Get(name).Destroy();

        /// <summary>让指定按名字共享的 cui 抢占引擎输入焦点。</summary>
        /// <exception cref="ArgumentException">name 未注册</exception>
        internal static void FocusUI(string name) => Get(name).Focus();

        /// <summary>查询指定按名字共享的 cui 当前所处的生命周期状态。</summary>
        /// <exception cref="ArgumentException">name 未注册</exception>
        internal static CUIState GetState(string name) => Get(name).State;

        /// <summary>CuiName 是否能在类型目录里解析到；供 <see cref="CUIGraphDefinition.Validate"/> 使用。</summary>
        internal static bool IsKnownCuiName(string cuiName) => cuiTypes.ContainsKey(cuiName);

        /// <summary>按类型目录新建一份独立的 ICUI + CUIRuntime，供 <see cref="CUISolution"/> 图节点使用；不进入 <see cref="namedInstances"/>。</summary>
        internal static CUIRuntime CreateInstance(string cuiName)
        {
            if (!cuiTypes.TryGetValue(cuiName, out Type type))
            {
                throw new ArgumentException(
                    $"Unknown CUI name: {cuiName} (not marked [CUIAutoRegistration], or its assembly is not loaded)", nameof(cuiName));
            }

            var handler = (ICUI)Activator.CreateInstance(type);
            return CUIRuntime.Create(handler);
        }

        // 用 InAppDomain 而非 InPlugins：CUI 实现类允许拆在附属 dll 里，不局限于主插件程序集。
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

        /// <summary>找到所有 .cuisln 生成的带 <see cref="CUISolutionAutoRegistrationAttribute"/> 的静态图类。</summary>
        private static IEnumerable<Type> DiscoverSolutionGraphs() =>
            CLAPI.Types.InAppDomainWith<CUISolutionAutoRegistrationAttribute>().Select(x => x.Type);
    }
}
