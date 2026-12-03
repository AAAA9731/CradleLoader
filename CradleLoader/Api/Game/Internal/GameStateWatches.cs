using System;
using System.Collections.Generic;
using nel;
using UnityEngine;
using XX;

namespace CradleLoader.API
{
    /// <summary>昼夜、夜晚程度、危险度、天气。写入方法见 <c>NightController</c> 的补丁。</summary>
    internal sealed class WorldStateWatch : GameStateWatch
    {
        internal static readonly WorldStateWatch Instance = new();

        bool lastNight;
        float lastNightLevel;
        float lastDangerLevel;
        int lastWeatherBits;

        WorldStateWatch() : base("World state changed")
        {
        }

        protected override bool Observe(bool publish)
        {
            NightController night = GameBinding.Night;
            if (night == null)
            {
                return false;
            }

            bool isNight;
            float nightLevel;
            float dangerLevel;
            int weatherBits;
            try
            {
                isNight = night.isNight();
                nightLevel = night.night_level;
                dangerLevel = night.getDangerLevel();
                weatherBits = night.current_weather_bit;
            }
            catch (Exception)
            {
                return false;
            }

            bool previousNight = lastNight;
            float previousNightLevel = lastNightLevel;
            float previousDangerLevel = lastDangerLevel;
            int previousWeatherBits = lastWeatherBits;
            lastNight = isNight;
            lastNightLevel = nightLevel;
            lastDangerLevel = dangerLevel;
            lastWeatherBits = weatherBits;

            if (!publish)
            {
                return true;
            }

            if (isNight != previousNight)
            {
                GameCallbackChannels.DayNightChanged.Publish(() => new DayNightChangedEventArgs(isNight));
            }

            if (!Mathf.Approximately(nightLevel, previousNightLevel))
            {
                GameCallbackChannels.NightLevelChanged.Publish(() => new NightLevelChangedEventArgs(previousNightLevel, nightLevel));
            }

            if (!Mathf.Approximately(dangerLevel, previousDangerLevel))
            {
                GameCallbackChannels.DangerLevelChanged.Publish(() => new DangerLevelChangedEventArgs(previousDangerLevel, dangerLevel));
            }

            if (weatherBits != previousWeatherBits)
            {
                GameCallbackChannels.WeatherChanged.Publish(() => new WeatherChangedEventArgs(previousWeatherBits, weatherBits));
            }

            return true;
        }
    }

    /// <summary>游戏语言。写入方法是 <c>TX.changeFamily</c>/<c>TX.reloadTx</c> 以及读配置的 <c>CFG.readBinary</c>。</summary>
    internal sealed class LocaleWatch : GameStateWatch
    {
        internal static readonly LocaleWatch Instance = new();

        string lastLocale;

        LocaleWatch() : base("Locale changed")
        {
        }

        protected override bool Observe(bool publish)
        {
            string locale = TX.getCurrentFamily()?.key;
            if (string.IsNullOrEmpty(locale))
            {
                // 语言还没选定：那是初始化，不是一次切换。
                return false;
            }

            string previous = lastLocale;
            lastLocale = locale;
            if (!publish || locale == previous)
            {
                return true;
            }

            Plugin.Logger.LogMessage($"[CradleLoader] Game language changed: {previous} -> {locale}.");

            // CradleLoader 自身的先行订阅者（GameCallbackChannel.AddEarly，例如 UI 重建文案）先于公开订阅者调用。
            GameCallbackChannels.LocaleChanged.Publish(() => new LocaleChangedEventArgs(previous, locale));
            return true;
        }
    }

    /// <summary>三种货币余额。写入方法是 <c>CoinEntry</c> 的各个改余额的方法。</summary>
    internal sealed class MoneyWatch : GameStateWatch
    {
        // 静态字段按书写顺序初始化：Currencies 必须写在 Instance 前面，构造函数要用它。
        static readonly GameCurrency[] Currencies = (GameCurrency[])Enum.GetValues(typeof(GameCurrency));

        internal static readonly MoneyWatch Instance = new();

        readonly uint[] last = new uint[Currencies.Length];

        MoneyWatch() : base("Money changed")
        {
        }

        protected override bool Observe(bool publish)
        {
            for (int i = 0; i < Currencies.Length; i++)
            {
                GameCurrency currency = Currencies[i];
                uint amount = CLAPI.Game.Economy.GetAmount(currency);
                uint previous = last[i];
                last[i] = amount;

                if (publish && amount != previous)
                {
                    GameCallbackChannels.MoneyChanged.Publish(() => new MoneyChangedEventArgs(currency, previous, amount));
                }
            }

            return true;
        }
    }

    /// <summary>四路音量。写入方法是 <c>SND</c> 的四个音量 setter，以及调用它们的选项菜单与读配置。</summary>
    internal sealed class VolumeWatch : GameStateWatch
    {
        internal static readonly VolumeWatch Instance = new();

        readonly int[] last = new int[4];

        VolumeWatch() : base("Volume changed")
        {
        }

        protected override bool Observe(bool publish)
        {
            // 下标与 GameVolumeChannel 的取值一一对应。
            int[] volumes = { SND.master_volume, SND.volume, SND.voice_volume, SND.bgm_volume };

            for (int i = 0; i < volumes.Length; i++)
            {
                int current = volumes[i];
                int previous = last[i];
                last[i] = current;

                if (publish && current != previous)
                {
                    var channel = (GameVolumeChannel)i;
                    GameCallbackChannels.VolumeChanged.Publish(() => new VolumeChangedEventArgs(channel, previous, current));
                }
            }

            return true;
        }
    }

    /// <summary>
    /// 前台 BGM 与它是否在响。曲目只在 <c>BGM.replace</c>/<c>initBgm</c>/<c>BgmPlayer.releaseSheets</c> 里变；
    /// "是否在响"由 CRI 播放器自己推进、没有托管层写入点，只能在原版每帧的 <c>BGM.runBGM</c> 里跟着读。
    /// </summary>
    internal sealed class MusicWatch : GameStateWatch
    {
        internal static readonly MusicWatch Instance = new();

        string lastTiming;
        string lastCue;
        bool lastPlaying;

        MusicWatch() : base("Music changed")
        {
        }

        protected override bool Observe(bool publish)
        {
            // initBgm 之前前台播放器还不存在。
            if (BGM.CurPl == null)
            {
                return false;
            }

            BGM.getFrontBgm(out string timing, out string cue);
            bool playing = BGM.isFrontPlaying();

            string previousTiming = lastTiming;
            string previousCue = lastCue;
            bool previousPlaying = lastPlaying;
            lastTiming = timing;
            lastCue = cue;
            lastPlaying = playing;

            if (publish && (cue != previousCue || timing != previousTiming))
            {
                GameBgmTrack previous = string.IsNullOrEmpty(previousCue) ? null : new GameBgmTrack(previousTiming, previousCue);
                GameBgmTrack current = string.IsNullOrEmpty(cue) ? null : new GameBgmTrack(timing, cue);
                GameCallbackChannels.BgmChanged.Publish(() => new BgmChangedEventArgs(previous, current));
            }

            if (publish && playing != previousPlaying)
            {
                GameCallbackChannels.BgmPlaybackChanged.Publish(() => new BgmPlaybackChangedEventArgs(playing));
            }

            return true;
        }
    }

    /// <summary>
    /// 任务追踪栏顶上那条任务。原版是惰性的：改任务的方法只置脏标记，<c>getHeadQuest</c> 读的时候才重算；
    /// 这里在改任务的方法退出时读一次，让它当场重算出结果。
    /// </summary>
    internal sealed class FocusedQuestWatch : GameStateWatch
    {
        internal static readonly FocusedQuestWatch Instance = new();

        string lastKey;

        FocusedQuestWatch() : base("Focused quest changed")
        {
        }

        protected override bool Observe(bool publish)
        {
            QuestTracker tracker = GameBinding.Quests;
            if (tracker == null)
            {
                return false;
            }

            QuestTracker.QuestProgress head;
            try
            {
                head = tracker.getHeadQuest();
            }
            catch (Exception)
            {
                return false;
            }

            string key = head?.Q?.key;
            string previous = lastKey;
            lastKey = key;

            if (publish && key != previous)
            {
                GameCallbackChannels.FocusedQuestChanged.Publish(() => new FocusedQuestChangedEventArgs(head));
            }

            return true;
        }
    }

    /// <summary>
    /// 全部插件的获得/启用状态。写入方法见强化品存储与 <c>ENHA</c> 的补丁。
    /// 没人订阅 <c>EnhancerChanged</c> 时不比（返回"没有基线"，订阅之后的第一次写入前再取基线），存储每次增删物品都不白跑一遍目录。
    /// </summary>
    internal sealed class EnhancerStateWatch : GameStateWatch
    {
        internal static readonly EnhancerStateWatch Instance = new();

        readonly Dictionary<ENHA.Enhancer, (bool Obtained, bool Active)> last = new();

        EnhancerStateWatch() : base("Enhancer state changed")
        {
        }

        protected override bool Observe(bool publish)
        {
            List<ENHA.Enhancer> catalog = ENHA.AEh;
            if (catalog == null || !GameCallbackChannels.EnhancerChanged.HasSubscribers)
            {
                last.Clear();
                return false;
            }

            List<EnhancerChangedEventArgs> changes = null;
            foreach (ENHA.Enhancer enhancer in catalog)
            {
                if (enhancer == null)
                {
                    continue;
                }

                bool obtained = CLAPI.Game.Enhancers.IsObtained(enhancer);
                bool active = obtained && CLAPI.Game.Enhancers.IsActive(enhancer);
                bool had = last.TryGetValue(enhancer, out (bool Obtained, bool Active) previous);
                last[enhancer] = (obtained, active);

                if (publish && had && (previous.Obtained != obtained || previous.Active != active))
                {
                    (changes ??= new List<EnhancerChangedEventArgs>()).Add(
                        new EnhancerChangedEventArgs(enhancer, previous.Obtained, obtained, previous.Active, active));
                }
            }

            // 先整张记完基线再发：订阅者在回调里读别的插件，看到的已经是新值。
            if (changes != null)
            {
                foreach (EnhancerChangedEventArgs change in changes)
                {
                    GameCallbackChannels.EnhancerChanged.Publish(() => change);
                }
            }

            return true;
        }
    }

    /// <summary>
    /// 全部技能的获得/启用/操作方式。写入方法见 <c>PrSkill</c>/<c>SkillManager</c>/技能菜单的补丁。
    /// 同 <see cref="EnhancerStateWatch"/>，没人订阅 <c>SkillChanged</c> 时不比。
    /// </summary>
    internal sealed class SkillStateWatch : GameStateWatch
    {
        internal static readonly SkillStateWatch Instance = new();

        readonly Dictionary<PrSkill, (bool Obtained, bool Enabled, byte ManipBits)> last = new();

        SkillStateWatch() : base("Skill state changed")
        {
        }

        protected override bool Observe(bool publish)
        {
            // var 而非具名类型：目录容器 NDic<> 住在原版自己的命名空间里。
            var catalog = SkillManager.getSkillDictionary();
            if (catalog == null || !GameCallbackChannels.SkillChanged.HasSubscribers)
            {
                last.Clear();
                return false;
            }

            List<SkillChangedEventArgs> changes = null;
            foreach (KeyValuePair<string, PrSkill> entry in catalog)
            {
                PrSkill skill = entry.Value;
                if (skill == null)
                {
                    continue;
                }

                bool obtained = CLAPI.Game.Skills.IsObtained(skill);
                bool enabled = skill.enabled;
                byte bits = skill.manip_bits;
                bool had = last.TryGetValue(skill, out (bool Obtained, bool Enabled, byte ManipBits) previous);
                last[skill] = (obtained, enabled, bits);

                if (publish && had && (previous.Obtained != obtained || previous.Enabled != enabled || previous.ManipBits != bits))
                {
                    (changes ??= new List<SkillChangedEventArgs>()).Add(new SkillChangedEventArgs(
                        skill, previous.Obtained, obtained, previous.Enabled, enabled, previous.ManipBits, bits));
                }
            }

            if (changes != null)
            {
                foreach (SkillChangedEventArgs change in changes)
                {
                    GameCallbackChannels.SkillChanged.Publish(() => change);
                }
            }

            return true;
        }
    }

    /// <summary>各输入动作的按下/松开。写入方法是原版每帧的 <c>KEY.updatePressing</c> 与各个清按键的方法。</summary>
    internal sealed class InputWatch : GameStateWatch
    {
        internal static readonly InputWatch Instance = new();

        InputWatch() : base("Input action changed")
        {
        }

        protected override bool Observe(bool publish) => InputBinding.Observe(publish);
    }
}
