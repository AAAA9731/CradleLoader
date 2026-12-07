using System.Collections.Generic;
using System.Globalization;
using CradleLoader.Magic.Game;
using m2d;
using nel;
using UnityEngine;

namespace CradleLoader.DevConsole
{
    /// <summary>
    /// Game tab: current map, player state, frame rate, enemies present (read-only), plus heal and copy-position buttons.
    /// </summary>
    internal sealed class GameDebugTab : IDebugTab
    {
        private const int MaxEnemyRows = 40;
        private const float LabelWidth = 96f;

        private readonly List<NelEnemy> enemies = new List<NelEnemy>();
        private float fps;

        public string Title => "Game";

        public bool Available => true;

        public void Shown()
        {
        }

        public void Hidden()
        {
        }

        public void Draw()
        {
            Map2d map = CLAPI.Game.World.CurrentMap;
            PR player = CLAPI.Game.World.CurrentPlayer;

            // Updated only on Repaint (once per frame), exponential smoothing with factor 0.1.
            if (Event.current.type == EventType.Repaint && Time.unscaledDeltaTime > 0f)
            {
                float instant = 1f / Time.unscaledDeltaTime;
                fps = fps <= 0f ? instant : Mathf.Lerp(fps, instant, 0.1f);
            }

            Row("Map", map == null ? "(none)" : map.key);
            if (player == null)
            {
                GUILayout.Label("No player on the map. Load a save or start a new game.");
            }
            else
            {
                Row("Position", Num(player.x, "0.00") + ", " + Num(player.y, "0.00") + " (tiles)");
                Row("HP", Num(player.get_hp(), "0") + " / " + Num(player.get_maxhp(), "0"));
                Row("MP", Num(player.get_mp(), "0") + " / " + Num(player.get_maxmp(), "0"));
                Row("EP", Num(player.get_ep(), "0") + " / " + Num(MDAT.ep_max, "0"));
                Row("State", player.get_current_state().ToString());
                Row("Staff", StaffText(player));
                Row("Magic", MagicText(player));
            }

            Row("Frame", Time.frameCount.ToString(CultureInfo.InvariantCulture));
            Row("FPS", Num(fps, "0.0"));
            Row("Time scale", Num(Time.timeScale, "0.00"));

            bool wasEnabled = GUI.enabled;
            GUILayout.BeginHorizontal();
            GUI.enabled = wasEnabled && player != null;
            if (GUILayout.Button("Heal", GUILayout.Width(90f)))
            {
                DebugWindow.Later(() => CLAPI.DevConsole.Execute("heal"));
            }

            if (GUILayout.Button("Copy position", GUILayout.Width(120f)) && player != null)
            {
                string position = (map == null ? string.Empty : map.key) + " "
                    + Num(player.x, "0.00") + " " + Num(player.y, "0.00");
                DebugWindow.Later(() => GUIUtility.systemCopyBuffer = position);
            }

            GUI.enabled = wasEnabled;
            GUILayout.EndHorizontal();

            enemies.Clear();
            M2Mover[] movers = map?.getVectorMover();
            if (movers != null)
            {
                foreach (M2Mover mover in movers)
                {
                    if (mover is NelEnemy enemy && enemy.is_alive)
                    {
                        enemies.Add(enemy);
                    }
                }
            }

            GUILayout.Space(4f);
            GUILayout.Label("Living enemies on this map: " + enemies.Count);
            for (int i = 0; i < enemies.Count && i < MaxEnemyRows; i++)
            {
                NelEnemy enemy = enemies[i];
                GUILayout.BeginHorizontal();
                GUILayout.Label(enemy.key ?? "(unnamed)", GUILayout.ExpandWidth(true));
                GUILayout.Label(Num(enemy.get_hp(), "0") + " / " + Num(enemy.get_maxhp(), "0"), GUILayout.Width(110f));
                GUILayout.Label(player == null ? "-" : Num(Vector2.Distance(new Vector2(player.x, player.y), new Vector2(enemy.x, enemy.y)), "0.0") + " tiles", GUILayout.Width(80f));
                GUILayout.EndHorizontal();
            }

            if (enemies.Count > MaxEnemyRows)
            {
                GUILayout.Label("... " + (enemies.Count - MaxEnemyRows) + " more");
            }
        }

        private static void Row(string label, string value)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, GUILayout.Width(LabelWidth));
            GUILayout.Label(value);
            GUILayout.EndHorizontal();
        }

        private static string Num(float value, string format) => value.ToString(format, CultureInfo.InvariantCulture);

        private static string StaffText(PR player)
        {
            if (player.Skill == null)
            {
                return "(none)";
            }

            var equip = player.Skill.getCurrentCaneEquip();
            var cane = equip.getSrcCane();
            return cane == null ? "(none)" : cane.key + ", grade " + equip.grade;
        }

        private static string MagicText(PR player)
        {
            MagicSelector selector = player.Skill?.MagicSel;
            if (selector == null)
            {
                return "(none)";
            }

            MGKIND kind = selector.GetCurent();
            return kind.ToString() + (MagicRegistry.IsCustom(kind) ? " (custom)" : string.Empty);
        }
    }
}
