using System;
using System.Collections.Generic;
using System.Linq;
using CradleLoader.Addons.Authoring;
using CradleLoader.Addons.Catalog;
using CradleLoader.Addons.Definitions;

namespace CradleLoader.Addons.Runtime
{
    internal sealed class FacetRuntime
    {
        private readonly AddonCatalog catalog;
        private readonly AddonStateStore state;
        private readonly Dictionary<string, PluginSession> plugins = new Dictionary<string, PluginSession>(StringComparer.Ordinal);
        private readonly Dictionary<string, SkillSession> skills = new Dictionary<string, SkillSession>(StringComparer.Ordinal);
        /// <summary>Plugin/skill ids that failed to activate; not retried until unequipped or the save changes, so each sync does not report them again.</summary>
        private readonly HashSet<string> failed = new HashSet<string>(StringComparer.Ordinal);

        internal FacetRuntime(AddonCatalog catalog, AddonStateStore state)
        {
            this.catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
            this.state = state ?? throw new ArgumentNullException(nameof(state));
        }

        /// <summary>Obtained and enabled state keyed by Facet id; plugins and skills share one state table.</summary>
        internal bool IsObtained(string id) => state.IsObtained(id);

        internal bool IsEnabled(string id) => state.IsEnabled(id);

        internal void SyncPlugin(string id, bool obtained, bool enabled, bool persist)
        {
            PluginDefinition definition = catalog.GetPlugin(id);
            if (definition == null)
            {
                return;
            }

            enabled &= obtained;
            if (persist)
            {
                state.SetObtained(id, obtained);
                state.SetEnabled(id, enabled);
            }

            if (!enabled)
            {
                failed.Remove(id);
            }

            if (enabled && !plugins.ContainsKey(id) && !failed.Contains(id))
            {
                ActivatePlugin(definition);
            }
            else if (!enabled && plugins.TryGetValue(id, out PluginSession session))
            {
                plugins.Remove(id);
                session.Dispose();
            }
        }

        internal void SyncSkill(string id, bool obtained, bool enabled, bool persist)
        {
            SkillDefinition definition = catalog.GetSkill(id);
            if (definition == null)
            {
                return;
            }

            enabled &= obtained;
            if (persist)
            {
                state.SetObtained(id, obtained);
                state.SetEnabled(id, enabled);
            }

            if (!enabled)
            {
                failed.Remove(id);
            }

            if (enabled && !skills.ContainsKey(id) && !failed.Contains(id))
            {
                EnableSkill(definition);
            }
            else if (!enabled && skills.TryGetValue(id, out SkillSession session))
            {
                skills.Remove(id);
                session.Dispose();
            }
        }

        /// <summary>Calls Trigger when the skill is on and its Behavior implements <c>ISkillTriggerBehavior</c>; returns true on success. If Trigger throws, reports it and returns false.</summary>
        internal bool TriggerSkill(string id)
        {
            if (!skills.TryGetValue(id, out SkillSession session) || !(session.Behavior is ISkillTriggerBehavior trigger))
            {
                return false;
            }

            try
            {
                trigger.Trigger(session.Context);
                return true;
            }
            catch (Exception ex)
            {
                AddonDiagnostics.Report(ex, "triggering Addons skill " + id);
                return false;
            }
        }

        internal void UnlockOwnedFacets(string itemId, bool consumed)
        {
            foreach (PluginDefinition plugin in catalog.Plugins.Where(x =>
                string.Equals(x.ItemId, itemId, StringComparison.Ordinal)))
            {
                state.SetObtained(plugin.Id, true);
            }
            foreach (SkillDefinition skill in catalog.Skills.Where(x =>
                string.Equals(x.ItemId, itemId, StringComparison.Ordinal) &&
                (x.Unlock == AddonSkillUnlockPolicy.OwnItem ||
                 (consumed && x.Unlock == AddonSkillUnlockPolicy.ConsumeOwnerItem))))
            {
                // Turn on only at the first unlock; picking up the item again must not re-enable a skill the player turned off.
                if (!state.IsObtained(skill.Id))
                {
                    state.SetObtained(skill.Id, true);
                    state.SetEnabled(skill.Id, true);
                }
            }
        }

        /// <summary>Ends all plugin and skill sessions; called when the save changes, after which Behaviors are recreated from the new save's state.</summary>
        internal void EndSessions()
        {
            foreach (PluginSession session in plugins.Values.Reverse())
            {
                session.Dispose();
            }

            foreach (SkillSession session in skills.Values.Reverse())
            {
                session.Dispose();
            }

            plugins.Clear();
            skills.Clear();
            failed.Clear();
        }

        private void ActivatePlugin(PluginDefinition definition)
        {
            if (definition.BehaviorType == null)
            {
                return;
            }
            PluginSession session = null;
            try
            {
                var behavior = (IPluginBehavior)catalog.CreateBehavior(definition);
                session = new PluginSession(definition, behavior);
                behavior.Activate(session.Context, session.Lifetime);
                plugins.Add(definition.Id, session);
                session = null;
            }
            catch (Exception ex)
            {
                failed.Add(definition.Id);
                AddonDiagnostics.Report(AddonDiagnostics.Unwrap(ex), "activating Addons plugin " + definition.Id);
            }
            finally
            {
                session?.Dispose();
            }
        }

        private void EnableSkill(SkillDefinition definition)
        {
            if (definition.BehaviorType == null)
            {
                return;
            }
            SkillSession session = null;
            try
            {
                var behavior = (ISkillBehavior)catalog.CreateBehavior(definition);
                session = new SkillSession(definition, behavior);
                behavior.Enable(session.Context, session.Lifetime);
                skills.Add(definition.Id, session);
                session = null;
            }
            catch (Exception ex)
            {
                failed.Add(definition.Id);
                AddonDiagnostics.Report(AddonDiagnostics.Unwrap(ex), "enabling Addons skill " + definition.Id);
            }
            finally
            {
                session?.Dispose();
            }
        }

        private sealed class PluginSession : IDisposable
        {
            internal PluginSession(PluginDefinition definition, IPluginBehavior behavior)
            {
                Definition = definition;
                Behavior = behavior;
                Lifetime = new BehaviorLifetime();
                Context = new PluginContext(definition.ItemId, definition.Id);
            }
            internal PluginDefinition Definition { get; }
            internal IPluginBehavior Behavior { get; }
            internal BehaviorLifetime Lifetime { get; }
            internal PluginContext Context { get; }
            public void Dispose() => Lifetime.Dispose();
        }

        private sealed class SkillSession : IDisposable
        {
            internal SkillSession(SkillDefinition definition, ISkillBehavior behavior)
            {
                Definition = definition;
                Behavior = behavior;
                Lifetime = new BehaviorLifetime();
                Context = new SkillContext(definition.ItemId, definition.Id);
            }
            internal SkillDefinition Definition { get; }
            internal ISkillBehavior Behavior { get; }
            internal BehaviorLifetime Lifetime { get; }
            internal SkillContext Context { get; }
            public void Dispose() => Lifetime.Dispose();
        }

        private sealed class PluginContext : IPluginContext
        {
            internal PluginContext(string itemId, string pluginId) { ItemId = itemId; PluginId = pluginId; }
            public string ItemId { get; }
            public string PluginId { get; }
        }

        private sealed class SkillContext : ISkillContext
        {
            internal SkillContext(string itemId, string skillId) { ItemId = itemId; SkillId = skillId; }
            public string ItemId { get; }
            public string SkillId { get; }
        }
    }
}
