using System;
using CriWare;
using XX;

namespace CradleLoader.API
{
    /// <summary>
    /// 一次音效播放（而非一个音效名，因为同一音效可能同时响多次）。取得实例的入口是
    /// <c>CLAPI.Game.Audio.Play</c> 与 <see cref="CLAPI.Game.Callbacks.SoundPlayed"/> 事件；
    /// 播放结束后失效，之后再调用它的成员会抛 <see cref="InvalidGameInstanceException"/>，先看 <see cref="GameInstance.IsValid"/>。
    /// </summary>
    public sealed class GameAudioPlayback : GameInstance<SndPlayer>
    {
        /// <summary>刚开播的这几帧不做回收：CRI 播放器不是 <c>play()</c> 一返回就立刻报 "playing"，缺这个宽限期会被误判为已播完。</summary>
        internal const int CollectGraceFrames = 10;

        readonly int bornFrame;

        bool released;

        internal GameAudioPlayback(SndPlayer player, string cue) : base(player)
        {
            Cue = cue;
            bornFrame = UnityEngine.Time.frameCount;
        }

        /// <summary>这次播放的 cue 名，不对外公开，只在库内部使用（诊断与回调负荷）。</summary>
        internal string Cue { get; }

        private protected override bool IsNativeAlive => !released;

        private protected override string Describe() => $"GameAudioPlayback({Cue})";

        /// <summary>判断该播放实例是否循环播放。</summary>
        public bool IsLooping => Read(static p => p.is_loop != 0);

        /// <summary>获取该播放实例的基础音量。</summary>
        public float BaseVolume => Read(static p => p.base_volume);

        /// <summary>获取该播放实例的剩余播放毫秒数；无法确定时为 0。</summary>
        public long RemainingMilliseconds => Read(static p => p.rest_duration_milisecond);

        /// <summary>
        /// 为这一次播放覆写音量，1 表示按 cue 自己的设定播放。
        ///
        /// <see cref="BaseVolume"/> 是只读的类别音量（音效/语音/BGM 各一档乘主音量），改不了单次播放；
        /// 单次覆写只能落到 CRI 播放器上，而且必须 <c>Update</c> 一次才会作用到已经在响的声音。
        /// </summary>
        public void SetVolume(float volume) => Act(p =>
        {
            CriAtomExPlayer exPlayer = p.getPlayerInstance();
            if (exPlayer == null)
            {
                return;
            }

            exPlayer.SetVolume(Math.Max(0f, volume) * p.base_volume);
            exPlayer.UpdateAll();
        });

        /// <summary>
        /// 为这一次播放覆写音高。参数是倍率（1 表示原速），内部换算成 CRI 的音分：
        /// 一个八度是 1200 音分，因此倍率 <c>r</c> 对应 <c>1200 * log2(r)</c>。
        /// </summary>
        public void SetPitch(float ratio) => Act(p =>
        {
            CriAtomExPlayer exPlayer = p.getPlayerInstance();
            if (exPlayer == null || ratio <= 0f)
            {
                return;
            }

            exPlayer.SetPitch(1200f * (float)(Math.Log(ratio) / Math.Log(2d)));
            exPlayer.UpdateAll();
        });

        /// <summary>停止该音频播放实例。</summary>
        public void Stop() => Act(static p => p.Stop());

        /// <summary>暂停或恢复该音频播放实例。</summary>
        public void SetPaused(bool paused) => Act(p =>
        {
            if (paused)
            {
                p.Pause();
            }
            else
            {
                p.Start();
            }
        });

        /// <summary>判断该音频播放实例是否正在播放。</summary>
        public bool IsPlaying => Read(static p => p.isPlaying());

        /// <summary>设置该播放实例的 AISAC 控制值（游戏用它做距离衰减、水下闷音之类的实时效果）。</summary>
        public void SetAisac(string control, float value) => Act(p =>
        {
            if (!string.IsNullOrEmpty(control))
            {
                p.SetAisacControl(control, value);
            }
        });

        /// <summary>这次播放是否已经过了开播宽限期，可以按 <c>isPlaying()</c> 判断死活了。</summary>
        internal bool PastGracePeriod => UnityEngine.Time.frameCount - bornFrame >= CollectGraceFrames;

        /// <summary>由音频运行时在回收这次播放时调用：释放 CRI 播放器并让包装器失效。</summary>
        internal void Release()
        {
            if (released)
            {
                return;
            }

            released = true;
            GameCall.Act(native.Dispose, "GameAudioPlayback.Release");
            Invalidate();
        }

        /// <summary>问不出状态一律当作已结束。</summary>
        internal bool StillSounding() => !released && GameCall.Read(native.isPlaying, false, "GameAudioPlayback.StillSounding");
    }
}
