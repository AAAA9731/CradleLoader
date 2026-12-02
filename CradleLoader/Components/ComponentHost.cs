using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

namespace CradleLoader.Components
{
    /// <summary>装载并驱动与 CradleLoader 一同分发的普通 DLL 组件。</summary>
    internal static class ComponentHost
    {
        static readonly List<Assembly> assemblies = [];
        static readonly List<CLComponent> components = [];
        static readonly List<CLComponent> bootstrapComponents = [];
        static readonly List<CLComponent> awakeComponents = [];
        static readonly List<CLComponent> startComponents = [];
        static readonly List<CLComponent> updateComponents = [];
        static readonly List<CLComponent> lateUpdateComponents = [];
        static readonly List<CLComponent> shutdownComponents = [];

        // 各阶段的预建条目：选好组件后由 Discover 一次性生成，之后每帧只遍历数组。
        static Entry[] bootstrapEntries = [];
        static Entry[] awakeEntries = [];
        static Entry[] startEntries = [];
        static Entry[] updateEntries = [];
        static Entry[] lateUpdateEntries = [];
        static Entry[] shutdownEntries = [];

        internal static IReadOnlyList<Assembly> Assemblies => assemblies;

        internal static void Discover()
        {
            if (assemblies.Count != 0)
            {
                return;
            }

            Assembly core = typeof(ComponentHost).Assembly;
            assemblies.Add(core);

            string root = Path.GetDirectoryName(core.Location);
            if (string.IsNullOrEmpty(root))
            {
                return;
            }

            var files = new List<string>();
            Collect(root, files);
            Collect(Path.Combine(root, "libs"), files);

            foreach (string file in files.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
            {
                try
                {
                    AssemblyName name = AssemblyName.GetAssemblyName(file);
                    if (!name.Name.StartsWith("CradleLoader", StringComparison.Ordinal)
                        || string.Equals(name.Name, core.GetName().Name, StringComparison.Ordinal))
                    {
                        continue;
                    }

                    Assembly assembly = AppDomain.CurrentDomain.GetAssemblies()
                        .FirstOrDefault(a => string.Equals(a.GetName().Name, name.Name, StringComparison.Ordinal))
                        ?? Assembly.LoadFrom(file);

                    if (!assemblies.Contains(assembly))
                    {
                        assemblies.Add(assembly);
                    }
                }
                catch (Exception ex)
                {
                    Plugin.Logger.LogWarning($"[CradleLoader] Failed to load component assembly {Path.GetFileName(file)}: {ex.Message}");
                }
            }

            foreach (Assembly assembly in assemblies.Where(a => a != core))
            {
                foreach (Type type in CLAPI.Types.Of(assembly))
                {
                    try
                    {
                        // IsAssignableFrom 要解析 type 的字段类型：依赖 DLL 缺失时抛 TypeLoadException。
                        // 必须逐类型隔离——一个坏类型掀掉整轮发现的话，所有组件（含 UI）都不会加载。
                        if (type.IsAbstract || !typeof(CLComponent).IsAssignableFrom(type))
                        {
                            continue;
                        }
                    }
                    catch (Exception ex)
                    {
                        Plugin.Logger.LogWarning($"[CradleLoader] Skipped unloadable type {type.FullName} in {assembly.GetName().Name}: {ex.Message}");
                        continue;
                    }

                    try
                    {
                        components.Add((CLComponent)Activator.CreateInstance(type));
                    }
                    catch (Exception ex)
                    {
                        Plugin.Logger.LogError($"[CradleLoader] Failed to create component {type.FullName}: {ex.Message}");
                    }
                }
            }

            components.Sort((left, right) =>
            {
                int byOrder = left.Order.CompareTo(right.Order);
                return byOrder != 0 ? byOrder : string.CompareOrdinal(left.Id, right.Id);
            });

            SelectOverrides(nameof(CLComponent.Bootstrap), bootstrapComponents);
            SelectOverrides(nameof(CLComponent.Awake), awakeComponents);
            SelectOverrides(nameof(CLComponent.Start), startComponents);
            SelectOverrides(nameof(CLComponent.Update), updateComponents);
            SelectOverrides(nameof(CLComponent.LateUpdate), lateUpdateComponents);
            SelectOverrides(nameof(CLComponent.Shutdown), shutdownComponents);

            bootstrapEntries = Prepare(bootstrapComponents, "Bootstrap", c => c.Bootstrap);
            awakeEntries = Prepare(awakeComponents, "Awake", c => c.Awake);
            startEntries = Prepare(startComponents, "Start", c => c.Start);
            updateEntries = Prepare(updateComponents, "Update", c => c.Update);
            lateUpdateEntries = Prepare(lateUpdateComponents, "LateUpdate", c => c.LateUpdate);
            shutdownEntries = Prepare(shutdownComponents, "Shutdown", c => c.Shutdown);

            Plugin.Logger.LogMessage($"[CradleLoader] Loaded {components.Count} component(s): {string.Join(", ", components.Select(x => x.Id))}");
        }

        /// <summary>某个阶段里一个组件的预建条目：绑定好的回调、面包屑标签与责任程序集，都在 <see cref="Prepare"/> 时算一次。</summary>
        readonly struct Entry
        {
            internal readonly CLComponent Component;
            internal readonly Action Invoke;
            internal readonly string Label;
            internal readonly Assembly Owner;

            internal Entry(CLComponent component, Action invoke, string label, Assembly owner)
            {
                Component = component;
                Invoke = invoke;
                Label = label;
                Owner = owner;
            }
        }

        internal static void Bootstrap() => Run(bootstrapEntries);

        internal static void Awake() => Run(awakeEntries);

        internal static void Start() => Run(startEntries);

        internal static void Update() => Run(updateEntries);

        internal static void LateUpdate() => Run(lateUpdateEntries);

        internal static void Shutdown()
        {
            for (int i = shutdownEntries.Length - 1; i >= 0; i--)
            {
                Entry entry = shutdownEntries[i];
                RunOne(entry.Label, entry.Owner, entry.Invoke);
            }
        }

        static Entry[] Prepare(List<CLComponent> phaseComponents, string phase, Func<CLComponent, Action> bind)
        {
            var entries = new Entry[phaseComponents.Count];
            for (int i = 0; i < entries.Length; i++)
            {
                CLComponent component = phaseComponents[i];
                entries[i] = new Entry(component, bind(component), $"component {component.Id} {phase}", component.GetType().Assembly);
            }

            return entries;
        }

        static void Run(Entry[] entries)
        {
            for (int i = 0; i < entries.Length; i++)
            {
                Entry entry = entries[i];
                RunOne(entry.Label, entry.Owner, entry.Invoke);
            }
        }

        static void RunOne(string label, Assembly owner, Action action)
        {
            try
            {
                using (Diagnostics.DiagnosticsHost.Activity(label, owner))
                {
                    action();
                }
            }
            catch (Exception ex)
            {
                CLAPI.Errors.Report(ex, label, owner);
            }
        }

        static void SelectOverrides(string methodName, ICollection<CLComponent> destination)
        {
            foreach (CLComponent component in components)
            {
                // 必须按签名取无参实例重载：组件可以另有同名的静态便捷入口
                // （如 CLEventComponent.Start(string)），只按名字取会抛 AmbiguousMatchException。
                MethodInfo method = component.GetType().GetMethod(
                    methodName,
                    BindingFlags.Public | BindingFlags.Instance,
                    binder: null,
                    types: Type.EmptyTypes,
                    modifiers: null);
                if (method?.DeclaringType != typeof(CLComponent))
                {
                    destination.Add(component);
                }
            }
        }

        static void Collect(string directory, ICollection<string> files)
        {
            if (!Directory.Exists(directory))
            {
                return;
            }

            foreach (string file in Directory.GetFiles(directory, "CradleLoader*.dll", SearchOption.TopDirectoryOnly))
            {
                files.Add(file);
            }
        }
    }
}
