using nel;
using CradleLoader.Magic.Definitions;
using CradleLoader.Magic.Game;
using CradleLoader.Magic.Runtime;

namespace CradleLoader.Magic
{
    /// <summary>
    /// Public facade of CradleLoader.Magic: look up registrations, grant and revoke custom magic, register sprite sheet animations.
    /// Magic itself is not registered here but by the provider attribute in the generated <c>.cmagic.g.cs</c> (registration must happen before loading a save).
    /// </summary>
    public static class MagicAPI
    {
        /// <summary>Registers a sprite sheet animation, see <see cref="MagicAnimationSpec"/>; registering the same id again replaces the earlier one and logs a warning. Call before casting, usually at mod startup.</summary>
        public static void RegisterAnimation(string animationId, MagicAnimationSpec spec) =>
            MagicAnimations.Register(animationId, spec);

        /// <summary>Whether this Id registered successfully. Returns false for magic that failed to register.</summary>
        public static bool IsRegistered(string magicId) => MagicRegistry.TryGet(magicId, out _);

        /// <summary>Gets the registered static definition; <c>null</c> if not registered.</summary>
        public static MagicDefinition GetDefinition(string magicId) =>
            MagicRegistry.TryGet(magicId, out MagicRegistration registration) ? registration.Definition : null;

        /// <summary>
        /// Numeric <c>MGKIND</c> assigned to it; 0 if not registered. Persisted once assigned; this is what saves store.
        /// </summary>
        public static int GetNumericId(string magicId) =>
            MagicRegistry.TryGet(magicId, out MagicRegistration registration) ? (int)registration.Kind : 0;

        /// <summary>Whether the player has learned this custom magic. Returns false when the player is not present or the magic is not registered.</summary>
        public static bool IsGranted(string magicId)
        {
            if (!MagicRegistry.TryGet(magicId, out MagicRegistration registration))
            {
                return false;
            }

            MagicSelector selector = ResolveSelector();
            // isObtained means "learned"; isAssigned only means "in a magic slot", so magic learned but not slotted would count as not learned.
            return selector != null && selector.isObtained(registration.Kind);
        }

        /// <summary>
        /// Grants the player this custom magic (vanilla "learn"). Returns false when the player is not present or the magic is not registered.
        /// The first grant sets the grade to <paramref name="maxGrade"/>; calling again when already learned raises the grade by 1 per vanilla rules, and at least to <paramref name="maxGrade"/>.
        /// Registration does not unlock it automatically; call this explicitly.
        /// </summary>
        public static bool Grant(string magicId, int maxGrade = 0)
        {
            if (!MagicRegistry.TryGet(magicId, out MagicRegistration registration))
            {
                MagicLog.Warn("Cannot grant '" + magicId + "': no such registered magic.");
                return false;
            }

            MagicSelector selector = ResolveSelector();
            if (selector == null)
            {
                return false;
            }

            // setObtainFlag does nothing when MKind is missing, so make sure MKind is injected first.
            MagicKindInjector.Inject();

            // On the first grant vanilla always gives grade 0 and ignores max_grade; only the second call raises the grade to maxGrade.
            bool wasObtained = selector.isObtained(registration.Kind);
            selector.setObtainFlag(registration.Kind, maxGrade);
            if (!wasObtained && maxGrade > 0)
            {
                selector.setObtainFlag(registration.Kind, maxGrade);
            }
            return true;
        }

        /// <summary>Revokes this custom magic. Returns false when the magic is not registered or the player is not present.</summary>
        public static bool Revoke(string magicId)
        {
            if (!MagicRegistry.TryGet(magicId, out MagicRegistration registration))
            {
                return false;
            }

            MagicSelector selector = ResolveSelector();
            if (selector == null)
            {
                return false;
            }

            // Vanilla uses a negative max_grade to mean "remove"; see MagicSelector.setObtainFlag.
            selector.setObtainFlag(registration.Kind, -1);
            return true;
        }

        private static MagicSelector ResolveSelector()
        {
            PR player = CLAPI.Game.World.CurrentPlayer;
            return player?.Skill?.MagicSel;
        }
    }
}
