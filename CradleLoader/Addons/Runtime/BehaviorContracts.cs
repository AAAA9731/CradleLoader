using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace CradleLoader.Addons.Runtime
{
    /// <summary>Result of using an item.</summary>
    public enum ItemUseResult
    {
        /// <summary>The use is not accepted: the item has no usable Behavior, or the Behavior declined it.</summary>
        Rejected,
        /// <summary>The use succeeded.</summary>
        Succeeded,
        /// <summary>The use failed: the callback threw (already recorded in the error log), or the callback returned this itself.</summary>
        Failed,
    }

    /// <summary>Context of an item use: the argument <see cref="IItemBehavior"/> receives.</summary>
    public interface IItemUseContext
    {
        /// <summary>Id of the item being used.</summary>
        string ItemId { get; }

        /// <summary>The item's grade when used, 0 to 4.</summary>
        int Grade { get; }
    }

    /// <summary>Context of a plugin callback.</summary>
    public interface IPluginContext
    {
        /// <summary>Id of the owning item.</summary>
        string ItemId { get; }

        /// <summary>The plugin's id.</summary>
        string PluginId { get; }
    }

    /// <summary>Context of a skill callback.</summary>
    public interface ISkillContext
    {
        /// <summary>Id of the owning item.</summary>
        string ItemId { get; }

        /// <summary>The skill's id.</summary>
        string SkillId { get; }
    }

    /// <summary>Lifetime handle of a behavior. When the session ends only resources passed to Track are released; the Behavior itself is not disposed even if it implements IDisposable.</summary>
    public interface IBehaviorLifetime : IDisposable
    {
        /// <summary>Whether it has been released.</summary>
        bool IsDisposed { get; }

        /// <summary>Registers a resource (must implement <see cref="IDisposable"/>) to release with the lifetime, and returns it.</summary>
        T Track<T>(T resource) where T : IDisposable;
    }

    /// <summary>Gameplay code of a regular item; a type implementing it can serve as the item's callback (see <c>OnUse</c> in <c>.citem</c>).</summary>
    public interface IItemBehavior
    {
        /// <summary>Called when the item is used.</summary>
        ValueTask<ItemUseResult> UseAsync(
            IItemUseContext context,
            CancellationToken cancellationToken);
    }

    /// <summary>The moment a grenade explodes.</summary>
    public interface IGrenadeExplosion
    {
        /// <summary>The grenade's item id.</summary>
        string ItemId { get; }

        /// <summary>Grade, 0–4.</summary>
        int Grade { get; }

        /// <summary>Explosion center X, in map coordinates.</summary>
        float X { get; }

        /// <summary>Explosion center Y, in map coordinates.</summary>
        float Y { get; }

        /// <summary>Explosion radius, in map coordinates (tiles).</summary>
        float Radius { get; }
    }

    /// <summary>Gameplay code of a grenade: OnExplode is called once each time a grenade explodes.</summary>
    public interface IGrenadeBehavior
    {
        /// <summary>Called once each time a grenade explodes.</summary>
        void OnExplode(IGrenadeExplosion explosion);
    }

    /// <summary>The player eats or drinks one serving of food.</summary>
    public interface IFoodEaten
    {
        /// <summary>The food's item id.</summary>
        string ItemId { get; }

        /// <summary>How much of this serving reached the stomach (0 to 1; only part is eaten when the stomach is nearly full).</summary>
        float Amount { get; }

        /// <summary>Whether it is a drink (drunk rather than eaten).</summary>
        bool Drink { get; }
    }

    /// <summary>Gameplay code of a food: OnEat is called once when the player eats or drinks it.</summary>
    public interface IFoodBehavior
    {
        /// <summary>Called once when eaten or drunk.</summary>
        void OnEat(IFoodEaten food);
    }

    /// <summary>Gameplay code of an in-game plugin (Enhancer). After each new game or load a new instance is created and Activate is called; the previous instance's lifetime is released first.</summary>
    public interface IPluginBehavior
    {
        /// <summary>Called when the plugin takes effect: when equipped, and after a load or new game while it is still equipped.</summary>
        void Activate(IPluginContext context, IBehaviorLifetime lifetime);
    }

    /// <summary>Gameplay code of a skill. After each new game or load a new instance is created and Enable is called; the previous instance's lifetime is released first.</summary>
    public interface ISkillBehavior
    {
        /// <summary>Called while the skill is on: when learned and on, and after a load or new game while it is still on.</summary>
        void Enable(ISkillContext context, IBehaviorLifetime lifetime);
    }

    /// <summary>A skill triggered by a key: while the skill is on, pressing the trigger key from its definition (or calling <c>CLAddonsAPI.TriggerSkill</c> from code) calls <see cref="Trigger"/>.</summary>
    public interface ISkillTriggerBehavior : ISkillBehavior
    {
        /// <summary>Called when the skill is on and its trigger key is pressed, or when <c>CLAddonsAPI.TriggerSkill</c> is called.</summary>
        void Trigger(ISkillContext context);
    }

    public sealed class BehaviorLifetime : IBehaviorLifetime
    {
        private readonly object gate = new object();
        private readonly List<IDisposable> resources = new List<IDisposable>();

        /// <summary>Whether it has been released.</summary>
        public bool IsDisposed { get; private set; }

        /// <summary>Registers a resource to release with the lifetime, and returns it.</summary>
        public T Track<T>(T resource) where T : IDisposable
        {
            if (resource == null)
            {
                throw new ArgumentNullException(nameof(resource));
            }

            lock (gate)
            {
                if (IsDisposed)
                {
                    resource.Dispose();
                    throw new ObjectDisposedException(nameof(BehaviorLifetime));
                }

                resources.Add(resource);
                return resource;
            }
        }

        /// <summary>Releases all registered resources, in reverse registration order.</summary>
        public void Dispose()
        {
            IDisposable[] snapshot;
            lock (gate)
            {
                if (IsDisposed)
                {
                    return;
                }

                IsDisposed = true;
                snapshot = resources.ToArray();
                resources.Clear();
            }

            for (int index = snapshot.Length - 1; index >= 0; index--)
            {
                try
                {
                    snapshot[index].Dispose();
                }
                catch
                {
                    // One failing cleanup must not stop the remaining subscriptions and contributions from being released.
                }
            }
        }
    }
}
