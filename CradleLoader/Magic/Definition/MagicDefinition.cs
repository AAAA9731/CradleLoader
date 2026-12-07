using System;
using System.Reflection;

namespace CradleLoader.Magic.Definitions
{
    /// <summary>
    /// Static description of one kind of custom magic: string Id, base values, custom static properties, icon, and the factory that creates a callback for each cast.
    /// There is no per-Tick callback; all runtime behavior is decided by the Task returned from <see cref="CreateCallback"/>.
    /// </summary>
    public sealed class MagicDefinition
    {
        private readonly Func<MagicTaskCallback> callbackFactory;

        internal MagicDefinition(
            string id,
            string name,
            string description,
            int mpCost,
            float castTime,
            float mpCrystalizeRatio,
            float neutralCrystalizeRatio,
            float prepareTime,
            float manaDrainLock,
            int projectilePower,
            float shotgunRatio,
            float superArmorTiredTime,
            MagicPropertySet properties,
            Assembly providerAssembly,
            Func<MagicTaskCallback> callbackFactory,
            Func<XX.MImage> iconImage)
        {
            Id = id;
            Name = name;
            Description = description;
            MpCost = mpCost;
            CastTime = castTime;
            MpCrystalizeRatio = mpCrystalizeRatio;
            NeutralCrystalizeRatio = neutralCrystalizeRatio;
            PrepareTime = prepareTime;
            ManaDrainLock = manaDrainLock;
            ProjectilePower = projectilePower;
            ShotgunRatio = shotgunRatio;
            SuperArmorTiredTime = superArmorTiredTime;
            Properties = properties;
            ProviderAssembly = providerAssembly;
            this.callbackFactory = callbackFactory;
            IconImage = iconImage;
        }

        /// <summary>Stable string Id, such as <c>mymod.fireball</c>. The numeric MGKIND is assigned and persisted by CradleLoader.Magic.</summary>
        public string Id { get; }

        /// <summary>Display name: plain text, or a localization key in the form <c>&amp;&amp;key</c>. An empty string when not set, never null.</summary>
        public string Name { get; }

        /// <summary>Description text, same format as <see cref="Name"/>. An empty string when not set, never null.</summary>
        public string Description { get; }

        /// <summary>MP cost of casting.</summary>
        public int MpCost { get; }

        /// <summary>Chant time, in frames.</summary>
        public float CastTime { get; }

        /// <summary>Share of the spent MP that scatters as mana, 0 to 1.</summary>
        public float MpCrystalizeRatio { get; }

        /// <summary>Share of the scattered mana the player can absorb back, 0 to 1.</summary>
        public float NeutralCrystalizeRatio { get; }

        /// <summary>Frames from starting the cast until the chant bar starts filling.</summary>
        public float PrepareTime { get; }

        /// <summary>Frames after casting during which the player cannot absorb mana.</summary>
        public float ManaDrainLock { get; }

        /// <summary>Strength when projectiles collide: the stronger breaks the weaker; if equal, both break.</summary>
        public int ProjectilePower { get; }

        /// <summary>When a Shotgun skill fires early, its damage is this multiple of the base damage.</summary>
        public float ShotgunRatio { get; }

        /// <summary>Frames an enemy with super armor is staggered when hit.</summary>
        public float SuperArmorTiredTime { get; }

        /// <summary>Custom static property table, in <c>.cmagic</c> row order.</summary>
        public MagicPropertySet Properties { get; }

        /// <summary>Mod assembly the definition belongs to; resource resolution and error attribution go by it.</summary>
        public Assembly ProviderAssembly { get; }

        /// <summary>Factory for the icon image; null when not set.</summary>
        public Func<XX.MImage> IconImage { get; }

        /// <summary>
        /// Creates a new code-behind instance and gets its callback. Called once per cast, so instance fields of concurrent casts do not interfere.
        /// Throws <see cref="InvalidOperationException"/> when the factory returns null.
        /// </summary>
        internal MagicTaskCallback CreateCallback()
        {
            MagicTaskCallback callback = callbackFactory();
            if (callback == null)
            {
                throw new InvalidOperationException(
                    "The behaviour factory of magic '" + Id + "' returned no callback.");
            }

            return callback;
        }

        public override string ToString() => "MagicDefinition(" + Id + ")";
    }
}
