using System.Collections.Generic;
using CriWare;
using XX;

namespace CradleLoader.API
{
    /// <summary>
    /// <see cref="CLAPI.Game.Audio.Play"/> 建出来的原版播放器的所有权中心：创建、发布 <see cref="CLAPI.Game.Callbacks.SoundPlayed"/>，
    /// 播完后回收（<c>Dispose</c>）。CRI 播放器播完没有托管层回调，只能逐帧问它还响不响。
    /// </summary>
    internal static class GameAudioRuntime
    {
        /// <summary>同时在播的音效上限；到顶后新请求被拒绝而不是挤掉正在响的。</summary>
        const int MaxConcurrentSounds = 32;

        /// <summary>刚开播的这几帧不做回收：CRI 播放器不是 <c>play()</c> 一返回就立刻报 "playing"，缺这个宽限期会被误判为已播完。</summary>
        const int CollectGraceFrames = 10;

        readonly struct LivePlayer
        {
            internal LivePlayer(SndPlayer player, string cue, bool loop, int bornFrame)
            {
                Player = player;
                Cue = cue;
                Loop = loop;
                BornFrame = bornFrame;
            }

            internal SndPlayer Player { get; }

            internal string Cue { get; }

            internal bool Loop { get; }

            internal int BornFrame { get; }
        }

        static readonly List<LivePlayer> live = new(8);

        static long nextPlayerId = 1;

        internal static SndPlayer Play(string cue, bool loop)
        {
            Collect();

            if (live.Count >= MaxConcurrentSounds)
            {
                Plugin.Logger.LogWarning(
                    $"[CradleLoader] Reached the concurrent sound limit of {MaxConcurrentSounds}; ignoring: {cue}.");
                return null;
            }

            var player = new SndPlayer($"cl_snd_{nextPlayerId++}");

            // 游戏默认同帧内对同一 cue 去重；循环播放需绕过，否则会被吃掉一次。
            if (!player.play(cue, loop))
            {
                player.Dispose();
                return null;
            }

            live.Add(new LivePlayer(player, cue, loop, UnityEngine.Time.frameCount));
            GameCallbackChannels.SoundPlayed.Publish(() => new SoundPlayedEventArgs(cue, player));
            return player;
        }

        /// <summary>由每帧的泵调用：回收已经播完的播放器，并重播不响了的循环音效。</summary>
        internal static void Pump() => Collect();

        /// <summary>停掉并回收 <see cref="Play"/> 建出来的播放器；不在手上（已回收、不是这里建的）时返回 <c>false</c>。</summary>
        internal static bool Stop(SndPlayer player)
        {
            int index = live.FindIndex(entry => ReferenceEquals(entry.Player, player));
            if (index < 0)
            {
                return false;
            }

            live.RemoveAt(index);
            try
            {
                player.Stop();
            }
            finally
            {
                player.Dispose();
            }

            return true;
        }

        /// <summary>世界卸载时把还在手上的播放器全部停掉并回收（循环音效不会自己停）。</summary>
        internal static void ReleaseAll()
        {
            for (int i = live.Count - 1; i >= 0; i--)
            {
                SndPlayer player = live[i].Player;
                live.RemoveAt(i);
                try
                {
                    player.Stop();
                    player.Dispose();
                }
                catch (System.Exception ex)
                {
                    CLAPI.Errors.Report(ex, "Releasing a sound player");
                }
            }
        }

        static void Collect()
        {
            if (live.Count == 0)
            {
                return;
            }

            int frame = UnityEngine.Time.frameCount;
            for (int i = live.Count - 1; i >= 0; i--)
            {
                LivePlayer entry = live[i];

                // 开播宽限期内不判死活：play() 返回后 CRI 播放器不会立刻报 "playing"。
                if (frame - entry.BornFrame < CollectGraceFrames)
                {
                    continue;
                }

                bool sounding;
                try
                {
                    sounding = IsSounding(entry.Player);
                }
                catch (System.Exception)
                {
                    // 问不出状态一律当作已结束。
                    sounding = false;
                }

                if (sounding)
                {
                    continue;
                }

                // 循环音效本来该一直响，不响了通常是 CRI 抢走了声部，或外部停了它，所以重播一次；重播不起来才回收。
                if (entry.Loop && Replay(entry))
                {
                    live[i] = new LivePlayer(entry.Player, entry.Cue, true, frame);
                    continue;
                }

                live.RemoveAt(i);
                try
                {
                    entry.Player.Dispose();
                }
                catch (System.Exception ex)
                {
                    CLAPI.Errors.Report(ex, "Releasing a finished sound player");
                }
            }
        }

        /// <summary>
        /// 问 CRI 播放器本身是否还在播。不用 <c>SndPlayer.isPlaying()</c>：循环 cue 的 is_loop 为 2 时，
        /// 它在 CRI 已经停下后仍返回 <c>true</c>，循环音效就永远判不出"不响"。
        /// </summary>
        static bool IsSounding(SndPlayer player)
        {
            CriAtomExPlayer exp = player.getPlayerInstance();
            if (exp == null)
            {
                return false;
            }

            CriAtomExPlayer.Status status = exp.GetStatus();
            return status == CriAtomExPlayer.Status.Prep || status == CriAtomExPlayer.Status.Playing;
        }

        /// <summary>原样再播一遍同一个 cue。失败（比如 cue 已经不在）或抛异常返回 <c>false</c>。</summary>
        static bool Replay(LivePlayer entry)
        {
            try
            {
                return entry.Player.play(entry.Cue, true);
            }
            catch (System.Exception ex)
            {
                CLAPI.Errors.Report(ex, "Replaying a looping sound");
                return false;
            }
        }
    }
}
