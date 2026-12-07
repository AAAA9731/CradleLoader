using System;
using HarmonyLib;
using nel;
using XX;

namespace CradleLoader.Magic.Game.Patch
{
    /// <summary>
    /// Takes over <c>MDAT.initMagicItem</c> entirely. The default branch of the vanilla <c>switch</c> marks unknown kinds <c>IMMEDIATE</c>
    /// and clears <c>CHANTED</c>, which skips the chant and releases at once. Since the Prefix skips the original, the reset before type dispatch and the puzzle override at the end
    /// are redone by <c>Initialize</c> and <c>ApplyPuzzleOverrides</c>.
    /// </summary>
    [HarmonyPatch(typeof(MDAT), nameof(MDAT.initMagicItem))]
    internal static class Patch_MDAT_initMagicItem
    {
        [HarmonyPrefix]
        private static bool Prefix(MagicItem Mg, ref bool init_aimpos_to_d)
        {
            if (Mg == null || !MagicRegistry.TryGet(Mg.kind, out MagicRegistration registration))
            {
                return true;
            }

            init_aimpos_to_d = true;

            try
            {
                Initialize(Mg, registration);
            }
            catch (Exception ex)
            {
                CLAPI.Errors.Report(
                    ex,
                    "initializing magic " + registration.Definition.Id);

                // An entity whose initialization did not finish must not stay on the field: end it now rather than let a half-initialized magic run.
                Mg.hittype |= MGHIT.IMMEDIATE;
                Mg.casttime = 0f;
            }

            return false;
        }

        private static void Initialize(MagicItem Mg, MagicRegistration registration)
        {
            bool immediate = (Mg.hittype & MGHIT.IMMEDIATE) != 0;

            // Reset done by vanilla before type dispatch.
            Mg.casttime = 0f;
            Mg.mp_crystalize = 0.5f;
            Mg.hittype |= MGHIT.CHANTED;

            if (!immediate)
            {
                Mg.hittype &= (MGHIT)~(int)MGHIT.IMMEDIATE;
                Mg.phase = -14;
            }

            // Atk0 must be built before MKind.initMagicS: MKind.initMagic only writes knockback_len and tired_time_to_super_armor
            // (SuperArmorTiredTime in .cmagic) when Atk0 is not null.
            if (Mg.Atk0 == null)
            {
                Mg.Atk0 = Mg.MGC.makeAtk();
            }

            MKind.initMagicS(Mg);

            // Explicit template: MagicNotifiearData's built-in table is sealed when the container is constructed and does not recognize custom kinds.
            Mg.MGC.Notf.GetForCaster(Mg, registration.NotifierTemplate);

            if (immediate)
            {
                // Install the run delegate only in the active state. The preparing state is left to MagicItem.init to install the generic chant circle; installing early would start the author Task during the chant.
                MagicTaskHolder holder = MagicHolderInstaller.Require(Mg.MGC, registration);
                if (holder == null)
                {
                    throw new InvalidOperationException(
                        "No holder is installed for magic '" + registration.Definition.Id + "' in this MGContainer.");
                }

                holder.initFunc(Mg);

                // Must come after MKind: initMagic writes the base casttime back, while an active entity's casttime is 0.
                Mg.casttime = 0f;
            }

            ApplyPuzzleOverrides(Mg);
        }

        /// <summary>
        /// Reproduces the puzzle room override at the end of the original method: for chanted magic, when <c>PUZ.IT.isPuzzleManagingMp()</c> is true,
        /// mp_crystalize becomes 0, chant time is at least 10 frames, and reduce_mp is set to 64 when the cost is above 0.
        /// </summary>
        private static void ApplyPuzzleOverrides(MagicItem Mg)
        {
            if (!Mg.is_chanted_magic || !PUZ.IT.isPuzzleManagingMp())
            {
                return;
            }

            Mg.mp_crystalize = 0f;

            if (Mg.casttime > 0f)
            {
                Mg.casttime = X.Mx(10f, X.NI(Mg.casttime, 20f, PUZ.IT.casttime_reduce_level));
            }

            if (Mg.reduce_mp > 0f)
            {
                // Vanilla doubles PR_BURST here; custom magic is never PR_BURST.
                Mg.reduce_mp = 64f;
            }
        }
    }
}
