namespace CradleLoader.API
{
    /// <summary>对敌人造成一次伤害的请求；体力与魔力分成两个字段，因为二者在游戏内走不同的处理链（体力有护盾/抗性/击退，魔力没有）。</summary>
    public readonly struct EnemyDamageRequest
    {
        public EnemyDamageRequest(int hpDamage, int mpDamage = 0, bool force = false)
        {
            HpDamage = hpDamage;
            MpDamage = mpDamage;
            Force = force;
        }

        public int HpDamage { get; }

        public int MpDamage { get; }

        /// <summary>无视无敌帧与减伤判定强制生效。调试与事件脚本用，普通内容不要开。</summary>
        public bool Force { get; }
    }

    /// <summary>追加击退速度的请求，数值约定与原版 <c>addKnockbackVelocity(v0, …)</c> 的 <c>v0</c> 相同。</summary>
    public readonly struct KnockbackRequest
    {
        public KnockbackRequest(float velocity)
        {
            Velocity = velocity;
        }

        /// <summary>带符号的横向击退初速度：正值往右（+x）推，负值往左推，0 不击退。</summary>
        public float Velocity { get; }
    }

    /// <summary>
    /// 更新任务阶段时的可选行为。全部留默认值就是"正常推进一个阶段并照常提示玩家"。
    /// </summary>
    public readonly struct QuestUpdateOptions
    {
        public QuestUpdateOptions(bool hidden = false, bool setFocus = false, bool fillTargetItem = false)
        {
            Hidden = hidden;
            SetFocus = setFocus;
            FillTargetItem = fillTargetItem;
        }

        /// <summary>不弹出任务变化提示。批量修正存档状态时用。</summary>
        public bool Hidden { get; }

        /// <summary>顺便把这个任务设成当前重点追踪任务。</summary>
        public bool SetFocus { get; }

        /// <summary>按新阶段的收集目标，立即用玩家已有的物品把进度补满。</summary>
        public bool FillTargetItem { get; }
    }

    /// <summary>任务的当前追踪进度（<c>GameQuest.GetProgress</c> 的返回值；任务列表表头（当前重点任务）的进度也是它）。</summary>
    public sealed class GameQuestProgress
    {
        internal GameQuestProgress(GameQuest quest, int phase, bool finished)
        {
            Quest = quest;
            Phase = phase;
            IsFinished = finished;
        }

        /// <summary>对应的任务实例。</summary>
        public GameQuest Quest { get; }

        /// <summary>任务的稳定键，即 <c>Quest.Key</c>。</summary>
        public string Key => Quest.Key;

        /// <summary>当前阶段编号。</summary>
        public int Phase { get; }

        /// <summary>是否已经完成。</summary>
        public bool IsFinished { get; }

        public override string ToString() => $"{Key} phase={Phase}{(IsFinished ? " (finished)" : string.Empty)}";
    }

    /// <summary>当前前台背景音乐的曲目信息。</summary>
    public sealed class GameBgmTrack
    {
        internal GameBgmTrack(string timing, string cue)
        {
            Timing = timing;
            Cue = cue;
        }

        /// <summary>曲目所属的音频 sheet（游戏称之为 timing）。</summary>
        public string Timing { get; }

        /// <summary>曲目的 cue 名。</summary>
        public string Cue { get; }

        public override string ToString() => $"{Timing}/{Cue}";
    }

    /// <summary>地图上的一份掉落物。</summary>
    public sealed class GameDrop
    {
        internal GameDrop(GameItem item, int count, int grade, GameVector2 position)
        {
            Item = item;
            Count = count;
            Grade = grade;
            Position = position;
        }

        public GameItem Item { get; }

        public int Count { get; }

        public int Grade { get; }

        /// <summary>掉落时的地图坐标。</summary>
        public GameVector2 Position { get; }

        public override string ToString() => $"{Item?.Key} x{Count} @{Position}";
    }
}
