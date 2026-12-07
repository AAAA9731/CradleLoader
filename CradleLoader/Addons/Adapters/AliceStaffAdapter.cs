using System;
using System.Collections.Generic;
using HarmonyLib;
using nel;
using PixelLiner;
using UnityEngine;
using XX;
using CradleLoader.Addons.Authoring;
using CradleLoader.Addons.Definitions;

namespace CradleLoader.Addons.Adapters
{
    /// <summary>
    /// CaneItem of an extended staff in the game's staff table (<c>CaneManager.OCane</c>). Values come from the definition; the look is layers cut from the Res image (when there is one), otherwise the default staff's layers; PxlCane image files are not read.
    /// </summary>
    internal static class AliceStaffAdapter
    {
        private static readonly Dictionary<string, CaneManager.CaneItem> custom =
            new Dictionary<string, CaneManager.CaneItem>(StringComparer.Ordinal);

        /// <summary>Registers a staff item in the game's staff table; reuses the existing CaneItem for the same key. Loads the table once first if it is empty.</summary>
        internal static void Register(NelItem item, ItemDefinition definition)
        {
            if (CaneManager.OCane == null)
            {
                CaneManager.reloadScript();
            }

            if (CaneManager.OCane == null)
            {
                throw new InvalidOperationException("Magic cane table is not loaded.");
            }

            if (!custom.TryGetValue(item.key, out CaneManager.CaneItem cane))
            {
                cane = new CaneManager.CaneItem(item.key);
                custom[item.key] = cane;
            }

            cane.item_key = item.key;
            ApplyStats(cane, definition.Staff.Stats);

            // Orb color and shape are handled by AliceStaffGlow. ColSphere colors the swing trail (rodeff layer) of the magic_init_rope motion with the staff color;
            // when the staff color is the vanilla orb color #BAF4FF, it uses the default staff's pink (#F7AFC8), as the game does.
            uint argb = definition.Staff.ColorArgb;
            cane.ColSphere = (argb & 0xFFFFFFu) == 0xBAF4FFu
                ? CaneManager.DefaultCane?.ColSphere ?? new Color32(0xF7, 0xAF, 0xC8, 0xFF)
                : new Color32((byte)(argb >> 16), (byte)(argb >> 8), (byte)argb, 0xFF);
            AliceStaffGlow.Set(cane, definition.Staff);
            AliceStaffLook.Set(cane, definition.Staff.LookImage);

            // The staff head's X offset is subtracted from the default staff's grip point (cane_target_x).
            cane.cane_target_x = (CaneManager.DefaultCane?.cane_target_x ?? -48f) - definition.Staff.HeadX;

            // There is no PxlCane image; pxl_loaded is set true so the game draws from AAImg.
            cane.pxl_loaded = true;
            ApplyLook(cane);
            CaneManager.OCane[item.key] = cane;
        }

        /// <summary>Called when the item is not a staff; removes it from the game's staff table.</summary>
        internal static void Unregister(string key)
        {
            if (key != null && custom.TryGetValue(key, out CaneManager.CaneItem cane))
            {
                custom.Remove(key);
                AliceStaffGlow.Remove(cane);
                AliceStaffLook.Remove(cane);
                if (CaneManager.OCane != null)
                {
                    CaneManager.OCane.Remove(key);
                }
            }
        }

        /// <summary>Whether it is an extended staff.</summary>
        internal static bool IsCustom(CaneManager.CaneItem cane) =>
            cane != null && custom.TryGetValue(cane.key, out CaneManager.CaneItem own) && own == cane;

        /// <summary>Gets an extended staff by the item's vanilla key.</summary>
        internal static bool TryGet(string itemKey, out CaneManager.CaneItem cane)
        {
            cane = null;
            return itemKey != null && custom.TryGetValue(itemKey, out cane);
        }

        /// <summary>Writes the 14 values by the fields of the game's magiccane table; items missing from the definition are written as null, which the game treats as ×1 (PrCaneEquip.setValue).</summary>
        private static void ApplyStats(CaneManager.CaneItem cane, IReadOnlyDictionary<string, float[]> stats)
        {
            foreach (AddonStaffStat stat in AddonStaffStats.All)
            {
                stats.TryGetValue(stat.Name, out float[] values);
                float[] copy = values != null ? (float[])values.Clone() : null;
                switch (stat.GameField)
                {
                    case "near_power":
                        cane.near_power = copy;
                        break;
                    case "far_power":
                        cane.far_power = copy;
                        break;
                    case "near_reach":
                        cane.near_reach = copy;
                        break;
                    case "near_punch_speed":
                        cane.near_punch_speed = copy;
                        break;
                    case "castspeed":
                        cane.castspeed = copy;
                        break;
                    case "lockon_power":
                        cane.lockon_power = copy;
                        break;
                    case "stability":
                        cane.stability = copy;
                        break;
                    case "mp_use_ratio":
                        cane.mp_use_ratio = copy;
                        break;
                    case "neutral":
                        cane.neutral = copy;
                        break;
                    case "near_shotgun_power":
                        cane.near_shotgun_power = copy;
                        break;
                    case "mana_splash_ratio":
                        cane.mana_splash_ratio = copy;
                        break;
                    case "drain_after_lock":
                        cane.drain_after_lock = copy;
                        break;
                    case "castspeed_overhold":
                        cane.castspeed_overhold = copy;
                        break;
                    case "magic_prepare_speed":
                        cane.magic_prepare_speed = copy;
                        break;
                    default:
                        throw new InvalidOperationException("Unknown staff field '" + stat.GameField + "'.");
                }
            }
        }

        // Copies the default staff's PxC and AAImg; a staff with its own image swaps in its own layers. The game uses cane[ANGLE.m] directly, which is null when AAImg is null, and drawing null-refs. Called from Register, preparePxl, and when the default staff gets its image (attachCaneImage).
        private static void ApplyLook(CaneManager.CaneItem cane)
        {
            CaneManager.CaneItem def = CaneManager.DefaultCane;
            if (def != null && def.prepared)
            {
                cane.copyFromDefaultAlreadyDefined(def);
                PxlLayer[][] own = AliceStaffLook.Layers(cane);
                if (own != null)
                {
                    cane.AAImg = own;
                }
            }
        }

        /// <summary>reloadScript creates a new OCane; extended staves are put back here.</summary>
        private static void PublishAll()
        {
            if (CaneManager.OCane == null)
            {
                return;
            }

            foreach (KeyValuePair<string, CaneManager.CaneItem> pair in custom)
            {
                CaneManager.OCane[pair.Key] = pair.Value;
            }
        }

        [HarmonyPatch(typeof(CaneManager.CaneItem), nameof(CaneManager.CaneItem.preparePxl))]
        private static class Patch_CaneItem_PreparePxl_Addons
        {
            [HarmonyPrefix]
            private static bool Prefix(CaneManager.CaneItem __instance, ref bool __result)
            {
                if (!IsCustom(__instance))
                {
                    return true;
                }

                // Extended staves have no PxlCane image, so the vanilla load would not find the file; skip it and return false (no pending load task).
                ApplyLook(__instance);
                __result = false;
                return false;
            }
        }

        [HarmonyPatch(typeof(CaneManager.CaneItem), nameof(CaneManager.CaneItem.releasePxl))]
        private static class Patch_CaneItem_ReleasePxl_Addons
        {
            // Extended staves share PxC with the default staff (see ApplyLook); releasing it would release the default staff's character resources too.
            [HarmonyPrefix]
            private static bool Prefix(CaneManager.CaneItem __instance) => !IsCustom(__instance);
        }

        [HarmonyPatch(typeof(CaneManager.CaneItem), nameof(CaneManager.CaneItem.attachCaneImage))]
        private static class Patch_CaneItem_AttachCaneImage_Addons
        {
            // The default staff's layers are attached only when Noel's images load (including outfit changes); extended staves follow so they are not left with empty or stale layers.
            [HarmonyPostfix]
            private static void Postfix(CaneManager.CaneItem __instance)
            {
                if (!__instance.is_default)
                {
                    return;
                }

                foreach (CaneManager.CaneItem cane in custom.Values)
                {
                    ApplyLook(cane);
                }
            }
        }

        [HarmonyPatch(typeof(CaneManager.CaneItem), nameof(CaneManager.CaneItem.grab_shift_level))]
        private static class Patch_CaneItem_GrabShiftLevel_Addons
        {
            // The game scales the staff head position by the ratio of each angle's image width to the main image width. Extended staff images have margins, so the ratio is off; use the default staff's ratio instead.
            [HarmonyPrefix]
            private static bool Prefix(CaneManager.CaneItem __instance, CaneManager.ANGLE t, ref float __result)
            {
                CaneManager.CaneItem def = CaneManager.DefaultCane;
                if (!IsCustom(__instance) || def == null || !def.prepared)
                {
                    return true;
                }

                __result = def.grab_shift_level(t);
                return false;
            }
        }

        [HarmonyPatch(typeof(CaneManager), nameof(CaneManager.reloadScript))]
        private static class Patch_CaneManager_ReloadScript_Addons
        {
            [HarmonyPostfix]
            private static void Postfix() => PublishAll();
        }

        [HarmonyPatch(typeof(CaneManager), nameof(CaneManager.copyToStorage))]
        private static class Patch_CaneManager_CopyToStorage_Addons
        {
            [HarmonyPrefix]
            private static void Prefix(ref Func<CaneManager.CaneItem, bool> FD_available)
            {
                // The blacksmith's (UiEvCaneForge) staff list draws each staff's loaded images; extended staves do not go through PxlCane loading and are excluded here.
                Func<CaneManager.CaneItem, bool> original = FD_available;
                FD_available = cane => !IsCustom(cane) && (original == null || original(cane));
            }
        }

        // Extended staves all have id 65535. On load, an entry whose item is not found skips reading the following 20 bytes, which would misalign the save, so extended staves are temporarily taken out of OCane while saving and not written at all.
        // These 20 bytes (5 ints) are the staff's accumulated damage per level (Aapplied_damage).
        [HarmonyPatch(typeof(CaneManager), nameof(CaneManager.writeBinaryTo))]
        private static class Patch_CaneManager_WriteBinaryTo_Addons
        {
            [HarmonyPrefix]
            private static void Prefix(out List<KeyValuePair<string, CaneManager.CaneItem>> __state)
            {
                __state = null;
                if (CaneManager.OCane == null)
                {
                    return;
                }

                foreach (KeyValuePair<string, CaneManager.CaneItem> pair in custom)
                {
                    if (CaneManager.OCane.TryGetValue(pair.Key, out CaneManager.CaneItem cane) && cane == pair.Value)
                    {
                        __state ??= new List<KeyValuePair<string, CaneManager.CaneItem>>();
                        __state.Add(pair);
                        CaneManager.OCane.Remove(pair.Key);
                    }
                }
            }

            [HarmonyFinalizer]
            private static void Finalizer(List<KeyValuePair<string, CaneManager.CaneItem>> __state)
            {
                if (__state == null || CaneManager.OCane == null)
                {
                    return;
                }

                foreach (KeyValuePair<string, CaneManager.CaneItem> pair in __state)
                {
                    CaneManager.OCane[pair.Key] = pair.Value;
                }
            }
        }

        [HarmonyPatch(typeof(M2PrSkill), nameof(M2PrSkill.switchCane), new[] { typeof(NelItem), typeof(int), typeof(bool) })]
        private static class Patch_M2PrSkill_SwitchCaneItem_Addons
        {
            // When the equipped staff's item is not found on load (the mod providing it was removed), null is passed and the game null-refs on Itm.key; equip the default staff instead.
            [HarmonyPrefix]
            private static bool Prefix(M2PrSkill __instance, NelItem Itm, bool binary_loading)
            {
                if (Itm != null || CaneManager.DefaultCane == null)
                {
                    return true;
                }

                __instance.switchCane(CaneManager.DefaultCane, 0, binary_loading);
                return false;
            }
        }
    }
}
