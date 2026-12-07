using System;

namespace CradleLoader.Drawing
{
    /// <summary>
    /// Drawing 使用的坐标空间，决定 Surface 挂在哪里：Screen 挂在 GUI 上，Map 挂在当前地图上。
    /// 两种空间里绘制命令、节点变换、文本量取的长度都是像素（Y 向上，与原版一样 64 像素 = 1 Unity 单位）；
    /// 唯一的例外是 Map Surface 的锚点（<c>DrawingSurface.Position</c>、跟随目标与跟随参数），它是原版地图坐标。
    /// </summary>
    public enum DrawSpace
    {
        /// <summary>挂在 GUI 上，不随镜头移动；只能用 <see cref="DrawPlane.Background"/>、<see cref="DrawPlane.Hud"/>、<see cref="DrawPlane.Overlay"/>。</summary>
        Screen,
        /// <summary>挂在当前地图上，随镜头移动；只能用 World 开头的平面。</summary>
        Map,
    }

    /// <summary>
    /// 绘制所在的平面，合法组合由 <see cref="DrawSpace"/> 决定：Screen 只能用 <see cref="Background"/>/<see cref="Hud"/>/<see cref="Overlay"/>，
    /// Map 只能用 <see cref="WorldBehindActors"/>/<see cref="WorldActors"/>/<see cref="WorldForeground"/>。
    /// 非法组合在 <c>DrawingAPI.CreateSurface</c> 时立即抛 <see cref="NotSupportedException"/>。
    /// </summary>
    /// <remarks>
    /// Screen 三个平面从后往前依次是 <see cref="Background"/>、<see cref="Hud"/>、<see cref="Overlay"/>；
    /// CradleLoader 自己的窗口（模组管理页、CUI 窗口）在 <see cref="Hud"/> 之前、<see cref="Overlay"/> 之后。
    /// 同一平面上的多个 Surface 各占一段深度、互不穿插，先后见 <c>DrawingSurfaceOptions.ScreenOrder</c>。
    /// </remarks>
    public enum DrawPlane
    {
        /// <summary>Screen：最靠后。</summary>
        Background,

        /// <summary>Map：挂在原版 <c>Map2d.setEDC</c> 上。</summary>
        WorldBehindActors,

        /// <summary>Map：挂在原版 <c>Map2d.setED</c> 上。</summary>
        WorldActors,

        /// <summary>Map：挂在原版 <c>Map2d.setEDT</c> 上。</summary>
        WorldForeground,

        /// <summary>Screen：在 <see cref="Background"/> 之前、CradleLoader 窗口之后。</summary>
        Hud,

        /// <summary>Screen：最靠前，盖住 CradleLoader 窗口。</summary>
        Overlay,
    }

    /// <summary>Surface 的自动释放策略。</summary>
    public enum DrawLifetime
    {
        /// <summary>只由调用方 <c>Dispose()</c> 释放。</summary>
        Manual,

        /// <summary>Unity 场景切换时自动释放（标题、地图之间的场景边界）。</summary>
        Scene,

        /// <summary>当前地图实例/地图代数变化时自动释放；仅对 <see cref="DrawSpace.Map"/> 有意义。</summary>
        Map,
    }

    /// <summary>Drawing 公共坐标值，单位是像素（Y 向上）；只有 Map Surface 的锚点用它装原版地图坐标，见 <see cref="DrawSpace"/>。</summary>
    public readonly struct DrawPoint : IEquatable<DrawPoint>
    {
        /// <summary>按横、纵坐标构造一个点，单位通常是像素。</summary>
        public DrawPoint(float x, float y)
        {
            X = x;
            Y = y;
        }

        /// <summary>横坐标，向右为正。</summary>
        public float X { get; }

        /// <summary>纵坐标，向上为正。</summary>
        public float Y { get; }

        public bool Equals(DrawPoint other) => X.Equals(other.X) && Y.Equals(other.Y);

        public override bool Equals(object obj) => obj is DrawPoint other && Equals(other);

        public override int GetHashCode() => (X.GetHashCode() * 397) ^ Y.GetHashCode();

        public override string ToString() => $"({X}, {Y})";

        public static bool operator ==(DrawPoint left, DrawPoint right) => left.Equals(right);

        public static bool operator !=(DrawPoint left, DrawPoint right) => !left.Equals(right);
    }

    /// <summary>轴对齐矩形，用中心点（<see cref="X"/>、<see cref="Y"/>）加宽高表示。Y 向上，与原版一致；单位随用处而定，绘制目标是像素，图片取样矩形是贴图像素。</summary>
    public readonly struct DrawRect : IEquatable<DrawRect>
    {
        /// <summary>按中心点和宽高构造；想按左下角构造用 <see cref="FromCorner"/>。</summary>
        public DrawRect(float x, float y, float width, float height)
        {
            X = x;
            Y = y;
            Width = width;
            Height = height;
        }

        /// <summary>矩形中心的横坐标。</summary>
        public float X { get; }

        /// <summary>矩形中心的纵坐标。</summary>
        public float Y { get; }

        /// <summary>宽，单位同坐标。</summary>
        public float Width { get; }

        /// <summary>高，单位同坐标。</summary>
        public float Height { get; }

        /// <summary>左边横坐标，<c>X - Width / 2</c>。</summary>
        public float Left => X - Width * 0.5f;

        /// <summary>右边横坐标，<c>X + Width / 2</c>。</summary>
        public float Right => X + Width * 0.5f;

        /// <summary>下边纵坐标，<c>Y - Height / 2</c>。</summary>
        public float Bottom => Y - Height * 0.5f;

        /// <summary>上边纵坐标，<c>Y + Height / 2</c>（Y 向上，所以是较大的那个）。</summary>
        public float Top => Y + Height * 0.5f;

        /// <summary>中心点，即 (<see cref="X"/>, <see cref="Y"/>)。</summary>
        public DrawPoint Center => new DrawPoint(X, Y);

        /// <summary>按左下角+宽高构造，避免调用方手动换算中心点。</summary>
        public static DrawRect FromCorner(float left, float bottom, float width, float height)
            => new DrawRect(left + width * 0.5f, bottom + height * 0.5f, width, height);

        public bool Equals(DrawRect other)
            => X.Equals(other.X) && Y.Equals(other.Y) && Width.Equals(other.Width) && Height.Equals(other.Height);

        public override bool Equals(object obj) => obj is DrawRect other && Equals(other);

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = X.GetHashCode();
                hash = (hash * 397) ^ Y.GetHashCode();
                hash = (hash * 397) ^ Width.GetHashCode();
                hash = (hash * 397) ^ Height.GetHashCode();
                return hash;
            }
        }

        public override string ToString() => $"[{X}, {Y}, {Width}x{Height}]";

        public static bool operator ==(DrawRect left, DrawRect right) => left.Equals(right);

        public static bool operator !=(DrawRect left, DrawRect right) => !left.Equals(right);
    }

    /// <summary>
    /// 节点的本地 2D 仿射变换：先缩放、再旋转、再平移，<see cref="Translation"/> 单位是像素，<see cref="Rotation"/> 单位是弧度。
    /// 不暴露 Unity Matrix/Transform，调用方只能通过这三个分量组合。
    /// </summary>
    public readonly struct DrawTransform : IEquatable<DrawTransform>
    {
        /// <summary>恒等变换：不平移、不旋转、缩放为 1。</summary>
        public static readonly DrawTransform Identity = new DrawTransform(default, 0f, 1f, 1f);

        /// <summary>按平移、旋转、缩放构造变换，未给的分量取不旋转、不缩放。</summary>
        public DrawTransform(DrawPoint translation, float rotation = 0f, float scaleX = 1f, float scaleY = 1f)
        {
            Translation = translation;
            Rotation = rotation;
            ScaleX = scaleX;
            ScaleY = scaleY;
        }

        /// <summary>平移量，单位像素，Y 向上。</summary>
        public DrawPoint Translation { get; }

        /// <summary>旋转角度，弧度制，逆时针为正。</summary>
        public float Rotation { get; }

        /// <summary>横向缩放倍数，1 为原大小。</summary>
        public float ScaleX { get; }

        /// <summary>纵向缩放倍数，1 为原大小。</summary>
        public float ScaleY { get; }

        /// <summary>只平移、不旋转不缩放的变换，<paramref name="translation"/> 单位是像素。</summary>
        public static DrawTransform FromTranslation(DrawPoint translation) => new DrawTransform(translation);

        public bool Equals(DrawTransform other)
            => Translation.Equals(other.Translation) && Rotation.Equals(other.Rotation)
               && ScaleX.Equals(other.ScaleX) && ScaleY.Equals(other.ScaleY);

        public override bool Equals(object obj) => obj is DrawTransform other && Equals(other);

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = Translation.GetHashCode();
                hash = (hash * 397) ^ Rotation.GetHashCode();
                hash = (hash * 397) ^ ScaleX.GetHashCode();
                hash = (hash * 397) ^ ScaleY.GetHashCode();
                return hash;
            }
        }

        public override string ToString() => $"[t={Translation}, r={Rotation}, s=({ScaleX}, {ScaleY})]";

        public static bool operator ==(DrawTransform left, DrawTransform right) => left.Equals(right);

        public static bool operator !=(DrawTransform left, DrawTransform right) => !left.Equals(right);
    }
}
