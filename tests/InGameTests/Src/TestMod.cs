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
    /// 自动测试模组的入口。它本身就是一个 .cmod 包（cltest.main），所以"包能否正常加载"也在测试范围内。
    /// 标题画面先跑 Startup 阶段；玩家进入游戏世界后跑 World 阶段；全部跑完写报告。
    /// </summary>
    public class TestMod : CLMod
    {
        internal static TestMod Instance;

        // 生命周期记录，给 LoaderTests 检查。
        internal static int AwakeCount;
        internal static int AwakeFrame = -1;
        internal static ModPackage PackageInAwake;
        internal static int DataLoadedCount;
        internal static int DataLoadedFrame = -1;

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
            AwakeCount++;
            AwakeFrame = Time.frameCount;
            PackageInAwake = Package;
            Logger.LogInfo("[CLTest] Awake");
        }

        protected override void OnDataLoaded()
        {
            DataLoadedCount++;
            DataLoadedFrame = Time.frameCount;
            Logger.LogInfo("[CLTest] OnDataLoaded");
            runner = new TestRunner(typeof(TestMod).Assembly);
            StartCoroutine(RunAll());
        }

        IEnumerator RunAll()
        {
            // 等一帧，让 CradleLoader 自己的 Start 跑完。
            yield return null;

            phase = "Startup 阶段（标题画面）";
            Logger.LogMessage($"[CLTest] ===== Startup: {runner.CountOf(Stage.Startup)} tests =====");
            yield return StartCoroutine(runner.Run(Stage.Startup, Record));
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
