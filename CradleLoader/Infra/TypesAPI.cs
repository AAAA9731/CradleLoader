using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace CradleLoader.Infra
{
    /// <summary>
    /// Type scanning, from <see cref="CLAPI.Types"/>. Results are cached per assembly; types in an assembly that fail to load (<see cref="ReflectionTypeLoadException"/>) are skipped instead of failing the whole scan.
    /// Prefer <see cref="InPlugins"/> for scope; <see cref="InAppDomain"/> also scans the game's large assemblies and is much slower.
    /// </summary>
    public sealed class TypesAPI
    {
        internal TypesAPI() { }

        // Once an assembly is loaded its type table never changes, so the cache never needs invalidating.
        readonly Dictionary<Assembly, Type[]> cache = [];

        /// <summary>Gets all loadable types in an assembly; types that cannot load (often missing optional dependencies) are dropped instead of failing the whole scan, and results are cached per assembly.</summary>
        public IReadOnlyList<Type> Of(Assembly assembly)
        {
            if (assembly == null)
            {
                return [];
            }

            if (cache.TryGetValue(assembly, out Type[] cached))
            {
                return cached;
            }

            Type[] types;
            try
            {
                types = assembly.GetTypes();
            }
            catch (ReflectionTypeLoadException e)
            {
                types = e.Types.Where(t => t != null).ToArray();
                string name = assembly.GetName().Name;
                string errors = string.Join("; ", (e.LoaderExceptions ?? Array.Empty<Exception>())
                    .Where(x => x != null)
                    .Select(x => x.Message)
                    .Distinct()
                    .Take(3));
                Plugin.Logger.LogWarning($"[CradleLoader.Types] {e.Types.Count(t => t == null)} type(s) in {name} ({Loader.ModulesAPI.ModNameOf(assembly) ?? name}) could not be loaded and are skipped: {errors}");
            }
            catch (Exception e)
            {
                Plugin.Logger.LogWarning($"[CradleLoader.Types] Failed to read the types of {assembly.GetName().Name}: {e.Message}");
                types = [];
            }

            cache[assembly] = types;
            return types;
        }

        /// <summary>All types in the assemblies of plugins BepInEx has loaded. Most scans should use this.</summary>
        public IEnumerable<Type> InPlugins()
        {
            foreach (Assembly assembly in CLAPI.Modules.PluginAssemblies)
            {
                foreach (Type type in Of(assembly))
                {
                    yield return type;
                }
            }
        }

        /// <summary>All types in the whole AppDomain, including the game's assemblies. Slow; use <see cref="InPlugins"/> unless really needed.</summary>
        public IEnumerable<Type> InAppDomain()
        {
            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                foreach (Type type in Of(assembly))
                {
                    yield return type;
                }
            }
        }

        /// <summary>Types in plugin assemblies marked with <typeparamref name="TAttr"/>, together with the attribute instance.</summary>
        public IEnumerable<(Type Type, TAttr Attribute)> InPluginsWith<TAttr>() where TAttr : Attribute
            => WithAttribute<TAttr>(InPlugins());

        /// <summary>Types in the whole AppDomain marked with <typeparamref name="TAttr"/>.</summary>
        public IEnumerable<(Type Type, TAttr Attribute)> InAppDomainWith<TAttr>() where TAttr : Attribute
            => WithAttribute<TAttr>(InAppDomain());

        /// <summary>Picks the types marked with <typeparamref name="TAttr"/> from the given set; reading the attribute itself may throw, so each failure is swallowed and the scan continues, so one bad type cannot sink the whole scan.</summary>
        public IEnumerable<(Type Type, TAttr Attribute)> WithAttribute<TAttr>(IEnumerable<Type> types)
            where TAttr : Attribute
        {
            foreach (Type type in types)
            {
                TAttr attribute;
                try
                {
                    attribute = (TAttr)Attribute.GetCustomAttribute(type, typeof(TAttr));
                }
                catch (Exception e)
                {
                    Plugin.Logger.LogWarning($"[CradleLoader.Types] Failed to read {typeof(TAttr).Name} on {type.FullName}: {e.Message}");
                    continue;
                }

                if (attribute != null)
                {
                    yield return (type, attribute);
                }
            }
        }
    }
}
