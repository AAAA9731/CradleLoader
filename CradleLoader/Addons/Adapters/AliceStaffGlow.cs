using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;
using m2d;
using nel;
using PixelLiner;
using UnityEngine;
using XX;
using CradleLoader.Addons.Authoring;
using CradleLoader.Addons.Definitions;

namespace CradleLoader.Addons.Adapters
{
    /// <summary>Style and drawing of the orb at an extended staff's head when fully charged.</summary>
    internal static class AliceStaffGlow
    {
        internal sealed class Style
        {
            /// <summary>Default color and no shape: left entirely to the game.</summary>
            public bool Vanilla;

            /// <summary>ARGB.</summary>
            public uint InnerCenter, InnerEdge, InnerEnd, OuterStart, OuterEnd;

            /// <summary>Pixels; + points toward the bottom of the staff image (with the staff lying flat, head to the left).</summary>
            public float HeadY;

            /// <summary>Mesh units (pixels/64), y up; an empty array when there is no shape.</summary>
            public float[][] Shape;
        }

        /// <summary>Number of frames drawn with a custom style.</summary>
        internal static int CustomDraws;

        // The game's orb color; alpha is ignored when comparing.
        private const uint GameGlowArgb = 0xFFBAF4FFu;

        private static readonly Dictionary<CaneManager.CaneItem, Style> styles = new Dictionary<CaneManager.CaneItem, Style>();

        // Orbs whose color was changed, restored when going back to vanilla. Weak keys, removed automatically when the orb is released.
        private static readonly ConditionalWeakTable<ElecTraceDrawer, object> recolored = new ConditionalWeakTable<ElecTraceDrawer, object>();
        private static readonly object recoloredMark = new object();

        /// <summary>Registers a staff's orb style. A shape that fails to parse is reported and treated as no shape.</summary>
        internal static void Set(CaneManager.CaneItem cane, ItemStaffInfo staff)
        {
            float[][] shape = new float[0][];
            if (AddonStaffStats.TryFlattenGlowPath(staff.GlowPath ?? string.Empty, out List<float[]> polygons, out string error))
            {
                shape = new float[polygons.Count][];
                for (int i = 0; i < polygons.Count; i++)
                {
                    shape[i] = ToMeshUnits(polygons[i]);
                }
            }
            else
            {
                AddonDiagnostics.Report(new InvalidOperationException(error), "reading the glow shape of staff " + cane.key);
            }

            uint argb = staff.ColorArgb;
            bool isGameColor = (argb & 0xFFFFFFu) == (GameGlowArgb & 0xFFFFFFu);
            var style = new Style
            {
                Vanilla = isGameColor && shape.Length == 0,
                HeadY = staff.HeadY,
                Shape = shape,
            };

            if (isGameColor)
            {
                style.InnerCenter = 3438870015u;
                style.InnerEdge = 4290442495u;
                style.InnerEnd = 2570953121u;
                style.OuterStart = 1442825052u;
                style.OuterEnd = 866678303u;
            }
            else
            {
                ComputeColors(argb, style);
            }

            styles[cane] = style;
        }

        /// <summary>Called when the staff is removed from the game's staff table.</summary>
        internal static void Remove(CaneManager.CaneItem cane)
        {
            if (cane != null)
            {
                styles.Remove(cane);
            }
        }

        /// <summary>Gets a staff's orb style; returns false for staves never registered.</summary>
        internal static bool TryGetStyle(CaneManager.CaneItem cane, out Style style)
        {
            style = null;
            return cane != null && styles.TryGetValue(cane, out style);
        }

        // The inner ring leans white; the outer ring uses SUB blending, so it writes 255 minus the color to keep (keep).
        private static void ComputeColors(uint argb, Style style)
        {
            float[] c = { (argb >> 16) & 0xFF, (argb >> 8) & 0xFF, argb & 0xFF };
            float max = Math.Max(c[0], Math.Max(c[1], c[2]));
            float min = Math.Min(c[0], Math.Min(c[1], c[2]));
            float span = Math.Max(1f, max - min);
            float[] keep = new float[3];
            for (int i = 0; i < 3; i++)
            {
                keep[i] = (c[i] - min) / span * max * 0.64f;
            }

            style.InnerCenter = Pack(0xCC, Mix(c[0], 255f, 0.85f), Mix(c[1], 255f, 0.85f), Mix(c[2], 255f, 0.85f));
            style.InnerEdge = Pack(0xFF, c[0], c[1], c[2]);
            style.InnerEnd = Pack(0x99, c[0] * 0.55f, c[1] * 0.55f, c[2] * 0.55f);
            style.OuterStart = Pack(0x55, 255f - keep[0], 255f - keep[1], 255f - keep[2]);
            style.OuterEnd = Pack(0x33,
                255f - Mix(keep[0], c[0], 0.4f),
                255f - Mix(keep[1], c[1], 0.4f),
                255f - Mix(keep[2], c[2], 0.4f));
        }

        private static float Mix(float a, float b, float t) => a + (b - a) * t;

        private static uint Pack(float alpha, float r, float g, float b) =>
            (ToByte(alpha) << 24) | (ToByte(r) << 16) | (ToByte(g) << 8) | ToByte(b);

        private static uint ToByte(float v) => (uint)Math.Max(0, Math.Min(255, (int)Math.Round(v)));

        // Pixels (y down) to mesh units (y up).
        private static float[] ToMeshUnits(float[] pixels)
        {
            float[] units = new float[pixels.Length];
            for (int k = 0; k + 1 < pixels.Length; k += 2)
            {
                units[k] = pixels[k] / 64f;
                units[k + 1] = -pixels[k + 1] / 64f;
            }
            return units;
        }

        // Fan: the first Pos is the center. Tri indices are relative to the vertex count at call time, so Tri comes before Pos (as in ElecDrawer).
        private static void DrawFan(MeshDrawer md, float[] shape, float cx, float cy, float scale)
        {
            int n = shape.Length / 2;
            if (n < 3)
            {
                return;
            }

            for (int k = 0; k < n; k++)
            {
                md.Tri(0, 1 + k, 1 + (k + 1) % n);
            }

            md.Pos(cx, cy, null);
            for (int k = 0; k < n; k++)
            {
                md.Pos(cx + shape[2 * k] * scale, cy + shape[2 * k + 1] * scale, md.ColGrd);
            }
        }

        // When fully charged the game shows three orbs at once (a new one every 4 frames, each living 11 frames, ADD blended), with an outer SUB dark halo 2.5 times as large.
        // Shapes are drawn in the same three layers plus a whitish core, so the brightness comes close to the round orb.
        private static void DrawShape(MeshDrawer add, MeshDrawer sub, Style style, float hx, float hy, float tz)
        {
            float s = 0.85f + 0.15f * tz;
            C32 cola = MTRX.cola;
            foreach (float[] shape in style.Shape)
            {
                sub.Col = cola.Set(style.OuterStart).mulA(tz).C;
                sub.ColGrd.Set(style.OuterStart).setA(0f);
                add.Col = cola.Set(style.InnerCenter).mulA(tz).C;
                add.ColGrd.Set(style.InnerEdge).mulA(tz);
                for (int layer = 0; layer < 3; layer++)
                {
                    float shrink = 1f - 0.08f * layer;
                    DrawFan(sub, shape, hx, hy, s * 2.5f * shrink);
                    DrawFan(add, shape, hx, hy, s * shrink);
                }

                add.ColGrd.Set(style.InnerCenter).mulA(tz);
                DrawFan(add, shape, hx, hy, s * 0.5f);
            }
        }

        [HarmonyPatch(typeof(PrAnimator), "drawEffectMagicElecInner")]
        private static class Patch_PrAnimator_DrawEffectMagicElecInner
        {
            // The game hardcodes the color every frame, so the whole method is replaced; without a custom style it is left to the game.
            [HarmonyPrefix]
            private static bool Prefix(PrAnimator __instance, EffectItem E, M2DrawBinder Ed, ref bool __result)
            {
                ElecTraceDrawer elec = __instance.HoldMagicElec;
                if (elec == null)
                {
                    return true;
                }

                if (!(__instance is PrNoelAnimator noel && TryGetStyle(noel.CurCane, out Style style) && !style.Vanilla))
                {
                    if (recolored.TryGetValue(elec, out _))
                    {
                        elec.OutColor(1442825052u).OutEndColor(866678303u).BallRadius(2f, 11f);
                        recolored.Remove(elec);
                    }
                    return true;
                }

                if (!recolored.TryGetValue(elec, out _))
                {
                    recolored.Add(elec, recoloredMark);
                }

                var mp = __instance.Mp;
#if AIC_030_OR_GREATER
                MeshDrawer add = E.EF.MeshInit(new MeshDrawerInfo("", false, BLEND.ADD, null, 0), 0f, 0f, out _);
                MeshDrawer sub = E.EF.MeshInit(new MeshDrawerInfo("", false, BLEND.SUB, null, 0), 0f, 0f, out _);
#else
                MeshDrawer add = E.EF.MeshInit("", 0f, 0f, MTRX.ColWhite, out _, BLEND.ADD);
                MeshDrawer sub = E.EF.MeshInit("", 0f, 0f, MTRX.ColWhite, out _, BLEND.SUB);
#endif
                add.base_x = add.base_y = sub.base_x = sub.base_y = 0f;

                // With a shape the radius is set to 0 and the shape replaces the round orb. Add reads the radius when it creates new arcs (the first Add after each full charge rebuilds all), so set it before Add.
                if (style.Shape.Length > 0)
                {
                    elec.BallRadius(0f, 0f);
                }
                else
                {
                    elec.BallRadius(2f, 11f);
                }

                // Staff head position in mesh units; Add needs ×64.
                Vector2 p = __instance.FD_ElecGetPos();
                float hx = mp.ux2effectScreenx(mp.map2ux(p.x));
                float hy = mp.uy2effectScreeny(mp.map2uy(p.y));
                if (elec.need_fine_pos)
                {
                    elec.Add(hx * 64f, hy * 64f);
                }

                float tz = X.Mn(1f, 0.8f + 0.16f * X.COSI(E.af, 3.19f) + 0.16f * X.COSI(E.af + 333f, 13.22f));
                C32 cola = MTRX.cola;
                elec.InnerColor(cola.Set(style.InnerCenter).mulA(tz).rgba, cola.Set(style.InnerEdge).mulA(tz).rgba)
                    .InnerEndColor(cola.Set(style.InnerEnd).mulA(tz).rgba);
                elec.OutColor(style.OuterStart).OutEndColor(style.OuterEnd);

                if (style.Shape.Length > 0)
                {
                    DrawShape(add, sub, style, hx, hy, tz);
                }

                elec.draw(add, sub, X.AF_EF);
                CustomDraws++;
                __result = true;
                return false;
            }
        }

        [HarmonyPatch(typeof(PrNoelAnimator), "reentryMainMeshFrameInnerEnableLayer")]
        private static class Patch_PrNoelAnimator_ReentryMainMeshFrameInnerEnableLayer
        {
            // The staff head's left/right offset is added to the cane_target_x/y the game computes. The game may return early without writing them,
            // so NaN is written first as a sentinel: still NaN in the postfix means the game did not compute it, and the original value is restored.
            [HarmonyPrefix]
            private static void Prefix(PrNoelAnimator __instance, PrPoseContainer.NFrame CurFrame, int i, PxlLayer L, out HeadState __state)
            {
                __state = null;
                if (CurFrame == null || i != CurFrame.rod_layer || !TryGetStyle(__instance.CurCane, out Style style) || style.HeadY == 0f)
                {
                    return;
                }

                __state = new HeadState { X = __instance.cane_target_x, Y = __instance.cane_target_y, HeadY = style.HeadY, Layer = L };
                __instance.cane_target_x = float.NaN;
            }

            [HarmonyPostfix]
            private static void Postfix(PrNoelAnimator __instance, HeadState __state)
            {
                if (__state == null)
                {
                    return;
                }

                if (float.IsNaN(__instance.cane_target_x))
                {
                    Restore(__instance, __state);
                    return;
                }

                // Like the game, y is subtracted (pixel y points down), so +HeadY points toward the bottom of the image.
                Vector2 side = X.ROTV2e(new Vector2(0f, -__state.HeadY * __state.Layer.zmy), 0f - __state.Layer.rotR);
                __instance.cane_target_x += side.x * __instance.Mp.rCLENB;
                __instance.cane_target_y -= side.y * __instance.Mp.rCLENB;
            }

            [HarmonyFinalizer]
            private static Exception Finalizer(PrNoelAnimator __instance, HeadState __state, Exception __exception)
            {
                if (__exception != null && __state != null && float.IsNaN(__instance.cane_target_x))
                {
                    Restore(__instance, __state);
                }
                return __exception;
            }

            private static void Restore(PrNoelAnimator noel, HeadState state)
            {
                noel.cane_target_x = state.X;
                noel.cane_target_y = state.Y;
            }
        }

        private sealed class HeadState
        {
            public float X;
            public float Y;
            public float HeadY;
            public PxlLayer Layer;
        }
    }
}
