#nullable enable
using System;

namespace CradleLoader.Map.Scripts
{
    /// <summary>
    /// Put on a mod's <c>public static</c> method with the signature <c>void Name(MapEventContext e)</c> to register it as a map event at startup.
    /// The same method can carry several. Wrong signatures, empty map keys, and markers that do not match the trigger log an error and are skipped.
    /// </summary>
    /// <example>
    /// <code>
    /// [CLMapEvent("forest_a", MapEventTrigger.Check, "Sign_notice", CheckDescription = "EV_sign_read")]
    /// public static void ReadSign(MapEventContext e)
    /// {
    ///     e.Run("MSG mymod_sign_text");
    /// }
    /// </code>
    /// </example>
    [AttributeUsage(AttributeTargets.Method, AllowMultiple = true, Inherited = false)]
    public sealed class CLMapEventAttribute : Attribute
    {
        /// <summary>Registers a map event. <paramref name="lpKey"/> must be empty for <see cref="MapEventTrigger.Enter"/> and is required for Check and Stand.</summary>
        /// <param name="mapKey">Map key, i.e. the file name of <c>m2d/&lt;key&gt;.cmd</c> and <c>.tmap</c> (without extension).</param>
        /// <param name="trigger">Trigger.</param>
        /// <param name="lpKey">Marker key; can be written as <c>layerName..key</c>.</param>
        public CLMapEventAttribute(string mapKey, MapEventTrigger trigger, string? lpKey = null)
        {
            MapKey = mapKey;
            Trigger = trigger;
            LpKey = lpKey;
        }

        /// <summary>Map key.</summary>
        public string MapKey { get; }

        /// <summary>Trigger.</summary>
        public MapEventTrigger Trigger { get; }

        /// <summary>Marker key; null for <see cref="MapEventTrigger.Enter"/>.</summary>
        public string? LpKey { get; }

        /// <summary>Key of the inspect hint text (vanilla <c>%CHECK_DESC</c>). Only for <see cref="MapEventTrigger.Check"/>; not written when empty.</summary>
        public string? CheckDescription { get; set; }
    }
}
