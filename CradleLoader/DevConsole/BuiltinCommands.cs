using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using CradleLoader.Addons;
using CradleLoader.API;
using CradleLoader.Errors;
using nel;
using UnityEngine;

namespace CradleLoader.DevConsole
{
    /// <summary>Console and general commands: help, clear, scripts, log, mods, errors, and reading/writing any member.</summary>
    internal static class BuiltinCommands
    {
        [CLCommand("help", Description = "List the commands, or show how to use one.")]
        [CLCommandCompletion(0, "command")]
        private static string Help(string command = null)
        {
            if (command != null)
            {
                ConsoleCommand found = CommandRegistry.Find(command) ?? throw new ConsoleUsageException("Unknown command '" + command + "'.");
                return found.Name + " " + found.Usage + "\n  " + found.Description + "\n  (from " + found.Source + ")";
            }

            var text = new StringBuilder();
            foreach (IGrouping<string, ConsoleCommand> group in CommandRegistry.All.GroupBy(c => c.Source).OrderBy(g => g.Key == "CradleLoader" ? 0 : 1).ThenBy(g => g.Key))
            {
                text.Append("-- ").Append(group.Key).Append(" --\n");
                foreach (ConsoleCommand c in group)
                {
                    text.Append("  ").Append(c.Name);
                    if (c.Usage.Length > 0)
                    {
                        text.Append(' ').Append(c.Usage);
                    }

                    text.Append("   ").Append(c.Description).Append('\n');
                }
            }

            text.Append("Arguments with spaces go in \"quotes\"; separate several commands with ;. Paths for get/set/call: Type.member[index].member, _ is the last result.");
            return text.ToString();
        }

        [CLCommand("clear", Description = "Clear the console.")]
        private static void Clear() => ConsoleLog.Clear();

        [CLCommand("echo", Description = "Print the text.")]
        private static string Echo(params string[] text) => string.Join(" ", text);

        [CLCommand("log", Description = "Which BepInEx log messages show up here: Off, Errors, Warnings or All (for this session; the default is in the settings).")]
        private static string Log(ConsoleLogLevel? level = null)
        {
            if (level != null)
            {
                ConsoleLog.SetLogLevel(level.Value);
            }

            return "Log messages: " + ConsoleLog.Level;
        }

        [CLCommand("run", Description = "Run the commands in a text file, one per line (# comments; wait <frames> or wait <seconds>s pauses). Relative paths start in BepInEx/config/CradleLoader/.")]
        private static IEnumerator Run(string file)
        {
            string path = Path.IsPathRooted(file) ? file : Path.Combine(BepInEx.Paths.ConfigPath, "CradleLoader", file);
            if (!File.Exists(path))
            {
                throw new ConsoleUsageException("No file " + path + ".");
            }

            // Report a missing file here (this is not an iterator, so it throws as soon as the command runs).
            return RunLines(path, File.ReadAllLines(path));
        }

        private static IEnumerator RunLines(string path, string[] lines)
        {
            ConsoleLog.Add("Running " + path + " (" + lines.Length + " lines)", ConsoleLineKind.Dim);
            int failed = 0;
            foreach (string raw in lines)
            {
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal))
                {
                    continue;
                }

                if (string.Equals(line, "wait", StringComparison.OrdinalIgnoreCase))
                {
                    ConsoleLog.Add("wait needs a number of frames or seconds, like wait 30 or wait 1.5s.", ConsoleLineKind.Error);
                    failed++;
                    continue;
                }

                if (line.StartsWith("wait ", StringComparison.OrdinalIgnoreCase))
                {
                    string amount = line.Substring(5).Trim();
                    if (amount.EndsWith("s", StringComparison.OrdinalIgnoreCase) && float.TryParse(amount.TrimEnd('s', 'S'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float seconds))
                    {
                        yield return new WaitForSecondsRealtime(seconds);
                    }
                    else if (int.TryParse(amount, out int frames))
                    {
                        for (int i = 0; i < frames; i++)
                        {
                            yield return null;
                        }
                    }
                    else
                    {
                        ConsoleLog.Add("wait: can't read '" + amount + "'.", ConsoleLineKind.Error);
                        failed++;
                    }

                    continue;
                }

                // Wait for coroutines returned by commands (nested run etc.) to finish before reading the next line.
                var deferred = new List<IEnumerator>();
                if (!CommandRegistry.Execute(line, echo: true, deferred))
                {
                    failed++;
                }

                foreach (IEnumerator routine in deferred)
                {
                    yield return ConsoleRuntime.Guard(routine, "run");
                }

                yield return null;
            }

            ConsoleLog.Add("Done: " + path + (failed == 0 ? "" : " (" + failed + " failed)"), failed == 0 ? ConsoleLineKind.Success : ConsoleLineKind.Warning);
        }

        [CLCommand("mods", Description = "List the mod packages and BepInEx plugins.")]
        private static string Mods()
        {
            var text = new StringBuilder();
            text.Append("Packages:\n");
            foreach (var package in CLAPI.Modules.Packages)
            {
                text.Append("  ").Append(package.Id).Append(' ').Append(package.Version).Append("  ").Append(package.Name).Append("  [").Append(package.State).Append("]\n");
                if (!string.IsNullOrEmpty(package.Problem))
                {
                    text.Append("      ").Append(package.Problem.Replace("\n", "\n      ")).Append('\n');
                }
            }

            text.Append("Plugins:\n");
            foreach (var plugin in CLAPI.Modules.Plugins)
            {
                text.Append("  ").Append(plugin.Metadata.GUID).Append(' ').Append(plugin.Metadata.Version).Append("  ").Append(plugin.Metadata.Name).Append('\n');
            }

            return text.ToString().TrimEnd();
        }

        [CLCommand("errors", Description = "Errors reported by CradleLoader and mods this run (details are in BepInEx/LogOutput.log).")]
        private static string Errors()
        {
            ErrorLog.Entry[] entries = ErrorLog.Entries;
            if (entries.Length == 0)
            {
                return "No errors this run.";
            }

            string list = string.Join("\n", entries.Select(e => "  " + Title.CLErrorNotice.Describe(e) + (e.Site == null ? "" : "  at " + e.Site)));
            int unlisted = ErrorLog.Unlisted;
            return unlisted > 0 ? list + "\n  (" + unlisted + " more kinds are not listed; see BepInEx/LogOutput.log)" : list;
        }

        [CLCommand("find", Description = "Find types whose name contains the text (for get/set/call/members).")]
        private static string Find(string text)
        {
            List<Type> types = ObjectPaths.FindTypes(text).Take(60).ToList();
            return types.Count == 0 ? "No type contains '" + text + "'." : string.Join("\n", types.Select(t => "  " + t.FullName.Replace('+', '.') + "  (" + t.Assembly.GetName().Name + ")"));
        }

        [CLCommand("members", Description = "List the fields, properties and methods of a type or value, optionally only those whose name contains the filter.")]
        private static string Members(string path, string filter = "") => ObjectPaths.Members(path, filter);

        [CLCommand("get", Description = "Show a value, e.g. get MTR.AItemIcon.Length or get NelItem.OData[\"fruit_mushroom\"].price.")]
        private static string Get(string path) => ConsoleValues.Format(ObjectPaths.Get(path));

        [CLCommand("set", Description = "Set a field or property, e.g. set Type.field 5.")]
        private static string Set(string path, string value) => path + " = " + ConsoleValues.Format(ObjectPaths.Set(path, value));

        [CLCommand("call", Description = "Call a method with arguments, e.g. call CLAPI.Game.Economy.Add Gold 100.")]
        private static string Call(string path, params string[] args)
        {
            object result = ObjectPaths.Call(path, args);
            return result is VoidResult ? result.ToString() : ConsoleValues.Format(result);
        }
    }

    /// <summary>In-game commands: items, healing, money, flags, maps, Addons content. Requires being in game (load a save or new game).</summary>
    internal static class GameCommands
    {
        private static PR Player => GameBinding.Player ?? throw new ConsoleUsageException("Load a save or start a new game first.");

        private static NelItemManager Items => GameBinding.ItemManager ?? throw new ConsoleUsageException("Load a save or start a new game first.");

        [CLCommand("items", Description = "List items whose key or name contains the filter (Addons items show their id).")]
        private static string ListItems(string filter = "")
        {
            if (NelItem.OData == null)
            {
                throw new ConsoleUsageException("The game hasn't loaded its items yet.");
            }

            var addonIds = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (string id in GameTargets.Completions("addon"))
            {
                string key = GameTargets.AddonItemKey(id);
                if (key != null)
                {
                    addonIds[key] = id;
                }
            }

            var matches = NelItem.OData.Values.Where(x => x != null && (filter.Length == 0
                    || x.key.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0
                    || GameTargets.Name(x).IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0
                    || addonIds.TryGetValue(x.key, out string addonId) && addonId.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0))
                .ToList();
            ItemStorage main = CLAPI.Game.Inventory.Main;
            IEnumerable<string> rows = matches.Take(60).Select(x =>
                "  " + (addonIds.TryGetValue(x.key, out string id) ? id + "  (" + x.key + ")" : x.key) + "  " + GameTargets.Name(x)
                + (main != null && main.getCount(x, -1) > 0 ? "  ×" + main.getCount(x, -1) : ""));
            return matches.Count + " items" + (matches.Count > 60 ? " (first 60)" : "") + "\n" + string.Join("\n", rows);
        }

        [CLCommand("give", Description = "Give the player an item (key, Addons id or name), as if picked up.")]
        private static string Give(NelItem item, int count = 1, int grade = 0)
        {
            if (count < 1)
            {
                throw new ConsoleUsageException("Count must be at least 1.");
            }

            _ = Player;
            int got = Items.getItem(item, count, Mathf.Clamp(grade, 0, 4), false, false, false, false);
            return "Got " + got + "× " + GameTargets.Name(item) + " (" + item.key + ")" + (got < count ? "; the rest didn't fit" : "");
        }

        [CLCommand("take", Description = "Remove an item from the player's storage.")]
        private static string Take(NelItem item, int count = 1)
        {
            _ = Player;
            ItemStorage storage = Items.getStorageFor(item) ?? CLAPI.Game.Inventory.Main;
            int have = storage.getCount(item, -1);
            int remove = Math.Min(count, have);
            if (remove <= 0)
            {
                return "The player has no " + GameTargets.Name(item) + ".";
            }

            storage.Reduce(item, remove, -1, true);
            return "Removed " + remove + "× " + GameTargets.Name(item) + "; " + storage.getCount(item, -1) + " left.";
        }

        [CLCommand("use", Description = "Use an item as the player would: its effects apply (it doesn't need to be in the inventory and isn't used up).")]
        private static string Use(NelItem item, int grade = 0)
        {
            PR player = Player;
            ItemStorage storage = Items.getStorageFor(item) ?? CLAPI.Game.Inventory.Main;
            int result = item.Use(player, storage, Mathf.Clamp(grade, 0, 4), player);
            return "Use " + item.key + " → " + result + (result == 0 ? " (nothing happened / rejected)" : "");
        }

        [CLCommand("heal", Description = "Restore the player's HP and MP and clear EP.")]
        private static string Heal()
        {
            PR player = Player;
            player.cureFull(true, true);
            player.cureHp((int)player.get_maxhp());
            return "HP " + player.get_hp() + "/" + player.get_maxhp() + ", MP " + player.get_mp() + "/" + player.get_maxmp();
        }

        [CLCommand("money", Description = "Show the gold, or add (negative: spend) some.")]
        private static string Money(int? amount = null)
        {
            if (amount is int value && value != 0)
            {
                _ = Player;
                if (value > 0)
                {
                    CLAPI.Game.Economy.Add(GameCurrency.Gold, value);
                }
                else
                {
                    long spend = Math.Min(-(long)value, int.MaxValue);
                    if (!CLAPI.Game.Economy.Spend(GameCurrency.Gold, (int)spend))
                    {
                        throw new ConsoleUsageException("Not enough gold.");
                    }
                }
            }

            return "Gold: " + CLAPI.Game.Economy.GetAmount(GameCurrency.Gold);
        }

        [CLCommand("flag", Description = "Show or set a story flag (GF named flag).")]
        private static string Flag(string key, bool? value = null)
        {
            if (!CLAPI.Game.Progress.IsReady)
            {
                throw new ConsoleUsageException("Load a save or start a new game first.");
            }

            if (value != null)
            {
                if (!CLAPI.Game.Progress.SetFlag(key, value.Value))
                {
                    throw new ConsoleUsageException("'" + key + "' isn't a flag of this game version; flags can't be created.");
                }
            }

            return key + " = " + (CLAPI.Game.Progress.IsFlagDefined(key) ? (CLAPI.Game.Progress.GetFlag(key) ? "true" : "false") : "(not set)");
        }

        [CLCommand("map", Description = "Show the current map, or jump to another one (no transition, player goes to the map's start point).")]
        private static string Map(string key = null)
        {
            if (key != null)
            {
                _ = Player;
                try
                {
                    if (CLAPI.Game.World.ChangeMap(key) == null)
                    {
                        throw new ConsoleUsageException("Load a save or start a new game first.");
                    }
                }
                catch (ArgumentException ex)
                {
                    throw new ConsoleUsageException(ex.Message);
                }
            }

            return "Map: " + (CLAPI.Game.World.CurrentMap?.key ?? "(none)");
        }

        [CLCommand("addons", Description = "List the Addons items, plugins and skills with their state.")]
        private static string Addons()
        {
            var catalog = CLAddonsAPI.Catalog ?? throw new ConsoleUsageException("Addons isn't ready.");
            var state = CLAddonsAPI.State;
            ItemStorage main = CLAPI.Game.Inventory.Main;
            var text = new StringBuilder();
            text.Append("Items:\n");
            foreach (var registration in catalog.Items.OrderBy(x => x.Item.Id))
            {
                NelItem native = NelItem.GetById(GameTargets.AddonItemKey(registration.Item.Id), true);
                text.Append("  ").Append(registration.Item.Id).Append("  ").Append(native == null ? "(not installed)" : GameTargets.Name(native));
                if (native != null && main != null)
                {
                    text.Append("  ×").Append(main.getCount(native, -1));
                }

                text.Append(registration.Item.BehaviorType == null ? "" : "  OnUse").Append('\n');
            }

            text.Append("Plugins:\n");
            foreach (var plugin in catalog.Plugins.OrderBy(x => x.Id))
            {
                text.Append("  ").Append(plugin.Id).Append("  from ").Append(plugin.ItemId).Append("  ")
                    .Append(state.IsObtained(plugin.Id) ? "obtained" : "-").Append(state.IsEnabled(plugin.Id) ? ", equipped" : "").Append('\n');
            }

            text.Append("Skills:\n");
            foreach (var skill in catalog.Skills.OrderBy(x => x.Id))
            {
                text.Append("  ").Append(skill.Id).Append("  from ").Append(skill.ItemId).Append(" (").Append(skill.Unlock).Append(")  ")
                    .Append(state.IsObtained(skill.Id) ? "learned" : "-").Append(state.IsEnabled(skill.Id) ? ", on" : "").Append('\n');
            }

            return text.ToString().TrimEnd();
        }

        public enum PluginAction
        {
            Show,
            Get,
            Drop,
            On,
            Off,
        }

        public enum SkillAction
        {
            Show,
            Learn,
            Forget,
            On,
            Off,
            Trigger,
        }

        [CLCommand("plugin", Description = "Show, get, drop, equip (on) or unequip (off) an Addons plugin.")]
        [CLCommandCompletion(0, "plugin")]
        private static string Plugin(string id, PluginAction action = PluginAction.Show)
        {
            if (CLAddonsAPI.Catalog?.GetPlugin(id) == null)
            {
                throw new ConsoleUsageException("No Addons plugin '" + id + "'. See addons.");
            }

            bool ok = action switch
            {
                PluginAction.Get => CLAddonsAPI.SetPluginObtained(id, true),
                PluginAction.Drop => CLAddonsAPI.SetPluginObtained(id, false),
                PluginAction.On => CLAddonsAPI.SetPluginEnabled(id, true),
                PluginAction.Off => CLAddonsAPI.SetPluginEnabled(id, false),
                _ => true,
            };
            string status = id + ": " + (CLAddonsAPI.State.IsObtained(id) ? "obtained" : "not obtained") + (CLAddonsAPI.State.IsEnabled(id) ? ", equipped" : "")
                + "  (slots " + ENHA.using_slot + "/" + ENHA.max_slot + ")";
            if (ok)
            {
                return status;
            }

            string reason = action == PluginAction.On && CLAddonsAPI.State.IsObtained(id)
                ? "not enough free enhancer slots; unequip something, or give enhancer_slot"
                : "is a save loaded" + (action == PluginAction.On ? ", and is the plugin obtained (plugin " + id + " get)?" : "?");
            throw new ConsoleUsageException(action + " didn't go through: " + reason + ". " + status);
        }

        [CLCommand("skill", Description = "Show, learn, forget, turn on, turn off or trigger (as if its key were pressed) an Addons skill.")]
        [CLCommandCompletion(0, "skill")]
        private static string Skill(string id, SkillAction action = SkillAction.Show)
        {
            if (CLAddonsAPI.Catalog?.GetSkill(id) == null)
            {
                throw new ConsoleUsageException("No Addons skill '" + id + "'. See addons.");
            }

            bool ok = action switch
            {
                SkillAction.Learn => CLAddonsAPI.SetSkillObtained(id, true),
                SkillAction.Forget => CLAddonsAPI.SetSkillObtained(id, false),
                SkillAction.On => CLAddonsAPI.SetSkillEnabled(id, true),
                SkillAction.Off => CLAddonsAPI.SetSkillEnabled(id, false),
                SkillAction.Trigger => CLAddonsAPI.TriggerSkill(id),
                _ => true,
            };
            var definition = CLAddonsAPI.Catalog.GetSkill(id);
            string status = id + ": " + (CLAddonsAPI.State.IsObtained(id) ? "learned" : "not learned") + (CLAddonsAPI.State.IsEnabled(id) ? ", on" : "")
                + (string.IsNullOrEmpty(definition.TriggerKey) ? ", passive" : ", key " + CradleLoader.Addons.Authoring.AddonSkillKeys.Display(definition.TriggerKey));
            if (ok)
            {
                return action == SkillAction.Trigger ? "Triggered. " + status : status;
            }

            string reason = action == SkillAction.Trigger
                ? (string.IsNullOrEmpty(definition.TriggerKey) ? "the skill has no trigger key" : "the skill must be learned and on (and its Trigger threw, if it's both — see the log)")
                : "is a save loaded?";
            throw new ConsoleUsageException(action + " didn't go through: " + reason + ". " + status);
        }
    }
}
