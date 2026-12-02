using System.Collections.Generic;
using System.Reflection;
using CradleLoader.Components;

namespace CradleLoader.Addons
{
    /// <summary>自定义物品、插件与技能扩展的组件边界。</summary>
    public sealed class CLAddonsComponent : CLComponent
    {
        public override string Id => "CradleLoader.Addons";
        public override int Order => 400;

        public override void Bootstrap() => AddonRuntime.RegisterPersistence();

        public override void Start()
        {
            AddonRuntime.Initialize(CandidateAssemblies());
        }

        public override void Shutdown() => AddonRuntime.Shutdown();

        public override void Update() => AddonRuntime.Pump();

        private static IEnumerable<Assembly> CandidateAssemblies()
        {
            var seen = new HashSet<Assembly>();

            foreach (Assembly assembly in CLAPI.Modules.ComponentAssemblies)
            {
                if (seen.Add(assembly))
                {
                    yield return assembly;
                }
            }

            foreach (Assembly assembly in CLAPI.Modules.PluginAssemblies)
            {
                if (seen.Add(assembly))
                {
                    yield return assembly;
                }
            }
        }
    }
}
