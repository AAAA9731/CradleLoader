using System;
using System.Collections.Generic;

namespace CradleLoader.Magic.Runtime
{
    /// <summary>
    /// Spec of a sprite sheet animation: a sprite sheet plus playback parameters. Register the animation first, then attach it by Id with <c>MagicObject.AttachAnimation(id)</c>.
    /// Not the same as particle effects (<c>MagicApi.PlayEffect</c>, .ceffect). One animation is often reused by several magics,
    /// so authors do not each build their own draw callbacks. Texture leases, frame advance and cleanup follow the cast Task's lifetime.
    /// </summary>
    public sealed class MagicAnimationSpec
    {
        /// <summary>Creates an animation spec from a sprite sheet; set the other playback parameters through properties.</summary>
        public MagicAnimationSpec(string textureResourceId)
        {
            TextureResourceId = textureResourceId ?? throw new ArgumentNullException(nameof(textureResourceId));
        }

        /// <summary>Resource Id of the sprite sheet; see <c>AttachImage</c> for the rules.</summary>
        public string TextureResourceId { get; }

        /// <summary>Number of columns in the sprite sheet; defaults to 1.</summary>
        public int Columns { get; set; } = 1;

        /// <summary>Number of rows in the sprite sheet; defaults to 1.</summary>
        public int Rows { get; set; } = 1;

        /// <summary>Actual number of frames; 0 means <see cref="Columns"/> × <see cref="Rows"/>. Anything beyond this is cut off.</summary>
        public int FrameCount { get; set; }

        /// <summary>How many game frames each frame lasts; defaults to 2.</summary>
        public float FramesPerStep { get; set; } = 2f;

        /// <summary>Whether it loops; defaults to <c>true</c>.</summary>
        public bool Loop { get; set; } = true;

        /// <summary>ARGB tint; defaults to <c>0xFFFFFFFF</c> (no tint).</summary>
        public uint TintArgb { get; set; } = 0xFFFFFFFFu;

        /// <summary>How many pixels one texture pixel is drawn as; 1 is original size.</summary>
        public float PixelScale { get; set; } = 1f;

        /// <summary>Offset from the owning object's origin (pixels, Y up).</summary>
        public float OffsetX { get; set; }

        /// <summary>Offset from the owning object's origin (pixels, Y up).</summary>
        public float OffsetY { get; set; }

        internal int EffectiveFrameCount
        {
            get
            {
                int grid = Math.Max(1, Columns) * Math.Max(1, Rows);
                return FrameCount > 0 ? Math.Min(FrameCount, grid) : grid;
            }
        }
    }

    /// <summary>
    /// Sprite sheet animation table: mods register with <c>MagicAPI.RegisterAnimation</c>, and magic uses them through <c>MagicObject.AttachAnimation(id)</c>.
    /// The table itself is not locked; register before casting (usually at mod startup).
    /// </summary>
    internal static class MagicAnimations
    {
        private static readonly Dictionary<string, MagicAnimationSpec> Specs =
            new Dictionary<string, MagicAnimationSpec>(StringComparer.Ordinal);

        /// <summary>Registers an animation; registering the same id again overrides the earlier one and logs a warning. An empty id throws <see cref="ArgumentException"/>.</summary>
        public static void Register(string animationId, MagicAnimationSpec spec)
        {
            if (string.IsNullOrEmpty(animationId))
            {
                throw new ArgumentException("The animation id cannot be empty.", nameof(animationId));
            }

            MagicAnimationSpec value = spec ?? throw new ArgumentNullException(nameof(spec));
            if (Specs.ContainsKey(animationId))
            {
                Plugin.Logger.LogWarning($"[CradleLoader.Magic] Animation '{animationId}' is registered again; the later registration replaces the earlier one.");
            }

            Specs[animationId] = value;
        }

        /// <summary>Gets a spec by id; returns false when not registered.</summary>
        public static bool TryGet(string animationId, out MagicAnimationSpec spec)
        {
            if (animationId == null)
            {
                spec = null;
                return false;
            }

            return Specs.TryGetValue(animationId, out spec);
        }

        internal static MagicAnimationSpec Require(string animationId)
        {
            if (TryGet(animationId, out MagicAnimationSpec spec))
            {
                return spec;
            }

            throw new MagicResourceException(
                "No magic animation is registered under '" + animationId + "'; call MagicAPI.RegisterAnimation during startup.");
        }
    }
}
