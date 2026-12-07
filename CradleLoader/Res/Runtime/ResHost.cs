using UnityEngine;

namespace CradleLoader.Res.Runtime
{
    /// <summary>
    /// The resource system's persistent host: a <c>DontDestroyOnLoad</c> GameObject carrying <see cref="ResPump"/>.
    /// </summary>
    internal static class ResHost
    {
        private static GameObject root;

        /// <summary>Idempotent: repeated calls do not create it again.</summary>
        internal static void EnsureCreated()
        {
            if (root != null)
            {
                return;
            }

            root = new GameObject("CradleLoader.Res");
            Object.DontDestroyOnLoad(root);
            root.AddComponent<ResPump>();
        }
    }
}
