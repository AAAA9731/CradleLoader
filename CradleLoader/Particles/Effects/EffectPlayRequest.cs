using System;
using System.Collections.Generic;
using CradleLoader.Drawing;
using XX;

namespace CradleLoader.Particles.Effects
{
    /// <summary>
    /// 一次 SETTER 时间线播放请求：位置或跟随目标、层与变量。
    /// 变量只存在于请求里，有变量时播放（<see cref="EffectAPI.PlayTimeline"/>）才新建一份 VariableP 交给 PtcST，不使用原版静态 PreVar，所以各次播放互不影响。
    /// </summary>
    public sealed class EffectPlayRequest
    {
        private readonly List<EffectParameter> _parameters = new List<EffectParameter>();

        private EffectPlayRequest(float x, float y)
        {
            X = x;
            Y = y;
        }

        /// <summary>固定地图坐标（格）。没有 Follow 或 Following 时用这份坐标。</summary>
        public static EffectPlayRequest At(float x, float y) => new EffectPlayRequest(x, y);

        /// <summary>
        /// 跟随一个 <see cref="IMapDrawTarget"/>（如魔法对象、魔法实体，或 <see cref="MapDrawTargets.Of"/> 取得的原版角色）。只驱动位置，不传递旋转和缩放。
        /// 起播时取不到坐标，<c>TryPlayTimeline</c> 返回 <see cref="EffectPlayFailure.TargetUnavailable"/>；播放中失效按 onTargetLost 处理。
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

        /// <summary>起播横坐标，地图坐标（格）。</summary>
        public float X { get; }
        /// <summary>起播纵坐标，地图坐标（格）。</summary>
        public float Y { get; }
        /// <summary>播放所在的特效层，缺省 <see cref="EffectLayer.World"/>，用 <see cref="OnLayer"/> 改。</summary>
        public EffectLayer Layer { get; private set; } = EffectLayer.World;
        /// <summary><see cref="Follow"/> 指定的原版对象；为 <c>null</c> 时按 <see cref="DrawTarget"/> 或固定坐标播放。</summary>
        public IEfPInteractale Owner { get; private set; }
        /// <summary><see cref="Follow"/> 指定的锚点；没跟随原版对象时为 <see cref="EffectFollowPoint.None"/>。</summary>
        public EffectFollowPoint FollowPoint { get; private set; } = EffectFollowPoint.None;

        /// <summary><see cref="Following"/> 指定的可追踪目标；没用那条路径时为 <c>null</c>。</summary>
        public IMapDrawTarget DrawTarget { get; private set; }

        /// <summary><see cref="DrawTarget"/> 失效后的处理策略；只在跟随可追踪目标时有意义。</summary>
        public EffectTargetLostBehavior TargetLostBehavior { get; private set; } = EffectTargetLostBehavior.StopTimeline;

        internal IReadOnlyList<EffectParameter> Parameters => _parameters;

        /// <summary>
        /// 跟随原版的角色或怪物（owner 实现 <see cref="IEfPInteractale"/>），point 指定锚点。与 Following 不能同用，同用时抛 InvalidOperationException。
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

        /// <summary>指定播放在哪个特效层，缺省 <see cref="EffectLayer.World"/>；返回自身以便链式调用。</summary>
        public EffectPlayRequest OnLayer(EffectLayer layer)
        {
            Layer = layer;
            return this;
        }

        /// <summary>为本次播放设置一个数值变量，SETTER 脚本中以 <c>&amp;key</c> 引用。</summary>
        public EffectPlayRequest Set(string key, double value)
        {
            _parameters.Add(EffectParameter.Number(key, value));
            return this;
        }

        /// <summary>为本次播放设置一个字符串变量。</summary>
        public EffectPlayRequest Set(string key, string value)
        {
            _parameters.Add(EffectParameter.Text(key, value));
            return this;
        }
    }
}
