using System;
using PixelLiner;

namespace CradleLoader.Res.Pxls
{
    /// <summary>
    /// A read-only handle borrowing a game PXLS. <see cref="PxlsCharacterHandle"/> is a mod resource that CradleLoader loads and releases itself; this one only projects the <see cref="PxlCharacter"/> the game currently has loaded.
    /// Every read of <see cref="Character"/>, <see cref="Image"/> and <see cref="IsReady"/> looks up the game's dictionary again: the game loads on demand and also unloads, so a resource not loaded when borrowed is seen once it loads.
    /// Releasing this handle only revokes the borrow; it does not call <c>disposeCharacter</c> or <c>releaseMI</c>. The game manages the lifetime of its objects.
    /// </summary>
    public sealed class GamePxlsLease
    {
        private bool released;
        private PxlCharacter character;
        private XX.MImage image;

        /// <summary>Identity of the borrowed game PXLS.</summary>
        public GamePxlsId Id { get; }

        /// <summary>The <c>PxlsLoader</c> title of the latest hit, showing which key matched when diagnosing; <c>null</c> before any hit.</summary>
        public string Title { get; internal set; }

        /// <summary>The character the game currently has loaded; <c>null</c> if not loaded yet, unloaded by the game, or the borrow was revoked.</summary>
        public PxlCharacter Character
        {
            get
            {
                GamePxlsBridge.Refresh(this);
                return character;
            }
        }

        /// <summary>The MImage the game built for this character; <c>null</c> until the game builds it.</summary>
        public XX.MImage Image
        {
            get
            {
                GamePxlsBridge.Refresh(this);
                return image;
            }
        }

        /// <summary>Whether the game currently has this character loaded, i.e. <see cref="Character"/> is not <c>null</c>; looked up again on every read.</summary>
        public bool IsReady => Character != null;

        /// <summary>The borrow has been revoked; <see cref="IsReady"/> is always false from then on.</summary>
        public bool IsReleased => released;

        internal GamePxlsLease(GamePxlsId id) => Id = id;

        internal void Bind(PxlCharacter character, XX.MImage image)
        {
            if (released)
                return;

            this.character = character;
            this.image = image;
        }

        /// <summary>Gets a pose of the game character by name; <c>null</c> if not ready or no such pose. Do not cache the result across frames.</summary>
        public PxlPose GetPose(string name) => Character?.getPoseByName(name);

        /// <summary>Gets a frame from the global frame table by the game's frame name; <c>null</c> if not ready. The game's frame names are the global keys directly, with no prefix as for mod resources.</summary>
        public PxlFrame GetFrame(string frameName) => IsReady ? XX.MTRX.getPF(frameName) : null;

        /// <summary>
        /// Revokes the borrow. Idempotent; only nulls this handle's references to the game's objects and never touches the game's own reference counts.
        /// </summary>
        public void Release()
        {
            if (released)
                return;

            released = true;
            character = null;
            image = null;
            GamePxlsBridge.Forget(this);
        }

        public override string ToString()
        {
            if (released)
                return $"{Id} (released)";

            return IsReady ? $"{Id} (ready)" : $"{Id} (loading)";
        }
    }
}
