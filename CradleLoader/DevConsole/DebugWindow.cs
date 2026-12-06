using System;
using System.Collections.Generic;
using CradleLoader.AI.Debugging;
using CradleLoader.Map.Debugging;
using CradleLoader.Particles.Debugging;
using UnityEngine;

namespace CradleLoader.DevConsole
{
    /// <summary>调试窗口里的一页。Available 为 false 时左栏不列出；Draw 在窗口的滚动区里调用，用 GUILayout 画。</summary>
    internal interface IDebugTab
    {
        string Title { get; }

        bool Available { get; }

        void Draw();

        /// <summary>这一页变为可见时调用：切到此页，或控制台打开时它是当前页。</summary>
        void Shown();

        /// <summary>这一页不再可见时调用：切到别页，或控制台关闭。</summary>
        void Hidden();
    }

    /// <summary>
    /// 随控制台开关的调试窗口：左栏选页，右边画页内容。默认位于控制台面板下方、宽约 60%，标题栏拖动，右下角拖动改大小。
    /// 由 <see cref="ConsoleView"/> 在控制台开着时的 OnGUI 里调用，GUI.depth 排在控制台之下。
    /// </summary>
    internal static class DebugWindow
    {
        // 窗口里的文本框起名时用这个前缀（见 NameNext），焦点在它们上面时控制台不抢回键盘。
        private const string FieldPrefix = "cl_debug_";
        private const int WindowId = 0x434C4442; // CLDB
        private const int Depth = -1999; // 控制台是 -2000，数值越小越靠前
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
        private static IDebugTab visible; // 当前已通知 Shown 的页
        private static IDebugTab pendingTab;
        private static string pendingError;
        private static string shownError;
        // 窗口在控制台之后绘制，OwnsKeyboard 在窗口函数末尾记录；控制台读到的是上一个事件的值。焦点只在点击时变化，晚一个事件可以接受。
        private static bool ownsKeyboard;
        private static readonly List<Action> later = new List<Action>();
        private static Vector2 tabScroll;
        private static GUIStyle windowStyle;
        private static GUIStyle tabStyle;
        private static GUIStyle selectedTabStyle;

        /// <summary>窗口当前高度（像素），页面按它排版。</summary>
        internal static float Height => window.height;

        /// <summary>焦点在窗口的文本框上，控制台不抢键盘。</summary>
        internal static bool OwnsKeyboard => ownsKeyboard;

        /// <summary>给紧接着要画的文本框起名，<see cref="OwnsKeyboard"/> 靠这个名字判断。</summary>
        internal static void NameNext(string name) => GUI.SetNextControlName(FieldPrefix + name);

        /// <summary>
        /// 排到下一个 Layout 事件（窗口函数开头）再执行。同一帧内各事件要画出相同的控件，
        /// 所以会改变后续绘制内容的操作，以及所有按钮动作，都经此排队。
        /// </summary>
        internal static void Later(Action action)
        {
            if (action != null)
            {
                later.Add(action);
            }
        }

        /// <summary>控制台关闭时调用：当前页转为不可见，没执行的动作和待切换的页丢弃。</summary>
        internal static void Closed()
        {
            SetVisible(null);
            later.Clear();
            pendingTab = null;
            ownsKeyboard = false;
        }

        /// <summary>控制台开着时，每次 OnGUI 调用。</summary>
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
            // 位置取 GUI.Window 的返回值（标题栏拖动）；大小是回调里直接改 window 的。
            window = new Rect(moved.x, moved.y, window.width, window.height);
            Clamp();
        }

        private static void DrawWindow(int id)
        {
            HandleGrip();

            // 切页和错误状态只在 Layout 里更新，同一帧的各个事件画出的内容才一致。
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
                    // ExitGUI 的退出信号，不当作错误。
                    throw;
                }
                catch (Exception ex)
                {
                    // 同一个错误只上报一次；Retry 清掉 pendingError 后再出错会再上报。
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

        /// <summary>右下角拖动改大小。在页面控件之前处理，所以拖动的事件不会再传给下面的控件。</summary>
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

        /// <summary>执行 Later 排队的动作；每个单独保护，一个出错不影响其它。</summary>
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

        /// <summary>切换可见页：先通知旧页 Hidden，再通知新页 Shown。</summary>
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

        /// <summary>大小不超过屏幕，位置保持在屏内。</summary>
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

            // 和控制台同一套深色底。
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
