using System;
using System.Reflection;
using UnityEngine;

namespace CradleLoader.Infra
{
    /// <summary>
    /// 校验本程序集编译时针对的游戏版本（构建写入的 <c>AssemblyMetadata("AicGameVersion")</c>）与正在运行的游戏
    /// （<see cref="Application.version"/>）是否一致；按完整版本号（如 0.30i）比较，字母小版本不同也算不一致。
    /// 不一致时 Loader 完全不启动，并用 IMGUI 提示玩家——不依赖任何游戏类型，在错误的游戏版本上也能显示。
    /// </summary>
    internal static class GameVersionGuard
    {
        const string MetadataKey = "AicGameVersion";

        static string problemZh;
        static string problemEn;
        static bool dismissed;
        static GUIStyle textStyle;

        /// <summary>构建时针对的游戏版本，如 <c>0.30i</c>；读不到时为 null。</summary>
        internal static string BuiltFor { get; } = ReadBuiltFor();

        /// <summary>正在运行的游戏版本，如 <c>0.30i</c>；读不到时为 null。</summary>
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

        /// <summary>当前游戏版本，如 <c>0.30i</c>；运行版本读不到时用构建目标，都读不到时为 null。（模组包的游戏版本由预加载器按它自己的构建目标判断。）</summary>
        internal static string Current
        {
            get
            {
                string version = Running ?? BuiltFor;
                return string.IsNullOrEmpty(version) ? null : version;
            }
        }

        /// <summary>版本是否不匹配；不匹配时 Loader 不应启动任何子系统。</summary>
        internal static bool Blocked { get; private set; }

        /// <summary>玩家是否已在提示框里选择"继续"；为 true 后 <see cref="DrawNotice"/> 不再绘制，<see cref="GameVersionNotice"/> 据此销毁自己。</summary>
        internal static bool NoticeDismissed => dismissed;

        /// <summary>执行校验，返回给日志用的说明；版本匹配（或无法判断）时返回 null。</summary>
        internal static string Check()
        {
            string built = BuiltFor;
            string running = Running;

            // 任何一侧读不到都无法下结论：放行，由调用方记一条警告。
            if (string.IsNullOrEmpty(built) || string.IsNullOrEmpty(running))
            {
                return null;
            }

            if (string.Equals(built, running, StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            Blocked = true;
            // 此时各模块与本地化表都没有加载，中英文写死在这里。
            problemZh = $"这份摇篮模组（CradleLoader）是为 AliceInCradle {built} 编译的，当前游戏版本是 {running}，两者不兼容。\n"
                + "请安装与游戏版本对应的摇篮模组。本次启动不会加载摇篮模组，依赖它的模组也可能无法正常工作。";
            problemEn = $"This CradleLoader build targets AliceInCradle {built}, but the running game is {running}.\n"
                + "Please install the CradleLoader build for your game version. CradleLoader will not load this session, "
                + "and mods that depend on it may not work.";
            return $"Game version mismatch: built for {built}, running {running}. CradleLoader will not load.";
        }

        /// <summary>由 <see cref="GameVersionNotice"/> 的 OnGUI 调用；只在版本不匹配且玩家尚未关闭提示时绘制。</summary>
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
                // 读不到就当作未知版本。
            }

            return null;
        }
    }
}
