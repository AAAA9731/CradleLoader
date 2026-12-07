using System;
using System.Collections.Generic;
using System.Reflection;
using CradleLoader.Magic.Authoring;

namespace CradleLoader.Magic.Definitions
{
    /// <summary>
    /// 一条魔法定义不合法时抛出的启动期错误。
    /// </summary>
    public sealed class MagicDefinitionException : Exception
    {
        /// <summary>用说明文字新建异常；说明里写着是哪条魔法、哪一项不合法。</summary>
        public MagicDefinitionException(string message) : base(message) { }
    }

    /// <summary>
    /// 生成代码的组装入口，生成器只调这里的方法。加字段时同时改这里和 <c>MagicCSharpEmitter</c>。
    /// </summary>
    public sealed class MagicDefinitionBuilder
    {
        private readonly string id;
        private readonly List<MagicPropertyEntry> properties = new List<MagicPropertyEntry>();
        private readonly HashSet<string> propertyNames = new HashSet<string>(StringComparer.Ordinal);

        private int mpCost;
        private float castTime;
        private float mpCrystalizeRatio;
        private float neutralCrystalizeRatio;
        private float prepareTime = MagicDefinitionDocument.DefaultPrepareTime;
        private float manaDrainLock = MagicDefinitionDocument.DefaultManaDrainLock;
        private int projectilePower = MagicDefinitionDocument.DefaultProjectilePower;
        private float shotgunRatio = MagicDefinitionDocument.DefaultShotgunRatio;
        private float superArmorTiredTime = MagicDefinitionDocument.DefaultSuperArmorTiredTime;
        private Assembly providerAssembly;
        private string name = "";
        private string description = "";
        private Func<XX.MImage> iconImage;
        private Func<MagicTaskCallback> behaviorFactory;

        /// <summary>开始组装 id 为 <paramref name="id"/> 的魔法定义。</summary>
        public MagicDefinitionBuilder(string id)
        {
            this.id = id;
        }

        /// <summary>定义所属的模组程序集，<see cref="Build"/> 前必须设置。</summary>
        public MagicDefinitionBuilder SetProviderAssembly(Assembly assembly)
        {
            providerAssembly = assembly;
            return this;
        }

        /// <summary>四个必需的基本数值，按 <c>.cmagic</c> 的字段顺序传入。</summary>
        public MagicDefinitionBuilder SetCost(
            int mpCost,
            float castTime,
            float mpCrystalizeRatio,
            float neutralCrystalizeRatio)
        {
            this.mpCost = mpCost;
            this.castTime = castTime;
            this.mpCrystalizeRatio = mpCrystalizeRatio;
            this.neutralCrystalizeRatio = neutralCrystalizeRatio;
            return this;
        }

        /// <summary>五个可选的基本数值。生成文件总是写出，这里不区分未写与写了默认值。</summary>
        public MagicDefinitionBuilder SetTuning(
            float prepareTime,
            float manaDrainLock,
            int projectilePower,
            float shotgunRatio,
            float superArmorTiredTime)
        {
            this.prepareTime = prepareTime;
            this.manaDrainLock = manaDrainLock;
            this.projectilePower = projectilePower;
            this.shotgunRatio = shotgunRatio;
            this.superArmorTiredTime = superArmorTiredTime;
            return this;
        }

        /// <summary>显示名与说明，见 <see cref="MagicDefinition.Name"/>；传 null 时存为空串。</summary>
        public MagicDefinitionBuilder SetText(string name, string description)
        {
            this.name = name ?? "";
            this.description = description ?? "";
            return this;
        }

        /// <summary>图标图片工厂，见 <see cref="MagicDefinition.IconImage"/>。</summary>
        public MagicDefinitionBuilder SetIconImage(Func<XX.MImage> image)
        {
            iconImage = image;
            return this;
        }

        /// <summary>登记一条自定义属性。名字不是合法 C# 标识符、值与类型不符或重名时抛 <see cref="MagicDefinitionException"/>。</summary>
        public MagicDefinitionBuilder AddProperty(string name, MagicPropertyType type, object value)
        {
            if (!MagicIdentifier.IsValidName(name))
            {
                throw new MagicDefinitionException(
                    "Magic '" + id + "' declares the custom property '" + name + "', which is not a valid C# name.");
            }

            if (!IsPropertyValue(type, value))
            {
                throw new MagicDefinitionException(
                    "Magic '" + id + "' gives the custom property '" + name +
                    "' a value that does not match " + type + ".");
            }

            if (!propertyNames.Add(name))
            {
                throw new MagicDefinitionException(
                    "Magic '" + id + "' declares the custom property '" + name + "' more than once.");
            }

            properties.Add(new MagicPropertyEntry(name, type, value));
            return this;
        }

        /// <summary>设置回调工厂。每次施法调用一次，创建新的 code-behind 实例并取出它的回调。</summary>
        public MagicDefinitionBuilder SetBehaviorFactory(Func<MagicTaskCallback> factory)
        {
            behaviorFactory = factory;
            return this;
        }

        /// <summary>校验并生成 <see cref="MagicDefinition"/>，任一项不合法时抛 <see cref="MagicDefinitionException"/>。</summary>
        public MagicDefinition Build()
        {
            if (!MagicIdentifier.IsValidMagicId(id))
            {
                throw new MagicDefinitionException(
                    "'" + id + "' is not a valid magic id; use at least two dot-separated identifier segments.");
            }

            if (behaviorFactory == null)
            {
                throw new MagicDefinitionException("Magic '" + id + "' has no behaviour factory.");
            }

            if (providerAssembly == null)
            {
                throw new MagicDefinitionException("Magic '" + id + "' has no provider assembly.");
            }

            if (mpCost < 0 || !IsFiniteNonNegative(castTime) || !IsFiniteNonNegative(prepareTime)
                || !IsFiniteNonNegative(manaDrainLock) || projectilePower < 0
                || !IsFiniteNonNegative(shotgunRatio) || !IsFiniteNonNegative(superArmorTiredTime))
            {
                throw new MagicDefinitionException("Magic '" + id + "' has an invalid base value.");
            }

            if (!IsRatio(mpCrystalizeRatio) || !IsRatio(neutralCrystalizeRatio))
            {
                throw new MagicDefinitionException("Magic '" + id + "' has a crystalize ratio outside 0..1.");
            }

            return new MagicDefinition(
                id,
                name,
                description,
                mpCost,
                castTime,
                mpCrystalizeRatio,
                neutralCrystalizeRatio,
                prepareTime,
                manaDrainLock,
                projectilePower,
                shotgunRatio,
                superArmorTiredTime,
                properties.Count == 0 ? MagicPropertySet.Empty : new MagicPropertySet(properties),
                providerAssembly,
                behaviorFactory,
                iconImage);
        }

        private static bool IsFiniteNonNegative(float value) =>
            !float.IsNaN(value) && !float.IsInfinity(value) && value >= 0f;

        private static bool IsRatio(float value) =>
            !float.IsNaN(value) && value >= 0f && value <= 1f;

        private static bool IsPropertyValue(MagicPropertyType type, object value)
        {
            switch (type)
            {
                case MagicPropertyType.Int:
                    return value is int;
                case MagicPropertyType.Float:
                    return value is float number && !float.IsNaN(number) && !float.IsInfinity(number);
                case MagicPropertyType.Bool:
                    return value is bool;
                case MagicPropertyType.String:
                    return value is string;
                default:
                    return false;
            }
        }
    }
}
