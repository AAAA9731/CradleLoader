using System;
using System.Collections.Generic;
using m2d;
using UnityEngine;
using XX;

namespace CradleLoader.Drawing.Internal
{
    /// <summary>
    /// Map backend: registers one <c>M2DrawBinder</c> (<see cref="DrawPlane"/> picks setEDC/setED/setEDT); the per-frame callback
    /// only reads the anchor, checks the camera range, gets this frame's Effect Mesh, and copies the nodes' cached geometry/images/glyphs over through
    /// <c>RotaTempMeshDrawer</c>; the callback itself never flattens or triangulates paths.
    /// On map change the same cached nodes are rebound on the new map automatically without rerunning build callbacks.
    /// Units: the Surface anchor is in map coordinates; node translation and geometry are pixels, and translation is converted by <c>Map2d.rCLENB</c> and added to the anchor.
    /// </summary>
    internal sealed class MapDrawingBackend : DrawingBackend
    {
        const float CullMarginX = 10f;
        const float CullMarginY = 8f;

        /// <summary>
        /// Container for text caches; must itself stay active: TextRenderer children under it do not run Awake while activeInHierarchy=false,
        /// leaving internal state uninitialized. Actual hiding is done by each <see cref="TextMeshCacheEntry"/> turning itself off after its first Redraw.
        /// </summary>
        readonly GameObject textCacheHost;

        Map2d boundMap;
        M2DrawBinder binder;

        internal MapDrawingBackend(DrawingSurface surface)
            : base(surface)
        {
            textCacheHost = new GameObject("CradleLoader.Drawing.Map." + surface.DebugName + ".TextCache");
            UnityEngine.Object.DontDestroyOnLoad(textCacheHost);

            // Later map changes are reported by DrawingSurfaceRegistry when they happen; on creation attach to the current map.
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

        /// <summary>Copies node by node in the Surface's draw order; hidden nodes stay in the order and are skipped here.</summary>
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

            // Runs every frame: iterate by index to avoid allocating an interface enumerator.
            for (int i = 0; i < drawOrder.Count; i++)
            {
                DrawNode node = drawOrder[i];
                if (!node.CurrentVisible)
                {
                    continue;
                }

                // The anchor is in map coordinates (Y down) and node translation in pixels (Y up): convert by the game's rCLENB to map coordinates and add,
                // so the whole translation lands on the EffectItem's position and camera culling follows the node; geometry is not translated again when copied.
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
    /// Map backend node: source geometry and image quads are copied into the Effect Mesh every frame; text is a hidden glyph cache, copied the same way.
    /// Titles for <c>EffectItem.GetMesh</c> are built ahead of time so the per-frame draw callback does not concatenate strings.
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

        /// <summary>Copies path geometry, images, then text, matching the layering inside Screen nodes.</summary>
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

                // Text position is in node-local pixels: apply the node's rotation/scale first (translation is already on the EffectItem);
                // RotaTempMeshDrawer's offset parameter is in pixels (converted by ppu internally), while the matrix yields Unity units, so convert back to pixels before passing.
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

    /// <summary>Map text slot: <c>EffectItem.GetMesh</c> title.</summary>
    internal sealed class MapTextSlot : TextSlot
    {
        internal string Title;
    }

    /// <summary>Map image slot: <c>EffectItem.GetMesh</c> title.</summary>
    internal sealed class MapImageSlot : ImageSlot
    {
        internal string Title;
    }
}
