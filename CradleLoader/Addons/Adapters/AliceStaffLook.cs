using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using nel;
using PixelLiner;
using UnityEngine;
using CradleLoader.Addons.Authoring;

namespace CradleLoader.Addons.Adapters
{
    /// <summary>
    /// Extended staff images: the Res image is cut by the template into the same layers as the default staff (same names, angles and positions), and the layers use the Res image's texture directly.
    /// </summary>
    internal static class AliceStaffLook
    {
        private sealed class Entry
        {
            public Func<XX.MImage> Look;

            // Texture and default staff AAImg used for the last build; a change in either triggers a rebuild.
            public Texture2D Texture;
            public PxlLayer[][] Source;
            public PxlLayer[][] Layers;

            // Textures with the wrong size. Each staff warns only once.
            public Texture2D Rejected;
            public bool Warned;

            // look() threw; not called again until Set is called again.
            public bool Failed;
        }

        // PxlImage's private field Texture2D I; newly cut images attach the Res texture through it.
        private static readonly FieldInfo ImageTexture = typeof(PxlImage).GetField("I", BindingFlags.Instance | BindingFlags.NonPublic);
        private static bool missingFieldReported;

        private static readonly Dictionary<CaneManager.CaneItem, Entry> entries = new Dictionary<CaneManager.CaneItem, Entry>();

        // Cut image -> image of the default layer. Colliders are built at the default image's size; see ColliderImageOf.
        private static readonly ConditionalWeakTable<PxlImage, PxlImage> DefaultImages = new ConditionalWeakTable<PxlImage, PxlImage>();

        /// <summary>Registers a staff's image; null means the default staff's look.</summary>
        internal static void Set(CaneManager.CaneItem cane, Func<XX.MImage> look)
        {
            if (look == null)
            {
                entries.Remove(cane);
                return;
            }

            entries[cane] = new Entry { Look = look };
        }

        /// <summary>Called when the staff is removed from the game's staff table.</summary>
        internal static void Remove(CaneManager.CaneItem cane)
        {
            if (cane != null)
            {
                entries.Remove(cane);
            }
        }

        /// <summary>Whether an image has been registered (whether or not it is loaded).</summary>
        internal static bool HasCustomLook(CaneManager.CaneItem cane) => cane != null && entries.ContainsKey(cane);

        /// <summary>
        /// The staff's own layers. Returns null when there is no image, it is not loaded yet, its size is wrong, or the default staff has no layers yet; the caller then keeps the default staff's layers.
        /// Results are cached per staff and rebuilt only when the default staff's AAImg or the image's texture object changes.
        /// </summary>
        internal static PxlLayer[][] Layers(CaneManager.CaneItem cane)
        {
            if (cane == null || !entries.TryGetValue(cane, out Entry entry) || entry.Failed)
            {
                return null;
            }

            PxlLayer[][] defaults = CaneManager.DefaultCane?.AAImg;
            if (defaults == null)
            {
                return null;
            }

            Texture2D tex;
            try
            {
                tex = entry.Look()?.Tx as Texture2D;
            }
            catch (Exception ex)
            {
                entry.Failed = true;
                AddonDiagnostics.Report(ex, "reading the look of staff " + cane.key);
                return null;
            }

            if (tex == null)
            {
                return null;
            }

            if (ReferenceEquals(tex, entry.Texture) && ReferenceEquals(defaults, entry.Source))
            {
                return entry.Layers;
            }

            if (ReferenceEquals(tex, entry.Rejected))
            {
                return null;
            }

            if (tex.width != AddonStaffTemplate.Width || tex.height != AddonStaffTemplate.Height)
            {
                entry.Rejected = tex;
                if (!entry.Warned)
                {
                    entry.Warned = true;
                    Plugin.Logger.LogWarning("[CradleLoader.Addons] The look of staff " + cane.key + " is " + tex.width + "x" + tex.height
                        + "; it must be " + AddonStaffTemplate.Width + "x" + AddonStaffTemplate.Height + " (the staff template). Using the default look.");
                }
                return null;
            }

            if (ImageTexture == null)
            {
                if (!missingFieldReported)
                {
                    missingFieldReported = true;
                    AddonDiagnostics.Report(new MissingFieldException(typeof(PxlImage).FullName, "I"), "building the look of staff " + cane.key);
                }
                return null;
            }

            tex.filterMode = FilterMode.Point;
            entry.Layers = Build(defaults, tex);
            entry.Texture = tex;
            entry.Source = defaults;
            return entry.Layers;
        }

        // Layer indices follow the game's order: angles 0..8, then layer order within an angle, matching the template cells one to one.
        private static PxlLayer[][] Build(PxlLayer[][] defaults, Texture2D tex)
        {
            var built = new PxlLayer[defaults.Length][];
            int index = 0;
            for (int k = 0; k < defaults.Length; k++)
            {
                PxlLayer[] src = defaults[k];
                if (src == null)
                {
                    continue;
                }

                built[k] = new PxlLayer[src.Length];
                for (int j = 0; j < src.Length; j++)
                {
                    built[k][j] = CutLayer(src[j], index++, tex);
                }
            }
            return built;
        }

        // Cuts out the cell for default layer dl. Keeps dl when the cell does not fit or the index is beyond the template.
        // The cut image has margins mx, my on each side beyond the default image and shares its center, so the layer position is copied from dl.
        private static PxlLayer CutLayer(PxlLayer dl, int index, Texture2D tex)
        {
            if (dl == null || dl.Img == null || index >= AddonStaffTemplate.Columns * AddonStaffTemplate.Rows)
            {
                return dl;
            }

            int w = dl.Img.width;
            int h = dl.Img.height;
            int roomX = AddonStaffTemplate.CellWidth - w;
            int roomY = AddonStaffTemplate.CellHeight - h;
            if (roomX < 0 || roomY < 0)
            {
                return dl;
            }

            int mx = roomX / 2;
            int my = roomY / 2;
            int cutWidth = w + 2 * mx;
            int cutHeight = h + 2 * my;
            int left = (index % AddonStaffTemplate.Columns) * AddonStaffTemplate.CellWidth;
            int top = (index / AddonStaffTemplate.Columns) * AddonStaffTemplate.CellHeight;

            // Image y points down, Unity texture y points up.
            float texW = AddonStaffTemplate.Width;
            float texH = AddonStaffTemplate.Height;

            var img = new PxlImage(dl.Img.pChar, default(PxlImage.PxlImageId));
            ImageTexture.SetValue(img, tex);
            DefaultImages.Add(img, dl.Img);
            img.RectIUv = new Rect(left / texW, (texH - (top + cutHeight)) / texH, cutWidth / texW, cutHeight / texH);
            img.width = cutWidth;
            img.height = cutHeight;

            var layer = new PxlLayer(dl.pFrm)
            {
                name = dl.name,
                alpha = dl.alpha,
                x = dl.x,
                y = dl.y,
                zmx = dl.zmx,
                zmy = dl.zmy,
                rotR = dl.rotR,
            };
            layer.Img = img;
            return layer;
        }

        /// <summary>Image used for colliders: images cut by this module return the matching default image; other images (null included) are returned as is.</summary>
        internal static PxlImage ColliderImageOf(PxlImage image)
        {
            if (image == null)
            {
                return null;
            }
            return DefaultImages.TryGetValue(image, out PxlImage defaultImage) ? defaultImage : image;
        }

        [HarmonyPatch(typeof(M2MvColliderCreatorNoelCane), nameof(M2MvColliderCreatorNoelCane.BaseImg), MethodType.Setter)]
        private static class Patch_M2MvColliderCreatorNoelCane_SetBaseImg_Addons
        {
            // The game builds the capsule collider from BaseImg's width and height; cut images are larger, so the default image is used instead.
            [HarmonyPrefix]
            private static void Prefix(ref PxlImage value)
            {
                value = ColliderImageOf(value);
            }
        }
    }
}
