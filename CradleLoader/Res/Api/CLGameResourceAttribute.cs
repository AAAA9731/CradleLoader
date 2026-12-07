using System;

namespace CradleLoader.Res
{
    /// <summary>
    /// Put on a static field to borrow a resource the game has already loaded. Unlike <see cref="CLResourceAttribute"/>, this only borrows objects the game loaded through <c>MTI</c>/<c>MTRX</c>/<c>PxlsLoader</c>; it neither owns nor releases them, so no <see cref="CLResourceFolderAttribute"/> is needed.
    ///
    /// The field type decides what is assigned:
    /// <list type="bullet">
    /// <item><see cref="Pxls.GamePxlsLease"/>: a borrow handle, filled at startup; check <c>IsReady</c>, get poses/frames, call <c>Release()</c>.</item>
    /// <item><c>PixelLiner.PxlCharacter</c>: the game's character object.</item>
    /// <item><c>XX.MImage</c>: the game's image.</item>
    /// </list>
    ///
    /// The last two are read once when game assets are ready; a resource the game has not loaded by then stays <c>null</c>. For resources that load later, use <see cref="Pxls.GamePxlsLease"/>.
    /// </summary>
    /// <example>
    /// <code>
    /// static class VanillaPortraits
    /// {
    ///     // Borrow the game's Noel event portrait; no [CLResourceFolder] needed.
    ///     [CLGameResource("EvImg/__ev_n.pxls")]
    ///     public static CradleLoader.Res.Pxls.GamePxlsLease NoelPortrait;
    ///
    ///     [CLGameResource("MapChars/sub_a.pxls")]
    ///     public static PixelLiner.PxlCharacter AliceMapChar;
    /// }
    /// </code>
    /// </example>
    [AttributeUsage(AttributeTargets.Field, AllowMultiple = false, Inherited = false)]
    public sealed class CLGameResourceAttribute : Attribute
    {
        /// <summary>Declares the game resource to borrow; see <see cref="LogicalPath"/> for the format of <paramref name="logicalPath"/>.</summary>
        public CLGameResourceAttribute(string logicalPath)
        {
            LogicalPath = logicalPath;
        }

        /// <summary>
        /// The game's bundle logical path plus PXLS name, for example <c>EvImg/__ev_n.pxls</c>.
        /// The extension is optional; absolute paths, drive letters and <c>..</c> are rejected.
        /// </summary>
        public string LogicalPath { get; }
    }
}
