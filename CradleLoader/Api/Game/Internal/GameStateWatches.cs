using System;
using System.Collections.Generic;
using nel;
using UnityEngine;
using XX;

namespace CradleLoader.API
{
    /// <summary>Day/night, night level, danger level and weather. Write methods: see the <c>NightController</c> patches.</summary>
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

    /// <summary>Game language. Write methods are <c>TX.changeFamily</c>/<c>TX.reloadTx</c> and <c>CFG.readBinary</c>, which reads the config.</summary>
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
                // The language has not been chosen yet: that is initialization, not a switch.
                return false;
            }

            string previous = lastLocale;
            lastLocale = locale;
            if (!publish || locale == previous)
            {
                return true;
            }

            Plugin.Logger.LogMessage($"[CradleLoader] Game language changed: {previous} -> {locale}.");

            // CradleLoader's own early subscribers (GameCallbackChannel.AddEarly, e.g. UI string rebuilds) are called before public subscribers.
            GameCallbackChannels.LocaleChanged.Publish(() => new LocaleChangedEventArgs(previous, locale));
            return true;
        }
    }

    /// <summary>Balances of the three currencies. Write methods are the balance-changing methods of <c>CoinEntry</c>.</summary>
    internal sealed class MoneyWatch : GameStateWatch
    {
        // Static fields initialize in source order: Currencies must come before Instance, whose constructor uses it.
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

    /// <summary>The four volume channels. Write methods are the four volume setters of <c>SND</c>, plus the options menu and config reading that call them.</summary>
    internal sealed class VolumeWatch : GameStateWatch
    {
        internal static readonly VolumeWatch Instance = new();

        readonly int[] last = new int[4];

        VolumeWatch() : base("Volume changed")
        {
        }

        protected override bool Observe(bool publish)
        {
            // Indices correspond one-to-one to GameVolumeChannel values.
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
    /// The foreground BGM and whether it is sounding. The track changes only in <c>BGM.replace</c>/<c>initBgm</c>/<c>BgmPlayer.releaseSheets</c>;
    /// "sounding" is advanced by the CRI player itself with no managed write point, so it can only be read along in the game's per-frame <c>BGM.runBGM</c>.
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
            // The foreground player does not exist before initBgm.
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
    /// The quest at the top of the quest tracker. The game is lazy: quest-changing methods only set a dirty flag and <c>getHeadQuest</c> recomputes on read;
    /// here it is read once when a quest-changing method exits, forcing the recomputation on the spot.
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
    /// Obtained/enabled state of all plugins. Write methods: see the enhancer storage and <c>ENHA</c> patches.
    /// Not compared when nobody subscribes to <c>EnhancerChanged</c> (returns "no baseline"; the baseline is taken before the first write after subscribing), so storage adds/removes do not walk the catalog for nothing.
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

            // Record the whole baseline before publishing: a subscriber reading another plugin in its callback already sees the new values.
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
    /// Obtained/enabled/control mode of all skills. Write methods: see the <c>PrSkill</c>/<c>SkillManager</c>/skill menu patches.
    /// Like <see cref="EnhancerStateWatch"/>, not compared when nobody subscribes to <c>SkillChanged</c>.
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

    /// <summary>Press/release of each input action. Write methods are the game's per-frame <c>KEY.updatePressing</c> and the key-clearing methods.</summary>
    internal sealed class InputWatch : GameStateWatch
    {
        internal static readonly InputWatch Instance = new();

        InputWatch() : base("Input action changed")
        {
        }

        protected override bool Observe(bool publish) => InputBinding.Observe(publish);
    }
}
