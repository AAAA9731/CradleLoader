using System;
using System.Collections.Generic;
using System.Reflection;
using CradleLoader.Infra;
using UnityEngine;

namespace CradleLoader.UI
{
    /// <summary>CUI 的根节点和按名字共享的实例表；启动时登记标了 <see cref="CUIAutoRegistrationAttribute"/> 的实现。</summary>
    internal static class CUIManager
    {
        private static readonly Dictionary<string, CUIRuntime> namedInstances = new Dictionary<string, CUIRuntime>();

        // 登记了名字、还没创建的（生成代码的自动注册）：第一次按名字取时创建。
        private static readonly Dictionary<string, Type> pending = new Dictionary<string, Type>();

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

            // 先行订阅：同一次派发里先于模组的 LocaleChanged 回调执行，模组回调看到的已经是新文案。
            // 放在扫描之前：扫描中途出错时，已经注册的 CUI 照样跟着换语言。
            API.GameCallbackChannels.LocaleChanged.AddEarly(OnLocaleChanged);

            int registered = 0;
            foreach ((Type type, CUIAutoRegistrationAttribute attribute) in CLAPI.Types.InAppDomainWith<CUIAutoRegistrationAttribute>())
            {
                if (type.IsAbstract || type.IsInterface || !typeof(ICUI).IsAssignableFrom(type))
                {
                    continue;
                }

                try
                {
                    if (attribute.FileName != null)
                    {
                        string name = QualifiedName(type.Assembly, attribute.FileName);
                        if (namedInstances.ContainsKey(name) || pending.ContainsKey(name))
                        {
                            throw new ArgumentException($"Duplicate CUI name: {name}");
                        }

                        pending[name] = type;
                    }
                    else
                    {
                        Register(Create(type));
                    }

                    registered++;
                }
                catch (Exception ex)
                {
                    Plugin.Logger.LogError($"[CradleLoader.UI] Failed to auto-register CUI {type.FullName}; skipped: {ex}");
                }
            }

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

            if (namedInstances.ContainsKey(cui.Name) || pending.ContainsKey(cui.Name))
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
            if (!TryGet(name, out CUIRuntime runtime))
            {
                throw new ArgumentException(NotRegistered(name), nameof(name));
            }

            return runtime;
        }

        /// <summary>已经创建的实例；登记了还没创建时为 null（不创建）。</summary>
        /// <exception cref="ArgumentException"><paramref name="name"/> 没有注册。</exception>
        internal static CUIRuntime Created(string name)
        {
            if (name != null && namedInstances.TryGetValue(name, out CUIRuntime runtime))
            {
                return runtime;
            }

            if (name != null && pending.ContainsKey(name))
            {
                return null;
            }

            throw new ArgumentException(NotRegistered(name), nameof(name));
        }

        /// <summary>注销登记了还没创建的名字，返回有没有这样的名字。</summary>
        internal static bool ForgetPending(string name) => name != null && pending.Remove(name);

        /// <summary>名字注册过没有（登记了还没创建的也算），不创建实例。</summary>
        internal static bool IsRegistered(string name)
            => name != null && (namedInstances.ContainsKey(name) || pending.ContainsKey(name));

        /// <summary>按名字取；登记了还没创建的这时创建（构造函数抛的异常照常抛出）。</summary>
        internal static bool TryGet(string name, out CUIRuntime runtime)
        {
            runtime = null;
            if (name == null)
            {
                return false;
            }

            if (namedInstances.TryGetValue(name, out runtime))
            {
                return true;
            }

            if (!pending.TryGetValue(name, out Type type))
            {
                return false;
            }

            // 创建成功后才删登记：构造函数抛异常时名字留着，下次取时重试并照常抛出真正的原因，而不是报"没有注册"。
            ICUI cui = Create(type);
            runtime = new CUIRuntime(cui);
            pending.Remove(name);
            namedInstances[name] = runtime;
            return true;
        }

        private static ICUI Create(Type type)
        {
            try
            {
                return (ICUI)Activator.CreateInstance(type);
            }
            catch (TargetInvocationException ex) when (ex.InnerException != null)
            {
                throw new InvalidOperationException($"Creating CUI {type.FullName} failed: {ex.InnerException.Message}", ex.InnerException);
            }
        }

        /// <summary>"没有注册"的报错；只给了文件名时列出同文件名的完整名字。</summary>
        internal static string NotRegistered(string name)
        {
            var candidates = new List<string>();
            if (name != null && name.IndexOf('/') < 0)
            {
                foreach (string registered in namedInstances.Keys)
                {
                    if (registered.EndsWith("/" + name, StringComparison.Ordinal))
                    {
                        candidates.Add(registered);
                    }
                }

                foreach (string registered in pending.Keys)
                {
                    if (registered.EndsWith("/" + name, StringComparison.Ordinal))
                    {
                        candidates.Add(registered);
                    }
                }
            }

            return candidates.Count != 0
                ? $"\"{name}\" is not a registered CUI name; CUI names are \"<mod id>/<file name>\", e.g. {string.Join(", ", candidates)}."
                : $"\"{name}\" is not a registered CUI name (CUI names are \"<mod id>/<file name>\").";
        }

        /// <summary>见 <see cref="CuiRegistry.NameFor"/>。</summary>
        internal static string QualifiedName(Assembly assembly, string fileName)
        {
            string modId = Loader.Packages.ModPackageRegistry.Of(assembly)?.Id;
            if (string.IsNullOrEmpty(modId))
            {
                modId = assembly?.GetName().Name;
            }

            return string.IsNullOrEmpty(modId) ? fileName : modId + "/" + fileName;
        }

        /// <summary><paramref name="runtime"/> 按名字注册过时注销；名字归了别的实例时不动。</summary>
        internal static void Unregister(CUIRuntime runtime)
        {
            string key = null;
            foreach (KeyValuePair<string, CUIRuntime> pair in namedInstances)
            {
                if (pair.Value == runtime)
                {
                    key = pair.Key;
                    break;
                }
            }

            if (key != null)
            {
                namedInstances.Remove(key);
            }
        }
    }
}
