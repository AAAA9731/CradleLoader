using UnityEngine;
using XX;

namespace CradleLoader.Particles.Effects
{
    /// <summary>
    /// An <see cref="IEfPInteractale"/> that only reports a fixed position, so fixed-position playback also responds to
    /// SETTER position commands and reposition requests. To follow something that moves, use
    /// <see cref="EffectDrawTargetAnchor"/>.
    /// </summary>
    internal sealed class EffectPositionAnchor : IEfPInteractale
    {
        private readonly Vector3 _position;

        internal EffectPositionAnchor(float x, float y)
        {
            _position = new Vector3(x, y, 0f);
        }

        public string snd_key => string.Empty;

        public bool getEffectReposition(PTCThread St, PTCThread.StFollow follow, float fcnt, out Vector3 V)
        {
            V = _position;
            return true;
        }

        public bool readPtcScript(PTCThread rER)
        {
            if (rER.cmd == "%MYPOS")
            {
                rER.Def("cx", _position.x);
                rER.Def("cy", _position.y);
                return true;
            }
            if (rER.cmd == "%CALCPOS")
            {
                rER.Def("x", _position.x);
                rER.Def("y", _position.y);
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
    }
}
