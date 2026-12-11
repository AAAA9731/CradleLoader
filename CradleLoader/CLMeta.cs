namespace CradleLoader
{
    /// <summary>CradleLoader's own constants, in one place.</summary>
    internal static class CLMeta
    {
        /// <summary>Where CradleLoader's own error reports go; see <see cref="Title.CLModWarning"/>.</summary>
        internal const string ReportTarget = "https://github.com/AAAA9731/CradleLoader/issues";

        /// <summary>The official "Game Program Modifying &amp; Mod Creation Limitation" rules page; check the latest online version before changing it, and update the notice text if the rules change.</summary>
        internal const string ModGuidelinesUrl =
            "https://docs.nanamehacha.dev/en/alice_in_cradle/license/game_program_modifying_limitation";

        /// <summary>Version manifest read by the startup update check (see <see cref="Infra.UpdateCheck"/>); JSON with "version", optional "page" and "notes" by language.</summary>
        internal const string UpdateManifestUrl = "https://cradleofstella.com/api/cradleloader/latest.json";

        /// <summary>Download page opened from the update notice when the manifest gives no page of its own.</summary>
        internal const string DownloadPageUrl = "https://cradleofstella.com/";
    }
}
