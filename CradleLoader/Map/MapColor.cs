using System;

namespace CradleLoader.Map
{
    /// <summary>与游戏内部类型解耦的 8 位 RGBA 颜色。</summary>
    public readonly struct MapColor : IEquatable<MapColor>
    {
        /// <summary>创建一个颜色。</summary>
        public MapColor(byte red, byte green, byte blue, byte alpha = byte.MaxValue)
        {
            Red = red;
            Green = green;
            Blue = blue;
            Alpha = alpha;
        }

        /// <summary>红色通道的值。</summary>
        public byte Red { get; }
        /// <summary>绿色通道的值。</summary>
        public byte Green { get; }
        /// <summary>蓝色通道的值。</summary>
        public byte Blue { get; }
        /// <summary>透明度通道的值。</summary>
        public byte Alpha { get; }

        /// <summary>默认背景色，即 <c>#F5FFEE</c>。</summary>
        public static MapColor DefaultBackground => new(245, 255, 238);
        /// <summary>默认图层颜色，即 <c>#7F7F7F</c>。</summary>
        public static MapColor DefaultLayer => new(127, 127, 127);

        public bool Equals(MapColor other)
            => Red == other.Red && Green == other.Green && Blue == other.Blue && Alpha == other.Alpha;

        public override bool Equals(object obj) => obj is MapColor other && Equals(other);

        public override int GetHashCode()
            => (((Red * 397) ^ Green) * 397 ^ Blue) * 397 ^ Alpha;

        public static bool operator ==(MapColor left, MapColor right) => left.Equals(right);
        public static bool operator !=(MapColor left, MapColor right) => !left.Equals(right);
    }
}
