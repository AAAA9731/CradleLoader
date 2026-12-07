using System;
using System.Collections;
using CradleLoader.Infra;
using CradleLoader.Settings;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CradleLoader.DevConsole
{
    /// <summary>呼出控制台的热键（设置里选）。</summary>
    public enum ConsoleHotkey
    {
        /// <summary>反引号键（<c>`</c>），默认的呼出热键。</summary>
        BackQuote,
        /// <summary>F1 键，可作为呼出热键。</summary>
        F1,
        /// <summary>F2 键，可作为呼出热键。</summary>
        F2,
        /// <summary>F3 键，可作为呼出热键。</summary>
        F3,
        /// <summary>F4 键，可作为呼出热键。</summary>
        F4,
        /// <summary>F5 键，可作为呼出热键。</summary>
        F5,
        /// <summary>F6 键，可作为呼出热键。</summary>
        F6,
        /// <summary>F7 键，可作为呼出热键。</summary>
        F7,
        /// <summary>F8 键，可作为呼出热键。</summary>
        F8,
        /// <summary>F9 键，可作为呼出热键。</summary>
        F9,
        /// <summary>F10 键，可作为呼出热键。</summary>
        F10,
        /// <summary>F11 键，可作为呼出热键。</summary>
        F11,
        /// <summary>F12 键，可作为呼出热键。</summary>
        F12,
        /// <summary>Insert 键，可作为呼出热键。</summary>
        Insert,
    }

    /// <summary>按设置开关控制台：建宿主对象、挂热键、转发日志。设置载入和每次改动时调 <see cref="Apply"/>。</summary>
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

        /// <summary>命令返回 IEnumerator 时在宿主上当协程跑，异常打进控制台。</summary>
        internal static void Run(IEnumerator routine, string name)
        {
            EnsureHost();
            behaviour.StartCoroutine(Guard(routine, name));
        }

        /// <summary>把协程包一层：跑的时候抛的异常打进控制台，不再往外抛（脚本里嵌套的协程也用它）。</summary>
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

        /// <summary>界面里认关闭键用 IMGUI 的键码。</summary>
        internal static KeyCode KeyCodeOf(ConsoleHotkey key) => key switch
        {
            ConsoleHotkey.BackQuote => KeyCode.BackQuote,
            ConsoleHotkey.Insert => KeyCode.Insert,
            _ => KeyCode.F1 + (key - ConsoleHotkey.F1),
        };

        private sealed class ConsoleBehaviour : MonoBehaviour
        {
            private void Update() => ConsoleView.Tick();

            // 调试窗口的页用 GUILayout，所以这里保留默认的布局遍历（不要设 useGUILayout = false）。
            private void OnGUI() => ConsoleView.Draw();
        }
    }
}
