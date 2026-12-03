using System.Collections.Generic;
using UnityEngine;
using XX;

namespace CradleLoader.Drawing.Internal
{
    /// <summary>
    /// 一个 <see cref="DrawNode"/> 在后端里的内容：路径烘焙出的源几何、每段文本一个 <see cref="TextSlot"/>、每张图片一个 <see cref="ImageSlot"/>。
    /// 这里管按命令流重建与槽位增减、释放；"怎么画上去"由子类决定：<see cref="ScreenNode"/> 提交到 GUI 上的 MeshDrawer，
    /// <see cref="MapNode"/> 在地图的绘制回调里每帧复制。
    /// </summary>
    /// <remarks>
    /// 命令里的坐标、尺寸、线宽一律是像素，由 MeshDrawer 按 ppu 换算；源几何是裸的（不挂 GameObject、不需要材质）
    /// <see cref="MeshDrawer"/>，从不直接提交给渲染管线，所以顶点计数始终完整，各后端提交时用 <c>RotaTempMeshDrawer</c> 整体复制。
    /// </remarks>
    internal abstract class RenderNode
    {
        protected RenderNode(DrawNode owner)
        {
            Owner = owner;
        }

        internal DrawNode Owner { get; }

        /// <summary>全部路径烘焙进这一份源几何；还没落地过一次构建时为 <c>null</c>。</summary>
        internal MeshDrawer SourceShape { get; private set; }

        internal List<TextSlot> Texts { get; } = new();

        internal List<ImageSlot> Images { get; } = new();

        internal static MeshDrawer CreateSourceBuffer() => new MeshDrawer { draw_gl_only = true };

        /// <summary>把源几何复制进管线侧 MeshDrawer 时用的着色：白色、alpha 取节点不透明度，与每个顶点的颜色相乘。</summary>
        internal static Color32 TintWhite(float opacity) => new Color32(255, 255, 255, (byte)(Mathf.Clamp01(opacity) * 255f));

        /// <summary>
        /// 回放新录制的命令，重建源几何、文本与图片槽位（按出现顺序复用已有槽位，多余的释放）。
        /// 子类在 <see cref="AfterRebuild"/> 里按节点当前的运行状态重新应用一遍，重建前后的显示才是连续的。
        /// </summary>
        internal void Rebuild(IReadOnlyList<DrawOp> ops)
        {
            BeforeRebuild();
            if (SourceShape == null)
            {
                SourceShape = CreateSourceBuffer();
            }
            else
            {
                SourceShape.clear();
            }

            SourceShape.Identity();
            SourceShape.base_z = 0f;

            int textCount = 0;
            int imageCount = 0;
            foreach (DrawOp op in ops)
            {
                switch (op.Kind)
                {
                    case DrawOpKind.Path:
                        PathGeometry.Bake(SourceShape, op);
                        break;

                    case DrawOpKind.Image:
                        SetImage(imageCount++, op);
                        break;

                    case DrawOpKind.Text:
                        SetText(textCount++, op);
                        break;
                }
            }

            while (Texts.Count > textCount)
            {
                int last = Texts.Count - 1;
                Texts[last].Entry.Dispose();
                Texts.RemoveAt(last);
            }

            while (Images.Count > imageCount)
            {
                int last = Images.Count - 1;
                ReleaseImage(Images[last]);
                Images.RemoveAt(last);
            }

            AfterRebuild();
        }

        /// <summary>只改第 <paramref name="index"/> 张图片的源矩形（UV），不重跑构建回调。没有这张图片（含还没落地）时返回 false。</summary>
        internal bool SetImageSource(int index, DrawRect sourcePixelRect)
        {
            if ((uint)index >= (uint)Images.Count)
            {
                return false;
            }

            ImageSlot slot = Images[index];
            slot.SourceRect = sourcePixelRect;
            slot.Bake();
            OnImageRebaked(slot);
            return true;
        }

        /// <summary>释放全部内容（节点移除或 Surface 释放时）。之后不会再被使用。</summary>
        internal void Release()
        {
            DestroyShapeObjects();
            SourceShape?.destruct();
            SourceShape = null;
            foreach (TextSlot text in Texts)
            {
                text.Entry.Dispose();
            }

            foreach (ImageSlot image in Images)
            {
                ReleaseImage(image);
            }

            Texts.Clear();
            Images.Clear();
        }

        /// <summary>累加调试统计。管线侧的 MeshDrawer 提交后写入计数已清零，只能读从不提交的源几何。</summary>
        internal void AddStats(ref int vertices, ref int triangles, ref int texts)
        {
            if (SourceShape != null)
            {
                vertices += SourceShape.getVertexMax();
                triangles += SourceShape.getTriMax() / 3;
            }

            foreach (ImageSlot image in Images)
            {
                vertices += image.SourceQuad.getVertexMax();
                triangles += image.SourceQuad.getTriMax() / 3;
            }

            texts += Texts.Count;
        }

        internal virtual void OnTransformChanged() { }

        internal virtual void OnOpacityChanged() { }

        internal virtual void OnVisibleChanged() { }

        /// <summary>重建前：准备好第一次重建才需要的宿主、形状的管线对象。</summary>
        protected virtual void BeforeRebuild() { }

        /// <summary>重建后：把新几何提交出去，并按节点运行状态重新应用一遍。</summary>
        protected virtual void AfterRebuild() { }

        /// <summary>为第 <paramref name="index"/> 段文本建一个新槽位（含它的 <see cref="TextMeshCacheEntry"/>）。</summary>
        protected abstract TextSlot NewTextSlot(int index);

        /// <summary>新建一个空的图片槽位对象，基类随后填好源几何与材质，再调 <see cref="OnImageSlotCreated"/>。</summary>
        protected abstract ImageSlot NewImageSlot();

        /// <summary>新的图片槽位已建好源几何与材质，补上后端自己的东西。</summary>
        protected virtual void OnImageSlotCreated(ImageSlot slot, int index) { }

        /// <summary>图片换了贴图，材质已换成新的。</summary>
        protected virtual void OnImageMaterialChanged(ImageSlot slot) { }

        /// <summary>图片的源几何被单独重烘过（<see cref="SetImageSource"/>）。</summary>
        protected virtual void OnImageRebaked(ImageSlot slot) { }

        /// <summary>拆掉形状在管线侧的对象（源几何由基类销毁）。</summary>
        protected virtual void DestroyShapeObjects() { }

        /// <summary>拆掉图片在管线侧的对象（源几何与材质由基类归还）。</summary>
        protected virtual void DestroyImageObjects(ImageSlot slot) { }

        void SetText(int index, DrawOp op)
        {
            if (index >= Texts.Count)
            {
                Texts.Add(NewTextSlot(index));
            }

            TextSlot text = Texts[index];
            text.Entry.UpdateContent(op.Text, op.TextStyle);
            text.Position = op.Position;
        }

        void SetImage(int index, DrawOp op)
        {
            Texture2D texture = op.Image.Texture;
            ImageSlot slot;
            if (index >= Images.Count)
            {
                slot = NewImageSlot();
                slot.SourceQuad = CreateSourceBuffer();
                slot.Material = SharedImageMaterials.Acquire(texture);
                slot.Texture = texture;
                Images.Add(slot);
                OnImageSlotCreated(slot, index);
            }
            else
            {
                slot = Images[index];
                if (slot.Texture != texture)
                {
                    Texture2D oldTexture = slot.Texture;
                    slot.Material = SharedImageMaterials.Acquire(texture);
                    slot.Texture = texture;
                    OnImageMaterialChanged(slot);
                    SharedImageMaterials.Release(oldTexture);
                }
            }

            slot.Destination = op.Destination;
            slot.SourceRect = op.SourceRect;
            slot.TintArgb = op.TintArgb;
            slot.Bake();
        }

        void ReleaseImage(ImageSlot slot)
        {
            DestroyImageObjects(slot);
            SharedImageMaterials.Release(slot.Texture);
            slot.Texture = null;
            slot.Material = null;
            slot.SourceQuad?.destruct();
            slot.SourceQuad = null;
        }
    }

    /// <summary>节点里的一段文本：一个缓存的 <c>TextRenderer</c> 加上它在节点里的位置（像素）。</summary>
    internal class TextSlot
    {
        internal TextMeshCacheEntry Entry;
        internal DrawPoint Position;
    }

    /// <summary>节点里的一张图片：每张图片要自己的贴图材质，不能并进路径的源几何。</summary>
    internal class ImageSlot
    {
        /// <summary>这张图片自己的源几何：一个四边形。</summary>
        internal MeshDrawer SourceQuad;

        /// <summary>同一张贴图共用的材质，见 <see cref="SharedImageMaterials"/>。</summary>
        internal Material Material;
        internal Texture2D Texture;

        internal DrawRect Destination;
        internal DrawRect? SourceRect;
        internal uint TintArgb;

        /// <summary>
        /// 按当前的目标矩形、源矩形与着色重烘 <see cref="SourceQuad"/>。着色烤进顶点颜色；
        /// 节点运行期的不透明度是另一层，由各后端把源几何复制进管线时再乘一次。
        /// </summary>
        internal void Bake()
        {
            SourceQuad.clear();
            SourceQuad.Col = C32.d2c(TintArgb);

            // 目标矩形是像素，顶点数组是 Unity 单位：先换算，PosUv 原样写入。
            Vector3 p0 = DrawNodeGeometry.ToUnits(new DrawPoint(Destination.Left, Destination.Bottom));
            Vector3 p1 = DrawNodeGeometry.ToUnits(new DrawPoint(Destination.Left, Destination.Top));
            Vector3 p2 = DrawNodeGeometry.ToUnits(new DrawPoint(Destination.Right, Destination.Top));
            Vector3 p3 = DrawNodeGeometry.ToUnits(new DrawPoint(Destination.Right, Destination.Bottom));

            float u0 = 0f, v0 = 0f, u1 = 1f, v1 = 1f;
            if (SourceRect.HasValue && Texture != null)
            {
                DrawRect src = SourceRect.Value;
                float texW = Mathf.Max(1, Texture.width);
                float texH = Mathf.Max(1, Texture.height);
                u0 = src.Left / texW;
                u1 = src.Right / texW;
                v0 = src.Bottom / texH;
                v1 = src.Top / texH;
            }

            SourceQuad.Tri(0, 1, 2).Tri(0, 2, 3);
            SourceQuad.PosUv(p0.x, p0.y, u0, v0);
            SourceQuad.PosUv(p1.x, p1.y, u0, v1);
            SourceQuad.PosUv(p2.x, p2.y, u1, v1);
            SourceQuad.PosUv(p3.x, p3.y, u1, v0);
        }
    }
}
