using System;

namespace CradleLoader.UI
{
    /// <summary>
    /// Put on an <see cref="ICUI"/> implementation to register it as a shared instance under <see cref="ICUI.Name"/>. Needs a public parameterless constructor.
    /// Generated code passes the .cui file name: startup only records the name, and the instance and view model are created on the first lookup by name (Get, Show, menu entry),
    /// when the mod's settings and game assets are ready. Without a file name (hand-written classes) the instance is created at startup.
    /// </summary>
    [AttributeUsage(AttributeTargets.Class, Inherited = false, AllowMultiple = false)]
    public sealed class CUIAutoRegistrationAttribute : Attribute
    {
        /// <summary>For hand-written <see cref="ICUI"/>: creates the instance at startup and registers it under <see cref="ICUI.Name"/>.</summary>
        public CUIAutoRegistrationAttribute()
        {
        }

        /// <summary>For generated code: startup only records the name; the instance is created on the first lookup by name.</summary>
        /// <param name="fileName">The .cui file name (without extension); the name is "mod Id/file name".</param>
        public CUIAutoRegistrationAttribute(string fileName)
        {
            FileName = fileName;
        }

        /// <summary>The .cui file name; when null the instance is created at startup.</summary>
        public string FileName { get; }
    }
}
