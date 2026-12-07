using System;
using System.Collections.Generic;
using CradleLoader.Infra;
using UnityEngine;
using XX;

namespace CradleLoader.Drawing.Internal
{
    /// <summary>
    /// Screen backend: a <c>MultiMeshRenderer</c> host (Valotile on) on the GUI Layer, submitting directly to the game's render pipeline the way vanilla UI code does.
    /// Each node's path geometry and each image get their own pipeline-side <c>MeshDrawer</c> (own child GameObject; images of the same texture share one material,
    /// see <see cref="SharedImageMaterials"/>); text is a separate <c>TextRenderer</c> child.
    /// Surface position, node translation and text position are pixels, converted as in the game's <c>IN.PosP</c> (64 pixels = 1 Unity unit) before going into localPosition.
    /// </summary>
    /// <remarks>
    /// Depth: the vanilla GUI draws from large z to small z (smaller z is in front); order among equal z is undefined. Each Surface takes a z band
    /// (split evenly within the plane's z band by ScreenOrder in <see cref="DrawingSurfaceRegistry"/>, or pinned by <see cref="PinDepth"/>),
    /// with the host at the band's back edge; within the band each visible node gets a slice in draw order, split again into "paths, images, text", so no two objects share a z.
    /// </remarks>
    internal sealed class ScreenDrawingBackend : DrawingBackend
    {
        readonly List<ScreenNode> visibleInDrawOrder = new();

        GameObject host;
        MultiMeshRenderer meshes;

        /// <summary>Back edge of the z band (the host's z); the band extends <see cref="bandDepth"/> forward (smaller z).</summary>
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

        /// <summary>Assigned a z band within its plane by <see cref="DrawingSurfaceRegistry"/>; ignored when pinned.</summary>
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
        /// The host itself always stays active: if it were turned off too, MeshDrawer/TextRenderer children attached later would not run Awake because an ancestor is inactive,
        /// leaving internal state uninitialized. Actual hiding happens on each node's own GameObject (see <see cref="ScreenNode.ApplyActive"/>).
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

            // Node visibility may flip every frame: iterate by index to avoid allocating an interface enumerator.
            visibleInDrawOrder.Clear();
            IReadOnlyList<DrawNode> drawOrder = Surface.DrawOrder;
            for (int i = 0; i < drawOrder.Count; i++)
            {
                if (drawOrder[i].CurrentVisible)
                {
                    visibleInDrawOrder.Add((ScreenNode)drawOrder[i].Render);
                }
            }

            // Split the band evenly: node i takes [slot*(i+1), slot*(i+2)), and the last one still stops inside the band's front edge without touching the next Surface.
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
        /// Lazily creates the host on the GUI Layer. The caller (node rebuild) has already ensured through <c>GameSessionRuntime.WhenReady</c> that MTRX/fonts are ready.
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

            // The host is created only on the first build; Position/depth set before that were only stored in fields, so apply them here.
            ApplyHostPosition();
            meshes = host.AddComponent<MultiMeshRenderer>();
            meshes.BaseZ(0f);
            meshes.use_valotile = true;
            meshes.valotile_enabled = true;
        }

        /// <summary>
        /// Shape/image Drawers and GameObjects are created by <c>MultiMeshRenderer.Make</c> on the host and must be returned through <c>DestroyOne</c>:
        /// it destroys the GameObject, destructs the mesh and removes it from the MMR arrays; destroying only the GameObject leaves a stale entry in the arrays.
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

        /// <summary>The host has no parent, so localPosition is world position: X/Y from the Surface anchor, Z from the z band's back edge.</summary>
        void ApplyHostPosition()
        {
            Vector3 units = DrawNodeGeometry.ToUnits(Surface.CurrentPosition);
            host.transform.localPosition = new Vector3(units.x, units.y, backZ);
        }
    }

    /// <summary>Screen backend node: one pipeline-side MeshDrawer for path geometry and one per image, and one visible TextRenderer per text run.</summary>
    internal sealed class ScreenNode : RenderNode
    {
        readonly ScreenDrawingBackend backend;

        MeshDrawer shapeDrawer;
        GameObject shapeGob;

        /// <summary>Whether the source geometry has anything; if not, the shape object stays hidden.</summary>
        bool hasShapeContent;

        /// <summary>z relative to the host assigned by Relayout (back edge of the node's slice) and the slice's length (negative, forward).</summary>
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

            // Text alpha is set only after a rebuild and when opacity changes, to avoid touching the text mesh.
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

        /// <summary>The material belongs to the shared table, so cloned is not passed: the drawer will not destroy it.</summary>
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
        /// z of object <paramref name="part"/> within the node's slice: 0 is path geometry, then each image, then each text run; later ones are further in front.
        /// </summary>
        float PartZ(int part) => depth + depthSlot * part / (1 + Images.Count + Texts.Count);

        /// <summary>Updates only each GameObject's Z (used when Relayout changed order); X/Y and transforms stay unchanged.</summary>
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

            // Text position is in node-local coordinates: after the node transform it becomes the TextRenderer's own position, with the same rotation/scale as the node.
            Matrix4x4 nodeMatrix = DrawNodeGeometry.ToMatrix(transform);
            foreach (TextSlot text in Texts)
            {
                Vector3 position = nodeMatrix.MultiplyPoint3x4(DrawNodeGeometry.ToUnits(text.Position));
                Place(text.Entry.Host.transform, new Vector3(position.x, position.y, PartZ(++part)), rotation, scale);
            }
        }

        /// <summary>
        /// Submits once to the game's render pipeline, the same way vanilla UI code does: clear → draw → <c>updateForMeshRenderer()</c>.
        /// Submission records the draw count on <c>ValotileRenderer</c>, which then draws straight from the MeshDrawer arrays every frame, and clears the write counts,
        /// so vertex counts or colors cannot be read from pipeline-side MeshDrawers after submission; read the source geometry instead. Node opacity is multiplied with vertex colors through <c>Col</c>.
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

    /// <summary>Screen image slot: the image's pipeline-side MeshDrawer and its GameObject.</summary>
    internal sealed class ScreenImageSlot : ImageSlot
    {
        internal MeshDrawer Drawer;
        internal GameObject Gob;
    }
}
