using System;

namespace CradleLoader.UI
{
    /// <summary>
    /// 把已注册的 CUI 内容直接接到 <see cref="CLAPI.Game.Menu.AddCategory"/> 的分类内容区上；只接受 <see cref="ICUI"/>，
    /// 分类内容区尺寸固定，不调用 <see cref="ICUI.GetUIWindow"/>，.cui 里声明的 Window 宽高不生效。
    /// </summary>
    public sealed class GameMenuCuiFacade
    {
        internal GameMenuCuiFacade() { }

        /// <summary>
        /// 在游戏菜单左侧追加一个分类，内容由 <paramref name="cui"/> 的 <see cref="ICUI.BuildUI"/>
        /// 直接填充；等价于 <c>CLAPI.Game.Menu.AddCategory(name, displayName, cui.BuildUI, canEnter)</c>。
        /// </summary>
        /// <param name="name">分类内部标识，规则与 <see cref="CLAPI.Game.Menu.AddCategory"/> 一致</param>
        /// <param name="displayName">左侧分类按钮显示文案</param>
        /// <param name="cui">提供内容的 CUI；只用到它的 BuildUI，不会调用 GetUIWindow</param>
        /// <param name="canEnter">是否允许进入该分类；默认始终允许</param>
        /// <param name="insertIndex">添加位置，规则与 <see cref="CLAPI.Game.Menu.AddCategory"/> 一致，-1为在最后追加（默认为-1）</param>
        /// <returns>分配到的 CATEG 整数值</returns>
        public int AddCategory(string name, string displayName, ICUI cui, Func<bool> canEnter = null, int insertIndex = -1)
        {
            if (cui == null)
            {
                throw new ArgumentNullException(nameof(cui));
            }

            return CLAPI.Game.Menu.AddCategory(displayName, cui.BuildUI, canEnter, insertIndex);
        }

        /// <summary>按已注册的 CUI 名字解析；解析不到直接抛异常。</summary>
        public int AddCategory(string name, string displayName, string cuiName, Func<bool> canEnter = null, int insertIndex = -1)
        {
            if (!UIAPI.Cui.TryGet(cuiName, out CUIRuntime runtime))
            {
                throw new ArgumentException($"\"{cuiName}\" is not a registered CUI", nameof(cuiName));
            }

            return AddCategory(name, displayName, runtime.Handler, canEnter, insertIndex);
        }
    }
}
