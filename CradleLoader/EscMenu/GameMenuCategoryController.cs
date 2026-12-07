using System;
using nel.gm;

namespace CradleLoader.EscMenu
{
    /// <summary>Hides the details of subclassing <see cref="UiGMC"/> so a mod only supplies an <c>Action&lt;UiBoxDesigner&gt;</c> to register a category.</summary>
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

            // Mod callbacks must not let exceptions escape initAppearMain, or they abort the game menu's current call chain.
            try
            {
                reg.BuildContent(BxR);
            }
            catch (Exception ex)
            {
                // Only this category's content breaks; the menu opens as usual.
                CLAPI.Errors.Report(ex, $"building the content of custom category \"{reg.DisplayName}\"");
            }

            return true;
        }

        // Leaving this category: vanilla reuses the same BxR to build other categories. Remove the bindings and canvas registrations left by the mod UI,
        // or the next view model notification rebuilds the mod UI into the vanilla category and the canvas patch takes over that category's layout.
        public override void quitAppear()
        {
            base.quitAppear();
            UI.CuiBinder.Release(BxR);
            UI.CuiCanvas.Forget(BxR);
        }

        public override bool canInitEdit() => CLAPI.Errors.Guard(reg.CanEnter, false, $"checking whether custom category \"{reg.DisplayName}\" can be entered");

        // Custom category being edited (cursor in the content area): while a CUI confirm dialog is open, the vanilla EDIT-state cancel key (back to the category list) is disabled so cancel goes only to the dialog.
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

        /// <summary>Sets whether the category being edited can be exited with the cancel key, based on whether a CUI confirm dialog is open; called when a dialog opens or closes.</summary>
        internal static void SyncCancelable()
        {
            if (editing != null)
            {
                // Only checks whether one is open: on the frame it closes, the dialog has already cleared the vanilla cancel key state (CuiDialog.ConsumeCancel), so restore it right away or the category can never be exited.
                editing.cancelable = !UI.CuiDialog.AnyOpen;
            }
        }
    }
}
