using System;
using m2d;

namespace CradleLoader.Drawing
{
    /// <summary>
    /// A target with map coordinates, used to position effects, magic and so on. CradleLoader's own magic objects/magic entities implement it;
    /// vanilla actors (<c>M2Mover</c>, including <c>PR</c> and <c>NelEnemy</c>) are obtained with <see cref="MapDrawTargets.Of"/>.
    /// </summary>
    public interface IMapDrawTarget
    {
        /// <summary>
        /// Returns the current map coordinates; false when the target is temporarily unavailable, has left the map, or is no longer valid.
        /// Called only on the Unity main thread.
        /// </summary>
        bool TryGetMapPosition(out DrawPoint position);
    }

    /// <summary>Wraps vanilla objects as <see cref="IMapDrawTarget"/>.</summary>
    public static class MapDrawTargets
    {
        /// <summary>
        /// Follows a vanilla map actor. Reads its coordinates fresh each time; returns <c>false</c> when the actor is destroyed or its map is no longer the current map (map change, back to title).
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="mover"/> is <c>null</c>.</exception>
        public static IMapDrawTarget Of(M2Mover mover)
            => new MoverTarget(mover ?? throw new ArgumentNullException(nameof(mover)));

        /// <summary>
        /// Records the actor's map at the time it is obtained: the game pools and reuses actor objects, so checking only the object would mistake the same object reused on another map for the original target.
        /// A vanilla map object is also the same object when reopened, so the edge case of leaving and returning to the same map is not detected.
        /// </summary>
        sealed class MoverTarget : IMapDrawTarget
        {
            readonly M2Mover mover;
            readonly Map2d map;

            internal MoverTarget(M2Mover mover)
            {
                this.mover = mover;
                map = mover.Mp;
            }

            public bool TryGetMapPosition(out DrawPoint position)
            {
                // mover/map use Unity equality: == null is true after the object is destroyed.
                if (mover == null || map == null || map.closed || !ReferenceEquals(mover.Mp, map)
                    || !ReferenceEquals(M2DBase.Instance?.curMap, map))
                {
                    position = default;
                    return false;
                }

                position = new DrawPoint(mover.x, mover.y);
                return true;
            }
        }
    }
}
