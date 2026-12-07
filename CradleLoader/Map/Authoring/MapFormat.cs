// Linked into CradleToolkit: may only use the base class library (BCL), no game, Unity or CradleLoader runtime types.
using System;
using System.Text;
using System.Text.RegularExpressions;

namespace CradleLoader.Map.Internal
{
    /// <summary>
    /// Numeric rules of TMAP v4 shared between the public model and vanilla objects. <see cref="Authoring.CmapDocument.Validate"/> (XML authoring layer)
    /// and <see cref="MapDraftValidator"/> (compiled draft layer) each validate a nearly identical rule set; constants such as regexes and byte limits come from here so the two do not drift apart.
    /// </summary>
    internal static class MapFormat
    {
        internal const byte Version = 4;
        internal const int CellPixels = 28;
        internal const byte DefaultCollectionCapacity = 4;

        /// <summary>UTF-8 byte limit of Pascal strings (Key, layer names): TMAP stores the length in one byte.</summary>
        internal const int MaxPascalStringBytes = byte.MaxValue;

        /// <summary>UTF-8 byte limit of plain strings (comments): TMAP stores the length in two bytes.</summary>
        internal const int MaxLongStringBytes = ushort.MaxValue;

        static readonly Regex SafeMapKey = new(
            @"^[A-Za-z0-9_-][A-Za-z0-9_.-]*$", RegexOptions.CultureInvariant);

        internal static bool IsSafeMapKey(string key)
            => !string.IsNullOrEmpty(key) && SafeMapKey.IsMatch(key);

        internal static bool ExceedsUtf8ByteLimit(string value, int maxBytes)
            => Encoding.UTF8.GetByteCount(value ?? "") > maxBytes;

        /// <summary>Whether width/height fit in TMAP's u16 pixel range (&gt; 0 and not overflowing when multiplied by <see cref="CellPixels"/>).</summary>
        internal static bool IsValidDimensionPixels(int value)
            => value > 0 && value <= ushort.MaxValue / CellPixels;

        internal static bool IsValidOpacity(int value) => value >= 0 && value <= 100;

        internal static bool IsValidRotation(int value) => value >= short.MinValue && value <= short.MaxValue;

        internal static int NormalizeQuarterTurns(int value)
        {
            int normalized = value % 4;
            return normalized < 0 ? normalized + 4 : normalized;
        }

        internal static int RequireOpacity(int value, string parameterName)
        {
            if (!IsValidOpacity(value))
            {
                throw new ArgumentOutOfRangeException(
                    parameterName, value, "Opacity must be between 0 and 100.");
            }
            return value;
        }

        internal static void RequireFinite(float x, float y, string parameterName)
        {
            if (float.IsNaN(x) || float.IsInfinity(x) || float.IsNaN(y) || float.IsInfinity(y))
            {
                throw new ArgumentException("Map coordinates must be finite.", parameterName);
            }
        }
    }
}
