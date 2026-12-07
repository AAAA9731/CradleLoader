using System;
using System.Reflection;
using CradleLoader.Addons.Authoring;
using CradleLoader.Addons.Runtime;

namespace CradleLoader.Addons.Definitions
{
    /// <summary>只追加前后行为；普通 Overlay 没有阻止或替换原版行为的能力。</summary>
    public interface IItemOverlayBehavior
    {
        /// <summary>物品使用前调用，在原行为之前。</summary>
        void BeforeUse(ItemOverlayContext context, IBehaviorLifetime lifetime);

        /// <summary>物品使用后调用，在原行为之后；<see cref="ItemOverlayContext.Result"/> 是这次使用的结果。</summary>
        void AfterUse(ItemOverlayContext context, IBehaviorLifetime lifetime);
    }

    /// <summary>覆盖行为的上下文，即 <see cref="IItemOverlayBehavior"/> 拿到的参数。</summary>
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

        /// <summary>被使用的物品 id。</summary>
        public string ItemId { get; }

        /// <summary>使用时的品质，0 到 4。</summary>
        public int Grade { get; }

        /// <summary>物品的来源，见 <see cref="ContentOrigin"/>。</summary>
        public ContentOrigin Origin { get; }

        /// <summary>使用结果。</summary>
        public ItemUseResult Result { get; }

        /// <summary>原版返回码；自定义物品恒为 0。</summary>
        public int NativeResult { get; }
    }

    /// <summary>物品覆盖行为的定义，构造后只读。</summary>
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

        /// <summary>覆盖的 id。</summary>
        public string Id { get; }

        /// <summary>被覆盖的物品 id，可以是原版物品或 Addons 物品。</summary>
        public string TargetItemId { get; }

        /// <summary>执行顺序，小的先执行；同值时按 Id 排序。</summary>
        public int Priority { get; }

        /// <summary>覆盖行为的类型，实现 <see cref="IItemOverlayBehavior"/>。</summary>
        public Type BehaviorType { get; }

        /// <summary>定义所在的程序集，即模组的 dll。</summary>
        public Assembly ProviderAssembly { get; }
    }

    /// <summary>覆盖行为的构建器。</summary>
    public sealed class ItemOverlayBuilder
    {
        private readonly string id;
        private string targetItemId;
        private int priority;
        private Type behaviorType;
        private Assembly providerAssembly;

        /// <summary>覆盖的 id。</summary>
        public ItemOverlayBuilder(string id) => this.id = id;

        /// <summary>设置定义所在的程序集（模组的 dll）。</summary>
        public ItemOverlayBuilder SetProviderAssembly(Assembly assembly)
        {
            providerAssembly = assembly;
            return this;
        }

        /// <summary>设置被覆盖的物品 id。</summary>
        public ItemOverlayBuilder SetTarget(string itemId)
        {
            targetItemId = itemId;
            return this;
        }

        /// <summary>设置执行顺序，小的先执行，默认 0。</summary>
        public ItemOverlayBuilder SetPriority(int value)
        {
            priority = value;
            return this;
        }

        /// <summary>设置覆盖行为的类型，要实现 <see cref="IItemOverlayBehavior"/>。</summary>
        public ItemOverlayBuilder SetBehavior<TBehavior>() where TBehavior : IItemOverlayBehavior =>
            SetBehavior(typeof(TBehavior));

        /// <summary>设置覆盖行为的类型，必须实现 <see cref="IItemOverlayBehavior"/>，Build 时检查。</summary>
        public ItemOverlayBuilder SetBehavior(Type type)
        {
            behaviorType = type;
            return this;
        }

        /// <summary>校验并生成覆盖定义。</summary>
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
