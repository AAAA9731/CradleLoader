#if AIC_030_OR_GREATER
using System;
using System.Linq;
using CradleLoader.Localization;
using nel;
using XX;

namespace CradleLoader.Settings.UI
{
    /// <summary>
    /// The "Restore default settings" prompt of the 0.30 settings screen: after the game's checkboxes on the right (normal settings / special settings / hidden special settings), appends
    /// "CradleLoader settings" and "Mod settings". On confirm, every setting of the checked kinds returns to its default: they all live on the mod settings page, not on any category page,
    /// so the "this page only / all pages" scope on the left (which only covers the game's settings) is ignored;
    /// like the game, only in-memory values change, and "Cancel" on leaving the settings screen rolls everything back (<see cref="SettingsStore.Revert"/>).
    /// The patch is <c>Patch_UiCFG_ResetPrompt</c> in Settings/UI/Patch.
    /// </summary>
    internal static class SettingsResetPrompt
    {
        /// <summary>Height of one of the game's checkboxes: <c>h = 28</c> + <c>margin_h = 10</c>.</summary>
        const float RowHeight = 38f;

        /// <summary>Number of appended checkboxes.</summary>
        const int ExtraRows = 2;

        /// <summary>The two appended checkboxes sit at the end of the group (see <see cref="ExtendKeys"/>), so their index is derived from the group's total count.</summary>
        static int LoaderIndexOf(BtnContainer<aBtn> checks) => checks.Length - ExtraRows;

        static int ModsIndexOf(BtnContainer<aBtn> checks) => checks.Length - 1;

        /// <summary>
        /// Whether the two items were really appended: if the <c>initResetPrompt</c> transpiler failed, the group still has only the game's items,
        /// and counting back from the end would point at the game's checkboxes, so everything must be skipped.
        /// </summary>
        static bool keysExtended;

        /// <summary>Called by the transpiler: appends two items after the game's checkbox text array.</summary>
        internal static string[] ExtendKeys(string[] keys)
        {
            keys ??= [];
            keysExtended = true;
            return
            [
                .. keys,
                CLAPI.Localization.Text(CLStrings.ResetLoader),
                CLAPI.Localization.Text(CLStrings.ResetMods),
            ];
        }

        /// <summary>Called by the transpiler: the prompt height grows by the two appended rows.</summary>
        internal static float Height(float vanilla) => vanilla + ExtraRows * RowHeight;

        /// <summary>
        /// Postfix of <c>initResetPrompt</c> (called on every prompt open): with no third-party mod settings, the "Mod settings" item is locked and unchecked (CradleLoader always has settings, so that item needs no lock);
        /// also fixes gamepad navigation: the game links up from the "Reset" button straight to its own last item, skipping the two appended ones.
        /// </summary>
        internal static void AfterOpen(UiCFG cfg)
        {
            BtnContainer<aBtn> checks = cfg.BConResetChecks;
            if (!keysExtended || checks == null || checks.Length < ExtraRows)
            {
                return;
            }

            int loaderIndex = LoaderIndexOf(checks);
            int modsIndex = ModsIndexOf(checks);
            LockIfEmpty(checks, modsIndex, CLAPI.Settings.Groups.Any(g => !g.IsLoaderGroup));

            aBtn last = checks.Get(modsIndex);
            BtnContainer<aBtn> buttons = cfg.BConResetU;
            if (buttons != null && buttons.Length >= 2 && cfg.BConResetTab != null)
            {
                buttons.Get(1).setNaviT(last, reversible: true, important: true);
                last.setNaviL(cfg.BConResetTab.Get(1), reversible: false, important: true)
                    .setNaviR(cfg.BConResetTab.Get(1), reversible: false, important: true);
                checks.Get(loaderIndex).setNaviL(cfg.BConResetTab.Get(1), reversible: false, important: true)
                    .setNaviR(cfg.BConResetTab.Get(1), reversible: false, important: true);
            }
        }

        static void LockIfEmpty(BtnContainer<aBtn> checks, int index, bool hasGroups)
        {
            aBtn check = checks.Get(index);
            if (check == null || check.isLocked() == !hasGroups)
            {
                return;
            }

            if (!hasGroups && check.isChecked())
            {
                check.SetChecked(f: false);
            }

            check.SetLocked(!hasGroups);
        }

        /// <summary>Prefix of <c>fnClickResetPrompt</c>: on "Reset", resets the checked CradleLoader / mod settings before the game's own handling.</summary>
        internal static void OnSubmit(UiCFG cfg)
        {
            BtnContainer<aBtn> checks = cfg.BConResetChecks;
            if (!keysExtended || checks == null || checks.Length < ExtraRows)
            {
                return;
            }

            bool loader = IsChecked(checks, LoaderIndexOf(checks));
            bool mods = IsChecked(checks, ModsIndexOf(checks));
            if (!loader && !mods)
            {
                return;
            }

            int changed = 0;
            foreach (SettingGroup group in CLAPI.Settings.Groups)
            {
                if (group.IsLoaderGroup ? !loader : !mods)
                {
                    continue;
                }

                foreach (SettingDefinition setting in group.Settings)
                {
                    if (Equals(setting.BoxedValue, setting.DefaultValue))
                    {
                        continue;
                    }

                    try
                    {
                        setting.BoxedValue = setting.DefaultValue;
                        changed++;
                    }
                    catch (Exception e)
                    {
                        Plugin.Logger.LogWarning($"[CradleLoader.Settings] Failed to reset {setting.RowKey}: {e.Message}");
                    }
                }
            }

            CLSettingsScreen.Sync(cfg);
            Plugin.Logger.LogInfo(
                $"[CradleLoader.Settings] Reset {changed} setting(s) to default ({(loader ? "loader" : "")}{(loader && mods ? " + " : "")}{(mods ? "mods" : "")}).");
        }

        static bool IsChecked(BtnContainer<aBtn> checks, int index)
        {
            aBtn check = checks.Get(index);
            return check != null && !check.isLocked() && check.isChecked();
        }
    }
}
#endif
