using CradleLoader.Res.Pxls;

namespace CradleLoader.Res.Import
{
    /// <summary>
    /// PXLS import settings, matching the <c>"pxls"</c> section of sidecar JSON metadata; field defaults are the built-in defaults.
    /// Public because <c>ModResources.Pxls(string, PxlsImportSettings)</c> exposes it to mod authors as a code-level override.
    /// </summary>
    public sealed class PxlsImportSettings
    {
        /// <summary>Pixels per Unity unit, passed to the game's <c>PxlsLoader.loadCharacterASync</c>; default 64 (same as the game).</summary>
        public float PixelsPerUnit = 64f;
        /// <summary>Passed unchanged as <c>autoFlipX</c> to the game's <c>PxlsLoader.loadCharacterASync</c>; default <c>true</c>.</summary>
        public bool AutoFlipX = true;
        /// <summary>How frame names are registered in the game's global frame table; default <see cref="FrameNamePolicy.Prefixed"/>.</summary>
        public FrameNamePolicy FrameNamePolicy = FrameNamePolicy.Prefixed;

        /// <summary><c>null</c> uses the default prefix <c>"&lt;modId&gt;/&lt;path&gt;/"</c> (computed from the resolved resource path, so it cannot be a constant).</summary>
        public string FrameNamePrefix = null;
    }
}
