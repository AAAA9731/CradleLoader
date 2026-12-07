using System;
using System.Collections;
using CradleLoader.Infra;
using CradleLoader.Settings;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CradleLoader.DevConsole
{
    /// <summary>Hotkey that opens the console (chosen in settings).</summary>
    public enum ConsoleHotkey
    {
        /// <summary>Backquote key (<c>`</c>), the default hotkey.</summary>
        BackQuote,
        /// <summary>F1 key, usable as the hotkey.</summary>
        F1,
        /// <summary>F2 key, usable as the hotkey.</summary>
        F2,
        /// <summary>F3 key, usable as the hotkey.</summary>
        F3,
        /// <summary>F4 key, usable as the hotkey.</summary>
        F4,
        /// <summary>F5 key, usable as the hotkey.</summary>
        F5,
        /// <summary>F6 key, usable as the hotkey.</summary>
        F6,
        /// <summary>F7 key, usable as the hotkey.</summary>
        F7,
        /// <summary>F8 key, usable as the hotkey.</summary>
        F8,
        /// <summary>F9 key, usable as the hotkey.</summary>
        F9,
        /// <summary>F10 key, usable as the hotkey.</summary>
        F10,
        /// <summary>F11 key, usable as the hotkey.</summary>
        F11,
        /// <summary>F12 key, usable as the hotkey.</summary>
        F12,
        /// <summary>Insert key, usable as the hotkey.</summary>
        Insert,
    }

    /// <summary>Turns the console on or off per the settings: creates the host object, hooks the hotkey, forwards logs. Call <see cref="Apply"/> when settings load and on every change.</summary>
    internal static class ConsoleRuntime
    {
        private static GameObject host;
        private static ConsoleBehaviour behaviour;
        private static IDisposable hotkey;
        private static ConsoleHotkey hotkeyBound;

        internal static bool IsEnabled => CLSettings.DevConsole;

        internal static ConsoleHotkey Hotkey => CLSettings.DevConsoleKey;

        internal static void Apply()
        {
            if (!IsEnabled)
            {
                ConsoleView.Close();
                hotkey?.Dispose();
                hotkey = null;
                ConsoleLog.SetLogLevel(ConsoleLogLevel.Off);
                return;
            }

            EnsureHost();
            ConsoleLog.SetLogLevel(CLSettings.DevConsoleLog);
            if (hotkey == null || hotkeyBound != Hotkey)
            {
                hotkey?.Dispose();
                hotkeyBound = Hotkey;
                hotkey = KeyPressHook.Subscribe(KeyOf(Hotkey), ConsoleView.Open);
            }
        }

        /// <summary>When a command returns an IEnumerator, runs it as a coroutine on the host and prints exceptions to the console.</summary>
        internal static void Run(IEnumerator routine, string name)
        {
            EnsureHost();
            behaviour.StartCoroutine(Guard(routine, name));
        }

        /// <summary>Wraps a coroutine: exceptions thrown while it runs are printed to the console instead of propagating (also used for nested coroutines in scripts).</summary>
        internal static IEnumerator Guard(IEnumerator routine, string name)
        {
            while (true)
            {
                object current;
                try
                {
                    if (!routine.MoveNext())
                    {
                        yield break;
                    }

                    current = routine.Current;
                }
                catch (Exception ex)
                {
                    ConsoleLog.Add(name + ": " + (ex is ConsoleUsageException ? ex.Message : ex.GetType().Name + ": " + ex.Message), ConsoleLineKind.Error);
                    yield break;
                }

                yield return current;
            }
        }

        private static void EnsureHost()
        {
            if (host != null)
            {
                return;
            }

            host = new GameObject("CradleLoader.DevConsole");
            UnityEngine.Object.DontDestroyOnLoad(host);
            behaviour = host.AddComponent<ConsoleBehaviour>();
        }

        internal static Key KeyOf(ConsoleHotkey key) => key switch
        {
            ConsoleHotkey.BackQuote => Key.Backquote,
            ConsoleHotkey.Insert => Key.Insert,
            _ => Key.F1 + (key - ConsoleHotkey.F1),
        };

        /// <summary>IMGUI key code the UI uses to recognize the close key.</summary>
        internal static KeyCode KeyCodeOf(ConsoleHotkey key) => key switch
        {
            ConsoleHotkey.BackQuote => KeyCode.BackQuote,
            ConsoleHotkey.Insert => KeyCode.Insert,
            _ => KeyCode.F1 + (key - ConsoleHotkey.F1),
        };

        private sealed class ConsoleBehaviour : MonoBehaviour
        {
            private void Update() => ConsoleView.Tick();

            // Debug window tabs use GUILayout, so the default layout pass stays on here (do not set useGUILayout = false).
            private void OnGUI() => ConsoleView.Draw();
        }
    }
}
