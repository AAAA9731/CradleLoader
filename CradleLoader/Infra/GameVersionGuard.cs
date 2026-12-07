using System;
using System.Reflection;
using UnityEngine;

namespace CradleLoader.Infra
{
    /// <summary>
    /// Checks whether the game version this assembly was compiled for (<c>AssemblyMetadata("AicGameVersion")</c> written by the build) matches the running game
    /// (<see cref="Application.version"/>); compares the full version (e.g. 0.30i), so a different letter minor version also counts as a mismatch.
    /// On mismatch the Loader does not start and tells the player through IMGUI: it depends on no game types, so it displays even on the wrong game version.
    /// </summary>
    internal static class GameVersionGuard
    {
        const string MetadataKey = "AicGameVersion";

        static string problemZh;
        static string problemEn;
        static bool dismissed;
        static GUIStyle textStyle;

        /// <summary>Game version targeted at build time, e.g. <c>0.30i</c>; null when unreadable.</summary>
        internal static string BuiltFor { get; } = ReadBuiltFor();

        /// <summary>Running game version, e.g. <c>0.30i</c>; null when unreadable.</summary>
        internal static string Running
        {
            get
            {
                try
                {
                    return Application.version;
                }
                catch
                {
                    return null;
                }
            }
        }

        /// <summary>Current game version, e.g. <c>0.30i</c>; the build target when the running version cannot be read, null when neither can. (The preloader judges mod package game versions by its own build target.)</summary>
        internal static string Current
        {
            get
            {
                string version = Running ?? BuiltFor;
                return string.IsNullOrEmpty(version) ? null : version;
            }
        }

        /// <summary>Whether the versions mismatch; on mismatch the Loader should start no subsystems.</summary>
        internal static bool Blocked { get; private set; }

        /// <summary>Whether the player chose "Continue" in the notice; once true, <see cref="DrawNotice"/> draws nothing more and <see cref="GameVersionNotice"/> destroys itself.</summary>
        internal static bool NoticeDismissed => dismissed;

        /// <summary>Runs the check and returns a description for the log; null when the versions match (or cannot be judged).</summary>
        internal static string Check()
        {
            string built = BuiltFor;
            string running = Running;

            // If either side cannot be read nothing can be concluded: let it pass, and the caller logs a warning.
            if (string.IsNullOrEmpty(built) || string.IsNullOrEmpty(running))
            {
                return null;
            }

            if (string.Equals(built, running, StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            Blocked = true;
            // No module or localization table is loaded at this point, so the Chinese and English texts are hardcoded here.
            problemZh = $"这份摇篮模组（CradleLoader）是为 AliceInCradle {built} 编译的，当前游戏版本是 {running}，两者不兼容。\n"
                + "请安装与游戏版本对应的摇篮模组。本次启动不会加载摇篮模组，依赖它的模组也可能无法正常工作。";
            problemEn = $"This CradleLoader build targets AliceInCradle {built}, but the running game is {running}.\n"
                + "Please install the CradleLoader build for your game version. CradleLoader will not load this session, "
                + "and mods that depend on it may not work.";
            return $"Game version mismatch: built for {built}, running {running}. CradleLoader will not load.";
        }

        /// <summary>Called from <see cref="GameVersionNotice"/>'s OnGUI; draws only when the versions mismatch and the player has not dismissed the notice.</summary>
        internal static void DrawNotice()
        {
            if (!Blocked || dismissed)
            {
                return;
            }

            float width = Mathf.Min(720f, Screen.width - 40f);
            float height = Mathf.Min(320f, Screen.height - 40f);
            var rect = new Rect((Screen.width - width) / 2f, (Screen.height - height) / 2f, width, height);
            GUI.ModalWindow(0x434C4756, rect, DrawWindow, "CradleLoader");
        }

        static void DrawWindow(int id)
        {
            textStyle ??= new GUIStyle(GUI.skin.label) { wordWrap = true, fontSize = 16 };

            GUILayout.Space(8f);
            GUILayout.Label(problemZh, textStyle);
            GUILayout.Space(8f);
            GUILayout.Label(problemEn, textStyle);
            GUILayout.FlexibleSpace();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("退出游戏 / Quit", GUILayout.Height(32f)))
            {
                Application.Quit();
            }

            if (GUILayout.Button("不加载摇篮模组继续 / Continue without CradleLoader", GUILayout.Height(32f)))
            {
                dismissed = true;
            }

            GUILayout.EndHorizontal();
        }

        static string ReadBuiltFor()
        {
            try
            {
                foreach (AssemblyMetadataAttribute attribute in typeof(GameVersionGuard).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>())
                {
                    if (attribute.Key == MetadataKey)
                    {
                        return attribute.Value;
                    }
                }
            }
            catch
            {
                // Unreadable counts as an unknown version.
            }

            return null;
        }
    }
}
