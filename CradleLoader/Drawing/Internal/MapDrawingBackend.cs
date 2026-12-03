using System;
using System.Collections.Generic;
using m2d;
using UnityEngine;
using XX;

namespace CradleLoader.Drawing.Internal
{
    /// <summary>
    /// Map 后端：注册一个 <c>M2DrawBinder</c>（<see cref="DrawPlane"/> 决定 setEDC/setED/setEDT 哪一个），
    /// 每帧回调里只读锚点、检查相机范围、取当帧 Effect Mesh，并把节点已缓存的几何/字形/图片通过
    /// <c>RotaTempMeshDrawer</c> 复制过去，回调本身不做路径离散或三角化。
    /// 地图切换时自动在新地图上重新绑定同一批缓存好的节点，不重新跑构建回调。
    /// 单位：Surface 锚点是地图坐标；节点平移和几何是像素，平移按 <c>Map2d.rCLENB</c> 换算后叠加到锚点上。
    /// </summary>
    internal sealed class MapDrawingBackend : DrawingBackend
    {
        const float CullMarginX = 10f;
        const float CullMarginY = 8f;

        readonly DrawPlane plane;
        readonly List<int> drawOrder = new();

        /// <summary>
        /// 文本缓存的容器，本身必须保持 active：它下面的 TextRenderer 子物体在 activeInHierarchy=false 期间不跑 Awake，
        /// 内部状态没初始化。真正的隐藏由每个 <see cref="TextMeshCacheEntry"/> 在首次 Redraw 后关掉自己完成。
        /// </summary>
        readonly GameObject textCacheHost;

        Map2d boundMap;
        M2DrawBinder binder;

        internal MapDrawingBackend(DrawPlane plane, string debugName)
            : base(debugName)
        {
            this.plane = plane;
            textCacheHost = new GameObject("CradleLoader.Drawing.Map." + debugName + ".TextCache");
            UnityEngine.Object.DontDestroyOnLoad(textCacheHost);

            // 之后的切图由 DrawingRuntime 在切换发生时通知；创建时先挂到当下的地图上。
            OnCurrentMapChanged(CradleLoader.API.GameBinding.CurrentMap);
        }

        bool BottomFlag => plane == DrawPlane.WorldBehindActors;

        /// <summary>不在这里过滤可见性：绘制回调每帧自己读 <c>Visible</c>，隐藏节点也要留在序列里。</summary>
        internal override void Relayout() => DrawBatchBuilder.Order(NodeIds, orderOf, visibleOf: null, drawOrder);

        internal override void OnCurrentMapChanged(Map2d current)
        {
            if (disposed || ReferenceEquals(current, boundMap))
            {
                return;
            }

            Unbind();
            boundMap = current;
            if (boundMap != null)
            {
                Bind();
            }
        }

        protected override int MapCallbackCount => binder != null ? 1 : 0;

        protected override void BeforeRebuild(DrawingNode node)
        {
            node.ShapeTitle ??= $"{debugName}.N{node.Id}";
        }

        protected override TextSlot NewTextSlot(DrawingNode node, int index)
        {
            return new TextSlot
            {
                Entry = new TextMeshCacheEntry(
                    textCacheHost, textCacheHost.layer, $"CradleLoader.Drawing.Map.{debugName}.Node{node.Id}.Text{index}", visible: false),
                Title = $"{debugName}.N{node.Id}.T{index}",
            };
        }

        protected override void OnImageSlotCreated(DrawingNode node, ImageSlot slot, int index)
        {
            slot.Title = $"{debugName}.N{node.Id}.I{index}";
        }

        protected override void OnDisposing() => Unbind();

        protected override void OnDisposed()
        {
            drawOrder.Clear();
            UnityEngine.Object.Destroy(textCacheHost);
        }

        void Bind()
        {
            binder = plane switch
            {
                DrawPlane.WorldBehindActors => boundMap.setEDC(debugName, DrawCallback),
                DrawPlane.WorldActors => boundMap.setED(debugName, DrawCallback),
                DrawPlane.WorldForeground => boundMap.setEDT(debugName, DrawCallback),
                _ => throw new NotSupportedException($"{plane} is not a valid Map plane."),
            };
        }

        void Unbind()
        {
            if (binder == null)
            {
                return;
            }

            boundMap?.remED(binder);
            binder = null;
        }

        bool DrawCallback(EffectItem effect, M2DrawBinder callingBinder)
        {
            if (callingBinder != binder || boundMap == null)
            {
                return false;
            }

            if (!surfaceVisible)
            {
                return true;
            }

            for (int i = 0; i < drawOrder.Count; i++)
            {
                if (!TryGetNode(drawOrder[i], out DrawingNode node) || !node.Visible)
                {
                    continue;
                }

                // 锚点是地图坐标（Y 向下），节点平移是像素（Y 向上）：按原版的 rCLENB 换算成地图坐标后叠加，
                // 平移整体落在 EffectItem 的位置上，相机裁剪也就跟着节点走；复制几何时不再平移。
                DrawPoint translation = node.Transform.Translation;
                effect.x = surfacePosition.X + translation.X * boundMap.rCLENB;
                effect.y = surfacePosition.Y - translation.Y * boundMap.rCLENB;
                if (!callingBinder.isinCamera(effect, CullMarginX, CullMarginY))
                {
                    continue;
                }

                DrawShape(effect, node);
                DrawTexts(effect, node);
                DrawImages(effect, node);
            }

            return true;
        }

        void DrawShape(EffectItem effect, DrawingNode node)
        {
            if (node.SourceShape == null || !node.SourceShape.exist_content)
            {
                return;
            }

            MeshDrawer target = effect.GetMesh(node.ShapeTitle, 0xFFFFFFFFu, BLEND.NORMAL, bottom_flag: BottomFlag);
            target.Col = GeometryCache.TintWhite(node.Opacity);
            target.RotaTempMeshDrawer(
                0f, 0f, node.Transform.ScaleX, node.Transform.ScaleY, node.Transform.Rotation,
                node.SourceShape, flip: false, get_color: true);
        }

        void DrawTexts(EffectItem effect, DrawingNode node)
        {
            Matrix4x4 nodeMatrix = DrawNodeGeometry.ToRotationScaleMatrix(node.Transform);
            for (int i = 0; i < node.Texts.Count; i++)
            {
                TextSlot text = node.Texts[i];
                MeshDrawer textMesh = text.Entry.Renderer.getMeshDrawer();
                if (textMesh == null || textMesh.getTriMax() == 0)
                {
                    continue;
                }

                MeshDrawer target = effect.GetMesh(text.Title, textMesh.getMaterial(), bottom_flag: BottomFlag);
                target.Col = GeometryCache.TintWhite(node.Opacity * text.BakedOpacity);
                Matrix4x4 full = nodeMatrix * text.LocalMatrix;
                Vector3 localPoint = full.MultiplyPoint3x4(DrawNodeGeometry.ToUnits(text.LocalPosition));
                Vector3 scale = full.lossyScale;
                float rotationRadians = full.rotation.eulerAngles.z * Mathf.Deg2Rad;

                // RotaTempMeshDrawer 的偏移参数是像素（内部再按 ppu 换算），矩阵算出来的是 Unity 单位，换回像素再传。
                target.RotaTempMeshDrawer(
                    localPoint.x * IN.ppu, localPoint.y * IN.ppu, scale.x, scale.y, rotationRadians, textMesh, flip: false, get_color: true);
            }
        }

        void DrawImages(EffectItem effect, DrawingNode node)
        {
            for (int i = 0; i < node.Images.Count; i++)
            {
                ImageSlot image = node.Images[i];
                if (image.SourceQuad == null || !image.SourceQuad.exist_content)
                {
                    continue;
                }

                MeshDrawer target = effect.GetMesh(image.Title, image.Material, bottom_flag: BottomFlag);
                target.Col = GeometryCache.TintWhite(node.Opacity);
                target.RotaTempMeshDrawer(
                    0f, 0f, node.Transform.ScaleX, node.Transform.ScaleY, node.Transform.Rotation,
                    image.SourceQuad, flip: false, get_color: true);
            }
        }
    }
}
