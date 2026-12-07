using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using m2d;
using CradleLoader.DevConsole;
using CradleLoader.Map.Internal;
using UnityEngine;
using XX;

namespace CradleLoader.Map.Debugging
{
    /// <summary>IMGUI drawing of the Map debug page: the export page and the CMap debug page, using default-skinned controls.</summary>
    internal static class MapDebugPage
    {
        static readonly string[] Tabs = { "Map Export", "CMap Debug" };

        static M2MeshContainer cameraMeshes;
        static GameObject cameraCompositeObject;
        static int cameraCompositeIndex = -1;
        static Material cameraCompositeMaterial;
        static Material shadowFreeCameraCompositeMaterial;
        static Map2d cameraCompositeMap;

        static Vector2 mapScroll;
        static Vector2 layerScroll;
        static int tab;
        static string selectedKey;
        static string notice = "Ready.";
        static string exportMapId = string.Empty;
        static string exportPath = string.Empty;
        static bool exportEntities = true;
        static bool hideCameraBorderShadow;
        static float exportBoundsExpansionPercent = 20f;
        static MapPngExport exportJob;
        static Map2d analyzedLayerMap;
        static M2MapLayer[] analyzedLayers = Array.Empty<M2MapLayer>();
        static bool[] exportLayerEnabled = Array.Empty<bool>();
        static Vector2 connectionScroll;
        static Vector2 replacementScroll;

        /// <summary>On each OnGUI (called by <see cref="MapDebugOverlay"/>): changes the camera shadow only when "Remove main_rendered camera shadow" is checked on the Export page, otherwise returns; also applies while the window is closed.</summary>
        internal static void Tick()
        {
            if (!hideCameraBorderShadow)
                return;

            ApplyCameraBorderShadowSwitch();
        }

        static void DrawBody()
        {
            MapDebugSnapshot snapshot = MapRuntime.GetDebugSnapshot();
            InitializeFields(snapshot);
            int next = GUILayout.Toolbar(tab, Tabs);
            if (next != tab)
                DebugWindow.Later(() => tab = next);
            GUILayout.Space(6f);

            if (tab == 0) DrawExportPage();
            else DrawCmapDebugPage(snapshot);

            GUILayout.Space(5f);
            GUILayout.Label(notice ?? string.Empty);
        }

        /// <summary>Map page of the debug window.</summary>
        internal sealed class Tab : IDebugTab
        {
            public string Title => "Map";

            public bool Available => true;

            public void Shown() { }

            public void Hidden() { }

            public void Draw()
            {
                MapDebugRuntime.EnsureOverlay();
                DrawBody();
            }
        }

        static void DrawExportPage()
        {
            RefreshMapLayers();
            GUILayout.Label("Current map: " + (exportMapId ?? "(none)"));

            bool hideBorder = GUILayout.Toggle(
                hideCameraBorderShadow,
                "Remove main_rendered camera shadow");
            if (hideBorder != hideCameraBorderShadow)
                DebugWindow.Later(() =>
                {
                    hideCameraBorderShadow = hideBorder;
                    ApplyCameraBorderShadowSwitch();
                });

            GUILayout.BeginHorizontal();
            GUILayout.Label("Output PNG", GUILayout.Width(70f));
            DebugWindow.NameNext("map_export_path");
            exportPath = GUILayout.TextField(exportPath ?? string.Empty);
            if (GUILayout.Button("Default", GUILayout.Width(90f)))
            {
                string defaultPath = DefaultExportPath(exportMapId);
                DebugWindow.Later(() => exportPath = defaultPath);
            }
            GUILayout.EndHorizontal();

            exportEntities = GUILayout.Toggle(exportEntities, "Include player, NPCs and enemies");

            GUILayout.BeginHorizontal();
            GUILayout.Label("Expand bounds", GUILayout.Width(70f));
            exportBoundsExpansionPercent = GUILayout.HorizontalSlider(
                exportBoundsExpansionPercent, 0f, 100f, GUILayout.MinWidth(120f));
            exportBoundsExpansionPercent = Mathf.Round(exportBoundsExpansionPercent);
            GUILayout.Label($"{exportBoundsExpansionPercent:0}%", GUILayout.Width(45f));
            GUILayout.EndHorizontal();

            DrawMapLayers();

            GUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            GUILayout.Label(exportJob == null ? "" : exportJob.Status.ToString(), GUILayout.Width(100f));
            bool wasEnabled = GUI.enabled;
            GUI.enabled = wasEnabled
                && !string.IsNullOrWhiteSpace(exportMapId)
                && (exportJob == null || exportJob.IsFinished);
            if (GUILayout.Button("Export PNG", GUILayout.Width(100f))) DebugWindow.Later(StartPngExport);
            GUI.enabled = wasEnabled;
            GUILayout.EndHorizontal();
        }

        static void DrawCmapDebugPage(MapDebugSnapshot snapshot)
        {
            GUILayout.Label("Loaded CradleLoader.Map maps");
            mapScroll = GUILayout.BeginScrollView(mapScroll, GUILayout.Height(360f));
            if (snapshot.Maps.Count == 0)
            {
                GUILayout.Label("No generated .cmap is loaded in this session.");
            }
            else
            {
                foreach (MapDebugEntry entry in snapshot.Maps)
                {
                    GUILayout.BeginHorizontal();
                    bool selected = string.Equals(selectedKey, entry.Key, StringComparison.Ordinal);
                    bool picked = GUILayout.Toggle(selected, entry.Key, "Button");
                    if (picked != selected)
                    {
                        string key = entry.Key;
                        DebugWindow.Later(() => selectedKey = key);
                    }
                    GUILayout.Label(entry.IsCurrent ? "current" : entry.IsLoading ? "loading" : "", GUILayout.Width(55f));
                    GUILayout.EndHorizontal();
                }
            }
            GUILayout.EndScrollView();

            GUILayout.BeginHorizontal();
            MapDebugEntry selectedEntry = Selected(snapshot);
            bool oldEnabled = GUI.enabled;
            GUI.enabled = oldEnabled && selectedEntry != null && !selectedEntry.IsLoading;
            if (GUILayout.Button("Reload and enter")) DebugWindow.Later(() => Reload(selectedEntry));
            if (GUILayout.Button("Copy XML"))
            {
                string xml = selectedEntry.Xml;
                string xmlKey = selectedEntry.Key;
                DebugWindow.Later(() =>
                {
                    GUIUtility.systemCopyBuffer = xml;
                    notice = "XML copied for " + xmlKey + ".";
                });
            }
            GUI.enabled = oldEnabled;
            GUILayout.EndHorizontal();

            GUILayout.Space(8f);
            DrawConnections(snapshot);
            GUILayout.Space(8f);
            DrawReplacements(snapshot);
            GUILayout.Space(8f);
            DrawLines("Custom elements (" + snapshot.ElementKinds.Count + " kinds):", snapshot.ElementKinds,
                "No [CLMapElement] is registered.", ref elementKindScroll);
            DrawLines("Custom elements in this map (" + snapshot.LiveElements.Count + "):", snapshot.LiveElements,
                "None.", ref liveElementScroll);
            DrawLines("C# map events (" + snapshot.ScriptBindings.Count + "):", snapshot.ScriptBindings,
                "No [CLMapEvent] or MapAPI.Scripts.On binding.", ref scriptScroll);
        }

        static Vector2 elementKindScroll;
        static Vector2 liveElementScroll;
        static Vector2 scriptScroll;

        /// <summary>A title plus a fixed-height scroll list, one entry per line; shows <paramref name="empty"/> when empty.</summary>
        static void DrawLines(string title, IReadOnlyList<string> lines, string empty, ref Vector2 scroll)
        {
            GUILayout.Label(title);
            scroll = GUILayout.BeginScrollView(scroll, GUILayout.Height(120f));
            if (lines.Count == 0) GUILayout.Label(empty);
            foreach (string line in lines) GUILayout.Label(line);
            GUILayout.EndScrollView();
        }

        /// <summary>Replacement rules registered with [MapAPI.Replace], one per line.</summary>
        static void DrawReplacements(MapDebugSnapshot snapshot)
        {
            GUILayout.Label("Replacements (" + snapshot.Replacements.Count + "):");
            replacementScroll = GUILayout.BeginScrollView(replacementScroll, GUILayout.Height(160f));
            if (snapshot.Replacements.Count == 0)
            {
                GUILayout.Label("No map replacement is registered.");
            }
            foreach (MapDebugReplacement item in snapshot.Replacements)
            {
                string line = item.Key + "   owner: " + item.Owner + "   priority: " + item.Priority
                    + "   " + item.State + "   script: " + (item.ReplacesScript ? "yes" : "no");
                if (item.LastError != null)
                {
                    line += "   error: " + item.LastError;
                }
                GUILayout.Label(line);
            }
            GUILayout.EndScrollView();
        }

        /// <summary>Merged connection graph of [CLCmapConnections]: registered maps, whether installed in this world, directed routes, skipped links.</summary>
        static void DrawConnections(MapDebugSnapshot snapshot)
        {
            GUILayout.Label("Connections (.cmapc)");
            connectionScroll = GUILayout.BeginScrollView(connectionScroll, GUILayout.Height(200f));
            if (snapshot.Registrations.Count == 0)
            {
                GUILayout.Label("No [CLCmap] map is registered.");
            }
            foreach (MapDebugRegistration item in snapshot.Registrations)
            {
                GUILayout.Label(item.Key + "   owner: " + item.Owner + "   " + (item.Installed ? "installed in this world" : "not installed in this world"));
            }

            GUILayout.Label("Routes (" + snapshot.Routes.Count + "):");
            foreach (string route in snapshot.Routes)
            {
                GUILayout.Label("  " + route);
            }

            if (snapshot.SkippedLinks.Count > 0)
            {
                GUILayout.Label("Skipped links (" + snapshot.SkippedLinks.Count + "):");
                foreach (string note in snapshot.SkippedLinks)
                {
                    GUILayout.Label("  " + note);
                }
            }
            GUILayout.EndScrollView();
        }

        static void InitializeFields(MapDebugSnapshot snapshot)
        {
            string current = M2DBase.Instance?.curMap?.key;
            if (!string.Equals(exportMapId, current, StringComparison.Ordinal))
            {
                exportMapId = current;
                exportPath = string.IsNullOrWhiteSpace(current) ? string.Empty : DefaultExportPath(current);
            }
            if (string.IsNullOrWhiteSpace(selectedKey))
                selectedKey = snapshot.Maps.FirstOrDefault(item => item.IsCurrent)?.Key
                              ?? snapshot.Maps.FirstOrDefault()?.Key;
        }

        static void StartPngExport()
        {
            try
            {
                exportJob = MapAPI.ExportMapPng(
                    exportMapId,
                    exportPath,
                    new MapPngExportOptions
                    {
                        EnterMapIfNeeded = false,
                        IncludeEntities = exportEntities,
                        EnabledMapLayerIndices = EnabledLayerIndices(),
                        IncludeDarkOverlay = true,
                        BoundsExpansion = exportBoundsExpansionPercent * 0.01f,
                    });
                notice = "Export started for " + exportJob.MapId + ".";
                exportJob.Finished += result =>
                {
                    notice = result.Status == MapPngExportStatus.Completed
                        ? $"Saved {result.Width}x{result.Height}: {result.OutputPath}"
                        : "Export failed: " + result.Error?.Message;
                    exportPath = result.OutputPath;
                };
            }
            catch (Exception ex)
            {
                notice = "Export rejected: " + ex.Message;
            }
        }

        static void Reload(MapDebugEntry entry)
        {
            if (entry == null) return;
            try
            {
                MapTransition transition = MapRuntime.DebugReload(entry.Key);
                notice = "Reload started for " + entry.Key + ".";
                transition.Finished += result => notice = result.Status == MapTransitionStatus.Completed
                    ? "Reload completed: " + result.TargetKey + "."
                    : "Reload failed: " + result.Error?.Message;
            }
            catch (Exception ex)
            {
                notice = "Reload rejected: " + ex.Message;
            }
        }

        static MapDebugEntry Selected(MapDebugSnapshot snapshot)
        {
            MapDebugEntry entry = snapshot.Maps.FirstOrDefault(
                item => string.Equals(item.Key, selectedKey, StringComparison.Ordinal));
            if (entry != null) return entry;
            entry = snapshot.Maps.FirstOrDefault(item => item.IsCurrent) ?? snapshot.Maps.FirstOrDefault();
            selectedKey = entry?.Key;
            return entry;
        }

        static string DefaultExportPath(string mapId)
        {
            string safe = string.IsNullOrWhiteSpace(mapId) ? "map" : mapId.Trim();
            foreach (char invalid in Path.GetInvalidFileNameChars()) safe = safe.Replace(invalid, '_');
            return Path.GetFullPath(Path.Combine(Application.dataPath, "..", "CLCaptures", safe + ".png"));
        }

        static void ApplyCameraBorderShadowSwitch()
        {
            M2DBase world = M2DBase.Instance;
            Map2d currentMap = world?.curMap;
            if (!hideCameraBorderShadow || currentMap == null)
            {
                RestoreCameraComposite();
                return;
            }

            if (cameraCompositeMap != null && !ReferenceEquals(cameraCompositeMap, currentMap))
                RestoreCameraComposite();

            M2Camera camera = world.Cam;
            if (camera == null
                || !ReferenceEquals(camera.Md, currentMap)
                || !ReferenceEquals(camera.CurDgn, currentMap.Dgn))
            {
                RestoreCameraComposite();
                return;
            }
            M2MeshContainer meshes = camera.MMRD;
            int index = FindCameraMesh(meshes, "MpMMRD- main_rendered");
            if (meshes == null || index < 0)
            {
                RestoreCameraComposite();
                return;
            }

            GameObject compositeObject = meshes.GetGob(index);
            if (cameraMeshes != meshes
                || cameraCompositeIndex != index
                || cameraCompositeObject != compositeObject
                || (shadowFreeCameraCompositeMaterial != null
                    && meshes.getMaterial(index) != shadowFreeCameraCompositeMaterial))
            {
                RestoreCameraComposite();

                Material original = meshes.getMaterial(index);
                if (original == null
                    || original.shader == null
                    || original.shader.name != "M2d/ImageWithLight")
                    return;

                Shader noFadeShader = CameraCompositeShaderLoader.GetNoCameraFadeShader();
                if (noFadeShader == null)
                {
                    notice = "Camera shadow shader could not be loaded.";
                    return;
                }

                cameraMeshes = meshes;
                cameraCompositeObject = compositeObject;
                cameraCompositeIndex = index;
                cameraCompositeMaterial = original;
                cameraCompositeMap = currentMap;
                shadowFreeCameraCompositeMaterial = new Material(noFadeShader)
                {
                    name = "CradleLoader.Map Shadow-Free Camera Composite",
                    hideFlags = HideFlags.HideAndDontSave
                };
                shadowFreeCameraCompositeMaterial.CopyPropertiesFromMaterial(original);
                meshes.setMaterial(index, shadowFreeCameraCompositeMaterial);
            }

            // DungeonBright updates the vanilla materials with lighting and weather.
            // These properties are synced to the replacement shader material here.
            if (cameraCompositeMap == null
                || !ReferenceEquals(cameraCompositeMap, currentMap)
                || shadowFreeCameraCompositeMaterial == null
                || cameraCompositeMaterial == null)
            {
                RestoreCameraComposite();
                return;
            }

            shadowFreeCameraCompositeMaterial.CopyPropertiesFromMaterial(cameraCompositeMaterial);
            if (meshes.getMaterial(index) != shadowFreeCameraCompositeMaterial)
                meshes.setMaterial(index, shadowFreeCameraCompositeMaterial);
        }

        static int FindCameraMesh(M2MeshContainer meshes, string name)
        {
            if (meshes == null) return -1;
            for (int i = 0; i < meshes.Length; i++)
            {
                GameObject target = meshes.GetGob(i);
                if (target != null && target.name == name) return i;
            }
            return -1;
        }

        static void RestoreCameraComposite()
        {
            if (cameraMeshes != null
                && cameraCompositeIndex >= 0
                && cameraCompositeIndex < cameraMeshes.Length
                && cameraCompositeObject != null
                && cameraMeshes.GetGob(cameraCompositeIndex) == cameraCompositeObject
                && cameraMeshes.getMaterial(cameraCompositeIndex) == shadowFreeCameraCompositeMaterial
                && cameraCompositeMaterial != null)
                cameraMeshes.setMaterial(cameraCompositeIndex, cameraCompositeMaterial);

            if (shadowFreeCameraCompositeMaterial != null)
                UnityEngine.Object.Destroy(shadowFreeCameraCompositeMaterial);

            cameraMeshes = null;
            cameraCompositeObject = null;
            cameraCompositeIndex = -1;
            cameraCompositeMaterial = null;
            shadowFreeCameraCompositeMaterial = null;
            cameraCompositeMap = null;
        }

        static void RefreshMapLayers()
        {
            Map2d current = M2DBase.Instance?.curMap;
            M2MapLayer[] currentLayers = current?.getLayerArray() ?? Array.Empty<M2MapLayer>();
            if (ReferenceEquals(analyzedLayerMap, current)
                && analyzedLayers.Length == currentLayers.Length)
            {
                bool unchanged = true;
                for (int i = 0; i < currentLayers.Length; i++)
                    if (!ReferenceEquals(analyzedLayers[i], currentLayers[i]))
                    {
                        unchanged = false;
                        break;
                    }
                if (unchanged) return;
            }

            analyzedLayerMap = current;
            analyzedLayers = currentLayers;
            exportLayerEnabled = new bool[analyzedLayers.Length];
            for (int i = 0; i < analyzedLayers.Length; i++)
                exportLayerEnabled[i] = analyzedLayers[i] != null && analyzedLayers[i].visible;
            layerScroll = Vector2.zero;
        }

        static void DrawMapLayers()
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label("Map layers", GUILayout.Width(70f));
            bool oldEnabled = GUI.enabled;
            GUI.enabled = oldEnabled && analyzedLayers.Length != 0;
            if (GUILayout.Button("All", GUILayout.Width(48f)))
                DebugWindow.Later(() => SetAllLayers(true));
            if (GUILayout.Button("None", GUILayout.Width(48f)))
                DebugWindow.Later(() => SetAllLayers(false));
            GUI.enabled = oldEnabled;
            GUILayout.EndHorizontal();

            layerScroll = GUILayout.BeginScrollView(layerScroll, GUILayout.Height(120f));
            if (analyzedLayers.Length == 0)
            {
                GUILayout.Label("No active map layers.");
            }
            else
            {
                for (int i = 0; i < analyzedLayers.Length; i++)
                {
                    M2MapLayer layer = analyzedLayers[i];
                    string name = layer == null || string.IsNullOrEmpty(layer.name)
                        ? "(unnamed)"
                        : layer.name;
                    exportLayerEnabled[i] = GUILayout.Toggle(
                        exportLayerEnabled[i], $"[{i}] {name}");
                }
            }
            GUILayout.EndScrollView();
        }

        static void SetAllLayers(bool enabled)
        {
            for (int i = 0; i < exportLayerEnabled.Length; i++) exportLayerEnabled[i] = enabled;
        }

        static int[] EnabledLayerIndices()
        {
            var enabled = new List<int>(exportLayerEnabled.Length);
            for (int i = 0; i < exportLayerEnabled.Length; i++)
                if (exportLayerEnabled[i]) enabled.Add(i);
            return enabled.ToArray();
        }

    }
}
