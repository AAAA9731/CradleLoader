using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace CradleLoader.Addons.Runtime
{
    public enum ItemUseResult
    {
        Rejected,
        Succeeded,
        Failed,
    }

    public interface IItemUseContext
    {
        string ItemId { get; }

        int Grade { get; }
    }

    public interface IPluginContext
    {
        string ItemId { get; }

        string PluginId { get; }
    }

    public interface ISkillContext
    {
        string ItemId { get; }

        string SkillId { get; }
    }

    /// <summary>行为的生命周期句柄。会话结束时只释放 Track 过的资源，Behavior 本身即使实现了 IDisposable 也不会被 Dispose。</summary>
    public interface IBehaviorLifetime : IDisposable
    {
        bool IsDisposed { get; }

        T Track<T>(T resource) where T : IDisposable;
    }

    public interface IItemBehavior
    {
        ValueTask<ItemUseResult> UseAsync(
            IItemUseContext context,
            CancellationToken cancellationToken);
    }

    /// <summary>手雷爆炸的那一刻。</summary>
    public interface IGrenadeExplosion
    {
        string ItemId { get; }

        /// <summary>品质，0–4。</summary>
        int Grade { get; }

        /// <summary>爆炸中心 X，地图坐标。</summary>
        float X { get; }

        /// <summary>爆炸中心 Y，地图坐标。</summary>
        float Y { get; }

        /// <summary>爆炸半径，地图坐标（格）。</summary>
        float Radius { get; }
    }

    /// <summary>手雷的玩法代码：每颗手雷爆炸时调用一次 OnExplode。</summary>
    public interface IGrenadeBehavior
    {
        void OnExplode(IGrenadeExplosion explosion);
    }

    /// <summary>玩家吃下或喝下一份食物。</summary>
    public interface IFoodEaten
    {
        string ItemId { get; }

        /// <summary>这一份有多少进了胃（0 到 1；胃快满时只吃进一部分）。</summary>
        float Amount { get; }

        bool Drink { get; }
    }

    /// <summary>食物的玩法代码：玩家吃下或喝下时调用一次 OnEat。</summary>
    public interface IFoodBehavior
    {
        void OnEat(IFoodEaten food);
    }

    /// <summary>游戏内插件（Enhancer）的玩法代码。每次新游戏或读档后重新创建实例并调用 Activate；上一个实例的 lifetime 先被释放。</summary>
    public interface IPluginBehavior
    {
        void Activate(IPluginContext context, IBehaviorLifetime lifetime);
    }

    /// <summary>技能的玩法代码。每次新游戏或读档后重新创建实例并调用 Enable；上一个实例的 lifetime 先被释放。</summary>
    public interface ISkillBehavior
    {
        void Enable(ISkillContext context, IBehaviorLifetime lifetime);
    }

    /// <summary>能按键触发的技能：技能开着时，玩家按下定义里的触发键（或代码调 <c>CLAddonsAPI.TriggerSkill</c>）就调 <see cref="Trigger"/>。</summary>
    public interface ISkillTriggerBehavior : ISkillBehavior
    {
        void Trigger(ISkillContext context);
    }

    public sealed class BehaviorLifetime : IBehaviorLifetime
    {
        private readonly object gate = new object();
        private readonly List<IDisposable> resources = new List<IDisposable>();

        public bool IsDisposed { get; private set; }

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
                    // 一个清理器失败不能阻止其余订阅和贡献释放。
                }
            }
        }
    }
}
