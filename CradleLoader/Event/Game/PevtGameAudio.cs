using System;
using CradleLoader.API;
using CradleLoader.Pevt.Runtime;
using XX;

namespace CradleLoader.Event.Game
{
    /// <summary>
    /// 音效与语音。播放走 CradleLoader 的 <see cref="CLAPI.Game.Audio.Play"/>，
    /// 它已经管好了并发上限和播完回收——组件不再自己 new CRI 播放器，拿到的是原版 <see cref="SndPlayer"/>。
    /// </summary>
    internal sealed class PevtGameAudio : IPevtAudio
    {
        private readonly PevtGameClock _clock;
        private SndPlayer _ambience;

        /// <summary>环境声播放期间订着 <c>WorldEnded</c>：世界卸载时 CradleLoader 会停掉并回收全部播放器，那之后不能再碰它。</summary>
        private bool _watchingWorld;

        public PevtGameAudio(PevtGameClock clock)
        {
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        }

        /// <summary>
        /// 音量为 0 直接不播；其余情况把 volume/pitch 覆写到这一次播放的 CRI 播放器上。
        /// 覆写只影响本次播放实例，不动全局类别音量。
        /// </summary>
        public void PlaySound(string soundId, float volume, float pitch)
        {
            if (volume <= 0f)
                return;

            PevtGameHost.Guard("PlaySound", () => Apply(Play(soundId, false), volume, pitch));
        }

        /// <summary>空 cue 不播（<see cref="CLAPI.Game.Audio.Play"/> 对空 cue 抛参数异常）；并发已满或原版没播起来时为 null。</summary>
        private static SndPlayer Play(string cue, bool loop) =>
            string.IsNullOrEmpty(cue) ? null : CLAPI.Game.Audio.Play(cue, loop);

        /// <summary>1 是"按 cue 自己的设定"，因此只有偏离 1 时才下发覆写。</summary>
        private static void Apply(SndPlayer player, float volume, float pitch)
        {
            if (player == null)
                return;

            if (volume != 1f)
                SetVolume(player, volume);
            if (pitch != 1f)
                SetPitch(player, pitch);
        }

        /// <summary>
        /// 为这一次播放覆写音量，1 表示按 cue 自己的设定播放。<c>base_volume</c> 是类别音量（乘主音量），改不了单次播放；
        /// 单次覆写只能落到 CRI 播放器上，而且必须 <c>UpdateAll</c> 一次才会作用到已经在响的声音。
        /// </summary>
        private static void SetVolume(SndPlayer player, float volume)
        {
            CriWare.CriAtomExPlayer exPlayer = player.getPlayerInstance();
            if (exPlayer == null)
                return;

            exPlayer.SetVolume(Math.Max(0f, volume) * player.base_volume);
            exPlayer.UpdateAll();
        }

        /// <summary>为这一次播放覆写音高：倍率 <c>r</c> 换算成 CRI 的音分 <c>1200 * log2(r)</c>。</summary>
        private static void SetPitch(SndPlayer player, float ratio)
        {
            CriWare.CriAtomExPlayer exPlayer = player.getPlayerInstance();
            if (exPlayer == null || ratio <= 0f)
                return;

            exPlayer.SetPitch(1200f * (float)(Math.Log(ratio) / Math.Log(2d)));
            exPlayer.UpdateAll();
        }

        /// <summary>
        /// 语音。人物 ID 只用于诊断与将来的口型同步；cue 名由 <c>voiceId</c> 直接给出，
        /// 不从原版人物短键推导——那会把短键带回公开参数里。
        /// </summary>
        public void PlayVoice(string actorId, string voiceId, float volume)
        {
            if (volume <= 0f)
                return;

            PevtGameHost.Guard("PlayVoice", () => Apply(Play(voiceId, false), volume, 1f));
        }

        public PevtWait PlayAmbience(string trackId, float volume, int fadeFrames)
        {
            PevtGameHost.Guard("PlayAmbience", () =>
            {
                StopAmbienceNow();
                _ambience = Play(trackId, true);
                if (_ambience != null && !_watchingWorld)
                {
                    CLAPI.Game.Callbacks.WorldEnded += OnWorldEnded;
                    _watchingWorld = true;
                }

                Apply(_ambience, volume, 1f);
            });

            return TrackFrames(fadeFrames);
        }

        public PevtWait StopAmbience(int fadeFrames)
        {
            PevtGameHost.Guard("StopAmbience", StopAmbienceNow);
            return TrackFrames(fadeFrames);
        }

        private void StopAmbienceNow()
        {
            // 回标题时音频运行时会回收全部播放器，那时 OnWorldEnded 已经把引用丢掉，这里不会再碰已回收的播放器。
            SndPlayer ambience = _ambience;
            _ambience = null;
            StopWatchingWorld();
            ambience?.Stop();
        }

        private void OnWorldEnded(object sender, WorldEndedEventArgs data)
        {
            _ambience = null;
            StopWatchingWorld();
        }

        private void StopWatchingWorld()
        {
            if (!_watchingWorld)
                return;

            _watchingWorld = false;
            CLAPI.Game.Callbacks.WorldEnded -= OnWorldEnded;
        }

        /// <summary>事件结束、替换或异常时停掉环境声。</summary>
        public void ReleaseAll() => PevtGameHost.Guard("ReleaseAmbience", StopAmbienceNow);

        private PevtWait TrackFrames(int frames)
        {
            if (frames <= 0)
                return new PevtFrameWait(0);

            long deadline = _clock.Frame + frames;
            _clock.RegisterMotion(() => _clock.Frame >= deadline);
            return new PevtFrameWait(frames);
        }
    }

    /// <summary>
    /// BGM。全部操作映射到原版 <see cref="BGM"/> 自己的淡入淡出模型——<c>fadeout(100)</c> 是淡回满音量，
    /// <c>fadeout(0)</c> 是淡到静音，音量缩放就是淡到某个百分比，因此与原版事件里的 BGM 行为完全一致。
    /// </summary>
    internal sealed class PevtGameMusic : IPevtMusic
    {
        private readonly PevtGameClock _clock;
        private readonly PevtGameResources _resources;

        private bool _touched;

        public PevtGameMusic(PevtGameClock clock, PevtGameResources resources)
        {
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            _resources = resources ?? throw new ArgumentNullException(nameof(resources));
        }

        /// <summary>切到已经由 <c>PreloadAudio</c> 备好的下一条 BGM。</summary>
        public PevtWait Replace(string musicId, int fadeFrames)
        {
            PevtGameHost.Guard("MusicReplace", () =>
            {
                _touched = true;
                BGM.replace(fadeFrames, fadeFrames, true, false);
            });

            return TrackFrames(fadeFrames);
        }

        public PevtWait Stop(int fadeFrames)
        {
            PevtGameHost.Guard("MusicStop", () =>
            {
                _touched = true;
                BGM.fadeout(0f, fadeFrames, true);
            });

            return TrackFrames(fadeFrames);
        }

        /// <summary>
        /// 卸载本事件加载过的 BGM sheet。
        /// </summary>
        public void ReleaseCurrent() =>
            PevtGameHost.Guard("MusicRelease", () =>
            {
                _resources.ReleaseAudioSheets();
                BGM.flushEventLoadedTiming();
            });

        public PevtWait Pause(int fadeFrames)
        {
            PevtGameHost.Guard("MusicPause", () =>
            {
                _touched = true;

                // auto_unload=false：暂停不卸载 sheet，否则 Resume 时无声可恢复。
                BGM.fadeout(0f, fadeFrames, false);
            });

            return TrackFrames(fadeFrames);
        }

        public PevtWait Resume(int fadeFrames)
        {
            PevtGameHost.Guard("MusicResume", () => BGM.fadeout(100f, fadeFrames, false));
            return TrackFrames(fadeFrames);
        }

        public PevtWait FadeVolume(float scale, int frames)
        {
            PevtGameHost.Guard("MusicFadeVolume", () =>
            {
                _touched = true;
                BGM.fadeout(scale * 100f, frames, false);
            });

            return TrackFrames(frames);
        }

        public void GoToBlock(string blockId) =>
            PevtGameHost.Guard("MusicGoToBlock", () => BGM.GotoBlock(blockId, true));

        /// <summary>事件结束时把音量恢复到满值；具体播哪条曲子由地图自己的 BGM 逻辑决定。</summary>
        public void ReleaseAll()
        {
            if (!_touched)
                return;

            _touched = false;
            PevtGameHost.Guard("MusicRestore", () => BGM.fadeout(100f, 0f, false));
        }

        private PevtWait TrackFrames(int frames)
        {
            if (frames <= 0)
                return new PevtFrameWait(0);

            long deadline = _clock.Frame + frames;
            _clock.RegisterMotion(() => _clock.Frame >= deadline);
            return new PevtFrameWait(frames);
        }
    }
}
