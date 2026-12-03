using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using BepInEx;
using CradleLoader;
using CradleLoader.Loader;
using UnityEngine;

namespace CLTest
{
    /// <summary>
    /// 游戏内测试模组的入口，打包成 .cmod（cltest.main）。标题画面跑 Startup 阶段；
    /// 有 World 阶段的测试时，等玩家进入游戏世界再跑；跑完写报告。
    /// </summary>
    public class TestMod : CLMod
    {
        internal static TestMod Instance;

        internal static readonly List<TestResult> Results = new();
        internal static string Hint;

        TestRunner runner;
        string phase = "等待数据加载";
        bool finished;
        string reportPath;
        GUIStyle boxStyle;

        protected void Awake()
        {
            Instance = this;
            Logger.LogInfo("[CLTest] Awake");
        }

        protected override void OnDataLoaded()
        {
            Logger.LogInfo("[CLTest] OnDataLoaded");
            runner = new TestRunner(typeof(TestMod).Assembly);
            StartCoroutine(RunAll());
        }

        IEnumerator RunAll()
        {
            // 等游戏资源加载完：OnDataLoaded 时材质、字体还没好，这时建界面会 NullReferenceException。
            // 再等几帧，让 CradleLoader 自己的就绪回调跑完。
            phase = "等待游戏资源加载";
            while (!CLAPI.Game.Assets.IsReady)
            {
                yield return null;
            }

            yield return Wait.Frames(5);

            phase = "Startup 阶段（标题画面）";
            Logger.LogMessage($"[CLTest] ===== Startup: {runner.CountOf(Stage.Startup)} tests =====");
            yield return StartCoroutine(runner.Run(Stage.Startup, Record));

            // 没有 World 阶段的测试就不用进游戏世界。
            if (runner.CountOf(Stage.World) > 0)
            {
                WriteReport();

                phase = "等待进入游戏世界";
                Hint = "请读取一个存档或开始新游戏（建议用不要紧的存档，测试会临时改动再还原少量数据）。";
                while (!WorldReady())
                {
                    yield return null;
                }

                // 进世界后让游戏先稳定几秒。
                Hint = "已进入游戏世界，稍等片刻后开始测试……";
                for (int i = 0; i < 180; i++)
                {
                    yield return null;
                }

                Hint = null;
                phase = "World 阶段（游戏世界）";
                Logger.LogMessage($"[CLTest] ===== World: {runner.CountOf(Stage.World)} tests =====");
                yield return StartCoroutine(runner.Run(Stage.World, Record));
            }

            Hint = null;
            phase = "全部完成";
            finished = true;
            WriteReport();
        }

        static bool WorldReady()
        {
            try
            {
                return CLAPI.Game.World.CurrentPlayer != null
                    && CLAPI.Game.World.CurrentMap != null
                    && CLAPI.Game.Progress.IsReady
                    && CLAPI.Game.Inventory.Main != null;
            }
            catch
            {
                return false;
            }
        }

        void Record(TestResult result)
        {
            Results.Add(result);
            string line = $"[CLTest] [{result.Outcome.ToString().ToUpperInvariant()}] {result.Stage} / {result.Name}"
                + (string.IsNullOrEmpty(result.Message) ? string.Empty : " — " + result.Message);
            switch (result.Outcome)
            {
                case Outcome.Fail:
                    Logger.LogError(line);
                    break;
                case Outcome.Skip:
                    Logger.LogWarning(line);
                    break;
                default:
                    Logger.LogInfo(line);
                    break;
            }
        }

        void WriteReport()
        {
            try
            {
                var text = new StringBuilder();
                text.AppendLine("CradleLoader 自动测试报告");
                text.AppendLine($"时间: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
                text.AppendLine($"游戏版本: {Application.version}");
                text.AppendLine($"进度: {phase}");
                text.AppendLine(Summary());
                text.AppendLine();
                foreach (TestResult result in Results)
                {
                    text.AppendLine($"[{result.Outcome.ToString().ToUpperInvariant()}] {result.Stage} / {result.Name} ({result.Frames} frames)");
                    if (!string.IsNullOrEmpty(result.Message))
                    {
                        text.AppendLine("    " + result.Message.Replace("\n", "\n    "));
                    }
                }

                reportPath = Path.Combine(Paths.BepInExRootPath, "CLTest-report.txt");
                File.WriteAllText(reportPath, text.ToString(), new UTF8Encoding(false));
                Logger.LogMessage($"[CLTest] {Summary()} Report: {reportPath}");
            }
            catch (Exception ex)
            {
                Logger.LogError("[CLTest] Failed to write the report: " + ex);
            }
        }

        static string Summary()
        {
            int pass = Results.Count(r => r.Outcome == Outcome.Pass);
            int fail = Results.Count(r => r.Outcome == Outcome.Fail);
            int skip = Results.Count(r => r.Outcome == Outcome.Skip);
            return $"通过 {pass}，失败 {fail}，跳过 {skip}";
        }

        protected void OnGUI()
        {
            boxStyle ??= new GUIStyle(GUI.skin.box)
            {
                alignment = TextAnchor.UpperLeft,
                wordWrap = true,
                fontSize = 15,
                richText = true,
            };

            var text = new StringBuilder();
            text.AppendLine("<b>CradleLoader 自动测试</b>  " + phase);
            text.AppendLine(Summary());
            if (runner?.Current != null)
            {
                text.AppendLine("正在跑：" + runner.Current);
            }

            if (Hint != null)
            {
                text.AppendLine("<color=#ffd75e>" + Hint + "</color>");
            }

            foreach (TestResult failed in Results.Where(r => r.Outcome == Outcome.Fail).Take(6))
            {
                string message = failed.Message ?? string.Empty;
                int newline = message.IndexOf('\n');
                if (newline >= 0)
                {
                    message = message.Substring(0, newline);
                }

                text.AppendLine($"<color=#ff7070>失败：{failed.Name} — {message}</color>");
            }

            if (finished && reportPath != null)
            {
                text.AppendLine("报告：" + reportPath);
            }

            string content = text.ToString().TrimEnd();
            float width = Mathf.Min(620f, Screen.width - 20f);
            float height = boxStyle.CalcHeight(new GUIContent(content), width) + 8f;
            GUI.Box(new Rect(10f, 10f, width, height), content, boxStyle);
        }
    }
}
