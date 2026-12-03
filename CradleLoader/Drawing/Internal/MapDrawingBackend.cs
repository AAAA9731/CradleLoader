using System;
using System.Collections.Generic;
using m2d;
using UnityEngine;
using XX;

namespace CradleLoader.Drawing.Internal
{
    /// <summary>
    /// Map 后端：注册一个 <c>M2DrawBinder</c>（<see cref="DrawPlane"/> 决定 setEDC/setED/setEDT 哪一个），
    /// 每帧回调里只读锚点、检查相机范围、取当帧 Effect Mesh，并把节点已缓存的几何/图片/字形通过
    /// <c>RotaTempMeshDrawer</c> 复制过去，回调本身不做路径离散或三角化。
    /// 地图切换时自动在新地图上重新绑定同一批缓存好的节点，不重新跑构建回调。
    /// 单位：Surface 锚点是地图坐标；节点平移和几何是像素，平移按 <c>Map2d.rCLENB</c> 换算后叠加到锚点上。
    /// </summary>
    internal sealed class MapDrawingBackend : DrawingBackend
    {
        const float CullMarginX = 10f;
        const float CullMarginY = 8f;

        /// <summary>
        /// 文本缓存的容器，本身必须保持 active：它下面的 TextRenderer 子物体在 activeInHierarchy=false 期间不跑 Awake，
        /// 内部状态没初始化。真正的隐藏由每个 <see cref="TextMeshCacheEntry"/> 在首次 Redraw 后关掉自己完成。
        /// </summary>
        readonly GameObject textCacheHost;

        Map2d boundMap;
        M2DrawBinder binder;

        internal MapDrawingBackend(DrawingSurface surface)
            : base(surface)
        {
            textCacheHost = new GameObject("CradleLoader.Drawing.Map." + surface.DebugName + ".TextCache");
            UnityEngine.Object.DontDestroyOnLoad(textCacheHost);

            // 之后的切图由 DrawingSurfaceRegistry 在切换发生时通知；创建时先挂到当下的地图上。
            OnCurrentMapChanged(CradleLoader.API.GameBinding.CurrentMap);
        }

        internal bool BottomFlag => Surface.Plane == DrawPlane.WorldBehindActors;

        internal string DebugName => Surface.DebugName;

        internal GameObject TextCacheHost => textCacheHost;

        internal override int MapCallbackCount => binder != null ? 1 : 0;

        internal override RenderNode CreateNode(DrawNode owner) => new MapNode(owner, this);

        internal override void OnCurrentMapChanged(Map2d current)
        {
            if (Surface.IsDisposed || ReferenceEquals(current, boundMap))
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

        internal override void Dispose()
        {
            Unbind();
            boundMap = null;
            UnityEngine.Object.Destroy(textCacheHost);
        }

        void Bind()
        {
            binder = Surface.Plane switch
            {
                DrawPlane.WorldBehindActors => boundMap.setEDC(DebugName, DrawCallback),
                DrawPlane.WorldActors => boundMap.setED(DebugName, DrawCallback),
                DrawPlane.WorldForeground => boundMap.setEDT(DebugName, DrawCallback),
                _ => throw new NotSupportedException($"{Surface.Plane} is not a valid Map plane."),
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

        /// <summary>按 Surface 的绘制顺序逐个节点复制；隐藏节点留在顺序里，这里跳过。</summary>
        bool DrawCallback(EffectItem effect, M2DrawBinder callingBinder)
        {
            if (callingBinder != binder || boundMap == null || Surface.IsDisposed)
            {
                return false;
            }

            if (!Surface.CurrentVisible)
            {
                return true;
            }

            DrawPoint anchor = Surface.CurrentPosition;
            IReadOnlyList<DrawNode> drawOrder = Surface.DrawOrder;

            // 每帧都跑：按下标遍历，不经接口枚举器分配。
            for (int i = 0; i < drawOrder.Count; i++)
            {
                DrawNode node = drawOrder[i];
                if (!node.CurrentVisible)
                {
                    continue;
                }

                // 锚点是地图坐标（Y 向下），节点平移是像素（Y 向上）：按原版的 rCLENB 换算成地图坐标后叠加，
                // 平移整体落在 EffectItem 的位置上，相机裁剪也就跟着节点走；复制几何时不再平移。
                DrawPoint translation = node.CurrentTransform.Translation;
                effect.x = anchor.X + translation.X * boundMap.rCLENB;
                effect.y = anchor.Y - translation.Y * boundMap.rCLENB;
                if (!callingBinder.isinCamera(effect, CullMarginX, CullMarginY))
                {
                    continue;
                }

                ((MapNode)node.Render).Draw(effect);
            }

            return true;
        }
    }

    /// <summary>
    /// Map 后端的节点：源几何与图片四边形每帧复制进 Effect Mesh；文本是隐藏的字形缓存，同样复制。
    /// <c>EffectItem.GetMesh</c> 的标题预先拼好，绘制回调每帧路径不拼字符串。
    /// </summary>
    internal sealed class MapNode : RenderNode
    {
        readonly MapDrawingBackend backend;
        readonly string shapeTitle;

        internal MapNode(DrawNode owner, MapDrawingBackend backend)
            : base(owner)
        {
            this.backend = backend;
            shapeTitle = $"{backend.DebugName}.N{owner.Sequence}";
        }

        /// <summary>依次复制路径几何、图片、文本，与 Screen 节点内的上下层次一致。</summary>
        internal void Draw(EffectItem effect)
        {
            DrawTransform transform = Owner.CurrentTransform;
            float opacity = Owner.CurrentOpacity;
            bool bottom = backend.BottomFlag;

            if (SourceShape != null && SourceShape.exist_content)
            {
                MeshDrawer target = effect.GetMesh(shapeTitle, 0xFFFFFFFFu, BLEND.NORMAL, bottom_flag: bottom);
                target.Col = TintWhite(opacity);
                target.RotaTempMeshDrawer(
                    0f, 0f, transform.ScaleX, transform.ScaleY, transform.Rotation, SourceShape, flip: false, get_color: true);
            }

            foreach (MapImageSlot image in Images)
            {
                if (image.SourceQuad == null || !image.SourceQuad.exist_content)
                {
                    continue;
                }

                MeshDrawer target = effect.GetMesh(image.Title, image.Material, bottom_flag: bottom);
                target.Col = TintWhite(opacity);
                target.RotaTempMeshDrawer(
                    0f, 0f, transform.ScaleX, transform.ScaleY, transform.Rotation, image.SourceQuad, flip: false, get_color: true);
            }

            Matrix4x4 rotationScale = DrawNodeGeometry.ToRotationScaleMatrix(transform);
            foreach (MapTextSlot text in Texts)
            {
                MeshDrawer textMesh = text.Entry.Renderer.getMeshDrawer();
                if (textMesh == null || textMesh.getTriMax() == 0)
                {
                    continue;
                }

                MeshDrawer target = effect.GetMesh(text.Title, textMesh.getMaterial(), bottom_flag: bottom);
                target.Col = TintWhite(opacity);

                // 文本位置是节点本地像素：先经节点的旋转/缩放（平移已经在 EffectItem 上），
                // RotaTempMeshDrawer 的偏移参数是像素（内部再按 ppu 换算），矩阵算出来的是 Unity 单位，换回像素再传。
                Vector3 offset = rotationScale.MultiplyPoint3x4(DrawNodeGeometry.ToUnits(text.Position));
                target.RotaTempMeshDrawer(
                    offset.x * IN.ppu, offset.y * IN.ppu, transform.ScaleX, transform.ScaleY, transform.Rotation,
                    textMesh, flip: false, get_color: true);
            }
        }

        protected override TextSlot NewTextSlot(int index) => new MapTextSlot
        {
            Entry = new TextMeshCacheEntry(
                backend.TextCacheHost, backend.TextCacheHost.layer,
                $"CradleLoader.Drawing.Map.{backend.DebugName}.Node{Owner.Sequence}.Text{index}", visible: false),
            Title = $"{shapeTitle}.T{index}",
        };

        protected override ImageSlot NewImageSlot() => new MapImageSlot();

        protected override void OnImageSlotCreated(ImageSlot slot, int index) => ((MapImageSlot)slot).Title = $"{shapeTitle}.I{index}";
    }

    /// <summary>Map 文本槽位：<c>EffectItem.GetMesh</c> 标题。</summary>
    internal sealed class MapTextSlot : TextSlot
    {
        internal string Title;
    }

    /// <summary>Map 图片槽位：<c>EffectItem.GetMesh</c> 标题。</summary>
    internal sealed class MapImageSlot : ImageSlot
    {
        internal string Title;
    }
}
