using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace CradleLoader.Addons.Runtime
{
    /// <summary>物品使用的结果。</summary>
    public enum ItemUseResult
    {
        /// <summary>不接受这次使用：物品没有可用的 Behavior，或 Behavior 主动拒绝。</summary>
        Rejected,
        /// <summary>使用成功。</summary>
        Succeeded,
        /// <summary>使用失败：回调抛了异常（已记入错误日志），或回调自己返回了它。</summary>
        Failed,
    }

    /// <summary>物品使用的上下文，即 <see cref="IItemBehavior"/> 拿到的参数。</summary>
    public interface IItemUseContext
    {
        /// <summary>使用的物品 id。</summary>
        string ItemId { get; }

        /// <summary>使用时物品的品质，0 到 4。</summary>
        int Grade { get; }
    }

    /// <summary>插件回调的上下文。</summary>
    public interface IPluginContext
    {
        /// <summary>所属物品的 id。</summary>
        string ItemId { get; }

        /// <summary>插件的 id。</summary>
        string PluginId { get; }
    }

    /// <summary>技能回调的上下文。</summary>
    public interface ISkillContext
    {
        /// <summary>所属物品的 id。</summary>
        string ItemId { get; }

        /// <summary>技能的 id。</summary>
        string SkillId { get; }
    }

    /// <summary>行为的生命周期句柄。会话结束时只释放 Track 过的资源，Behavior 本身即使实现了 IDisposable 也不会被 Dispose。</summary>
    public interface IBehaviorLifetime : IDisposable
    {
        /// <summary>是否已经释放。</summary>
        bool IsDisposed { get; }

        /// <summary>登记一个要随生命周期释放的资源（须实现 <see cref="IDisposable"/>），并返回它。</summary>
        T Track<T>(T resource) where T : IDisposable;
    }

    /// <summary>普通物品的玩法代码，实现它的类型可以作为物品的回调（见 <c>.citem</c> 的 <c>OnUse</c>）。</summary>
    public interface IItemBehavior
    {
        /// <summary>使用物品时调用。</summary>
        ValueTask<ItemUseResult> UseAsync(
            IItemUseContext context,
            CancellationToken cancellationToken);
    }

    /// <summary>手雷爆炸的那一刻。</summary>
    public interface IGrenadeExplosion
    {
        /// <summary>手雷的物品 id。</summary>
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
        /// <summary>每颗手雷爆炸时调用一次。</summary>
        void OnExplode(IGrenadeExplosion explosion);
    }

    /// <summary>玩家吃下或喝下一份食物。</summary>
    public interface IFoodEaten
    {
        /// <summary>食物的物品 id。</summary>
        string ItemId { get; }

        /// <summary>这一份有多少进了胃（0 到 1；胃快满时只吃进一部分）。</summary>
        float Amount { get; }

        /// <summary>是否是饮料（喝下去而不是吃下去）。</summary>
        bool Drink { get; }
    }

    /// <summary>食物的玩法代码：玩家吃下或喝下时调用一次 OnEat。</summary>
    public interface IFoodBehavior
    {
        /// <summary>吃下或喝下时调用一次。</summary>
        void OnEat(IFoodEaten food);
    }

    /// <summary>游戏内插件（Enhancer）的玩法代码。每次新游戏或读档后重新创建实例并调用 Activate；上一个实例的 lifetime 先被释放。</summary>
    public interface IPluginBehavior
    {
        /// <summary>插件生效时调用：装上时，以及读档、新游戏后插件仍装着时。</summary>
        void Activate(IPluginContext context, IBehaviorLifetime lifetime);
    }

    /// <summary>技能的玩法代码。每次新游戏或读档后重新创建实例并调用 Enable；上一个实例的 lifetime 先被释放。</summary>
    public interface ISkillBehavior
    {
        /// <summary>技能开着时调用：学会且开着时，以及读档、新游戏后仍开着时。</summary>
        void Enable(ISkillContext context, IBehaviorLifetime lifetime);
    }

    /// <summary>能按键触发的技能：技能开着时，玩家按下定义里的触发键（或代码调 <c>CLAddonsAPI.TriggerSkill</c>）就调 <see cref="Trigger"/>。</summary>
    public interface ISkillTriggerBehavior : ISkillBehavior
    {
        /// <summary>技能开着、触发键按下时调用，或 <c>CLAddonsAPI.TriggerSkill</c> 调用时调用。</summary>
        void Trigger(ISkillContext context);
    }

    public sealed class BehaviorLifetime : IBehaviorLifetime
    {
        private readonly object gate = new object();
        private readonly List<IDisposable> resources = new List<IDisposable>();

        /// <summary>是否已经释放。</summary>
        public bool IsDisposed { get; private set; }

        /// <summary>登记一个要随生命周期释放的资源，并返回它。</summary>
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

        /// <summary>释放全部登记过的资源，按登记的反序释放。</summary>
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
