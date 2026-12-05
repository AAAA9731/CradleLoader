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
    /// 扩展杖的图：按模板把 Res 图切成和默认杖一样的图层（同名、同角度、同位置），图层直接用 Res 图的纹理。
    /// </summary>
    internal static class AliceStaffLook
    {
        private sealed class Entry
        {
            public Func<XX.MImage> Look;

            // 上次建图用的纹理和默认杖的 AAImg，二者任一变化就重建。
            public Texture2D Texture;
            public PxlLayer[][] Source;
            public PxlLayer[][] Layers;

            // 尺寸不对的纹理。每根杖只提醒一次。
            public Texture2D Rejected;
            public bool Warned;

            // look() 抛出过异常，重新 Set 之前不再调用。
            public bool Failed;
        }

        // PxlImage 的私有字段 Texture2D I，新切出的图借它挂上 Res 纹理。
        private static readonly FieldInfo ImageTexture = typeof(PxlImage).GetField("I", BindingFlags.Instance | BindingFlags.NonPublic);
        private static bool missingFieldReported;

        private static readonly Dictionary<CaneManager.CaneItem, Entry> entries = new Dictionary<CaneManager.CaneItem, Entry>();

        // 切出的图 -> 默认图层的图。碰撞体按默认图的尺寸建，见 ColliderImageOf。
        private static readonly ConditionalWeakTable<PxlImage, PxlImage> DefaultImages = new ConditionalWeakTable<PxlImage, PxlImage>();

        /// <summary>登记杖的图；null 表示用默认杖的外观。</summary>
        internal static void Set(CaneManager.CaneItem cane, Func<XX.MImage> look)
        {
            if (look == null)
            {
                entries.Remove(cane);
                return;
            }

            entries[cane] = new Entry { Look = look };
        }

        /// <summary>杖从原版杖表移除时调用。</summary>
        internal static void Remove(CaneManager.CaneItem cane)
        {
            if (cane != null)
            {
                entries.Remove(cane);
            }
        }

        /// <summary>是否登记过图（不管图是否已经载入）。</summary>
        internal static bool HasCustomLook(CaneManager.CaneItem cane) => cane != null && entries.ContainsKey(cane);

        /// <summary>
        /// 杖自己的图层。没有图、图还没载入、尺寸不对或默认杖还没有图层时返回 null，调用方沿用默认杖的图层。
        /// 结果按杖缓存，默认杖的 AAImg 或图的纹理对象变了才重建。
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

        // 图层序号按原版顺序：角度 0..8，同角度内按层序，和模板的格子一一对应。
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

        // 把默认图层 dl 对应的格子切出来。格子放不下、序号超出模板时沿用 dl。
        // 切出的图比默认图每边多出 mx、my 的边距，中心和默认图的中心重合，所以图层位置照抄 dl。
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

            // 图片 y 向下，Unity 纹理 y 向上。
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

        /// <summary>碰撞体用的图：本模组切出的图返回对应的默认图，其它图（含 null）原样返回。</summary>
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
            // 原版按 BaseImg 的宽高建胶囊碰撞，切出的图更大，这里换成默认图。
            [HarmonyPrefix]
            private static void Prefix(ref PxlImage value)
            {
                value = ColliderImageOf(value);
            }
        }
    }
}
