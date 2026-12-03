using System;
using m2d;

namespace CradleLoader.Drawing
{
    /// <summary>
    /// 有地图坐标的目标，供特效、魔法等按目标定位。CradleLoader 自己的魔法对象/魔法实体实现了它；
    /// 原版角色（<c>M2Mover</c>，含 <c>PR</c>、<c>NelEnemy</c>）用 <see cref="MapDrawTargets.Of"/> 取得。
    /// </summary>
    public interface IMapDrawTarget
    {
        /// <summary>
        /// 返回当前地图坐标；目标暂时不可用、已离开地图或已失效时返回 false。
        /// 该方法只会在 Unity 主线程调用。
        /// </summary>
        bool TryGetMapPosition(out DrawPoint position);
    }

    /// <summary>把原版对象接成 <see cref="IMapDrawTarget"/>。</summary>
    public static class MapDrawTargets
    {
        /// <summary>
        /// 跟随一个原版地图角色。每次现读它的坐标；角色被销毁、或它所在的地图已经不是当前地图（切图、回标题）时返回 <c>false</c>。
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="mover"/> 为 <c>null</c>。</exception>
        public static IMapDrawTarget Of(M2Mover mover)
            => new MoverTarget(mover ?? throw new ArgumentNullException(nameof(mover)));

        /// <summary>
        /// 记下取得时角色所在的地图：角色对象由原版对象池复用，只看对象本身会把别的地图上复用的同一个对象认成原来的目标。
        /// 原版地图对象再次打开时也是同一个对象，同一张图离开再回来的极端情况认不出来。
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
                // mover/map 用 Unity 的相等语义：对象被销毁后 == null 为真。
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
