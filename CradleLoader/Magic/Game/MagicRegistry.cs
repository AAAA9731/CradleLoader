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
    /// 自定义魔法的注册表，由 <see cref="Discover"/> 在启动时填充一次。
    /// 映射文件无法读取时整批不注册；单个提供器的定义有误时只跳过它。
    /// </summary>
    internal static class MagicRegistry
    {
        private static readonly Dictionary<MGKIND, MagicRegistration> ByKind =
            new Dictionary<MGKIND, MagicRegistration>();

        private static readonly Dictionary<string, MagicRegistration> ById =
            new Dictionary<string, MagicRegistration>(StringComparer.Ordinal);

        /// <summary>
        /// <c>MGKIND</c> 的扩展值。存档按 <c>ushort</c> 写 MGKIND（<c>MagicSelector.writeBinaryTo</c>），数字一旦分配就不能改。
        /// 分配参数：起点 30000，上限 65535，持久化到 <c>BepInEx/CradleLoader/enums/nel.MGKIND.txt</c>。
        /// 30000 在原版 MGKIND 的空档内（0.29、0.30 均无 2 万到 4 万之间的值）；另外避开已放进 <c>MKind</c> 表的值。
        /// </summary>
        private static readonly EnumAllocation KindRange = EnumAllocation.Persistent(30000, max: ushort.MaxValue, isTaken: IsTakenByGame);

        private static EnumExtender<MGKIND> Kinds => CLAPI.Enums.For<MGKIND>(KindRange);

        /// <summary>用返回值的 <c>MKind.Get</c> 重载：out 重载在 MKind 表未加载时会对 null 字典取值。</summary>
        private static bool IsTakenByGame(long value) => MKind.Get((MGKIND)value) != null;

        internal static bool IsReady { get; private set; }

        internal static IReadOnlyCollection<MagicRegistration> All => ByKind.Values;

        internal static bool TryGet(MGKIND kind, out MagicRegistration registration) =>
            ByKind.TryGetValue(kind, out registration);

        internal static bool TryGet(string magicId, out MagicRegistration registration) =>
            ById.TryGetValue(magicId, out registration);

        internal static bool IsCustom(MGKIND kind) => ByKind.ContainsKey(kind);

        /// <summary>
        /// 扫描已加载程序集里带 <see cref="MagicDefinitionProviderAttribute"/> 的提供器，建立定义、分配数字 Id 并登记名称。
        /// 单个提供器出错只丢掉它自己；映射文件无法读取时整批放弃。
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
                        CLAPI.Errors.Report(ex, "registering the magic provider " + type.FullName);
                        MagicLog.Error(
                            "The magic declared by " + type.FullName + " is unavailable this session: " + ex.Message);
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

            // 分配数字 Id 并登记名字，让 FEnum<MGKIND> 能按名字双向解析。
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
        /// <c>mymod.fire_ball</c> → <c>MYMOD_FIRE_BALL</c>：点换成下划线，再全部大写。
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
                // 特性所在程序集缺失时读取特性会抛；这种类型直接跳过。
                return false;
            }
        }
    }
}
