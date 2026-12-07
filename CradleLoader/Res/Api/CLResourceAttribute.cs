using System;

namespace CradleLoader.Res
{
    /// <summary>
    /// Put on a static field to have it filled once the resource is loaded. The field type decides the resource kind (<c>byte[]</c>/<c>Texture2D</c>/<c>XX.MImage</c>/<c>PxlsCharacterHandle</c>/<c>AudioClip</c>/<c>VideoHandle</c>). The class must carry <see cref="CLResourceFolderAttribute"/>, otherwise <see cref="Runtime.AutoBindScanner"/> does not bind it (it only logs a warning).
    /// Filling works like <see cref="ModResources.Own"/>: loaded once, never released, lifetime tied to the mod.
    /// </summary>
    /// <example>
    /// <code>
    /// // Suppose this mod's dll is plugins/WNMN/WeNeedMoreNoels.dll;
    /// // then this class's resources go under plugins/WNMN/pics/ (for example pics/preview_noel00.png).
    /// [CLResourceFolder("pics")]
    /// static class MyImages
    /// {
    ///     [CLResource("preview_noel00")]
    ///     public static Texture2D PreviewNoel;
    ///
    ///     [CLResource("multiplayer")]
    ///     public static XX.MImage MultiplayerImage;
    /// }
    ///
    /// // Another set of resources under plugins/WNMN/audio/ (for example audio/hit.wav).
    /// [CLResourceFolder("audio")]
    /// static class MySounds
    /// {
    ///     [CLResource("hit")]
    ///     public static AudioClip HitSfx;
    /// }
    ///
    /// // Filled automatically at startup with no code in Awake; then use MyImages.PreviewNoel / MySounds.HitSfx directly.
    /// </code>
    /// </example>
    [AttributeUsage(AttributeTargets.Field, AllowMultiple = false, Inherited = false)]
    public sealed class CLResourceAttribute : Attribute
    {
        /// <summary>Declares the resource for this field; <paramref name="path"/> is relative to the folder given by <see cref="CLResourceFolderAttribute"/> on the class.</summary>
        public CLResourceAttribute(string path)
        {
            Path = path;
        }

        /// <summary>Mount-relative path; the extension is optional (probed by the Kind matching the field type).</summary>
        public string Path { get; }
    }
}
