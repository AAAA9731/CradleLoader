using System;
using System.Collections.Generic;
using System.Linq;
using CradleLoader.Loader.Packages;
using Mono.Cecil;

namespace CradleLoader.Preloader
{
    /// <summary>
    /// Uses Cecil to find the entry class (a subclass of <c>CradleLoader.Loader.CLMod</c>) in a package's assemblies, and checks whether the package ships its own <c>[BepInPlugin]</c>.
    /// Reads metadata only; the package's dlls are not loaded into the process.
    /// </summary>
    internal static class ModEntryFinder
    {
        internal const string LoaderAssemblyName = "CradleLoader";
        internal const string ModBaseNamespace = "CradleLoader.Loader";
        internal const string ModBaseName = "CLMod";
        const string ModBaseFullName = ModBaseNamespace + "." + ModBaseName;
        const string BepInPluginFullName = "BepInEx.BepInPlugin";

        /// <summary>
        /// Finds the entry class in <paramref name="assemblies"/>; returns null when there is none (the generated plugin inherits CLMod directly).
        /// Throws <see cref="ModPackageException"/> when there is a <c>[BepInPlugin]</c>, more than one entry class, or an invalid entry class.
        /// <paramref name="isGameOrBepInEx"/> tells whether an assembly name belongs to the game, BepInEx or a system library: reaching one in the base class chain means the type is not a CLMod subclass, so it is not resolved;
        /// other assemblies (this package, other mod packages, ordinary BepInEx plugins or libraries) are resolved with the resolver of the modules that own them, and a warning is logged when that fails.
        /// <paramref name="unresolved"/> is true when some base class could not be resolved (usually a mod package dependency not yet installed), so entry classes may be missing; the caller then skips recording the hash so the search runs again next launch.
        /// </summary>
        internal static TypeDefinition Find(IEnumerable<AssemblyDefinition> assemblies, Func<string, bool> isGameOrBepInEx, string packageId, out bool unresolved)
        {
            unresolved = false;
            var candidates = new List<TypeDefinition>();
            foreach (AssemblyDefinition assembly in assemblies)
            {
                foreach (TypeDefinition type in AllTypes(assembly.MainModule))
                {
                    if (type.CustomAttributes.Any(a => a.AttributeType.FullName == BepInPluginFullName))
                    {
                        throw new ModPackageException($"Type '{type.FullName}' has [BepInPlugin]. A mod package must not declare its own BepInEx plugin; derive the entry class from CLMod instead.");
                    }

                    if (type.IsClass && !type.IsValueType && !type.IsInterface && !type.IsAbstract && DerivesFromModBase(type, isGameOrBepInEx, packageId, ref unresolved))
                    {
                        candidates.Add(type);
                    }
                }
            }

            if (candidates.Count == 0)
            {
                return null;
            }

            if (candidates.Count > 1)
            {
                throw new ModPackageException("More than one entry class derives from CLMod: "
                    + string.Join(", ", candidates.Select(t => t.FullName)) + ". A mod package can have only one.");
            }

            TypeDefinition entry = candidates[0];
            if (!IsVisible(entry))
            {
                throw new ModPackageException($"Entry class '{entry.FullName}' must be public.");
            }

            if (entry.IsSealed)
            {
                throw new ModPackageException($"Entry class '{entry.FullName}' must not be sealed.");
            }

            if (entry.HasGenericParameters)
            {
                throw new ModPackageException($"Entry class '{entry.FullName}' must not be generic.");
            }

            bool hasConstructor = entry.Methods.Any(m => m.IsConstructor && !m.IsStatic && !m.HasParameters
                                                         && (m.IsPublic || m.IsFamily || m.IsFamilyOrAssembly));
            if (!hasConstructor)
            {
                throw new ModPackageException($"Entry class '{entry.FullName}' must have a public or protected parameterless constructor.");
            }

            return entry;
        }

        /// <summary>All types, including nested types.</summary>
        static IEnumerable<TypeDefinition> AllTypes(ModuleDefinition module)
        {
            var pending = new Stack<TypeDefinition>(module.Types);
            while (pending.Count > 0)
            {
                TypeDefinition type = pending.Pop();
                yield return type;
                foreach (TypeDefinition nested in type.NestedTypes)
                {
                    pending.Push(nested);
                }
            }
        }

        /// <summary>
        /// Walks up the base class chain looking for CradleLoader's CLMod. Other CradleLoader types and game/BepInEx/system library types cannot be CLMod subclasses, so the walk stops there;
        /// base classes in other assemblies (ordinary BepInEx plugins or libraries, other mod packages) are resolved and the walk continues. A base class that cannot be resolved counts as "no" and logs a warning:
        /// otherwise the author only sees the mod as "loaded" while the entry class never runs, with no way to find out why. Sets <paramref name="unresolved"/> to true when resolution fails.
        /// </summary>
        static bool DerivesFromModBase(TypeDefinition type, Func<string, bool> isGameOrBepInEx, string packageId, ref bool unresolved)
        {
            TypeReference current = type.BaseType;
            for (int depth = 0; current != null && depth < 64; depth++)
            {
                string scope = ScopeName(current);
                if (current.FullName == ModBaseFullName && scope == LoaderAssemblyName)
                {
                    return true;
                }

                TypeDefinition definition = current as TypeDefinition;
                if (definition == null)
                {
                    if (scope == null || scope == LoaderAssemblyName || isGameOrBepInEx(scope))
                    {
                        return false;
                    }

                    try
                    {
                        definition = current.Resolve();
                    }
                    catch (AssemblyResolutionException)
                    {
                        definition = null;
                    }

                    if (definition == null)
                    {
                        // Entry classes may still follow the base class; record this so the installer skips the hash and searches again next time.
                        unresolved = true;
                        ModPreloader.Logger.LogWarning(
                            $"Mod package '{packageId}': cannot find {current.FullName} (assembly {scope}), the base class of {type.FullName}, so {type.FullName} is not used as the entry class. " +
                            $"If it is meant to be the entry class, put {scope}.dll in the package's Assemblies/ or in BepInEx/plugins, or declare the mod package that provides it as a dependency.");
                        return false;
                    }
                }

                current = definition.BaseType;
            }

            return false;
        }

        /// <summary>Name of the assembly a type reference lives in; types in the same module use the module's assembly.</summary>
        static string ScopeName(TypeReference type)
        {
            TypeReference element = type.GetElementType();
            return element.Scope switch
            {
                AssemblyNameReference reference => reference.Name,
                ModuleDefinition module => module.Assembly?.Name.Name,
                _ => element.Module?.Assembly?.Name.Name,
            };
        }

        static bool IsVisible(TypeDefinition type)
        {
            for (TypeDefinition current = type; current != null; current = current.DeclaringType)
            {
                if (!(current.IsPublic || current.IsNestedPublic))
                {
                    return false;
                }
            }

            return true;
        }
    }

    /// <summary>
    /// Assembly resolver for Cecil that only knows two kinds: the packages being installed now (in memory), and assemblies whose path <c>pathOf</c> gives
    /// (other installed packages, plugins or libraries in BepInEx/plugins and patchers, BepInEx/core, the game's Managed; read whole into memory, so files are not held open or loaded into the process).
    /// Returns null when not found, and Cecil treats the base class as unresolvable.
    /// BepInEx's <c>TypeLoader.CecilResolver</c> is not used: it reads by path, keeps files open, and also finds the old files from the last install in <c>plugins/CradleLoader.Mods/</c> that are about to be replaced.
    /// </summary>
    internal sealed class ModAssemblyResolver : IAssemblyResolver
    {
        readonly Func<string, string> pathOf;
        readonly Dictionary<string, AssemblyDefinition> cache = new(StringComparer.OrdinalIgnoreCase);
        readonly List<AssemblyDefinition> owned = new();

        /// <param name="pathOf">Assembly name → full path of its dll (other packages or existing assemblies outside the package); returns null when not found.</param>
        internal ModAssemblyResolver(Func<string, string> pathOf)
        {
            this.pathOf = pathOf;
        }

        /// <summary>Reads an in-memory dll and registers it as resolvable; throws <see cref="BadImageFormatException"/> when it is not a managed assembly.</summary>
        internal AssemblyDefinition Read(byte[] bytes)
        {
            AssemblyDefinition assembly = AssemblyDefinition.ReadAssembly(new System.IO.MemoryStream(bytes), Parameters());
            owned.Add(assembly);
            if (!cache.ContainsKey(assembly.Name.Name))
            {
                cache[assembly.Name.Name] = assembly;
            }

            return assembly;
        }

        public AssemblyDefinition Resolve(AssemblyNameReference name) => Resolve(name, null);

        public AssemblyDefinition Resolve(AssemblyNameReference name, ReaderParameters parameters)
        {
            if (cache.TryGetValue(name.Name, out AssemblyDefinition cached))
            {
                return cached;
            }

            AssemblyDefinition assembly = null;
            string path = pathOf(name.Name);
            if (path != null && System.IO.File.Exists(path))
            {
                try
                {
                    assembly = AssemblyDefinition.ReadAssembly(new System.IO.MemoryStream(System.IO.File.ReadAllBytes(path)), Parameters());
                    owned.Add(assembly);
                }
                catch (BadImageFormatException)
                {
                    assembly = null;
                }
            }

            cache[name.Name] = assembly;
            return assembly;
        }

        public void Dispose()
        {
            foreach (AssemblyDefinition assembly in owned)
            {
                assembly.Dispose();
            }

            owned.Clear();
            cache.Clear();
        }

        ReaderParameters Parameters() => new() { AssemblyResolver = this, ReadingMode = ReadingMode.Immediate };
    }
}
