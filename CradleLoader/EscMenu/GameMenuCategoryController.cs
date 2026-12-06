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

        public override bool canInitEdit() => CLAPI.Errors.Guard(reg.CanEnter, false, $"checking whether custom category \"{reg.DisplayName}\" can be entered");

        // 正在编辑（光标在内容区）的自定义分类：CUI 确认框开着时，原版 EDIT 状态的取消键（退回分类列表）要停掉，取消键只归确认框。
        static GameMenuCategoryController editing;

        public override void initEdit()
        {
            editing = this;
            SyncCancelable();
        }

        public override void quitEdit()
        {
            cancelable = true;
            if (editing == this)
            {
                editing = null;
            }
        }

        /// <summary>按有没有开着的 CUI 确认框设正在编辑的分类能不能用取消键退出；确认框开关时调用。</summary>
        internal static void SyncCancelable()
        {
            if (editing != null)
            {
                // 只看开着没有：关掉的那一帧原版的取消键状态已被确认框清掉（CuiDialog.ConsumeCancel），这里要马上恢复，不然之后再也退不出分类。
                editing.cancelable = !UI.CuiDialog.AnyOpen;
            }
        }
    }
}
