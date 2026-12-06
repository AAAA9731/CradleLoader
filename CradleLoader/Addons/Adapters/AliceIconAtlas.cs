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
    /// 把图片画进原版图集，作为自定义物品、技能书、插件的图标，或技能菜单里的大图；魔法的大图标（转盘、魔法说明）和小图标（菜单、施法 HUD）也走这里。
    /// <para>
    /// 原版绘制只换 UV 不换材质（<c>MeshDrawer.RotaPF</c> 用网格当前绑定的图集材质），很多地方只传编号（<c>MTR.AItemIcon[n]</c>），
    /// 所以新图必须和原图放在同一张图集里。图集下方各有一大截空白：<c>_icons</c>（1024×2048，上部约 1330 行有图，放物品和插件图标）、
    /// <c>_icons_l</c>（2048×4096，上部约 2430 行，放技能大图）。空白处按行排放，再用 <see cref="PxlImage"/>/<see cref="PxlFrame"/> 指向它。
    /// 物品图标追加到 <c>MTR.AItemIcon</c> 末尾得到新编号，插件图标追加到 <c>ENHA.SqImgIcon</c>，技能大图按 desc_key 追加到 <c>SkillManager.PPose</c>。
    /// </para>
    /// 同一源图和尺寸只放一次；放不下或图集格式不认识时返回失败，调用方用默认图。
    /// </summary>
    internal static class AliceIconAtlas
    {
        private const int Padding = 2;

        /// <summary>物品图标是单色剪影，代替技能大图时按这个颜色染色。</summary>
        private static readonly Color32 Ink = new Color32(0x5A, 0x53, 0x4A, 0xFF);

        private static readonly Dictionary<string, int> itemIcons = new Dictionary<string, int>(StringComparer.Ordinal);
        private static readonly Dictionary<string, PxlFrame> enhancerFrames = new Dictionary<string, PxlFrame>(StringComparer.Ordinal);
        private static readonly Dictionary<string, PxlFrame> skillPictures = new Dictionary<string, PxlFrame>(StringComparer.Ordinal);
        private static readonly Dictionary<string, int> magicIconsLarge = new Dictionary<string, int>(StringComparer.Ordinal);
        private static readonly Dictionary<string, PxlFrame> magicIconsSmall = new Dictionary<string, PxlFrame>(StringComparer.Ordinal);
        private static readonly Dictionary<string, PxlImage> placed = new Dictionary<string, PxlImage>(StringComparer.Ordinal);
        private static readonly Dictionary<PxlsImgAtlas, AtlasSpace> spaces = new Dictionary<PxlsImgAtlas, AtlasSpace>();
        private static readonly HashSet<PxlsImgAtlas> unusable = new HashSet<PxlsImgAtlas>();

        /// <summary>源图未载入时每个 owner 只警告一次（每次安装都会走到这里）。</summary>
        private static readonly HashSet<string> warned = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>图集里空着的那一截和排放进度。</summary>
        private sealed class AtlasSpace
        {
            internal Texture2D Texture;
            internal int FreeTop;
            internal int CursorX = Padding;
            internal int CursorY = Padding;
            internal int RowHeight;
        }

        /// <summary>一块源图：整张纹理或其中一块（UV 归一化），可以染色。</summary>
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

        /// <summary>图片尺寸的算法，分别是 <see cref="FitSize"/>、<see cref="PictureSize"/>、<see cref="IconSize"/>。</summary>
        private enum Sizing
        {
            Fit,
            Picture,
            Icon
        }

        /// <summary>物品（含技能书）图标，返回 <c>MTR.AItemIcon</c> 中的编号。同一 <paramref name="owner"/> 只放一次，之后直接返回缓存的编号。</summary>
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
            // 原版的 <img mesh="itemrow_category.N"> 和提示框按这个名字找图。
            MTRX.assignPxlImages("itemrow_category." + index, frame);
            itemIcons[owner] = index;
            return true;
        }

        /// <summary>插件图标：返回追加到 <c>ENHA.SqImgIcon</c> 的帧。</summary>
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
        /// 技能菜单里的大图，帧名是技能的 desc_key（<c>PrSkill.getPF</c> 按它找）。有 Res 里的图就用它，否则用技能书的物品图标，
        /// 放大到原版大图的一半左右（整数倍，像素画不糊）。找不到这一帧时技能菜单的 <c>FillImageBlock</c> 会把整张 <c>_icons_l</c> 画出来，所以每个自定义技能都要有。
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
            // 配了图但没载入时只能先用技能书图标代替，这一帧不缓存，等图载入后再换成真图。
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
                // 同名帧可能是用技能书图标代替时建的：图变了就换上新图，而不是再追加一帧。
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

        /// <summary>魔法大图标，返回新帧在 <c>MTR.AMagicIconL</c> 中的下标（即 <c>icon_index</c>）。同一 <paramref name="owner"/> 只放一次。图未载入或图集放不下时返回 -1，且不缓存，下次调用重试。</summary>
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

        /// <summary>魔法小图标，返回追加到 <c>MTR.AMagicIconS</c> 的帧（菜单行和施法 HUD 用，对应 <c>MKind.PFSmallIcon</c>）。同一 <paramref name="owner"/> 只放一次。图未载入或图集放不下时返回 null，且不缓存。</summary>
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

        /// <summary>测试和诊断用：图集里放了自定义图的那一块（Unity 纹理坐标，左下为原点）。</summary>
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

            // 占位纹理（找不到或解码失败时 OwnerScope 给的品红方块）当作没加载，否则会被当成图标放进图集。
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

            // Allocate 已推进游标；拷贝失败时要恢复，否则这段空间会丢失。
            int savedX = space.CursorX;
            int savedY = space.CursorY;
            int savedRow = space.RowHeight;
            if (!Allocate(space, width, height, out int x, out int y))
            {
                // Allocate 失败前可能已经换过行，要和拷贝失败一样还原，否则前一行剩下的空间会白白浪费。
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
            // 矩形用 Unity 纹理坐标（左下为原点）。
            result.set_I(atlas, new Rect(x, y, width, height));
            atlas.pChar.assignImage(result);
            placed[key] = result;
            return result;
        }

        /// <summary>算出图集下方没用到的那一截。纹理未载入时返回 null，下次再试；格式、布局不认识或出错的图集记入 unusable，之后跳过。</summary>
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
                    // 纹理还没载入：下次再试。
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

                // 图集记录的 y 从上往下数，Unity 纹理从下往上；空着的是纹理底部到 height - usedRows - Padding 的那一截。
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

        /// <summary>按行从左往右排；一行放不下换行，往上放不下就失败。</summary>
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
        /// 图标：不超过同一序列里原版图的大小（取最大的那个），保持比例，只缩小不放大。
        /// 原版物品图标 1:1 画在 30px 的格子里，大图不缩会盖住整行。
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

        /// <summary>技能大图：小图按整数倍放大到原版大图的一半左右，大图照 <see cref="FitSize"/> 缩小。</summary>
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

        /// <summary>图标：像素图按整数倍放大，填满原版图标尺寸。</summary>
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

        /// <summary>经 RenderTexture 读回（源纹理通常不可读），缩放用点采样保留像素画的硬边；需要时再染色。</summary>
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

        /// <summary>图集可读时连内存里那份一起改（以后谁 Apply 也不会冲掉）；不可读时直接在显存里拷。</summary>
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
            // 原版读帧时奇数边长的图层挪半像素，对齐到像素格。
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
