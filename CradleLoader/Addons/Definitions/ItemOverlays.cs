using System;
using System.Reflection;
using CradleLoader.Addons.Authoring;
using CradleLoader.Addons.Runtime;

namespace CradleLoader.Addons.Definitions
{
    /// <summary>Only adds behavior before and after; a plain Overlay cannot block or replace the vanilla behavior.</summary>
    public interface IItemOverlayBehavior
    {
        /// <summary>Called before the item is used, before the original behavior.</summary>
        void BeforeUse(ItemOverlayContext context, IBehaviorLifetime lifetime);

        /// <summary>Called after the item is used, after the original behavior; <see cref="ItemOverlayContext.Result"/> is the result of this use.</summary>
        void AfterUse(ItemOverlayContext context, IBehaviorLifetime lifetime);
    }

    /// <summary>Context of an overlay behavior: the argument <see cref="IItemOverlayBehavior"/> receives.</summary>
    public sealed class ItemOverlayContext : IItemUseContext
    {
        internal ItemOverlayContext(
            string itemId,
            int grade,
            ContentOrigin origin,
            ItemUseResult result,
            int nativeResult)
        {
            ItemId = itemId;
            Grade = grade;
            Origin = origin;
            Result = result;
            NativeResult = nativeResult;
        }

        /// <summary>Id of the item being used.</summary>
        public string ItemId { get; }

        /// <summary>Grade when used, 0 to 4.</summary>
        public int Grade { get; }

        /// <summary>Where the item comes from; see <see cref="ContentOrigin"/>.</summary>
        public ContentOrigin Origin { get; }

        /// <summary>Result of the use.</summary>
        public ItemUseResult Result { get; }

        /// <summary>The game's return code; always 0 for custom items.</summary>
        public int NativeResult { get; }
    }

    /// <summary>Definition of an item overlay behavior, read-only after construction.</summary>
    public sealed class ItemOverlay
    {
        internal ItemOverlay(
            string id,
            string targetItemId,
            int priority,
            Type behaviorType,
            Assembly providerAssembly)
        {
            Id = id;
            TargetItemId = targetItemId;
            Priority = priority;
            BehaviorType = behaviorType;
            ProviderAssembly = providerAssembly;
        }

        /// <summary>The overlay's id.</summary>
        public string Id { get; }

        /// <summary>Id of the item being overlaid, either a vanilla item or an Addons item.</summary>
        public string TargetItemId { get; }

        /// <summary>Execution order; lower runs first, ties are sorted by Id.</summary>
        public int Priority { get; }

        /// <summary>Type of the overlay behavior, implementing <see cref="IItemOverlayBehavior"/>.</summary>
        public Type BehaviorType { get; }

        /// <summary>The assembly that defines it, i.e. the mod's dll.</summary>
        public Assembly ProviderAssembly { get; }
    }

    /// <summary>Builder for overlay behaviors.</summary>
    public sealed class ItemOverlayBuilder
    {
        private readonly string id;
        private string targetItemId;
        private int priority;
        private Type behaviorType;
        private Assembly providerAssembly;

        /// <summary>The overlay's id.</summary>
        public ItemOverlayBuilder(string id) => this.id = id;

        /// <summary>Sets the assembly that defines it (the mod's dll).</summary>
        public ItemOverlayBuilder SetProviderAssembly(Assembly assembly)
        {
            providerAssembly = assembly;
            return this;
        }

        /// <summary>Sets the id of the item being overlaid.</summary>
        public ItemOverlayBuilder SetTarget(string itemId)
        {
            targetItemId = itemId;
            return this;
        }

        /// <summary>Sets the execution order; lower runs first. Defaults to 0.</summary>
        public ItemOverlayBuilder SetPriority(int value)
        {
            priority = value;
            return this;
        }

        /// <summary>Sets the type of the overlay behavior, which must implement <see cref="IItemOverlayBehavior"/>.</summary>
        public ItemOverlayBuilder SetBehavior<TBehavior>() where TBehavior : IItemOverlayBehavior =>
            SetBehavior(typeof(TBehavior));

        /// <summary>Sets the type of the overlay behavior, which must implement <see cref="IItemOverlayBehavior"/>; checked at Build.</summary>
        public ItemOverlayBuilder SetBehavior(Type type)
        {
            behaviorType = type;
            return this;
        }

        /// <summary>Validates and creates the overlay definition.</summary>
        public ItemOverlay Build()
        {
            if (!AddonIdentifier.IsValidId(id))
            {
                throw new AddonDefinitionException("'" + id + "' is not a valid Overlay id.");
            }

            if (!AddonIdentifier.IsValidId(targetItemId))
            {
                throw new AddonDefinitionException("Overlay '" + id + "' has an invalid target item id.");
            }

            if (providerAssembly == null)
            {
                throw new AddonDefinitionException("Overlay '" + id + "' has no provider assembly.");
            }

            if (behaviorType == null || !typeof(IItemOverlayBehavior).IsAssignableFrom(behaviorType))
            {
                throw new AddonDefinitionException(
                    "Overlay behavior for '" + id + "' must implement " +
                    typeof(IItemOverlayBehavior).FullName + ".");
            }

            return new ItemOverlay(id, targetItemId, priority, behaviorType, providerAssembly);
        }
    }
}
