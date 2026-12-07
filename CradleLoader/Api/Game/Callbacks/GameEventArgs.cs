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

        /// <summary>写入是否成功：原版 <c>SVD.saveBinary</c> 返回 <c>null</c> 时为 <c>true</c>，返回失败原因时为 <c>false</c>。</summary>
        public bool Succeeded { get; }
    }

    /// <summary>自动保存流程结束。</summary>
    public sealed class AutosaveCompletedEventArgs : GameEventArgs
    {
        internal AutosaveCompletedEventArgs(bool succeeded)
        {
            Succeeded = succeeded;
        }

        /// <summary>自动保存是否成功：原版 <c>COOK.autoSave</c> 返回了提示行且 <c>COOK.save_failure_announce</c> 为空时为 <c>true</c>。</summary>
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

        /// <summary>切换后的语言代码，即原版 <c>TX.getCurrentFamily().key</c>，如 <c>en</c>、<c>zh-cn</c>；不会为空。</summary>
        public string Current { get; }
    }

    /// <summary>某个输入动作被按下。</summary>
    public sealed class ActionPressedEventArgs : GameEventArgs
    {
        internal ActionPressedEventArgs(GameInputAction action)
        {
            Action = action;
        }

        /// <summary>被按下的动作。</summary>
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

        /// <summary>被释放的动作。</summary>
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

        /// <summary>事件所指的地图；<see cref="CLAPI.Game.Callbacks.MapClosed"/> 里可能不是当前地图（例如子地图）。</summary>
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

        /// <summary>变化后是否为夜晚，即原版 <c>NightController.isNight()</c>（时段 <c>dlevel % 16</c> 大于等于 9）。</summary>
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

        /// <summary>变化前的夜色程度，含义同 <see cref="Current"/>。</summary>
        public float Previous { get; }

        /// <summary>变化后的夜色程度，即原版 <c>NightController.night_level</c>：白天为 0，夜晚为 1 到 1.5，两者之间的时段为 0.5 到 0.75。</summary>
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

        /// <summary>变化前的危险等级，含义同 <see cref="Current"/>。</summary>
        public float Previous { get; }

        /// <summary>变化后的危险等级，同 <see cref="CLAPI.Game.World.DangerLevel"/>：原版 <c>getDangerLevel()</c>，即（基础危险度 + 附加危险度）/ 16，上限 10。</summary>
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

        /// <summary>获得的物品。</summary>
        public NelItem Item { get; }

        /// <summary>实际放进背包（背包满时溢出到家中仓库）的数量，大于 0；放不下的部分不计。</summary>
        public int Count { get; }

        /// <summary>品质，0 到 4。</summary>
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

        /// <summary>掉落的物品。</summary>
        public NelItem Item { get; }

        /// <summary>这个掉落物里的物品数量，即原版 <c>dropManual</c> 收到的 <c>count</c>。</summary>
        public int Count { get; }

        /// <summary>品质，0 到 4。</summary>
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

        /// <summary>物品进出的存储（背包、仓库等任一 <c>ItemStorage</c>）；只关心某个存储时按它过滤。</summary>
        public ItemStorage Storage { get; }

        /// <summary>进出的物品。</summary>
        public NelItem Item { get; }

        /// <summary>实际进出的数量，总是正数；方向看事件种类。</summary>
        public int Count { get; }

        /// <summary>品质，0 到 4。</summary>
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

        /// <summary>转出物品的存储，即调用原版 <c>tranferItems</c> 的那一个。</summary>
        public ItemStorage Source { get; }

        /// <summary>接收物品的存储。</summary>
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

        /// <summary>被清空的存储。</summary>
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

        /// <summary>被使用的物品。</summary>
        public NelItem Item { get; }

        /// <summary>使用的那一件的品质，0 到 4。</summary>
        public int Grade { get; }

        /// <summary>原版 <c>NelItem.Use</c> 返回的结果码，总是非零（为 0 表示没有生效，不发事件）；具体值的含义由物品种类决定。</summary>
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

        /// <summary>余额变化的货币。</summary>
        public GameCurrency Currency { get; }

        /// <summary>变化前的余额。</summary>
        public uint Previous { get; }

        /// <summary>变化后的余额。</summary>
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

        /// <summary>任务的 key，即原版 <c>QuestProgress.Q.key</c>。</summary>
        public string QuestKey { get; }

        /// <summary>原版的任务进度对象（追踪列表里的那一行）。</summary>
        public QuestTracker.QuestProgress Progress { get; }

        /// <summary>变化前的阶段；任务刚开始时为 -1。</summary>
        public int PreviousPhase { get; }

        /// <summary>变化后的阶段，即原版 <c>QuestProgress.phase</c>；大于等于任务的 <c>end_phase</c> 时任务算完成。</summary>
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

        /// <summary>被移除任务的 key。</summary>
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

        /// <summary>旗标名，即原版 <c>COOK.setSF</c> 的 <c>key</c>。</summary>
        public string Key { get; }

        /// <summary>变化前的值，0 到 255；没设过的旗标为 0。</summary>
        public int Previous { get; }

        /// <summary>变化后的值，0 到 255（原版写入时截到这个范围）。</summary>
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

        /// <summary>变化后前台背景音乐是否在响，即原版 <c>BGM.isFrontPlaying()</c>。</summary>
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

        /// <summary>播放的音效 cue 名，即传给 <see cref="CLAPI.Game.Audio.Play"/> 的那个。</summary>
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

        /// <summary>变化的音量通道。</summary>
        public GameVolumeChannel Channel { get; }

        /// <summary>变化前的音量，0 到 100。</summary>
        public int Previous { get; }

        /// <summary>变化后的音量，0 到 100。</summary>
        public int Current { get; }
    }

    /// <summary>音量通道。</summary>
    public enum GameVolumeChannel
    {
        /// <summary>总音量，对应原版 <c>SND.master_volume</c>。</summary>
        Master,
        /// <summary>音效音量，对应原版 <c>SND.volume</c>。</summary>
        Sfx,
        /// <summary>语音音量，对应原版 <c>SND.voice_volume</c>。</summary>
        Voice,
        /// <summary>背景音乐音量，对应原版 <c>SND.bgm_volume</c>。</summary>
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

        /// <summary>这次结算前后的体力差（之前减之后）。</summary>
        public int HpDealt { get; }

        /// <summary>这次结算前后的魔力差（之前减之后）。</summary>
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

        /// <summary>损失体力的对象，任一 <c>M2Attackable</c>：玩家是 <c>PR</c>，敌人是 <c>NelEnemy</c>。</summary>
        public M2Attackable Target { get; }

        /// <summary>实际扣掉的体力值，即原版 <c>applyHpDamage</c> 的返回值，大于 0。原版按剩余体力封顶（目标的 <c>overkill</c> 为真时不封顶）；目标无敌时返回 0，不发事件。</summary>
        public int Amount { get; }

        /// <summary>扣完之后的体力值。</summary>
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

        /// <summary>损失魔力的对象，任一 <c>M2Attackable</c>：玩家是 <c>PR</c>，敌人是 <c>NelEnemy</c>。</summary>
        public M2Attackable Target { get; }

        /// <summary>实际扣掉的魔力值，即原版 <c>applyMpDamage</c> 的返回值，大于 0；原版已按剩余魔力封顶。</summary>
        public int Amount { get; }

        /// <summary>扣完之后的魔力值。</summary>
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

        /// <summary>恢复的对象，任一 <c>M2Attackable</c>：玩家是 <c>PR</c>，敌人是 <c>NelEnemy</c>。</summary>
        public M2Attackable Target { get; }

        /// <summary>实际恢复的体力值（原版 <c>cureHp</c> 前后的差）。</summary>
        public int HpRestored { get; }

        /// <summary>实际恢复的魔力值（原版 <c>cureMp</c> 前后的差）。</summary>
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

        /// <summary>被击退的角色：玩家是 <c>PR</c>，敌人是 <c>NelEnemy</c>。</summary>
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

        /// <summary>状态效果所在的角色，任一 <c>M2Attackable</c>。</summary>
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

        /// <summary>状态变化的玩家角色。</summary>
        public PR Player { get; }

        /// <summary>变化前的状态。</summary>
        public PR.STATE Previous { get; }

        /// <summary>变化后的状态。</summary>
        public PR.STATE Current { get; }
    }

    /// <summary>玩家进入死亡状态或从死亡状态恢复，<see cref="CLAPI.Game.Callbacks.PlayerDied"/> 与 <see cref="CLAPI.Game.Callbacks.PlayerRevived"/> 共用。</summary>
    public sealed class PlayerEventArgs : GameEventArgs
    {
        internal PlayerEventArgs(PR player)
        {
            Player = player;
        }

        /// <summary>死亡或复活的玩家角色。</summary>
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

        /// <summary>状态变化的敌人。</summary>
        public NelEnemy Enemy { get; }

        /// <summary>变化前的状态。</summary>
        public NelEnemy.STATE Previous { get; }

        /// <summary>变化后的状态。</summary>
        public NelEnemy.STATE Current { get; }
    }

    /// <summary>敌人进入死亡状态。</summary>
    public sealed class EnemyDiedEventArgs : GameEventArgs
    {
        internal EnemyDiedEventArgs(NelEnemy enemy)
        {
            Enemy = enemy;
        }

        /// <summary>死亡的敌人。</summary>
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

        /// <summary>状态变化的插件。</summary>
        public ENHA.Enhancer Enhancer { get; }

        /// <summary>变化前是否已获得。</summary>
        public bool WasObtained { get; }

        /// <summary>变化后是否已获得。</summary>
        public bool IsObtained { get; }

        /// <summary>变化前是否已启用。</summary>
        public bool WasActive { get; }

        /// <summary>变化后是否已启用；未获得时总是 <c>false</c>。</summary>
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

        /// <summary>状态变化的技能。</summary>
        public PrSkill Skill { get; }

        /// <summary>变化前是否已获得。</summary>
        public bool WasObtained { get; }

        /// <summary>变化后是否已获得。</summary>
        public bool IsObtained { get; }

        /// <summary>变化前是否启用，即原版 <c>PrSkill.enabled</c>。</summary>
        public bool WasEnabled { get; }

        /// <summary>变化后是否启用。</summary>
        public bool IsEnabled { get; }

        /// <summary>变化前的原版 <c>manip_bits</c>：bit 0 是启用位，bit (n+1) 是第 n 个操作方式。</summary>
        public byte PreviousManipBits { get; }

        /// <summary>变化后的原版 <c>manip_bits</c>。</summary>
        public byte CurrentManipBits { get; }
    }
}
