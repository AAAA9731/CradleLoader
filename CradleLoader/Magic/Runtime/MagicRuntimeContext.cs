using System;
using System.Threading;
using System.Threading.Tasks;
using CradleLoader.Magic.Definitions;

namespace CradleLoader.Magic.Runtime
{
    /// <summary>
    /// Runtime entry visible to authors. No <c>MagicItem</c>, <c>MGContainer</c>, holder, <c>phase</c> or <c>t</c>;
    /// caster, player and map are given as vanilla objects (consistent with <c>CLAPI.Game</c>). One instance per cast, one-to-one with the code-behind instance.
    /// </summary>
    public sealed class MagicRuntimeContext
    {
        private readonly MagicRuntimeInstance instance;

        internal MagicRuntimeContext(
            MagicRuntimeInstance instance,
            MagicDefinition definition,
            int instanceId,
            MagicClock clock,
            MagicEntity self,
            m2d.M2Attackable caster,
            MagicWorldServices world,
            MagicApi magic)
        {
            this.instance = instance;
            Definition = definition;
            InstanceId = instanceId;
            Clock = clock;
            Self = self;
            Caster = caster;
            World = world;
            Magic = magic;
        }

        /// <summary>Static definition used for this cast, with all parameters from the <c>.cmagic</c>.</summary>
        public MagicDefinition Definition { get; }

        /// <summary>Sequence number of this cast, unique within the process; used to match up log lines.</summary>
        public int InstanceId { get; }

        /// <summary>This cast's clock; see <see cref="MagicClock"/>.</summary>
        public MagicClock Clock { get; }

        /// <summary>The magic entity itself.</summary>
        public MagicEntity Self { get; }

        /// <summary>The caster; <c>null</c> once the caster has left.</summary>
        public m2d.M2Attackable Caster { get; }

        /// <summary>The current player; <c>null</c> when not present.</summary>
        public nel.PR Player => CLAPI.Game.World.CurrentPlayer;

        /// <summary>The current map; <c>null</c> when no map is loaded.</summary>
        public m2d.Map2d Map => CLAPI.Game.World.CurrentMap;

        /// <summary>World queries; see <see cref="MagicWorldServices"/>.</summary>
        public MagicWorldServices World { get; }

        /// <summary>Creates magic objects and plays effects; see <see cref="MagicApi"/>.</summary>
        public MagicApi Magic { get; }

        /// <summary>Waits until the next Tick. The continuation runs on the game main thread.</summary>
        public ValueTask NextTickAsync(CancellationToken cancellationToken = default) =>
            instance.Wait(MagicWaitKind.NextTick, 0f, null, cancellationToken);

        /// <summary>
        /// Waits a number of frames, in the same unit as <see cref="MagicClock.DeltaFrames"/>, so it stretches during time stop or slow motion.
        /// When <paramref name="frames"/> is not positive, same as <see cref="NextTickAsync"/>.
        /// </summary>
        public ValueTask DelayFramesAsync(float frames, CancellationToken cancellationToken = default)
        {
            if (!(frames > 0f))
            {
                return NextTickAsync(cancellationToken);
            }

            return instance.Wait(MagicWaitKind.Frames, Clock.ElapsedFrames + frames, null, cancellationToken);
        }

        /// <summary>
        /// Waits until the predicate is true. The predicate is evaluated once per Tick on the main thread; it may read game state directly but should not do heavy work or have side effects.
        /// Throws <see cref="ArgumentNullException"/> when <paramref name="predicate"/> is null.
        /// </summary>
        public ValueTask WaitUntilAsync(Func<bool> predicate, CancellationToken cancellationToken = default)
        {
            if (predicate == null)
            {
                throw new ArgumentNullException(nameof(predicate));
            }

            return instance.Wait(MagicWaitKind.Predicate, 0f, predicate, cancellationToken);
        }
    }
}
