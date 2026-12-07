using System;
using System.Collections.Generic;

namespace CradleLoader.Magic.Runtime
{
    /// <summary>
    /// 精灵表动画的规格：一张精灵表加播放参数。先登记动画，再用 <c>MagicObject.AttachAnimation(id)</c> 按 Id 挂载。
    /// 和粒子特效（<c>MagicApi.PlayEffect</c>，.ceffect）不是一回事。同一个动画常被多个魔法复用，
    /// 所以不让每个作者各自拼绘制回调。纹理租约、帧推进和清理都跟着施法 Task 的生命周期走。
    /// </summary>
    public sealed class MagicAnimationSpec
    {
        /// <summary>用一张精灵表新建动画规格，其余播放参数用属性设。</summary>
        public MagicAnimationSpec(string textureResourceId)
        {
            TextureResourceId = textureResourceId ?? throw new ArgumentNullException(nameof(textureResourceId));
        }

        /// <summary>精灵表资源 Id，规则见 <c>AttachImage</c>。</summary>
        public string TextureResourceId { get; }

        /// <summary>精灵表的列数，默认 1。</summary>
        public int Columns { get; set; } = 1;

        /// <summary>精灵表的行数，默认 1。</summary>
        public int Rows { get; set; } = 1;

        /// <summary>实际帧数；0 表示 <see cref="Columns"/> × <see cref="Rows"/>。超过这个数的部分截掉。</summary>
        public int FrameCount { get; set; }

        /// <summary>每帧持续多少游戏帧，默认 2。</summary>
        public float FramesPerStep { get; set; } = 2f;

        /// <summary>是否循环，默认 <c>true</c>。</summary>
        public bool Loop { get; set; } = true;

        /// <summary>ARGB 染色，默认 <c>0xFFFFFFFF</c>（不染色）。</summary>
        public uint TintArgb { get; set; } = 0xFFFFFFFFu;

        /// <summary>一个纹理像素画成多少像素；1 为原尺寸。</summary>
        public float PixelScale { get; set; } = 1f;

        /// <summary>相对所属对象原点的偏移（像素，Y 向上）。</summary>
        public float OffsetX { get; set; }

        /// <summary>相对所属对象原点的偏移（像素，Y 向上）。</summary>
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
    /// 精灵表动画表：模组通过 <c>MagicAPI.RegisterAnimation</c> 登记，魔法用 <c>MagicObject.AttachAnimation(id)</c> 取用。
    /// 表本身不加锁，登记应在施法前完成（一般在模组启动时）。
    /// </summary>
    internal static class MagicAnimations
    {
        private static readonly Dictionary<string, MagicAnimationSpec> Specs =
            new Dictionary<string, MagicAnimationSpec>(StringComparer.Ordinal);

        /// <summary>登记一个动画，同一 id 重复登记时后登记的覆盖先登记的，并记一条警告。空 id 抛 <see cref="ArgumentException"/>。</summary>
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

        /// <summary>按 id 取规格，未登记时返回 false。</summary>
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
