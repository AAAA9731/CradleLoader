using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace CradleLoader.Infra
{
    /// <summary>
    /// 类型扫描，从 <see cref="CLAPI.Types"/> 取。结果按程序集缓存；程序集里有加载失败的类型（<see cref="ReflectionTypeLoadException"/>）时跳过它们，不让整次扫描失败。
    /// 范围优先用 <see cref="InPlugins"/>；<see cref="InAppDomain"/> 连游戏本体的大程序集一起扫，慢得多。
    /// </summary>
    public sealed class TypesAPI
    {
        internal TypesAPI() { }

        // 程序集一旦加载，它的类型表就不会再变，缓存不存在失效问题。
        readonly Dictionary<Assembly, Type[]> cache = [];

        /// <summary>取一个程序集里所有能加载的类型；加载不了的类型（常因缺可选依赖）被剔除而不让整次扫描失败，结果按程序集缓存。</summary>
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

        /// <summary>BepInEx 已加载插件所在的程序集里的全部类型。绝大多数扫描都该用这个。</summary>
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

        /// <summary>整个 AppDomain 里的全部类型，含游戏本体程序集。慢，除非确有必要否则用 <see cref="InPlugins"/>。</summary>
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

        /// <summary>插件程序集里标了 <typeparamref name="TAttr"/> 的类型，连同该特性实例一起给出。</summary>
        public IEnumerable<(Type Type, TAttr Attribute)> InPluginsWith<TAttr>() where TAttr : Attribute
            => WithAttribute<TAttr>(InPlugins());

        /// <summary>整个 AppDomain 里标了 <typeparamref name="TAttr"/> 的类型。</summary>
        public IEnumerable<(Type Type, TAttr Attribute)> InAppDomainWith<TAttr>() where TAttr : Attribute
            => WithAttribute<TAttr>(InAppDomain());

        /// <summary>在给定类型集合里挑出标了 <typeparamref name="TAttr"/> 的；读特性本身也可能抛，逐个吞掉并继续，不让一个坏类型掀掉整次扫描。</summary>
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
