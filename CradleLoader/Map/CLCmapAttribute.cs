using System;

namespace CradleLoader.Map
{
    /// <summary>
    /// Put on the class VS generates for a .cmap. The class needs a <c>public static string Xml</c> property returning the map XML.
    /// Registered at startup; the map key comes from the key in the XML. When the same key is registered twice, the first wins and later ones log an error.
    /// </summary>
    [AttributeUsage(AttributeTargets.Class, Inherited = false)]
    public sealed class CLCmapAttribute : Attribute
    {
    }
}
