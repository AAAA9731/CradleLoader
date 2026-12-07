using System;
using System.Collections.Generic;
using System.Globalization;
using CradleLoader.DevConsole;
using CradleLoader.Particles.Effects;
using UnityEngine;
using XX;
using m2d;

namespace CradleLoader.Particles.Debugging
{
    /// <summary>Particles tab of the debug window: lists the .ceffect files registered by loaded mods, previews their sections in an isolated offscreen view, and shows the source.</summary>
    internal static class CEffectDebugPage
    {
        private const float ReplayDelaySeconds = 0.6f;

        private static readonly string[] Tabs = { "Preview", "Source" };

        private static GameObject _host;
        private static bool _stylesReady;
        private static bool _open; // whether the Particles tab is visible (console open and this tab selected)
        private static Vector2 _fileScroll;
        private static Vector2 _definitionScroll;
        private static Vector2 _sourceScroll;
        private static int _tab;
        private static int _selectedFile;
        private static int _selectedSection;
        private static string _notice = string.Empty;
        private static string _x = "0";
        private static string _y = "0";
        private static string _z = "0";
        private static string _time = "240";
        private static float _zoom = 1f;
        private static bool _loopPreview = true;
        private static bool _loopArmed;
        private static bool _loopObservedActive;
        private static float _replayAt = -1f;

        /// <summary>Height of the file list and right panel: window height minus 86, at least 120.</summary>
        private static float PanelHeight => Mathf.Max(120f, DebugWindow.Height - 86f);

        /// <summary>Called when the Particles tab becomes visible: shows the isolated preview.</summary>
        private static void OnTabShown()
        {
            if (_open)
                return;
            _open = true;
            EnsureHost();
            CEffectPreviewRenderer.Instance?.SetVisible(true);
        }

        /// <summary>Called when the Particles tab is hidden (another tab selected or the console closed): stops the preview and hides its rendering.</summary>
        private static void OnTabHidden()
        {
            if (!_open)
                return;
            StopPreview();
            CEffectPreviewRenderer.Instance?.SetVisible(false);
            _open = false;
        }

        private static void StopPreview()
        {
            _loopArmed = false;
            _loopObservedActive = false;
            _replayAt = -1f;
            CLAPI.Errors.Guard(
                () => CEffectPreviewRenderer.Instance?.Stop(),
                "stopping .ceffect debug preview");
        }

        /// <summary>With Loop on, replays the effect 0.6 seconds (ReplayDelaySeconds) after it ends naturally.</summary>
        internal static void Tick()
        {
            if (!_open || !_loopPreview || !_loopArmed)
                return;

            CEffectPreviewRenderer preview = CEffectPreviewRenderer.Instance;
            if (preview == null)
                return;
            if (preview.IsPlaying)
            {
                _loopObservedActive = true;
                _replayAt = -1f;
                return;
            }
            if (!_loopObservedActive)
                return;
            if (_replayAt < 0f)
            {
                _replayAt = Time.unscaledTime + ReplayDelaySeconds;
                return;
            }
            if (Time.unscaledTime < _replayAt)
                return;

            _loopArmed = false;
            PlaySelected();
        }

        private static void DrawBody()
        {
            EnsureStyles();
            IReadOnlyList<CEffectDebugDocument> documents = CEffectDebugCatalog.Documents;

            GUILayout.BeginHorizontal();
            if (!EffectFileRegistry.Instance.IsSealed)
                GUILayout.Label("The .ceffect files could not be registered; see the BepInEx log.", Styles.Warning);
            else if (documents.Count == 0)
                GUILayout.Label("No loaded mod registers a .ceffect file. Add one to a mod project and restart the game.", Styles.Warning);
            else
                GUILayout.Label($"{documents.Count} .ceffect file(s) from loaded mods", Styles.Dim);
            GUILayout.FlexibleSpace();
            int next = GUILayout.Toolbar(_tab, Tabs, Styles.Button, GUILayout.Width(220f));
            if (next != _tab)
                DebugWindow.Later(() => _tab = next);
            GUILayout.EndHorizontal();

            GUILayout.Space(4f);
            GUILayout.BeginHorizontal();
            DrawFiles(documents);
            GUILayout.Space(6f);
            if (_tab == 0)
                DrawPreview(documents);
            else
                DrawSource(documents);
            GUILayout.EndHorizontal();

            GUILayout.Space(5f);
            DrawFooter();
        }

        private static void DrawFiles(IReadOnlyList<CEffectDebugDocument> documents)
        {
            GUILayout.BeginVertical(Styles.Panel, GUILayout.Width(245f), GUILayout.Height(PanelHeight));
            GUILayout.Label("Files", Styles.Header);
            _fileScroll = GUILayout.BeginScrollView(_fileScroll);
            for (int i = 0; i < documents.Count; i++)
            {
                CEffectDebugDocument document = documents[i];
                GUIStyle style = i == _selectedFile ? Styles.SelectedButton : Styles.Button;
                if (GUILayout.Button(document.VirtualName + CEffectSyntax.Extension, style))
                {
                    int file = i;
                    DebugWindow.Later(() =>
                    {
                        _selectedFile = file;
                        _selectedSection = 0;
                        _sourceScroll = Vector2.zero;
                    });
                }
                GUILayout.Label($"{document.Sections.Count} definitions · {document.Owner}", Styles.Dim);
            }
            GUILayout.EndScrollView();
            GUILayout.EndVertical();
        }

        private static void DrawPreview(IReadOnlyList<CEffectDebugDocument> documents)
        {
            GUILayout.BeginVertical(Styles.Panel, GUILayout.ExpandWidth(true), GUILayout.Height(PanelHeight));
            CEffectDebugDocument document = SelectedDocument(documents);
            if (document == null)
            {
                GUILayout.Label("Nothing to preview.", Styles.Dim);
                GUILayout.EndVertical();
                return;
            }

            DrawDefinitions(document);

            GUILayout.Space(5f);
            GUILayout.BeginHorizontal();
            GUILayout.Label("Isolated preview", Styles.Header);
            GUILayout.FlexibleSpace();
            GUILayout.Label("Rendered off-screen — the map is not modified", Styles.Dim);
            GUILayout.EndHorizontal();
            DrawPreviewCanvas();

            GUILayout.Space(5f);
            GUILayout.Label("Local preview controls", Styles.Header);
            GUILayout.BeginHorizontal();
            Field("X", ref _x, 16f);
            Field("Y", ref _y, 16f);
            Field("Z", ref _z, 16f);
            Field("Life(fr)", ref _time, 48f);
            GUILayout.Label("Zoom", Styles.Dim, GUILayout.Width(38f));
            _zoom = GUILayout.HorizontalSlider(_zoom, 0.25f, 4f, GUILayout.Width(105f));
            GUILayout.Label(_zoom.ToString("0.00", CultureInfo.InvariantCulture) + "×", Styles.Dim, GUILayout.Width(42f));
            CEffectPreviewRenderer.Instance?.SetZoom(_zoom);
            GUILayout.EndHorizontal();

            DrawPlaybackControls(documents);
            GUILayout.EndVertical();
        }

        private static void DrawDefinitions(CEffectDebugDocument document)
        {
            GUILayout.Label("Definitions", Styles.Header);
            _definitionScroll = GUILayout.BeginScrollView(_definitionScroll, GUILayout.Height(112f));
            for (int i = 0; i < document.Sections.Count; i++)
            {
                CEffectSection section = document.Sections[i];
                GUILayout.BeginHorizontal();
                GUILayout.Label(section.Label, Styles.Kind, GUILayout.Width(72f));
                GUIStyle style = i == _selectedSection ? Styles.SelectedButton : Styles.Button;
                if (GUILayout.Button(section.Key, style))
                {
                    int picked = i;
                    DebugWindow.Later(() => _selectedSection = picked);
                }
                GUILayout.Label("line " + section.Line, Styles.Dim, GUILayout.Width(70f));
                GUILayout.EndHorizontal();
            }
            if (document.Sections.Count == 0)
                GUILayout.Label("This file contains no recognised section headers.", Styles.Warning);
            GUILayout.EndScrollView();
        }

        private static void DrawPlaybackControls(IReadOnlyList<CEffectDebugDocument> documents)
        {
            GUILayout.BeginHorizontal();
            GUI.enabled = SelectedSection(documents) != null && CanPreview();
            if (GUILayout.Button("Play / restart", Styles.PrimaryButton, GUILayout.Width(140f)))
                DebugWindow.Later(PlaySelected);
            GUI.enabled = true;
            if (GUILayout.Button("Stop", Styles.Button, GUILayout.Width(90f)))
                DebugWindow.Later(() =>
                {
                    StopPreview();
                    _notice = "Preview stopped.";
                });
            bool loop = GUILayout.Toggle(_loopPreview, "Loop", Styles.Toggle, GUILayout.Width(62f));
            if (loop != _loopPreview)
                DebugWindow.Later(() =>
                {
                    _loopPreview = loop;
                    _loopArmed = loop && CEffectPreviewRenderer.Instance?.IsPlaying == true;
                    _loopObservedActive = _loopArmed;
                    _replayAt = -1f;
                });
            GUILayout.EndHorizontal();
        }

        private static void DrawPreviewCanvas()
        {
            float height = Mathf.Max(170f, DebugWindow.Height - 390f);
            Rect rect = GUILayoutUtility.GetRect(200f, height, GUILayout.ExpandWidth(true));
            GUI.Box(rect, GUIContent.none, Styles.PreviewCanvas);

            Texture texture = CEffectPreviewRenderer.Instance?.Texture;
            if (texture != null)
                GUI.DrawTexture(rect, texture, ScaleMode.ScaleToFit, false);

            Color previous = GUI.color;
            GUI.color = new Color(0.45f, 0.65f, 0.75f, 0.32f);
            GUI.DrawTexture(new Rect(rect.center.x, rect.y + 8f, 1f, rect.height - 16f), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(rect.x + 8f, rect.center.y, rect.width - 16f, 1f), Texture2D.whiteTexture);
            GUI.color = previous;

            if (texture == null)
                GUI.Label(rect, "Preview renderer is not ready.", Styles.PreviewMessage);
        }

        private static void DrawSource(IReadOnlyList<CEffectDebugDocument> documents)
        {
            GUILayout.BeginVertical(Styles.Panel, GUILayout.ExpandWidth(true), GUILayout.Height(PanelHeight));
            CEffectDebugDocument document = SelectedDocument(documents);
            if (document == null)
            {
                GUILayout.Label("No source loaded.", Styles.Dim);
                GUILayout.EndVertical();
                return;
            }

            GUILayout.Label(document.DisplayPath, Styles.Header);
            _sourceScroll = GUILayout.BeginScrollView(_sourceScroll);
            DebugWindow.NameNext("ceffect_source");
            GUILayout.TextArea(document.Text, Styles.Source, GUILayout.ExpandHeight(true));
            GUILayout.EndScrollView();
            GUILayout.EndVertical();
        }

        private static void DrawFooter() => GUILayout.Label(_notice ?? string.Empty, Styles.Warning);

        private static void Field(string label, ref string value, float labelWidth)
        {
            GUILayout.Label(label, Styles.Dim, GUILayout.Width(labelWidth));
            DebugWindow.NameNext("ceffect_" + label);
            value = GUILayout.TextField(value, Styles.Field, GUILayout.Width(62f));
        }

        private static void PlaySelected()
        {
            CEffectSection section = SelectedSection(CEffectDebugCatalog.Documents);
            if (section == null)
                return;

            if (!TryNumber(_x, out float x) || !TryNumber(_y, out float y)
                || !TryNumber(_z, out float z) || !int.TryParse(_time, NumberStyles.Integer, CultureInfo.InvariantCulture, out int time)
                || time < 1)
            {
                _notice = "X, Y and Z must be numbers; Life must be at least 1 frame.";
                return;
            }

            CEffectPreviewRenderer preview = CEffectPreviewRenderer.Instance;
            if (preview == null)
            {
                _notice = "The isolated preview renderer is not ready.";
                return;
            }

            try
            {
                StopPreview();
                Play(preview, section, x, y, z, time);
                _notice = $"Playing {section.Label} {section.Key} in the isolated IMGUI preview.";
                _loopArmed = _loopPreview;
                _loopObservedActive = preview.IsPlaying;
                _replayAt = -1f;
            }
            catch (Exception ex)
            {
                StopPreview();
                _notice = ex.Message;
            }
        }

        private static void Play(
            CEffectPreviewRenderer preview,
            CEffectSection section,
            float x,
            float y,
            float z,
            int time)
        {
            switch (section.Kind)
            {
                case CEffectSectionKind.Timeline:
                {
                    M2DBase game = M2DBase.Instance;
                    if (game == null)
                        throw new InvalidOperationException("The game event listener is not ready for SETTER preview.");
                    var variables = new VariableP(8)
                        .Add("x", x).Add("y", y)
                        .Add("cx", x).Add("cy", y)
                        .Add("z", z)
                        .Add("time", time).Add("maxt", time);
                    if (preview.PlayTimeline(section.Key, game, variables) == null)
                        throw new InvalidOperationException("The timeline could not be started (unknown key or thread pool full).");
                    return;
                }
                case CEffectSectionKind.Particle:
                    if (EfParticleManager.Get(section.Key, true, true) == null)
                        throw new InvalidOperationException("The particle key is not loaded in the original particle registry.");
                    if (preview.PlayParticle(section.Key, x, y, z, time) == null)
                        throw new InvalidOperationException("The isolated preview pool could not allocate the particle.");
                    return;
                default: // CEffectSectionKind.AttackGhost
                {
                    AttackGhostDrawer drawer = EfParticleManager.GetAGD(section.Key);
                    if (drawer == null)
                        throw new InvalidOperationException("The attack ghost is not loaded in the original particle registry.");
                    if (preview.PlayAttackGhost(section.Key, x, y, z, time, drawer) == null)
                        throw new InvalidOperationException("The isolated preview pool could not allocate the attack ghost.");
                    return;
                }
            }
        }

        private static bool CanPreview() => _open && CEffectPreviewRenderer.Instance != null;

        private static bool TryNumber(string value, out float number) =>
            float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out number);

        private static int ClampIndex(int index, int count) => Math.Max(0, Math.Min(index, count - 1));

        private static CEffectDebugDocument SelectedDocument(IReadOnlyList<CEffectDebugDocument> documents)
        {
            if (documents.Count == 0)
                return null;
            _selectedFile = ClampIndex(_selectedFile, documents.Count);
            return documents[_selectedFile];
        }

        private static CEffectSection SelectedSection(IReadOnlyList<CEffectDebugDocument> documents)
        {
            CEffectDebugDocument document = SelectedDocument(documents);
            if (document == null || document.Sections.Count == 0)
                return null;
            _selectedSection = ClampIndex(_selectedSection, document.Sections.Count);
            return document.Sections[_selectedSection];
        }

        private static void EnsureHost()
        {
            if (_host != null)
                return;
            _host = new GameObject("CradleLoader.Particles Debug Overlay");
            UnityEngine.Object.DontDestroyOnLoad(_host);
            _host.AddComponent<CEffectDebugOverlay>();
            _host.AddComponent<CEffectPreviewRenderer>();
        }

        private static void EnsureStyles()
        {
            if (_stylesReady)
                return;
            _stylesReady = true;

            Font font = CreateUiFont();

            Styles.Panel = new GUIStyle(GUI.skin.box) { padding = new RectOffset(7, 7, 7, 7) };
            Styles.Button = new GUIStyle(GUI.skin.button);
            Styles.SelectedButton = WithTextColor(new GUIStyle(Styles.Button), new Color(1f, 0.85f, 0.35f));
            Styles.PrimaryButton = WithTextColor(new GUIStyle(Styles.Button), new Color(0.62f, 0.9f, 1f));
            Styles.Header = WithTextColor(
                new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold }, new Color(0.62f, 0.82f, 1f));
            Styles.Dim = WithTextColor(new GUIStyle(GUI.skin.label), new Color(0.62f, 0.62f, 0.62f));
            Styles.Warning = WithTextColor(
                new GUIStyle(GUI.skin.label) { wordWrap = true }, new Color(1f, 0.55f, 0.4f));
            Styles.Kind = WithTextColor(
                new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold }, new Color(0.72f, 0.82f, 0.92f));
            Styles.Field = new GUIStyle(GUI.skin.textField);
            Styles.Toggle = new GUIStyle(GUI.skin.toggle);
            Styles.Source = new GUIStyle(GUI.skin.textArea) { wordWrap = false };
            Styles.PreviewCanvas = new GUIStyle(GUI.skin.box)
            {
                padding = new RectOffset(1, 1, 1, 1),
                normal = { background = Texture2D.blackTexture },
            };
            Styles.PreviewMessage = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontStyle = FontStyle.Italic,
            };

            if (font == null)
                return;

            // PreviewCanvas only draws the background without text, so the font need not change.
            foreach (GUIStyle style in new[]
                     {
                         Styles.Panel, Styles.Button, Styles.SelectedButton, Styles.PrimaryButton,
                         Styles.Header, Styles.Dim, Styles.Warning, Styles.Kind, Styles.Field, Styles.Toggle, Styles.Source,
                         Styles.PreviewMessage,
                     })
                style.font = font;
        }

        /// <summary>Text on the debug page (such as .ceffect sources) may contain Chinese, so prefer a system font with CJK glyphs.</summary>
        private static Font CreateUiFont()
        {
            try
            {
                Font font = Font.CreateDynamicFontFromOSFont(
                    new[] { "Microsoft YaHei UI", "Microsoft YaHei", "SimHei", "Meiryo", "Segoe UI" }, 13);
                if (font != null)
                    font.hideFlags = HideFlags.DontUnloadUnusedAsset;
                return font;
            }
            catch
            {
                return null;
            }
        }

        private static GUIStyle WithTextColor(GUIStyle style, Color color)
        {
            style.normal.textColor = color;
            return style;
        }

        /// <summary>Particles tab. The preview only runs while it is visible: Shown displays the preview, Hidden stops it and hides the view.</summary>
        internal sealed class Tab : IDebugTab
        {
            public string Title => "Particles";

            public bool Available => true;

            public void Shown() => OnTabShown();

            public void Hidden() => OnTabHidden();

            public void Draw() => DrawBody();
        }

        private static class Styles
        {
            internal static GUIStyle Panel;
            internal static GUIStyle Button;
            internal static GUIStyle SelectedButton;
            internal static GUIStyle PrimaryButton;
            internal static GUIStyle Header;
            internal static GUIStyle Dim;
            internal static GUIStyle Warning;
            internal static GUIStyle Kind;
            internal static GUIStyle Field;
            internal static GUIStyle Toggle;
            internal static GUIStyle Source;
            internal static GUIStyle PreviewCanvas;
            internal static GUIStyle PreviewMessage;
        }
    }
}
