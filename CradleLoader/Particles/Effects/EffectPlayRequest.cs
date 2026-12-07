using System;
using System.Collections.Generic;
using CradleLoader.Drawing;
using XX;

namespace CradleLoader.Particles.Effects
{
    /// <summary>
    /// One SETTER timeline play request: position or follow target, layer, and variables.
    /// Variables live only in the request; when there are any, playback (<see cref="EffectAPI.PlayTimeline"/>) creates a new VariableP for PtcST instead of using the game's static PreVar, so plays do not affect each other.
    /// </summary>
    public sealed class EffectPlayRequest
    {
        private readonly List<EffectParameter> _parameters = new List<EffectParameter>();

        private EffectPlayRequest(float x, float y)
        {
            X = x;
            Y = y;
        }

        /// <summary>Fixed map position (tiles). Used when there is no Follow or Following.</summary>
        public static EffectPlayRequest At(float x, float y) => new EffectPlayRequest(x, y);

        /// <summary>
        /// Follows an <see cref="IMapDrawTarget"/> (e.g. a magic object, a magic entity, or a vanilla character from <see cref="MapDrawTargets.Of"/>). Drives position only; rotation and scale are not passed on.
        /// If no position is available at start, <c>TryPlayTimeline</c> returns <see cref="EffectPlayFailure.TargetUnavailable"/>; losing it during playback is handled per onTargetLost.
        /// </summary>
        public static EffectPlayRequest Following(
            IMapDrawTarget target,
            EffectTargetLostBehavior onTargetLost = EffectTargetLostBehavior.StopTimeline)
        {
            if (target == null)
            {
                throw new ArgumentNullException(nameof(target));
            }

            target.TryGetMapPosition(out DrawPoint position);
            return new EffectPlayRequest(position.X, position.Y)
            {
                DrawTarget = target,
                TargetLostBehavior = onTargetLost,
            };
        }

        /// <summary>Start X in map coordinates (tiles).</summary>
        public float X { get; }
        /// <summary>Start Y in map coordinates (tiles).</summary>
        public float Y { get; }
        /// <summary>Effect layer to play on; <see cref="EffectLayer.World"/> by default, change with <see cref="OnLayer"/>.</summary>
        public EffectLayer Layer { get; private set; } = EffectLayer.World;
        /// <summary>Vanilla object given by <see cref="Follow"/>; when <c>null</c>, plays per <see cref="DrawTarget"/> or the fixed position.</summary>
        public IEfPInteractale Owner { get; private set; }
        /// <summary>Anchor given by <see cref="Follow"/>; <see cref="EffectFollowPoint.None"/> when not following a vanilla object.</summary>
        public EffectFollowPoint FollowPoint { get; private set; } = EffectFollowPoint.None;

        /// <summary>Trackable target given by <see cref="Following"/>; <c>null</c> when that path is not used.</summary>
        public IMapDrawTarget DrawTarget { get; private set; }

        /// <summary>What to do after <see cref="DrawTarget"/> is lost; only meaningful when following a trackable target.</summary>
        public EffectTargetLostBehavior TargetLostBehavior { get; private set; } = EffectTargetLostBehavior.StopTimeline;

        internal IReadOnlyList<EffectParameter> Parameters => _parameters;

        /// <summary>
        /// Follows a vanilla character or monster (owner implements <see cref="IEfPInteractale"/>); point picks the anchor. Cannot be combined with Following; doing so throws InvalidOperationException.
        /// </summary>
        public EffectPlayRequest Follow(IEfPInteractale owner, EffectFollowPoint point)
        {
            if (DrawTarget != null)
            {
                throw new InvalidOperationException(
                    "This request already follows an IMapDrawTarget; pick either the native owner or the draw target, not both.");
            }

            Owner = owner ?? throw new ArgumentNullException(nameof(owner));
            FollowPoint = point;
            return this;
        }

        /// <summary>Sets the effect layer to play on; <see cref="EffectLayer.World"/> by default. Returns itself for chaining.</summary>
        public EffectPlayRequest OnLayer(EffectLayer layer)
        {
            Layer = layer;
            return this;
        }

        /// <summary>Sets a numeric variable for this play, referenced as <c>&amp;key</c> in the SETTER script.</summary>
        public EffectPlayRequest Set(string key, double value)
        {
            _parameters.Add(EffectParameter.Number(key, value));
            return this;
        }

        /// <summary>Sets a string variable for this play.</summary>
        public EffectPlayRequest Set(string key, string value)
        {
            _parameters.Add(EffectParameter.Text(key, value));
            return this;
        }
    }
}
