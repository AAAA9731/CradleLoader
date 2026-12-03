using System;
using System.Collections.Generic;
using UnityEngine;
using XX;

namespace CradleLoader.Drawing.Internal
{
    /// <summary>
    /// Screen 后端：GUI Layer 上的 <c>MultiMeshRenderer</c>（开 Valotile）宿主，按原版界面代码的方式直接往游戏的渲染管线提交。
    /// 形状和每张图片各有一个管线侧的 <c>MeshDrawer</c>（自己的子 GameObject；同一张贴图的图片槽共用一个材质，见 <see cref="SharedImageMaterials"/>）。
    /// 几何或不透明度变化时走一次 <see cref="Submit"/>：clear → 按节点不透明度着色复制源几何 → <c>updateForMeshRenderer()</c>。
    /// 位置/旋转/缩放/深度复用 GameObject 的 Transform，不重新三角化；文本是独立的 <c>TextRenderer</c> 子物体直接摆放。
    /// Surface 位置、节点平移、文本位置都是像素，写进 localPosition 前按原版 <c>IN.PosP</c> 的换算（64 像素 = 1 Unity 单位）。
    /// </summary>
    internal sealed class ScreenDrawingBackend : DrawingBackend
    {
        const float SurfaceZStep = -0.001f;
        const float NodeZStep = -0.00002f;

        /// <summary>可见节点数少于这个值时节点 Z 用固定步长 <see cref="NodeZStep"/>；达到后改为把 <see cref="SurfaceZStep"/> 按节点数均分。</summary>
        const int FixedZStepNodeLimit = 50;

        readonly DrawPlane plane;
        readonly int surfaceOrder;
        readonly List<int> visibleInDrawOrder = new();
        readonly Func<int, bool> visibleOf;

        GameObject host;
        MultiMeshRenderer meshes;

        internal ScreenDrawingBackend(DrawPlane plane, int surfaceOrder, string debugName)
            : base(debugName)
        {
            this.plane = plane;
            this.surfaceOrder = surfaceOrder;
            visibleOf = id => Node(id).Visible;
        }

        bool Built => meshes != null;

        internal override void SetSurfacePosition(DrawPoint position)
        {
            base.SetSurfacePosition(position);
            if (host != null)
            {
                ApplySurfacePosition();
            }
        }

        /// <summary>
        /// 宿主本身永远保持 active：连它一起关掉的话，之后再往下挂的 MeshDrawer/TextRenderer 子物体因祖先 inactive 不跑 Awake，
        /// 内部状态没初始化。真正的隐藏落在每个节点自己的 GameObject 上（见 <see cref="ApplyActive"/>）。
        /// </summary>
        internal override void SetSurfaceVisible(bool visible)
        {
            base.SetSurfaceVisible(visible);
            foreach (DrawingNode node in Nodes)
            {
                ApplyActive(node);
            }
        }

        internal override void Relayout()
        {
            if (!Built)
            {
                return;
            }

            // 宿主的 Z 已经带了 Plane/SurfaceOrder 那部分（见 EnsureReady），这里只在节点之间分一点相对偏移。
            DrawBatchBuilder.Order(NodeIds, orderOf, visibleOf, visibleInDrawOrder);

            // 节点多时固定步长会伸进下一个 Surface 的 Z 范围，所以超过上限后按节点数把 SurfaceZStep 均分。
            int count = visibleInDrawOrder.Count;
            float step = count < FixedZStepNodeLimit ? NodeZStep : SurfaceZStep / (count + 1);
            for (int i = 0; i < count; i++)
            {
                DrawingNode node = Node(visibleInDrawOrder[i]);
                float z = step * i;
                if (node.ComputedZ != z)
                {
                    node.ComputedZ = z;
                    ApplyZ(node);
                }
            }
        }

        protected override void BeforeRebuild(DrawingNode node)
        {
            EnsureReady();
            if (node.ShapeDrawer == null)
            {
                node.ShapeDrawer = meshes.Make(MTRX.MtrMeshNormal);
                node.ShapeGob = meshes.GetGob(node.ShapeDrawer);
            }
        }

        protected override void AfterRebuild(DrawingNode node)
        {
            node.HasShapeContent = node.SourceShape.exist_content;
            SubmitAll(node);

            // 文字 alpha 只在重建之后和不透明度变化时设置，避免牵动文字网格。
            ApplyTextOpacity(node);
            ApplyVisualState(node);
        }

        protected override TextSlot NewTextSlot(DrawingNode node, int index)
        {
            return new TextSlot
            {
                Entry = new TextMeshCacheEntry(
                    host, host.layer, $"CradleLoader.Drawing.Screen.{debugName}.Node{node.Id}.Text{index}", visible: true),
            };
        }

        protected override void OnImageSlotCreated(DrawingNode node, ImageSlot slot, int index)
        {
            slot.Drawer = meshes.Make(slot.Material);
            slot.Gob = meshes.GetGob(slot.Drawer);
            slot.Gob.name = $"CradleLoader.Drawing.Screen.{debugName}.Node{node.Id}.Image{index}";
        }

        /// <summary>材质归共享表所有，不传 cloned：drawer 不会去销毁它。</summary>
        protected override void OnImageMaterialChanged(ImageSlot slot) => slot.Drawer.setMaterial(slot.Material);

        protected override void OnImageRebaked(DrawingNode node, ImageSlot slot) => Submit(slot.Drawer, slot.SourceQuad, node.Opacity);

        /// <summary>
        /// 形状的 Drawer/GameObject 是宿主上 <c>MultiMeshRenderer.Make</c> 建的，必须经 <c>DestroyOne</c> 归还：
        /// 它会销毁 GameObject、destruct 网格并移出 MMR 的数组；只 Destroy GameObject 会在数组里留下残留条目。
        /// </summary>
        protected override void DestroyShapeObjects(DrawingNode node)
        {
            DestroyDrawer(node.ShapeDrawer, node.ShapeGob);
            node.ShapeDrawer = null;
            node.ShapeGob = null;
        }

        protected override void DestroyImageObjects(ImageSlot slot)
        {
            DestroyDrawer(slot.Drawer, slot.Gob);
            slot.Drawer = null;
            slot.Gob = null;
        }

        protected override void OnTransformChanged(DrawingNode node)
        {
            if (Built)
            {
                ApplyVisualState(node);
            }
        }

        protected override void OnOpacityChanged(DrawingNode node)
        {
            if (Built)
            {
                SubmitAll(node);
                ApplyTextOpacity(node);
            }
        }

        protected override void OnVisibleChanged(DrawingNode node)
        {
            if (Built)
            {
                ApplyActive(node);
            }
        }

        protected override void OnDisposed()
        {
            if (host != null)
            {
                UnityEngine.Object.Destroy(host);
            }

            host = null;
            meshes = null;
        }

        void DestroyDrawer(MeshDrawer drawer, GameObject gob)
        {
            if (drawer != null && meshes != null)
            {
                meshes.DestroyOne(drawer);
            }
            else if (gob != null)
            {
                UnityEngine.Object.Destroy(gob);
            }
        }

        /// <summary>
        /// 懒建 GUI Layer 上的宿主。调用方（<see cref="DrawingSurfaceRuntime"/> 的重建）已经通过
        /// <c>GameSessionRuntime.WhenReady</c> 保证此时 MTRX/字体已就绪。
        /// </summary>
        void EnsureReady()
        {
            if (Built)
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
            IN.setZ(host.transform, PlaneBaseZ(plane) + surfaceOrder * SurfaceZStep);

            // 宿主在第一次构建时才创建，之前设的 Position 只记在字段里，这里补上。
            ApplySurfacePosition();
            meshes = host.AddComponent<MultiMeshRenderer>();
            meshes.BaseZ(0f);
            meshes.use_valotile = true;
            meshes.valotile_enabled = true;
        }

        static float PlaneBaseZ(DrawPlane plane) => plane switch
        {
            DrawPlane.Background => -0.9f,
            DrawPlane.Hud => -0.5f,
            DrawPlane.Overlay => -0.1f,
            _ => throw new NotSupportedException($"{plane} is not a valid Screen plane."),
        };

        void ApplySurfacePosition()
        {
            Vector3 units = DrawNodeGeometry.ToUnits(surfacePosition);
            host.transform.localPosition = new Vector3(units.x, units.y, host.transform.localPosition.z);
        }

        /// <summary>只更新节点各 GameObject 的 Z（Relayout 改了顺序时用）；X/Y 与变换保持不动。</summary>
        static void ApplyZ(DrawingNode node)
        {
            if (node.ShapeGob != null)
            {
                SetLocalZ(node.ShapeGob.transform, node.ComputedZ);
            }

            foreach (ImageSlot image in node.Images)
            {
                SetLocalZ(image.Gob.transform, node.ComputedZ);
            }

            foreach (TextSlot text in node.Texts)
            {
                SetLocalZ(text.Entry.Host.transform, node.ComputedZ);
            }
        }

        static void SetLocalZ(Transform t, float z)
        {
            Vector3 p = t.localPosition;
            t.localPosition = new Vector3(p.x, p.y, z);
        }

        void ApplyVisualState(DrawingNode node)
        {
            ApplyActive(node);

            Vector3 translation = DrawNodeGeometry.ToUnits(node.Transform.Translation);
            var position = new Vector3(translation.x, translation.y, node.ComputedZ);
            Quaternion rotation = Quaternion.Euler(0f, 0f, node.Transform.Rotation * Mathf.Rad2Deg);
            var scale = new Vector3(node.Transform.ScaleX, node.Transform.ScaleY, 1f);
            if (node.ShapeGob != null)
            {
                Place(node.ShapeGob.transform, position, rotation, scale);
            }

            foreach (ImageSlot image in node.Images)
            {
                Place(image.Gob.transform, position, rotation, scale);
            }

            Matrix4x4 nodeMatrix = DrawNodeGeometry.ToMatrix(node.Transform);
            foreach (TextSlot text in node.Texts)
            {
                Matrix4x4 full = nodeMatrix * text.LocalMatrix;
                Vector3 pos = full.MultiplyPoint3x4(DrawNodeGeometry.ToUnits(text.LocalPosition));
                Vector3 lossy = full.lossyScale;
                Place(text.Entry.Host.transform, new Vector3(pos.x, pos.y, node.ComputedZ), full.rotation, new Vector3(lossy.x, lossy.y, 1f));
            }
        }

        static void Place(Transform t, Vector3 position, Quaternion rotation, Vector3 scale)
        {
            t.localPosition = position;
            t.localRotation = rotation;
            t.localScale = scale;
        }

        void ApplyActive(DrawingNode node)
        {
            bool visible = node.Visible && surfaceVisible;
            if (node.ShapeGob != null)
            {
                node.ShapeGob.SetActive(visible && node.HasShapeContent);
            }

            foreach (ImageSlot image in node.Images)
            {
                image.Gob.SetActive(visible);
            }

            foreach (TextSlot text in node.Texts)
            {
                if (!text.Entry.IsDisposed)
                {
                    text.Entry.Host.SetActive(visible);
                }
            }
        }

        /// <summary>
        /// 往游戏的渲染管线提交一次，做法与原版界面代码相同：clear → 画 → <c>updateForMeshRenderer()</c>。
        /// 提交会把绘制数量记到 <c>ValotileRenderer</c> 上，由它每帧直接从 MeshDrawer 的数组画出来，同时把写入计数清零——
        /// 所以提交之后不能再从管线侧的 MeshDrawer 读顶点数或颜色，要读就读源几何。节点不透明度经 <c>Col</c> 与顶点颜色相乘。
        /// </summary>
        static void Submit(MeshDrawer target, MeshDrawer source, float opacity)
        {
            target.clear();
            target.Col = GeometryCache.TintWhite(opacity);
            target.RotaTempMeshDrawer(0f, 0f, 1f, 1f, 0f, source, flip: false, get_color: true);
            target.updateForMeshRenderer();
        }

        static void SubmitAll(DrawingNode node)
        {
            if (node.ShapeDrawer != null)
            {
                Submit(node.ShapeDrawer, node.SourceShape, node.Opacity);
            }

            foreach (ImageSlot image in node.Images)
            {
                Submit(image.Drawer, image.SourceQuad, node.Opacity);
            }
        }

        static void ApplyTextOpacity(DrawingNode node)
        {
            float opacity = Mathf.Clamp01(node.Opacity);
            foreach (TextSlot text in node.Texts)
            {
                text.Entry.Renderer.Alpha(Mathf.Clamp01(opacity * text.BakedOpacity));
            }
        }
    }
}
