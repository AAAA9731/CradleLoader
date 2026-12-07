using System;
using System.Collections.Generic;
using System.Reflection;
using CradleLoader.Infra;
using UnityEngine;

namespace CradleLoader.UI
{
    /// <summary>Root node of all CUIs and the table of instances shared by name; registers implementations marked with <see cref="CUIAutoRegistrationAttribute"/> at startup.</summary>
    internal static class CUIManager
    {
        private static readonly Dictionary<string, CUIRuntime> namedInstances = new Dictionary<string, CUIRuntime>();

        // Names recorded but not created yet (auto-registration of generated code): created on the first lookup by name.
        private static readonly Dictionary<string, Type> pending = new Dictionary<string, Type>();

        private static bool initialized;

        /// <summary>Every CUI GameObject lives under it.</summary>
        internal static GameObject Root { get; private set; }

        internal static void Init()
        {
            if (initialized)
            {
                return;
            }

            initialized = true;

            Root = new GameObject("CradleLoader.UI.Root");

            // The root's z stays clear of the version text at z=0 on the title screen; values in UiDepth.
            XX.IN.setZ(Root.transform, UiDepth.Window);

            UnityEngine.Object.DontDestroyOnLoad(Root);

            // Subscribed early: runs before mods' LocaleChanged callbacks in the same dispatch, so mod callbacks already see the new text.
            // Placed before the scan: if the scan fails partway, CUIs already registered still follow language changes.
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
                    CLAPI.Errors.Report(ex, $"auto-registering CUI {type.FullName}; it is skipped");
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

        /// <exception cref="ArgumentException">A CUI with the same name is already registered.</exception>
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

        /// <exception cref="ArgumentException"><paramref name="name"/> is not registered.</exception>
        internal static CUIRuntime Get(string name)
        {
            if (!TryGet(name, out CUIRuntime runtime))
            {
                throw new ArgumentException(NotRegistered(name), nameof(name));
            }

            return runtime;
        }

        /// <summary>The instance if already created; null if recorded but not created yet (does not create it).</summary>
        /// <exception cref="ArgumentException"><paramref name="name"/> is not registered.</exception>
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

        /// <summary>Removes a name that was recorded but not created; returns whether there was such a name.</summary>
        internal static bool ForgetPending(string name) => name != null && pending.Remove(name);

        /// <summary>Whether the name is registered (recorded but not created counts too); does not create the instance.</summary>
        internal static bool IsRegistered(string name)
            => name != null && (namedInstances.ContainsKey(name) || pending.ContainsKey(name));

        /// <summary>Looks up by name; a name recorded but not created is created now (exceptions from the constructor propagate).</summary>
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

            // Remove the record only after creation succeeds: if the constructor throws, the name stays, so the next lookup retries and throws the real cause instead of "not registered".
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

        /// <summary>The "not registered" error; when only a file name was given, lists the full names with that file name.</summary>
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

        /// <summary>See <see cref="CuiRegistry.NameFor"/>.</summary>
        internal static string QualifiedName(Assembly assembly, string fileName)
        {
            string modId = Loader.Packages.ModPackageRegistry.Of(assembly)?.Id;
            if (string.IsNullOrEmpty(modId))
            {
                modId = assembly?.GetName().Name;
            }

            return string.IsNullOrEmpty(modId) ? fileName : modId + "/" + fileName;
        }

        /// <summary>Unregisters <paramref name="runtime"/> if it was registered by name; leaves the name alone if it belongs to another instance.</summary>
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
