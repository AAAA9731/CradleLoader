using UnityEngine;

namespace CradleLoader.Infra
{
    /// <summary>
    /// 版本不匹配时挂在 Plugin 所在 GameObject 上的提示框宿主。Plugin 被禁用后不再收到 OnGUI，所以提示框由这个单独的组件绘制；
    /// 玩家选择"继续"后销毁自己，之后不再有任何回调。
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
