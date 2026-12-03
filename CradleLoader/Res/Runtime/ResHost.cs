using UnityEngine;

namespace CradleLoader.Res.Runtime
{
    /// <summary>
    /// 素材系统的常驻宿主：一个 <c>DontDestroyOnLoad</c> 的 GameObject，上面挂着 <see cref="ResPump"/>。
    /// </summary>
    internal static class ResHost
    {
        private static GameObject root;

        /// <summary>幂等：重复调用不会重复创建。</summary>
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
