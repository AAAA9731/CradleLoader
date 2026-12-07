using System;
using System.Collections.Generic;
using System.Reflection;
using CradleLoader.Res;
using nel;
using PixelLiner;
using UnityEngine;
using XX;

namespace CradleLoader.Addons.Adapters
{
    /// <summary>
    /// Draws images into the game's atlases as icons of custom items, skill books and plugins, or as large images in the skill menu; large magic icons (reel, magic description) and small ones (menu, casting HUD) go through here too.
    /// <para>
    /// Vanilla drawing swaps only UVs, not materials (<c>MeshDrawer.RotaPF</c> uses the atlas material bound to the mesh), and many places pass only an index (<c>MTR.AItemIcon[n]</c>),
    /// so new images must be in the same atlas as the originals. Each atlas has a large empty band at the bottom: <c>_icons</c> (1024×2048, roughly the top 1330 rows used, for item and plugin icons),
    /// <c>_icons_l</c> (2048×4096, roughly the top 2430 rows, for large skill images). Images are packed in rows in the empty space, and a <see cref="PxlImage"/>/<see cref="PxlFrame"/> points at them.
    /// Item icons are appended to <c>MTR.AItemIcon</c> to get a new index, plugin icons to <c>ENHA.SqImgIcon</c>, and large skill images to <c>SkillManager.PPose</c> by desc_key.
    /// </para>
    /// The same source image and size is placed only once; when it does not fit or the atlas format is unknown, it fails and the caller uses the default image.
    /// </summary>
    internal static class AliceIconAtlas
    {
        private const int Padding = 2;

        /// <summary>Item icons are single-color silhouettes; when one stands in for a large skill image it is tinted with this color.</summary>
        private static readonly Color32 Ink = new Color32(0x5A, 0x53, 0x4A, 0xFF);

        private static readonly Dictionary<string, int> itemIcons = new Dictionary<string, int>(StringComparer.Ordinal);
        private static readonly Dictionary<string, PxlFrame> enhancerFrames = new Dictionary<string, PxlFrame>(StringComparer.Ordinal);
        private static readonly Dictionary<string, PxlFrame> skillPictures = new Dictionary<string, PxlFrame>(StringComparer.Ordinal);
        private static readonly Dictionary<string, int> magicIconsLarge = new Dictionary<string, int>(StringComparer.Ordinal);
        private static readonly Dictionary<string, PxlFrame> magicIconsSmall = new Dictionary<string, PxlFrame>(StringComparer.Ordinal);
        private static readonly Dictionary<string, PxlImage> placed = new Dictionary<string, PxlImage>(StringComparer.Ordinal);
        private static readonly Dictionary<PxlsImgAtlas, AtlasSpace> spaces = new Dictionary<PxlsImgAtlas, AtlasSpace>();
        private static readonly HashSet<PxlsImgAtlas> unusable = new HashSet<PxlsImgAtlas>();

        /// <summary>Warns only once per owner when the source image is not loaded (every installation reaches here).</summary>
        private static readonly HashSet<string> warned = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>The empty band of an atlas and the packing progress.</summary>
        private sealed class AtlasSpace
        {
            internal Texture2D Texture;
            internal int FreeTop;
            internal int CursorX = Padding;
            internal int CursorY = Padding;
            internal int RowHeight;
        }

        /// <summary>A piece of source image: the whole texture or a part of it (normalized UV), optionally tinted.</summary>
        private readonly struct Source
        {
            internal Source(Texture texture, Rect uv, int width, int height, Color32? tint)
            {
                Texture = texture;
                Uv = uv;
                Width = width;
                Height = height;
                Tint = tint;
            }

            internal Texture Texture { get; }

            internal Rect Uv { get; }

            internal int Width { get; }

            internal int Height { get; }

            internal Color32? Tint { get; }

            internal string Key => Texture.GetInstanceID() + ":" + Uv + ":" + (Tint?.ToString() ?? "");
        }

        /// <summary>Image size rules: <see cref="FitSize"/>, <see cref="PictureSize"/> and <see cref="IconSize"/>.</summary>
        private enum Sizing
        {
            Fit,
            Picture,
            Icon
        }

        /// <summary>Icon of an item (skill books included); returns the index in <c>MTR.AItemIcon</c>. Placed only once per <paramref name="owner"/>; later calls return the cached index.</summary>
        internal static bool TryItemIcon(string owner, Func<MImage> image, out int index)
        {
            index = -1;
            if (image == null)
            {
                return false;
            }

            if (itemIcons.TryGetValue(owner, out index))
            {
                return true;
            }

            PxlSequence sequence = MTR.AItemIcon;
            Source? source = FromImage(owner, image);
            PxlImage placedImage = sequence == null || source == null ? null : Place(owner, source.Value, sequence, Sizing.Fit);
            if (placedImage == null)
            {
                return false;
            }

            index = sequence.Length;
            PxlFrame frame = Append(sequence, placedImage, string.Empty);
            // The game's <img mesh="itemrow_category.N"> and tooltips look up the image by this name.
            MTRX.assignPxlImages("itemrow_category." + index, frame);
            itemIcons[owner] = index;
            return true;
        }

        /// <summary>Plugin icon: returns the frame appended to <c>ENHA.SqImgIcon</c>.</summary>
        internal static PxlFrame EnhancerFrame(string owner, Func<MImage> image)
        {
            if (image == null)
            {
                return null;
            }

            if (enhancerFrames.TryGetValue(owner, out PxlFrame frame))
            {
                return frame;
            }

            PxlSequence sequence = ENHA.SqImgIcon;
            Source? source = FromImage(owner, image);
            PxlImage placedImage = sequence == null || source == null ? null : Place(owner, source.Value, sequence, Sizing.Fit);
            if (placedImage == null)
            {
                return null;
            }

            frame = Append(sequence, placedImage, "cradleloader_" + owner);
            enhancerFrames[owner] = frame;
            return frame;
        }

        /// <summary>
        /// Large image in the skill menu; the frame name is the skill's desc_key (<c>PrSkill.getPF</c> looks it up by that). Uses the Res image if there is one, otherwise the skill book's item icon
        /// scaled up to about half the vanilla large image (by an integer factor so pixel art stays sharp). Without this frame the skill menu's <c>FillImageBlock</c> draws the whole <c>_icons_l</c>, so every custom skill needs one.
        /// </summary>
        internal static PxlFrame SkillPicture(string owner, string frameName, Func<MImage> image, int itemIcon)
        {
            if (skillPictures.TryGetValue(owner, out PxlFrame frame))
            {
                return frame;
            }

            PxlSequence sequence = SkillManager.PPose?.getSequence(0);
            if (sequence == null)
            {
                return null;
            }

            Source? source = image != null ? FromImage(owner, image) : null;
            // An image is configured but not loaded: use the skill book icon for now, do not cache the frame, and switch to the real image once it loads.
            bool cache = image == null || source != null;
            if (source == null)
            {
                PxlImage icon = MTR.AItemIcon?.getFrame(itemIcon)?.getLayer(0)?.Img;
                Texture texture = icon?.get_I();
                if (texture == null)
                {
                    return null;
                }

                source = new Source(texture, icon.RectIUv, icon.width, icon.height, Ink);
            }

            PxlImage placedImage = Place(owner, source.Value, sequence, Sizing.Picture);
            if (placedImage == null)
            {
                return null;
            }

            PxlFrame existing = sequence.getFrameByName(frameName);
            if (existing != null)
            {
                // A frame with the same name may have been built from the skill book icon: when the image changes, swap in the new one instead of appending another frame.
                PxlLayer[] layers = existing.ALay;
                if (layers != null && layers.Length > 0 && layers[0].Img != placedImage)
                {
                    layers[0].Img = placedImage;
                }

                frame = existing;
            }
            else
            {
                frame = Append(sequence, placedImage, frameName);
            }

            if (cache)
            {
                skillPictures[owner] = frame;
            }

            return frame;
        }

        /// <summary>Large magic icon; returns the new frame's index in <c>MTR.AMagicIconL</c> (that is, <c>icon_index</c>). Placed only once per <paramref name="owner"/>. Returns -1 without caching if the image is not loaded or the atlas is full; the next call retries.</summary>
        internal static int MagicIconLarge(string owner, Func<MImage> image)
        {
            if (image == null)
            {
                return -1;
            }

            if (magicIconsLarge.TryGetValue(owner, out int index))
            {
                return index;
            }

            PxlSequence sequence = MTR.AMagicIconL;
            Source? source = FromImage(owner, image);
            PxlImage placedImage = sequence == null || source == null ? null : Place(owner, source.Value, sequence, Sizing.Icon);
            if (placedImage == null)
            {
                return -1;
            }

            index = sequence.countFrames();
            Append(sequence, placedImage, "cradleloader_" + owner);
            magicIconsLarge[owner] = index;
            return index;
        }

        /// <summary>Small magic icon; returns the frame appended to <c>MTR.AMagicIconS</c> (used by menu rows and the casting HUD, the <c>MKind.PFSmallIcon</c>). Placed only once per <paramref name="owner"/>. Returns null without caching if the image is not loaded or the atlas is full.</summary>
        internal static PxlFrame MagicIconSmall(string owner, Func<MImage> image)
        {
            if (image == null)
            {
                return null;
            }

            if (magicIconsSmall.TryGetValue(owner, out PxlFrame frame))
            {
                return frame;
            }

            PxlSequence sequence = MTR.AMagicIconS;
            Source? source = FromImage(owner, image);
            PxlImage placedImage = sequence == null || source == null ? null : Place(owner, source.Value, sequence, Sizing.Icon);
            if (placedImage == null)
            {
                return null;
            }

            frame = Append(sequence, placedImage, "cradleloader_" + owner);
            magicIconsSmall[owner] = frame;
            return frame;
        }

        /// <summary>For tests and diagnostics: the part of the atlas holding custom images (Unity texture coordinates, origin at bottom left).</summary>
        internal static bool TryGetPlacement(PxlImage image, out Texture2D texture, out RectInt rect)
        {
            texture = null;
            rect = default;
            if (image?.AtlasI == null || !spaces.TryGetValue(image.AtlasI, out AtlasSpace space))
            {
                return false;
            }

            texture = space.Texture;
            Rect uv = image.RectIUv;
            rect = new RectInt(Mathf.RoundToInt(uv.x * texture.width), Mathf.RoundToInt(uv.y * texture.height), image.width, image.height);
            return true;
        }

        private static Source? FromImage(string owner, Func<MImage> image)
        {
            Texture texture;
            try
            {
                texture = image()?.Tx;
            }
            catch (Exception ex)
            {
                AddonDiagnostics.Report(ex, "reading the icon image of " + owner);
                return null;
            }

            // A placeholder texture (the magenta square OwnerScope gives when not found or decoding fails) counts as not loaded; otherwise it would be packed into the atlas as an icon.
            if (texture == null || texture.name == OwnerScope.PlaceholderName)
            {
                if (warned.Add(owner))
                {
                    Plugin.Logger.LogWarning("[CradleLoader.Addons] The icon image of " + owner + " isn't loaded (is the file in Res?); using the default icon.");
                }

                return null;
            }

            return new Source(texture, new Rect(0f, 0f, 1f, 1f), texture.width, texture.height, null);
        }

        private static PxlImage Place(string owner, Source source, PxlSequence sizeReference, Sizing sizing)
        {
            PxlsImgAtlas atlas = sizeReference.getFrame(0)?.getLayer(0)?.Img?.AtlasI;
            AtlasSpace space = atlas == null ? null : SpaceOf(atlas);
            if (space == null)
            {
                return null;
            }

            (int width, int height) = sizing switch
            {
                Sizing.Picture => PictureSize(source.Width, source.Height, sizeReference),
                Sizing.Icon => IconSize(source.Width, source.Height, sizeReference),
                _ => FitSize(source.Width, source.Height, sizeReference),
            };
            string key = source.Key + ":" + width + "x" + height + "@" + atlas.GetHashCode();
            if (placed.TryGetValue(key, out PxlImage existing))
            {
                return existing;
            }

            // Allocate has already advanced the cursor; restore it if the copy fails, or that space is lost.
            int savedX = space.CursorX;
            int savedY = space.CursorY;
            int savedRow = space.RowHeight;
            if (!Allocate(space, width, height, out int x, out int y))
            {
                // Allocate may have moved to a new row before failing; restore it like a failed copy, or the rest of the previous row is wasted.
                space.CursorX = savedX;
                space.CursorY = savedY;
                space.RowHeight = savedRow;
                Plugin.Logger.LogWarning("[CradleLoader.Addons] No room left in the atlas for the picture of " + owner + "; using the default.");
                return null;
            }

            try
            {
                Texture2D pixels = Render(source, width, height, space.Texture.format);
                try
                {
                    Write(space.Texture, pixels, x, y);
                }
                finally
                {
                    UnityEngine.Object.Destroy(pixels);
                }
            }
            catch (Exception ex)
            {
                space.CursorX = savedX;
                space.CursorY = savedY;
                space.RowHeight = savedRow;
                AddonDiagnostics.Report(ex, "copying the picture of " + owner + " into an atlas");
                return null;
            }

            var result = new PxlImage(atlas.pChar, default(PxlImage.PxlImageId));
            // Rectangles use Unity texture coordinates (origin at bottom left).
            result.set_I(atlas, new Rect(x, y, width, height));
            atlas.pChar.assignImage(result);
            placed[key] = result;
            return result;
        }

        /// <summary>Computes the unused band at the bottom of an atlas. Returns null if the texture is not loaded yet and retries next time; atlases with an unknown format or layout, or that error, go into unusable and are skipped afterwards.</summary>
        private static AtlasSpace SpaceOf(PxlsImgAtlas atlas)
        {
            if (spaces.TryGetValue(atlas, out AtlasSpace space))
            {
                return space;
            }

            if (unusable.Contains(atlas))
            {
                return null;
            }

            try
            {
                var texture = atlas.getImage() as Texture2D;
                if (texture == null)
                {
                    // Texture not loaded yet: try again next time.
                    return null;
                }

                if (atlas.input_width != texture.width || atlas.input_height != texture.height || IsUnsupportedFormat(texture.format))
                {
                    unusable.Add(atlas);
                    Plugin.Logger.LogWarning("[CradleLoader.Addons] Atlas " + atlas.pChar?.title + " is " + texture.width + "x" + texture.height + " " + texture.format
                        + " (laid out for " + atlas.input_width + "x" + atlas.input_height + "); custom pictures aren't supported with it.");
                    return null;
                }

                if (!(typeof(PxlsImgAtlas).GetField("Apos", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)?.GetValue(atlas) is PxlsImgAtlasUv[] entries))
                {
                    unusable.Add(atlas);
                    Plugin.Logger.LogWarning("[CradleLoader.Addons] Couldn't read the layout of atlas " + atlas.pChar?.title + "; custom pictures are off for it.");
                    return null;
                }

                int usedRows = 0;
                foreach (PxlsImgAtlasUv entry in entries)
                {
                    usedRows = Math.Max(usedRows, entry.y + entry.height);
                }

                // Atlas records count y from the top, Unity textures from the bottom; the empty band runs from the texture bottom to height - usedRows - Padding.
                space = new AtlasSpace { Texture = texture, FreeTop = texture.height - usedRows - Padding };
                spaces[atlas] = space;
                Plugin.Logger.LogInfo("[CradleLoader.Addons] Atlas " + atlas.pChar?.title + " " + texture.width + "x" + texture.height + " " + texture.format
                    + (texture.isReadable ? " (readable)" : string.Empty) + ", " + Math.Max(0, space.FreeTop) + " free rows for custom pictures.");
                return space;
            }
            catch (Exception ex)
            {
                unusable.Add(atlas);
                AddonDiagnostics.Report(ex, "preparing an atlas for custom pictures");
                return null;
            }
        }

        private static bool IsUnsupportedFormat(TextureFormat format) =>
            format != TextureFormat.ARGB32 && format != TextureFormat.RGBA32;

        /// <summary>Packs left to right in rows; starts a new row when one is full, and fails when there is no room above.</summary>
        private static bool Allocate(AtlasSpace space, int width, int height, out int x, out int y)
        {
            if (space.CursorX + width + Padding > space.Texture.width)
            {
                space.CursorX = Padding;
                space.CursorY += space.RowHeight + Padding;
                space.RowHeight = 0;
            }

            x = space.CursorX;
            y = space.CursorY;
            if (width + Padding * 2 > space.Texture.width || y + height > space.FreeTop)
            {
                return false;
            }

            space.CursorX += width + Padding;
            space.RowHeight = Math.Max(space.RowHeight, height);
            return true;
        }

        private static (int MaxWidth, int MaxHeight) LargestIn(PxlSequence reference)
        {
            int maxWidth = 0, maxHeight = 0;
            int frames = reference.countFrames();
            for (int i = 0; i < frames; i++)
            {
                PxlImage img = reference.getFrame(i)?.getLayer(0)?.Img;
                if (img != null)
                {
                    maxWidth = Math.Max(maxWidth, img.width);
                    maxHeight = Math.Max(maxHeight, img.height);
                }
            }

            return (maxWidth, maxHeight);
        }

        /// <summary>
        /// Icon: no larger than the largest vanilla image in the same sequence, keeping the aspect ratio; only shrinks, never enlarges.
        /// Vanilla item icons are drawn 1:1 in a 30 px cell, and an unshrunk large image would cover the whole row.
        /// </summary>
        private static (int Width, int Height) FitSize(int width, int height, PxlSequence reference)
        {
            (int maxWidth, int maxHeight) = LargestIn(reference);
            if (maxWidth <= 0 || maxHeight <= 0 || (width <= maxWidth && height <= maxHeight))
            {
                return (Math.Max(1, width), Math.Max(1, height));
            }

            float scale = Math.Min((float)maxWidth / width, (float)maxHeight / height);
            return (Math.Max(1, Mathf.RoundToInt(width * scale)), Math.Max(1, Mathf.RoundToInt(height * scale)));
        }

        /// <summary>Large skill image: small images are scaled up by an integer factor to about half the vanilla large image; large images shrink as in <see cref="FitSize"/>.</summary>
        private static (int Width, int Height) PictureSize(int width, int height, PxlSequence reference)
        {
            (int maxWidth, int maxHeight) = LargestIn(reference);
            if (maxWidth <= 0 || maxHeight <= 0 || width > maxWidth / 2 || height > maxHeight / 2)
            {
                return FitSize(width, height, reference);
            }

            int factor = Math.Max(1, Math.Min(maxWidth / 2 / Math.Max(1, width), maxHeight / 2 / Math.Max(1, height)));
            return (width * factor, height * factor);
        }

        /// <summary>Icon: pixel images are scaled up by an integer factor to fill the vanilla icon size.</summary>
        private static (int Width, int Height) IconSize(int width, int height, PxlSequence reference)
        {
            (int maxWidth, int maxHeight) = LargestIn(reference);
            if (maxWidth <= 0 || maxHeight <= 0 || width <= 0 || height <= 0 || width > maxWidth || height > maxHeight)
            {
                return FitSize(width, height, reference);
            }

            int factor = Math.Max(1, Math.Min(maxWidth / width, maxHeight / height));
            return (width * factor, height * factor);
        }

        /// <summary>Reads back through a RenderTexture (source textures are usually not readable); scaling uses point sampling to keep pixel art's hard edges; tints when needed.</summary>
        private static Texture2D Render(Source source, int width, int height, TextureFormat format)
        {
            FilterMode filter = source.Texture.filterMode;
            RenderTexture previous = RenderTexture.active;
            RenderTexture target = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            try
            {
                source.Texture.filterMode = FilterMode.Point;
                Graphics.Blit(source.Texture, target, source.Uv.size, source.Uv.position);
                RenderTexture.active = target;
                var result = new Texture2D(width, height, format, false, false);
                result.ReadPixels(new Rect(0, 0, width, height), 0, 0, false);
                if (source.Tint is Color32 tint)
                {
                    Color32[] pixels = result.GetPixels32();
                    for (int i = 0; i < pixels.Length; i++)
                    {
                        pixels[i] = new Color32(
                            (byte)(pixels[i].r * tint.r / 255),
                            (byte)(pixels[i].g * tint.g / 255),
                            (byte)(pixels[i].b * tint.b / 255),
                            (byte)(pixels[i].a * tint.a / 255));
                    }

                    result.SetPixels32(pixels);
                }

                result.Apply(false, false);
                return result;
            }
            finally
            {
                source.Texture.filterMode = filter;
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
            }
        }

        /// <summary>When the atlas is readable, the copy in memory changes too (so a later Apply does not wipe it); otherwise copies directly in GPU memory.</summary>
        private static void Write(Texture2D atlas, Texture2D pixels, int x, int y)
        {
            if (atlas.isReadable)
            {
                atlas.SetPixels32(x, y, pixels.width, pixels.height, pixels.GetPixels32());
                atlas.Apply(false, false);
            }
            else
            {
                Graphics.CopyTexture(pixels, 0, 0, 0, 0, pixels.width, pixels.height, atlas, 0, 0, x, y);
            }
        }

        private static PxlFrame Append(PxlSequence sequence, PxlImage image, string name)
        {
            var frame = new PxlFrame(sequence) { name = name };
            var layer = new PxlLayer(frame) { name = "cradleloader", alpha = 100f };
            layer.Img = image;
            // When reading frames the game shifts layers with odd side lengths by half a pixel to align them to the pixel grid.
            if (image.width % 2 == 1)
            {
                layer.x += 0.5f;
            }

            if (image.height % 2 == 1)
            {
                layer.y += 0.5f;
            }

            frame.ALay = new[] { layer };
            int count = sequence.countFrames();
            var frames = new PxlFrame[count + 1];
            sequence.ListupFrames(frames, 0);
            frames[count] = frame;
            sequence.replaceFrameArray(frames);
            return frame;
        }
    }
}
