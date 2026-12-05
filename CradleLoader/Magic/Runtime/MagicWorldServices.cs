using System;
using System.Collections.Generic;

namespace CradleLoader.Magic.Runtime
{
    /// <summary>
    /// 与实体无关的世界查询。日夜和危险度经 <c>CLAPI.Game.World</c> 读取，不直接访问原版控制器。
    /// </summary>
    public sealed class MagicWorldServices
    {
        private readonly Random random;

        internal MagicWorldServices(int seed)
        {
            random = new Random(seed);
        }

        /// <summary>原版全局帧计数（<c>XX.IN.totalframe</c>）。</summary>
        public int FrameCount => XX.IN.totalframe;

        /// <summary>当前是否夜晚。</summary>
        public bool IsNight => CLAPI.Game.World.IsNight;

        /// <summary>当前危险度。</summary>
        public float DangerLevel => CLAPI.Game.World.DangerLevel;

        /// <summary>[0, 1) 内的随机浮点数。每个施法实例一个随机源（种子为实例序号），不改变原版的随机序列。</summary>
        public float NextFloat() => (float)random.NextDouble();

        /// <summary>[<paramref name="min"/>, <paramref name="max"/>) 内的随机浮点数。</summary>
        public float NextFloat(float min, float max) => min + (float)random.NextDouble() * (max - min);

        /// <summary>[<paramref name="minInclusive"/>, <paramref name="maxExclusive"/>) 内的随机整数。</summary>
        public int NextInt(int minInclusive, int maxExclusive) => random.Next(minInclusive, maxExclusive);

        /// <summary>
        /// 以 <paramref name="center"/> 为中心、<paramref name="width"/> × <paramref name="height"/>（地图单位）的矩形是否在镜头内。
        /// <paramref name="marginPixels"/> 为向外扩的像素数，没有地图时返回 false。
        /// </summary>
        public bool IsInCamera(UnityEngine.Vector2 center, float width, float height, float marginPixels = 0f)
        {
            m2d.Map2d map = CLAPI.Game.World.CurrentMap;
            return map != null && map.isinCamera(center.x - width * 0.5f, center.y - height * 0.5f, width, height, marginPixels);
        }

        /// <summary>当前地图上活着的敌人。每次访问返回新列表；没有地图时为空列表。</summary>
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
        /// 离 <paramref name="from"/> 最近的活着的敌人，按敌人的 x、y（地图单位）计算距离，且不超过 <paramref name="maxDistance"/>。
        /// 没有时返回 null；<paramref name="maxDistance"/> 为负或 NaN 时也返回 null。
        /// </summary>
        public nel.NelEnemy FindNearestEnemy(UnityEngine.Vector2 from, float maxDistance = float.PositiveInfinity)
        {
            // 负数与 NaN 不是有效距离。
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

        // 数组里可能有空槽（null）。没有地图时返回 null。
        private static m2d.M2Mover[] CurrentMovers()
        {
            m2d.Map2d map = CLAPI.Game.World.CurrentMap;
            return map != null ? map.getVectorMover() : null;
        }

        private static bool TryGetLiveEnemy(m2d.M2Mover mover, out nel.NelEnemy enemy)
        {
            enemy = mover as nel.NelEnemy;
            // destructed 表示已离开地图（index < 0）。
            return enemy != null && !enemy.destructed && enemy.is_alive;
        }
    }
}
