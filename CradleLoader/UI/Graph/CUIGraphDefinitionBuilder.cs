using System;
using System.Collections.Generic;

namespace CradleLoader.UI
{
    /// <summary>构造 <see cref="CUIGraphDefinition"/> 的 fluent builder；生成代码与手写代码共用。</summary>
    public sealed class CUIGraphDefinitionBuilder
    {
        private readonly string name;
        private readonly List<CUINodeDefinition> nodes = new List<CUINodeDefinition>();
        private readonly List<CUIEdge> edges = new List<CUIEdge>();
        private readonly HashSet<(string source, string trigger)> edgeKeys = new HashSet<(string, string)>();
        private string entryNodeKey;

        internal CUIGraphDefinitionBuilder(string name)
        {
            this.name = name;
        }

        public CUIGraphDefinitionBuilder Node(string key, string cuiName)
        {
            if (string.IsNullOrEmpty(key))
            {
                throw new ArgumentException("Node key cannot be empty", nameof(key));
            }

            if (string.IsNullOrEmpty(cuiName))
            {
                throw new ArgumentException("CUI name cannot be empty", nameof(cuiName));
            }

            nodes.Add(new CUINodeDefinition(key, cuiName));
            return this;
        }

        public CUIGraphDefinitionBuilder Entry(string nodeKey)
        {
            entryNodeKey = nodeKey;
            return this;
        }

        public CUIGraphDefinitionBuilder Edge(string sourceKey, string triggerKey, string targetKey, bool blocking)
        {
            if (string.IsNullOrEmpty(sourceKey))
            {
                throw new ArgumentException("Source node key cannot be empty", nameof(sourceKey));
            }

            if (string.IsNullOrEmpty(triggerKey))
            {
                throw new ArgumentException("Trigger key cannot be empty", nameof(triggerKey));
            }

            if (string.IsNullOrEmpty(targetKey))
            {
                throw new ArgumentException("Target node key cannot be empty", nameof(targetKey));
            }

            if (!edgeKeys.Add((sourceKey, triggerKey)))
            {
                throw new InvalidOperationException($"Duplicate edge in graph \"{name}\": ({sourceKey}, {triggerKey})");
            }

            edges.Add(new CUIEdge(sourceKey, triggerKey, targetKey, blocking));
            return this;
        }

        /// <summary>一条退出边：触发时调用 <see cref="CUISolution.Stop"/> 退出整个状态机，而非跳到某个节点。</summary>
        public CUIGraphDefinitionBuilder ExitEdge(string sourceKey, string triggerKey)
            => Edge(sourceKey, triggerKey, CUIEdge.ExitNodeKey, blocking: true);

        /// <summary>构造出的 <see cref="CUIGraphDefinition"/> 会在返回前跑一次 <see cref="CUIGraphDefinition.Validate"/>。</summary>
        public CUIGraphDefinition Build()
        {
            var definition = new CUIGraphDefinition(name, entryNodeKey, nodes, edges);
            definition.Validate();
            return definition;
        }
    }
}
