using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using m2d;
using CradleLoader.Map.Authoring;
using CradleLoader.Map.Debugging;

namespace CradleLoader.Map.Internal
{
    /// <summary>主线程上的地图转场与 .cmap 所有权账本。</summary>
    internal static class MapRuntime
    {
        sealed class PendingTransition
        {
            internal PendingTransition(MapTransition transition, M2DBase owner, Map2d target)
            {
                Transition = transition;
                Owner = owner;
                Target = target;
            }

            internal MapTransition Transition { get; }
            internal M2DBase Owner { get; }
            internal Map2d Target { get; }
        }

        sealed class OwnedMap
        {
            internal Assembly Owner;
            internal string SourceXml;
            internal CmapDocument Document;
        }

        static readonly List<PendingTransition> Pending = new();
        static readonly Dictionary<string, OwnedMap> Owned = new(StringComparer.Ordinal);
        // 本世界已安装的 .cmap，世界卸载时清空。
        static readonly HashSet<string> installedThisWorld = new(StringComparer.Ordinal);
        static int mainThreadId;
        static string lastActivity = "No .cmap activity in this session.";

        internal static void Initialize()
        {
            mainThreadId = Thread.CurrentThread.ManagedThreadId;
            CLAPI.Game.Callbacks.MapChanged += OnMapChanged;
            MapPngExportRuntime.Initialize();
        }

        internal static LiveMap GetCurrent()
        {
            try
            {
                Map2d map = M2DBase.Instance?.curMap;
                return map == null ? null : new LiveMap(map);
            }
            catch (Exception)
            {
                return null;
            }
        }

        internal static MapTransition CreateAndEnter(MapDraft draft)
        {
            EnsureMainThread();
            M2DBase m2d = M2DBase.Instance;
            if (m2d == null)
            {
                throw new InvalidOperationException("Enter the game world before creating and entering a map.");
            }

            byte[] body = TmapWriter.Build(draft, m2d);
            var maps = m2d.getMapObject();
            if (maps.Get(draft.Key) != null)
            {
                throw new InvalidOperationException($"Map key is already registered in this game session: {draft.Key}.");
            }

            string path = MapPersistence.PersistNew(draft.Key, body);
            var target = new Map2d(m2d, draft.Key, false);
            try
            {
                maps.Add(draft.Key, target);
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException(
                    $"The map was persisted, but could not be registered in this game session: {draft.Key}.", ex);
            }
            var transition = new MapTransition(draft.Key, path);

            try
            {
                BeginLoad(m2d, target);
                Pending.Add(new PendingTransition(transition, m2d, target));
            }
            catch (Exception ex)
            {
                maps.Remove(draft.Key);
                transition.Fail(ex);
                throw new InvalidOperationException(
                    $"The map was persisted, but the game refused to start loading it: {draft.Key}.", ex);
            }

            return transition;
        }

        internal static MapTransition LoadAndEnterCmap(CmapDocument document, Type ownerType, string sourceXml)
        {
            EnsureMainThread();
            if (document == null) throw new ArgumentNullException(nameof(document));
            if (ownerType == null) throw new ArgumentNullException(nameof(ownerType));

            Assembly owner = ownerType.Assembly;
            CheckOwner(document.Key, owner);
            RequireNotLoading(document.Key);

            M2DBase m2d = RequireWorld();
            string path = Install(m2d, document, owner, sourceXml ?? document.ToXml());
            MapTransition transition = Enter(m2d, document.Key, path);
            lastActivity = $"Loading {document.Key} from .cmap.";
            return transition;
        }

        /// <summary>
        /// 世界就绪（<c>NelM2DBase.LoadAfter</c> 之后、第一张图进入之前）：安装连接图涉及的登记图，只装不进。
        /// 大地图列表已在 <c>M2DInitializeLoader.LoadMapList</c> 里填好，<c>WM</c> 已创建。
        /// </summary>
        internal static void OnWorldReady(M2DBase m2d)
        {
            EnsureMainThread();
            installedThisWorld.Clear();
            foreach (string key in MapRegistry.ConnectedMapKeys())
            {
                MapRegistry.Registered registered = MapRegistry.Find(key);
                if (registered == null) continue;
                try
                {
                    Install(m2d, registered.Document, registered.Owner, registered.Xml);
                }
                catch (Exception ex)
                {
                    CLAPI.Errors.Report(ex, $"CradleLoader.Map installing connected map '{key}'");
                }
            }
        }

        internal static bool IsInstalledThisWorld(string key) => installedThisWorld.Contains(key);

        /// <summary>
        /// 代码发起的换图：开始异步加载，并让 SceneGame 进入"换图中"（同原版 PlayerCheckPoint 回检查点的写法）。
        /// 必须设 <c>transferring_game_stopping</c>，否则 M2DBase.loadMapAsync 在锁定异步加载时直接返回，换图不推进。
        /// </summary>
        internal static void BeginLoad(M2DBase m2d, Map2d target)
        {
            m2d.initMapMaterialASync(target, 2, false);
            m2d.transferring_game_stopping = true;
        }

        static M2DBase RequireWorld()
        {
            M2DBase m2d = M2DBase.Instance;
            if (m2d == null)
                throw new InvalidOperationException("Enter the game world before loading a .cmap.");
            return m2d;
        }

        static void RequireNotLoading(string key)
        {
            if (Pending.Any(item => item.Transition.TargetKey == key))
                throw new InvalidOperationException($"Map '{key}' is already being loaded.");
        }

        static void CheckOwner(string key, Assembly owner)
        {
            if (Owned.TryGetValue(key, out OwnedMap existingOwner) && existingOwner.Owner != owner)
                throw new InvalidOperationException(
                    $"The .cmap key '{key}' is already owned by {existingOwner.Owner.GetName().Name}.");

            MapRegistry.Registered registered = MapRegistry.Find(key);
            if (registered != null && registered.Owner != owner)
                throw new InvalidOperationException(
                    $"The .cmap key '{key}' is registered by {registered.Owner.GetName().Name}.");
        }

        /// <summary>
        /// 安装：复制文档、对连接图里从本图出发的门写 goto/jump_at、登记模组图片、编译、写盘，然后换成新的 Map2d。
        /// 不开始异步加载，也不进图。返回写出的 TMAP 路径。
        /// </summary>
        static string Install(M2DBase m2d, CmapDocument document, Assembly owner, string xml)
        {
            string key = document.Key;
            CmapDocument copy = CmapDocument.Parse(document.ToXml(), key + ".cmap");
            MapRegistry.Connections.ApplyDoors(copy);
            MapCustomImages.Apply(m2d, copy, owner);

            MapDraft draft = CmapCompiler.Compile(copy);
            byte[] body = TmapWriter.Build(draft, m2d);
            string path = MapPersistence.PersistOwned(key, body);
            MapPersistence.PersistOwnedScript(key, copy.Script);

            RebuildMapObject(m2d, key);

            Owned[key] = new OwnedMap
            {
                Owner = owner,
                SourceXml = xml,
                Document = CmapDocument.Parse(xml, key + ".cmap"),
            };
            installedThisWorld.Add(key);
            return path;
        }

        /// <summary>
        /// 丢掉 <paramref name="key"/> 的 Map2d 并换成新对象，下次读取时重新读本体和脚本。
        /// 当前图被换掉时先 <c>changeMap(null)</c>。
        /// </summary>
        internal static void RebuildMapObject(M2DBase m2d, string key)
        {
            var maps = m2d.getMapObject();
            Map2d old = maps.Get(key);
            // 整张换掉，避免沿用旧 Map2d 的运行时池和标记点状态。
            if (old != null)
            {
                if (ReferenceEquals(m2d.curMap, old))
                    m2d.changeMap(null);
                old.close(false, true);
                maps.Remove(key);
            }
            maps.Add(key, new Map2d(m2d, key, false));
        }

        static MapTransition Enter(M2DBase m2d, string key, string path)
        {
            var maps = m2d.getMapObject();
            Map2d target = maps.Get(key);
            var transition = new MapTransition(key, path);
            try
            {
                BeginLoad(m2d, target);
                Pending.Add(new PendingTransition(transition, m2d, target));
                return transition;
            }
            catch (Exception ex)
            {
                maps.Remove(key);
                transition.Fail(ex);
                throw new InvalidOperationException($"The game refused to reload .cmap '{key}'.", ex);
            }
        }

        internal static void Update()
        {
            MapPreviewQueue.Drain();
        }

        /// <summary>
        /// 打开了一张地图。<c>MapChanged</c> 是在原版切图流程中间同步发的，玩家还没落位；
        /// 收尾排到 CradleLoader 的下一次每帧派发，那时 <c>changeMap</c> 已经跑完。
        /// </summary>
        static void OnMapChanged(object sender, CradleLoader.API.MapChangedEventArgs data)
        {
            if (data.Current != null)
            {
                CradleLoader.Infra.CallbackRuntime.Enqueue(CompletePendingTransitions);
            }
        }

        static void CompletePendingTransitions()
        {
            for (int i = Pending.Count - 1; i >= 0; i--)
            {
                // 上一轮的回调可能增删了队列，下标要重新核对。
                if (i >= Pending.Count) continue;
                PendingTransition item = Pending[i];
                if (!ReferenceEquals(item.Owner.curMap, item.Target))
                {
                    continue;
                }

                // 先出队再通知：Complete 会同步触发 Finished 回调，回调里若又对同一张图发起加载，
                // RequireNotLoading 看到的队列里必须已经没有它，否则会被误拒。
                Pending.RemoveAt(i);
                try
                {
                    // 沿用原版换图的回退逻辑，把玩家放到目标图的默认位置。
                    item.Target.getKeyPr()?.setToDefaultPosition(false, item.Target);
                }
                catch (Exception ex)
                {
                    lastActivity = $"Loading {item.Transition.TargetKey} failed: {ex.Message}";
                    item.Transition.Fail(ex);
                    CLAPI.Errors.Report(ex, "CradleLoader.Map transition completion");
                    continue;
                }

                lastActivity = $"Entered {item.Transition.TargetKey}; full map instance is ready.";
                item.Transition.Complete();
            }
        }

        /// <summary>
        /// 由 <c>M2DBase.loadMapAsyncFinalize</c> 的补丁在加载队列清空的那一刻调用：<paramref name="entered"/> 是原版这次要进的图，
        /// 同一个世界里其余还在等的目标都被原版丢下了（只进最新的那张，或者根本没有要进的）。
        /// </summary>
        internal static void OnLoadingFinished(M2DBase owner, Map2d entered)
        {
            for (int i = Pending.Count - 1; i >= 0; i--)
            {
                if (i >= Pending.Count) continue;
                PendingTransition item = Pending[i];
                if (!ReferenceEquals(item.Owner, owner)
                    || ReferenceEquals(item.Target, entered)
                    || ReferenceEquals(owner.curMap, item.Target))
                {
                    continue;
                }

                Fail(i, new InvalidOperationException(
                    $"The game stopped loading the target map before entering it: {item.Transition.TargetKey}."));
            }

        }

        /// <summary>由 <c>NelM2DBase.destruct</c> 的补丁调用：这个世界要卸载了，还在等的转场全部失败。</summary>
        internal static void OnWorldDestructing(M2DBase owner)
        {
            for (int i = Pending.Count - 1; i >= 0; i--)
            {
                if (i >= Pending.Count) continue;
                if (ReferenceEquals(Pending[i].Owner, owner))
                {
                    Fail(i, new InvalidOperationException("The game world was unloaded during the map transition."));
                }
            }
            installedThisWorld.Clear();
            MapReplaceRegistry.OnWorldDestructing();
            MapCustomImages.OnWorldDestructing(owner);
        }

        internal static void EnsureMainThread()
        {
            int current = Thread.CurrentThread.ManagedThreadId;
            if (mainThreadId == 0)
            {
                mainThreadId = current;
            }
            if (mainThreadId != current)
            {
                throw new InvalidOperationException("CradleLoader.Map mutations must run on the Unity main thread.");
            }
        }

        // 和 CompletePendingTransitions 一样先出队再通知，回调里看到的队列已经不含这一项。
        static void Fail(int index, Exception error)
        {
            PendingTransition item = Pending[index];
            Pending.RemoveAt(index);
            lastActivity = $"Loading {item.Transition.TargetKey} failed: {error.Message}";
            item.Transition.Fail(error);
        }

        internal static MapDebugSnapshot GetDebugSnapshot()
        {
            EnsureMainThread();
            string current = M2DBase.Instance?.curMap?.key;
            MapDebugEntry[] maps = Owned
                .OrderBy(pair => pair.Key, StringComparer.Ordinal)
                .Select(pair => new MapDebugEntry
                {
                    Key = pair.Key,
                    Owner = pair.Value.Owner.GetName().Name,
                    Xml = pair.Value.SourceXml,
                    Document = pair.Value.Document,
                    IsCurrent = string.Equals(pair.Key, current, StringComparison.Ordinal),
                    IsLoading = Pending.Any(item => item.Transition.TargetKey == pair.Key),
                })
                .ToArray();
            return new MapDebugSnapshot
            {
                CurrentKey = current,
                Activity = lastActivity,
                CapturedAt = DateTime.Now,
                Maps = maps,
                Registrations = MapRegistry.Maps
                    .Select(r => new MapDebugRegistration
                    {
                        Key = r.Key,
                        Owner = r.Owner.GetName().Name,
                        Installed = installedThisWorld.Contains(r.Key),
                    })
                    .ToArray(),
                Routes = MapRegistry.Connections.Routes()
                    .Select(r => r.Map + "/" + r.Lp + " -> " + r.ToMap + "/" + r.ToLp)
                    .ToArray(),
                SkippedLinks = MapRegistry.SkippedLinks.ToArray(),
                Replacements = MapReplaceRegistry.Snapshot()
                    .Select(r => new MapDebugReplacement
                    {
                        Key = r.Key,
                        Owner = r.Owner,
                        Priority = r.Priority,
                        State = r.IsDisposed ? "Disposed" : r.IsActive ? "Active" : "Shadowed",
                        ReplacesScript = r.ReplacesScript,
                        LastError = r.LastError,
                    })
                    .ToArray(),
                ElementKinds = Elements.MapElementRegistry.Registered
                    .Select(r => r.Prefix + "   " + r.DisplayName + "   (" + r.ModName + ")")
                    .ToArray(),
                LiveElements = (M2DBase.Instance?.curMap is Map2d entered
                        ? Elements.MapElementRegistry.LiveElements(entered)
                        : Array.Empty<Elements.MapElement>())
                    .Select(e => e.LayerName + "/" + e.Key + "   " + e.GetType().Name + (e.IsPlayerInside ? "   player inside" : ""))
                    .ToArray(),
                ScriptBindings = Scripts.MapScripts.Bindings
                    .Select(b => b.MapKey + "   " + b.Trigger + (b.LpKey != null ? " " + b.LpKey : "") + "   owner: " + b.Owner
                        + "   hits: " + b.HitCount + (b.LastError != null ? "   error: " + b.LastError : ""))
                    .ToArray(),
            };
        }

        internal static MapTransition DebugReload(string key)
        {
            EnsureMainThread();
            if (!Owned.TryGetValue(key, out OwnedMap owned))
                throw new InvalidOperationException($".cmap is not loaded through CradleLoader.Map: {key}.");
            RequireNotLoading(key);
            M2DBase m2d = RequireWorld();
            string path = Install(m2d, owned.Document, owned.Owner, owned.SourceXml);
            MapTransition transition = Enter(m2d, key, path);
            lastActivity = $"The debug window requested a full reload for {key}.";
            return transition;
        }
    }
}
