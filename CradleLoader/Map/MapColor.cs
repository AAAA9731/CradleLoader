using System;

namespace CradleLoader.Map
{
    /// <summary>8-bit RGBA color, decoupled from the game's internal types.</summary>
    public readonly struct MapColor : IEquatable<MapColor>
    {
        /// <summary>Creates a color.</summary>
        public MapColor(byte red, byte green, byte blue, byte alpha = byte.MaxValue)
        {
            Red = red;
            Green = green;
            Blue = blue;
            Alpha = alpha;
        }

        /// <summary>Red channel value.</summary>
        public byte Red { get; }
        /// <summary>Green channel value.</summary>
        public byte Green { get; }
        /// <summary>Blue channel value.</summary>
        public byte Blue { get; }
        /// <summary>Alpha channel value.</summary>
        public byte Alpha { get; }

        /// <summary>Default background color, <c>#F5FFEE</c>.</summary>
        public static MapColor DefaultBackground => new(245, 255, 238);
        /// <summary>Default layer color, <c>#7F7F7F</c>.</summary>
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
