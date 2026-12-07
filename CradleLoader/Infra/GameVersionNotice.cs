using UnityEngine;

namespace CradleLoader.Infra
{
    /// <summary>
    /// Host of the notice box attached to the Plugin's GameObject on version mismatch. A disabled Plugin no longer receives OnGUI, so this separate component draws the notice;
    /// it destroys itself after the player chooses "Continue" and has no callbacks after that.
    /// </summary>
    internal sealed class GameVersionNotice : MonoBehaviour
    {
        private void OnGUI()
        {
            GameVersionGuard.DrawNotice();

            if (GameVersionGuard.NoticeDismissed)
            {
                Destroy(this);
            }
        }
    }
}
