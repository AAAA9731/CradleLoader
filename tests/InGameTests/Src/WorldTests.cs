using System;
using System.Collections;
using System.Collections.Generic;
using CradleLoader;
using CradleLoader.API;
using m2d;
using nel;
using nel.gm;

namespace CLTest
{
    /// <summary>
    /// 需要游戏世界的测试。会临时改动少量存档数据（剧情标记、金币、物品、HP/MP），每条测试结束都还原。
    /// 换图测试要玩家自己走一次门。CLAPI.Game 给的是原版对象，事件是同步派发的：写入返回时订阅者已经被调用过。
    /// </summary>
    internal static class WorldTests
    {
        static PR Player => Check.NotNull(CLAPI.Game.World.CurrentPlayer, "CurrentPlayer");

        [Test(Stage.World, "世界根对象：玩家、地图、物品栏", Order = 0)]
        static void Roots()
        {
            PR player = Player;
            Check.True(ReferenceEquals(player, CLAPI.Game.World.CurrentPlayer), "CurrentPlayer returns the same object");
            Map2d map = Check.NotNull(CLAPI.Game.World.CurrentMap, "CurrentMap");
            Check.True(ReferenceEquals(map, player.Mp), "CurrentMap is the player's map");
            Check.True(!string.IsNullOrEmpty(map.key), "map key");
            Check.True(CLAPI.Game.World.HasMap(map.key), "HasMap(current key)");
            Check.True(!CLAPI.Game.World.HasMap("cltest_no_such_map"), "HasMap(unknown key) is false");
            Check.Throws<ArgumentException>(() => CLAPI.Game.World.ChangeMap("cltest_no_such_map"), "ChangeMap(unknown key)");
            Check.NotNull(CLAPI.Game.Inventory.Main, "Inventory.Main");
            Check.True(CLAPI.Game.Progress.IsReady, "Progress.IsReady");
            Check.True(player.get_maxhp() > 0 && player.get_hp() <= player.get_maxhp(), $"HP {player.get_hp()}/{player.get_maxhp()}");
        }

        [Test(Stage.World, "目录查找：插件、技能、物品", Order = 1)]
        static void Catalogs()
        {
            IReadOnlyList<ENHA.Enhancer> enhancers = CLAPI.Game.Enhancers.GetAll();
            Check.True(enhancers.Count > 0, "Enhancers.GetAll is not empty");
            Check.True(ReferenceEquals(enhancers[0], CLAPI.Game.Enhancers.Find(enhancers[0].key)), "Enhancers.Find returns the catalog object");
            Check.True(CLAPI.Game.Enhancers.Find("cltest_no_such_enhancer") == null, "unknown enhancer is null");
            Check.True(CLAPI.Game.Enhancers.RemainingSlots >= 0, "RemainingSlots");

            IReadOnlyList<PrSkill> skills = CLAPI.Game.Skills.GetAll();
            Check.True(skills.Count > 0, "Skills.GetAll is not empty");
            Check.True(ReferenceEquals(skills[0], CLAPI.Game.Skills.Find(skills[0].key)), "Skills.Find returns the catalog object");
            Check.True(CLAPI.Game.Skills.Find("cltest_no_such_skill") == null, "unknown skill is null");

            NelItem item = PickItem();
            Check.True(ReferenceEquals(item, CLAPI.Game.Items.Find(item.key)), "Items.Find returns the catalog object");
            Check.True(CLAPI.Game.Items.Find("cltest_no_such_item") == null, "unknown item is null");
            Check.True(CLAPI.Game.Quests.Find("cltest_no_such_quest") == null, "unknown quest is null");
            Check.True(!CLAPI.Game.Quests.Remove("cltest_no_such_quest"), "Quests.Remove(unknown) is false");
        }

        [Test(Stage.World, "回调：同步派发、处理函数异常隔离、退订", Order = 10)]
        static void StoryFlagCallbacks()
        {
            const string key = "cltest_probe";
            int original = CLAPI.Game.Progress.GetStoryFlag(key);
            int a = 0, c = 0;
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

            CLAPI.Game.Callbacks.StoryFlagChanged += handlerA;
            CLAPI.Game.Callbacks.StoryFlagChanged += handlerB;
            CLAPI.Game.Callbacks.StoryFlagChanged += handlerC;
            try
            {
                Check.True(CLAPI.Game.Progress.SetStoryFlag(key, original + 1), "SetStoryFlag returns true");
                Check.Equal(1, a, "handler A ran synchronously");
                Check.Equal(1, c, "handler C still runs after handler B throws");
                Check.Equal(original, seen.Previous, "Previous");
                Check.Equal(original + 1, seen.Current, "Current");
                Check.Equal(original + 1, CLAPI.Game.Progress.GetStoryFlag(key), "GetStoryFlag");

                CLAPI.Game.Callbacks.StoryFlagChanged -= handlerC;
                Check.True(CLAPI.Game.Progress.SetStoryFlag(key, original), "restore SetStoryFlag");
                Check.Equal(2, a, "handler A sees the restore");
                Check.Equal(1, c, "unsubscribed handler C is not called");

                Check.True(CLAPI.Game.Progress.SetStoryFlag(key, original), "writing the same value");
                Check.Equal(2, a, "writing the same value is not a change");
            }
            finally
            {
                CLAPI.Game.Callbacks.StoryFlagChanged -= handlerA;
                CLAPI.Game.Callbacks.StoryFlagChanged -= handlerB;
                CLAPI.Game.Callbacks.StoryFlagChanged -= handlerC;
                CLAPI.Game.Progress.SetStoryFlag(key, original);
            }
        }

        [Test(Stage.World, "货币：MoneyChanged 每次变化一次", Order = 20)]
        static void Money()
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
                Check.Equal(1, events.Count, "MoneyChanged count after Add");
                Check.Equal(1L, events[0].Delta, "Delta after Add");

                Check.True(CLAPI.Game.Economy.Spend(GameCurrency.Gold, 1), "Spend succeeds");
                restored = true;
                Check.Equal(2, events.Count, "MoneyChanged count after Spend");
                Check.Equal(-1L, events[1].Delta, "Delta after Spend");
                Check.Equal(before, CLAPI.Game.Economy.GetAmount(GameCurrency.Gold), "balance restored");
                Check.Throws<ArgumentOutOfRangeException>(() => CLAPI.Game.Economy.Add(GameCurrency.Gold, -1), "Add(negative)");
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

        /// <summary>找一个普通、可堆叠、非贵重、主物品栏放得下的物品；先试几个常见键，再翻原版物品表里的材料。</summary>
        static NelItem PickItem()
        {
            ItemStorage main = CLAPI.Game.Inventory.Main;
            bool Usable(NelItem item)
                // 试算（execute = false）时允许新开一行：背包里没有这种物品、但还有空位也算放得下。
                => item != null && !item.is_precious && item.stock > 1 && (main == null || main.Add(item, 1, 0, true, false) >= 1);

            foreach (string key in ItemCandidates)
            {
                NelItem item = CLAPI.Game.Items.Find(key);
                if (Usable(item))
                {
                    return item;
                }
            }

            if (NelItem.OData != null)
            {
                foreach (KeyValuePair<string, NelItem> entry in NelItem.OData)
                {
                    if (Usable(entry.Value) && (entry.Value.category & NelItem.CATEG.MTR) != 0)
                    {
                        return entry.Value;
                    }
                }
            }

            throw new TestSkipped("no ordinary item can be added to the main inventory");
        }

        [Test(Stage.World, "物品栏：ItemAdded / ItemRemoved 各一次", Order = 30)]
        static void Inventory()
        {
            ItemStorage main = Check.NotNull(CLAPI.Game.Inventory.Main, "Inventory.Main");
            NelItem item = PickItem();
            int before = main.getCount(item, -1);
            var added = new List<InventoryChangedEventArgs>();
            var removed = new List<InventoryChangedEventArgs>();
            EventHandler<InventoryChangedEventArgs> onAdded = (_, e) => { if (e.Storage == main && e.Item == item) added.Add(e); };
            EventHandler<InventoryChangedEventArgs> onRemoved = (_, e) => { if (e.Storage == main && e.Item == item) removed.Add(e); };
            CLAPI.Game.Callbacks.ItemAdded += onAdded;
            CLAPI.Game.Callbacks.ItemRemoved += onRemoved;
            bool restored = false;
            try
            {
                // 原版 execute = false 是试算：返回"能放进去几个"，不真的放，也不该发 ItemAdded。
                Check.Equal(1, main.Add(item, 1, 0, true, false), "a dry run reports how many would fit");
                Check.Equal(before, main.getCount(item, -1), "a dry run adds nothing");
                Check.Equal(0, added.Count, "a dry run is not an ItemAdded");

                Check.Equal(1, main.Add(item, 1, 0, true, true), $"Add({item.key}) returns the added count");
                Check.Equal(1, added.Count, "ItemAdded count");
                Check.Equal(1, added[0].Count, "ItemAdded.Count");
                Check.Equal(before + 1, main.getCount(item, -1), "count after Add");

                Check.True(main.Reduce(item, 1, 0, true), "Reduce returns true");
                restored = true;
                Check.Equal(1, removed.Count, "ItemRemoved count");
                Check.Equal(1, removed[0].Count, "ItemRemoved.Count");
                Check.Equal(before, main.getCount(item, -1), "count restored");
            }
            finally
            {
                CLAPI.Game.Callbacks.ItemAdded -= onAdded;
                CLAPI.Game.Callbacks.ItemRemoved -= onRemoved;
                if (!restored && main.getCount(item, -1) > before)
                {
                    main.Reduce(item, 1, 0, true);
                }
            }
        }

        [Test(Stage.World, "玩家 HP：伤害与恢复事件按目标过滤", Order = 40)]
        static void PlayerHp()
        {
            PR player = Player;
            int hp = (int)player.get_hp();
            if (hp <= 10)
            {
                Check.Skip($"HP too low ({hp})");
            }

            var damage = new List<HpDamageAppliedEventArgs>();
            int recovered = 0;
            EventHandler<HpDamageAppliedEventArgs> onDamage = (_, e) => { if (e.Target == player) damage.Add(e); };
            EventHandler<RecoveryAppliedEventArgs> onRecovery = (_, e) => { if (e.Target == player) recovered += e.HpRestored; };
            CLAPI.Game.Callbacks.HpDamageApplied += onDamage;
            CLAPI.Game.Callbacks.RecoveryApplied += onRecovery;
            int dealt = 0;
            try
            {
                dealt = player.applyHpDamage(1, true, null);
                if (dealt <= 0)
                {
                    Check.Skip("the game refused the damage (invincible right now?)");
                }

                Check.Equal(1, damage.Count, "HpDamageApplied count");
                Check.Equal(dealt, damage[0].Amount, "HpDamageApplied.Amount");
                Check.Equal(hp - dealt, damage[0].HpAfter, "HpDamageApplied.HpAfter");

                player.cureHp(dealt);
                Check.Equal(hp, (int)player.get_hp(), "HP restored by cureHp");
                dealt = 0;
                Check.True(recovered > 0, "RecoveryApplied");
            }
            finally
            {
                CLAPI.Game.Callbacks.HpDamageApplied -= onDamage;
                CLAPI.Game.Callbacks.RecoveryApplied -= onRecovery;
                if (dealt > 0)
                {
                    player.cureHp(dealt);
                }
            }
        }

        [Test(Stage.World, "玩家 MP：MpDamageApplied 只发一次", Order = 41)]
        static void PlayerMp()
        {
            PR player = Player;
            int mp = (int)player.get_mp();
            if (mp <= 10)
            {
                Check.Skip($"MP too low ({mp})");
            }

            var damage = new List<MpDamageAppliedEventArgs>();
            EventHandler<MpDamageAppliedEventArgs> onDamage = (_, e) => { if (e.Target == player) damage.Add(e); };
            CLAPI.Game.Callbacks.MpDamageApplied += onDamage;
            int dealt = 0;
            try
            {
                dealt = player.applyMpDamage(1, true, null);
                if (dealt <= 0)
                {
                    Check.Skip("the game refused the MP damage");
                }

                Check.Equal(1, damage.Count, "MpDamageApplied count");
                Check.Equal(dealt, damage[0].Amount, "MpDamageApplied.Amount");
                Check.Equal(mp - dealt, (int)player.get_mp(), "MP after applyMpDamage");
            }
            finally
            {
                CLAPI.Game.Callbacks.MpDamageApplied -= onDamage;
                if (dealt > 0)
                {
                    player.cureMp(dealt);
                }
            }
        }

        [Test(Stage.World, "游戏菜单：Open、Current、打开/关闭事件", Order = 50)]
        static IEnumerator Menu()
        {
            if (CLAPI.Game.Menu.IsOpen)
            {
                Check.Skip("the menu is already open");
            }

            int opened = 0, closed = 0;
            UiGameMenu seen = null;
            EventHandler<GameMenuEventArgs> onOpened = (_, e) =>
            {
                opened++;
                seen = e.Menu;
            };
            EventHandler<GameMenuEventArgs> onClosed = (_, _) => closed++;
            CLAPI.Game.Callbacks.GameMenuOpened += onOpened;
            CLAPI.Game.Callbacks.GameMenuClosed += onClosed;
            try
            {
                if (!CLAPI.Game.Menu.Open())
                {
                    Check.Skip("the game refused to open the menu right now");
                }

                Check.True(CLAPI.Game.Menu.Current == null || opened > 0, "Menu.Current stays null while the request is pending");
                yield return Wait.Until(() => CLAPI.Game.Menu.IsOpen, 180, "menu open");
                Check.Equal(1, opened, "GameMenuOpened count");
                UiGameMenu menu = Check.NotNull(CLAPI.Game.Menu.Current, "Menu.Current");
                Check.True(ReferenceEquals(menu, seen), "GameMenuOpened.Menu is Menu.Current");
                Check.True(CLAPI.Game.Menu.Open(), "Open while open is accepted");
                yield return Wait.Frames(20);

                menu.deactivate(false);
                yield return Wait.Until(() => !CLAPI.Game.Menu.IsOpen, 300, "menu closed");
                Check.Equal(1, closed, "GameMenuClosed count");
                Check.True(CLAPI.Game.Menu.Current == null, "Menu.Current is null after closing");
            }
            finally
            {
                CLAPI.Game.Callbacks.GameMenuOpened -= onOpened;
                CLAPI.Game.Callbacks.GameMenuClosed -= onClosed;
                if (CLAPI.Game.Menu.Current != null)
                {
                    CLAPI.Game.Menu.Current.deactivate(true);
                }
            }
        }

        [Test(Stage.World, "换图：MapChanged 两次、MapClosed、玩家对象不变", Order = 100, TimeoutFrames = 60 * 60 * 6)]
        static IEnumerator MapChange()
        {
            PR player = Player;
            Map2d oldMap = Check.NotNull(CLAPI.Game.World.CurrentMap, "CurrentMap");
            string oldKey = oldMap.key;
            int changed = 0, closed = 0;
            bool sawNull = false, counting = true;
            Map2d newMap = null;
            EventHandler<MapChangedEventArgs> onChanged = (_, e) =>
            {
                if (!counting)
                {
                    return;
                }

                changed++;
                sawNull |= e.Current == null;
                if (e.Current != null && newMap == null)
                {
                    newMap = e.Current;
                }
            };
            EventHandler<MapEventArgs> onClosed = (_, e) => { if (counting && e.Map == oldMap) closed++; };
            CLAPI.Game.Callbacks.MapChanged += onChanged;
            CLAPI.Game.Callbacks.MapClosed += onClosed;
            try
            {
                TestMod.Hint = $"换图测试：请穿过任意一扇门，走到另一张地图（当前地图 {oldKey}；5 分钟内没换图就跳过）。";
                yield return Wait.Until(() => newMap != null, 60 * 60 * 5, "the player changes the map", skipOnTimeout: true);
                TestMod.Hint = null;
                yield return Wait.Frames(10);
                counting = false;

                Check.Equal(1, closed, "old map MapClosed count");
                Check.Equal(2, changed, "MapChanged count (to none, then to the new map)");
                Check.True(sawNull, "MapChanged reported the intermediate 'no map'");
                Check.True(ReferenceEquals(newMap, CLAPI.Game.World.CurrentMap), "CurrentMap is the opened map");
                Check.True(ReferenceEquals(player, CLAPI.Game.World.CurrentPlayer), "the player object survives the map change");
                Check.True(ReferenceEquals(player.Mp, newMap), "the player is on the new map");
            }
            finally
            {
                TestMod.Hint = null;
                CLAPI.Game.Callbacks.MapChanged -= onChanged;
                CLAPI.Game.Callbacks.MapClosed -= onClosed;
            }
        }
    }
}
