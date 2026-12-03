using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using CradleLoader;
using CradleLoader.API;

namespace CLTest
{
    /// <summary>
    /// 需要游戏世界的测试。会临时改动少量存档数据（剧情标记、金币、物品、HP/MP），每条测试结束都还原。
    /// 换图测试要玩家自己走一次门。
    /// </summary>
    internal static class WorldTests
    {
        const string Culprit = "CradleLoader 自动测试";

        static GamePlayer Player => Check.NotNull(CLAPI.Game.World.CurrentPlayer, "CurrentPlayer");

        [Test(Stage.World, "世界实例：玩家、地图、物品栏", Order = 0)]
        static void Instances()
        {
            GamePlayer player = Player;
            Check.True(player.IsValid, "player is valid");
            Check.True(ReferenceEquals(player, CLAPI.Game.World.CurrentPlayer), "CurrentPlayer returns the same wrapper");
            GameMap map = Check.NotNull(CLAPI.Game.World.CurrentMap, "CurrentMap");
            Check.True(map.IsValid, "map is valid");
            Check.True(ReferenceEquals(map, CLAPI.Game.World.CurrentMap), "CurrentMap returns the same wrapper");
            Check.True(!string.IsNullOrEmpty(map.Key), "map key");
            Check.True(CLAPI.Game.World.HasMap(map.Key), "HasMap(current key)");
            Check.True(!CLAPI.Game.World.HasMap("cltest_no_such_map"), "HasMap(unknown key) is false");
            Check.NotNull(CLAPI.Game.Inventory.Main, "Inventory.Main");
            Check.True(CLAPI.Game.Progress.IsReady, "Progress.IsReady");
            Check.True(player.MaxHp > 0 && player.Hp <= player.MaxHp, $"HP {player.Hp}/{player.MaxHp}");
        }

        [Test(Stage.World, "目录实例：插件、技能、物品", Order = 1)]
        static void Catalogs()
        {
            IReadOnlyList<GameEnhancer> enhancers = CLAPI.Game.Enhancers.GetAll();
            Check.True(enhancers.Count > 0, "Enhancers.GetAll is not empty");
            Check.True(ReferenceEquals(enhancers[0], CLAPI.Game.Enhancers.Find(enhancers[0].Key)), "Enhancers.Find returns the same instance");
            Check.True(CLAPI.Game.Enhancers.Find("cltest_no_such_enhancer") == null, "unknown enhancer is null");

            IReadOnlyList<GameSkill> skills = CLAPI.Game.Skills.GetAll();
            Check.True(skills.Count > 0, "Skills.GetAll is not empty");
            Check.True(ReferenceEquals(skills[0], CLAPI.Game.Skills.Find(skills[0].Key)), "Skills.Find returns the same instance");

            GameItem item = PickItem();
            Check.True(ReferenceEquals(item, CLAPI.Game.Items.Find(item.Key)), "Items.Find returns the same instance");
            Check.True(CLAPI.Game.Items.Find("cltest_no_such_item") == null, "unknown item is null");
        }

        [Test(Stage.World, "回调：延迟派发、派发前退订、处理函数异常隔离", Order = 10)]
        static IEnumerator StoryFlagCallbacks()
        {
            const string key = "cltest_probe";
            int original = CLAPI.Game.Progress.GetStoryFlag(key);
            int a = 0, c = 0, d = 0;
            StoryFlagChangedEventArgs seen = null;
            EventHandler<StoryFlagChangedEventArgs> handlerA = (_, e) =>
            {
                if (e.Key == key)
                {
                    a++;
                    seen = e;
                }
            };
            EventHandler<StoryFlagChangedEventArgs> handlerB = (_, e) =>
            {
                if (e.Key == key)
                {
                    throw new InvalidOperationException(CoreTests.ExpectedErrorTag + " handler exception isolation");
                }
            };
            EventHandler<StoryFlagChangedEventArgs> handlerC = (_, e) => { if (e.Key == key) c++; };
            EventHandler<StoryFlagChangedEventArgs> handlerD = (_, e) => { if (e.Key == key) d++; };

            CLAPI.Game.Callbacks.StoryFlagChanged += handlerA;
            CLAPI.Game.Callbacks.StoryFlagChanged += handlerB;
            CLAPI.Game.Callbacks.StoryFlagChanged += handlerC;
            CLAPI.Game.Callbacks.StoryFlagChanged += handlerD;
            try
            {
                Check.True(CLAPI.Game.Progress.SetStoryFlag(key, original + 1), "SetStoryFlag returns true");
                Check.Equal(0, a, "handlers are not called synchronously");
                CLAPI.Game.Callbacks.StoryFlagChanged -= handlerD;

                yield return Wait.Until(() => a > 0, 30, "StoryFlagChanged dispatch");
                yield return Wait.Frames(2);
                Check.Equal(1, a, "handler A calls");
                Check.Equal(1, c, "handler C still runs after handler B throws");
                Check.Equal(0, d, "handler removed before dispatch is not called");
                Check.Equal(original, seen.Previous, "Previous");
                Check.Equal(original + 1, seen.Current, "Current");
                Check.Equal(original + 1, CLAPI.Game.Progress.GetStoryFlag(key), "GetStoryFlag");
            }
            finally
            {
                CLAPI.Game.Callbacks.StoryFlagChanged -= handlerA;
                CLAPI.Game.Callbacks.StoryFlagChanged -= handlerB;
                CLAPI.Game.Callbacks.StoryFlagChanged -= handlerC;
                CLAPI.Game.Callbacks.StoryFlagChanged -= handlerD;
                CLAPI.Game.Progress.SetStoryFlag(key, original);
            }

            yield return Wait.Frames(2);
            Check.Equal(1, a, "unsubscribed handler is not called for the restore");
        }

        [Test(Stage.World, "货币：MoneyChanged 每次变化一次", Order = 20)]
        static IEnumerator Money()
        {
            uint before = CLAPI.Game.Economy.GetAmount(GameCurrency.Gold);
            if (before >= CLAPI.Game.Economy.MaxAmount)
            {
                Check.Skip("gold is at the maximum");
            }

            var events = new List<MoneyChangedEventArgs>();
            EventHandler<MoneyChangedEventArgs> handler = (_, e) => { if (e.Currency == GameCurrency.Gold) events.Add(e); };
            CLAPI.Game.Callbacks.MoneyChanged += handler;
            bool restored = false;
            try
            {
                Check.Equal(before + 1, CLAPI.Game.Economy.Add(GameCurrency.Gold, 1), "Add returns the new balance");
                yield return Wait.Until(() => events.Count > 0, 30, "MoneyChanged after Add");
                yield return Wait.Frames(2);
                Check.Equal(1, events.Count, "MoneyChanged count after Add");
                Check.Equal(1L, events[0].Delta, "Delta after Add");

                Check.True(CLAPI.Game.Economy.Spend(GameCurrency.Gold, 1), "Spend succeeds");
                restored = true;
                yield return Wait.Until(() => events.Count > 1, 30, "MoneyChanged after Spend");
                yield return Wait.Frames(2);
                Check.Equal(2, events.Count, "MoneyChanged count after Spend");
                Check.Equal(-1L, events[1].Delta, "Delta after Spend");
                Check.Equal(before, CLAPI.Game.Economy.GetAmount(GameCurrency.Gold), "balance restored");
            }
            finally
            {
                CLAPI.Game.Callbacks.MoneyChanged -= handler;
                if (!restored && CLAPI.Game.Economy.GetAmount(GameCurrency.Gold) > before)
                {
                    CLAPI.Game.Economy.Spend(GameCurrency.Gold, 1);
                }
            }
        }

        static readonly string[] ItemCandidates = { "mtr_bottle0", "mtr_bottle", "fruit_apple0", "fruit_apple" };

        /// <summary>找一个普通、可堆叠、非贵重的物品；先试几个常见键，再翻原版物品表。</summary>
        static GameItem PickItem()
        {
            GameStorage main = CLAPI.Game.Inventory.Main;
            bool Usable(GameItem item) => item != null && !item.IsPrecious && item.StackLimit > 1 && (main == null || main.CanAdd(item));

            foreach (string key in ItemCandidates)
            {
                GameItem item = CLAPI.Game.Items.Find(key);
                if (Usable(item))
                {
                    return item;
                }
            }

            Type nelItem = Type.GetType("nel.NelItem, Assembly-CSharp");
            object table = nelItem?.GetField("OData", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(null);
            if (table is IEnumerable entries)
            {
                foreach (object entry in entries)
                {
                    object value = entry.GetType().GetProperty("Value")?.GetValue(entry) ?? entry;
                    if (value?.GetType().GetField("key")?.GetValue(value) is string key)
                    {
                        GameItem item = CLAPI.Game.Items.Find(key);
                        if (Usable(item) && (item.Category & GameItemCategory.Material) != 0)
                        {
                            return item;
                        }
                    }
                }
            }

            throw new TestSkipped("no ordinary item can be added to the main inventory");
        }

        [Test(Stage.World, "物品栏：ItemAdded / ItemRemoved 各一次", Order = 30)]
        static IEnumerator Inventory()
        {
            GameStorage main = Check.NotNull(CLAPI.Game.Inventory.Main, "Inventory.Main");
            GameItem item = PickItem();
            int before = main.Count(item);
            var added = new List<InventoryChangedEventArgs>();
            var removed = new List<InventoryChangedEventArgs>();
            EventHandler<InventoryChangedEventArgs> onAdded = (_, e) => { if (e.Item == item) added.Add(e); };
            EventHandler<InventoryChangedEventArgs> onRemoved = (_, e) => { if (e.Item == item) removed.Add(e); };
            main.ItemAdded += onAdded;
            main.ItemRemoved += onRemoved;
            bool restored = false;
            try
            {
                Check.Equal(1, main.Add(item, 1), $"Add({item.Key}) returns the added count");
                yield return Wait.Until(() => added.Count > 0, 30, "ItemAdded");
                yield return Wait.Frames(2);
                Check.Equal(1, added.Count, "ItemAdded count");
                Check.Equal(1, added[0].Count, "ItemAdded.Count");
                Check.True(ReferenceEquals(main, added[0].Storage), "ItemAdded.Storage");
                Check.Equal(before + 1, main.Count(item), "count after Add");

                Check.True(main.Remove(item, 1), "Remove returns true");
                restored = true;
                yield return Wait.Until(() => removed.Count > 0, 30, "ItemRemoved");
                yield return Wait.Frames(2);
                Check.Equal(1, removed.Count, "ItemRemoved count");
                Check.Equal(before, main.Count(item), "count restored");
            }
            finally
            {
                main.ItemAdded -= onAdded;
                main.ItemRemoved -= onRemoved;
                if (!restored && main.IsValid && main.Count(item) > before)
                {
                    main.Remove(item, 1);
                }
            }
        }

        [Test(Stage.World, "玩家 HP：伤害与恢复事件", Order = 40)]
        static IEnumerator PlayerHp()
        {
            GamePlayer player = Player;
            int hp = player.Hp;
            if (hp <= 10)
            {
                Check.Skip($"HP too low ({hp})");
            }

            var damage = new List<HpDamageAppliedEventArgs>();
            int recovered = 0;
            EventHandler<HpDamageAppliedEventArgs> onDamage = (_, e) => damage.Add(e);
            EventHandler<RecoveryAppliedEventArgs> onRecovery = (_, e) => recovered += e.HpRestored;
            player.HpDamageApplied += onDamage;
            player.RecoveryApplied += onRecovery;
            int dealt = 0;
            try
            {
                dealt = player.DamageHp(1, force: true);
                if (dealt <= 0)
                {
                    Check.Skip("the game refused the damage (invincible right now?)");
                }

                Check.Equal(hp - dealt, player.Hp, "HP after DamageHp");
                yield return Wait.Until(() => damage.Count > 0, 30, "HpDamageApplied");
                yield return Wait.Frames(2);
                Check.Equal(1, damage.Count, "HpDamageApplied count");
                Check.Equal(dealt, damage[0].Amount, "HpDamageApplied.Amount");

                player.HealHp(dealt);
                Check.Equal(hp, player.Hp, "HP restored by HealHp");
                dealt = 0;
                yield return Wait.Until(() => recovered > 0, 30, "RecoveryApplied");
            }
            finally
            {
                if (player.IsValid)
                {
                    player.HpDamageApplied -= onDamage;
                    player.RecoveryApplied -= onRecovery;
                    if (dealt > 0)
                    {
                        player.HealHp(dealt);
                    }
                }
            }
        }

        [Test(Stage.World, "玩家 MP：MpDamageApplied 只发一次", Order = 41)]
        static IEnumerator PlayerMp()
        {
            GamePlayer player = Player;
            int mp = player.Mp;
            if (mp <= 10)
            {
                Check.Skip($"MP too low ({mp})");
            }

            var damage = new List<MpDamageAppliedEventArgs>();
            EventHandler<MpDamageAppliedEventArgs> onDamage = (_, e) => damage.Add(e);
            player.MpDamageApplied += onDamage;
            int dealt = 0;
            try
            {
                dealt = player.DamageMp(1, force: true);
                if (dealt <= 0)
                {
                    Check.Skip("the game refused the MP damage");
                }

                yield return Wait.Until(() => damage.Count > 0, 30, "MpDamageApplied");
                yield return Wait.Frames(3);
                Check.Equal(1, damage.Count, "MpDamageApplied count");
                Check.Equal(dealt, damage[0].Amount, "MpDamageApplied.Amount");
                Check.Equal(mp - dealt, player.Mp, "MP after DamageMp");
            }
            finally
            {
                if (player.IsValid)
                {
                    player.MpDamageApplied -= onDamage;
                    if (dealt > 0)
                    {
                        player.HealMp(dealt);
                    }
                }
            }
        }

        [Test(Stage.World, "游戏菜单：打开、Current、关闭后失效", Order = 50)]
        static IEnumerator Menu()
        {
            if (CLAPI.Game.Menu.IsOpen)
            {
                Check.Skip("the menu is already open");
            }

            int opened = 0, closed = 0;
            EventHandler<GameMenuOpenedEventArgs> onOpened = (_, _) => opened++;
            CLAPI.Game.Callbacks.GameMenuOpened += onOpened;
            GameMenu menu = null;
            try
            {
                if (!CLAPI.Game.Menu.TryOpen(out menu))
                {
                    Check.Skip("the game refused to open the menu right now");
                }

                menu.Closed += (_, _) => closed++;
                yield return Wait.Until(() => CLAPI.Game.Menu.IsOpen, 180, "menu open");
                yield return Wait.Until(() => opened > 0, 30, "GameMenuOpened");
                Check.Equal(1, opened, "GameMenuOpened count");
                Check.True(ReferenceEquals(menu, CLAPI.Game.Menu.Current), "Menu.Current is the instance from TryOpen");
                yield return Wait.Frames(20);

                menu.Close();
                yield return Wait.Until(() => !CLAPI.Game.Menu.IsOpen, 300, "menu closed");
                yield return Wait.Until(() => closed > 0, 60, "GameMenu.Closed");
                Check.Equal(1, closed, "Closed count");
                Check.True(!menu.IsValid, "menu instance is invalid after closing");
                Check.True(CLAPI.Game.Menu.Current == null, "Menu.Current is null after closing");
            }
            finally
            {
                CLAPI.Game.Callbacks.GameMenuOpened -= onOpened;
                if (menu != null && menu.IsValid)
                {
                    menu.Close(immediate: true);
                }
            }
        }

        [Test(Stage.World, "换图：旧地图失效、玩家不失效、事件次数", Order = 100, TimeoutFrames = 60 * 60 * 6)]
        static IEnumerator MapChange()
        {
            GamePlayer player = Player;
            GameMap oldMap = Check.NotNull(CLAPI.Game.World.CurrentMap, "CurrentMap");
            string oldKey = oldMap.Key;
            int changed = 0, opened = 0, closed = 0;
            bool sawNull = false, counting = true;
            GameMap newMap = null;
            EventHandler<MapChangedEventArgs> onChanged = (_, e) =>
            {
                if (counting)
                {
                    changed++;
                    sawNull |= e.Current == null;
                }
            };
            EventHandler<MapOpenedEventArgs> onOpened = (_, e) =>
            {
                if (newMap == null)
                {
                    opened++;
                    newMap = e.Map;
                }
            };
            CLAPI.Game.Callbacks.MapChanged += onChanged;
            CLAPI.Game.Callbacks.MapOpened += onOpened;
            oldMap.Closed += (_, _) => closed++;
            try
            {
                TestMod.Hint = $"换图测试：请穿过任意一扇门，走到另一张地图（当前地图 {oldKey}；5 分钟内没换图就跳过）。";
                yield return Wait.Until(() => newMap != null, 60 * 60 * 5, "the player changes the map", skipOnTimeout: true);
                TestMod.Hint = null;
                yield return Wait.Frames(10);
                counting = false;

                Check.True(!oldMap.IsValid, "old map instance is invalid");
                Check.Throws<InvalidGameInstanceException>(() => _ = oldMap.Title, "accessing the old map");
                Check.Contains(oldMap.ToString(), "(invalid)", "old map ToString");
                Check.Equal(oldKey, oldMap.Key, "Key still readable on the invalid map");
                Check.Equal(1, closed, "old map Closed count");
                Check.Equal(1, opened, "MapOpened count");
                Check.Equal(2, changed, "MapChanged count (to none, then to the new map)");
                Check.True(sawNull, "MapChanged reported the intermediate 'no map'");
                Check.True(newMap.IsValid, "new map instance is valid");
                Check.True(ReferenceEquals(newMap, CLAPI.Game.World.CurrentMap), "CurrentMap is the opened map");
                Check.True(player.IsValid, "player wrapper survives the map change");
                Check.True(ReferenceEquals(player, CLAPI.Game.World.CurrentPlayer), "CurrentPlayer is still the same wrapper");
                _ = player.Hp;
            }
            finally
            {
                TestMod.Hint = null;
                CLAPI.Game.Callbacks.MapChanged -= onChanged;
                CLAPI.Game.Callbacks.MapOpened -= onOpened;
            }
        }
    }
}
