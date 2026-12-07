using System;
using System.Linq;

namespace CradleLoader.Map
{
    /// <summary>Status of a whole-map PNG export.</summary>
    public enum MapPngExportStatus
    {
        /// <summary>Queued, not started yet.</summary>
        Queued,
        /// <summary>Loading the target map through the game's map change flow.</summary>
        LoadingMap,
        /// <summary>The target map is open; preparing the scene.</summary>
        PreparingScene,
        /// <summary>Capturing and writing the PNG.</summary>
        Rendering,
        /// <summary>Export finished; the PNG has been written to <see cref="MapPngExport.OutputPath"/>.</summary>
        Completed,
        /// <summary>Export failed.</summary>
        Failed,
    }

    /// <summary>Whole-map PNG export options. Capture runs only on the Unity main thread and uses the game's current full map compositing pipeline.</summary>
    public sealed class MapPngExportOptions
    {
        /// <summary>Whether entering the target map through the game's own async transition is allowed when the map ID is not the current map.</summary>
        public bool EnterMapIfNeeded { get; set; } = true;

        /// <summary>Whether to draw movers such as the player, NPCs and enemies. Map chips, sub-maps, lighting and scene effects are always drawn.</summary>
        public bool IncludeEntities { get; set; } = true;

        /// <summary>
        /// Indices of the current map's layers to include in this capture. <c>null</c> keeps the game's current visibility;
        /// an empty array hides all layers of the current map.
        /// </summary>
        public int[] EnabledMapLayerIndices { get; set; }

        /// <summary>
        /// Whether to draw the <c>M2DarkRenderer</c> darkness effect produced by the camera. When off, the binder is removed only during capture
        /// and then restored in its original order; map layers and lighting buffers are not changed.
        /// </summary>
        public bool IncludeDarkOverlay { get; set; } = false;

        /// <summary>
        /// Unity layer names excluded from all map cameras during capture. Useful for precisely toggling effects rendered on their own layers;
        /// unknown layer names fail the export instead of being silently ignored. Example: <c>new[] { "ChipsUCol" }</c>.
        /// </summary>
        public string[] ExcludedEffectLayers { get; set; } = Array.Empty<string>();

        /// <summary>
        /// Names of camera render binders excluded during capture. Accepts the binder's <c>ToString()</c>, type name or full type name;
        /// example: <c>new[] { "DarkRenderer" }</c>. Affects only this capture; they are restored in their original order afterwards.
        /// </summary>
        public string[] ExcludedRenderPasses { get; set; } = Array.Empty<string>();

        /// <summary>Whether to overwrite the output file if it exists.</summary>
        public bool Overwrite { get; set; } = true;

        /// <summary>
        /// Total ratio added beyond the map's original width and height. <c>0.2</c> makes the output about 120% of the map's size,
        /// with the extra area split evenly on all four sides.
        /// </summary>
        public float BoundsExpansion { get; set; } = 0.2f;

        /// <summary>Frames to wait after the target map opens before capturing, so sub-maps and dynamic drawers finish initializing.</summary>
        public int WarmupFrames { get; set; } = 2;

        internal MapPngExportOptions CopyValidated()
        {
            if (WarmupFrames < 0 || WarmupFrames > 120)
                throw new ArgumentOutOfRangeException(nameof(WarmupFrames), "WarmupFrames must be between 0 and 120.");
            if (float.IsNaN(BoundsExpansion) || float.IsInfinity(BoundsExpansion)
                || BoundsExpansion < 0f || BoundsExpansion > 1f)
                throw new ArgumentOutOfRangeException(
                    nameof(BoundsExpansion), "BoundsExpansion must be between 0 and 1.");

            return new MapPngExportOptions
            {
                EnterMapIfNeeded = EnterMapIfNeeded,
                IncludeEntities = IncludeEntities,
                EnabledMapLayerIndices = EnabledMapLayerIndices == null
                    ? null
                    : EnabledMapLayerIndices
                        .Where(value => value >= 0)
                        .Distinct()
                        .OrderBy(value => value)
                        .ToArray(),
                IncludeDarkOverlay = IncludeDarkOverlay,
                ExcludedEffectLayers = (ExcludedEffectLayers ?? Array.Empty<string>())
                    .Where(value => !string.IsNullOrWhiteSpace(value))
                    .Select(value => value.Trim())
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToArray(),
                ExcludedRenderPasses = (ExcludedRenderPasses ?? Array.Empty<string>())
                    .Where(value => !string.IsNullOrWhiteSpace(value))
                    .Select(value => value.Trim())
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToArray(),
                Overwrite = Overwrite,
                BoundsExpansion = BoundsExpansion,
                WarmupFrames = WarmupFrames,
            };
        }
    }

    /// <summary>Observable handle for exporting a full scene PNG by map ID.</summary>
    public sealed class MapPngExport
    {
        internal MapPngExport(string mapId, string outputPath)
        {
            MapId = mapId;
            OutputPath = outputPath;
            Status = MapPngExportStatus.Queued;
        }

        /// <summary>ID of the game map to export, i.e. the map key.</summary>
        public string MapId { get; }
        /// <summary>Full path of the output PNG.</summary>
        public string OutputPath { get; }
        /// <summary>Current status of the export.</summary>
        public MapPngExportStatus Status { get; private set; }
        /// <summary>Width of the exported image, in pixels.</summary>
        public int Width { get; private set; }
        /// <summary>Height of the exported image, in pixels.</summary>
        public int Height { get; private set; }
        /// <summary>The exception if the export failed.</summary>
        public Exception Error { get; private set; }
        /// <summary>Whether the export has finished (succeeded or failed).</summary>
        public bool IsFinished => Status == MapPngExportStatus.Completed || Status == MapPngExportStatus.Failed;

        /// <summary>Raised once on success or failure; the callback runs on the Unity main thread.</summary>
        public event Action<MapPngExport> Finished;

        internal void SetStatus(MapPngExportStatus status)
        {
            if (!IsFinished) Status = status;
        }

        internal void Complete(int width, int height)
        {
            if (IsFinished) return;
            Width = width;
            Height = height;
            Status = MapPngExportStatus.Completed;
            NotifyFinished();
        }

        internal void Fail(Exception error)
        {
            if (IsFinished) return;
            Error = error ?? new InvalidOperationException("Map PNG export failed.");
            Status = MapPngExportStatus.Failed;
            NotifyFinished();
        }

        void NotifyFinished()
        {
            Action<MapPngExport> handlers = Finished;
            if (handlers == null) return;

            foreach (Action<MapPngExport> handler in handlers.GetInvocationList())
            {
                CLAPI.Errors.Guard(
                    () => handler(this),
                    "CradleLoader.Map PNG export callback");
            }
        }
    }
}
