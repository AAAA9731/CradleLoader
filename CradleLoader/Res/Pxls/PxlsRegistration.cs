using System.Collections.Generic;
using PixelLiner;

namespace CradleLoader.Res.Pxls
{
    /// <summary>帧名注册策略。<c>XX.MTRX.OMeshImages</c> 是全局扁平表，同名帧会被后写者静默覆盖。</summary>
    public enum FrameNamePolicy
    {
        /// <summary>默认：每个帧名前加前缀，避免撞名。前缀缺省是 <c>"&lt;modId&gt;/&lt;path&gt;/"</c>，可用 <see cref="Import.PxlsImportSettings.FrameNamePrefix"/> 改。</summary>
        Prefixed,

        /// <summary>
        /// 不加前缀，直接用原版帧名，用于替换原版帧。写入前记下原来的帧，释放时还回去；撞车只警告不阻止。
        /// </summary>
        Raw,

        /// <summary>不注册帧名；角色仍可通过 <see cref="PxlsCharacterHandle.GetPose"/>/<c>GetFrame</c> 使用。</summary>
        None,
    }

    /// <summary>
    /// 一次帧名写入的记录。<see cref="Previous"/> 是写入前 <c>OMeshImages</c> 里的帧（没有则为 <c>null</c>）；
    /// 压在它下面的写入先撤销时，会把自己的 <see cref="Previous"/> 交给它（见 <see cref="PxlsRegistration.Unregister"/>），所以可变。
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

    /// <summary>包装 <c>XX.MTRX.assignPxlImages</c> 的注册/撤销。必须在 <c>MTRX.assignMI</c> 之后调用。</summary>
    internal static class PxlsRegistration
    {
        /// <summary>
        /// 每个键上还没撤销的写入，按写入先后排（最后一个在最上面）。撤销顺序和写入顺序不一定相反：
        /// 同一资源里重名的帧、两个模组先后用 Raw 覆盖同一个键，先写的都可能先撤销，要靠这张表把"下面那层"接好，
        /// 不然撤销时会把已经销毁的帧写回去。
        /// </summary>
        private static readonly Dictionary<string, List<FrameWrite>> liveWrites = new Dictionary<string, List<FrameWrite>>();

        /// <summary>按策略注册帧名，返回实际写入的记录（<see cref="FrameNamePolicy.None"/> 返回 <c>null</c>）。</summary>
        internal static List<FrameWrite> Register(PxlCharacter pc, FrameNamePolicy policy, string prefix)
        {
            switch (policy)
            {
                case FrameNamePolicy.None:
                    return null;

                case FrameNamePolicy.Raw:
                    // 与 Prefixed 共用同一套键规则（pose.title + "." + 序号 或 帧名），只是不加前缀，结果和原版 assignPxlImages(pc) 一致。
                    return RegisterFrames(pc, "");

                case FrameNamePolicy.Prefixed:
                default:
                    return RegisterFrames(pc, prefix);
            }
        }

        /// <summary>
        /// 撤销注册，顺序不限。上面还压着后来的写入时，不碰 <c>OMeshImages</c>，只把自己的旧值交给紧挨着的上一层，
        /// 等它撤销时直接还到更早的帧；自己在最上面、键上也仍是自己写的帧时，才写回旧值（旧值为 <c>null</c> 时写 <c>null</c>，等效于删除）。
        /// 键已经被不经过这里的代码（原版自己）改掉的，也不动。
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
        /// Raw 策略覆盖了原版（或其它模组）的帧时打一条汇总警告，只列前几个键，不逐帧刷屏。
        /// 覆盖是 Raw 的本意，所以只提醒，不阻止加载。
        /// </summary>
        internal static void WarnIfOverwritten(List<FrameWrite> writes, ResourceId id)
        {
            if (writes == null)
            {
                return;
            }

            // 同一个文件里重名的帧，后一个的旧值是前一个：那不算覆盖别人。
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

                // 8 个朝向槽位与 XX.MTRX.assignPxlImages(PxlPose, bool) 的遍历上限一致。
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
