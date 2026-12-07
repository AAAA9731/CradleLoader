using System.Collections.Generic;
using PixelLiner;

namespace CradleLoader.Res.Pxls
{
    /// <summary>Frame name registration policy. <c>XX.MTRX.OMeshImages</c> is a global flat table; a same-named frame is silently overwritten by the later writer.</summary>
    public enum FrameNamePolicy
    {
        /// <summary>Default: prefix every frame name to avoid collisions. The default prefix is <c>"&lt;modId&gt;/&lt;path&gt;/"</c>; change it with <see cref="Import.PxlsImportSettings.FrameNamePrefix"/>.</summary>
        Prefixed,

        /// <summary>
        /// No prefix; uses the game's frame names directly, for replacing the game's frames. The previous frame is recorded before writing and restored on release; collisions only warn, they do not block.
        /// </summary>
        Raw,

        /// <summary>Registers no frame names; the character is still usable through <see cref="PxlsCharacterHandle.GetPose"/>/<c>GetFrame</c>.</summary>
        None,
    }

    /// <summary>
    /// Record of one frame name write. <see cref="Previous"/> is the frame in <c>OMeshImages</c> before the write (<c>null</c> if none);
    /// when a write beneath it is undone first, that write hands over its own <see cref="Previous"/> (see <see cref="PxlsRegistration.Unregister"/>), so it is mutable.
    /// </summary>
    internal sealed class FrameWrite
    {
        internal FrameWrite(string key, PxlFrame frame, PxlFrame previous)
        {
            Key = key;
            Frame = frame;
            Previous = previous;
        }

        internal string Key { get; }
        internal PxlFrame Frame { get; }
        internal PxlFrame Previous { get; set; }
    }

    /// <summary>Wraps registration/undo of <c>XX.MTRX.assignPxlImages</c>. Must be called after <c>MTRX.assignMI</c>.</summary>
    internal static class PxlsRegistration
    {
        /// <summary>
        /// Writes not yet undone on each key, in write order (the last is on top). Undo order is not necessarily the reverse of write order:
        /// same-named frames within one resource, or two mods overwriting the same key with Raw one after the other, can be undone earlier-first, and this table links up the layer underneath;
        /// otherwise undoing would write back an already destroyed frame.
        /// </summary>
        private static readonly Dictionary<string, List<FrameWrite>> liveWrites = new Dictionary<string, List<FrameWrite>>();

        /// <summary>Registers frame names per policy and returns the writes actually made (<c>null</c> for <see cref="FrameNamePolicy.None"/>).</summary>
        internal static List<FrameWrite> Register(PxlCharacter pc, FrameNamePolicy policy, string prefix)
        {
            switch (policy)
            {
                case FrameNamePolicy.None:
                    return null;

                case FrameNamePolicy.Raw:
                    // Same key rule as Prefixed (pose.title + "." + index, or the frame name), just without a prefix; the result matches the game's assignPxlImages(pc).
                    return RegisterFrames(pc, "");

                case FrameNamePolicy.Prefixed:
                default:
                    return RegisterFrames(pc, prefix);
            }
        }

        /// <summary>
        /// Undoes registration in any order. While later writes are stacked on top, leaves <c>OMeshImages</c> alone and only hands its old value to the layer directly above,
        /// which restores the earlier frame when it is undone; only when on top and the key still holds its own frame does it write back the old value (writing <c>null</c> for a <c>null</c> old value, which equals deleting).
        /// A key already changed by code outside this path (the game itself) is also left alone.
        /// </summary>
        internal static void Unregister(List<FrameWrite> writes)
        {
            if (writes == null)
            {
                return;
            }

            foreach (FrameWrite write in writes)
            {
                if (!liveWrites.TryGetValue(write.Key, out List<FrameWrite> stack))
                {
                    continue;
                }

                int index = stack.IndexOf(write);
                if (index < 0)
                {
                    continue;
                }

                if (index < stack.Count - 1)
                {
                    stack[index + 1].Previous = write.Previous;
                }
                else if (ReferenceEquals(XX.MTRX.getPF(write.Key), write.Frame))
                {
                    XX.MTRX.assignPxlImages(write.Key, write.Previous);
                }

                stack.RemoveAt(index);
                if (stack.Count == 0)
                {
                    liveWrites.Remove(write.Key);
                }
            }
        }

        /// <summary>
        /// Logs one summary warning when the Raw policy overwrites frames of the game (or other mods), listing only the first few keys instead of one line per frame.
        /// Overwriting is the point of Raw, so it only warns and does not block loading.
        /// </summary>
        internal static void WarnIfOverwritten(List<FrameWrite> writes, ResourceId id)
        {
            if (writes == null)
            {
                return;
            }

            // For same-named frames in one file, the later one's old value is the earlier one: that is not overwriting someone else.
            var own = new HashSet<PxlFrame>();
            foreach (FrameWrite write in writes)
            {
                own.Add(write.Frame);
            }

            const int sampleLimit = 5;
            int count = 0;
            List<string> sample = new List<string>();
            foreach (FrameWrite write in writes)
            {
                if (write.Previous == null || own.Contains(write.Previous))
                {
                    continue;
                }

                count++;
                if (sample.Count < sampleLimit)
                {
                    sample.Add(write.Key);
                }
            }

            if (count == 0)
            {
                return;
            }

            string more = count > sample.Count ? ", ..." : "";
            Plugin.Logger.LogWarning(
                $"[CradleLoader.Res] {id} (mod \"{id.ModId}\", path \"{id.Path}\") overwrote {count} existing frame(s) with Raw frame names; " +
                $"first keys: {string.Join(", ", sample)}{more}. The previous frames are restored when this resource is released.");
        }

        private static List<FrameWrite> RegisterFrames(PxlCharacter pc, string prefix)
        {
            List<FrameWrite> written = new List<FrameWrite>();

            int poseCount = pc.countPoses();
            for (int p = 0; p < poseCount; p++)
            {
                PxlPose pose = pc.getPose(p);

                // 8 direction slots, matching the loop bound of XX.MTRX.assignPxlImages(PxlPose, bool).
                for (int aim = 0; aim < 8; aim++)
                {
                    if (!pose.isValidAim(aim) || pose.isFlipped(aim))
                    {
                        continue;
                    }

                    PxlSequence sequence = pose.getSequence(aim);
                    int frameCount = sequence.countFrames();
                    for (int f = 0; f < frameCount; f++)
                    {
                        PxlFrame frame = sequence.getFrame(f);
                        string baseName = string.IsNullOrEmpty(frame.name) ? pose.title + "." + f : frame.name;
                        string key = prefix + baseName;
                        PxlFrame previous = XX.MTRX.getPF(key);
                        XX.MTRX.assignPxlImages(key, frame);
                        var write = new FrameWrite(key, frame, previous);
                        written.Add(write);
                        if (!liveWrites.TryGetValue(key, out List<FrameWrite> stack))
                        {
                            stack = new List<FrameWrite>(1);
                            liveWrites.Add(key, stack);
                        }

                        stack.Add(write);
                    }
                }
            }

            return written;
        }
    }
}
