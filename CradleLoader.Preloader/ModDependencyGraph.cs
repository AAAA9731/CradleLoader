using System;
using System.Collections.Generic;
using System.Linq;
using CradleLoader.Loader.Packages;

namespace CradleLoader.Preloader
{
    /// <summary>Dependency graph between the packages to install: finds dependency cycles and gives the install order (dependencies first). Only package-to-package dependencies are in the graph; dependencies on ordinary plugins are not.</summary>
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
        /// Packages on cycles, grouped by cycle (Tarjan strongly connected components with more than one package; self-dependency is already rejected when the manifest is read).
        /// Each group is ordered as in <see cref="packages"/>.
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

        /// <summary>Install order: each package comes after the packages it depends on; the rest keep their original order. The graph must have no cycles (remove them with <see cref="FindCycles"/> first).</summary>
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
