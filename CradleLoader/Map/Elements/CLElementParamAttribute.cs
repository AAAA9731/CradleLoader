#nullable enable
using System;

namespace CradleLoader.Map.Elements
{
    /// <summary>
    /// Put on a public instance property of a <see cref="MapElement"/> subclass; before entering the map it is filled with the value of the same-named key in the marker description (META).
    /// Supports <c>string</c>, <c>int</c>, <c>float</c>, <c>bool</c> and enums. On conversion failure a warning is logged and the property keeps its value.
    /// </summary>
    [AttributeUsage(AttributeTargets.Property, Inherited = true, AllowMultiple = false)]
    public sealed class CLElementParamAttribute : Attribute
    {
        /// <summary>Creates a parameter attribute naming the marker description key to read.</summary>
        /// <param name="key">Key name in the marker description.</param>
        public CLElementParamAttribute(string key)
        {
            Key = key;
        }

        /// <summary>Key name in the marker description.</summary>
        public string Key { get; }

        /// <summary>Description shown in the editor's parameter form.</summary>
        public string? Description { get; set; }
    }
}
