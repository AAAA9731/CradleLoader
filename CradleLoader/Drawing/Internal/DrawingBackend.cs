using System;
using System.Collections.Generic;
using UnityEngine;
using XX;

namespace CradleLoader.Drawing.Internal
{
    /// <summary>
    /// 一个节点：构建回调、运行状态（变换/不透明度/显隐/顺序）和烘焙出的几何。<see cref="DrawingSurfaceRuntime"/> 与后端共用这一份。
    /// 少数字段只有某一个后端用，已逐个注明。
    /// </summary>
    internal sealed class DrawingNode
    {
        internal DrawingNode(int id, Action<DrawContext> build)
        {
            Id = id;
            Build = build;
        }

        /// <summary>节点在本 Surface 内的序号。</summary>
        internal int Id { get; }

        internal Action<DrawContext> Build { get; }

        internal DrawTransform Transform = DrawTransform.Identity;
        internal float Opacity = 1f;
        internal bool Visible = true;
        internal int Order;

        /// <summary>形状的源几何：烘焙结果放在这里，从不直接提交，各后端把它复制进管线。</summary>
        internal MeshDrawer SourceShape;

        internal readonly List<TextSlot> Texts = new();
        internal readonly List<ImageSlot> Images = new();

        /// <summary>Screen：形状在管线侧的 MeshDrawer 与其 GameObject。</summary>
        internal MeshDrawer ShapeDrawer;
        internal GameObject ShapeGob;

        /// <summary>Screen：源几何里有没有东西；没有时形状对象保持隐藏。</summary>
        internal bool HasShapeContent;

        /// <summary>Screen：Relayout 分到的相对 Z。</summary>
        internal float ComputedZ;

        /// <summary>Map：预先算好的 <c>EffectItem.GetMesh</c> 标题；Binder 回调每帧路径不能拼字符串。</summary>
        internal string ShapeTitle;
    }

    /// <summary>节点里的一段文本：一个缓存的 <c>TextRenderer</c> 加上烘焙时的摆放信息。</summary>
    internal sealed class TextSlot
    {
        internal TextMeshCacheEntry Entry;
        internal DrawPoint LocalPosition;
        internal Matrix4x4 LocalMatrix;
        internal float BakedOpacity;

        /// <summary>Map：<c>EffectItem.GetMesh</c> 标题。</summary>
        internal string Title;
    }

    /// <summary>节点里的一张图片：每张图片要自己的贴图材质，不能并进形状几何。</summary>
    internal sealed class ImageSlot
    {
        /// <summary>烘焙这张图片时的命令；<see cref="DrawingBackend.SetImageSource"/> 改源矩形时据此重烘。</summary>
        internal BakedImageOp Baked;

        internal MeshDrawer SourceQuad;
        internal Material Material;
        internal Texture2D LastTexture;

        /// <summary>Screen：图片在管线侧的 MeshDrawer 与其 GameObject。</summary>
        internal MeshDrawer Drawer;
        internal GameObject Gob;

        /// <summary>Map：<c>EffectItem.GetMesh</c> 标题。</summary>
        internal string Title;
    }

    /// <summary>
    /// Screen/Map 两个后端的公共部分：节点表、按命令流重建几何、文本与图片槽位的增减、统计与释放。
    /// 子类只管"怎么画上去"：Screen 提交到 GUI 上的 MeshDrawer，Map 在地图的绘制回调里每帧复制。
    /// </summary>
    internal abstract class DrawingBackend : IDisposable
    {
        readonly Dictionary<int, DrawingNode> nodes = new();

        /// <summary>节点 id，按添加顺序。</summary>
        readonly List<int> ids = new();

        protected readonly string debugName;

        /// <summary>按 id 取 Order 的委托，缓存起来：Relayout 可能每帧被触发，不要每次新建闭包。</summary>
        protected readonly Func<int, int> orderOf;

        protected bool disposed;
        protected bool surfaceVisible = true;
        protected DrawPoint surfacePosition;

        protected DrawingBackend(string debugName)
        {
            this.debugName = debugName;
            orderOf = id => nodes[id].Order;
        }

        internal IReadOnlyList<int> NodeIds => ids;

        protected IEnumerable<DrawingNode> Nodes => nodes.Values;

        internal DrawingNode Node(int id) => nodes[id];

        internal bool TryGetNode(int id, out DrawingNode node) => nodes.TryGetValue(id, out node);

        internal DrawingNode CreateNode(int id, Action<DrawContext> build)
        {
            var node = new DrawingNode(id, build);
            nodes[id] = node;
            ids.Add(id);
            return node;
        }

        internal void DestroyNode(int id)
        {
            if (!nodes.TryGetValue(id, out DrawingNode node))
            {
                return;
            }

            nodes.Remove(id);
            ids.Remove(id);
            ReleaseNode(node);
        }

        /// <summary>
        /// 用新录制的命令重建节点的几何、文本与图片。结束前要按节点已保存的运行状态重新应用一遍
        /// （<see cref="DrawingSurfaceRuntime"/> 不会在重建后补发），节点在重建前后的显示才是连续的。
        /// </summary>
        internal void RebuildNode(int id, IReadOnlyList<DrawOp> ops)
        {
            if (disposed || !nodes.TryGetValue(id, out DrawingNode node))
            {
                return;
            }

            BeforeRebuild(node);
            if (node.SourceShape == null)
            {
                node.SourceShape = GeometryCache.CreateSourceBuffer();
            }
            else
            {
                node.SourceShape.clear();
            }

            (List<BakedTextOp> texts, List<BakedImageOp> images) = GeometryCache.Bake(node.SourceShape, ops);
            ReconcileTexts(node, texts);
            ReconcileImages(node, images);
            AfterRebuild(node);
        }

        /// <summary>只改第 <paramref name="index"/> 张图片的源矩形（UV），不重跑构建回调。节点还没落地或没有这张图片时返回 false。</summary>
        internal bool SetImageSource(int id, int index, DrawRect sourcePixelRect)
        {
            if (disposed || !nodes.TryGetValue(id, out DrawingNode node) || (uint)index >= (uint)node.Images.Count)
            {
                return false;
            }

            ImageSlot slot = node.Images[index];
            slot.Baked = slot.Baked.WithSourceRect(sourcePixelRect);
            slot.SourceQuad.clear();
            GeometryCache.BakeImageQuad(slot.SourceQuad, slot.Baked, slot.LastTexture);
            OnImageRebaked(node, slot);
            return true;
        }

        internal void SetTransform(int id, DrawTransform transform)
        {
            DrawingNode node = nodes[id];
            node.Transform = transform;
            OnTransformChanged(node);
        }

        internal void SetOpacity(int id, float opacity)
        {
            DrawingNode node = nodes[id];
            node.Opacity = opacity;
            OnOpacityChanged(node);
        }

        internal void SetVisible(int id, bool visible)
        {
            DrawingNode node = nodes[id];
            node.Visible = visible;
            OnVisibleChanged(node);
        }

        internal void SetOrder(int id, int order) => nodes[id].Order = order;

        /// <summary>节点的 Order/Visible/存在性变化后调用一次，重新计算整个 Surface 的绘制顺序。</summary>
        internal abstract void Relayout();

        internal virtual void SetSurfacePosition(DrawPoint position) => surfacePosition = position;

        internal virtual void SetSurfaceVisible(bool visible) => surfaceVisible = visible;

        /// <summary>游戏切换当前地图时由 <see cref="DrawingRuntime"/> 调用；Screen 不关心，Map 改挂到新地图上。</summary>
        internal virtual void OnCurrentMapChanged(m2d.Map2d current) { }

        internal DrawingDebugStats.BackendStats GetStats()
        {
            int vertices = 0, triangles = 0, textCount = 0;
            foreach (DrawingNode node in nodes.Values)
            {
                // 管线侧的 MeshDrawer 提交后写入计数已清零，统计只能读从不提交的源几何。
                if (node.SourceShape != null)
                {
                    vertices += node.SourceShape.getVertexMax();
                    triangles += node.SourceShape.getTriMax() / 3;
                }

                foreach (ImageSlot image in node.Images)
                {
                    vertices += image.SourceQuad.getVertexMax();
                    triangles += image.SourceQuad.getTriMax() / 3;
                }

                textCount += node.Texts.Count;
            }

            return new DrawingDebugStats.BackendStats(nodes.Count, vertices, triangles, textCount, MapCallbackCount);
        }

        public void Dispose()
        {
            disposed = true;
            OnDisposing();
            foreach (DrawingNode node in nodes.Values)
            {
                ReleaseNode(node);
            }

            nodes.Clear();
            ids.Clear();
            OnDisposed();
        }

        protected virtual int MapCallbackCount => 0;

        /// <summary>重建前：准备好宿主、形状的管线对象这类第一次重建才需要的东西。</summary>
        protected virtual void BeforeRebuild(DrawingNode node) { }

        /// <summary>重建后：把新几何提交出去，并按节点运行状态重新应用一遍。</summary>
        protected virtual void AfterRebuild(DrawingNode node) { }

        /// <summary>为第 <paramref name="index"/> 段文本建一个新槽位。</summary>
        protected abstract TextSlot NewTextSlot(DrawingNode node, int index);

        /// <summary>新的图片槽位已建好源几何与材质，补上后端自己的东西。</summary>
        protected virtual void OnImageSlotCreated(DrawingNode node, ImageSlot slot, int index) { }

        /// <summary>图片换了贴图，材质已换成新的。</summary>
        protected virtual void OnImageMaterialChanged(ImageSlot slot) { }

        /// <summary>图片的源几何被单独重烘过（<see cref="SetImageSource"/>）。</summary>
        protected virtual void OnImageRebaked(DrawingNode node, ImageSlot slot) { }

        /// <summary>拆掉形状在管线侧的对象（源几何由基类销毁）。</summary>
        protected virtual void DestroyShapeObjects(DrawingNode node) { }

        /// <summary>拆掉图片在管线侧的对象（源几何与材质由基类归还）。</summary>
        protected virtual void DestroyImageObjects(ImageSlot slot) { }

        protected virtual void OnTransformChanged(DrawingNode node) { }

        protected virtual void OnOpacityChanged(DrawingNode node) { }

        protected virtual void OnVisibleChanged(DrawingNode node) { }

        protected virtual void OnDisposing() { }

        protected virtual void OnDisposed() { }

        void ReconcileTexts(DrawingNode node, List<BakedTextOp> texts)
        {
            while (node.Texts.Count > texts.Count)
            {
                int last = node.Texts.Count - 1;
                node.Texts[last].Entry.Dispose();
                node.Texts.RemoveAt(last);
            }

            for (int i = 0; i < texts.Count; i++)
            {
                if (i >= node.Texts.Count)
                {
                    node.Texts.Add(NewTextSlot(node, i));
                }

                BakedTextOp baked = texts[i];
                TextSlot text = node.Texts[i];
                text.Entry.UpdateContent(baked.Text, baked.Style);
                text.LocalPosition = baked.LocalPosition;
                text.LocalMatrix = baked.LocalMatrix;
                text.BakedOpacity = baked.Opacity;
            }
        }

        void ReconcileImages(DrawingNode node, List<BakedImageOp> images)
        {
            while (node.Images.Count > images.Count)
            {
                int last = node.Images.Count - 1;
                ReleaseImage(node.Images[last]);
                node.Images.RemoveAt(last);
            }

            for (int i = 0; i < images.Count; i++)
            {
                BakedImageOp baked = images[i];
                Texture2D texture = baked.Image.Texture;
                ImageSlot slot;
                if (i >= node.Images.Count)
                {
                    slot = new ImageSlot
                    {
                        SourceQuad = GeometryCache.CreateSourceBuffer(),
                        Material = SharedImageMaterials.Acquire(texture),
                        LastTexture = texture,
                    };
                    node.Images.Add(slot);
                    OnImageSlotCreated(node, slot, i);
                }
                else
                {
                    slot = node.Images[i];
                    slot.SourceQuad.clear();
                    if (slot.LastTexture != texture)
                    {
                        Texture2D oldTexture = slot.LastTexture;
                        slot.Material = SharedImageMaterials.Acquire(texture);
                        slot.LastTexture = texture;
                        OnImageMaterialChanged(slot);
                        SharedImageMaterials.Release(oldTexture);
                    }
                }

                slot.Baked = baked;
                GeometryCache.BakeImageQuad(slot.SourceQuad, baked, texture);
            }
        }

        void ReleaseNode(DrawingNode node)
        {
            DestroyShapeObjects(node);
            node.SourceShape?.destruct();
            node.SourceShape = null;
            foreach (TextSlot text in node.Texts)
            {
                text.Entry.Dispose();
            }

            foreach (ImageSlot image in node.Images)
            {
                ReleaseImage(image);
            }

            node.Texts.Clear();
            node.Images.Clear();
        }

        void ReleaseImage(ImageSlot slot)
        {
            DestroyImageObjects(slot);
            SharedImageMaterials.Release(slot.LastTexture);
            slot.LastTexture = null;
            slot.Material = null;
            slot.SourceQuad?.destruct();
            slot.SourceQuad = null;
        }
    }
}
