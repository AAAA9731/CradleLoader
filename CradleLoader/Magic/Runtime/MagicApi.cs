using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using CradleLoader.Particles;
using CradleLoader.Particles.Effects;

namespace CradleLoader.Magic.Runtime
{
    /// <summary>
    /// <c>context.Magic</c>：创建本次施法的对象（<see cref="MagicObject"/>），并播放特效。
    /// 对象归本次施法所有。<c>Close</c>（实例释放）之后不能再创建；取消之后、释放之前创建的对象由 <c>Close</c> 释放。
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

        /// <summary>创建一个 <see cref="MagicObject"/>，归本次施法所有。<c>Close</c> 之后调用抛 <see cref="InvalidOperationException"/>。</summary>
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
        /// 在地图坐标 <paramref name="at"/> 播放一次粒子或时间线。<paramref name="key"/> 可以是原版的粒子名、时间线名，
        /// 也可以是 .ceffect 里登记的 key。时间线还会收到 tx、ty 两个变量，值就是 <paramref name="at"/>（原版手雷等时间线用它们定位）。
        /// key 为空或未登记、没有地图，或粒子的特效容器已满时返回 false。必须在游戏主线程调用。
        /// </summary>
        public bool PlayEffect(string key, UnityEngine.Vector2 at) =>
            PlayEffect(key, EffectPlayRequest.At(at.x, at.y).Set("tx", at.x).Set("ty", at.y));

        /// <summary>
        /// 按 <paramref name="request"/> 播放一次粒子或时间线。时间线用 request 的位置或跟随目标、层和变量；
        /// 单粒子没有变量、也不跟随，只用 request 的坐标和层。
        /// key 为空或未登记、<paramref name="request"/> 为 null、没有地图，或粒子的特效容器已满时返回 false。必须在游戏主线程调用。
        /// </summary>
        public bool PlayEffect(string key, EffectPlayRequest request)
        {
            // 空 key、null request 会让 EffectAPI 抛异常，所以先返回 false。
            if (string.IsNullOrWhiteSpace(key) || request == null)
            {
                return false;
            }

            // Particles 的坐标与原版 PtcN 一致，都是地图单位（不是像素）。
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
        /// 在 <paramref name="at"/> 播放原版手雷的爆炸效果（时间线 itembomb_explode），<paramref name="radius"/>（格，与 <c>Self.Explode</c> 相同）决定爆炸大小。
        /// 只播效果，不造成伤害，伤害用 <c>Self.Explode</c>。<paramref name="radius"/> 不大于 0 或没有地图时返回 false。必须在游戏主线程调用。
        /// </summary>
        public bool PlayBombExplosion(UnityEngine.Vector2 at, float radius)
        {
            m2d.Map2d map = CradleLoader.API.GameBinding.CurrentMap;
            if (map == null || !(radius > 0f))
            {
                return false;
            }

            // 同原版 MgItemBomb.PtcPreVar：radius 是格数乘 CLENB，zr 是相对手雷最小爆炸半径（MgItemBombNormal，2.9 格）的倍率。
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
        /// 关闭创建入口，释放所有未释放的对象。实例释放时调用一次；已被作者 <c>Dispose</c> 的对象在这里跳过。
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
