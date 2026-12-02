using System;
using System.Collections.Generic;

namespace CradleLoader.API
{
    /// <summary>
    /// 所有"活实例"包装器的公共基类（地图、角色、玩家、敌人、物品、存储、音频播放、菜单、事件、任务）。
    /// 同一游戏对象始终对应同一包装器实例；失效后只读成员返回零值/空值，写操作抛
    /// <see cref="InvalidGameInstanceException"/>；实例失效时挂在它事件上的处理函数全部摘除。
    /// </summary>
    public abstract class GameInstance
    {
        static long nextId;

        bool invalidated;

        /// <summary>这个实例上已经建出来的订阅表，失效时统一清空；没人订阅过时为 null。</summary>
        List<IGameCallbackChannel> channels;

        private protected GameInstance()
        {
            InstanceId = System.Threading.Interlocked.Increment(ref nextId);
        }

        /// <summary>进程内唯一的实例编号。</summary>
        internal long InstanceId { get; }

        /// <summary>
        /// 这个包装器是否仍指向一个活着的游戏对象。纯查询，没有副作用：失效由游戏里实际发生的生命周期
        /// （关图、切图、读档等补丁）显式触发，这里读到原生对象已经没了也只回答 <c>false</c>，不摘订阅。
        /// </summary>
        public bool IsValid
        {
            get
            {
                if (invalidated)
                {
                    return false;
                }

                try
                {
                    return IsNativeAlive;
                }
                catch (Exception)
                {
                    return false;
                }
            }
        }

        /// <summary>子类回答"底层游戏对象还在不在"。不要在这里抛异常，基类会兜底当成已失效。</summary>
        private protected abstract bool IsNativeAlive { get; }

        /// <summary>诊断用的一句话，出现在异常消息里。</summary>
        private protected abstract string Describe();

        /// <summary>
        /// 实例事件 add 访问器的公共实现：第一次订阅时才建订阅表。实例已失效时直接忽略——失效的实例不会再发生任何事件。
        /// </summary>
        private protected void Subscribe<TData>(ref GameCallbackChannel<TData> channel, EventHandler<TData> handler, string name)
            where TData : GameCallbackData
        {
            if (handler == null || !IsValid)
            {
                return;
            }

            if (channel == null)
            {
                channel = new GameCallbackChannel<TData>(name);
                (channels ??= new List<IGameCallbackChannel>(2)).Add(channel);
            }

            channel.Add(handler);
        }

        /// <summary>
        /// 让这个包装器失效，并摘掉挂在它事件上的全部处理函数。可重复调用。
        /// 失效立即生效（之后不再接受订阅），摘订阅则排进回调队列：失效之前已经发生、还在队列里的事件
        /// （比如关图时发出的 <c>Closed</c>）仍然派发给原来的订阅者，之后才清空。
        /// </summary>
        internal void Invalidate()
        {
            if (invalidated)
            {
                return;
            }

            invalidated = true;
            Infra.CallbackRuntime.Enqueue(ClearChannels);
        }

        void ClearChannels()
        {
            if (channels != null)
            {
                foreach (IGameCallbackChannel channel in channels)
                {
                    channel.Clear();
                }

                channels = null;
            }
        }

        /// <summary>写操作的统一入口检查：失效就抛，而不是安静地作用到别的对象上。</summary>
        private protected void EnsureUsable()
        {
            if (!IsValid)
            {
                throw new InvalidGameInstanceException(Describe());
            }
        }

        public override string ToString() => IsValid ? Describe() : $"{Describe()} (invalid)";
    }

    /// <summary>对一个已失效的游戏实例执行写操作时抛出；只读成员失效时只返回零值/空值，不抛异常。</summary>
    public sealed class InvalidGameInstanceException : InvalidOperationException
    {
        internal InvalidGameInstanceException(string what)
            : base($"This game instance is no longer valid: {what}. It was released by a map change, a close, or the object being destroyed.")
        {
        }
    }
}
