using System;
using m2d;
using nel;

namespace CradleLoader.API
{
    /// <summary>
    /// Harmony 补丁发布回调事件的入口，把"事件发生"（补丁职责）和"包装、构造负荷、发布"
    /// （回调层职责）分开，集中在这里处理。
    /// </summary>
    internal static class GameCallbackPublishers
    {
        // ── 角色与战斗 ─────────────────────────────────────────────────────────
        // 下面这些事件都只发到被打角色自己的 channel，没有包装器就没有订阅者，所以用 Peek 不新建。

        internal static void HpDamage(M2Attackable target, int amount, int hpAfter)
        {
            GameCharacter character = GameCharacter.Peek(target);
            if (character == null)
            {
                return;
            }

            character.hpDamageAppliedChannel?.Publish(character, () => new HpDamageAppliedCallbackData(character, amount, hpAfter));
        }

        internal static void MpDamage(M2Attackable target, int amount, int mpAfter)
        {
            GameCharacter character = GameCharacter.Peek(target);
            if (character == null)
            {
                return;
            }

            character.mpDamageAppliedChannel?.Publish(character, () => new MpDamageAppliedCallbackData(character, amount, mpAfter));
        }

        internal static void DamageApplied(M2Attackable target, int hpDealt, int mpDealt)
        {
            GameCharacter character = GameCharacter.Peek(target);
            if (character == null)
            {
                return;
            }

            character.damageAppliedChannel?.Publish(character, () => new DamageAppliedCallbackData(character, hpDealt, mpDealt));
        }

        internal static void Recovery(M2Attackable target, int hp, int mp)
            => GameCharacter.PublishRecovery(GameCharacter.Peek(target), hp, mp);

        internal static void Knockback(M2Attackable target, float velocity)
        {
            GameCharacter character = GameCharacter.Peek(target);
            if (character == null)
            {
                return;
            }

            character.knockbackAppliedChannel?.Publish(character, () => new KnockbackAppliedCallbackData(character, velocity));
        }

        internal static void StatusAdded(M2Attackable target, int statusId)
            => Status(target, static c => c.statusAddedChannel, statusId);

        internal static void StatusRefreshed(M2Attackable target, int statusId)
            => Status(target, static c => c.statusRefreshedChannel, statusId);

        internal static void StatusRemoved(M2Attackable target, int statusId)
            => Status(target, static c => c.statusRemovedChannel, statusId);

        static void Status(
            M2Attackable target, Func<GameCharacter, GameCallbackChannel<StatusChangedCallbackData>> channelOf, int statusId)
        {
            GameCharacter character = GameCharacter.Peek(target);
            if (character == null)
            {
                return;
            }

            channelOf(character)?.Publish(character, () => new StatusChangedCallbackData(character, statusId));
        }

        // ── 生命周期与存读档 ───────────────────────────────────────────────────

        internal static void GameSceneStarted(bool fromSave)
            => GameCallbackChannels.GameSceneStarted.Publish(null, () => new GameSceneStartedCallbackData(fromSave));

        internal static void NewGameStarted()
        {
            // 新游戏重建整个世界，需作废上一局所有实例包装器，避免其指向新世界的对象。
            GameSessionRuntime.ResetWorld();
            GameCallbackChannels.NewGameStarted.Publish(null, () => new NewGameStartedCallbackData());
        }

        internal static void SaveLoaded(int slot)
        {
            GameSessionRuntime.ResetWorld();
            GameCallbackChannels.SaveLoaded.Publish(null, () => new SaveLoadedCallbackData(slot));
        }

        internal static void SaveFailed(int slot, string reason)
            => GameCallbackChannels.SaveFailed.Publish(null, () => new SaveFailedCallbackData(slot, reason));

        internal static void SaveSerialized(int byteCount)
            => GameCallbackChannels.SaveSerialized.Publish(null, () => new SaveSerializedCallbackData(byteCount));

        internal static void SaveWritten(int slot, bool succeeded)
            => GameCallbackChannels.SaveWritten.Publish(null, () => new SaveWrittenCallbackData(slot, succeeded));

        internal static void AutoSaveCompleted(bool succeeded)
            => GameCallbackChannels.AutoSaveCompleted.Publish(null, () => new AutoSaveCompletedCallbackData(succeeded));

        // ── 背包与掉落 ─────────────────────────────────────────────────────────

        internal static void ItemAdded(ItemStorage storage, NelItem item, int count, int grade)
            => InventoryChange(static s => s.itemAddedChannel, storage, item, count, grade);

        internal static void ItemRemoved(ItemStorage storage, NelItem item, int count, int grade)
            => InventoryChange(static s => s.itemRemovedChannel, storage, item, count, grade);

        static void InventoryChange(
            Func<GameStorage, GameCallbackChannel<InventoryChangedCallbackData>> channelOf,
            ItemStorage storage,
            NelItem item,
            int count,
            int grade)
        {
            // Peek 而非 Wrap：没人取过的容器没有订阅者，不值得为一次内部变动新建包装器。
            GameStorage wrapper = GameStorage.Peek(storage);
            if (wrapper == null || count <= 0)
            {
                return;
            }

            GameItem gameItem = GameItem.Wrap(item);
            if (gameItem == null)
            {
                return;
            }

            channelOf(wrapper)?.Publish(wrapper, () => new InventoryChangedCallbackData(wrapper, gameItem, count, grade));
        }

        internal static void ItemsTransferred(ItemStorage source, ItemStorage destination)
        {
            GameStorage from = GameStorage.Peek(source);
            GameStorage to = GameStorage.Peek(destination);
            if (from == null && to == null)
            {
                return;
            }

            if (from != null)
            {
                from.itemsTransferredChannel?.Publish(from, () => new ItemsTransferredCallbackData(from, to));
            }

            if (to != null && !ReferenceEquals(from, to))
            {
                to.itemsTransferredChannel?.Publish(to, () => new ItemsTransferredCallbackData(from, to));
            }
        }

        internal static void ItemObtained(NelItem item, int count, int grade)
        {
            GameItem gameItem = GameItem.Wrap(item);
            if (gameItem == null || count <= 0)
            {
                return;
            }

            GameCallbackChannels.ItemObtained.Publish(null, () => new ItemObtainedCallbackData(gameItem, count, grade));
        }

        internal static void DropCreated(NelItem item, int count, int grade, float x, float y)
        {
            GameItem gameItem = GameItem.Wrap(item);
            if (gameItem == null)
            {
                return;
            }

            GameCallbackChannels.DropCreated.Publish(null, () => new DropCreatedCallbackData(new GameDrop(gameItem, count, grade, new GameVector2(x, y))));
        }

        internal static void ItemUsed(NelItem item, int grade, int result)
            => GameItem.PublishUsed(GameItem.Wrap(item), grade, result);

        // ── 剧情与任务 ─────────────────────────────────────────────────────────

        internal static void StoryFlagChanged(string key, int previous, int current)
            => GameCallbackChannels.StoryFlagChanged.Publish(null, () => new StoryFlagChangedCallbackData(key, previous, current));

        internal static void QuestStarted(string questKey, int phase)
        {
            GameQuest quest = GameQuest.Wrap(questKey);
            if (quest == null)
            {
                return;
            }

            GameCallbackChannels.QuestStarted.Publish(null, () => new QuestChangedCallbackData(quest, -1, phase));
        }

        internal static void QuestUpdated(string questKey, int previousPhase, int currentPhase, bool completed)
            => GameQuest.PublishUpdated(GameQuest.Wrap(questKey), previousPhase, currentPhase, completed);

        internal static void QuestRemoved(string questKey, bool consideredFinished)
            => GameQuest.PublishRemoved(GameQuest.Wrap(questKey), consideredFinished);

        // ── 菜单 ───────────────────────────────────────────────────────────────

        internal static void GameMenuOpened(nel.gm.UiGameMenu native)
        {
            GameMenu menu = GameMenu.Wrap(native);
            if (menu == null)
            {
                return;
            }

            // 不管这次激活是不是经由 Game.Menu.Open/TryOpen 的请求流程达成的（也可能是原版直接调用
            // activate()），都要清掉"待激活"标志：包装器从这一刻起代表一个真正打开的菜单。
            menu.ConfirmActivated();

            GameCallbackChannels.GameMenuOpened.Publish(null, () => new GameMenuOpenedCallbackData(menu));
        }

        internal static void GameMenuClosed(nel.gm.UiGameMenu native)
        {
            GameMenu menu = GameMenu.Peek(native);
            if (menu == null)
            {
                return;
            }

            menu.closedChannel?.Publish(menu, () => new GameMenuClosedCallbackData(menu));

            // 这一次打开到此结束；菜单对象会被原版复用，下次打开换新包装器。摘订阅排在上面的 Closed 派发之后。
            GameMenu.Invalidate(native);
        }
    }
}
