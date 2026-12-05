using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using m2d;
using CradleLoader.DevConsole;
using CradleLoader.Map.Internal;
using UnityEngine;
using XX;

namespace CradleLoader.Map.Debugging
{
    /// <summary>Minimal, default-skin IMGUI controls for map reload and PNG export.</summary>
    internal static class MapDebugPage
    {
        const BindingFlags InstancePrivate = BindingFlags.Instance | BindingFlags.NonPublic;
        static readonly string[] Tabs = { "Map Export", "CMap Debug" };

        static readonly FieldInfo CameraMeshes = typeof(M2Camera).GetField("MMRD", InstancePrivate)
            ?? throw new MissingFieldException(typeof(M2Camera).FullName, "MMRD");
        static readonly FieldInfo ActiveCameraMap = typeof(M2Camera).GetField("Md", InstancePrivate)
            ?? throw new MissingFieldException(typeof(M2Camera).FullName, "Md");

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

        /// <summary>每次 OnGUI（由 <see cref="MapDebugOverlay"/> 调用）：按 Export 页的开关改相机阴影，窗口关着时也生效。</summary>
        internal static void Tick() => ApplyCameraBorderShadowSwitch();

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

        /// <summary>调试窗口的 Map 页。</summary>
        internal sealed class Tab : IDebugTab
        {
            public string Title => "Map";

            public bool Available => MapDebugRuntime.IsEnabled;

            public void Shown() { }

            public void Hidden() { }

            public void Draw() => DrawBody();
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
                || !ReferenceEquals(ActiveCameraMap.GetValue(camera), currentMap)
                || !ReferenceEquals(camera.CurDgn, currentMap.Dgn))
            {
                RestoreCameraComposite();
                return;
            }
            M2MeshContainer meshes = camera == null
                ? null
                : CameraMeshes.GetValue(camera) as M2MeshContainer;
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

            // DungeonBright keeps updating the original material as lighting/weather changes.
            // Mirror those property values while retaining our replacement shader.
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
