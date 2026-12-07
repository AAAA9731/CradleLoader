using System;

namespace CradleLoader.Drawing
{
    /// <summary>
    /// Coordinate space used by Drawing; decides where a Surface is attached: Screen attaches to the GUI, Map to the current map.
    /// In both spaces draw commands, node transforms and measured text lengths are in pixels (Y up; as in the game, 64 pixels = 1 Unity unit);
    /// the one exception is a Map Surface's anchor (<c>DrawingSurface.Position</c>, follow targets and follow parameters), which uses the game's map coordinates.
    /// </summary>
    public enum DrawSpace
    {
        /// <summary>Attached to the GUI, does not move with the camera; only <see cref="DrawPlane.Background"/>, <see cref="DrawPlane.Hud"/> and <see cref="DrawPlane.Overlay"/> are allowed.</summary>
        Screen,
        /// <summary>Attached to the current map, moves with the camera; only planes starting with World are allowed.</summary>
        Map,
    }

    /// <summary>
    /// The plane to draw on; valid combinations depend on <see cref="DrawSpace"/>: Screen allows only <see cref="Background"/>/<see cref="Hud"/>/<see cref="Overlay"/>,
    /// Map allows only <see cref="WorldBehindActors"/>/<see cref="WorldActors"/>/<see cref="WorldForeground"/>.
    /// Invalid combinations throw <see cref="NotSupportedException"/> immediately in <c>DrawingAPI.CreateSurface</c>.
    /// </summary>
    /// <remarks>
    /// The three Screen planes from back to front are <see cref="Background"/>, <see cref="Hud"/>, <see cref="Overlay"/>;
    /// CradleLoader's own windows (mod manager, CUI windows) are in front of <see cref="Hud"/> and behind <see cref="Overlay"/>.
    /// Multiple Surfaces on the same plane each take their own depth range without interleaving; their order is set by <c>DrawingSurfaceOptions.ScreenOrder</c>.
    /// </remarks>
    public enum DrawPlane
    {
        /// <summary>Screen: furthest back.</summary>
        Background,

        /// <summary>Map: attached to the game's <c>Map2d.setEDC</c>.</summary>
        WorldBehindActors,

        /// <summary>Map: attached to the game's <c>Map2d.setED</c>.</summary>
        WorldActors,

        /// <summary>Map: attached to the game's <c>Map2d.setEDT</c>.</summary>
        WorldForeground,

        /// <summary>Screen: in front of <see cref="Background"/>, behind CradleLoader windows.</summary>
        Hud,

        /// <summary>Screen: frontmost, covering CradleLoader windows.</summary>
        Overlay,
    }

    /// <summary>Automatic release policy of a Surface.</summary>
    public enum DrawLifetime
    {
        /// <summary>Released only by the caller's <c>Dispose()</c>.</summary>
        Manual,

        /// <summary>Released automatically on Unity scene changes (scene boundaries between title and maps).</summary>
        Scene,

        /// <summary>Released automatically when the current map instance/map generation changes; meaningful only for <see cref="DrawSpace.Map"/>.</summary>
        Map,
    }

    /// <summary>Drawing's public coordinate value, in pixels (Y up); only a Map Surface's anchor uses it to hold the game's map coordinates, see <see cref="DrawSpace"/>.</summary>
    public readonly struct DrawPoint : IEquatable<DrawPoint>
    {
        /// <summary>Creates a point from x and y, usually in pixels.</summary>
        public DrawPoint(float x, float y)
        {
            X = x;
            Y = y;
        }

        /// <summary>X coordinate, positive to the right.</summary>
        public float X { get; }

        /// <summary>Y coordinate, positive upward.</summary>
        public float Y { get; }

        public bool Equals(DrawPoint other) => X.Equals(other.X) && Y.Equals(other.Y);

        public override bool Equals(object obj) => obj is DrawPoint other && Equals(other);

        public override int GetHashCode() => (X.GetHashCode() * 397) ^ Y.GetHashCode();

        public override string ToString() => $"({X}, {Y})";

        public static bool operator ==(DrawPoint left, DrawPoint right) => left.Equals(right);

        public static bool operator !=(DrawPoint left, DrawPoint right) => !left.Equals(right);
    }

    /// <summary>Axis-aligned rectangle given by its center (<see cref="X"/>, <see cref="Y"/>) plus width and height. Y is up, as in the game; units depend on use: pixels for draw targets, texture pixels for image source rectangles.</summary>
    public readonly struct DrawRect : IEquatable<DrawRect>
    {
        /// <summary>Creates from center and size; use <see cref="FromCorner"/> to build from the bottom-left corner.</summary>
        public DrawRect(float x, float y, float width, float height)
        {
            X = x;
            Y = y;
            Width = width;
            Height = height;
        }

        /// <summary>X of the rectangle's center.</summary>
        public float X { get; }

        /// <summary>Y of the rectangle's center.</summary>
        public float Y { get; }

        /// <summary>Width, in the same unit as the coordinates.</summary>
        public float Width { get; }

        /// <summary>Height, in the same unit as the coordinates.</summary>
        public float Height { get; }

        /// <summary>X of the left edge, <c>X - Width / 2</c>.</summary>
        public float Left => X - Width * 0.5f;

        /// <summary>X of the right edge, <c>X + Width / 2</c>.</summary>
        public float Right => X + Width * 0.5f;

        /// <summary>Y of the bottom edge, <c>Y - Height / 2</c>.</summary>
        public float Bottom => Y - Height * 0.5f;

        /// <summary>Y of the top edge, <c>Y + Height / 2</c> (the larger one, since Y is up).</summary>
        public float Top => Y + Height * 0.5f;

        /// <summary>Center point, i.e. (<see cref="X"/>, <see cref="Y"/>).</summary>
        public DrawPoint Center => new DrawPoint(X, Y);

        /// <summary>Creates from the bottom-left corner plus size, so callers need not compute the center.</summary>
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
    /// A node's local 2D affine transform: scale, then rotate, then translate; <see cref="Translation"/> is in pixels and <see cref="Rotation"/> in radians.
    /// Unity Matrix/Transform is not exposed; callers combine only these three components.
    /// </summary>
    public readonly struct DrawTransform : IEquatable<DrawTransform>
    {
        /// <summary>Identity transform: no translation, no rotation, scale 1.</summary>
        public static readonly DrawTransform Identity = new DrawTransform(default, 0f, 1f, 1f);

        /// <summary>Creates a transform from translation, rotation and scale; omitted components mean no rotation and no scaling.</summary>
        public DrawTransform(DrawPoint translation, float rotation = 0f, float scaleX = 1f, float scaleY = 1f)
        {
            Translation = translation;
            Rotation = rotation;
            ScaleX = scaleX;
            ScaleY = scaleY;
        }

        /// <summary>Translation in pixels, Y up.</summary>
        public DrawPoint Translation { get; }

        /// <summary>Rotation angle in radians, counterclockwise positive.</summary>
        public float Rotation { get; }

        /// <summary>Horizontal scale factor; 1 is original size.</summary>
        public float ScaleX { get; }

        /// <summary>Vertical scale factor; 1 is original size.</summary>
        public float ScaleY { get; }

        /// <summary>A translation-only transform with no rotation or scaling; <paramref name="translation"/> is in pixels.</summary>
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
