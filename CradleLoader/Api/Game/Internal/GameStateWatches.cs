using System;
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

            if (publish)
            {
                if (isNight != lastNight)
                {
                    GameCallbackChannels.DayNightChanged.Publish(null, () => new DayNightChangedCallbackData(isNight));
                }

                if (!Mathf.Approximately(nightLevel, lastNightLevel))
                {
                    float previous = lastNightLevel;
                    GameCallbackChannels.NightLevelChanged.Publish(null, () => new NightLevelChangedCallbackData(previous, nightLevel));
                }

                if (!Mathf.Approximately(dangerLevel, lastDangerLevel))
                {
                    float previous = lastDangerLevel;
                    GameCallbackChannels.DangerLevelChanged.Publish(null, () => new DangerLevelChangedCallbackData(previous, dangerLevel));
                }

                if (weatherBits != lastWeatherBits)
                {
                    int previous = lastWeatherBits;
                    GameCallbackChannels.WeatherChanged.Publish(null, () => new WeatherChangedCallbackData(previous, weatherBits));
                }
            }

            lastNight = isNight;
            lastNightLevel = nightLevel;
            lastDangerLevel = dangerLevel;
            lastWeatherBits = weatherBits;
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
            string locale;
            try
            {
                locale = TX.getCurrentFamilyName();
            }
            catch (Exception)
            {
                return false;
            }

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

            // 同一次派发里，CradleLoader 自身的先行订阅者（GameCallbackChannel.AddEarly，例如 UI 重建文案）先于公开订阅者调用。
            GameCallbackChannels.LocaleChanged.Publish(null, () => new LocaleChangedCallbackData(previous, locale));
            return true;
        }
    }

    /// <summary>三种货币余额。写入方法是 <c>CoinEntry</c> 的各个改余额的方法。</summary>
    internal sealed class MoneyWatch : GameStateWatch
    {
        internal static readonly MoneyWatch Instance = new();

        static readonly GameCurrency[] Currencies = (GameCurrency[])Enum.GetValues(typeof(GameCurrency));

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
                    GameCallbackChannels.MoneyChanged.Publish(null, () => new MoneyChangedCallbackData(currency, previous, amount));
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
            int[] volumes;
            try
            {
                volumes = new[] { SND.master_volume, SND.volume, SND.voice_volume, SND.bgm_volume };
            }
            catch (Exception)
            {
                return false;
            }

            for (int i = 0; i < volumes.Length; i++)
            {
                int current = volumes[i];
                int previous = last[i];
                last[i] = current;

                if (publish && current != previous)
                {
                    var channel = (GameVolumeChannel)i;
                    GameCallbackChannels.VolumeChanged.Publish(null, () => new VolumeChangedCallbackData(channel, previous, current));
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
            string timing;
            string cue;
            bool playing;
            try
            {
                BGM.getFrontBgm(out timing, out cue);
                playing = BGM.isFrontPlaying();
            }
            catch (Exception)
            {
                // initBgm 之前前台播放器还不存在。
                return false;
            }

            if (publish && (cue != lastCue || timing != lastTiming))
            {
                GameBgmTrack previous = string.IsNullOrEmpty(lastCue) ? null : new GameBgmTrack(lastTiming, lastCue);
                GameBgmTrack current = string.IsNullOrEmpty(cue) ? null : new GameBgmTrack(timing, cue);
                GameCallbackChannels.MusicChanged.Publish(null, () => new MusicChangedCallbackData(previous, current));
            }

            if (publish && playing != lastPlaying)
            {
                GameCallbackChannels.MusicPlaybackChanged.Publish(null, () => new MusicPlaybackChangedCallbackData(playing));
            }

            lastTiming = timing;
            lastCue = cue;
            lastPlaying = playing;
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

            string key;
            try
            {
                key = tracker.getHeadQuest()?.Q?.key;
            }
            catch (Exception)
            {
                return false;
            }

            string previous = lastKey;
            lastKey = key;

            if (publish && key != previous)
            {
                GameQuest quest = GameQuest.Wrap(key);
                GameCallbackChannels.FocusedQuestChanged.Publish(null, () => new FocusedQuestChangedCallbackData(quest));
            }

            return true;
        }
    }

    /// <summary>已经建过包装器的插件的获得/启用状态。写入方法见强化品存储与 <c>ENHA</c> 的补丁。</summary>
    internal sealed class EnhancerStateWatch : GameStateWatch
    {
        internal static readonly EnhancerStateWatch Instance = new();

        EnhancerStateWatch() : base("Enhancer state changed")
        {
        }

        protected override bool Observe(bool publish)
        {
            GameEnhancer.EachLive(enhancer => GameEnhancerRuntime.Observe(enhancer, publish));
            return true;
        }
    }

    /// <summary>已经建过包装器的技能的获得/启用/操作方式。写入方法见 <c>PrSkill</c>/<c>SkillManager</c>/技能菜单的补丁。</summary>
    internal sealed class SkillStateWatch : GameStateWatch
    {
        internal static readonly SkillStateWatch Instance = new();

        SkillStateWatch() : base("Skill state changed")
        {
        }

        protected override bool Observe(bool publish)
        {
            GameSkill.EachLive(skill => GameSkillRuntime.Observe(skill, publish));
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

    /// <summary>外部暂停（转场停世界、冻结器）。写入方法是 <c>NelM2DBase.transfer_mode</c> 的 setter 与冻结器的启停。</summary>
    internal sealed class ExternalStopWatch : GameStateWatch
    {
        internal static readonly ExternalStopWatch Instance = new();

        ExternalStopWatch() : base("World pause ownership")
        {
        }

        protected override bool Observe(bool publish) => GameMenuPauseRuntime.ObserveExternalStop(publish);
    }
}
