using System;
using System.IO;
using m2d;
using CradleLoader.API;

namespace CradleLoader.Map.Internal
{
    /// <summary>
    /// 单任务的导图队列：进图、加载被放弃、世界卸载、当前地图被换走都由游戏事件推进；
    /// 进图后按帧数预热，实际 GPU 捕获在 LateUpdate 执行。
    /// </summary>
    internal static class MapPngExportRuntime
    {
        sealed class Request
        {
            internal M2DBase Owner;
            internal Map2d Target;
            internal MapPngExport Handle;
            internal MapPngExportOptions Options;
            internal int WarmupLeft;
            internal bool ReadyToRender;
        }

        static Request active;

        internal static MapPngExport Active => active?.Handle;

        internal static void Initialize()
        {
            CLAPI.Game.Callbacks.MapOpened += OnMapOpened;
            CLAPI.Game.Callbacks.MapChanged += OnMapChanged;
        }

        internal static MapPngExport Start(string mapId, string outputPath, MapPngExportOptions options)
        {
            MapRuntime.EnsureMainThread();
            if (string.IsNullOrWhiteSpace(mapId))
                throw new ArgumentException("A game map ID is required.", nameof(mapId));
            if (string.IsNullOrWhiteSpace(outputPath))
                throw new ArgumentException("An output PNG path is required.", nameof(outputPath));
            if (active != null && !active.Handle.IsFinished)
                throw new InvalidOperationException(
                    $"Map PNG export is already running for '{active.Handle.MapId}'. Wait for it to finish first.");

            M2DBase m2d = M2DBase.Instance;
            if (m2d == null)
                throw new InvalidOperationException("Enter the game world before exporting a map PNG.");

            string key = mapId.Trim();
            Map2d target = m2d.Get(key, true);
            if (target == null)
                throw new ArgumentException($"The game has no registered map with ID '{key}'.", nameof(mapId));

            string fullPath = Path.GetFullPath(outputPath.Trim());
            if (!string.Equals(Path.GetExtension(fullPath), ".png", StringComparison.OrdinalIgnoreCase))
                fullPath += ".png";

            MapPngExportOptions safeOptions = (options ?? new MapPngExportOptions()).CopyValidated();
            if (!safeOptions.Overwrite && File.Exists(fullPath))
                throw new IOException("The output PNG already exists: " + fullPath);

            var handle = new MapPngExport(key, fullPath);
            active = new Request
            {
                Owner = m2d,
                Target = target,
                Handle = handle,
                Options = safeOptions,
                WarmupLeft = safeOptions.WarmupFrames,
            };

            if (ReferenceEquals(m2d.curMap, target))
            {
                BeginWarmup(active);
            }
            else
            {
                if (!safeOptions.EnterMapIfNeeded)
                {
                    active = null;
                    throw new InvalidOperationException(
                        $"Map '{key}' is not current and EnterMapIfNeeded is disabled.");
                }
                if (m2d.isLoaderLoading())
                {
                    active = null;
                    throw new InvalidOperationException("The game is already loading map materials. Try the export again after the transition finishes.");
                }

                handle.SetStatus(MapPngExportStatus.LoadingMap);
                m2d.initMapMaterialASync(target, 2, false);
            }

            return handle;
        }

        static void BeginWarmup(Request request)
        {
            request.Handle.SetStatus(MapPngExportStatus.PreparingScene);
            if (request.WarmupLeft == 0) request.ReadyToRender = true;
        }

        /// <summary>游戏打开了一张地图（回调派发时 <c>changeMap</c> 已跑完）：目标成了当前地图就开始预热。</summary>
        static void OnMapOpened(object sender, MapOpenedCallbackData data)
        {
            Request request = active;
            if (request == null || request.Handle.IsFinished || request.Handle.Status != MapPngExportStatus.LoadingMap) return;
            if (ReferenceEquals(request.Owner.curMap, request.Target)) BeginWarmup(request);
        }

        /// <summary>当前地图换了：已经在目标图上预热、还没拍的导出就此失败。</summary>
        static void OnMapChanged(object sender, MapChangedCallbackData data)
        {
            Request request = active;
            if (request == null || request.Handle.IsFinished || request.Handle.Status == MapPngExportStatus.LoadingMap) return;
            if (!ReferenceEquals(request.Owner.curMap, request.Target))
                Fail(request, new InvalidOperationException("The active map changed before PNG capture began."));
        }

        /// <summary>由 <c>M2DBase.loadMapAsyncFinalize</c> 的补丁在加载队列清空时调用：原版这次没进目标图，就是放弃了它。</summary>
        internal static void OnLoadingFinished(M2DBase owner, Map2d entered)
        {
            Request request = active;
            if (request == null || request.Handle.IsFinished || request.Handle.Status != MapPngExportStatus.LoadingMap
                || !ReferenceEquals(request.Owner, owner) || ReferenceEquals(request.Target, entered)
                || ReferenceEquals(owner.curMap, request.Target)) return;

            Fail(request, new InvalidOperationException(
                $"The game stopped loading '{request.Target.key}' before entering it."));
        }

        /// <summary>由 <c>NelM2DBase.destruct</c> 的补丁调用：世界要卸载了。</summary>
        internal static void OnWorldDestructing(M2DBase owner)
        {
            Request request = active;
            if (request == null || request.Handle.IsFinished || !ReferenceEquals(request.Owner, owner)) return;
            Fail(request, new InvalidOperationException("The game world was unloaded during PNG export."));
        }

        /// <summary>进图后按帧数预热，让原版把场景画稳再拍。这是按帧计数的等待，不探测任何状态。</summary>
        internal static void Update()
        {
            Request request = active;
            if (request == null || request.Handle.IsFinished || request.ReadyToRender
                || request.Handle.Status != MapPngExportStatus.PreparingScene) return;

            if (request.WarmupLeft > 0)
            {
                request.WarmupLeft--;
                return;
            }

            request.ReadyToRender = true;
        }

        internal static void LateUpdate()
        {
            Request request = active;
            if (request == null || !request.ReadyToRender || request.Handle.IsFinished) return;

            try
            {
                if (!ReferenceEquals(M2DBase.Instance, request.Owner)
                    || !ReferenceEquals(request.Owner.curMap, request.Target))
                    throw new InvalidOperationException("The active map changed before the PNG render pass.");

                request.Handle.SetStatus(MapPngExportStatus.Rendering);
                MapPngCapture capture = MapPngRenderer.Capture(
                    request.Owner, request.Target, request.Options);

                string directory = Path.GetDirectoryName(request.Handle.OutputPath);
                if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
                if (!request.Options.Overwrite && File.Exists(request.Handle.OutputPath))
                    throw new IOException("The output PNG already exists: " + request.Handle.OutputPath);

                File.WriteAllBytes(request.Handle.OutputPath, capture.Png);
                request.Handle.Complete(capture.Width, capture.Height);
                active = null;
            }
            catch (Exception ex)
            {
                Fail(request, ex);
            }
        }

        internal static void Shutdown()
        {
            CLAPI.Game.Callbacks.MapOpened -= OnMapOpened;
            CLAPI.Game.Callbacks.MapChanged -= OnMapChanged;
            Request request = active;
            active = null;
            request?.Handle.Fail(new InvalidOperationException(
                "CradleLoader.Map shut down before the PNG export completed."));
        }

        static void Fail(Request request, Exception error)
        {
            if (ReferenceEquals(active, request)) active = null;
            request.Handle.Fail(error);
            CLAPI.Errors.Report(error, "CradleLoader.Map full-scene PNG export", typeof(MapPngExportRuntime).Assembly);
        }
    }
}
