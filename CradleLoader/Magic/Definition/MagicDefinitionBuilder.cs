using System;
using System.Collections.Generic;
using System.Reflection;
using CradleLoader.Magic.Authoring;

namespace CradleLoader.Magic.Definitions
{
    /// <summary>
    /// Startup error thrown when a magic definition is invalid.
    /// </summary>
    public sealed class MagicDefinitionException : Exception
    {
        /// <summary>Creates the exception with a message saying which magic and which entry is invalid.</summary>
        public MagicDefinitionException(string message) : base(message) { }
    }

    /// <summary>
    /// Assembly entry point for generated code; the generator only calls the methods here. When adding a field, change both this and <c>MagicCSharpEmitter</c>.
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

        /// <summary>Starts assembling the magic definition with id <paramref name="id"/>.</summary>
        public MagicDefinitionBuilder(string id)
        {
            this.id = id;
        }

        /// <summary>Mod assembly the definition belongs to; must be set before <see cref="Build"/>.</summary>
        public MagicDefinitionBuilder SetProviderAssembly(Assembly assembly)
        {
            providerAssembly = assembly;
            return this;
        }

        /// <summary>The four required base values, passed in <c>.cmagic</c> field order.</summary>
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

        /// <summary>The five optional base values. The generated file always writes them, so "not written" and "written as the default" are not distinguished here.</summary>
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

        /// <summary>Display name and description, see <see cref="MagicDefinition.Name"/>; null is stored as an empty string.</summary>
        public MagicDefinitionBuilder SetText(string name, string description)
        {
            this.name = name ?? "";
            this.description = description ?? "";
            return this;
        }

        /// <summary>Icon image factory, see <see cref="MagicDefinition.IconImage"/>.</summary>
        public MagicDefinitionBuilder SetIconImage(Func<XX.MImage> image)
        {
            iconImage = image;
            return this;
        }

        /// <summary>Registers a custom property. Throws <see cref="MagicDefinitionException"/> when the name is not a valid C# identifier, the value does not match the type, or the name is taken.</summary>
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

        /// <summary>Sets the callback factory. Called once per cast; creates a new code-behind instance and gets its callback.</summary>
        public MagicDefinitionBuilder SetBehaviorFactory(Func<MagicTaskCallback> factory)
        {
            behaviorFactory = factory;
            return this;
        }

        /// <summary>Validates and produces the <see cref="MagicDefinition"/>; throws <see cref="MagicDefinitionException"/> if anything is invalid.</summary>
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
