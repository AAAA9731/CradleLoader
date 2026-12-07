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
    /// Extended grenades: use the throwing and explosion of vanilla bombs (BOMB category). Type, values and colors come from the definition; OnExplode is called when the explosion starts.
    /// </summary>
    internal static class AliceGrenadeAdapter
    {
        private static readonly Dictionary<string, ItemDefinition> grenades =
            new Dictionary<string, ItemDefinition>(StringComparer.Ordinal);

        /// <summary>Number of explosions, incremented on each one (whether or not the definition has a behavior). For tests.</summary>
        internal static int Explosions { get; private set; }

        /// <summary>Registers a grenade definition by vanilla key.</summary>
        internal static void Register(NelItem item, ItemDefinition definition)
        {
            grenades[item.key] = definition;
        }

        /// <summary>Called when the item is not a grenade; removes the registration.</summary>
        internal static void Unregister(string key)
        {
            if (key != null)
            {
                grenades.Remove(key);
            }
        }

        /// <summary>Gets the grenade definition by vanilla key.</summary>
        internal static bool TryGet(string key, out ItemDefinition definition)
        {
            definition = null;
            return key != null && grenades.TryGetValue(key, out definition);
        }

        /// <summary>The game's MGKIND for a grenade type: Stun is a flash bomb, Magic a magic bomb, anything else a regular bomb.</summary>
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

        /// <summary>g is grade / 4 (0 to 1). With two numbers, interpolates linearly between them by g; with one number, uses it directly.</summary>
        private static float Lerp(float[] values, float g) =>
            values.Length > 1 ? values[0] + (values[1] - values[0]) * g : values[0];

        /// <summary>True if the bomb instance belongs to a registered grenade.</summary>
        private static bool TryGetFromBomb(MagicItem mg, out ItemDefinition definition)
        {
            definition = null;
            return mg != null
                && mg.Other is MgItemBomb.MgBombMem mem
                && mem.Data != null
                && TryGet(mem.Data.key, out definition);
        }

        /// <summary>Vanilla color fields (ARGB) swapped temporarily while drawing a grenade and restored afterwards.</summary>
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
            // Call InitItem first to write values by the vanilla formula, then overwrite them with the definition's values.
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
            // The color fields belong to the per-bomb-kind draw object, so they are swapped while drawing this grenade and restored after.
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
            // Notify only on the frame the phase goes from below 96 to 96. One run call may go from flight or 90 through 95 to 96, so 95 alone is not enough.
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
