using System;

namespace CradleLoader.UI
{
    /// <summary>
    /// 把 CUI 的内容接到 ESC 菜单的分类内容区上（<see cref="CLAPI.Game.Menu.AddCategory"/>）。
    /// 分类内容区的尺寸是固定的，只调用 <see cref="ICUI.BuildUI"/>，不调用 <see cref="ICUI.GetUIWindow"/>，.cui 里声明的窗口宽高不生效。
    /// </summary>
    public sealed class GameMenuCuiFacade
    {
        internal GameMenuCuiFacade() { }

        /// <summary>在 ESC 菜单左侧加一个分类，内容由 <paramref name="cui"/> 的 <see cref="ICUI.BuildUI"/> 填充。</summary>
        /// <param name="displayName">分类按钮的文案，可以写 <c>&amp;&amp;key</c>。</param>
        /// <param name="cui">提供内容的 CUI。</param>
        /// <param name="canEnter">能否进入这个分类；默认总能进入。</param>
        /// <param name="insertIndex">添加位置，规则与 <see cref="CLAPI.Game.Menu.AddCategory"/> 一致，-1 加在最后。</param>
        /// <returns>分配到的 CATEG 整数值。</returns>
        public int AddCategory(string displayName, ICUI cui, Func<bool> canEnter = null, int insertIndex = -1)
        {
            if (cui == null)
            {
                throw new ArgumentNullException(nameof(cui));
            }

            return CLAPI.Game.Menu.AddCategory(displayName, cui.BuildUI, canEnter, insertIndex);
        }

        /// <summary>同上，CUI 按名字（<c>模组 Id/文件名</c>）取；第一次打开这个分类时才取（自动注册的这时才创建）。</summary>
        /// <exception cref="ArgumentException"><paramref name="cuiName"/> 没有注册。</exception>
        public int AddCategory(string displayName, string cuiName, Func<bool> canEnter = null, int insertIndex = -1)
        {
            if (!CUIManager.IsRegistered(cuiName))
            {
                throw new ArgumentException(CUIManager.NotRegistered(cuiName), nameof(cuiName));
            }

            return CLAPI.Game.Menu.AddCategory(displayName, designer => CUIManager.Get(cuiName).Handler.BuildUI(designer), canEnter, insertIndex);
        }
    }
}
