using System;
using System.Collections.Generic;
using CradleLoader.AI.Debugging;
using CradleLoader.Map.Debugging;
using CradleLoader.Particles.Debugging;
using UnityEngine;

namespace CradleLoader.DevConsole
{
    /// <summary>A tab in the debug window. Not listed in the left column when Available is false; Draw is called inside the window's scroll area and draws with GUILayout.</summary>
    internal interface IDebugTab
    {
        string Title { get; }

        bool Available { get; }

        void Draw();

        /// <summary>Called when this tab becomes visible: switched to, or it is the current tab when the console opens.</summary>
        void Shown();

        /// <summary>Called when this tab is no longer visible: switched away from, or the console closes.</summary>
        void Hidden();
    }

    /// <summary>
    /// Debug window that opens and closes with the console: tabs in the left column, tab content on the right. By default below the console panel, about 60% wide; drag the title bar to move, the bottom-right corner to resize.
    /// Called by <see cref="ConsoleView"/> in OnGUI while the console is open; GUI.depth puts it below the console.
    /// </summary>
    internal static class DebugWindow
    {
        // Prefix for naming text fields in the window (see NameNext); the console does not take the keyboard back while one of them has focus.
        private const string FieldPrefix = "cl_debug_";
        private const int WindowId = 0x434C4442; // CLDB
        private const int Depth = -1999; // the console is -2000; smaller values are in front
        private const float Margin = 8f;
        private const float TitleHeight = 22f;
        private const float GripSize = 16f;
        private const float TabWidth = 120f;
        private const float MinWidth = 420f;
        private const float MinHeight = 220f;

        private static readonly IDebugTab[] Tabs =
        {
            new GameDebugTab(),
            new AddonsDebugTab(),
            new MagicDebugTab(),
            new AiDebugTab(),
            new CEffectDebugPage.Tab(),
            new MapDebugPage.Tab(),
            new CraftingDebugTab(),
        };

        private static Rect window;
        private static bool placed;
        private static int gripControl;
        private static IDebugTab selected;
        private static IDebugTab visible; // tab currently notified as Shown
        private static IDebugTab pendingTab;
        private static string pendingError;
        private static string shownError;
        // The window draws after the console, and OwnsKeyboard is recorded at the end of the window function, so the console reads the previous event's value. Focus only changes on clicks, so one event late is acceptable.
        private static bool ownsKeyboard;
        private static readonly List<Action> later = new List<Action>();
        private static Vector2 tabScroll;
        private static GUIStyle windowStyle;
        private static GUIStyle tabStyle;
        private static GUIStyle selectedTabStyle;

        /// <summary>Current window height (pixels); tabs lay out by it.</summary>
        internal static float Height => window.height;

        /// <summary>Focus is on a window text field; the console does not take the keyboard.</summary>
        internal static bool OwnsKeyboard => ownsKeyboard;

        /// <summary>Names the text field about to be drawn; <see cref="OwnsKeyboard"/> checks by this name.</summary>
        internal static void NameNext(string name) => GUI.SetNextControlName(FieldPrefix + name);

        /// <summary>
        /// Runs at the next Layout event (start of the window function). Every event in a frame must draw the same controls,
        /// so operations that change what is drawn next, and all button actions, are queued through this.
        /// </summary>
        internal static void Later(Action action)
        {
            if (action != null)
            {
                later.Add(action);
            }
        }

        /// <summary>Called when the console closes: the current tab becomes hidden, and pending actions and tab switches are dropped.</summary>
        internal static void Closed()
        {
            SetVisible(null);
            later.Clear();
            pendingTab = null;
            ownsKeyboard = false;
        }

        /// <summary>Called on every OnGUI while the console is open.</summary>
        internal static void Draw()
        {
            EnsureStyles();
            if (!placed)
            {
                placed = true;
                window = DefaultRect();
            }

            Clamp();
            GUI.depth = Depth;
            Rect moved = GUI.Window(WindowId, window, DrawWindow, "Debug", windowStyle);
            // Position comes from GUI.Window's return value (title bar drag); size is changed on window directly in the callback.
            window = new Rect(moved.x, moved.y, window.width, window.height);
            Clamp();
        }

        private static void DrawWindow(int id)
        {
            HandleGrip();

            // Tab switches and error state only update in Layout, so every event in a frame draws the same content.
            if (Event.current.type == EventType.Layout)
            {
                RunLater();
                if (pendingTab != null)
                {
                    selected = pendingTab;
                    tabScroll = Vector2.zero;
                    pendingError = null;
                    pendingTab = null;
                }

                if (selected == null || !selected.Available)
                {
                    selected = FirstAvailable();
                }

                SetVisible(selected);
                shownError = pendingError;
            }

            GUILayout.BeginHorizontal(GUILayout.ExpandHeight(true));
            GUILayout.BeginVertical(GUILayout.Width(TabWidth), GUILayout.ExpandHeight(true));
            foreach (IDebugTab tab in Tabs)
            {
                if (tab.Available && GUILayout.Button(tab.Title, tab == selected ? selectedTabStyle : tabStyle) && tab != selected)
                {
                    pendingTab = tab;
                }
            }

            GUILayout.FlexibleSpace();
            GUILayout.EndVertical();

            GUILayout.BeginVertical(GUILayout.ExpandHeight(true));
            tabScroll = GUILayout.BeginScrollView(tabScroll, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
            if (selected == null)
            {
                GUILayout.Label("No debug tab is available.");
            }
            else if (shownError != null)
            {
                GUILayout.Label(shownError);
                if (GUILayout.Button("Retry"))
                {
                    Later(() => pendingError = null);
                }
            }
            else
            {
                try
                {
                    selected.Draw();
                }
                catch (ExitGUIException)
                {
                    // ExitGUI's exit signal, not an error.
                    throw;
                }
                catch (Exception ex)
                {
                    // Each error is reported once; after Retry clears pendingError, a new error is reported again.
                    if (pendingError == null)
                    {
                        pendingError = selected.Title + " tab failed: " + ex.Message;
                        CLAPI.Errors.Report(ex, "Drawing the " + selected.Title + " debug tab");
                    }
                }
            }

            GUILayout.EndScrollView();
            GUILayout.EndVertical();
            GUILayout.EndHorizontal();

            GUI.DragWindow(new Rect(0f, 0f, window.width, TitleHeight));
            ownsKeyboard = GUI.GetNameOfFocusedControl().StartsWith(FieldPrefix, StringComparison.Ordinal);
        }

        /// <summary>Resize by dragging the bottom-right corner. Handled before tab controls, so drag events do not reach the controls below.</summary>
        private static void HandleGrip()
        {
            Event e = Event.current;
            var grip = new Rect(window.width - GripSize, window.height - GripSize, GripSize, GripSize);
            if (e.type == EventType.MouseDown && grip.Contains(e.mousePosition))
            {
                gripControl = GUIUtility.GetControlID(FocusType.Passive);
                GUIUtility.hotControl = gripControl;
                e.Use();
            }
            else if (gripControl != 0 && GUIUtility.hotControl == gripControl)
            {
                if (e.type == EventType.MouseDrag)
                {
                    window.width += e.delta.x;
                    window.height += e.delta.y;
                    e.Use();
                }
                else if (e.type == EventType.MouseUp)
                {
                    GUIUtility.hotControl = 0;
                    gripControl = 0;
                    e.Use();
                }
            }

            GUI.Box(grip, GUIContent.none);
        }

        /// <summary>Runs actions queued with Later; each is guarded separately, so one failing does not affect the others.</summary>
        private static void RunLater()
        {
            if (later.Count == 0)
            {
                return;
            }

            Action[] actions = later.ToArray();
            later.Clear();
            foreach (Action action in actions)
            {
                CLAPI.Errors.Guard(action, "Running a debug window action");
            }
        }

        /// <summary>Switches the visible tab: notifies the old tab Hidden, then the new tab Shown.</summary>
        private static void SetVisible(IDebugTab tab)
        {
            if (visible == tab)
            {
                return;
            }

            IDebugTab old = visible;
            visible = tab;
            if (old != null)
            {
                CLAPI.Errors.Guard(old.Hidden, "Hiding the " + old.Title + " debug tab");
            }

            if (tab != null)
            {
                CLAPI.Errors.Guard(tab.Shown, "Showing the " + tab.Title + " debug tab");
            }
        }

        private static IDebugTab FirstAvailable()
        {
            foreach (IDebugTab tab in Tabs)
            {
                if (tab.Available)
                {
                    return tab;
                }
            }

            return null;
        }

        private static Rect DefaultRect()
        {
            float top = ConsoleView.PanelHeight + Margin;
            return new Rect(Margin, top, Mathf.Round(Screen.width * 0.6f), Screen.height - top - Margin);
        }

        /// <summary>Keeps the size within the screen and the position on screen.</summary>
        private static void Clamp()
        {
            float maxWidth = Math.Max(1f, Screen.width - Margin * 2f);
            float maxHeight = Math.Max(1f, Screen.height - Margin * 2f);
            window.width = Mathf.Clamp(window.width, Math.Min(MinWidth, maxWidth), maxWidth);
            window.height = Mathf.Clamp(window.height, Math.Min(MinHeight, maxHeight), maxHeight);
            window.x = Mathf.Clamp(window.x, 0f, Math.Max(0f, Screen.width - window.width));
            window.y = Mathf.Clamp(window.y, 0f, Math.Max(0f, Screen.height - window.height));
        }

        private static void EnsureStyles()
        {
            if (windowStyle != null)
            {
                return;
            }

            // Same dark background as the console.
            Texture2D panel = ConsoleView.Solid(new Color(0.06f, 0.06f, 0.08f, 0.94f));
            windowStyle = new GUIStyle(GUI.skin.window)
            {
                padding = new RectOffset(6, 6, (int)TitleHeight, 6),
                border = new RectOffset(0, 0, 0, 0),
                normal = { background = panel, textColor = Color.white },
                onNormal = { background = panel, textColor = Color.white },
                focused = { background = panel, textColor = Color.white },
                onFocused = { background = panel, textColor = Color.white },
            };
            tabStyle = new GUIStyle(GUI.skin.button) { alignment = TextAnchor.MiddleLeft };
            selectedTabStyle = new GUIStyle(tabStyle)
            {
                fontStyle = FontStyle.Bold,
                normal = { textColor = new Color(1f, 0.85f, 0.4f) },
                hover = { textColor = new Color(1f, 0.85f, 0.4f) },
            };
        }
    }
}
