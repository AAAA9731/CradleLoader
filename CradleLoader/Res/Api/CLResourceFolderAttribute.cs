using System;

namespace CradleLoader.Res
{
    /// <summary>
    /// Put on a static class to declare which folder its <see cref="CLResourceAttribute"/> fields load from.
    /// <see cref="Folder"/> is relative to the package's <c>Res/</c> in a mod package, or to the dll's folder in a plain BepInEx plugin. Only classes with this attribute are bound by <see cref="Runtime.AutoBindScanner"/>;
    /// without the attribute, use <see cref="ModResources.MountDefault"/>/<see cref="ModResources.BindStaticFields(Type)"/> for manual control.
    /// </summary>
    /// <example>
    /// <code>
    /// [CLResourceFolder("pics")]
    /// static class MyImages
    /// {
    ///     [CLResource("preview_noel00")]
    ///     public static Texture2D PreviewNoel;
    /// }
    /// </code>
    /// </example>
    [AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
    public sealed class CLResourceFolderAttribute : Attribute
    {
        /// <summary>Declares this class's resource folder; see <see cref="Folder"/> for the base directory of <paramref name="folder"/>.</summary>
        public CLResourceFolderAttribute(string folder)
        {
            Folder = folder;
        }

        /// <summary>Relative to the package's <c>Res/</c> in a mod package; relative to the dll's folder in a plain BepInEx plugin.</summary>
        public string Folder { get; }
    }
}
