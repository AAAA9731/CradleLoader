using System;
using System.Collections.Generic;
using System.Globalization;
using CradleLoader.API;
using CradleLoader.DevConsole;
using m2d;
using nel;
using UnityEngine;

namespace CradleLoader.AI.Debugging
{
    /// <summary>
    /// Debug 窗口的 AI 页：当前地图上的行为躯体列表，选中躯体的状态、操作按钮、参数和行为树。
    /// 行为树中本次 Tick 执行过的节点着色为结果，其余节点变暗并显示最近一次结果。
    /// </summary>
    internal sealed class AiDebugTab : IDebugTab
    {
        private const int MaxListRows = 300;
        private const int MaxRuleRows = 8;
        private const int MaxTreeRows = 400;
        private const int MaxIndent = 10;
        private const float RowHeight = 20f;
        private const float LabelWidth = 96f;
        private const float IndentWidth = 16f;
        private const float MarkWidth = 18f;

        // 列表各列占行宽的比例，顺序与 ColumnTitle 一致。
        private static readonly string[] ColumnTitle = { "Key", "Kind", "Source", "Behavior", "State", "HP", "Target" };
        private static readonly float[] ColumnShare = { 0.18f, 0.11f, 0.16f, 0.16f, 0.18f, 0.09f, 0.12f };
        private static readonly Color DimColor = new Color(0.5f, 0.5f, 0.5f);
        private static readonly Comparison<AIActor> ByKey = CompareKey;

        private readonly List<AIActor> rows = new List<AIActor>();
        private AIActor selected;
        private string notice;
        private Vector2 listScroll;
        private Vector2 treeScroll;
        private int treeRows;
        private GUIStyle labelStyle;
        private GUIStyle headerStyle;
        private GUIStyle rowStyle;
        private GUIStyle selectedRowStyle;
        private GUIStyle dimStyle;
        private GUIStyle runningStyle;
        private GUIStyle successStyle;
        private GUIStyle failureStyle;

        /// <summary>躯体列表的高度：窗口高度的 30%，不低于 120。</summary>
        private static float ListHeight => Mathf.Max(120f, DebugWindow.Height * 0.3f);

        /// <summary>行为树的高度：窗口高度的 40%，不低于 160。</summary>
        private static float TreeHeight => Mathf.Max(160f, DebugWindow.Height * 0.4f);

        public string Title => "AI";

        public bool Available => true;

        public void Shown()
        {
        }

        public void Hidden()
        {
        }

        public void Draw()
        {
            EnsureStyles();
            // 选中的躯体失效时取消选择；只在 Layout 事件里改，避免同一帧内各事件看到的选择不一致。
            if (Event.current.type == EventType.Layout && selected != null && !selected.IsValid)
            {
                selected = null;
            }

            DrawReplaceRules();
            GUILayout.Space(6f);
            DrawFactions();
            GUILayout.Space(6f);
            DrawActorList(CLAPI.Game.World.CurrentMap);
            GUILayout.Space(6f);
            if (selected == null)
            {
                GUILayout.Label("Click an actor above to select it.");
            }
            else
            {
                DrawSelected(selected);
            }
        }

        private void DrawReplaceRules()
        {
            IReadOnlyList<AIReplaceRule> rules = AIReplaceRegistry.Rules;
            GUILayout.Label("Replace rules: " + rules.Count, headerStyle);
            int shown = Math.Min(rules.Count, MaxRuleRows);
            for (int i = 0; i < shown; i++)
            {
                AIReplaceRule rule = rules[i];
                GUILayout.Label(string.Format(CultureInfo.InvariantCulture, "{0}  {1}  ->  {2}  owner={3}  priority={4}  matched={5}",
                    rule.Kind, rule.Target, rule.BehaviorId, rule.Owner, rule.Priority, rule.Matched), labelStyle);
            }
            if (rules.Count > shown) GUILayout.Label("... " + (rules.Count - shown) + " more");
        }

        private void DrawActorList(Map2d map)
        {
            rows.Clear();
            rows.AddRange(AIActorRegistry.GetActors(map));
            rows.Sort(ByKey);
            GUILayout.Label("Map: " + (map == null ? "(none)" : map.key) + "    Actors on this map: " + rows.Count);

            Rect header = GUILayoutUtility.GetRect(0f, RowHeight, GUILayout.ExpandWidth(true));
            for (int i = 0; i < ColumnTitle.Length; i++)
            {
                GUI.Label(Cell(header, i), ColumnTitle[i], headerStyle);
            }

            listScroll = GUILayout.BeginScrollView(listScroll, GUILayout.Height(ListHeight));
            int shown = Math.Min(rows.Count, MaxListRows);
            for (int i = 0; i < shown; i++)
            {
                DrawActorRow(rows[i]);
            }

            if (rows.Count > shown)
            {
                GUILayout.Label("... " + (rows.Count - shown) + " more");
            }

            GUILayout.EndScrollView();
        }

        private void DrawActorRow(AIActor actor)
        {
            Rect row = GUILayoutUtility.GetRect(0f, RowHeight, GUILayout.ExpandWidth(true));
            if (GUI.Button(row, GUIContent.none, actor == selected ? selectedRowStyle : rowStyle))
            {
                AIActor clicked = actor;
                DebugWindow.Later(() => Select(clicked));
            }

            GUI.Label(Cell(row, 0), actor.Key ?? "(unnamed)", labelStyle);
            GUI.Label(Cell(row, 1), actor.DebugKind, labelStyle);
            GUI.Label(Cell(row, 2), actor.DebugSource, labelStyle);
            GUI.Label(Cell(row, 3), actor.BehaviorId ?? "-", labelStyle);
            GUI.Label(Cell(row, 4), actor.DebugState, labelStyle);
            GUI.Label(Cell(row, 5), Pair(actor.Hp, actor.MaxHp), labelStyle);
            GUI.Label(Cell(row, 6), TargetKey(actor), labelStyle);
        }

        private void DrawSelected(AIActor actor)
        {
            GUILayout.Label("Selected actor", headerStyle);
            Row("Key", actor.Key ?? "(unnamed)");
            Row("Kind", actor.DebugKind);
            Row("Faction", actor.Faction);
            Row("Source", actor.DebugSource);
            Row("Behavior", actor.BehaviorId ?? "-");
            Row("State", actor.DebugState);
            Row("HP", Pair(actor.Hp, actor.MaxHp));
            Row("Position", Num(actor.X) + ", " + Num(actor.Y));
            Row("Velocity", Num(actor.VelocityX) + ", " + Num(actor.VelocityY));
            Row("Facing", actor.Facing.ToString());
            Row("Target", TargetKey(actor));
            if (actor.Character is NelEnemy enemy && enemy.getAI() is NAI nai)
            {
                // 原版敌人自己的 AI：行为树未接管时由它驱动（如不挂行为的己方魔物），这里显示它是否醒着、瞄准谁、执行什么票据。
                Row("Native AI", NativeAiState(actor, nai));
            }

            DrawButtons(actor);
            if (notice != null)
            {
                GUILayout.Label(notice);
            }

            GUILayout.Space(4f);
            DrawParameters(actor);
            GUILayout.Space(4f);
            DrawTree(actor);
        }

        /// <summary>阵营表与非默认的关系。</summary>
        private void DrawFactions()
        {
            GUILayout.Label("Factions: " + string.Join(", ", AiFactions.Defined), headerStyle);
            foreach ((string A, string B, AIFactionRelation Relation) pair in AiFactions.ExplicitRelations())
            {
                GUILayout.Label(pair.A + " - " + pair.B + ": " + pair.Relation, labelStyle);
            }
        }

        private void DrawButtons(AIActor actor)
        {
            bool wasEnabled = GUI.enabled;
            bool hasBehavior = actor.DebugRuntime != null;

            GUILayout.BeginHorizontal();
            GUI.enabled = wasEnabled && hasBehavior;
            if (GUILayout.Button(actor.IsBehaviorEnabled ? "Disable" : "Enable"))
            {
                Queue(actor, a => a.SetBehaviorEnabled(!a.IsBehaviorEnabled));
            }

            if (GUILayout.Button("Detach"))
            {
                Queue(actor, a => a.DetachBehavior());
            }

            if (GUILayout.Button("Reload"))
            {
                Queue(actor, ReloadSelected);
            }

            GUI.enabled = wasEnabled;
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            GUI.enabled = wasEnabled && actor.Target != null;
            if (GUILayout.Button("Clear target"))
            {
                Queue(actor, a => a.ClearTarget());
            }

            GUI.enabled = wasEnabled && CLAPI.Game.World.CurrentPlayer != null;
            if (GUILayout.Button("Target player"))
            {
                Queue(actor, TargetPlayer);
            }

            GUI.enabled = wasEnabled;
            GUILayout.EndHorizontal();
        }

        private void DrawParameters(AIActor actor)
        {
            GUILayout.Label("Parameters (read-only)", headerStyle);
            BehaviorRuntime runtime = actor.DebugRuntime;
            if (runtime == null || runtime.Parameters.Count == 0)
            {
                GUILayout.Label("(none)");
                return;
            }

            foreach (KeyValuePair<string, object> pair in runtime.Parameters)
            {
                GUILayout.Label(pair.Key + " = " + FormatValue(pair.Value));
            }
        }

        private void DrawTree(AIActor actor)
        {
            GUILayout.Label("Behavior tree", headerStyle);
            BehaviorRuntime runtime = actor.DebugRuntime;
            if (runtime == null)
            {
                GUILayout.Label("No behavior attached.");
                return;
            }

            GUILayout.Label("Tick " + runtime.TickIndex.ToString(CultureInfo.InvariantCulture)
                + ". Bright rows ran in the latest tick; dim rows show their last status.");
            treeScroll = GUILayout.BeginScrollView(treeScroll, GUILayout.Height(TreeHeight));
            treeRows = 0;
            DrawNode(runtime.Root, 0, runtime.TickIndex);
            if (treeRows >= MaxTreeRows)
            {
                GUILayout.Label("... more nodes not shown");
            }

            GUILayout.EndScrollView();
        }

        private void DrawNode(BehaviorNode node, int depth, long tickIndex)
        {
            if (treeRows >= MaxTreeRows)
            {
                return;
            }

            treeRows++;
            GUIStyle style = node.LastTickIndex == tickIndex ? StatusStyle(node.LastStatus) : dimStyle;
            GUILayout.BeginHorizontal();
            GUILayout.Space(Math.Min(depth, MaxIndent) * IndentWidth);
            GUILayout.Label(Mark(node.LastStatus), style, GUILayout.Width(MarkWidth));
            GUILayout.Label(node.TypeName + "  " + node.Id, style);
            GUILayout.EndHorizontal();

            IReadOnlyList<BehaviorNode> children = node.DebugChildren;
            for (int i = 0; i < children.Count; i++)
            {
                DrawNode(children[i], depth + 1, tickIndex);
            }
        }

        /// <summary>按钮动作排到下一个 Layout 执行；执行时躯体若已失效则跳过。</summary>
        private static void Queue(AIActor actor, Action<AIActor> action)
        {
            DebugWindow.Later(() =>
            {
                if (actor.IsValid)
                {
                    action(actor);
                }
            });
        }

        private void Select(AIActor actor)
        {
            selected = actor;
            notice = null;
            treeScroll = Vector2.zero;
        }

        private void ReloadSelected(AIActor actor)
        {
            string id = actor.BehaviorId;
            if (id == null)
            {
                return;
            }

            BehaviorRuntime before = actor.DebugRuntime;
            actor.ReloadBehavior(id);
            notice = ReferenceEquals(before, actor.DebugRuntime)
                ? "Reload failed: BehaviorRepository could not create '" + id + "'."
                : null;
        }

        private void TargetPlayer(AIActor actor)
        {
            PR player = CLAPI.Game.World.CurrentPlayer;
            if (player == null)
            {
                notice = "No player on the map.";
                return;
            }

            notice = actor.SetTarget(player) ? null : "SetTarget rejected the player (not on this actor's map, or not alive).";
        }

        private void EnsureStyles()
        {
            if (dimStyle != null)
            {
                return;
            }

            labelStyle = new GUIStyle(GUI.skin.label) { clipping = TextClipping.Clip };
            headerStyle = new GUIStyle(labelStyle) { fontStyle = FontStyle.Bold };
            rowStyle = new GUIStyle(GUI.skin.label);
            selectedRowStyle = new GUIStyle(GUI.skin.label)
            {
                normal = { background = ConsoleView.Solid(new Color(0.2f, 0.32f, 0.5f, 0.8f)) },
            };
            dimStyle = new GUIStyle(labelStyle) { normal = { textColor = DimColor } };
            runningStyle = new GUIStyle(labelStyle) { normal = { textColor = new Color(1f, 0.85f, 0.3f) } };
            successStyle = new GUIStyle(labelStyle) { normal = { textColor = new Color(0.4f, 0.9f, 0.4f) } };
            failureStyle = new GUIStyle(labelStyle) { normal = { textColor = new Color(1f, 0.4f, 0.4f) } };
        }

        private GUIStyle StatusStyle(NodeStatus? status) => status switch
        {
            NodeStatus.Running => runningStyle,
            NodeStatus.Success => successStyle,
            NodeStatus.Failure => failureStyle,
            _ => dimStyle,
        };

        private static string Mark(NodeStatus? status) => status switch
        {
            NodeStatus.Running => "R",
            NodeStatus.Success => "S",
            NodeStatus.Failure => "F",
            _ => ".",
        };

        private static void Row(string label, string value)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, GUILayout.Width(LabelWidth));
            GUILayout.Label(value);
            GUILayout.EndHorizontal();
        }

        private static Rect Cell(Rect row, int column)
        {
            float x = row.x;
            for (int i = 0; i < column; i++)
            {
                x += row.width * ColumnShare[i];
            }

            return new Rect(x + 4f, row.y, row.width * ColumnShare[column] - 8f, row.height);
        }

        private static string Num(float value) => value.ToString("0.00", CultureInfo.InvariantCulture);

        private static string Pair(int current, int max) => string.Format(CultureInfo.InvariantCulture, "{0} / {1}", current, max);

        private static string NativeAiState(AIActor actor, NAI nai)
        {
            string driver = actor.IsBehaviorEnabled ? "paused (behavior tree in control)" : "running";
            string awake = nai.is_awaken ? "awake" : "asleep";
            M2Attackable aim = nai.AimPr;
            string aimKey = aim == null ? "-" : (aim.key ?? aim.GetType().Name);
            NaTicket ticket = nai.getCurTicket();
            string ticketText = ticket == null ? "-" : ticket.type.ToString();
            string gaze = nai.HasF(NAI.FLAG.GAZE) ? ", gazing" : "";
            return driver + ", " + awake + ", aim " + aimKey + ", ticket " + ticketText + gaze;
        }

        private static string TargetKey(AIActor actor)
        {
            M2Attackable target = actor.Target;
            return target == null ? "-" : (target.key ?? "(unnamed)");
        }

        private static string FormatValue(object value) => value == null ? "null" : Convert.ToString(value, CultureInfo.InvariantCulture);

        private static int CompareKey(AIActor a, AIActor b) => string.CompareOrdinal(a.Key ?? string.Empty, b.Key ?? string.Empty);
    }
}
