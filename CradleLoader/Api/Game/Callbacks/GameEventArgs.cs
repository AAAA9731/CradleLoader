using evt;
using m2d;
using nel;
using nel.gm;
using UnityEngine;
using XX;

namespace CradleLoader.API
{
    /// <summary>Common base class of all callback event payloads, carrying the frame number when the event occurred. Game objects in payloads are the vanilla objects themselves, not wrappers.</summary>
    public abstract class GameEventArgs : System.EventArgs
    {
        private protected GameEventArgs()
        {
            Frame = SafeFrame();
        }

        /// <summary>Unity frame number when the event occurred. Events are dispatched synchronously, so it is also the frame in which subscribers are called.</summary>
        public int Frame { get; }

        /// <summary>Unity allows reading the frame number only on the main thread; if an event is ever built on another thread, use 0 instead of throwing.</summary>
        static int SafeFrame()
        {
            try
            {
                return UnityEngine.Time.frameCount;
            }
            catch (UnityEngine.UnityException)
            {
                return 0;
            }
        }
    }

    // -- World lifecycle and saves -----------------------------------------------------

    /// <summary>The world has been built (new game or load).</summary>
    public sealed class WorldStartedEventArgs : GameEventArgs
    {
        internal WorldStartedEventArgs(bool fromSave)
        {
            IsFromSave = fromSave;
        }

        /// <summary>Whether this came from loading a save; <c>false</c> means a new game (including one fallen back to after a failed load).</summary>
        public bool IsFromSave { get; }
    }

    /// <summary>World unload (back to title, or dropping the current world before an in-game load).</summary>
    public sealed class WorldEndedEventArgs : GameEventArgs
    {
        internal WorldEndedEventArgs() { }
    }

    /// <summary>Loading a save failed.</summary>
    public sealed class SaveFailedEventArgs : GameEventArgs
    {
        internal SaveFailedEventArgs(int slot, string reason)
        {
            Slot = slot;
            Reason = reason;
        }

        /// <summary>Save slot; -1 when unknown.</summary>
        public int Slot { get; }

        /// <summary>One-sentence description of the failure reason; <c>null</c> when the game gave no reason.</summary>
        public string Reason { get; }
    }

    /// <summary>Save file write completed.</summary>
    public sealed class SaveWrittenEventArgs : GameEventArgs
    {
        internal SaveWrittenEventArgs(int slot, bool succeeded)
        {
            Slot = slot;
            Succeeded = succeeded;
        }

        /// <summary>Save slot; -1 when unknown.</summary>
        public int Slot { get; }

        /// <summary>Whether the write succeeded: <c>true</c> when the game's <c>SVD.saveBinary</c> returns <c>null</c>, <c>false</c> when it returns a failure reason.</summary>
        public bool Succeeded { get; }
    }

    /// <summary>The autosave flow finished.</summary>
    public sealed class AutosaveCompletedEventArgs : GameEventArgs
    {
        internal AutosaveCompletedEventArgs(bool succeeded)
        {
            Succeeded = succeeded;
        }

        /// <summary>Whether the autosave succeeded: <c>true</c> when the game's <c>COOK.autoSave</c> returned a notice line and <c>COOK.save_failure_announce</c> is empty.</summary>
        public bool Succeeded { get; }
    }

    // -- Language and input -------------------------------------------------------------

    /// <summary>Game language switch completed.</summary>
    public sealed class LocaleChangedEventArgs : GameEventArgs
    {
        internal LocaleChangedEventArgs(string previous, string current)
        {
            Previous = previous;
            Current = current;
        }

        /// <summary>Language code before the switch; <c>null</c> when the language is detected for the first time.</summary>
        public string Previous { get; }

        /// <summary>Language code after the switch, i.e. the game's <c>TX.getCurrentFamily().key</c>, such as <c>en</c> or <c>zh-cn</c>; never empty.</summary>
        public string Current { get; }
    }

    /// <summary>An input action was pressed.</summary>
    public sealed class ActionPressedEventArgs : GameEventArgs
    {
        internal ActionPressedEventArgs(GameInputAction action)
        {
            Action = action;
        }

        /// <summary>The action pressed.</summary>
        public GameInputAction Action { get; }
    }

    /// <summary>An input action was released.</summary>
    public sealed class ActionReleasedEventArgs : GameEventArgs
    {
        internal ActionReleasedEventArgs(GameInputAction action, int heldFrames)
        {
            Action = action;
            HeldFrames = heldFrames;
        }

        /// <summary>The action released.</summary>
        public GameInputAction Action { get; }

        /// <summary>How many frames the hold lasted.</summary>
        public int HeldFrames { get; }
    }

    // -- Maps -----------------------------------------------------------------

    /// <summary>The current map changed.</summary>
    public sealed class MapChangedEventArgs : GameEventArgs
    {
        internal MapChangedEventArgs(Map2d previous, Map2d current)
        {
            Previous = previous;
            Current = current;
        }

        /// <summary>Current map before the change; <c>null</c> when there was no map.</summary>
        public Map2d Previous { get; }

        /// <summary>Current map after the change; <c>null</c> when it became "no map".</summary>
        public Map2d Current { get; }
    }

    /// <summary>
    /// An event about one map, shared by <see cref="CLAPI.Game.Callbacks.MapClosed"/>, <see cref="CLAPI.Game.Callbacks.MapActionInitialized"/>
    /// and <see cref="CLAPI.Game.Callbacks.MapActionClosed"/>.
    /// </summary>
    public sealed class MapEventArgs : GameEventArgs
    {
        internal MapEventArgs(Map2d map)
        {
            Map = map;
        }

        /// <summary>The map the event refers to; in <see cref="CLAPI.Game.Callbacks.MapClosed"/> it may not be the current map (e.g. a submap).</summary>
        public Map2d Map { get; }
    }

    // -- Day/night, weather, danger level -----------------------------------------------------

    /// <summary>Day/night state changed.</summary>
    public sealed class DayNightChangedEventArgs : GameEventArgs
    {
        internal DayNightChangedEventArgs(bool isNight)
        {
            IsNight = isNight;
        }

        /// <summary>Whether it is night after the change, i.e. the game's <c>NightController.isNight()</c> (time slot <c>dlevel % 16</c> at least 9).</summary>
        public bool IsNight { get; }
    }

    /// <summary>Night level changed.</summary>
    public sealed class NightLevelChangedEventArgs : GameEventArgs
    {
        internal NightLevelChangedEventArgs(float previous, float current)
        {
            Previous = previous;
            Current = current;
        }

        /// <summary>Night level before the change; same meaning as <see cref="Current"/>.</summary>
        public float Previous { get; }

        /// <summary>Night level after the change, i.e. the game's <c>NightController.night_level</c>: 0 by day, 1 to 1.5 at night, 0.5 to 0.75 in between.</summary>
        public float Current { get; }
    }

    /// <summary>Danger level changed.</summary>
    public sealed class DangerLevelChangedEventArgs : GameEventArgs
    {
        internal DangerLevelChangedEventArgs(float previous, float current)
        {
            Previous = previous;
            Current = current;
        }

        /// <summary>Danger level before the change; same meaning as <see cref="Current"/>.</summary>
        public float Previous { get; }

        /// <summary>Danger level after the change, same as <see cref="CLAPI.Game.World.DangerLevel"/>: the game's <c>getDangerLevel()</c>, i.e. (base danger + extra danger) / 16, capped at 10.</summary>
        public float Current { get; }
    }

    /// <summary>The current weather combination changed.</summary>
    public sealed class WeatherChangedEventArgs : GameEventArgs
    {
        internal WeatherChangedEventArgs(int previousBits, int currentBits)
        {
            PreviousBits = previousBits;
            CurrentBits = currentBits;
        }

        /// <summary>Weather bit mask before the change, one bit per <see cref="GameWeather"/>.</summary>
        public int PreviousBits { get; }

        /// <summary>Weather bit mask after the change.</summary>
        public int CurrentBits { get; }

        /// <summary>Whether the given weather is present after the change.</summary>
        public bool Has(GameWeather weather) => (CurrentBits & (1 << (int)weather)) != 0;
    }

    // -- Story events -------------------------------------------------------------

    /// <summary>
    /// A story event started running or ended; shared by <see cref="CLAPI.Game.Callbacks.EventOpened"/> and <see cref="CLAPI.Game.Callbacks.EventClosed"/>.
    /// </summary>
    public sealed class StoryEventArgs : GameEventArgs
    {
        internal StoryEventArgs(EvReader reader)
        {
            Event = reader;
        }

        /// <summary>The game's event reader; the event name is <c>Event.name</c>.</summary>
        public EvReader Event { get; }
    }

    // -- Items, storages and currency -------------------------------------------------------

    /// <summary>An item was recorded as obtained.</summary>
    public sealed class ItemObtainedEventArgs : GameEventArgs
    {
        internal ItemObtainedEventArgs(NelItem item, int count, int grade)
        {
            Item = item;
            Count = count;
            Grade = grade;
        }

        /// <summary>The item obtained.</summary>
        public NelItem Item { get; }

        /// <summary>Count actually put into the inventory (overflowing to the home storage when full), greater than 0; what did not fit is not counted.</summary>
        public int Count { get; }

        /// <summary>Grade, 0 to 4.</summary>
        public int Grade { get; }
    }

    /// <summary>A drop was spawned on the map.</summary>
    public sealed class DropCreatedEventArgs : GameEventArgs
    {
        internal DropCreatedEventArgs(NelItemManager.NelItemDrop drop, NelItem item, int count, int grade, Vector2 position)
        {
            Drop = drop;
            Item = item;
            Count = count;
            Grade = grade;
            Position = position;
        }

        /// <summary>The drop object the game created.</summary>
        public NelItemManager.NelItemDrop Drop { get; }

        /// <summary>The item dropped.</summary>
        public NelItem Item { get; }

        /// <summary>Number of items in this drop, i.e. the <c>count</c> the game's <c>dropManual</c> received.</summary>
        public int Count { get; }

        /// <summary>Grade, 0 to 4.</summary>
        public int Grade { get; }

        /// <summary>Map coordinates where it dropped.</summary>
        public Vector2 Position { get; }
    }

    /// <summary>
    /// Items actually entered or left a storage. Shared by <see cref="CLAPI.Game.Callbacks.ItemAdded"/> and <see cref="CLAPI.Game.Callbacks.ItemRemoved"/>.
    /// </summary>
    public sealed class InventoryChangedEventArgs : GameEventArgs
    {
        internal InventoryChangedEventArgs(ItemStorage storage, NelItem item, int count, int grade)
        {
            Storage = storage;
            Item = item;
            Count = count;
            Grade = grade;
        }

        /// <summary>The storage the items entered or left (any <c>ItemStorage</c>: inventory, warehouse, etc.); filter by it when only one storage matters.</summary>
        public ItemStorage Storage { get; }

        /// <summary>The item that entered or left.</summary>
        public NelItem Item { get; }

        /// <summary>Count actually moved, always positive; the direction depends on the event.</summary>
        public int Count { get; }

        /// <summary>Grade, 0 to 4.</summary>
        public int Grade { get; }
    }

    /// <summary>An item transfer between two storages completed.</summary>
    public sealed class ItemsTransferredEventArgs : GameEventArgs
    {
        internal ItemsTransferredEventArgs(ItemStorage source, ItemStorage destination)
        {
            Source = source;
            Destination = destination;
        }

        /// <summary>The storage items were transferred out of, i.e. the one the game's <c>tranferItems</c> was called on.</summary>
        public ItemStorage Source { get; }

        /// <summary>The storage receiving the items.</summary>
        public ItemStorage Destination { get; }
    }

    /// <summary>A non-empty storage was cleared.</summary>
    public sealed class StorageClearedEventArgs : GameEventArgs
    {
        internal StorageClearedEventArgs(ItemStorage storage, int newCapacityRows)
        {
            Storage = storage;
            NewCapacityRows = newCapacityRows;
        }

        /// <summary>The storage cleared.</summary>
        public ItemStorage Storage { get; }

        /// <summary>Capacity in rows after clearing.</summary>
        public int NewCapacityRows { get; }
    }

    /// <summary>An item was actually used.</summary>
    public sealed class ItemUsedEventArgs : GameEventArgs
    {
        internal ItemUsedEventArgs(NelItem item, int grade, int result)
        {
            Item = item;
            Grade = grade;
            Result = result;
        }

        /// <summary>The item used.</summary>
        public NelItem Item { get; }

        /// <summary>Grade of the one used, 0 to 4.</summary>
        public int Grade { get; }

        /// <summary>Result code returned by the game's <c>NelItem.Use</c>, always non-zero (0 means no effect and no event); the meaning of the value depends on the item kind.</summary>
        public int Result { get; }
    }

    /// <summary>A currency balance actually changed.</summary>
    public sealed class MoneyChangedEventArgs : GameEventArgs
    {
        internal MoneyChangedEventArgs(GameCurrency currency, uint previous, uint current)
        {
            Currency = currency;
            Previous = previous;
            Current = current;
        }

        /// <summary>The currency whose balance changed.</summary>
        public GameCurrency Currency { get; }

        /// <summary>Balance before the change.</summary>
        public uint Previous { get; }

        /// <summary>Balance after the change.</summary>
        public uint Current { get; }

        /// <summary>Amount of this change (may be negative).</summary>
        public long Delta => (long)Current - Previous;
    }

    // -- Quests and story flags ---------------------------------------------------------

    /// <summary>
    /// Quest phase changed. Shared by <see cref="CLAPI.Game.Callbacks.QuestStarted"/>, <see cref="CLAPI.Game.Callbacks.QuestUpdated"/>
    /// and <see cref="CLAPI.Game.Callbacks.QuestCompleted"/>.
    /// </summary>
    public sealed class QuestChangedEventArgs : GameEventArgs
    {
        internal QuestChangedEventArgs(string questKey, QuestTracker.QuestProgress progress, int previousPhase, int currentPhase)
        {
            QuestKey = questKey;
            Progress = progress;
            PreviousPhase = previousPhase;
            CurrentPhase = currentPhase;
        }

        /// <summary>The quest key, i.e. the game's <c>QuestProgress.Q.key</c>.</summary>
        public string QuestKey { get; }

        /// <summary>The game's quest progress object (its row in the tracking list).</summary>
        public QuestTracker.QuestProgress Progress { get; }

        /// <summary>Phase before the change; -1 when the quest just started.</summary>
        public int PreviousPhase { get; }

        /// <summary>Phase after the change, i.e. the game's <c>QuestProgress.phase</c>; the quest counts as finished when it is at least the quest's <c>end_phase</c>.</summary>
        public int CurrentPhase { get; }
    }

    /// <summary>A quest was removed from the tracking list (or the finished list).</summary>
    public sealed class QuestRemovedEventArgs : GameEventArgs
    {
        internal QuestRemovedEventArgs(string questKey, QuestTracker.QuestProgress progress)
        {
            QuestKey = questKey;
            Progress = progress;
        }

        /// <summary>Key of the removed quest.</summary>
        public string QuestKey { get; }

        /// <summary>The removed progress row (no longer in any list).</summary>
        public QuestTracker.QuestProgress Progress { get; }
    }

    /// <summary>The highlighted quest at the top of the quest bar changed.</summary>
    public sealed class FocusedQuestChangedEventArgs : GameEventArgs
    {
        internal FocusedQuestChangedEventArgs(QuestTracker.QuestProgress progress)
        {
            Progress = progress;
        }

        /// <summary>The new highlighted quest progress; <c>null</c> when cleared.</summary>
        public QuestTracker.QuestProgress Progress { get; }
    }

    /// <summary>A story flag value actually changed.</summary>
    public sealed class StoryFlagChangedEventArgs : GameEventArgs
    {
        internal StoryFlagChangedEventArgs(string key, int previous, int current)
        {
            Key = key;
            Previous = previous;
            Current = current;
        }

        /// <summary>Flag name, i.e. the <c>key</c> of the game's <c>COOK.setSF</c>.</summary>
        public string Key { get; }

        /// <summary>Value before the change, 0 to 255; 0 for a flag never set.</summary>
        public int Previous { get; }

        /// <summary>Value after the change, 0 to 255 (the game clamps to this range when writing).</summary>
        public int Current { get; }
    }

    // -- Menus -----------------------------------------------------------------

    /// <summary>
    /// The game menu finished opening or closing; shared by <see cref="CLAPI.Game.Callbacks.GameMenuOpened"/> and <see cref="CLAPI.Game.Callbacks.GameMenuClosed"/>.
    /// </summary>
    public sealed class GameMenuEventArgs : GameEventArgs
    {
        internal GameMenuEventArgs(UiGameMenu menu)
        {
            Menu = menu;
        }

        /// <summary>The game's menu object (one instance reused globally).</summary>
        public UiGameMenu Menu { get; }
    }

    // -- Audio -----------------------------------------------------------------

    /// <summary>The current background music track changed.</summary>
    public sealed class BgmChangedEventArgs : GameEventArgs
    {
        internal BgmChangedEventArgs(GameBgmTrack previous, GameBgmTrack current)
        {
            Previous = previous;
            Current = current;
        }

        /// <summary>Track before the change; <c>null</c> when there was none.</summary>
        public GameBgmTrack Previous { get; }

        /// <summary>Track after the change; <c>null</c> when it became "no track".</summary>
        public GameBgmTrack Current { get; }
    }

    /// <summary>Background music play/stop state changed.</summary>
    public sealed class BgmPlaybackChangedEventArgs : GameEventArgs
    {
        internal BgmPlaybackChangedEventArgs(bool isPlaying)
        {
            IsPlaying = isPlaying;
        }

        /// <summary>Whether the foreground background music is sounding after the change, i.e. the game's <c>BGM.isFrontPlaying()</c>.</summary>
        public bool IsPlaying { get; }
    }

    /// <summary>A sound played through <see cref="CLAPI.Game.Audio.Play"/> started successfully.</summary>
    public sealed class SoundPlayedEventArgs : GameEventArgs
    {
        internal SoundPlayedEventArgs(string cue, SndPlayer player)
        {
            Cue = cue;
            Player = player;
        }

        /// <summary>Cue name of the sound played, i.e. the one passed to <see cref="CLAPI.Game.Audio.Play"/>.</summary>
        public string Cue { get; }

        /// <summary>The vanilla player used for this playback; CradleLoader reclaims it (<c>Dispose</c>) when done, so do not use it afterwards.</summary>
        public SndPlayer Player { get; }
    }

    /// <summary>A volume channel's value changed.</summary>
    public sealed class VolumeChangedEventArgs : GameEventArgs
    {
        internal VolumeChangedEventArgs(GameVolumeChannel channel, int previous, int current)
        {
            Channel = channel;
            Previous = previous;
            Current = current;
        }

        /// <summary>The volume channel that changed.</summary>
        public GameVolumeChannel Channel { get; }

        /// <summary>Volume before the change, 0 to 100.</summary>
        public int Previous { get; }

        /// <summary>Volume after the change, 0 to 100.</summary>
        public int Current { get; }
    }

    /// <summary>Volume channel.</summary>
    public enum GameVolumeChannel
    {
        /// <summary>Master volume; the game's <c>SND.master_volume</c>.</summary>
        Master,
        /// <summary>Sound effect volume; the game's <c>SND.volume</c>.</summary>
        Sfx,
        /// <summary>Voice volume; the game's <c>SND.voice_volume</c>.</summary>
        Voice,
        /// <summary>Background music volume; the game's <c>SND.bgm_volume</c>.</summary>
        Bgm,
    }

    // -- Actors and combat -------------------------------------------------------------

    /// <summary>One damage resolution completed (top-level <c>applyDamage</c>, with actual HP and MP loss combined).</summary>
    public sealed class DamageAppliedEventArgs : GameEventArgs
    {
        internal DamageAppliedEventArgs(M2Attackable target, int hpDealt, int mpDealt)
        {
            Target = target;
            HpDealt = hpDealt;
            MpDealt = mpDealt;
        }

        /// <summary>The actor hit (<c>PR</c> for the player, <c>NelEnemy</c> for enemies).</summary>
        public M2Attackable Target { get; }

        /// <summary>HP difference across this resolution (before minus after).</summary>
        public int HpDealt { get; }

        /// <summary>MP difference across this resolution (before minus after).</summary>
        public int MpDealt { get; }
    }

    /// <summary>An actor actually lost HP.</summary>
    public sealed class HpDamageAppliedEventArgs : GameEventArgs
    {
        internal HpDamageAppliedEventArgs(M2Attackable target, int amount, int hpAfter)
        {
            Target = target;
            Amount = amount;
            HpAfter = hpAfter;
        }

        /// <summary>Who lost HP, any <c>M2Attackable</c>: <c>PR</c> for the player, <c>NelEnemy</c> for enemies.</summary>
        public M2Attackable Target { get; }

        /// <summary>HP actually removed, i.e. the return value of the game's <c>applyHpDamage</c>, greater than 0. The game caps it at remaining HP (no cap when the target's <c>overkill</c> is true); it returns 0 for an invincible target and no event is published.</summary>
        public int Amount { get; }

        /// <summary>HP after the damage.</summary>
        public int HpAfter { get; }
    }

    /// <summary>An actor actually lost MP.</summary>
    public sealed class MpDamageAppliedEventArgs : GameEventArgs
    {
        internal MpDamageAppliedEventArgs(M2Attackable target, int amount, int mpAfter)
        {
            Target = target;
            Amount = amount;
            MpAfter = mpAfter;
        }

        /// <summary>Who lost MP, any <c>M2Attackable</c>: <c>PR</c> for the player, <c>NelEnemy</c> for enemies.</summary>
        public M2Attackable Target { get; }

        /// <summary>MP actually removed, i.e. the return value of the game's <c>applyMpDamage</c>, greater than 0; the game already caps it at remaining MP.</summary>
        public int Amount { get; }

        /// <summary>MP after the damage.</summary>
        public int MpAfter { get; }
    }

    /// <summary>An actor actually recovered HP or MP.</summary>
    public sealed class RecoveryAppliedEventArgs : GameEventArgs
    {
        internal RecoveryAppliedEventArgs(M2Attackable target, int hpRestored, int mpRestored)
        {
            Target = target;
            HpRestored = hpRestored;
            MpRestored = mpRestored;
        }

        /// <summary>Who recovered, any <c>M2Attackable</c>: <c>PR</c> for the player, <c>NelEnemy</c> for enemies.</summary>
        public M2Attackable Target { get; }

        /// <summary>HP actually recovered (difference across the game's <c>cureHp</c>).</summary>
        public int HpRestored { get; }

        /// <summary>MP actually recovered (difference across the game's <c>cureMp</c>).</summary>
        public int MpRestored { get; }
    }

    /// <summary>Knockback velocity was applied to an actor.</summary>
    public sealed class KnockbackAppliedEventArgs : GameEventArgs
    {
        internal KnockbackAppliedEventArgs(M2Attackable target, float velocity)
        {
            Target = target;
            Velocity = velocity;
        }

        /// <summary>The actor knocked back: <c>PR</c> for the player, <c>NelEnemy</c> for enemies.</summary>
        public M2Attackable Target { get; }

        /// <summary>Initial knockback velocity applied, i.e. the <c>v0</c> the game's <c>addKnockbackVelocity</c> received: positive is right (+x), negative is left.</summary>
        public float Velocity { get; }
    }

    /// <summary>
    /// An actor's status effect changed. Shared by <see cref="CLAPI.Game.Callbacks.StatusAdded"/>, <see cref="CLAPI.Game.Callbacks.StatusRefreshed"/>
    /// and <see cref="CLAPI.Game.Callbacks.StatusRemoved"/>.
    /// </summary>
    public sealed class StatusChangedEventArgs : GameEventArgs
    {
        internal StatusChangedEventArgs(M2Attackable target, SER status)
        {
            Target = target;
            Status = status;
        }

        /// <summary>The actor with the status effect, any <c>M2Attackable</c>.</summary>
        public M2Attackable Target { get; }

        /// <summary>The game's status effect number.</summary>
        public SER Status { get; }
    }

    /// <summary>The player state machine's state actually changed.</summary>
    public sealed class PlayerStateChangedEventArgs : GameEventArgs
    {
        internal PlayerStateChangedEventArgs(PR player, PR.STATE previous, PR.STATE current)
        {
            Player = player;
            Previous = previous;
            Current = current;
        }

        /// <summary>The player character whose state changed.</summary>
        public PR Player { get; }

        /// <summary>State before the change.</summary>
        public PR.STATE Previous { get; }

        /// <summary>State after the change.</summary>
        public PR.STATE Current { get; }
    }

    /// <summary>The player entered or recovered from the death state; shared by <see cref="CLAPI.Game.Callbacks.PlayerDied"/> and <see cref="CLAPI.Game.Callbacks.PlayerRevived"/>.</summary>
    public sealed class PlayerEventArgs : GameEventArgs
    {
        internal PlayerEventArgs(PR player)
        {
            Player = player;
        }

        /// <summary>The player character who died or revived.</summary>
        public PR Player { get; }
    }

    /// <summary>An enemy state machine's state actually changed.</summary>
    public sealed class EnemyStateChangedEventArgs : GameEventArgs
    {
        internal EnemyStateChangedEventArgs(NelEnemy enemy, NelEnemy.STATE previous, NelEnemy.STATE current)
        {
            Enemy = enemy;
            Previous = previous;
            Current = current;
        }

        /// <summary>The enemy whose state changed.</summary>
        public NelEnemy Enemy { get; }

        /// <summary>State before the change.</summary>
        public NelEnemy.STATE Previous { get; }

        /// <summary>State after the change.</summary>
        public NelEnemy.STATE Current { get; }
    }

    /// <summary>An enemy entered the death state.</summary>
    public sealed class EnemyDiedEventArgs : GameEventArgs
    {
        internal EnemyDiedEventArgs(NelEnemy enemy)
        {
            Enemy = enemy;
        }

        /// <summary>The enemy that died.</summary>
        public NelEnemy Enemy { get; }
    }

    /// <summary>The running fight at a battle point was won: its summoner ran out of enemies to spawn and all of them were defeated.</summary>
    public sealed class BattleWonEventArgs : GameEventArgs
    {
        internal BattleWonEventArgs(M2LpSummon point, bool quiet)
        {
            Point = point;
            Quiet = quiet;
        }

        /// <summary>The battle point whose fight was won.</summary>
        public M2LpSummon Point { get; }

        /// <summary>Whether the point is marked with <c>CLAPI.Game.Battles.SetQuietVictory</c>: the fight ends without the game's victory.</summary>
        public bool Quiet { get; }
    }

    // -- Plugins and skills -------------------------------------------------------------

    /// <summary>A plugin's obtained or enabled state actually changed; the vanilla stat/skill connection recalculation has finished by dispatch time.</summary>
    public sealed class EnhancerChangedEventArgs : GameEventArgs
    {
        internal EnhancerChangedEventArgs(ENHA.Enhancer enhancer, bool wasObtained, bool isObtained, bool wasActive, bool isActive)
        {
            Enhancer = enhancer;
            WasObtained = wasObtained;
            IsObtained = isObtained;
            WasActive = wasActive;
            IsActive = isActive;
        }

        /// <summary>The plugin whose state changed.</summary>
        public ENHA.Enhancer Enhancer { get; }

        /// <summary>Whether it was obtained before the change.</summary>
        public bool WasObtained { get; }

        /// <summary>Whether it is obtained after the change.</summary>
        public bool IsObtained { get; }

        /// <summary>Whether it was enabled before the change.</summary>
        public bool WasActive { get; }

        /// <summary>Whether it is enabled after the change; always <c>false</c> when not obtained.</summary>
        public bool IsActive { get; }
    }

    /// <summary>A skill's obtained, enabled or control mode state actually changed; the vanilla skill connection recalculation has finished by dispatch time.</summary>
    public sealed class SkillChangedEventArgs : GameEventArgs
    {
        internal SkillChangedEventArgs(
            PrSkill skill, bool wasObtained, bool isObtained, bool wasEnabled, bool isEnabled, byte previousManipBits, byte currentManipBits)
        {
            Skill = skill;
            WasObtained = wasObtained;
            IsObtained = isObtained;
            WasEnabled = wasEnabled;
            IsEnabled = isEnabled;
            PreviousManipBits = previousManipBits;
            CurrentManipBits = currentManipBits;
        }

        /// <summary>The skill whose state changed.</summary>
        public PrSkill Skill { get; }

        /// <summary>Whether it was obtained before the change.</summary>
        public bool WasObtained { get; }

        /// <summary>Whether it is obtained after the change.</summary>
        public bool IsObtained { get; }

        /// <summary>Whether it was enabled before the change, i.e. the game's <c>PrSkill.enabled</c>.</summary>
        public bool WasEnabled { get; }

        /// <summary>Whether it is enabled after the change.</summary>
        public bool IsEnabled { get; }

        /// <summary>The game's <c>manip_bits</c> before the change: bit 0 is the enabled bit, bit (n+1) is control mode n.</summary>
        public byte PreviousManipBits { get; }

        /// <summary>The game's <c>manip_bits</c> after the change.</summary>
        public byte CurrentManipBits { get; }
    }
}
