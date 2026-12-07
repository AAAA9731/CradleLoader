using System;
using System.Collections.Generic;
using System.Linq;
using CradleLoader.Addons;
using CradleLoader.Addons.Authoring;
using CradleLoader.Addons.Catalog;
using CradleLoader.Addons.Definitions;
using UnityEngine;

namespace CradleLoader.DevConsole
{
    /// <summary>
    /// Addons tab: items, plugins and skills registered by mods (Items/Plugins/Skills of AddonCatalog, excluding vanilla mirrors).
    /// Give on items and the buttons on plugins and skills run the matching console commands; Equip on staffs calls CLAddonsAPI.EquipStaff(id, 0) directly. Buttons are disabled when there is no player.
    /// </summary>
    internal sealed class AddonsDebugTab : IDebugTab
    {
        private const int MaxRows = 150;
        private const float KindWidth = 64f;
        private const float StateWidth = 120f;
        private const float ButtonWidth = 70f;

        private string filter = string.Empty;
        private string notice = string.Empty;
        private int rows;
        private bool truncated;

        // Filtered rows are only recomputed on Layout; other events draw from this list, so the control count matches Layout.
        private readonly List<Row> itemRows = new List<Row>();
        private readonly List<Row> pluginRows = new List<Row>();
        private readonly List<Row> skillRows = new List<Row>();

        public string Title => "Addons";

        public bool Available => CLAddonsAPI.Catalog != null;

        public void Shown()
        {
        }

        public void Hidden()
        {
        }

        public void Draw()
        {
            AddonCatalog catalog = CLAddonsAPI.Catalog;
            if (catalog == null)
            {
                GUILayout.Label("Addons isn't ready.");
                return;
            }

            if (Event.current.type == EventType.Layout)
            {
                BuildRows(catalog);
            }

            bool inGame = CLAPI.Game.World.CurrentPlayer != null;

            GUILayout.BeginHorizontal();
            GUILayout.Label("Filter", GUILayout.Width(48f));
            DebugWindow.NameNext("addons_filter");
            filter = GUILayout.TextField(filter, GUILayout.ExpandWidth(true));
            if (GUILayout.Button("Clear", GUILayout.Width(56f)))
            {
                DebugWindow.Later(() => filter = string.Empty);
            }

            GUILayout.EndHorizontal();

            GUILayout.Label(inGame
                ? "Buttons run the console commands; the result is printed in the console."
                : "Load a save or start a new game to use the buttons.");

            bool wasEnabled = GUI.enabled;
            GUI.enabled = wasEnabled && inGame;

            GUILayout.Space(4f);
            GUILayout.Label("Items (" + catalog.Items.Count + ")");
            foreach (Row row in itemRows)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label(row.Id, GUILayout.ExpandWidth(true));
                GUILayout.Label(row.Kind, GUILayout.Width(KindWidth));
                if (GUILayout.Button("Give", GUILayout.Width(ButtonWidth)))
                {
                    string line = "give " + row.Id;
                    DebugWindow.Later(() => Run(line));
                }

                if (row.IsStaff && GUILayout.Button("Equip", GUILayout.Width(ButtonWidth)))
                {
                    string id = row.Id;
                    DebugWindow.Later(() => Equip(id));
                }

                GUILayout.EndHorizontal();
            }

            GUILayout.Space(4f);
            GUILayout.Label("Plugins (" + catalog.Plugins.Count + ")");
            foreach (Row row in pluginRows)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label(row.Id, GUILayout.ExpandWidth(true));
                GUILayout.Label(row.Kind, GUILayout.Width(KindWidth));
                GUILayout.Label(row.State, GUILayout.Width(StateWidth));
                if (GUILayout.Button("Get", GUILayout.Width(ButtonWidth)))
                {
                    string line = "plugin " + row.Id + " Get";
                    DebugWindow.Later(() => Run(line));
                }

                if (GUILayout.Button("Equip", GUILayout.Width(ButtonWidth)))
                {
                    string line = "plugin " + row.Id + " On";
                    DebugWindow.Later(() => Run(line));
                }

                if (GUILayout.Button("Unequip", GUILayout.Width(ButtonWidth)))
                {
                    string line = "plugin " + row.Id + " Off";
                    DebugWindow.Later(() => Run(line));
                }

                GUILayout.EndHorizontal();
            }

            GUILayout.Space(4f);
            GUILayout.Label("Skills (" + catalog.Skills.Count + ")");
            foreach (Row row in skillRows)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label(row.Id, GUILayout.ExpandWidth(true));
                GUILayout.Label(row.Kind, GUILayout.Width(KindWidth));
                GUILayout.Label(row.State, GUILayout.Width(StateWidth));
                if (GUILayout.Button("Learn", GUILayout.Width(ButtonWidth)))
                {
                    string line = "skill " + row.Id + " Learn";
                    DebugWindow.Later(() => Run(line));
                }

                if (GUILayout.Button("On", GUILayout.Width(ButtonWidth)))
                {
                    string line = "skill " + row.Id + " On";
                    DebugWindow.Later(() => Run(line));
                }

                if (GUILayout.Button("Off", GUILayout.Width(ButtonWidth)))
                {
                    string line = "skill " + row.Id + " Off";
                    DebugWindow.Later(() => Run(line));
                }

                GUILayout.EndHorizontal();
            }

            GUI.enabled = wasEnabled;

            // Both lines are drawn every frame (empty when there is nothing), so the control count does not change with clicks.
            GUILayout.Label(truncated ? "More rows match; narrow the filter to see them (limit " + MaxRows + ")." : string.Empty);
            GUILayout.Label(notice);
        }

        /// <summary>Content of one row, computed on Layout. State null means no state column (items); IsStaff adds an Equip button.</summary>
        private sealed class Row
        {
            public string Id;
            public string Kind;
            public string State;
            public bool IsStaff;
        }

        /// <summary>Recomputes the three row groups and counts rows per the filter; only called in Layout.</summary>
        private void BuildRows(AddonCatalog catalog)
        {
            rows = 0;
            truncated = false;
            itemRows.Clear();
            pluginRows.Clear();
            skillRows.Clear();

            foreach (ItemRegistration registration in catalog.Items.OrderBy(x => x.Item.Id, StringComparer.Ordinal))
            {
                ItemDefinition item = registration.Item;
                if (Accept(item.Id))
                {
                    itemRows.Add(new Row { Id = item.Id, Kind = item.Kind.ToString(), IsStaff = item.Kind == AddonItemKind.Staff });
                }
            }

            var state = CLAddonsAPI.State;
            foreach (PluginDefinition plugin in catalog.Plugins.OrderBy(x => x.Id, StringComparer.Ordinal))
            {
                if (!Accept(plugin.Id))
                {
                    continue;
                }

                bool obtained = state != null && state.IsObtained(plugin.Id);
                bool equipped = state != null && state.IsEnabled(plugin.Id);
                pluginRows.Add(new Row
                {
                    Id = plugin.Id,
                    Kind = "Plugin",
                    State = obtained ? (equipped ? "obtained, equipped" : "obtained") : "-",
                });
            }

            foreach (SkillDefinition skill in catalog.Skills.OrderBy(x => x.Id, StringComparer.Ordinal))
            {
                if (!Accept(skill.Id))
                {
                    continue;
                }

                bool learned = state != null && state.IsObtained(skill.Id);
                bool on = state != null && state.IsEnabled(skill.Id);
                skillRows.Add(new Row
                {
                    Id = skill.Id,
                    Kind = "Skill",
                    State = learned ? (on ? "learned, on" : "learned") : "-",
                });
            }
        }

        private bool Matches(string id)
        {
            string query = filter.Trim();
            return query.Length == 0 || id.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>Filters and counts rows; the three groups share the MaxRows limit, and rows over it are only marked truncated, not drawn.</summary>
        private bool Accept(string id)
        {
            if (!Matches(id))
            {
                return false;
            }

            if (rows >= MaxRows)
            {
                truncated = true;
                return false;
            }

            rows++;
            return true;
        }

        private void Run(string line)
        {
            bool ok = CLAPI.DevConsole.Execute(line);
            notice = (ok ? "Ran: " : "Failed: ") + line + (ok ? string.Empty : " (details in the console)");
        }

        private void Equip(string id)
        {
            bool ok = CLAddonsAPI.EquipStaff(id, 0);
            notice = (ok ? "Equipped " : "Could not equip ") + id + (ok ? string.Empty : " (needs a loaded game)");
        }
    }
}
