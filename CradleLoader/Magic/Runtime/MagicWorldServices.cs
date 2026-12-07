using System;
using System.Collections.Generic;

namespace CradleLoader.Magic.Runtime
{
    /// <summary>
    /// World queries not tied to the entity. Day/night and danger level are read through <c>CLAPI.Game.World</c>, not from the vanilla controllers directly.
    /// </summary>
    public sealed class MagicWorldServices
    {
        private readonly Random random;

        internal MagicWorldServices(int seed)
        {
            random = new Random(seed);
        }

        /// <summary>Vanilla global frame count (<c>XX.IN.totalframe</c>).</summary>
        public int FrameCount => XX.IN.totalframe;

        /// <summary>Whether it is currently night.</summary>
        public bool IsNight => CLAPI.Game.World.IsNight;

        /// <summary>Current danger level.</summary>
        public float DangerLevel => CLAPI.Game.World.DangerLevel;

        /// <summary>Random float in [0, 1). Each cast instance has its own random source (seeded with the instance sequence number), so the vanilla random sequence is untouched.</summary>
        public float NextFloat() => (float)random.NextDouble();

        /// <summary>Random float in [<paramref name="min"/>, <paramref name="max"/>).</summary>
        public float NextFloat(float min, float max) => min + (float)random.NextDouble() * (max - min);

        /// <summary>Random integer in [<paramref name="minInclusive"/>, <paramref name="maxExclusive"/>).</summary>
        public int NextInt(int minInclusive, int maxExclusive) => random.Next(minInclusive, maxExclusive);

        /// <summary>
        /// Whether a <paramref name="width"/> × <paramref name="height"/> rectangle (map units) centered on <paramref name="center"/> is on camera.
        /// <paramref name="marginPixels"/> expands it outward by that many pixels; returns false when there is no map.
        /// </summary>
        public bool IsInCamera(UnityEngine.Vector2 center, float width, float height, float marginPixels = 0f)
        {
            m2d.Map2d map = CLAPI.Game.World.CurrentMap;
            return map != null && map.isinCamera(center.x - width * 0.5f, center.y - height * 0.5f, width, height, marginPixels);
        }

        /// <summary>Living enemies on the current map. Returns a new list on every access; an empty list when there is no map.</summary>
        public IReadOnlyList<nel.NelEnemy> Enemies
        {
            get
            {
                var result = new List<nel.NelEnemy>();
                m2d.M2Mover[] movers = CurrentMovers();
                if (movers == null)
                {
                    return result;
                }

                for (int i = 0; i < movers.Length; i++)
                {
                    if (TryGetLiveEnemy(movers[i], out nel.NelEnemy enemy))
                    {
                        result.Add(enemy);
                    }
                }
                return result;
            }
        }

        /// <summary>
        /// The living enemy nearest to <paramref name="from"/>, measured by the enemy's x and y (map units), within <paramref name="maxDistance"/>.
        /// Returns null when there is none, or when <paramref name="maxDistance"/> is negative or NaN.
        /// </summary>
        public nel.NelEnemy FindNearestEnemy(UnityEngine.Vector2 from, float maxDistance = float.PositiveInfinity)
        {
            // Negative and NaN are not valid distances.
            if (!(maxDistance >= 0f))
            {
                return null;
            }

            m2d.M2Mover[] movers = CurrentMovers();
            if (movers == null)
            {
                return null;
            }

            float maxSq = maxDistance * maxDistance;
            float nearestSq = float.PositiveInfinity;
            nel.NelEnemy nearest = null;
            for (int i = 0; i < movers.Length; i++)
            {
                if (!TryGetLiveEnemy(movers[i], out nel.NelEnemy enemy))
                {
                    continue;
                }

                float dx = enemy.x - from.x;
                float dy = enemy.y - from.y;
                float sq = dx * dx + dy * dy;
                if (sq <= maxSq && sq < nearestSq)
                {
                    nearest = enemy;
                    nearestSq = sq;
                }
            }
            return nearest;
        }

        // The array may have empty slots (null). Returns null when there is no map.
        private static m2d.M2Mover[] CurrentMovers()
        {
            m2d.Map2d map = CLAPI.Game.World.CurrentMap;
            return map != null ? map.getVectorMover() : null;
        }

        private static bool TryGetLiveEnemy(m2d.M2Mover mover, out nel.NelEnemy enemy)
        {
            enemy = mover as nel.NelEnemy;
            // destructed means it has left the map (index < 0).
            return enemy != null && !enemy.destructed && enemy.is_alive;
        }
    }
}
