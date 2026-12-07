using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using CradleLoader.Drawing;
using UnityEngine;
using XX;

namespace CradleLoader.UI
{
    /// <summary>
    /// Attaches an <see cref="ICuiCustomControl"/> to a placeholder control: the placeholder is a <see cref="DsnDataImg"/> with no image,
    /// used only to reserve a Width×Height area in the .cui automatic layout; the real content is drawn by a screen-space
    /// <see cref="DrawingSurface"/> that follows the placeholder's position and depth with <see cref="DrawingSurface.Follow(Transform, DrawPoint)"/> (drawn in front of it).
    /// The control's Draw is called on the first build and on every <see cref="Invalidate"/>.
    /// </summary>
    public static class CuiCustomControl
    {
        // Draw nodes attached for each control (the same control may be attached several times across window rebuilds; released ones are cleared in Invalidate).
        static readonly ConditionalWeakTable<ICuiCustomControl, List<DrawNode>> nodes = new ConditionalWeakTable<ICuiCustomControl, List<DrawNode>>();

        /// <summary>Redraws <paramref name="control"/>: call when the control's state or content changes; its Draw is called again next frame.</summary>
        public static void Invalidate(ICuiCustomControl control)
        {
            if (control == null || !nodes.TryGetValue(control, out List<DrawNode> list))
            {
                return;
            }

            list.RemoveAll(node => node.IsDisposed);
            foreach (DrawNode node in list)
            {
                node.Invalidate();
            }
        }

        /// <summary>Attaches <paramref name="control"/> to the placeholder, creates a screen Surface following it and draws the first time right away; returns the draw node. Called by generated code; rarely needed by hand.</summary>
        /// <param name="anchor">The placeholder <see cref="DsnDataImg"/>; do not Assign an image to it.</param>
        /// <param name="anchorBlock">The return value of <c>designer.addImg(anchor)</c>, used to get the placeholder's runtime Transform.</param>
        /// <param name="control">The backend that draws the actual content.</param>
        /// <param name="width">Width (pixels) declared for this Custom element in the .cui.</param>
        /// <param name="height">Height (pixels) declared for this Custom element in the .cui.</param>
        public static DrawNode Attach(DsnDataImg anchor, FillImageBlock anchorBlock, ICuiCustomControl control, float width, float height)
        {
            if (anchor == null)
            {
                throw new ArgumentNullException(nameof(anchor));
            }

            if (anchorBlock == null)
            {
                throw new ArgumentNullException(nameof(anchorBlock));
            }

            if (control == null)
            {
                throw new ArgumentNullException(nameof(control));
            }

            var surface = DrawingAPI.CreateSurface(new DrawingSurfaceOptions
            {
                Space = DrawSpace.Screen,
                Plane = DrawPlane.Hud,
                Lifetime = DrawLifetime.Manual,
                DebugName = anchor.name,
            });

            var bounds = new CuiCustomControlBounds(width, height);
            DrawNode node = surface.Add(ctx => control.Draw(ctx, bounds));
            nodes.GetOrCreateValue(control).Add(node);

            // Follow the placeholder: position and depth match it, it hides when the window hides, and the Surface is released when the placeholder is destroyed (window closed).
            // Self-drawn content is not clipped by the game's scroll area mask: inside a scrollable window or panel, hide it entirely unless it is fully within the visible area, so it never draws over borders or outside the window.
            Transform anchorTransform = anchorBlock.getTransform();
            Designer panel = anchorTransform != null && anchorTransform.parent != null ? anchorTransform.parent.GetComponentInParent<Designer>(true) : null;
            if (panel != null)
            {
                surface.FollowVisible = () => FullyInView(panel.AttachScroll, anchorTransform, width, height);
            }

            surface.Follow(anchorTransform);

            return node;
        }

        /// <summary>
        /// Whether the placeholder block (centered on <paramref name="block"/>'s origin, width and height in pixels) is entirely within the scroll area's visible range; true when not in a scroll area.
        /// The visible range follows the game's <c>ScrollBox.isShowing</c> (viewport-local coordinates, 1 unit = 64 pixels), but without its 30-unit allowance and checking all four corners.
        /// </summary>
        static bool FullyInView(ScrollBox scroll, Transform block, float width, float height)
        {
            if (scroll == null || scroll.GobView == null || block == null)
            {
                return true;
            }

            float left = scroll.moveable_x * scroll.scroll_x;
            float top = -scroll.moveable_y * scroll.scroll_y;
            float right = left + scroll.view_w;
            float bottom = top - scroll.view_h;
            const float Slack = 1f / 64f;
            float halfW = width * 0.5f / 64f;
            float halfH = height * 0.5f / 64f;
            Transform view = scroll.GobView.transform;
            for (int corner = 0; corner < 4; corner++)
            {
                var local = new Vector3((corner & 1) == 0 ? -halfW : halfW, (corner & 2) == 0 ? -halfH : halfH, 0f);
                Vector3 p = view.InverseTransformPoint(block.TransformPoint(local));
                if (scroll.moveable_x > 0f && (p.x < left - Slack || p.x > right + Slack))
                {
                    return false;
                }

                if (scroll.moveable_y > 0f && (p.y > top + Slack || p.y < bottom - Slack))
                {
                    return false;
                }
            }

            return true;
        }
    }
}
