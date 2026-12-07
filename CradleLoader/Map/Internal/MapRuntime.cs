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
    /// <summary>Main-thread ledger of map transitions and .cmap ownership.</summary>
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
        // .cmap files installed in this world; cleared when the world unloads.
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
        /// World ready (after <c>NelM2DBase.LoadAfter</c>, before the first map is entered): installs the registered maps used by the connection graph, without entering them.
        /// The big map list is already filled in <c>M2DInitializeLoader.LoadMapList</c>, and <c>WM</c> has been created.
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
        /// Map change started by code: starts async loading and puts SceneGame into "changing map" (the same way vanilla PlayerCheckPoint returns to a checkpoint).
        /// <c>transferring_game_stopping</c> must be set, otherwise M2DBase.loadMapAsync returns immediately while async loading is locked and the map change never progresses.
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
        /// Install: copies the document, writes goto/jump_at for doors in the connection graph that start from this map, registers mod images, compiles, writes to disk, then swaps in a new Map2d.
        /// Does not start async loading or enter the map. Returns the path of the written TMAP.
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
        /// Drops the Map2d of <paramref name="key"/> and swaps in a new object, so the map body and script are reread next time.
        /// If the current map is replaced, <c>changeMap(null)</c> is called first.
        /// </summary>
        internal static void RebuildMapObject(M2DBase m2d, string key)
        {
            var maps = m2d.getMapObject();
            Map2d old = maps.Get(key);
            // Replace the whole object, so the old Map2d's runtime pools and marker state are not carried over.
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

        /// <summary>
        /// A map was opened. <c>MapChanged</c> fires synchronously in the middle of the vanilla map change, before the player is placed;
        /// finishing is queued for CradleLoader's next per-frame dispatch, when <c>changeMap</c> has finished.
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
                // Callbacks of the previous round may have added or removed queue entries, so recheck the index.
                if (i >= Pending.Count) continue;
                PendingTransition item = Pending[i];
                if (!ReferenceEquals(item.Owner.curMap, item.Target))
                {
                    continue;
                }

                // Dequeue before notifying: Complete fires the Finished callback synchronously, and if the callback starts loading the same map again,
                // RequireNotLoading must not see it in the queue, or it would be wrongly rejected.
                Pending.RemoveAt(i);
                try
                {
                    // Use the vanilla map change fallback and put the player at the target map's default position.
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
        /// Called by the <c>M2DBase.loadMapAsyncFinalize</c> patch when the load queue empties: <paramref name="entered"/> is the map vanilla enters this time;
        /// other targets still waiting in the same world were dropped by vanilla (it only enters the newest one, or none at all).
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

        /// <summary>Called by the <c>NelM2DBase.destruct</c> patch: this world is unloading, and all pending transitions fail.</summary>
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

        // As in CompletePendingTransitions, dequeue before notifying, so callbacks see a queue without this entry.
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
