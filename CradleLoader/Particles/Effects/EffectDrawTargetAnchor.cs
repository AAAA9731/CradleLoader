using System;
using CradleLoader.Drawing;
using UnityEngine;
using XX;

namespace CradleLoader.Particles.Effects
{
    /// <summary>
    /// 把 <see cref="IMapDrawTarget"/> 包成 <see cref="IEfPInteractale"/>，让 SETTER 时间线跟着它走。每次读取现取坐标，不缓存、不插值；
    /// 与 <see cref="EffectPositionAnchor"/> 不同，后者固定在构造时的位置。只有中心坐标，没有骨骼点。
    /// </summary>
    internal sealed class EffectDrawTargetAnchor : IEfPInteractale
    {
        private readonly IMapDrawTarget _target;
        private readonly EffectTargetLostBehavior _onTargetLost;

        private Vector3 _lastPosition;
        private bool _faulted;

        internal EffectDrawTargetAnchor(IMapDrawTarget target, EffectTargetLostBehavior onTargetLost, float x, float y)
        {
            _target = target;
            _onTargetLost = onTargetLost;
            _lastPosition = new Vector3(x, y, 0f);
        }

        public string snd_key => string.Empty;

        public bool getEffectReposition(PTCThread St, PTCThread.StFollow follow, float fcnt, out Vector3 V)
        {
            if (TryReadTarget())
            {
                V = _lastPosition;
                return true;
            }

            // 目标没了：返回 false，原版本帧不重定位，时间线继续跑（Freeze）。StopTimeline、StopAll 在这里直接 kill St。
            switch (_onTargetLost)
            {
                case EffectTargetLostBehavior.StopTimeline:
                    St?.kill(do_not_kill_stock_effect: true);
                    break;
                case EffectTargetLostBehavior.StopAll:
                    St?.kill();
                    break;
            }

            V = _lastPosition;
            return false;
        }

        public bool readPtcScript(PTCThread rER)
        {
            if (rER.cmd == "%MYPOS")
            {
                TryReadTarget();
                rER.Def("cx", _lastPosition.x);
                rER.Def("cy", _lastPosition.y);
                return true;
            }
            if (rER.cmd == "%CALCPOS")
            {
                TryReadTarget();
                rER.Def("x", _lastPosition.x);
                rER.Def("y", _lastPosition.y);
                return true;
            }
            return false;
        }

        public bool isSoundActive(SndPlayer S) => false;

#if AIC_030_OR_GREATER
        // 0.30 起 initSetEffect 多一个参数 EfParticle（触发本次回调的粒子）。
        public bool initSetEffect(PTCThread Thread, EffectItem Ef, EfParticle Ptc) => true;
#else
        public bool initSetEffect(PTCThread Thread, EffectItem Ef) => true;
#endif

        /// <summary>
        /// 读一次目标坐标，成功则更新最后已知位置。目标可能是第三方实现：抛出的异常只上报一次，之后一直按失效处理。
        /// 原版 <c>PTCThread.run</c> 会 catch 掉异常并返回 false，不在这里截住的话时间线会无声消失。
        /// </summary>
        private bool TryReadTarget()
        {
            if (_faulted)
            {
                return false;
            }

            try
            {
                if (!_target.TryGetMapPosition(out DrawPoint position))
                {
                    return false;
                }

                _lastPosition = new Vector3(position.X, position.Y, 0f);
                return true;
            }
            catch (Exception ex)
            {
                _faulted = true;
                CLAPI.Errors.Report(
                    ex,
                    "reading a follow target for a .ceffect timeline");
                return false;
            }
        }
    }
}
