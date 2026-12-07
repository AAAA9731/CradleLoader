namespace CradleLoader.Res
{
    /// <summary>
    /// A lightweight handle to a raw <c>.mp4</c> video holding only the absolute file path; playback is up to the caller (point <c>VideoPlayer.url</c> at <see cref="AbsolutePath"/>).
    /// <see cref="AbsolutePath"/> of <c>null</c> marks a "resource not found" placeholder handle (only when <see cref="Settings.CLSettings.ResStrictMode"/> is off).
    /// </summary>
    public sealed class VideoHandle
    {
        internal VideoHandle(string absolutePath)
        {
            AbsolutePath = absolutePath;
        }

        /// <summary>Absolute path of the video file; <c>null</c> marks the not-found placeholder handle.</summary>
        public string AbsolutePath { get; }
    }
}
