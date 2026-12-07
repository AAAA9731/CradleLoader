using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using CradleLoader.Addons.Composition;
using CradleLoader.Addons.Definitions;
using CradleLoader.Addons.Runtime;
using CradleLoader.Content;

namespace CradleLoader.Addons.Catalog
{
    /// <summary>
    /// Discovers Providers (static factory methods) in each assembly by reflection → validates each entry → assembles one immutable
    /// <see cref="AddonCatalog"/>. A faulty definition is only reported and skipped, without affecting the others.
    /// </summary>
    internal static class AddonCatalogBuilder
    {
        /// <summary>The three definition Providers share one factory method name; FactoryMethodName on each attribute is this.</summary>
        private const string DefinitionFactoryMethodName = ItemDefinitionProviderAttribute.FactoryMethodName;

        private const BindingFlags FactoryLookup =
            BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        internal static AddonCatalog Discover(
            IEnumerable<Assembly> assemblies,
            IModifierSink modifiers,
            IAddonStateStore state)
        {
            Assembly[] candidates = assemblies.Where(x => x != null).Distinct().ToArray();
            AddonServiceProvider services = BuildServices(candidates, modifiers, state);

            var items = new ContentCatalog<string, ItemDefinition>(StringComparer.Ordinal, ContentConflictPolicy.KeepFirst);
            var plugins = new ContentCatalog<string, PluginDefinition>(StringComparer.Ordinal, ContentConflictPolicy.KeepFirst);
            var skills = new ContentCatalog<string, SkillDefinition>(StringComparer.Ordinal, ContentConflictPolicy.KeepFirst);
            var overlays = new ContentCatalog<string, ItemOverlay>(StringComparer.Ordinal, ContentConflictPolicy.KeepFirst);

            foreach (Assembly assembly in candidates)
            {
                foreach (Type type in CLAPI.Types.Of(assembly))
                {
                    TryRegister(type, typeof(ItemDefinitionProviderAttribute), items);
                    TryRegister(type, typeof(PluginDefinitionProviderAttribute), plugins);
                    TryRegister(type, typeof(SkillDefinitionProviderAttribute), skills);
                    TryRegisterOverlay(type, overlays);
                }
            }

            RemoveSkillsSharingPluginIds(skills, plugins);
            ValidateBehaviors(items, services, x => x.Id, x => x.BehaviorType);
            ValidateBehaviors(plugins, services, x => x.Id, x => x.BehaviorType);
            ValidateBehaviors(skills, services, x => x.Id, x => x.BehaviorType);
            ValidateBehaviors(overlays, services, x => x.Id, x => x.BehaviorType);

            Dictionary<string, ItemRegistration> registrations = LinkFacetsToItems(items, plugins, skills);
            RemoveOrphans(plugins, "Plugin", x => x.ItemId, registrations);
            RemoveOrphans(skills, "Skill", x => x.ItemId, registrations);

            return new AddonCatalog(
                registrations,
                plugins.Snapshot,
                skills.Snapshot,
                overlays.Snapshot,
                services);
        }

        private static AddonServiceProvider BuildServices(
            IEnumerable<Assembly> assemblies,
            IModifierSink modifiers,
            IAddonStateStore state)
        {
            var collection = new AddonServiceCollection();
            collection.AddSingleton(modifiers ?? throw new ArgumentNullException(nameof(modifiers)));
            collection.AddSingleton(state ?? throw new ArgumentNullException(nameof(state)));
            foreach (Assembly assembly in assemblies)
            {
                foreach (Type type in CLAPI.Types.Of(assembly))
                {
                    if (type.IsAbstract || !typeof(IAddonModule).IsAssignableFrom(type)
                        || !IsProvider(type, typeof(AddonModuleAttribute)))
                    {
                        continue;
                    }

                    try
                    {
                        var module = (IAddonModule)Activator.CreateInstance(type, nonPublic: true);
                        var staged = new AddonServiceCollection();
                        module.Configure(staged);
                        collection.AddRange(staged);
                    }
                    catch (Exception ex)
                    {
                        AddonDiagnostics.Report(ex, "configuring Addons module " + type.FullName);
                    }
                }
            }

            return collection.Build();
        }

        private static void TryRegister<TDefinition>(
            Type providerType,
            Type attributeType,
            ContentCatalog<string, TDefinition> definitions)
            where TDefinition : AddonDefinition
        {
            if (!IsProvider(providerType, attributeType))
            {
                return;
            }

            try
            {
                TDefinition definition = InvokeFactory<TDefinition>(providerType, DefinitionFactoryMethodName);
                if (definitions.TryGet(definition.Id, out TDefinition existing))
                {
                    throw new AddonDefinitionException(
                        "Definition id '" + definition.Id + "' is declared twice by " +
                        existing.ProviderAssembly.GetName().Name + " and " +
                        definition.ProviderAssembly.GetName().Name + ".");
                }

                definitions.TryRegister(definition.Id, definition, definition.ProviderAssembly.FullName);
            }
            catch (Exception ex)
            {
                AddonDiagnostics.Report(
                    AddonDiagnostics.Unwrap(ex),
                    "registering Addons provider " + providerType.FullName);
            }
        }

        private static void TryRegisterOverlay(Type providerType, ContentCatalog<string, ItemOverlay> overlays)
        {
            if (!IsProvider(providerType, typeof(ItemOverlayProviderAttribute)))
            {
                return;
            }

            try
            {
                ItemOverlay overlay = InvokeFactory<ItemOverlay>(
                    providerType,
                    ItemOverlayProviderAttribute.FactoryMethodName);
                if (overlays.TryGet(overlay.Id, out _))
                {
                    throw new AddonDefinitionException("Overlay id '" + overlay.Id + "' is declared twice.");
                }

                overlays.TryRegister(overlay.Id, overlay, providerType.Assembly.FullName);
            }
            catch (Exception ex)
            {
                AddonDiagnostics.Report(
                    AddonDiagnostics.Unwrap(ex),
                    "registering Addons Overlay provider " + providerType.FullName);
            }
        }

        /// <summary>Discovery shape agreed for third-party Addons: an attribute on the Provider class + a parameterless static factory method.</summary>
        private static TResult InvokeFactory<TResult>(Type providerType, string methodName)
            where TResult : class
        {
            MethodInfo factory = providerType.GetMethod(methodName, FactoryLookup);
            if (factory == null || factory.GetParameters().Length != 0
                || !typeof(TResult).IsAssignableFrom(factory.ReturnType))
            {
                throw new AddonDefinitionException(
                    providerType.FullName + " must declare a parameterless static " + methodName +
                    "() returning " + typeof(TResult).Name + ".");
            }

            return (TResult)factory.Invoke(null, null)
                ?? throw new AddonDefinitionException(
                    providerType.FullName + "." + methodName + "() returned null.");
        }

        /// <summary>Plugins and skills share one obtained/enabled state table; with the same id the skill gives way to the plugin.</summary>
        private static void RemoveSkillsSharingPluginIds(
            ContentCatalog<string, SkillDefinition> skills,
            ContentCatalog<string, PluginDefinition> plugins)
        {
            IReadOnlyDictionary<string, PluginDefinition> declaredPlugins = plugins.Snapshot;
            foreach (string id in skills.Snapshot.Keys.ToArray())
            {
                if (!declaredPlugins.ContainsKey(id))
                {
                    continue;
                }

                AddonDiagnostics.Report(
                    new AddonDefinitionException(
                        "Skill '" + id + "' uses the same id as a plugin; plugins and skills share one state table."),
                    "linking Addons skill " + id);
                skills.Remove(id);
            }
        }

        /// <summary>When building the catalog, checks that the service container can construct the behavior types; definitions that cannot be constructed are reported individually and removed.</summary>
        private static void ValidateBehaviors<TDefinition>(
            ContentCatalog<string, TDefinition> definitions,
            AddonServiceProvider services,
            Func<TDefinition, string> idOf,
            Func<TDefinition, Type> behaviorTypeOf)
        {
            foreach (KeyValuePair<string, TDefinition> entry in definitions.Snapshot.ToArray())
            {
                Type behaviorType = behaviorTypeOf(entry.Value);
                if (behaviorType == null)
                {
                    continue;
                }

                try
                {
                    services.Validate(behaviorType);
                }
                catch (Exception ex)
                {
                    AddonDiagnostics.Report(
                        AddonDiagnostics.Unwrap(ex),
                        "validating Addons behavior for " + idOf(entry.Value));
                    definitions.Remove(entry.Key);
                }
            }
        }

        /// <summary>When even the attributes cannot load (missing dependency, type load failure), the whole type can only be skipped.</summary>
        private static bool IsProvider(Type type, Type attributeType)
        {
            try
            {
                return type.IsClass && type.GetCustomAttribute(attributeType, false) != null;
            }
            catch
            {
                return false;
            }
        }

        private static Dictionary<string, ItemRegistration> LinkFacetsToItems(
            ContentCatalog<string, ItemDefinition> items,
            ContentCatalog<string, PluginDefinition> plugins,
            ContentCatalog<string, SkillDefinition> skills)
        {
            IReadOnlyDictionary<string, PluginDefinition> declaredPlugins = plugins.Snapshot;
            IReadOnlyDictionary<string, SkillDefinition> declaredSkills = skills.Snapshot;
            var registrations = new Dictionary<string, ItemRegistration>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, ItemDefinition> entry in items.Snapshot)
            {
                registrations.Add(entry.Key, new ItemRegistration(
                    entry.Value,
                    OwnedBy(declaredPlugins.Values, entry.Key, x => x.ItemId),
                    OwnedBy(declaredSkills.Values, entry.Key, x => x.ItemId)));
            }

            return registrations;
        }

        private static TDefinition[] OwnedBy<TDefinition>(
            IEnumerable<TDefinition> facets,
            string itemId,
            Func<TDefinition, string> ownerItemIdOf)
            where TDefinition : AddonDefinition =>
            facets.Where(x => string.Equals(ownerItemIdOf(x), itemId, StringComparison.Ordinal))
                .OrderBy(x => x.Id, StringComparer.Ordinal)
                .ToArray();

        /// <summary>Facets whose target item does not exist are left out of the final catalog; each is reported individually without affecting other definitions.</summary>
        private static void RemoveOrphans<TDefinition>(
            ContentCatalog<string, TDefinition> facets,
            string kind,
            Func<TDefinition, string> ownerItemIdOf,
            IReadOnlyDictionary<string, ItemRegistration> items)
            where TDefinition : AddonDefinition
        {
            foreach (TDefinition facet in facets.Snapshot.Values.ToArray())
            {
                string ownerItemId = ownerItemIdOf(facet);
                if (items.ContainsKey(ownerItemId))
                {
                    continue;
                }

                AddonDiagnostics.Report(
                    new AddonDefinitionException(
                        kind + " '" + facet.Id + "' targets missing item '" + ownerItemId + "'."),
                    "linking Addons " + kind.ToLowerInvariant() + " " + facet.Id);
                facets.Remove(facet.Id);
            }
        }
    }
}
