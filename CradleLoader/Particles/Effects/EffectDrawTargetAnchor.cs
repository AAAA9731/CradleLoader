using System;
using CradleLoader.Drawing;
using UnityEngine;
using XX;

namespace CradleLoader.Particles.Effects
{
    /// <summary>
    /// Wraps an <see cref="IMapDrawTarget"/> as an <see cref="IEfPInteractale"/> so a SETTER timeline follows it. Reads the position on every access, without caching or interpolation;
    /// unlike <see cref="EffectPositionAnchor"/>, which stays at the position given at construction. Center position only, no bone points.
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

            // Target gone: return false, the game does not reposition this frame and the timeline keeps running (Freeze). StopTimeline and StopAll kill St directly here.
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
        // Since 0.30 initSetEffect has an extra EfParticle parameter (the particle that triggered this callback).
        public bool initSetEffect(PTCThread Thread, EffectItem Ef, EfParticle Ptc) => true;
#else
        public bool initSetEffect(PTCThread Thread, EffectItem Ef) => true;
#endif

        /// <summary>
        /// Reads the target position once and updates the last known position on success. The target may be a third-party implementation: a thrown exception is reported once, and the target is treated as lost from then on.
        /// The game's <c>PTCThread.run</c> catches exceptions and returns false, so without catching here the timeline would vanish silently.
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
