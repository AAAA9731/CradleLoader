using evt;
using m2d;
using nel;
using nel.gm;
using UnityEngine;
using XX;

namespace CradleLoader.API
{
    /// <summary>所有回调事件负荷的公共基类，统一携带事件发生时的帧号。负荷里的游戏对象就是原版对象本身，不是包装器。</summary>
    public abstract class GameEventArgs : System.EventArgs
    {
        private protected GameEventArgs()
        {
            Frame = SafeFrame();
        }

        /// <summary>事件发生时的 Unity 帧号。事件是同步派发的，它也就是订阅者被调用的那一帧。</summary>
        public int Frame { get; }

        /// <summary>Unity 只许主线程读帧号；万一有事件在别的线程上构造，给 0 而不是抛。</summary>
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

    // ── 世界生命周期与存档 ─────────────────────────────────────────────────────

    /// <summary>世界建好（新游戏或读档）。</summary>
    public sealed class WorldStartedEventArgs : GameEventArgs
    {
        internal WorldStartedEventArgs(bool fromSave)
        {
            IsFromSave = fromSave;
        }

        /// <summary>这次是不是读档进来的；为 <c>false</c> 时是新游戏（含读档失败后落回的新游戏）。</summary>
        public bool IsFromSave { get; }
    }

    /// <summary>世界卸载（回标题、或在游戏里读档前丢掉当前世界）。</summary>
    public sealed class WorldEndedEventArgs : GameEventArgs
    {
        internal WorldEndedEventArgs() { }
    }

    /// <summary>存档读取失败。</summary>
    public sealed class SaveFailedEventArgs : GameEventArgs
    {
        internal SaveFailedEventArgs(int slot, string reason)
        {
            Slot = slot;
            Reason = reason;
        }

        /// <summary>存档槽位；未知时为 -1。</summary>
        public int Slot { get; }

        /// <summary>失败原因的一句话描述；游戏没有给出原因时为 <c>null</c>。</summary>
        public string Reason { get; }
    }

    /// <summary>存档文件写入完成。</summary>
    public sealed class SaveWrittenEventArgs : GameEventArgs
    {
        internal SaveWrittenEventArgs(int slot, bool succeeded)
        {
            Slot = slot;
            Succeeded = succeeded;
        }

        /// <summary>存档槽位；未知时为 -1。</summary>
        public int Slot { get; }

        public bool Succeeded { get; }
    }

    /// <summary>自动保存流程结束。</summary>
    public sealed class AutosaveCompletedEventArgs : GameEventArgs
    {
        internal AutosaveCompletedEventArgs(bool succeeded)
        {
            Succeeded = succeeded;
        }

        public bool Succeeded { get; }
    }

    // ── 语言与输入 ─────────────────────────────────────────────────────────────

    /// <summary>游戏语言切换完成。</summary>
    public sealed class LocaleChangedEventArgs : GameEventArgs
    {
        internal LocaleChangedEventArgs(string previous, string current)
        {
            Previous = previous;
            Current = current;
        }

        /// <summary>切换前的语言代码；首次探到语言时为 <c>null</c>。</summary>
        public string Previous { get; }

        public string Current { get; }
    }

    /// <summary>某个输入动作被按下。</summary>
    public sealed class ActionPressedEventArgs : GameEventArgs
    {
        internal ActionPressedEventArgs(GameInputAction action)
        {
            Action = action;
        }

        public GameInputAction Action { get; }
    }

    /// <summary>某个输入动作被释放。</summary>
    public sealed class ActionReleasedEventArgs : GameEventArgs
    {
        internal ActionReleasedEventArgs(GameInputAction action, int heldFrames)
        {
            Action = action;
            HeldFrames = heldFrames;
        }

        public GameInputAction Action { get; }

        /// <summary>这次按住持续了多少帧。</summary>
        public int HeldFrames { get; }
    }

    // ── 地图 ─────────────────────────────────────────────────────────────────

    /// <summary>当前地图变了。</summary>
    public sealed class MapChangedEventArgs : GameEventArgs
    {
        internal MapChangedEventArgs(Map2d previous, Map2d current)
        {
            Previous = previous;
            Current = current;
        }

        /// <summary>变化前的当前地图；此前没有地图时为 <c>null</c>。</summary>
        public Map2d Previous { get; }

        /// <summary>变化后的当前地图；变成"没有地图"时为 <c>null</c>。</summary>
        public Map2d Current { get; }
    }

    /// <summary>
    /// 一张地图的事件，<see cref="CLAPI.Game.Callbacks.MapClosed"/>、<see cref="CLAPI.Game.Callbacks.MapActionInitialized"/>
    /// 与 <see cref="CLAPI.Game.Callbacks.MapActionClosed"/> 共用。
    /// </summary>
    public sealed class MapEventArgs : GameEventArgs
    {
        internal MapEventArgs(Map2d map)
        {
            Map = map;
        }

        public Map2d Map { get; }
    }

    // ── 日夜、天气、危险度 ─────────────────────────────────────────────────────

    /// <summary>昼夜状态变化。</summary>
    public sealed class DayNightChangedEventArgs : GameEventArgs
    {
        internal DayNightChangedEventArgs(bool isNight)
        {
            IsNight = isNight;
        }

        public bool IsNight { get; }
    }

    /// <summary>夜晚等级变化。</summary>
    public sealed class NightLevelChangedEventArgs : GameEventArgs
    {
        internal NightLevelChangedEventArgs(float previous, float current)
        {
            Previous = previous;
            Current = current;
        }

        public float Previous { get; }

        public float Current { get; }
    }

    /// <summary>危险度变化。</summary>
    public sealed class DangerLevelChangedEventArgs : GameEventArgs
    {
        internal DangerLevelChangedEventArgs(float previous, float current)
        {
            Previous = previous;
            Current = current;
        }

        public float Previous { get; }

        public float Current { get; }
    }

    /// <summary>当前天气组合变化。</summary>
    public sealed class WeatherChangedEventArgs : GameEventArgs
    {
        internal WeatherChangedEventArgs(int previousBits, int currentBits)
        {
            PreviousBits = previousBits;
            CurrentBits = currentBits;
        }

        /// <summary>变化前的天气位掩码，逐位对应 <see cref="GameWeather"/>。</summary>
        public int PreviousBits { get; }

        /// <summary>变化后的天气位掩码。</summary>
        public int CurrentBits { get; }

        /// <summary>变化后是否包含指定天气。</summary>
        public bool Has(GameWeather weather) => (CurrentBits & (1 << (int)weather)) != 0;
    }

    // ── 剧情事件 ─────────────────────────────────────────────────────────────

    /// <summary>
    /// 剧情事件开始运行或结束，<see cref="CLAPI.Game.Callbacks.EventOpened"/> 与 <see cref="CLAPI.Game.Callbacks.EventClosed"/> 共用。
    /// </summary>
    public sealed class StoryEventArgs : GameEventArgs
    {
        internal StoryEventArgs(EvReader reader)
        {
            Event = reader;
        }

        /// <summary>原版的事件读取器；事件名是 <c>Event.name</c>。</summary>
        public EvReader Event { get; }
    }

    // ── 物品、存储与货币 ───────────────────────────────────────────────────────

    /// <summary>某件物品被记录为已获得。</summary>
    public sealed class ItemObtainedEventArgs : GameEventArgs
    {
        internal ItemObtainedEventArgs(NelItem item, int count, int grade)
        {
            Item = item;
            Count = count;
            Grade = grade;
        }

        public NelItem Item { get; }

        public int Count { get; }

        public int Grade { get; }
    }

    /// <summary>地图上生成了掉落物。</summary>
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

        /// <summary>原版生成的掉落物对象。</summary>
        public NelItemManager.NelItemDrop Drop { get; }

        public NelItem Item { get; }

        public int Count { get; }

        public int Grade { get; }

        /// <summary>掉落时的地图坐标。</summary>
        public Vector2 Position { get; }
    }

    /// <summary>
    /// 物品实际进出某个存储。<see cref="CLAPI.Game.Callbacks.ItemAdded"/> 与 <see cref="CLAPI.Game.Callbacks.ItemRemoved"/> 共用。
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

        public ItemStorage Storage { get; }

        public NelItem Item { get; }

        /// <summary><b>实际</b>进出的数量，永远为正；方向看事件种类。</summary>
        public int Count { get; }

        public int Grade { get; }
    }

    /// <summary>两个存储之间的物品转移完成。</summary>
    public sealed class ItemsTransferredEventArgs : GameEventArgs
    {
        internal ItemsTransferredEventArgs(ItemStorage source, ItemStorage destination)
        {
            Source = source;
            Destination = destination;
        }

        public ItemStorage Source { get; }

        public ItemStorage Destination { get; }
    }

    /// <summary>非空存储被清空。</summary>
    public sealed class StorageClearedEventArgs : GameEventArgs
    {
        internal StorageClearedEventArgs(ItemStorage storage, int newCapacityRows)
        {
            Storage = storage;
            NewCapacityRows = newCapacityRows;
        }

        public ItemStorage Storage { get; }

        /// <summary>清空后的容量行数。</summary>
        public int NewCapacityRows { get; }
    }

    /// <summary>物品实际被使用。</summary>
    public sealed class ItemUsedEventArgs : GameEventArgs
    {
        internal ItemUsedEventArgs(NelItem item, int grade, int result)
        {
            Item = item;
            Grade = grade;
            Result = result;
        }

        public NelItem Item { get; }

        public int Grade { get; }

        /// <summary>原版 <c>NelItem.Use</c> 返回的结果码；含义由物品自身决定，非零一般表示确实生效。</summary>
        public int Result { get; }
    }

    /// <summary>某种货币余额实际变化。</summary>
    public sealed class MoneyChangedEventArgs : GameEventArgs
    {
        internal MoneyChangedEventArgs(GameCurrency currency, uint previous, uint current)
        {
            Currency = currency;
            Previous = previous;
            Current = current;
        }

        public GameCurrency Currency { get; }

        public uint Previous { get; }

        public uint Current { get; }

        /// <summary>本次变化量（可为负）。</summary>
        public long Delta => (long)Current - Previous;
    }

    // ── 任务与剧情旗标 ─────────────────────────────────────────────────────────

    /// <summary>
    /// 任务阶段变化。<see cref="CLAPI.Game.Callbacks.QuestStarted"/>、<see cref="CLAPI.Game.Callbacks.QuestUpdated"/>
    /// 与 <see cref="CLAPI.Game.Callbacks.QuestCompleted"/> 共用。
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

        public string QuestKey { get; }

        /// <summary>原版的任务进度对象（追踪列表里的那一行）。</summary>
        public QuestTracker.QuestProgress Progress { get; }

        /// <summary>变化前的阶段；任务刚开始时为 -1。</summary>
        public int PreviousPhase { get; }

        public int CurrentPhase { get; }
    }

    /// <summary>任务从追踪列表（或已完成列表）里被移除。</summary>
    public sealed class QuestRemovedEventArgs : GameEventArgs
    {
        internal QuestRemovedEventArgs(string questKey, QuestTracker.QuestProgress progress)
        {
            QuestKey = questKey;
            Progress = progress;
        }

        public string QuestKey { get; }

        /// <summary>被移除的那一行进度对象（已不在任何列表里）。</summary>
        public QuestTracker.QuestProgress Progress { get; }
    }

    /// <summary>任务栏顶上的重点任务变化。</summary>
    public sealed class FocusedQuestChangedEventArgs : GameEventArgs
    {
        internal FocusedQuestChangedEventArgs(QuestTracker.QuestProgress progress)
        {
            Progress = progress;
        }

        /// <summary>新的重点任务进度；被清空时为 <c>null</c>。</summary>
        public QuestTracker.QuestProgress Progress { get; }
    }

    /// <summary>剧情旗标值实际变化。</summary>
    public sealed class StoryFlagChangedEventArgs : GameEventArgs
    {
        internal StoryFlagChangedEventArgs(string key, int previous, int current)
        {
            Key = key;
            Previous = previous;
            Current = current;
        }

        public string Key { get; }

        public int Previous { get; }

        public int Current { get; }
    }

    // ── 菜单 ─────────────────────────────────────────────────────────────────

    /// <summary>
    /// 游戏菜单打开或关闭完成，<see cref="CLAPI.Game.Callbacks.GameMenuOpened"/> 与 <see cref="CLAPI.Game.Callbacks.GameMenuClosed"/> 共用。
    /// </summary>
    public sealed class GameMenuEventArgs : GameEventArgs
    {
        internal GameMenuEventArgs(UiGameMenu menu)
        {
            Menu = menu;
        }

        /// <summary>原版的游戏菜单对象（全局复用同一个）。</summary>
        public UiGameMenu Menu { get; }
    }

    // ── 音频 ─────────────────────────────────────────────────────────────────

    /// <summary>当前背景音乐曲目变化。</summary>
    public sealed class BgmChangedEventArgs : GameEventArgs
    {
        internal BgmChangedEventArgs(GameBgmTrack previous, GameBgmTrack current)
        {
            Previous = previous;
            Current = current;
        }

        /// <summary>变化前的曲目；此前没有曲目时为 <c>null</c>。</summary>
        public GameBgmTrack Previous { get; }

        /// <summary>变化后的曲目；变成"没有曲目"时为 <c>null</c>。</summary>
        public GameBgmTrack Current { get; }
    }

    /// <summary>背景音乐播放/停止状态变化。</summary>
    public sealed class BgmPlaybackChangedEventArgs : GameEventArgs
    {
        internal BgmPlaybackChangedEventArgs(bool isPlaying)
        {
            IsPlaying = isPlaying;
        }

        public bool IsPlaying { get; }
    }

    /// <summary>经 <see cref="CLAPI.Game.Audio.Play"/> 播放的音效成功开始播放。</summary>
    public sealed class SoundPlayedEventArgs : GameEventArgs
    {
        internal SoundPlayedEventArgs(string cue, SndPlayer player)
        {
            Cue = cue;
            Player = player;
        }

        public string Cue { get; }

        /// <summary>这次播放用的原版播放器；播完后由 CradleLoader 回收（<c>Dispose</c>），之后不要再用。</summary>
        public SndPlayer Player { get; }
    }

    /// <summary>某个音量通道数值变化。</summary>
    public sealed class VolumeChangedEventArgs : GameEventArgs
    {
        internal VolumeChangedEventArgs(GameVolumeChannel channel, int previous, int current)
        {
            Channel = channel;
            Previous = previous;
            Current = current;
        }

        public GameVolumeChannel Channel { get; }

        public int Previous { get; }

        public int Current { get; }
    }

    /// <summary>音量通道。</summary>
    public enum GameVolumeChannel
    {
        Master,
        Sfx,
        Voice,
        Bgm,
    }

    // ── 角色与战斗 ─────────────────────────────────────────────────────────────

    /// <summary>一次伤害结算完成（顶层 <c>applyDamage</c>，体力与魔力的实际损失合在一起）。</summary>
    public sealed class DamageAppliedEventArgs : GameEventArgs
    {
        internal DamageAppliedEventArgs(M2Attackable target, int hpDealt, int mpDealt)
        {
            Target = target;
            HpDealt = hpDealt;
            MpDealt = mpDealt;
        }

        /// <summary>挨打的角色（玩家是 <c>PR</c>，敌人是 <c>NelEnemy</c>）。</summary>
        public M2Attackable Target { get; }

        public int HpDealt { get; }

        public int MpDealt { get; }
    }

    /// <summary>角色实际损失体力值。</summary>
    public sealed class HpDamageAppliedEventArgs : GameEventArgs
    {
        internal HpDamageAppliedEventArgs(M2Attackable target, int amount, int hpAfter)
        {
            Target = target;
            Amount = amount;
            HpAfter = hpAfter;
        }

        public M2Attackable Target { get; }

        /// <summary>实际扣掉的体力值（已经过抗性、护盾与无敌帧裁剪）。</summary>
        public int Amount { get; }

        public int HpAfter { get; }
    }

    /// <summary>角色实际损失魔力值。</summary>
    public sealed class MpDamageAppliedEventArgs : GameEventArgs
    {
        internal MpDamageAppliedEventArgs(M2Attackable target, int amount, int mpAfter)
        {
            Target = target;
            Amount = amount;
            MpAfter = mpAfter;
        }

        public M2Attackable Target { get; }

        public int Amount { get; }

        public int MpAfter { get; }
    }

    /// <summary>角色实际恢复体力值或魔力值。</summary>
    public sealed class RecoveryAppliedEventArgs : GameEventArgs
    {
        internal RecoveryAppliedEventArgs(M2Attackable target, int hpRestored, int mpRestored)
        {
            Target = target;
            HpRestored = hpRestored;
            MpRestored = mpRestored;
        }

        public M2Attackable Target { get; }

        public int HpRestored { get; }

        public int MpRestored { get; }
    }

    /// <summary>角色被施加击退速度。</summary>
    public sealed class KnockbackAppliedEventArgs : GameEventArgs
    {
        internal KnockbackAppliedEventArgs(M2Attackable target, float velocity)
        {
            Target = target;
            Velocity = velocity;
        }

        public M2Attackable Target { get; }

        /// <summary>本次施加的击退初速度，即原版 <c>addKnockbackVelocity</c> 收到的 <c>v0</c>：正值往右（+x），负值往左。</summary>
        public float Velocity { get; }
    }

    /// <summary>
    /// 角色的状态效果变化。<see cref="CLAPI.Game.Callbacks.StatusAdded"/>、<see cref="CLAPI.Game.Callbacks.StatusRefreshed"/>
    /// 与 <see cref="CLAPI.Game.Callbacks.StatusRemoved"/> 共用。
    /// </summary>
    public sealed class StatusChangedEventArgs : GameEventArgs
    {
        internal StatusChangedEventArgs(M2Attackable target, SER status)
        {
            Target = target;
            Status = status;
        }

        public M2Attackable Target { get; }

        /// <summary>原版的状态效果编号。</summary>
        public SER Status { get; }
    }

    /// <summary>玩家状态机的状态实际变化。</summary>
    public sealed class PlayerStateChangedEventArgs : GameEventArgs
    {
        internal PlayerStateChangedEventArgs(PR player, PR.STATE previous, PR.STATE current)
        {
            Player = player;
            Previous = previous;
            Current = current;
        }

        public PR Player { get; }

        public PR.STATE Previous { get; }

        public PR.STATE Current { get; }
    }

    /// <summary>玩家进入死亡状态或从死亡状态恢复，<see cref="CLAPI.Game.Callbacks.PlayerDied"/> 与 <see cref="CLAPI.Game.Callbacks.PlayerRevived"/> 共用。</summary>
    public sealed class PlayerEventArgs : GameEventArgs
    {
        internal PlayerEventArgs(PR player)
        {
            Player = player;
        }

        public PR Player { get; }
    }

    /// <summary>敌人状态机的状态实际变化。</summary>
    public sealed class EnemyStateChangedEventArgs : GameEventArgs
    {
        internal EnemyStateChangedEventArgs(NelEnemy enemy, NelEnemy.STATE previous, NelEnemy.STATE current)
        {
            Enemy = enemy;
            Previous = previous;
            Current = current;
        }

        public NelEnemy Enemy { get; }

        public NelEnemy.STATE Previous { get; }

        public NelEnemy.STATE Current { get; }
    }

    /// <summary>敌人进入死亡状态。</summary>
    public sealed class EnemyDiedEventArgs : GameEventArgs
    {
        internal EnemyDiedEventArgs(NelEnemy enemy)
        {
            Enemy = enemy;
        }

        public NelEnemy Enemy { get; }
    }

    // ── 插件与技能 ─────────────────────────────────────────────────────────────

    /// <summary>插件的获得或启用状态实际变化；派发时原版属性/技能连接重算已经完成。</summary>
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

        public ENHA.Enhancer Enhancer { get; }

        public bool WasObtained { get; }

        public bool IsObtained { get; }

        public bool WasActive { get; }

        public bool IsActive { get; }
    }

    /// <summary>技能的获得、启用或操作方式实际变化；派发时原版技能连接重算已经完成。</summary>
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

        public PrSkill Skill { get; }

        public bool WasObtained { get; }

        public bool IsObtained { get; }

        public bool WasEnabled { get; }

        public bool IsEnabled { get; }

        /// <summary>变化前的原版 <c>manip_bits</c>：bit 0 是启用位，bit (n+1) 是第 n 个操作方式。</summary>
        public byte PreviousManipBits { get; }

        /// <summary>变化后的原版 <c>manip_bits</c>。</summary>
        public byte CurrentManipBits { get; }
    }
}
