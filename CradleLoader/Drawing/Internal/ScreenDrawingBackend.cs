using System;
using System.Collections.Generic;
using UnityEngine;
using XX;

namespace CradleLoader.Drawing.Internal
{
    /// <summary>
    /// Screen 后端：GUI Layer 上的 <c>MultiMeshRenderer</c>（开 Valotile）宿主，按原版界面代码的方式直接往游戏的渲染管线提交。
    /// 每个节点把命令流烘焙进自己的源几何（<see cref="GeometryCache.CreateSourceBuffer"/>，从不提交），形状和每张图片
    /// 各有一个管线侧的 <c>MeshDrawer</c>（自己的子 GameObject；同一张贴图的图片槽共用一个材质，见 <see cref="SharedImageMaterials"/>）。几何或不透明度变化时走一次
    /// <see cref="Submit"/>：clear → 按节点不透明度着色复制源几何 → <c>updateForMeshRenderer()</c>，与 Map 后端每帧往 Effect Mesh 复制是同一套做法。
    /// 位置/旋转/缩放/深度复用 GameObject 的 Unity Transform，不重新三角化；文本命令是独立的 <c>TextRenderer</c> 子物体直接摆放。
    /// Surface 位置、节点平移、文本位置都是像素，写进 localPosition 前按原版 <c>IN.PosP</c> 的换算（64 像素 = 1 Unity 单位）。
    /// </summary>
    internal sealed class ScreenDrawingBackend : IDrawingBackend
    {
        const float SurfaceZStep = -0.001f;
        const float NodeZStep = -0.00002f;

        /// <summary>可见节点数少于这个值时节点 Z 用固定步长 <see cref="NodeZStep"/>；达到后改为把 <see cref="SurfaceZStep"/> 按节点数均分。</summary>
        const int FixedZStepNodeLimit = 50;

        sealed class TextSlotState
        {
            internal TextMeshCacheEntry Entry;
            internal DrawPoint LocalPosition;
            internal Matrix4x4 LocalMatrix;
            internal float BakedOpacity;
        }

        sealed class ImageSlotState
        {
            internal GameObject Gob;
            internal MeshDrawer Drawer;
            internal Material Material;
            internal Texture2D LastTexture;
            internal MeshDrawer SourceQuad;
        }

        sealed class NodeState
        {
            internal MeshDrawer SourceShape;
            internal MeshDrawer ShapeDrawer;
            internal GameObject ShapeGob;
            internal bool HasShapeContent;
            internal readonly List<TextSlotState> Texts = new();
            internal readonly List<ImageSlotState> Images = new();
            internal DrawTransform Transform = DrawTransform.Identity;
            internal float Opacity = 1f;
            internal bool Visible = true;
            internal int Order;
            internal float ComputedZ;
        }

        readonly DrawPlane plane;
        readonly int surfaceOrder;
        readonly string debugName;
        readonly Dictionary<int, NodeState> nodes = new();
        readonly List<int> visibleInDrawOrder = new();
        readonly Func<int, int> nodeOrderOf;
        readonly Func<int, bool> nodeVisibleOf;

        GameObject host;
        MultiMeshRenderer meshes;
        bool built;
        bool disposed;
        bool surfaceVisible = true;
        DrawPoint surfacePosition;

        internal ScreenDrawingBackend(DrawPlane plane, int surfaceOrder, string debugName)
        {
            this.plane = plane;
            this.surfaceOrder = surfaceOrder;
            this.debugName = debugName;
            // 缓存这两个查表委托：Relayout 可能每帧被节点可见性/顺序变化触发，不要每次都新建闭包。
            nodeOrderOf = id => nodes[id].Order;
            nodeVisibleOf = id => nodes[id].Visible;
        }

        public void SetSurfacePosition(DrawPoint position)
        {
            surfacePosition = position;
            if (host != null)
            {
                ApplySurfacePosition();
            }
        }

        /// <summary>像素 → Unity 单位，与原版 <c>IN.PosP</c> 摆放 GUI 物体的换算相同。</summary>
        void ApplySurfacePosition()
        {
            Vector3 units = DrawNodeGeometry.ToUnits(surfacePosition);
            host.transform.localPosition = new Vector3(units.x, units.y, host.transform.localPosition.z);
        }

        public void SetSurfaceVisible(bool visible)
        {
            // host 本身永远保持 active：如果连它一起关掉，之后再往它下面挂新的 MeshDrawer/TextRenderer
            // 子物体时会因为祖先 inactive 而不跑 Awake，Size/Align/Redraw 那一套调用会因为内部状态
            // 没初始化而出问题。真正的隐藏落在每个节点自己的 GameObject 上（见 ApplyActive）。
            surfaceVisible = visible;
            foreach (NodeState state in nodes.Values)
            {
                ApplyActive(state);
            }
        }

        public void CreateNode(int nodeId) => nodes[nodeId] = new NodeState();

        public void RebuildNode(int nodeId, IReadOnlyList<DrawOp> ops)
        {
            if (disposed || !nodes.TryGetValue(nodeId, out NodeState state))
            {
                return;
            }

            EnsureReady();
            if (state.SourceShape == null)
            {
                state.SourceShape = GeometryCache.CreateSourceBuffer();
                state.ShapeDrawer = meshes.Make(MTRX.MtrMeshNormal);
                state.ShapeGob = meshes.GetGob(state.ShapeDrawer);
            }
            else
            {
                state.SourceShape.clear();
            }

            (List<BakedTextOp> texts, List<BakedImageOp> images) = GeometryCache.Bake(state.SourceShape, ops);
            state.HasShapeContent = state.SourceShape.exist_content;

            ReconcileTexts(state, texts, nodeId);
            ReconcileImages(state, images, nodeId);
            SubmitAll(state);
            // 文字 alpha 只在重建之后（这里）和 SetOpacity 里设置；ApplyVisualState 不再每次都打一遍，避免牵动文字网格。
            ApplyTextOpacity(state);
            ApplyVisualState(state);
        }

        public void SetTransform(int nodeId, DrawTransform transform)
        {
            NodeState state = nodes[nodeId];
            state.Transform = transform;
            if (built)
            {
                ApplyVisualState(state);
            }
        }

        public void SetOpacity(int nodeId, float opacity)
        {
            NodeState state = nodes[nodeId];
            state.Opacity = opacity;
            if (built)
            {
                SubmitAll(state);
                ApplyTextOpacity(state);
            }
        }

        public void SetVisible(int nodeId, bool visible)
        {
            NodeState state = nodes[nodeId];
            state.Visible = visible;
            if (built)
            {
                ApplyActive(state);
            }
        }

        public void SetOrder(int nodeId, int order)
        {
            nodes[nodeId].Order = order;
        }

        public void DestroyNode(int nodeId)
        {
            if (!nodes.TryGetValue(nodeId, out NodeState state))
            {
                return;
            }

            DestroyShape(state);
            foreach (TextSlotState text in state.Texts)
            {
                text.Entry.Dispose();
            }
            foreach (ImageSlotState image in state.Images)
            {
                DestroyImageSlot(image);
            }
            nodes.Remove(nodeId);
        }

        public void Relayout(IReadOnlyList<int> nodeIdsInOrder)
        {
            if (!built)
            {
                return;
            }

            // host 自己的 Transform 已经携带了 Plane/SurfaceOrder 的那部分 Z（见 EnsureReady），
            // 这里只需要在节点之间分配一点相对偏移，否则会把 host 的基准 Z 重复叠加一遍。
            DrawBatchBuilder.Order(nodeIdsInOrder, nodeOrderOf, nodeVisibleOf, visibleInDrawOrder);

            // 节点多时固定步长会伸进下一个 Surface 的 Z 范围，所以超过上限后按节点数把 SurfaceZStep 均分。
            int count = visibleInDrawOrder.Count;
            float step = count < FixedZStepNodeLimit ? NodeZStep : SurfaceZStep / (count + 1);
            for (int i = 0; i < count; i++)
            {
                NodeState state = nodes[visibleInDrawOrder[i]];
                float z = step * i;
                // 只有 Z 真的变了才改；显隐由 SetVisible/SetSurfaceVisible 直接处理，这里不需要重走 ApplyVisualState。
                if (state.ComputedZ != z)
                {
                    state.ComputedZ = z;
                    ApplyZ(state);
                }
            }
        }

        public void OnCurrentMapChanged(m2d.Map2d current)
        {
            // Screen Surface 挂在 GUI 上，与地图无关。
        }

        public DrawingDebugStats.BackendStats GetStats()
        {
            int vertices = 0, triangles = 0, textCount = 0;
            foreach (NodeState state in nodes.Values)
            {
                // 管线侧的 MeshDrawer 提交后写入计数已清零，统计只能读从不提交的源几何。
                if (state.SourceShape != null)
                {
                    vertices += state.SourceShape.getVertexMax();
                    triangles += state.SourceShape.getTriMax() / 3;
                }
                foreach (ImageSlotState image in state.Images)
                {
                    vertices += image.SourceQuad.getVertexMax();
                    triangles += image.SourceQuad.getTriMax() / 3;
                }
                textCount += state.Texts.Count;
            }
            return new DrawingDebugStats.BackendStats(nodes.Count, vertices, triangles, textCount, mapCallbacks: 0);
        }

        public void Dispose()
        {
            disposed = true;
            foreach (NodeState state in nodes.Values)
            {
                DestroyShape(state);
                foreach (TextSlotState text in state.Texts)
                {
                    text.Entry.Dispose();
                }
                foreach (ImageSlotState image in state.Images)
                {
                    DestroyImageSlot(image);
                }
            }
            nodes.Clear();

            if (host != null)
            {
                UnityEngine.Object.Destroy(host);
            }
            host = null;
            meshes = null;
            built = false;
        }

        /// <summary>
        /// 懒建 GUI Layer 上的宿主。调用方（<see cref="DrawingSurfaceRuntime.RunBuild"/>）已经通过
        /// <c>GameSessionRuntime.WhenReady</c> 保证了此时 MTRX/字体已经就绪，这里不用再判 <c>IsReady</c>。
        /// </summary>
        void EnsureReady()
        {
            if (built)
            {
                return;
            }

            int guiLayer = LayerMask.NameToLayer(IN.gui_layer_name);
            if (guiLayer < 0)
            {
                throw new InvalidOperationException($"GUI layer was not found: {IN.gui_layer_name}");
            }

            host = new GameObject("CradleLoader.Drawing.Screen." + debugName)
            {
                layer = guiLayer,
            };
            UnityEngine.Object.DontDestroyOnLoad(host);
            IN.setZ(host.transform, ComputePlaneBaseZ(plane) + surfaceOrder * SurfaceZStep);
            // 宿主在第一次构建时才创建，之前设的 Position 只记在字段里，这里补上。
            ApplySurfacePosition();

            meshes = host.AddComponent<MultiMeshRenderer>();
            meshes.BaseZ(0f);
            meshes.use_valotile = true;
            meshes.valotile_enabled = true;

            built = true;
        }

        static float ComputePlaneBaseZ(DrawPlane plane) => plane switch
        {
            DrawPlane.Background => -0.9f,
            DrawPlane.Hud => -0.5f,
            DrawPlane.Overlay => -0.1f,
            _ => throw new NotSupportedException($"{plane} is not a valid Screen plane."),
        };

        void ReconcileTexts(NodeState state, List<BakedTextOp> texts, int nodeId)
        {
            while (state.Texts.Count > texts.Count)
            {
                int last = state.Texts.Count - 1;
                state.Texts[last].Entry.Dispose();
                state.Texts.RemoveAt(last);
            }

            for (int i = 0; i < texts.Count; i++)
            {
                BakedTextOp baked = texts[i];
                if (i >= state.Texts.Count)
                {
                    var slot = new TextSlotState
                    {
                        Entry = new TextMeshCacheEntry(
                            host, host.layer, $"CradleLoader.Drawing.Screen.{debugName}.Node{nodeId}.Text{i}", visible: true),
                    };
                    state.Texts.Add(slot);
                }

                TextSlotState text = state.Texts[i];
                text.Entry.UpdateContent(baked.Text, baked.Style);
                text.LocalPosition = baked.LocalPosition;
                text.LocalMatrix = baked.LocalMatrix;
                text.BakedOpacity = baked.Opacity;
            }
        }

        void ReconcileImages(NodeState state, List<BakedImageOp> images, int nodeId)
        {
            while (state.Images.Count > images.Count)
            {
                int last = state.Images.Count - 1;
                DestroyImageSlot(state.Images[last]);
                state.Images.RemoveAt(last);
            }

            for (int i = 0; i < images.Count; i++)
            {
                if (i >= state.Images.Count)
                {
                    state.Images.Add(new ImageSlotState());
                }

                AuthorImageQuad(state.Images[i], images[i], $"CradleLoader.Drawing.Screen.{debugName}.Node{nodeId}.Image{i}");
            }
        }

        void AuthorImageQuad(ImageSlotState slot, BakedImageOp baked, string slotDebugName)
        {
            Texture2D texture = baked.Image.Texture;
            if (slot.Drawer == null)
            {
                slot.Material = SharedImageMaterials.Acquire(texture);
                slot.LastTexture = texture;
                slot.Drawer = meshes.Make(slot.Material);
                slot.Gob = meshes.GetGob(slot.Drawer);
                slot.Gob.name = slotDebugName;
                slot.SourceQuad = GeometryCache.CreateSourceBuffer();
            }
            else
            {
                if (slot.LastTexture != texture)
                {
                    Texture oldTexture = slot.LastTexture;
                    slot.Material = SharedImageMaterials.Acquire(texture);
                    // 材质归共享表所有，这里不传 cloned：drawer 不会去销毁它。
                    slot.Drawer.setMaterial(slot.Material);
                    SharedImageMaterials.Release(oldTexture);
                    slot.LastTexture = texture;
                }

                slot.SourceQuad.clear();
            }

            GeometryCache.BakeImageQuad(slot.SourceQuad, baked, texture);
        }

        /// <summary>
        /// 形状的 Drawer/GameObject 是宿主上 <c>MultiMeshRenderer.Make</c> 建的，必须经 <c>DestroyOne</c> 归还：
        /// 它会销毁 GameObject、destruct 网格并移出 MMR 的数组；只 Destroy GameObject 会在数组里留下残留条目。
        /// </summary>
        void DestroyShape(NodeState state)
        {
            if (state.ShapeDrawer != null && meshes != null)
            {
                meshes.DestroyOne(state.ShapeDrawer);
            }
            else if (state.ShapeGob != null)
            {
                UnityEngine.Object.Destroy(state.ShapeGob);
            }
            state.ShapeDrawer = null;
            state.ShapeGob = null;
            state.SourceShape?.destruct();
        }

        void DestroyImageSlot(ImageSlotState slot)
        {
            // 同 DestroyShape：Drawer 归宿主的 MultiMeshRenderer 管。
            if (slot.Drawer != null && meshes != null)
            {
                meshes.DestroyOne(slot.Drawer);
            }
            else if (slot.Gob != null)
            {
                UnityEngine.Object.Destroy(slot.Gob);
            }
            slot.Drawer = null;
            slot.Gob = null;
            SharedImageMaterials.Release(slot.LastTexture);
            slot.LastTexture = null;
            slot.Material = null;
            slot.SourceQuad?.destruct();
        }

        /// <summary>只更新节点各 GameObject 的 Z（Relayout 改了顺序时用）；X/Y 与变换保持不动。</summary>
        void ApplyZ(NodeState state)
        {
            if (state.ShapeGob != null)
            {
                SetLocalZ(state.ShapeGob.transform, state.ComputedZ);
            }
            foreach (ImageSlotState image in state.Images)
            {
                SetLocalZ(image.Gob.transform, state.ComputedZ);
            }
            foreach (TextSlotState text in state.Texts)
            {
                SetLocalZ(text.Entry.Host.transform, state.ComputedZ);
            }
        }

        static void SetLocalZ(Transform t, float z)
        {
            Vector3 p = t.localPosition;
            t.localPosition = new Vector3(p.x, p.y, z);
        }

        void ApplyVisualState(NodeState state)
        {
            ApplyActive(state);

            Vector3 translation = DrawNodeGeometry.ToUnits(state.Transform.Translation);
            if (state.ShapeGob != null)
            {
                state.ShapeGob.transform.localPosition = new Vector3(translation.x, translation.y, state.ComputedZ);
                state.ShapeGob.transform.localRotation = Quaternion.Euler(0f, 0f, state.Transform.Rotation * Mathf.Rad2Deg);
                state.ShapeGob.transform.localScale = new Vector3(state.Transform.ScaleX, state.Transform.ScaleY, 1f);
            }

            foreach (ImageSlotState image in state.Images)
            {
                image.Gob.transform.localPosition = new Vector3(translation.x, translation.y, state.ComputedZ);
                image.Gob.transform.localRotation = Quaternion.Euler(0f, 0f, state.Transform.Rotation * Mathf.Rad2Deg);
                image.Gob.transform.localScale = new Vector3(state.Transform.ScaleX, state.Transform.ScaleY, 1f);
            }

            Matrix4x4 nodeMatrix = DrawNodeGeometry.ToMatrix(state.Transform);
            foreach (TextSlotState text in state.Texts)
            {
                Matrix4x4 full = nodeMatrix * text.LocalMatrix;
                Vector3 pos = full.MultiplyPoint3x4(DrawNodeGeometry.ToUnits(text.LocalPosition));
                Transform t = text.Entry.Host.transform;
                t.localPosition = new Vector3(pos.x, pos.y, state.ComputedZ);
                t.localRotation = full.rotation;
                Vector3 scale = full.lossyScale;
                t.localScale = new Vector3(scale.x, scale.y, 1f);
            }
        }

        void ApplyActive(NodeState state)
        {
            bool visible = state.Visible && surfaceVisible;
            if (state.ShapeGob != null)
            {
                state.ShapeGob.SetActive(visible && state.HasShapeContent);
            }
            foreach (ImageSlotState image in state.Images)
            {
                image.Gob.SetActive(visible);
            }
            foreach (TextSlotState text in state.Texts)
            {
                if (!text.Entry.IsDisposed)
                {
                    text.Entry.Host.SetActive(visible);
                }
            }
        }

        /// <summary>
        /// 往游戏的渲染管线提交一次，做法与原版界面代码相同：clear → 画 → <c>updateForMeshRenderer()</c>。
        /// 提交会把绘制数量记到 <c>ValotileRenderer</c> 上，由它每帧直接从 MeshDrawer 的数组画出来，同时把 MeshDrawer
        /// 的写入计数清零给下一次重画用——所以提交之后不能再从管线侧的 MeshDrawer 读顶点数或颜色，要读就读源几何。
        /// 这里画的是源几何的整体复制，节点不透明度经 <c>Col</c> 与每个顶点的颜色相乘。
        /// </summary>
        static void Submit(MeshDrawer target, MeshDrawer source, float opacity)
        {
            target.clear();
            target.Col = GeometryCache.TintWhite(opacity);
            target.RotaTempMeshDrawer(0f, 0f, 1f, 1f, 0f, source, flip: false, get_color: true);
            target.updateForMeshRenderer();
        }

        static void SubmitAll(NodeState state)
        {
            if (state.ShapeDrawer != null)
            {
                Submit(state.ShapeDrawer, state.SourceShape, state.Opacity);
            }
            foreach (ImageSlotState image in state.Images)
            {
                Submit(image.Drawer, image.SourceQuad, state.Opacity);
            }
        }

        void ApplyTextOpacity(NodeState state)
        {
            float opacity = Mathf.Clamp01(state.Opacity);
            foreach (TextSlotState text in state.Texts)
            {
                text.Entry.Renderer.Alpha(Mathf.Clamp01(opacity * text.BakedOpacity));
            }
        }
    }
}
