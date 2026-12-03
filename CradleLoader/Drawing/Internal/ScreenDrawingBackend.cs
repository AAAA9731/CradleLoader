using System;
using System.Collections.Generic;
using CradleLoader.Infra;
using UnityEngine;
using XX;

namespace CradleLoader.Drawing.Internal
{
    /// <summary>
    /// Screen 后端：GUI Layer 上的 <c>MultiMeshRenderer</c>（开 Valotile）宿主，按原版界面代码的方式直接往游戏的渲染管线提交。
    /// 每个节点的路径几何和每张图片各有一个管线侧的 <c>MeshDrawer</c>（自己的子 GameObject；同一张贴图的图片共用一个材质，
    /// 见 <see cref="SharedImageMaterials"/>），文本是独立的 <c>TextRenderer</c> 子物体。
    /// Surface 位置、节点平移、文本位置都是像素，写进 localPosition 前按原版 <c>IN.PosP</c> 的换算（64 像素 = 1 Unity 单位）。
    /// </summary>
    /// <remarks>
    /// 深度：原版 GUI 按 z 从大到小画（z 越小越靠前），z 相同的先后不确定。每个 Surface 占一段 z 带
    /// （由 <see cref="DrawingSurfaceRegistry"/> 在平面的 z 带里按 ScreenOrder 均分，或被 <see cref="PinDepth"/> 钉住），
    /// 宿主放在带的后沿；带内按绘制顺序给每个可见节点分一小段，节点内再按"路径、图片、文本"分开，任何两个对象都不共用 z。
    /// </remarks>
    internal sealed class ScreenDrawingBackend : DrawingBackend
    {
        readonly List<ScreenNode> visibleInDrawOrder = new();

        GameObject host;
        MultiMeshRenderer meshes;

        /// <summary>z 带的后沿（宿主的 z），带往前（z 更小）延伸 <see cref="bandDepth"/>。</summary>
        float backZ;
        float bandDepth = UiDepth.PinnedSurfaceDepth;

        internal ScreenDrawingBackend(DrawingSurface surface)
            : base(surface)
        {
        }

        internal bool Built => meshes != null;

        internal GameObject Host => host;

        internal MultiMeshRenderer Meshes => meshes;

        internal bool DepthPinned { get; private set; }

        internal string DebugName => Surface.DebugName;

        internal bool SurfaceVisible => Surface.CurrentVisible;

        internal override RenderNode CreateNode(DrawNode owner) => new ScreenNode(owner, this);

        /// <summary>由 <see cref="DrawingSurfaceRegistry"/> 分配所在平面里的一段 z 带；已被钉住时忽略。</summary>
        internal void AssignDepthBand(float back, float depth)
        {
            if (!DepthPinned)
            {
                SetDepthBand(back, depth);
            }
        }

        internal void PinDepth(float back)
        {
            DepthPinned = true;
            SetDepthBand(back, UiDepth.PinnedSurfaceDepth);
        }

        /// <summary>
        /// 宿主本身永远保持 active：连它一起关掉的话，之后再往下挂的 MeshDrawer/TextRenderer 子物体因祖先 inactive 不跑 Awake，
        /// 内部状态没初始化。真正的隐藏落在每个节点自己的 GameObject 上（见 <see cref="ScreenNode.ApplyActive"/>）。
        /// </summary>
        internal override void OnSurfaceVisibleChanged()
        {
            IReadOnlyList<DrawNode> nodes = Surface.Nodes;
            for (int i = 0; i < nodes.Count; i++)
            {
                ((ScreenNode)nodes[i].Render).ApplyActive();
            }
        }

        internal override void OnSurfacePositionChanged()
        {
            if (host != null)
            {
                ApplyHostPosition();
            }
        }

        internal override void Relayout()
        {
            if (!Built)
            {
                return;
            }

            // 节点显隐可能每帧翻转：按下标遍历，不经接口枚举器分配。
            visibleInDrawOrder.Clear();
            IReadOnlyList<DrawNode> drawOrder = Surface.DrawOrder;
            for (int i = 0; i < drawOrder.Count; i++)
            {
                if (drawOrder[i].CurrentVisible)
                {
                    visibleInDrawOrder.Add((ScreenNode)drawOrder[i].Render);
                }
            }

            // 带内均分：第 i 个节点占 [slot*(i+1), slot*(i+2))，最后一个也停在带的前沿之内，不碰下一个 Surface。
            int count = visibleInDrawOrder.Count;
            float slot = -bandDepth / (count + 1);
            for (int i = 0; i < count; i++)
            {
                visibleInDrawOrder[i].SetDepth(slot * (i + 1), slot);
            }
        }

        internal override void Dispose()
        {
            if (host != null)
            {
                UnityEngine.Object.Destroy(host);
            }

            host = null;
            meshes = null;
            visibleInDrawOrder.Clear();
        }

        /// <summary>
        /// 懒建 GUI Layer 上的宿主。调用方（节点重建）已经通过 <c>GameSessionRuntime.WhenReady</c> 保证此时 MTRX/字体已就绪。
        /// </summary>
        internal void EnsureReady()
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

            host = new GameObject("CradleLoader.Drawing.Screen." + Surface.DebugName)
            {
                layer = guiLayer,
            };
            UnityEngine.Object.DontDestroyOnLoad(host);

            // 宿主在第一次构建时才创建，之前设的 Position/深度只记在字段里，这里补上。
            ApplyHostPosition();
            meshes = host.AddComponent<MultiMeshRenderer>();
            meshes.BaseZ(0f);
            meshes.use_valotile = true;
            meshes.valotile_enabled = true;
        }

        /// <summary>
        /// 形状/图片的 Drawer 与 GameObject 是宿主上 <c>MultiMeshRenderer.Make</c> 建的，必须经 <c>DestroyOne</c> 归还：
        /// 它会销毁 GameObject、destruct 网格并移出 MMR 的数组；只 Destroy GameObject 会在数组里留下残留条目。
        /// </summary>
        internal void DestroyDrawer(MeshDrawer drawer, GameObject gob)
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

        void SetDepthBand(float back, float depth)
        {
            if (backZ == back && bandDepth == depth)
            {
                return;
            }

            backZ = back;
            bandDepth = depth;
            if (host != null)
            {
                ApplyHostPosition();
                Relayout();
            }
        }

        /// <summary>宿主没有父物体，localPosition 就是世界坐标：X/Y 取 Surface 锚点，Z 取 z 带的后沿。</summary>
        void ApplyHostPosition()
        {
            Vector3 units = DrawNodeGeometry.ToUnits(Surface.CurrentPosition);
            host.transform.localPosition = new Vector3(units.x, units.y, backZ);
        }
    }

    /// <summary>Screen 后端的节点：路径几何、每张图片各一个管线侧 MeshDrawer，文本各一个可见的 TextRenderer。</summary>
    internal sealed class ScreenNode : RenderNode
    {
        readonly ScreenDrawingBackend backend;

        MeshDrawer shapeDrawer;
        GameObject shapeGob;

        /// <summary>源几何里有没有东西；没有时形状对象保持隐藏。</summary>
        bool hasShapeContent;

        /// <summary>Relayout 分到的相对宿主的 z（节点那一段的后沿）与那一段的长度（负数，往前）。</summary>
        float depth;
        float depthSlot;

        internal ScreenNode(DrawNode owner, ScreenDrawingBackend backend)
            : base(owner)
        {
            this.backend = backend;
        }

        string ObjectName => $"CradleLoader.Drawing.Screen.{backend.DebugName}.Node{Owner.Sequence}";

        internal void SetDepth(float z, float slot)
        {
            if (depth == z && depthSlot == slot)
            {
                return;
            }

            depth = z;
            depthSlot = slot;
            ApplyDepth();
        }

        internal void ApplyActive()
        {
            bool visible = Owner.CurrentVisible && backend.SurfaceVisible;
            if (shapeGob != null)
            {
                shapeGob.SetActive(visible && hasShapeContent);
            }

            foreach (ScreenImageSlot image in Images)
            {
                image.Gob.SetActive(visible);
            }

            foreach (TextSlot text in Texts)
            {
                if (!text.Entry.IsDisposed)
                {
                    text.Entry.Host.SetActive(visible);
                }
            }
        }

        internal override void OnTransformChanged()
        {
            if (backend.Built)
            {
                ApplyVisualState();
            }
        }

        internal override void OnOpacityChanged()
        {
            if (backend.Built)
            {
                SubmitAll();
                ApplyTextOpacity();
            }
        }

        internal override void OnVisibleChanged()
        {
            if (backend.Built)
            {
                ApplyActive();
            }
        }

        protected override void BeforeRebuild()
        {
            backend.EnsureReady();
            if (shapeDrawer == null)
            {
                shapeDrawer = backend.Meshes.Make(MTRX.MtrMeshNormal);
                shapeGob = backend.Meshes.GetGob(shapeDrawer);
                shapeGob.name = ObjectName + ".Paths";
            }
        }

        protected override void AfterRebuild()
        {
            hasShapeContent = SourceShape.exist_content;
            SubmitAll();

            // 文字 alpha 只在重建之后和不透明度变化时设置，避免牵动文字网格。
            ApplyTextOpacity();
            ApplyVisualState();
        }

        protected override TextSlot NewTextSlot(int index) => new TextSlot
        {
            Entry = new TextMeshCacheEntry(backend.Host, backend.Host.layer, $"{ObjectName}.Text{index}", visible: true),
        };

        protected override ImageSlot NewImageSlot() => new ScreenImageSlot();

        protected override void OnImageSlotCreated(ImageSlot slot, int index)
        {
            var image = (ScreenImageSlot)slot;
            image.Drawer = backend.Meshes.Make(image.Material);
            image.Gob = backend.Meshes.GetGob(image.Drawer);
            image.Gob.name = $"{ObjectName}.Image{index}";
        }

        /// <summary>材质归共享表所有，不传 cloned：drawer 不会去销毁它。</summary>
        protected override void OnImageMaterialChanged(ImageSlot slot) => ((ScreenImageSlot)slot).Drawer.setMaterial(slot.Material);

        protected override void OnImageRebaked(ImageSlot slot) => Submit(((ScreenImageSlot)slot).Drawer, slot.SourceQuad, Owner.CurrentOpacity);

        protected override void DestroyShapeObjects()
        {
            backend.DestroyDrawer(shapeDrawer, shapeGob);
            shapeDrawer = null;
            shapeGob = null;
        }

        protected override void DestroyImageObjects(ImageSlot slot)
        {
            var image = (ScreenImageSlot)slot;
            backend.DestroyDrawer(image.Drawer, image.Gob);
            image.Drawer = null;
            image.Gob = null;
        }

        /// <summary>
        /// 节点那一段里第 <paramref name="part"/> 个对象的 z：0 是路径几何，随后是各图片，最后是各文本，越往后越靠前。
        /// </summary>
        float PartZ(int part) => depth + depthSlot * part / (1 + Images.Count + Texts.Count);

        /// <summary>只更新各 GameObject 的 Z（Relayout 改了顺序时用）；X/Y 与变换保持不动。</summary>
        void ApplyDepth()
        {
            int part = 0;
            if (shapeGob != null)
            {
                SetLocalZ(shapeGob.transform, PartZ(part));
            }

            foreach (ScreenImageSlot image in Images)
            {
                SetLocalZ(image.Gob.transform, PartZ(++part));
            }

            foreach (TextSlot text in Texts)
            {
                SetLocalZ(text.Entry.Host.transform, PartZ(++part));
            }
        }

        void ApplyVisualState()
        {
            ApplyActive();

            DrawTransform transform = Owner.CurrentTransform;
            Vector3 translation = DrawNodeGeometry.ToUnits(transform.Translation);
            Quaternion rotation = Quaternion.Euler(0f, 0f, transform.Rotation * Mathf.Rad2Deg);
            var scale = new Vector3(transform.ScaleX, transform.ScaleY, 1f);

            int part = 0;
            if (shapeGob != null)
            {
                Place(shapeGob.transform, new Vector3(translation.x, translation.y, PartZ(part)), rotation, scale);
            }

            foreach (ScreenImageSlot image in Images)
            {
                Place(image.Gob.transform, new Vector3(translation.x, translation.y, PartZ(++part)), rotation, scale);
            }

            // 文本的位置是节点本地坐标：经节点变换后作为 TextRenderer 自己的位置，旋转/缩放与节点相同。
            Matrix4x4 nodeMatrix = DrawNodeGeometry.ToMatrix(transform);
            foreach (TextSlot text in Texts)
            {
                Vector3 position = nodeMatrix.MultiplyPoint3x4(DrawNodeGeometry.ToUnits(text.Position));
                Place(text.Entry.Host.transform, new Vector3(position.x, position.y, PartZ(++part)), rotation, scale);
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
            target.Col = TintWhite(opacity);
            target.RotaTempMeshDrawer(0f, 0f, 1f, 1f, 0f, source, flip: false, get_color: true);
            target.updateForMeshRenderer();
        }

        void SubmitAll()
        {
            float opacity = Owner.CurrentOpacity;
            if (shapeDrawer != null && SourceShape != null)
            {
                Submit(shapeDrawer, SourceShape, opacity);
            }

            foreach (ScreenImageSlot image in Images)
            {
                Submit(image.Drawer, image.SourceQuad, opacity);
            }
        }

        void ApplyTextOpacity()
        {
            float opacity = Mathf.Clamp01(Owner.CurrentOpacity);
            foreach (TextSlot text in Texts)
            {
                text.Entry.Renderer.Alpha(opacity);
            }
        }

        static void SetLocalZ(Transform t, float z)
        {
            Vector3 p = t.localPosition;
            t.localPosition = new Vector3(p.x, p.y, z);
        }

        static void Place(Transform t, Vector3 position, Quaternion rotation, Vector3 scale)
        {
            t.localPosition = position;
            t.localRotation = rotation;
            t.localScale = scale;
        }
    }

    /// <summary>Screen 图片槽位：图片在管线侧的 MeshDrawer 与其 GameObject。</summary>
    internal sealed class ScreenImageSlot : ImageSlot
    {
        internal MeshDrawer Drawer;
        internal GameObject Gob;
    }
}
