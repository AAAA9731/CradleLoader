using System;
using nel.gm;

namespace CradleLoader.EscMenu
{
    /// <summary>把 <see cref="UiGMC"/> 子类化的细节封在内部，让 mod 侧只需提供一个 <c>Action&lt;UiBoxDesigner&gt;</c> 即可注册分类。</summary>
    internal sealed class GameMenuCategoryController : UiGMC
    {
        readonly GameMenuCategories.CategoryRegistration reg;

        public GameMenuCategoryController(UiGameMenu gm, CATEG categ, GameMenuCategories.CategoryRegistration reg)
            : base(gm, categ)
        {
            this.reg = reg;
        }

        public override bool initAppearMain()
        {
            base.initAppearMain();
            BxR.Clear();
            BxR.init();

            // Mod 回调不能让异常飞出 initAppearMain，否则会中止游戏菜单本次调用链。
            try
            {
                reg.BuildContent(BxR);
            }
            catch (Exception ex)
            {
                // 只坏这一个分类的内容，菜单照常打开。
                CLAPI.Errors.Report(ex, $"building the content of custom category \"{reg.DisplayName}\"");
            }

            return true;
        }

        // 离开这个分类：原版接着用同一个 BxR 建别的分类。模组界面留下的绑定和画布登记要拿掉，
        // 不然视图模型一通知就把模组界面重建进原版分类，画布补丁也会接管原版分类的布局。
        public override void quitAppear()
        {
            base.quitAppear();
            UI.CuiBinder.Release(BxR);
            UI.CuiCanvas.Forget(BxR);
        }

        public override bool canInitEdit() => reg.CanEnter();
        public override void initEdit() { }
        public override void quitEdit() { }
    }
}
