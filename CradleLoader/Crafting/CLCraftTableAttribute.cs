using System;

namespace CradleLoader.Crafting
{
    /// <summary>
    /// Put on classes VS generates from .cct. The class must have <c>public static string Xml</c> holding the .cct source (<see cref="Authoring.CctDocument"/> format).
    /// One assembly can have several tables; a mod's recipe Ids must be unique across all its tables.
    /// </summary>
    [AttributeUsage(AttributeTargets.Class, Inherited = false)]
    public sealed class CLCraftTableAttribute : Attribute
    {
    }
}
