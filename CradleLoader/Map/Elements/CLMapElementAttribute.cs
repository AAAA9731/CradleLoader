#nullable enable
using System;

namespace CradleLoader.Map.Elements
{
    /// <summary>
    /// Put on a <see cref="MapElement"/> subclass to register a custom map element.
    /// Markers in a map whose key equals <see cref="Prefix"/> or starts with <c>Prefix_</c> become this element on entering the map.
    /// The class needs a public parameterless constructor.
    /// </summary>
    [AttributeUsage(AttributeTargets.Class, Inherited = false, AllowMultiple = false)]
    public sealed class CLMapElementAttribute : Attribute
    {
        /// <summary>Creates a map element registration attribute naming the marker key prefix it claims.</summary>
        /// <param name="prefix">Marker key prefix; only letters, digits and underscores, not starting with <c>Exit</c>.</param>
        public CLMapElementAttribute(string prefix)
        {
            Prefix = prefix;
        }

        /// <summary>Marker key prefix.</summary>
        public string Prefix { get; }

        /// <summary>Display name in the editor's map element panel; the class name when empty.</summary>
        public string? DisplayName { get; set; }

        /// <summary>Group in the editor's map element panel; <c>Mod</c> when empty.</summary>
        public string? Category { get; set; }

        /// <summary>Description in the editor's map element panel.</summary>
        public string? Description { get; set; }

        /// <summary>Relative path of the .pxls used for editor preview, written as for <c>CLResource</c>.</summary>
        public string? PreviewPxls { get; set; }

        /// <summary>Pose name used in <see cref="PreviewPxls"/>.</summary>
        public string? PreviewPose { get; set; }
    }
}
