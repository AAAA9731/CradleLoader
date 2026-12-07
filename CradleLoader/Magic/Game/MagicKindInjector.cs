using System;
using System.Globalization;
using Better;
using nel;
using PixelLiner;
using CradleLoader.Addons.Adapters;
using CradleLoader.Localization;
using CradleLoader.Magic.Runtime;

namespace CradleLoader.Magic.Game
{
    /// <summary>
    /// Injects custom magic base data into the vanilla <c>MKind</c> table. Must happen before <c>MagicSelector.readBinaryFrom</c>:
    /// records not found when loading a save are silently skipped, and magic the player has learned disappears. So the injection hooks
    /// the Postfix of <c>MKind.reloadKindDataScript</c>, with the save-load patch as a fallback.
    /// </summary>
    internal static class MagicKindInjector
    {
        private static bool injected;

        /// <summary>Ids of magic whose two icons have both been replaced with custom icons; skipped from then on.</summary>
        private static readonly System.Collections.Generic.HashSet<string> iconsDone = new System.Collections.Generic.HashSet<string>(StringComparer.Ordinal);

        /// <summary>Idempotent injection. Does nothing while the table is not loaded and waits for the Postfix; every call fills in magic still missing custom icons.</summary>
        internal static void Inject()
        {
            BDic<MGKIND, MKind> table = MKind.getAllKindObject();
            if (table == null || !MagicRegistry.IsReady)
            {
                return;
            }

            foreach (MagicRegistration registration in MagicRegistry.All)
            {
                if (table.ContainsKey(registration.Kind))
                {
                    continue;
                }

                try
                {
                    table[registration.Kind] = BuildKind(registration, table);
                    RegisterMenuText(registration);
                }
                catch (Exception ex)
                {
                    CLAPI.Errors.Report(ex, "injecting the MKind data of magic '" + registration.Definition.Id + "'");
                }
            }

            ApplyIcons(table);

            if (!injected)
            {
                injected = true;
                MagicLog.Info("Injected " + MagicRegistry.All.Count + " custom MKind entry(-ies).");
            }
        }

        /// <summary>
        /// Gives table magic its custom icons: the large one goes into <c>icon_index</c>, the small one into <c>PFSmallIcon</c>. The two are independent;
        /// a failed one keeps the icon borrowed when the table entry was built and is retried next call. Recorded in <c>iconsDone</c> only when both succeed.
        /// </summary>
        private static void ApplyIcons(BDic<MGKIND, MKind> table)
        {
            foreach (MagicRegistration registration in MagicRegistry.All)
            {
                Definitions.MagicDefinition definition = registration.Definition;
                if (iconsDone.Contains(definition.Id) || definition.IconImage == null
                    || !table.TryGetValue(registration.Kind, out MKind kind))
                {
                    continue;
                }

                string owner = "magic:" + definition.Id;
                var image = definition.IconImage;
                bool largeDone = false;
                bool smallDone = false;

                try
                {
                    int large = AliceIconAtlas.MagicIconLarge(owner, image);
                    if (large >= 0)
                    {
                        kind.icon_index = large;
                        largeDone = true;
                    }
                }
                catch (Exception ex)
                {
                    MagicLog.Warn("Failed to load the large icon for magic '" + definition.Id + "'; keeps the previous icon: " + ex.Message);
                }

                try
                {
                    PxlFrame small = AliceIconAtlas.MagicIconSmall(owner, image);
                    if (small != null)
                    {
                        kind.PFSmallIcon = small;
                        smallDone = true;
                    }
                }
                catch (Exception ex)
                {
                    MagicLog.Warn("Failed to load the small icon for magic '" + definition.Id + "'; keeps the previous icon: " + ex.Message);
                }

                if (largeDone && smallDone)
                {
                    iconsDone.Add(definition.Id);
                }
            }
        }

        private static MKind BuildKind(MagicRegistration registration, BDic<MGKIND, MKind> table)
        {
            // The MKind constructor also writes index into icon_index, and the large icon is taken from MTR.AMagicIconL by icon_index.
            // The numeric kind would be out of range as an index, so a vanilla entry's index is borrowed.
            MKind donor = FindIconDonor(table);
            int iconIndex = donor?.icon_index ?? 0;

            var kind = new MKind(registration.Kind, iconIndex);
            if (kind.PFSmallIcon == null && donor != null)
            {
                kind.PFSmallIcon = donor.PFSmallIcon;
            }

            Definitions.MagicDefinition definition = registration.Definition;
            kind.reduce_mp = definition.MpCost;
            kind.casttime = (int)definition.CastTime;
            kind.mp_crystalize = definition.MpCrystalizeRatio;
            kind.crystalize_neutral_ratio = definition.NeutralCrystalizeRatio;
            kind.prepare_time = definition.PrepareTime;
            kind.mana_drain_lock = definition.ManaDrainLock;
            kind.projectile_power = definition.ProjectilePower;
            kind.shotgun_ratio = definition.ShotgunRatio;
            kind.tired_time_to_super_armor = definition.SuperArmorTiredTime;

            // def_aim is fixed to NORMAL. MAGA aim branches are hardcoded in the game code; custom magic adds no new MAGA values.
            kind.def_aim = MagicSelector.MAGA.NORMAL;

            return kind;
        }

        /// <summary>Source of the borrowed icon: Fireball if present, otherwise the first non-custom entry; null when there is neither.</summary>
        private static MKind FindIconDonor(BDic<MGKIND, MKind> table)
        {
            if (table.TryGetValue(MGKIND.FIREBALL, out MKind fireball))
            {
                return fireball;
            }

            foreach (System.Collections.Generic.KeyValuePair<MGKIND, MKind> entry in table)
            {
                if (!MagicRegistry.IsCustom(entry.Key))
                {
                    return entry.Value;
                }
            }

            return null;
        }

        /// <summary>
        /// The game reads menu text by <c>Mag_title_&lt;number&gt;</c> and <c>Mag_desc_&lt;number&gt;</c>. These two keys are registered in CradleLoader's
        /// string table, not written into <c>MKind.localized_title_</c>: that is cleared by <c>refineAllLanguageCache</c> and
        /// <c>MagicSelector.newGame</c>. <c>TX.getTX</c> falls back to the string table when the game's table has no entry.
        /// The menu name is <c>Name</c>, or <c>Id</c> when blank; the <c>&amp;&amp;key</c> form is resolved by <c>LocalizationAPI</c>.
        /// Keys already registered are not registered again.
        /// </summary>
        private static void RegisterMenuText(MagicRegistration registration)
        {
            string number = ((int)registration.Kind).ToString(CultureInfo.InvariantCulture);
            string titleKey = "Mag_title_" + number;
            string descKey = "Mag_desc_" + number;

            Definitions.MagicDefinition definition = registration.Definition;
            string title = string.IsNullOrWhiteSpace(definition.Name) ? definition.Id : definition.Name;

            LocalizationAPI localization = CLAPI.Localization;
            if (!localization.Contains(titleKey))
            {
                localization.Register(titleKey, new LocalizedText(title), "[CradleLoader.Magic]");
            }

            if (!localization.Contains(descKey))
            {
                localization.Register(descKey, new LocalizedText(definition.Description), "[CradleLoader.Magic]");
            }
        }
    }
}
