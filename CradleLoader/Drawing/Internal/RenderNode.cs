using System.Collections.Generic;
using UnityEngine;
using XX;

namespace CradleLoader.Drawing.Internal
{
    /// <summary>
    /// A <see cref="DrawNode"/>'s content in the backend: source geometry baked from paths, one <see cref="TextSlot"/> per text run, one <see cref="ImageSlot"/> per image.
    /// This class handles rebuilding from the command stream, adding/removing slots and releasing; "how it gets drawn" is up to subclasses: <see cref="ScreenNode"/> submits to MeshDrawers on the GUI,
    /// <see cref="MapNode"/> copies every frame in the map's draw callback.
    /// </summary>
    /// <remarks>
    /// Coordinates, sizes and line widths in commands are always pixels, converted by MeshDrawer using ppu; the source geometry is a bare <see cref="MeshDrawer"/> (no GameObject, no material)
    /// that is never submitted to the render pipeline directly, so vertex counts stay complete; each backend copies it whole through <c>RotaTempMeshDrawer</c> when submitting.
    /// </remarks>
    internal abstract class RenderNode
    {
        protected RenderNode(DrawNode owner)
        {
            Owner = owner;
        }

        internal DrawNode Owner { get; }

        /// <summary>All paths are baked into this one source geometry; <c>null</c> until a build has been applied once.</summary>
        internal MeshDrawer SourceShape { get; private set; }

        internal List<TextSlot> Texts { get; } = new();

        internal List<ImageSlot> Images { get; } = new();

        internal static MeshDrawer CreateSourceBuffer() => new MeshDrawer { draw_gl_only = true };

        /// <summary>Tint used when copying source geometry into pipeline-side MeshDrawers: white with alpha from the node's opacity, multiplied with each vertex color.</summary>
        internal static Color32 TintWhite(float opacity) => new Color32(255, 255, 255, (byte)(Mathf.Clamp01(opacity) * 255f));

        /// <summary>
        /// Replays newly recorded commands, rebuilding source geometry, text and image slots (existing slots are reused in order of appearance, extras released).
        /// Subclasses reapply the node's current runtime state in <see cref="AfterRebuild"/>, so the display is continuous across the rebuild.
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

        /// <summary>Changes only the source rectangle (UV) of image <paramref name="index"/> without rerunning the build callback. Returns false if there is no such image (including not yet applied).</summary>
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

        /// <summary>Releases all content (when the node is removed or the Surface released). Never used afterwards.</summary>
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

        /// <summary>Adds to debug statistics. Pipeline-side MeshDrawers have their write counts cleared after submission, so only the never-submitted source geometry can be read.</summary>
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

        /// <summary>Before rebuild: prepares the host and shape pipeline objects needed only on the first rebuild.</summary>
        protected virtual void BeforeRebuild() { }

        /// <summary>After rebuild: submits the new geometry and reapplies the node's runtime state.</summary>
        protected virtual void AfterRebuild() { }

        /// <summary>Creates a new slot for text run <paramref name="index"/> (including its <see cref="TextMeshCacheEntry"/>).</summary>
        protected abstract TextSlot NewTextSlot(int index);

        /// <summary>Creates an empty image slot object; the base class then fills in source geometry and material and calls <see cref="OnImageSlotCreated"/>.</summary>
        protected abstract ImageSlot NewImageSlot();

        /// <summary>A new image slot has its source geometry and material; adds the backend's own parts.</summary>
        protected virtual void OnImageSlotCreated(ImageSlot slot, int index) { }

        /// <summary>The image changed texture and its material has been swapped.</summary>
        protected virtual void OnImageMaterialChanged(ImageSlot slot) { }

        /// <summary>The image's source geometry was rebaked on its own (<see cref="SetImageSource"/>).</summary>
        protected virtual void OnImageRebaked(ImageSlot slot) { }

        /// <summary>Tears down the shape's pipeline-side objects (source geometry is destroyed by the base class).</summary>
        protected virtual void DestroyShapeObjects() { }

        /// <summary>Tears down the image's pipeline-side objects (source geometry and material are returned by the base class).</summary>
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

    /// <summary>One text run in a node: a cached <c>TextRenderer</c> plus its position in the node (pixels).</summary>
    internal class TextSlot
    {
        internal TextMeshCacheEntry Entry;
        internal DrawPoint Position;
    }

    /// <summary>One image in a node: each image needs its own texture material, so it cannot be merged into the path source geometry.</summary>
    internal class ImageSlot
    {
        /// <summary>This image's own source geometry: one quad.</summary>
        internal MeshDrawer SourceQuad;

        /// <summary>Material shared by images of the same texture; see <see cref="SharedImageMaterials"/>.</summary>
        internal Material Material;
        internal Texture2D Texture;

        internal DrawRect Destination;
        internal DrawRect? SourceRect;
        internal uint TintArgb;

        /// <summary>
        /// Rebakes <see cref="SourceQuad"/> from the current destination rectangle, source rectangle and tint. The tint is baked into vertex colors;
        /// the node's runtime opacity is a separate layer, multiplied in again when each backend copies source geometry into the pipeline.
        /// </summary>
        internal void Bake()
        {
            SourceQuad.clear();
            SourceQuad.Col = C32.d2c(TintArgb);

            // The destination rectangle is in pixels and the vertex array in Unity units: convert first, PosUv is written as is.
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
