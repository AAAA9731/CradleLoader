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
    /// Entry point of the in-game test mod, packed as a .cmod (cltest.main). Runs the Startup stage on the title screen;
    /// when there are World stage tests, waits for the player to enter the game world and runs them; writes a report at the end.
    /// </summary>
    public class TestMod : CLMod
    {
        internal static TestMod Instance;

        internal static readonly List<TestResult> Results = new();
        internal static string Hint;

        TestRunner runner;
        string phase = "Waiting for data to load";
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
            // Wait for game assets: at OnDataLoaded, materials and fonts are not ready yet, and building UI then throws NullReferenceException.
            // Then wait a few more frames so CradleLoader's own ready callbacks finish.
            phase = "Waiting for game assets to load";
            while (!CLAPI.Game.Assets.IsReady)
            {
                yield return null;
            }

            yield return Wait.Frames(5);

            phase = "Startup stage (title screen)";
            Logger.LogMessage($"[CLTest] ===== Startup: {runner.CountOf(Stage.Startup)} tests =====");
            yield return StartCoroutine(runner.Run(Stage.Startup, Record));

            // Without World stage tests there is no need to enter the game world.
            if (runner.CountOf(Stage.World) > 0)
            {
                WriteReport();

                phase = "Waiting to enter the game world";
                Hint = "Load a save or start a new game (preferably a save you don't care about; the tests temporarily change a little data and then restore it).";
                while (!WorldReady())
                {
                    yield return null;
                }

                // Let the game settle for a few seconds after entering the world.
                Hint = "Entered the game world; tests start in a moment...";
                for (int i = 0; i < 180; i++)
                {
                    yield return null;
                }

                Hint = null;
                phase = "World stage (game world)";
                Logger.LogMessage($"[CLTest] ===== World: {runner.CountOf(Stage.World)} tests =====");
                yield return StartCoroutine(runner.Run(Stage.World, Record));
            }

            Hint = null;
            phase = "All done";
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
                text.AppendLine("CradleLoader automated test report");
                text.AppendLine($"Time: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
                text.AppendLine($"Game version: {Application.version}");
                text.AppendLine($"Progress: {phase}");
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
            return $"Passed {pass}, failed {fail}, skipped {skip}";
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
            text.AppendLine("<b>CradleLoader automated tests</b>  " + phase);
            text.AppendLine(Summary());
            if (runner?.Current != null)
            {
                text.AppendLine("Running: " + runner.Current);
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

                text.AppendLine($"<color=#ff7070>Failed: {failed.Name} — {message}</color>");
            }

            if (finished && reportPath != null)
            {
                text.AppendLine("Report: " + reportPath);
            }

            string content = text.ToString().TrimEnd();
            float width = Mathf.Min(620f, Screen.width - 20f);
            float height = boxStyle.CalcHeight(new GUIContent(content), width) + 8f;
            GUI.Box(new Rect(10f, 10f, width, height), content, boxStyle);
        }
    }
}
