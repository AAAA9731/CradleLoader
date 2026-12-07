#nullable enable
using System;
using CradleLoader.Res.Pxls;
using m2d;
using PixelLiner;
using UnityEngine;
using XX;

namespace CradleLoader.Map.Elements
{
    /// <summary>
    /// PXL appearance of a map element: advances frames through the pose's sequence and draws the current frame.
    /// Frame advance follows <c>BasicAnimator.updateAnimator</c>: time unit 1/60 second, frame duration from <see cref="PxlFrame.crf60"/> (at least 1).
    /// </summary>
    internal sealed class MapElementAppearance
    {
        private PxlsCharacterHandle? handle;
        private string? poseName;
        private bool loop;
        private PxlSequence? sequence;
        private int[] endAt = Array.Empty<int>();
        private int loopTo;
        private int loopShift;
        private int cframe;
        private float keika;
        private bool finished;
        private bool warnedMissingPose;

        internal bool Flip;

        internal Vector2 Offset;

        internal bool IsFinished => finished;

        internal void Set(PxlsCharacterHandle pxls, string pose, bool loop)
        {
            if (pxls == null) throw new ArgumentNullException(nameof(pxls));
            if (pose == null) throw new ArgumentNullException(nameof(pose));
            if (handle == pxls && poseName == pose && this.loop == loop)
            {
                return;
            }

            Detach();
            handle = pxls;
            poseName = pose;
            this.loop = loop;
            sequence = null;
            cframe = 0;
            keika = 0f;
            finished = false;
            warnedMissingPose = false;
            pxls.Ready += OnReady;
            pxls.Faulted += OnFaulted;
        }

        internal void Play(string pose, bool loop)
        {
            if (handle == null) return;
            Set(handle, pose, loop);
        }

        internal void Clear()
        {
            Detach();
            handle = null;
            poseName = null;
            sequence = null;
            endAt = Array.Empty<int>();
            finished = false;
        }

        /// <summary><paramref name="ts"/> is <c>Map2d.TS</c>; 1 is 1/60 second.</summary>
        internal void Advance(float ts)
        {
            if (sequence == null || finished || ts <= 0f || endAt.Length == 0) return;

            keika += ts;
            int last = endAt.Length - 1;
            while (keika >= endAt[cframe])
            {
                if (cframe >= last)
                {
                    if (!loop)
                    {
                        finished = true;
                        keika = endAt[last];
                        return;
                    }
                    keika -= loopShift != 0 ? loopShift : endAt[last];
                    cframe = loopTo;
                }
                else
                {
                    cframe++;
                }
            }
        }

        /// <summary>Draws nothing when the current frame does not exist or the resource is not ready.</summary>
        internal void Draw(EffectItem Ef, Map2d Mp)
        {
            if (sequence == null || handle?.Image == null) return;
            PxlFrame frame = sequence.getFrame(cframe);
            Ef.GetMesh("", Mp.Dgn.getWithLightTextureMaterial(handle.Image))
                .RotaPF(Offset.x, Offset.y, 1f, 1f, 0f, frame, Flip);
        }

        private void OnReady(PxlsCharacterHandle _)
        {
            Resolve();
        }

        private void OnFaulted(PxlsCharacterHandle pxls)
        {
            if (pxls.Error != null)
            {
                CLAPI.Errors.Report(pxls.Error, "map element pxls " + pxls.Title);
            }
        }

        private void Resolve()
        {
            if (handle == null || poseName == null || !handle.IsReady) return;

            PxlPose? pose = handle.GetPose(poseName);
            if (pose == null)
            {
                if (!warnedMissingPose)
                {
                    warnedMissingPose = true;
                    Plugin.Logger.LogWarning($"[CradleLoader.Map.Elements] Pose '{poseName}' is not in {handle.Title}.");
                }
                return;
            }

            PxlSequence? sq = pose.getSequence(0);
            if (sq == null)
            {
                foreach (PxlSequence candidate in pose.ASq)
                {
                    if (candidate != null)
                    {
                        sq = candidate;
                        break;
                    }
                }
            }
            if (sq == null || sq.countFrames() == 0) return;

            int n = sq.countFrames();
            endAt = new int[n];
            int acc = 0;
            for (int i = 0; i < n; i++)
            {
                acc += Math.Max(1, sq.getFrame(i).crf60);
                endAt[i] = acc;
            }
            loopTo = Math.Max(0, Math.Min(n - 1, sq.loop_to));
            loopShift = endAt[n - 1] - (loopTo > 0 ? endAt[loopTo - 1] : 0);
            sequence = sq;
            cframe = 0;
            keika = 0f;
            finished = false;
        }

        private void Detach()
        {
            if (handle == null) return;
            handle.Ready -= OnReady;
            handle.Faulted -= OnFaulted;
        }
    }
}
