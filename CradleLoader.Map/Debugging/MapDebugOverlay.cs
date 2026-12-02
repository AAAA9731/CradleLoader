using UnityEngine;

namespace CradleLoader.Map.Debugging
{
    internal sealed class MapDebugOverlay : MonoBehaviour
    {
        void OnGUI() => MapDebugPage.Draw();
    }
}
