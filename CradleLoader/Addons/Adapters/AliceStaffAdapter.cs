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
    /// 扩展杖在原版杖表（<c>CaneManager.OCane</c>）里的 CaneItem。数值来自定义；外观是 Res 图切出的图层（有图时），否则共用默认杖的图层；不读 PxlCane 图片文件。
    /// </summary>
    internal static class AliceStaffAdapter
    {
        private static readonly Dictionary<string, CaneManager.CaneItem> custom =
            new Dictionary<string, CaneManager.CaneItem>(StringComparer.Ordinal);

        /// <summary>把杖物品登记进原版杖表；同一个 key 复用已有的 CaneItem。杖表为空时先加载一次。</summary>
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

            // 光球颜色和形状由 AliceStaffGlow 处理。ColSphere 给 magic_init_rope 动作里挥杖的拖尾（rodeff 图层）着色，用杖的颜色；
            // 杖色是原版光球色 #BAF4FF 时取默认杖的粉色（#F7AFC8），与原版一致。
            uint argb = definition.Staff.ColorArgb;
            cane.ColSphere = (argb & 0xFFFFFFu) == 0xBAF4FFu
                ? CaneManager.DefaultCane?.ColSphere ?? new Color32(0xF7, 0xAF, 0xC8, 0xFF)
                : new Color32((byte)(argb >> 16), (byte)(argb >> 8), (byte)argb, 0xFF);
            AliceStaffGlow.Set(cane, definition.Staff);
            AliceStaffLook.Set(cane, definition.Staff.LookImage);

            // 杖头的 X 偏移从默认杖的握点（cane_target_x）里扣掉。
            cane.cane_target_x = (CaneManager.DefaultCane?.cane_target_x ?? -48f) - definition.Staff.HeadX;

            // 没有 PxlCane 图片，pxl_loaded 设为真，让原版按 AAImg 绘制。
            cane.pxl_loaded = true;
            ApplyLook(cane);
            CaneManager.OCane[item.key] = cane;
        }

        /// <summary>物品不是杖时调用，从原版杖表移除。</summary>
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

        /// <summary>是否为扩展杖。</summary>
        internal static bool IsCustom(CaneManager.CaneItem cane) =>
            cane != null && custom.TryGetValue(cane.key, out CaneManager.CaneItem own) && own == cane;

        /// <summary>按物品的原版 key 取扩展杖。</summary>
        internal static bool TryGet(string itemKey, out CaneManager.CaneItem cane)
        {
            cane = null;
            return itemKey != null && custom.TryGetValue(itemKey, out cane);
        }

        /// <summary>按原版 magiccane 表的字段写入 14 项数值；定义里没有的项写 null，原版按 ×1 处理（PrCaneEquip.setValue）。</summary>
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

        // 复制默认杖的 PxC 和 AAImg；杖有自己的图时换成自己的图层。原版直接用 cane[ANGLE.m]，AAImg 为 null 时它是 null，画图会空引用。调用时机：Register、preparePxl、默认杖挂图（attachCaneImage）。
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

        /// <summary>reloadScript 会新建 OCane，这里把扩展杖放回去。</summary>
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

                // 扩展杖没有 PxlCane 图片，原版加载会找不到文件；跳过，返回 false（没有等待中的加载任务）。
                ApplyLook(__instance);
                __result = false;
                return false;
            }
        }

        [HarmonyPatch(typeof(CaneManager.CaneItem), nameof(CaneManager.CaneItem.releasePxl))]
        private static class Patch_CaneItem_ReleasePxl_Addons
        {
            // 扩展杖与默认杖共用 PxC（见 ApplyLook），释放会把默认杖的角色资源一起释放。
            [HarmonyPrefix]
            private static bool Prefix(CaneManager.CaneItem __instance) => !IsCustom(__instance);
        }

        [HarmonyPatch(typeof(CaneManager.CaneItem), nameof(CaneManager.CaneItem.attachCaneImage))]
        private static class Patch_CaneItem_AttachCaneImage_Addons
        {
            // 默认杖的图层在载入 Noel 的图（包括换装）时才挂上；扩展杖跟着换，免得手里是空图层或旧图层。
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
            // 原版按各角度图片宽度与主图宽度的比例放大杖头位置。扩展杖的图带边距，比例不对，改用默认杖的比例。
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
                // 铁匠铺（UiEvCaneForge）的杖列表按每根杖已载入的图片绘制；扩展杖不走 PxlCane 载入，这里排除。
                Func<CaneManager.CaneItem, bool> original = FD_available;
                FD_available = cane => !IsCustom(cane) && (original == null || original(cane));
            }
        }

        // 扩展杖的 id 都是 65535。读档时找不到物品的条目不读后面的 20 字节，存档会错位，所以写档时把扩展杖临时移出 OCane，整条不写。
        // 这 20 字节（5 个 int）是杖各级的伤害累计（Aapplied_damage）。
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
            // 读档时装着的杖找不到物品（提供它的模组被移除）会传 null，原版取 Itm.key 空引用；改成装默认杖。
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
