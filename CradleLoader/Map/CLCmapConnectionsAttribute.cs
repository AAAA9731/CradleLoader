using System;

namespace CradleLoader.Map
{
    /// <summary>
    /// Put on the class VS generates for a .cmapc; same shape as <see cref="CLCmapAttribute"/>.
    /// Only the first one per assembly counts; others log an error. Links from all assemblies are merged into one graph, used only for maps registered with <see cref="CLCmapAttribute"/>.
    /// </summary>
    [AttributeUsage(AttributeTargets.Class, Inherited = false)]
    public sealed class CLCmapConnectionsAttribute : Attribute
    {
    }
}
