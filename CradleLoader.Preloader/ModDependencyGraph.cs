using System;
using System.Collections.Generic;
using System.Linq;
using CradleLoader.Loader.Packages;

namespace CradleLoader.Preloader
{
    /// <summary>要装的包之间的依赖图：找出循环依赖，给出安装顺序（被依赖的在前）。只看包之间的依赖，依赖普通插件的边不在图里。</summary>
    internal sealed class ModDependencyGraph
    {
        readonly List<ModPackageRecord> packages;
        readonly Dictionary<string, ModPackageRecord> byId = new(StringComparer.OrdinalIgnoreCase);

        internal ModDependencyGraph(IEnumerable<ModPackageRecord> packages)
        {
            this.packages = packages.ToList();
            foreach (ModPackageRecord package in this.packages)
            {
                byId[package.Id] = package;
            }
        }

        /// <summary>
        /// 在环上的包，按环分组（Tarjan 强连通分量里大于一个包的那些；依赖自己在读清单时就拒绝了）。
        /// 每组按 <see cref="packages"/> 的顺序排列。
        /// </summary>
        internal List<List<ModPackageRecord>> FindCycles()
        {
            var index = new Dictionary<ModPackageRecord, int>();
            var low = new Dictionary<ModPackageRecord, int>();
            var stack = new Stack<ModPackageRecord>();
            var onStack = new HashSet<ModPackageRecord>();
            var cycles = new List<List<ModPackageRecord>>();
            int next = 0;

            void Visit(ModPackageRecord package)
            {
                index[package] = low[package] = next++;
                stack.Push(package);
                onStack.Add(package);

                foreach (ModPackageRecord dependency in DependenciesOf(package))
                {
                    if (!index.ContainsKey(dependency))
                    {
                        Visit(dependency);
                        low[package] = Math.Min(low[package], low[dependency]);
                    }
                    else if (onStack.Contains(dependency))
                    {
                        low[package] = Math.Min(low[package], index[dependency]);
                    }
                }

                if (low[package] != index[package])
                {
                    return;
                }

                var component = new List<ModPackageRecord>();
                ModPackageRecord member;
                do
                {
                    member = stack.Pop();
                    onStack.Remove(member);
                    component.Add(member);
                }
                while (member != package);

                if (component.Count > 1)
                {
                    cycles.Add(packages.Where(component.Contains).ToList());
                }
            }

            foreach (ModPackageRecord package in packages)
            {
                if (!index.ContainsKey(package))
                {
                    Visit(package);
                }
            }

            return cycles;
        }

        /// <summary>安装顺序：每个包排在它依赖的包之后，其余保持原顺序。图里不能有环（先用 <see cref="FindCycles"/> 去掉）。</summary>
        internal List<ModPackageRecord> InstallOrder()
        {
            var order = new List<ModPackageRecord>();
            var visited = new HashSet<ModPackageRecord>();

            void Visit(ModPackageRecord package)
            {
                if (!visited.Add(package))
                {
                    return;
                }

                foreach (ModPackageRecord dependency in DependenciesOf(package))
                {
                    Visit(dependency);
                }

                order.Add(package);
            }

            foreach (ModPackageRecord package in packages)
            {
                Visit(package);
            }

            return order;
        }

        IEnumerable<ModPackageRecord> DependenciesOf(ModPackageRecord package)
        {
            foreach (ModDependencyRecord dependency in package.Dependencies)
            {
                if (byId.TryGetValue(dependency.Id, out ModPackageRecord target))
                {
                    yield return target;
                }
            }
        }
    }
}
