using System;
using System.Collections.Generic;
using HarmonyLib;
using nel;
using XX;
using CradleLoader.Addons.Definitions;
using CradleLoader.Addons.Runtime;

namespace CradleLoader.Addons.Adapters
{
    /// <summary>
    /// 扩展手雷：用原版炸弹（BOMB 分类）的投掷和爆炸。类型、数值、颜色由定义决定；爆炸开始时调用 OnExplode。
    /// </summary>
    internal static class AliceGrenadeAdapter
    {
        private static readonly Dictionary<string, ItemDefinition> grenades =
            new Dictionary<string, ItemDefinition>(StringComparer.Ordinal);

        /// <summary>爆炸次数，每次爆炸加一（不论定义有没有行为）。供测试用。</summary>
        internal static int Explosions { get; private set; }

        /// <summary>按原版 key 登记手雷定义。</summary>
        internal static void Register(NelItem item, ItemDefinition definition)
        {
            grenades[item.key] = definition;
        }

        /// <summary>物品不是手雷时调用，移除登记。</summary>
        internal static void Unregister(string key)
        {
            if (key != null)
            {
                grenades.Remove(key);
            }
        }

        /// <summary>按原版 key 取手雷定义。</summary>
        internal static bool TryGet(string key, out ItemDefinition definition)
        {
            definition = null;
            return key != null && grenades.TryGetValue(key, out definition);
        }

        /// <summary>手雷类型对应的原版 MGKIND：Stun 为闪光弹，Magic 为魔法弹，其它为普通炸弹。</summary>
        private static MGKIND KindOf(string type)
        {
            switch (type)
            {
                case "Stun":
                    return MGKIND.ITEMBOMB_LIGHT;
                case "Magic":
                    return MGKIND.ITEMBOMB_MAGIC;
                default:
                    return MGKIND.ITEMBOMB_NORMAL;
            }
        }

        /// <summary>g 为品质 / 4（0 到 1）。两个数按 g 在两者之间线性插值；一个数直接用它。</summary>
        private static float Lerp(float[] values, float g) =>
            values.Length > 1 ? values[0] + (values[1] - values[0]) * g : values[0];

        /// <summary>炸弹实例属于已登记的手雷时返回 true。</summary>
        private static bool TryGetFromBomb(MagicItem mg, out ItemDefinition definition)
        {
            definition = null;
            return mg != null
                && mg.Other is MgItemBomb.MgBombMem mem
                && mem.Data != null
                && TryGet(mem.Data.key, out definition);
        }

        /// <summary>画手雷时临时替换的原版颜色字段（ARGB），画完后还原。</summary>
        private struct BombColors
        {
            public uint Add0;
            public uint Add1;
            public uint Sub0;
            public uint Sub1;
            public uint SubCircle;
        }

        private sealed class Explosion : IGrenadeExplosion
        {
            internal Explosion(string itemId, int grade, float x, float y, float radius)
            {
                ItemId = itemId;
                Grade = grade;
                X = x;
                Y = y;
                Radius = radius;
            }

            public string ItemId { get; }

            public int Grade { get; }

            public float X { get; }

            public float Y { get; }

            public float Radius { get; }
        }

        [HarmonyPatch(typeof(M2PrSkill), nameof(M2PrSkill.CreateMagicForItemBomb))]
        private static class Patch_M2PrSkill_CreateMagicForItemBomb_Addons
        {
            // 先调 InitItem 按原版公式写数值，再用定义的数值覆盖。
            [HarmonyPrefix]
            private static bool Prefix(PR Pr, NelItem Itm, int grade, ref MagicItem __result)
            {
                if (Itm == null || !TryGet(Itm.key, out ItemDefinition definition))
                {
                    return true;
                }

                var grenade = definition.Grenade;
                MagicItem mi = Pr.NM2D.MGC.setMagic(Pr, KindOf(grenade.Type), (MGHIT)1031);
                ((MgItemBomb.MgBombMem)mi.Other).InitItem(Itm, grade);

                float g = X.ZLINE(grade, 4f);
                mi.Atk0.hpdmg0 = (int)Lerp(grenade.Damage, g);
                mi.Atk0.mpdmg0 = (int)Lerp(grenade.MpDamage, g);
                mi.Mn._1.thick = Lerp(grenade.Radius, g);
                __result = mi;
                return false;
            }
        }

        [HarmonyPatch(typeof(MgItemBomb), nameof(MgItemBomb.draw))]
        private static class Patch_MgItemBomb_Draw_Addons
        {
            // 颜色字段属于每种炸弹一个的绘制对象，画这颗手雷时临时换色，画完还原。
            [HarmonyPrefix]
            private static void Prefix(MgItemBomb __instance, MagicItem Mg, out BombColors? __state)
            {
                __state = null;
                if (!TryGetFromBomb(Mg, out ItemDefinition definition) || definition.Grenade.ColorArgb == null)
                {
                    return;
                }

                uint rgb = definition.Grenade.ColorArgb.Value & 0xFFFFFFu;
                uint inv = 0xFFFFFFu - rgb;
                __state = new BombColors
                {
                    Add0 = __instance.col_stroke_add0,
                    Add1 = __instance.col_stroke_add1,
                    Sub0 = __instance.col_stroke_sub0,
                    Sub1 = __instance.col_stroke_sub1,
                    SubCircle = __instance.col_explode_sub_circle,
                };
                __instance.col_stroke_add0 = 0xFF000000u | rgb;
                __instance.col_stroke_add1 = rgb;
                __instance.col_stroke_sub0 = 0x99000000u | inv;
                __instance.col_stroke_sub1 = inv;
                __instance.col_explode_sub_circle = 0x77000000u | inv;
            }

            [HarmonyFinalizer]
            private static void Finalizer(MgItemBomb __instance, BombColors? __state)
            {
                if (__state is BombColors saved)
                {
                    __instance.col_stroke_add0 = saved.Add0;
                    __instance.col_stroke_add1 = saved.Add1;
                    __instance.col_stroke_sub0 = saved.Sub0;
                    __instance.col_stroke_sub1 = saved.Sub1;
                    __instance.col_explode_sub_circle = saved.SubCircle;
                }
            }
        }

        [HarmonyPatch(typeof(MgItemBomb), nameof(MgItemBomb.run))]
        private static class Patch_MgItemBomb_Run_Addons
        {
            // 只在阶段从 96 以下变成 96 的那一帧通知。run 可能在一次调用里从飞行或 90 经 95 走到 96，所以不能只认 95。
            [HarmonyPrefix]
            private static void Prefix(MagicItem Mg, out bool __state) =>
                __state = Mg != null && Mg.phase % 100 < 96 && TryGetFromBomb(Mg, out _);

            [HarmonyPostfix]
            private static void Postfix(MagicItem Mg, bool __state)
            {
                if (!__state || Mg.phase % 100 != 96 || !TryGetFromBomb(Mg, out ItemDefinition definition))
                {
                    return;
                }

                var mem = (MgItemBomb.MgBombMem)Mg.Other;
                var explosion = new Explosion(definition.Id, mem.grade, Mg.sx, Mg.sy, Mg.Mn._1.thick);
                Explosions++;
                if (definition.BehaviorType == null)
                {
                    return;
                }

                try
                {
                    var behavior = AddonRuntime.Catalog?.CreateBehavior(definition) as IGrenadeBehavior;
                    behavior?.OnExplode(explosion);
                }
                catch (Exception ex)
                {
                    AddonDiagnostics.Report(ex, "running OnExplode of Addons grenade " + definition.Id);
                }
            }
        }
    }
}
