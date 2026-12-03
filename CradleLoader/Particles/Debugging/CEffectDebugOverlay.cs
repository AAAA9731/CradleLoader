using UnityEngine;

namespace CradleLoader.Particles.Debugging
{
    internal sealed class CEffectDebugOverlay : MonoBehaviour
    {
        private void Update() => CEffectDebugPage.Tick();

        private void OnGUI() => CEffectDebugPage.Draw();
    }
}
