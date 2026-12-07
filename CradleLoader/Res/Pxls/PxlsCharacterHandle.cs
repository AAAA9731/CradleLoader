using System;
using PixelLiner;

namespace CradleLoader.Res.Pxls
{
    /// <summary>
    /// Handle to a PXLS loaded by a mod. Parsing spans frames, so loading returns the handle immediately; see the <see cref="Ready"/>/<see cref="Faulted"/> events or <see cref="IsReady"/>/<see cref="IsFaulted"/> for the result.
    /// <see cref="Character"/>/<see cref="Image"/> are <c>null</c> until ready, so half-filled textures are never exposed.
    /// </summary>
    public sealed class PxlsCharacterHandle
    {
        private readonly FrameNamePolicy framePolicy;
        private readonly string framePrefix;
        private Action<PxlsCharacterHandle> ready;
        private Action<PxlsCharacterHandle> faulted;

        /// <summary>Resource identity of this PXLS.</summary>
        public ResourceId Id { get; }

        /// <summary>The key in <c>PxlsLoader</c>'s global title dictionary; see <see cref="PxlsNaming.BuildTitle"/>.</summary>
        public string Title { get; }

        /// <summary>Loading is done; <see cref="Character"/> and <see cref="Image"/> are usable.</summary>
        public bool IsReady { get; private set; }
        /// <summary>Loading failed; see <see cref="Error"/> for why. Never <c>true</c> together with <see cref="IsReady"/>.</summary>
        public bool IsFaulted { get; private set; }
        /// <summary>Why loading failed; <c>null</c> if it did not fail.</summary>
        public ResourceLoadException Error { get; private set; }
        /// <summary>Number of external PNG textures this PXLS references, set once ready; 0 means the textures are embedded in the PXLS.</summary>
        public int ExternalTextureCount { get; private set; }

        /// <summary><c>null</c> until ready.</summary>
        public PxlCharacter Character { get; private set; }

        /// <summary><c>null</c> until ready.</summary>
        public XX.MImage Image { get; private set; }

        /// <summary>Raised when loading completes; if already complete when subscribing, invoked once immediately (handles for the same path are shared, so another caller may have finished loading first).</summary>
        public event Action<PxlsCharacterHandle> Ready
        {
            add
            {
                if (IsReady) Raise(value, nameof(Ready));
                else if (!IsFaulted) ready += value;
            }
            remove => ready -= value;
        }

        /// <summary>Raised when loading fails; if already failed when subscribing, invoked once immediately.</summary>
        public event Action<PxlsCharacterHandle> Faulted
        {
            add
            {
                if (IsFaulted) Raise(value, nameof(Faulted));
                else if (!IsReady) faulted += value;
            }
            remove => faulted -= value;
        }

        internal PxlsCharacterHandle(ResourceId id, string title, FrameNamePolicy framePolicy, string framePrefix)
        {
            Id = id;
            Title = title;
            this.framePolicy = framePolicy;
            this.framePrefix = framePrefix ?? "";
        }

        /// <summary>Gets a pose of the character by name; <c>null</c> if not ready or no such pose. Do not cache the result across frames.</summary>
        public PxlPose GetPose(string name) => Character?.getPoseByName(name);

        /// <summary>Gets the currently registered frame from the global <c>XX.MTRX.getPF</c> by <see cref="QualifiedFrameName"/>; always <c>null</c> under <see cref="FrameNamePolicy.None"/>.</summary>
        public PxlFrame GetFrame(string frameName) => XX.MTRX.getPF(QualifiedFrameName(frameName));

        /// <summary>Bare frame name → the key actually registered in <c>OMeshImages</c>.</summary>
        public string QualifiedFrameName(string frameName) =>
            framePolicy == FrameNamePolicy.Prefixed ? framePrefix + frameName : frameName;

        internal void MarkReady(PxlCharacter character, XX.MImage image, int externalTextureCount)
        {
            Character = character;
            Image = image;
            ExternalTextureCount = externalTextureCount;
            IsReady = true;
            Action<PxlsCharacterHandle> callbacks = ready;
            ready = null;
            faulted = null;
            Raise(callbacks, nameof(Ready));
        }

        internal void MarkFaulted(ResourceLoadException error)
        {
            Error = error;
            IsFaulted = true;
            Action<PxlsCharacterHandle> callbacks = faulted;
            ready = null;
            faulted = null;
            Raise(callbacks, nameof(Faulted));
        }

        /// <summary>Invokes each callback in turn; an exception from a callback is only logged and does not affect other callbacks or the completion of other in-flight PXLS loads.</summary>
        private void Raise(Action<PxlsCharacterHandle> callbacks, string callbackName)
        {
            if (callbacks == null)
            {
                return;
            }

            foreach (Delegate callback in callbacks.GetInvocationList())
            {
                try
                {
                    ((Action<PxlsCharacterHandle>)callback)(this);
                }
                catch (Exception ex)
                {
                    CLAPI.Errors.Report(ex, $"running the {callbackName} callback of {Title}");
                }
            }
        }
    }
}
