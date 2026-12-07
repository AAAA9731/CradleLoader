using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using CradleLoader.Particles;
using CradleLoader.Particles.Effects;

namespace CradleLoader.Magic.Runtime
{
    /// <summary>
    /// <c>context.Magic</c>: creates objects for this cast (<see cref="MagicObject"/>) and plays effects.
    /// Objects are owned by this cast. Nothing can be created after <c>Close</c> (instance release); objects created after cancellation but before release are released by <c>Close</c>.
    /// </summary>
    public sealed class MagicApi
    {
        private readonly Assembly owner;
        private readonly string instanceLabel;
        private readonly List<MagicObject> objects = new List<MagicObject>();

        private bool closed;
        private int nextObjectIndex;

        internal MagicApi(Assembly owner, string instanceLabel)
        {
            this.owner = owner;
            this.instanceLabel = instanceLabel;
        }

        /// <summary>Creates a <see cref="MagicObject"/> owned by this cast. Calling it after <c>Close</c> throws <see cref="InvalidOperationException"/>.</summary>
        public MagicObject CreateObject()
        {
            if (closed)
            {
                throw new InvalidOperationException(
                    "This magic instance has already ended; only idempotent cleanup is allowed from here on.");
            }

            string name = instanceLabel + "#" + nextObjectIndex.ToString(CultureInfo.InvariantCulture);
            nextObjectIndex++;

            var created = new MagicObject(owner, name);
            objects.Add(created);
            return created;
        }

        /// <summary>
        /// Plays a particle or timeline once at map coordinates <paramref name="at"/>. <paramref name="key"/> can be a vanilla particle or timeline name,
        /// or a key registered in a .ceffect. Timelines also get two variables, tx and ty, set to <paramref name="at"/> (vanilla timelines such as the grenade use them for positioning).
        /// Returns false when the key is empty or unregistered, there is no map, or the particle effect container is full. Must be called on the game main thread.
        /// </summary>
        public bool PlayEffect(string key, UnityEngine.Vector2 at) =>
            PlayEffect(key, EffectPlayRequest.At(at.x, at.y).Set("tx", at.x).Set("ty", at.y));

        /// <summary>
        /// Plays a particle or timeline once per <paramref name="request"/>. Timelines use the request's position or follow target, layer and variables;
        /// a single particle has no variables and does not follow; it uses only the request's coordinates and layer.
        /// Returns false when the key is empty or unregistered, <paramref name="request"/> is null, there is no map, or the particle effect container is full. Must be called on the game main thread.
        /// </summary>
        public bool PlayEffect(string key, EffectPlayRequest request)
        {
            // An empty key or null request makes EffectAPI throw, so return false first.
            if (string.IsNullOrWhiteSpace(key) || request == null)
            {
                return false;
            }

            // Particles coordinates match vanilla PtcN: map units (not pixels).
            EffectAPI effects = ParticlesAPI.Effects;
            if (effects.ContainsParticle(key))
            {
                return effects.TrySpawnParticle(
                    key,
                    ParticleSpawnRequest.At(request.X, request.Y).OnLayer(request.Layer),
                    out _,
                    out _);
            }

            return effects.ContainsTimeline(key)
                && effects.TryPlayTimeline(key, request, out _, out _);
        }

        /// <summary>
        /// Plays the vanilla grenade explosion effect (timeline itembomb_explode) at <paramref name="at"/>; <paramref name="radius"/> (tiles, same as <c>Self.Explode</c>) sets the explosion size.
        /// Only plays the effect and deals no damage; for damage use <c>Self.Explode</c>. Returns false when <paramref name="radius"/> is not greater than 0 or there is no map. Must be called on the game main thread.
        /// </summary>
        public bool PlayBombExplosion(UnityEngine.Vector2 at, float radius)
        {
            m2d.Map2d map = CradleLoader.API.GameBinding.CurrentMap;
            if (map == null || !(radius > 0f))
            {
                return false;
            }

            // Same as vanilla MgItemBomb.PtcPreVar: radius is tiles times CLENB, zr is the ratio to the grenade's minimum explosion radius (MgItemBombNormal, 2.9 tiles).
            return PlayEffect("itembomb_explode", EffectPlayRequest.At(at.x, at.y)
                .Set("tx", at.x)
                .Set("ty", at.y)
                .Set("radius", radius * map.CLENB)
                .Set("zr", radius / nel.MgItemBombNormal.bombnormal_explode_radius_min));
        }

        internal void Tick(MagicClock clock)
        {
            for (int i = objects.Count - 1; i >= 0; i--)
            {
                MagicObject item = objects[i];
                if (item.IsDisposed)
                {
                    objects.RemoveAt(i);
                    continue;
                }

                item.Tick(clock);
            }
        }

        /// <summary>
        /// Closes the creation entry and releases all unreleased objects. Called once when the instance is released; objects already <c>Dispose</c>d by the author are skipped.
        /// </summary>
        internal void Close()
        {
            closed = true;

            MagicObject[] snapshot = objects.ToArray();
            objects.Clear();
            foreach (MagicObject item in snapshot)
            {
                item.Dispose();
            }
        }
    }
}
