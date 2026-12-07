using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using XX;

namespace CradleLoader.DevConsole
{
    /// <summary>
    /// Console window (IMGUI, covering about the top 46% of the screen): output area, input line, history (↑↓, at most 200 entries, saved to disk), Tab completion.
    /// While open it holds the game's keyboard input (as when a game input field has focus), so typing does not trigger game actions; it also shows the mouse cursor and the debug window (<see cref="DebugWindow"/>).
    /// </summary>
    internal static class ConsoleView
    {
        private const string InputName = "cradleloader_console_input";
        private const string InputFlag = "__CL_DEV_CONSOLE";
        private const int HistoryLimit = 200;

        private static bool open;
        private static int openedFrame;
        private static string input = string.Empty;
        private static readonly List<string> history = new List<string>();
        private static int historyIndex;
        private static bool historyLoaded;
        private static Vector2 scroll;
        private static bool stickToBottom = true;
        private static bool caretToEnd;
        private static bool greeted;

        // Mouse state before opening, restored on close.
        private static bool cursorVisibleBefore;
        private static CursorLockMode cursorLockBefore;

        // Completion: repeated Tab cycles through candidates; recomputed when the input changes.
        private static List<string> completions = new List<string>();
        private static int completionIndex = -1;
        private static string completionBase;
        private static string completionResult;

        // Output area layout cache: accumulated line heights, only visible lines are drawn.
        private static readonly List<ConsoleLine> shown = new List<ConsoleLine>();
        private static readonly List<float> bottoms = new List<float>(); // bottoms[i]: y of line i's bottom edge (accumulated line height)
        private static long shownFirst; // absolute index of shown[0]
        private static int layoutVersion = -1;
        private static float layoutWidth = -1f;
        private static float layoutFont = -1f;

        private static GUIStyle panelStyle;
        private static GUIStyle lineStyle;
        private static GUIStyle inputStyle;
        private static GUIStyle hintStyle;
        private static Texture2D panelTexture;
        private static Texture2D inputTexture;

        internal static bool IsOpen => open;

        /// <summary>Open, or protection after closing has not ended: the game's key presses are cleared (see <see cref="Patch_KEY_UpdatePressing_DevConsole"/>).</summary>
        internal static bool BlocksGameInput => open || releaseGuard > 0;

        // Protection after closing: wait for all keys to be released, at most 120 frames.
        private static int releaseGuard;

        private static string HistoryPath => Path.Combine(BepInEx.Paths.ConfigPath, "CradleLoader", "console_history.txt");

        internal static void Open()
        {
            if (open || !ConsoleRuntime.IsEnabled)
            {
                return;
            }

            LoadHistory();
            open = true;
            openedFrame = Time.frameCount;
            historyIndex = history.Count;
            stickToBottom = true;
            IN.FlgUiUse.Add(InputFlag);
            cursorVisibleBefore = Cursor.visible;
            cursorLockBefore = Cursor.lockState;
            ApplyCursor();
            if (!greeted)
            {
                greeted = true;
                ConsoleLog.Add("CradleLoader console. Type help for the commands, Esc to close.", ConsoleLineKind.Dim);
            }
        }

        internal static void Close()
        {
            if (!open)
            {
                return;
            }

            open = false;
            releaseGuard = 120;
            IN.FlgUiUse.Rem(InputFlag);
            Cursor.visible = cursorVisibleBefore;
            Cursor.lockState = cursorLockBefore;
            DebugWindow.Closed();
            // Make the IMGUI text field release focus.
            GUIUtility.keyboardControl = 0;
            // Keep the key that closed it (e.g. Esc) from leaking to the game: raise the game input field's focus_exist_t to at least 3.
            LabeledInputField.focus_exist_t = Mathf.Max(LabeledInputField.focus_exist_t, 3f);
        }

        /// <summary>Every frame: holds the game's keyboard input while open.</summary>
        internal static void Tick()
        {
            if (open)
            {
                LabeledInputField.focus_exist_t = Mathf.Max(LabeledInputField.focus_exist_t, 3f);
            }
            else if (releaseGuard > 0)
            {
                var keyboard = UnityEngine.InputSystem.Keyboard.current;
                releaseGuard = keyboard != null && keyboard.anyKey.isPressed ? releaseGuard - 1 : 0;
                LabeledInputField.focus_exist_t = Mathf.Max(LabeledInputField.focus_exist_t, 3f);
            }
        }

        internal static void Draw()
        {
            if (!open)
            {
                return;
            }

            // Set again on every OnGUI: the game's CURS changes Cursor.visible.
            ApplyCursor();
            EnsureStyles();
            GUI.depth = -2000;
            if (HandleKeys())
            {
                return;
            }

            float margin = Mathf.Round(8f * Scale);
            var panel = new Rect(0f, 0f, Screen.width, PanelHeight);
            GUI.Box(panel, GUIContent.none, panelStyle);

            float inputHeight = Mathf.Round(lineStyle.lineHeight * 1.6f);
            float hintHeight = Mathf.Round(lineStyle.lineHeight * 1.3f);
            var output = new Rect(margin, margin, panel.width - margin * 2f, panel.height - inputHeight - hintHeight - margin * 3f);
            DrawOutput(output);

            var inputRect = new Rect(margin, output.yMax + margin, panel.width - margin * 2f, inputHeight);
            GUI.SetNextControlName(InputName);
            string edited = GUI.TextField(inputRect, input, inputStyle);
            if (edited != input)
            {
                input = edited;
            }

            // Do not take focus back while a debug window text field has it.
            if (GUI.GetNameOfFocusedControl() != InputName && !DebugWindow.OwnsKeyboard)
            {
                GUI.FocusControl(InputName);
            }

            if (caretToEnd && Event.current.type == EventType.Repaint)
            {
                if (GUIUtility.GetStateObject(typeof(TextEditor), GUIUtility.keyboardControl) is TextEditor editor)
                {
                    editor.text = input;
                    editor.MoveTextEnd();
                }

                caretToEnd = false;
            }

            // The hint line builds strings, so it is only drawn on Repaint.
            if (Event.current.type == EventType.Repaint)
            {
                var hintRect = new Rect(margin, inputRect.yMax + Mathf.Round(margin * 0.5f), panel.width - margin * 2f, hintHeight);
                GUI.Label(hintRect, Hint(), hintStyle);
            }

            DebugWindow.Draw();
        }

        /// <summary>Screen height covered by the console panel (pixels).</summary>
        internal static float PanelHeight => Mathf.Round(Screen.height * 0.46f);

        /// <summary>Shows and unlocks the mouse cursor while the console is open.</summary>
        private static void ApplyCursor()
        {
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;
        }

        private static float Scale => Mathf.Clamp(Screen.height / 1080f, 0.75f, 2.5f);

        private static string Hint()
        {
            if (completions.Count > 1 && completionResult == input)
            {
                return string.Join("   ", completions.Take(14)) + (completions.Count > 14 ? "   … " + (completions.Count - 14) + " more" : "");
            }

            return "Enter: run   Tab: complete   ↑↓: history   PgUp/PgDn: scroll   Ctrl+L: clear   Esc / "
                + ConsoleRuntime.Hotkey + ": close   (game input is paused while this is open)";
        }

        /// <summary>Handles keys; returns true when the window closes.</summary>
        private static bool HandleKeys()
        {
            Event e = Event.current;
            if (e.type != EventType.KeyDown)
            {
                return false;
            }

            KeyCode close = ConsoleRuntime.KeyCodeOf(ConsoleRuntime.Hotkey);
            // The key that opened it may still arrive here as a character event; swallow it so it does not enter the input field.
            if (Time.frameCount <= openedFrame + 1 && (e.keyCode == close || (close == KeyCode.BackQuote && (e.character == '`' || e.character == '~'))))
            {
                e.Use();
                return false;
            }

            // Esc always closes. When the hotkey is `, it closes only if the input is empty and the debug window has no focus, otherwise it types into the input field; for other hotkeys, pressing it always closes.
            bool typingInDebug = DebugWindow.OwnsKeyboard;
            bool consoleKey = e.keyCode == close || (close == KeyCode.BackQuote && (e.character == '`' || e.character == '~'));
            if (e.keyCode == KeyCode.Escape || (consoleKey && (close != KeyCode.BackQuote || (input.Length == 0 && !typingInDebug))))
            {
                e.Use();
                Close();
                return true;
            }

            // A debug window text field has focus: leave the remaining keys to it.
            if (typingInDebug)
            {
                return false;
            }

            switch (e.keyCode)
            {
                case KeyCode.Return:
                case KeyCode.KeypadEnter:
                    e.Use();
                    Submit();
                    break;
                case KeyCode.UpArrow:
                    e.Use();
                    Recall(-1);
                    break;
                case KeyCode.DownArrow:
                    e.Use();
                    Recall(1);
                    break;
                case KeyCode.Tab:
                    e.Use();
                    Complete(e.shift ? -1 : 1);
                    break;
                case KeyCode.PageUp:
                    e.Use();
                    scroll.y = Mathf.Max(0f, scroll.y - Screen.height * 0.3f);
                    break;
                case KeyCode.PageDown:
                    e.Use();
                    scroll.y += Screen.height * 0.3f;
                    break;
                case KeyCode.L when e.control:
                    e.Use();
                    ConsoleLog.Clear();
                    break;
                default:
                    if (e.character == '\t' || e.character == '\n')
                    {
                        e.Use();
                    }

                    break;
            }

            return false;
        }

        private static void Submit()
        {
            string line = input.Trim();
            input = string.Empty;
            completions.Clear();
            completionResult = null;
            stickToBottom = true;
            if (line.Length == 0)
            {
                return;
            }

            if (history.Count == 0 || history[history.Count - 1] != line)
            {
                history.Add(line);
                if (history.Count > HistoryLimit)
                {
                    history.RemoveRange(0, history.Count - HistoryLimit);
                }

                SaveHistory();
            }

            historyIndex = history.Count;
            CommandRegistry.Execute(line, echo: true);
        }

        private static void Recall(int direction)
        {
            if (history.Count == 0)
            {
                return;
            }

            historyIndex = Mathf.Clamp(historyIndex + direction, 0, history.Count);
            input = historyIndex == history.Count ? string.Empty : history[historyIndex];
            caretToEnd = true;
        }

        private static void Complete(int direction)
        {
            if (completionResult == null || completionResult != input || completions.Count <= 1)
            {
                // New round: find candidates for the last segment before the cursor (the cursor is always at the end).
                completionBase = null;
                completions = Candidates(input, out completionBase);
                completionIndex = -1;
                if (completions.Count == 0)
                {
                    return;
                }

                if (completions.Count > 1)
                {
                    // Complete to the common prefix first; further Tabs cycle.
                    string common = CommonPrefix(completions);
                    string last = input.Substring(completionBase.Length);
                    if (common.Length > last.Length)
                    {
                        input = completionBase + Quote(common);
                        completionResult = input;
                        caretToEnd = true;
                        return;
                    }
                }
            }

            completionIndex = (completionIndex + direction + completions.Count) % completions.Count;
            input = completionBase + Quote(completions[completionIndex]) + (completions.Count == 1 && !completions[0].EndsWith(".", StringComparison.Ordinal) ? " " : "");
            completionResult = input;
            caretToEnd = true;
        }

        /// <summary>Candidates; <paramref name="baseText"/> is the part of the input before the last segment (kept on replacement).</summary>
        private static List<string> Candidates(string text, out string baseText)
        {
            List<string> tokens;
            try
            {
                tokens = CommandLine.Tokenize(CommandLine.SplitStatements(text).Last());
            }
            catch (ConsoleUsageException)
            {
                baseText = text;
                return new List<string>();
            }

            bool fresh = text.Length == 0 || char.IsWhiteSpace(text[text.Length - 1]) || text.EndsWith(";", StringComparison.Ordinal);
            string prefix = fresh || tokens.Count == 0 ? string.Empty : tokens[tokens.Count - 1];
            int index = fresh ? tokens.Count : tokens.Count - 1;
            baseText = text.Substring(0, LastTokenStart(text, fresh));

            IEnumerable<string> pool;
            if (index <= 0)
            {
                pool = CommandRegistry.All.Select(c => c.Name);
            }
            else
            {
                ConsoleCommand command = CommandRegistry.Find(tokens[0]);
                if (command == null)
                {
                    return new List<string>();
                }

                bool isPath = index == 1 && (command.Name == "get" || command.Name == "set" || command.Name == "call" || command.Name == "members");
                pool = isPath ? ObjectPaths.Complete(prefix) : command.Completions?.Invoke(index - 1) ?? Enumerable.Empty<string>();
            }

            return pool.Where(c => c != null && c.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(c => c.Length).ThenBy(c => c, StringComparer.OrdinalIgnoreCase)
                .Take(500)
                .ToList();
        }

        private static int LastTokenStart(string text, bool fresh)
        {
            if (fresh)
            {
                return text.Length;
            }

            bool quoted = false;
            int start = 0;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c == '"')
                {
                    if (!quoted)
                    {
                        start = i;
                    }

                    quoted = !quoted;
                }
                else if (!quoted && (char.IsWhiteSpace(c) || c == ';'))
                {
                    start = i + 1;
                }
            }

            return start;
        }

        private static string Quote(string value) => value.IndexOfAny(new[] { ' ', '\t', ';' }) >= 0 ? "\"" + value.Replace("\"", "\\\"") + "\"" : value;

        private static string CommonPrefix(List<string> values)
        {
            string first = values[0];
            int length = first.Length;
            foreach (string value in values)
            {
                length = Math.Min(length, value.Length);
                for (int i = 0; i < length; i++)
                {
                    if (char.ToLowerInvariant(value[i]) != char.ToLowerInvariant(first[i]))
                    {
                        length = i;
                        break;
                    }
                }
            }

            return first.Substring(0, length);
        }

        private static void DrawOutput(Rect area)
        {
            float width = area.width - 20f * Scale;
            float oldTotal = bottoms.Count == 0 ? 0f : bottoms[bottoms.Count - 1];
            // At the bottom (or just after submitting a command), new output scrolls to the bottom; scrolled up, it stays put.
            bool follow = stickToBottom || scroll.y >= Mathf.Max(0f, oldTotal - area.height) - 1f;
            bool relayout = Math.Abs(layoutWidth - width) > 0.5f || Math.Abs(layoutFont - lineStyle.fontSize) > 0.1f;
            if (relayout)
            {
                shown.Clear();
                bottoms.Clear();
                shownFirst = 0;
                layoutWidth = width;
                layoutFont = lineStyle.fontSize;
            }

            if (relayout || layoutVersion != ConsoleLog.Version)
            {
                // Take only new lines not yet laid out; lines trimmed from the front of the log are removed here too and the rest shift up.
                ConsoleLine[] fresh = ConsoleLog.ReadFrom(shownFirst + shown.Count, out long first, out int version);
                if (first > shownFirst)
                {
                    int drop = (int)Math.Min(shown.Count, first - shownFirst);
                    float cut = drop > 0 ? bottoms[drop - 1] : 0f;
                    shown.RemoveRange(0, drop);
                    bottoms.RemoveRange(0, drop);
                    for (int i = 0; i < bottoms.Count; i++)
                    {
                        bottoms[i] -= cut;
                    }

                    shownFirst = shown.Count == 0 ? first : shownFirst + drop;
                }

                var content = new GUIContent();
                float bottom = bottoms.Count == 0 ? 0f : bottoms[bottoms.Count - 1];
                foreach (ConsoleLine line in fresh)
                {
                    content.text = line.Text.Length == 0 ? " " : line.Text;
                    bottom += lineStyle.CalcHeight(content, width);
                    shown.Add(line);
                    bottoms.Add(bottom);
                }

                if (fresh.Length > 0 && follow)
                {
                    scroll.y = float.MaxValue;
                }

                stickToBottom = false;
                layoutVersion = version;
            }

            float total = bottoms.Count == 0 ? 0f : bottoms[bottoms.Count - 1];
            float maxScroll = Mathf.Max(0f, total - area.height);
            scroll.y = Mathf.Clamp(scroll.y, 0f, maxScroll);
            var view = new Rect(0f, 0f, width, Mathf.Max(total, area.height));
            scroll = GUI.BeginScrollView(area, scroll, view, false, true);

            // Draw only lines in the visible range: start at the first line whose bottom edge passes scroll.y, stop when a top edge leaves the visible area.
            int firstVisible = UpperBound(bottoms, scroll.y);
            Color previous = GUI.contentColor;
            for (int i = firstVisible; i < shown.Count; i++)
            {
                float top = i == 0 ? 0f : bottoms[i - 1];
                if (top >= scroll.y + area.height)
                {
                    break;
                }

                GUI.contentColor = ColorOf(shown[i].Kind);
                GUI.Label(new Rect(0f, top, width, bottoms[i] - top), shown[i].Text, lineStyle);
            }

            GUI.contentColor = previous;
            GUI.EndScrollView();
        }

        /// <summary>First index greater than target (values ascending).</summary>
        private static int UpperBound(List<float> values, float target)
        {
            int low = 0, high = values.Count;
            while (low < high)
            {
                int mid = (low + high) / 2;
                if (values[mid] <= target)
                {
                    low = mid + 1;
                }
                else
                {
                    high = mid;
                }
            }

            return low;
        }

        private static Color ColorOf(ConsoleLineKind kind) => kind switch
        {
            ConsoleLineKind.Input => new Color(0.55f, 0.8f, 1f),
            ConsoleLineKind.Dim => new Color(0.62f, 0.62f, 0.66f),
            ConsoleLineKind.Success => new Color(0.55f, 0.95f, 0.6f),
            ConsoleLineKind.Warning => new Color(1f, 0.85f, 0.4f),
            ConsoleLineKind.Error => new Color(1f, 0.45f, 0.42f),
            _ => new Color(0.93f, 0.93f, 0.93f),
        };

        private static void EnsureStyles()
        {
            int fontSize = Mathf.RoundToInt(15f * Scale);
            if (lineStyle != null && lineStyle.fontSize == fontSize && panelTexture != null)
            {
                return;
            }

            panelTexture = Solid(new Color(0.06f, 0.06f, 0.08f, 0.9f));
            inputTexture = Solid(new Color(0.13f, 0.13f, 0.17f, 0.95f));
            panelStyle = new GUIStyle { normal = { background = panelTexture } };
            lineStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = fontSize,
                wordWrap = true,
                richText = false,
                padding = new RectOffset(2, 2, 0, 0),
                margin = new RectOffset(0, 0, 0, 0),
                normal = { textColor = Color.white },
            };
            inputStyle = new GUIStyle(GUI.skin.textField)
            {
                fontSize = fontSize,
                alignment = TextAnchor.MiddleLeft,
                padding = new RectOffset(8, 8, 2, 2),
                normal = { background = inputTexture, textColor = Color.white },
                focused = { background = inputTexture, textColor = Color.white },
                hover = { background = inputTexture, textColor = Color.white },
            };
            hintStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(fontSize * 0.85f),
                wordWrap = false,
                clipping = TextClipping.Clip,
                normal = { textColor = new Color(0.6f, 0.6f, 0.65f) },
            };
            layoutFont = -1f;
        }

        internal static Texture2D Solid(Color color)
        {
            var texture = new Texture2D(1, 1, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
            texture.SetPixel(0, 0, color);
            texture.Apply();
            return texture;
        }

        private static void LoadHistory()
        {
            if (historyLoaded)
            {
                return;
            }

            historyLoaded = true;
            try
            {
                if (File.Exists(HistoryPath))
                {
                    history.AddRange(File.ReadAllLines(HistoryPath).Where(l => l.Trim().Length > 0).Reverse().Take(HistoryLimit).Reverse());
                }
            }
            catch (Exception ex)
            {
                Plugin.Logger.LogWarning("[CradleLoader.DevConsole] Couldn't read the command history: " + ex.Message);
            }
        }

        private static void SaveHistory()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(HistoryPath));
                File.WriteAllLines(HistoryPath, history);
            }
            catch (Exception ex)
            {
                Plugin.Logger.LogWarning("[CradleLoader.DevConsole] Couldn't save the command history: " + ex.Message);
            }
        }
    }
}
