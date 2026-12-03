using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace CradleLoader.API
{
    /// <summary>
    /// 所有"活实例"包装器的公共基类（地图、角色、玩家、敌人、物品、存储、商店、音频播放、菜单、事件、任务、插件、技能）。
    /// 同一游戏对象始终对应同一包装器实例。实例失效后，除 <see cref="IsValid"/>、<c>Key</c>、<see cref="ToString"/> 与事件退订外，
    /// 访问任何成员都抛 <see cref="InvalidGameInstanceException"/>；实例失效时挂在它事件上的处理函数全部摘除。
    /// 游戏自己抛出的异常由 CradleLoader 拦下并记进错误日志，成员返回 <c>false</c> 或默认值。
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

        /// <summary>子类回答"底层游戏对象还在不在"。抛异常按已失效处理。</summary>
        private protected abstract bool IsNativeAlive { get; }

        /// <summary>出现在异常消息与 <see cref="ToString"/> 里的一句话。</summary>
        private protected virtual string Describe() => GetType().Name;

        /// <summary>实例事件 add 访问器的公共实现：第一次订阅时才建订阅表。已失效时抛 <see cref="InvalidGameInstanceException"/>。</summary>
        private protected void Subscribe<TData>(ref GameCallbackChannel<TData> channel, EventHandler<TData> handler, string name)
            where TData : GameEventArgs
        {
            ThrowIfInvalid();
            if (handler == null)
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

        /// <summary>公开成员的入口检查：已失效就抛，而不是安静地作用到别的对象上。</summary>
        private protected void ThrowIfInvalid()
        {
            if (!IsValid)
            {
                throw new InvalidGameInstanceException(Describe());
            }
        }

        public override string ToString() => IsValid ? Describe() : $"{Describe()} (invalid)";
    }

    /// <summary>
    /// 包着一个原版对象的实例。子类访问原版只走这里的 <see cref="Native"/>、<see cref="Read"/>、<see cref="Act(Action{TNative}, string)"/>：
    /// 先检查失效（失效抛 <see cref="InvalidGameInstanceException"/>），原版抛出的异常记进错误日志后返回回退值。
    /// </summary>
    /// <typeparam name="TNative">被包装的原版对象类型。</typeparam>
    public abstract class GameInstance<TNative> : GameInstance
        where TNative : class
    {
        /// <summary>原版对象，不检查失效：失效判断、内部的状态观察与回调发布用。公开成员一律经 <see cref="Native"/>。</summary>
        private protected readonly TNative native;

        private protected GameInstance(TNative native)
        {
            this.native = native;
        }

        /// <summary>本程序集内其它类型取原版对象（比如存储要拿物品的原版定义），不检查失效。</summary>
        internal TNative RawNative => native;

        /// <summary>公开成员取原版对象的入口：已失效抛 <see cref="InvalidGameInstanceException"/>。</summary>
        private protected TNative Native
        {
            get
            {
                ThrowIfInvalid();
                return native;
            }
        }

        /// <summary>读原版状态：已失效抛异常；原版抛异常时记进错误日志并返回 <paramref name="fallback"/>。</summary>
        private protected TValue Read<TValue>(Func<TNative, TValue> read, TValue fallback = default, [CallerMemberName] string member = "")
        {
            TNative target = Native;
            try
            {
                return read(target);
            }
            catch (Exception ex)
            {
                GameCall.Fail(ex, GetType().Name + "." + member);
                return fallback;
            }
        }

        /// <summary>改原版状态：已失效抛异常；返回是否执行完毕，原版抛异常时记进错误日志并返回 <c>false</c>。</summary>
        private protected bool Act(Action<TNative> act, [CallerMemberName] string member = "")
        {
            TNative target = Native;
            try
            {
                act(target);
                return true;
            }
            catch (Exception ex)
            {
                GameCall.Fail(ex, GetType().Name + "." + member);
                return false;
            }
        }

        /// <summary>有结果的写操作，规则同 <see cref="Read"/>。</summary>
        private protected TValue Act<TValue>(Func<TNative, TValue> act, TValue fallback = default, [CallerMemberName] string member = "")
            => Read(act, fallback, member);
    }

    /// <summary>访问一个已失效的游戏实例时抛出。</summary>
    public sealed class InvalidGameInstanceException : InvalidOperationException
    {
        internal InvalidGameInstanceException(string what)
            : base($"This game instance is no longer valid: {what}. It was released by a map change, a close, or the object being destroyed.")
        {
        }
    }
}
