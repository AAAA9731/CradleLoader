using System.Collections.Generic;
using CriWare;
using XX;

namespace CradleLoader.API
{
    /// <summary>
    /// Ownership center for the vanilla players created by <see cref="CLAPI.Game.Audio.Play"/>: creates them, publishes <see cref="CLAPI.Game.Callbacks.SoundPlayed"/>,
    /// and reclaims (<c>Dispose</c>) them when done. CRI players have no managed callback when they finish, so they are polled every frame for whether they still sound.
    /// </summary>
    internal static class GameAudioRuntime
    {
        /// <summary>Limit on sounds playing at once; once reached, new requests are rejected rather than cutting off ones already playing.</summary>
        const int MaxConcurrentSounds = 32;

        /// <summary>No reclaiming during the first frames after playback starts: a CRI player does not report "playing" right when <c>play()</c> returns, so without this grace period it would be judged finished.</summary>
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

            // The game dedupes the same cue within a frame by default; looping playback has to bypass that or one play gets swallowed.
            if (!player.play(cue, loop))
            {
                player.Dispose();
                return null;
            }

            live.Add(new LivePlayer(player, cue, loop, UnityEngine.Time.frameCount));
            GameCallbackChannels.SoundPlayed.Publish(() => new SoundPlayedEventArgs(cue, player));
            return player;
        }

        /// <summary>Called by the per-frame pump: reclaims finished players and replays looping sounds that went silent.</summary>
        internal static void Pump() => Collect();

        /// <summary>Stops and reclaims a player created by <see cref="Play"/>; returns <c>false</c> when it is not held here (already reclaimed, or not created here).</summary>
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

        /// <summary>On world unload, stops and reclaims all players still held (looping sounds do not stop on their own).</summary>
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

                // No alive check during the start grace period: a CRI player does not report "playing" right after play() returns.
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
                    // If the state cannot be queried, treat it as finished.
                    sounding = false;
                }

                if (sounding)
                {
                    continue;
                }

                // A looping sound should keep sounding; if it stopped, CRI usually took its voice or something external stopped it, so replay once; reclaim only if replay fails.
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
        /// Asks the CRI player itself whether it is still playing. Not <c>SndPlayer.isPlaying()</c>: for a looping cue with is_loop 2,
        /// it keeps returning <c>true</c> after CRI has stopped, so a looping sound would never be seen as silent.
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

        /// <summary>Plays the same cue again as is. Returns <c>false</c> on failure (e.g. the cue is gone) or exception.</summary>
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
