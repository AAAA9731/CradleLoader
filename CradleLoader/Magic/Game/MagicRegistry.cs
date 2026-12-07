using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using nel;
using CradleLoader.Enums;
using CradleLoader.Magic.Definitions;
using CradleLoader.Magic.Runtime;

namespace CradleLoader.Magic.Game
{
    /// <summary>
    /// Registry of custom magic, filled once at startup by <see cref="Discover"/>.
    /// When the mapping file cannot be read nothing is registered; a provider with a bad definition is skipped on its own.
    /// </summary>
    internal static class MagicRegistry
    {
        private static readonly Dictionary<MGKIND, MagicRegistration> ByKind =
            new Dictionary<MGKIND, MagicRegistration>();

        private static readonly Dictionary<string, MagicRegistration> ById =
            new Dictionary<string, MagicRegistration>(StringComparer.Ordinal);

        /// <summary>
        /// Extended values of <c>MGKIND</c>. Saves write MGKIND as <c>ushort</c> (<c>MagicSelector.writeBinaryTo</c>), so a number cannot change once assigned.
        /// Allocation: start 30000, limit 65535, persisted to <c>BepInEx/CradleLoader/enums/nel.MGKIND.txt</c>.
        /// 30000 lies in a gap of vanilla MGKIND (neither 0.29 nor 0.30 has values between 20000 and 40000); values already in the <c>MKind</c> table are also avoided.
        /// </summary>
        private static readonly EnumAllocation KindRange = EnumAllocation.Persistent(30000, max: ushort.MaxValue, isTaken: IsTakenByGame);

        private static EnumExtender<MGKIND> Kinds => CLAPI.Enums.For<MGKIND>(KindRange);

        /// <summary>Uses the <c>MKind.Get</c> overload with a return value: the out overload indexes a null dictionary when the MKind table is not loaded.</summary>
        private static bool IsTakenByGame(long value) => MKind.Get((MGKIND)value) != null;

        internal static bool IsReady { get; private set; }

        internal static IReadOnlyCollection<MagicRegistration> All => ByKind.Values;

        internal static bool TryGet(MGKIND kind, out MagicRegistration registration) =>
            ByKind.TryGetValue(kind, out registration);

        internal static bool TryGet(string magicId, out MagicRegistration registration) =>
            ById.TryGetValue(magicId, out registration);

        internal static bool IsCustom(MGKIND kind) => ByKind.ContainsKey(kind);

        /// <summary>
        /// Scans loaded assemblies for providers with <see cref="MagicDefinitionProviderAttribute"/>, builds definitions, assigns numeric Ids and registers names.
        /// A failing provider is dropped on its own; when the mapping file cannot be read the whole batch is abandoned.
        /// </summary>
        internal static void Discover(IEnumerable<Assembly> assemblies)
        {
            if (IsReady)
            {
                return;
            }

            if (!Kinds.IsAvailable)
            {
                MagicLog.Error("The magic id map could not be read; refusing to register anything this session.");
                return;
            }

            foreach (Assembly assembly in assemblies)
            {
                foreach (Type type in CLAPI.Types.Of(assembly))
                {
                    if (!HasProviderAttribute(type))
                    {
                        continue;
                    }

                    try
                    {
                        RegisterProvider(type);
                    }
                    catch (Exception ex)
                    {
                        CLAPI.Errors.Report(ex, "registering the magic provider " + type.FullName + ", so its magic is unavailable this session");
                    }
                }
            }

            IsReady = true;
            MagicLog.Info("Registered " + ByKind.Count + " custom magic definition(s).");
        }

        private static void RegisterProvider(Type providerType)
        {
            MethodInfo factory = providerType.GetMethod(
                MagicDefinitionProviderAttribute.FactoryMethodName,
                BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);

            if (factory == null || factory.GetParameters().Length != 0
                || !typeof(MagicDefinition).IsAssignableFrom(factory.ReturnType))
            {
                throw new MagicDefinitionException(
                    providerType.FullName + " must declare a parameterless static " +
                    MagicDefinitionProviderAttribute.FactoryMethodName + "() returning a MagicDefinition.");
            }

            var definition = (MagicDefinition)factory.Invoke(null, null);
            if (definition == null)
            {
                throw new MagicDefinitionException(
                    providerType.FullName + "." + MagicDefinitionProviderAttribute.FactoryMethodName + "() returned null.");
            }

            if (ById.TryGetValue(definition.Id, out MagicRegistration existing))
            {
                throw new MagicDefinitionException(
                    "Magic id '" + definition.Id + "' is declared twice: by " +
                    existing.Definition.ProviderAssembly.GetName().Name + " and by " +
                    definition.ProviderAssembly.GetName().Name + ".");
            }

            string enumName = ToEnumName(definition.Id);
            if (Enum.IsDefined(typeof(MGKIND), enumName))
            {
                throw new MagicDefinitionException(
                    "Magic id '" + definition.Id + "' maps to the existing vanilla enum name '" + enumName + "'.");
            }

            foreach (MagicRegistration registered in ByKind.Values)
            {
                if (string.Equals(registered.EnumName, enumName, StringComparison.Ordinal))
                {
                    throw new MagicDefinitionException(
                        "Magic ids '" + registered.Definition.Id + "' and '" + definition.Id +
                        "' both map to the enum name '" + enumName + "'.");
                }
            }

            // Assign the numeric Id and register the name so FEnum<MGKIND> can parse both ways by name.
            MGKIND kind = Kinds.Add(definition.Id, definition, enumName).Value;
            if (ByKind.ContainsKey(kind))
            {
                throw new MagicDefinitionException(
                    "Numeric id " + (int)kind + " is already in use; the magic id map is inconsistent.");
            }

            var registration = new MagicRegistration(definition, kind, enumName);
            ByKind.Add(kind, registration);
            ById.Add(definition.Id, registration);
        }

        /// <summary>
        /// <c>mymod.fire_ball</c> → <c>MYMOD_FIRE_BALL</c>: dots become underscores, then everything is uppercased.
        /// </summary>
        private static string ToEnumName(string magicId) =>
            magicId.Replace('.', '_').ToUpper(CultureInfo.InvariantCulture);

        private static bool HasProviderAttribute(Type type)
        {
            try
            {
                return type.IsClass
                    && type.GetCustomAttribute<MagicDefinitionProviderAttribute>(false) != null;
            }
            catch (Exception)
            {
                // Reading attributes throws when the attribute's assembly is missing; such types are skipped.
                return false;
            }
        }
    }
}
