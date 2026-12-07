// Link-compiled by .work/harness/loaderharness: may use only the base class library (BCL), no game or Unity references.
namespace CradleLoader.Res
{
    /// <summary>Resource kind; decides which extensions <see cref="Mounts.ResourceKindExtensions.CandidateExtensions"/> probes and the type of runtime object built.</summary>
    public enum ResourceKind
    {
        /// <summary>Raw bytes; the path must include its extension (no probing).</summary>
        Bytes,

        /// <summary>A bare <c>UnityEngine.Texture2D</c>.</summary>
        Texture,

        /// <summary>An <c>XX.MImage</c> with a material cache.</summary>
        Image,

        /// <summary>A PixelLiner character (<c>.pxls</c>/<c>.pxl</c>).</summary>
        Pxls,

        /// <summary>Audio (<c>.wav</c>/<c>.ogg</c>).</summary>
        Audio,

        /// <summary>Raw video (<c>.mp4</c>).</summary>
        Video,
    }
}
