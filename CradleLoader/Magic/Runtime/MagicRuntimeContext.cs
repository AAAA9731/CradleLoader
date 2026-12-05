using System;
using System.Threading;
using System.Threading.Tasks;
using CradleLoader.Magic.Definitions;

namespace CradleLoader.Magic.Runtime
{
    /// <summary>
    /// 作者可见的运行期入口。没有 <c>MagicItem</c>、<c>MGContainer</c>、holder、<c>phase</c> 或 <c>t</c>；
    /// 施法者、玩家和地图直接给原版对象（与 <c>CLAPI.Game</c> 一致）。每次施法一个实例，与 code-behind 实例一一对应。
    /// </summary>
    public sealed class MagicRuntimeContext
    {
        private readonly MagicRuntimeInstance instance;

        internal MagicRuntimeContext(
            MagicRuntimeInstance instance,
            MagicDefinition definition,
            int instanceId,
            MagicClock clock,
            MagicEntity self,
            m2d.M2Attackable caster,
            MagicWorldServices world,
            MagicApi magic)
        {
            this.instance = instance;
            Definition = definition;
            InstanceId = instanceId;
            Clock = clock;
            Self = self;
            Caster = caster;
            World = world;
            Magic = magic;
        }

        /// <summary>本次施法用的静态定义，含 <c>.cmagic</c> 里的全部参数。</summary>
        public MagicDefinition Definition { get; }

        /// <summary>本次施法的序号，进程内不重复，用于日志对号。</summary>
        public int InstanceId { get; }

        /// <summary>本次施法的时钟，见 <see cref="MagicClock"/>。</summary>
        public MagicClock Clock { get; }

        /// <summary>魔法实体本身。</summary>
        public MagicEntity Self { get; }

        /// <summary>施法者；施法者已离场时为 <c>null</c>。</summary>
        public m2d.M2Attackable Caster { get; }

        /// <summary>当前玩家；不在场时为 <c>null</c>。</summary>
        public nel.PR Player => CLAPI.Game.World.CurrentPlayer;

        /// <summary>当前地图；没有加载地图时为 <c>null</c>。</summary>
        public m2d.Map2d Map => CLAPI.Game.World.CurrentMap;

        /// <summary>世界查询，见 <see cref="MagicWorldServices"/>。</summary>
        public MagicWorldServices World { get; }

        /// <summary>创建魔法对象、播放特效，见 <see cref="MagicApi"/>。</summary>
        public MagicApi Magic { get; }

        /// <summary>等到下一个 Tick。续体在游戏主线程执行。</summary>
        public ValueTask NextTickAsync(CancellationToken cancellationToken = default) =>
            instance.Wait(MagicWaitKind.NextTick, 0f, null, cancellationToken);

        /// <summary>
        /// 等待若干帧，单位与 <see cref="MagicClock.DeltaFrames"/> 一致，时停、慢放时会自然拉长。
        /// <paramref name="frames"/> 不为正时等价于 <see cref="NextTickAsync"/>。
        /// </summary>
        public ValueTask DelayFramesAsync(float frames, CancellationToken cancellationToken = default)
        {
            if (!(frames > 0f))
            {
                return NextTickAsync(cancellationToken);
            }

            return instance.Wait(MagicWaitKind.Frames, Clock.ElapsedFrames + frames, null, cancellationToken);
        }

        /// <summary>
        /// 等到谓词为真。谓词每 Tick 在主线程求值一次，可以直接读游戏状态，但不要做重活或有副作用的操作。
        /// <paramref name="predicate"/> 为 null 时抛 <see cref="ArgumentNullException"/>。
        /// </summary>
        public ValueTask WaitUntilAsync(Func<bool> predicate, CancellationToken cancellationToken = default)
        {
            if (predicate == null)
            {
                throw new ArgumentNullException(nameof(predicate));
            }

            return instance.Wait(MagicWaitKind.Predicate, 0f, predicate, cancellationToken);
        }
    }
}
