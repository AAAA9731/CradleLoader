using System;
using System.Collections.Generic;
using CradleLoader.Pevt.Runtime;
using m2d;
using UnityEngine;

namespace CradleLoader.Event.Game
{
    /// <summary>
    /// 场景实体的游戏侧适配器，全部以字符串键经原版 <c>Map2d.getMoverByName</c> 查找，不向 PEVT 暴露对象引用。
    /// 位移直接调原版 <c>M2Mover</c> 的 <c>moveWithFoot</c>/<c>setTo</c> 等方法，不生成也不解析 MoveScript 文本。
    /// </summary>
    internal sealed class PevtGameEntity : IPevtEntity
    {
        private const string Left = "left";
        private const string Right = "right";

        /// <summary>移动每帧的最小步长，避免 <c>speed</c> 过小时事件永远停在等待上。</summary>
        private const float MinStepPerFrame = 0.01f;

        private readonly PevtGameClock _clock;
        private readonly Dictionary<string, FollowState> _follows =
            new Dictionary<string, FollowState>(StringComparer.OrdinalIgnoreCase);

        /// <param name="clock">
        /// 按帧推进的位移要登记成受管动作票据，<c>@wait_motion</c> 才能等到它们；
        /// 速度式位移不需要时钟，所以这个参数允许为 null，只是那时按像素位移拿不到票据。
        /// </param>
        public PevtGameEntity(PevtGameClock clock = null) => _clock = clock;

        public bool TryResolve(string entityId) => Find(entityId) != null;

        /// <summary>
        /// 原版没有"姿态名表"可查，只能问当前姿态是不是某个名字，所以这里只能确认实体存在。
        /// 不存在的姿态名会被精灵静默忽略，不会破坏状态。
        /// </summary>
        public bool TryResolvePose(string entityId, string poseId) =>
            !string.IsNullOrEmpty(poseId) && Find(entityId) != null;

        public void SetPose(string entityId, string poseId)
        {
            if (!SetPose(Require(entityId), poseId))
                throw Failed($"实体 `{entityId}` 的姿态 `{poseId}` 设置失败。");
        }

        public bool TryResolveDirection(string direction) =>
            string.Equals(direction, Left, StringComparison.Ordinal)
            || string.Equals(direction, Right, StringComparison.Ordinal);

        public void SetFacing(string entityId, string direction)
        {
            XX.AIM aim = string.Equals(direction, Right, StringComparison.Ordinal)
                ? XX.AIM.R
                : XX.AIM.L;

            M2Attackable mover = Require(entityId);

            // 走原版 setAim 而非直接写 is_right，避免图像朝向与逻辑朝向脱节。
            Try("SetFacing", () =>
            {
                mover.setAim(aim, false);
                return true;
            });
        }

        /// <summary>移动目标可以是当前地图的锚点，也可以是另一个实体。</summary>
        public bool TryResolveTarget(string targetId)
        {
            if (string.IsNullOrEmpty(targetId))
                return false;

            Map2d map = CLAPI.Game.World.CurrentMap;
            if (map == null)
                return false;

            return HasAnchor(map, targetId) || FindOnMap(targetId) != null;
        }

        /// <summary>
        /// 走到锚点或另一个实体处。锚点是瞬时定位（原版 <c>setToLabelPt</c> 就是瞬时的），
        /// 追另一个实体则按 <paramref name="speed"/> 每帧逼近，因此目标是活动的也能跟上。
        /// </summary>
        public PevtWait<bool> MoveTo(string entityId, string targetId, float speed)
        {
            M2Attackable mover = Find(entityId);
            if (mover == null)
                return Done(false);

            Map2d map = CLAPI.Game.World.CurrentMap;
            if (map == null)
                return Done(false);

            if (HasAnchor(map, targetId))
                return Done(MoveToAnchor(mover, targetId));

            return Step(entityId, speed, () =>
            {
                M2Attackable target = FindOnMap(targetId);
                if (target == null)
                    return (0f, 0f, false);

                return (target.x - mover.x, target.y - mover.y, true);
            });
        }

        /// <summary>按相对坐标移动。每帧逼近剩余位移，实体中途消失时返回 false。</summary>
        public PevtWait<bool> MoveBy(string entityId, float x, float y, float speed)
        {
            M2Attackable mover = Find(entityId);
            if (mover == null)
                return Done(false);

            float targetX = mover.x + x;
            float targetY = mover.y + y;

            return Step(entityId, speed, () => (targetX - mover.x, targetY - mover.y, true));
        }

        // ---- 按像素与帧的位移（PEVT-E03）----

        /// <summary>
        /// 按像素相对位移。原版实体坐标以"格"为单位（<see cref="Map2d.CLEN"/> 像素一格），而作者在素材上量到的是像素，因此这里按当前地图的 CLEN 换算。
        /// 换算发生在适配层：PEVT 侧永远看不到格子尺寸。
        /// </summary>
        public PevtWait<bool> MoveByPixels(string entityId, float xPixels, float yPixels, int frames)
        {
            float cell = RequireCellSize();
            M2Attackable mover = Find(entityId);
            if (mover == null)
                return Done(false);

            // 目标点在动作开始时就定下来：相对位移的终点不该随实体自己被推来推去而漂移。
            float targetX = mover.x + (xPixels / cell);
            float targetY = mover.y + (yPixels / cell);

            return Track(new PevtGameEntityPixelWait(entityId, frames, _ => new Vector2(targetX, targetY)));
        }

        /// <summary>
        /// 走到"参照目标的位置 + 像素偏移"处。参照目标是锚点时终点固定；是另一个实体时每帧重新取它的位置，
        /// 所以目标自己在动也能跟上，目标中途消失则按契约以 false 结束。
        /// </summary>
        public PevtWait<bool> MoveToOffset(string entityId, string targetId, float xPixels, float yPixels, int frames)
        {
            float cell = RequireCellSize();
            if (Find(entityId) == null)
                return Done(false);

            float offsetX = xPixels / cell;
            float offsetY = yPixels / cell;

            Map2d map = CLAPI.Game.World.CurrentMap;
            if (map == null)
                return Done(false);

            if (HasAnchor(map, targetId))
            {
                // 锚点坐标只能通过"把某个东西放上去"读到，原版没有公开的取点入口；
                // 因此锚点形式先瞬时定位到锚点，再按帧走完偏移这一段。
                M2Attackable mover = Find(entityId);
                if (mover == null || !MoveToAnchor(mover, targetId))
                    return Done(false);

                float anchorTargetX = mover.x + offsetX;
                float anchorTargetY = mover.y + offsetY;
                return Track(new PevtGameEntityPixelWait(entityId, frames, _ => new Vector2(anchorTargetX, anchorTargetY)));
            }

            return Track(new PevtGameEntityPixelWait(entityId, frames, _ =>
            {
                M2Attackable target = FindOnMap(targetId);
                if (target == null)
                    return null;

                return new Vector2(target.x + offsetX, target.y + offsetY);
            }));
        }

        /// <summary>
        /// 当前地图的格子像素尺寸。没有地图就没有换算依据，这一条明确失败而不是猜一个默认值——
        /// 猜出来的位移在别的地图上是错的，而且错得不明显。
        /// </summary>
        private static float RequireCellSize()
        {
            float cell = PevtGameHost.Safe(() => m2d.M2DBase.Instance?.curMap?.CLEN ?? 0f, 0f);
            if (cell <= 0f)
                throw Failed("当前没有加载地图，无法把像素换算成实体坐标。");

            return cell;
        }

        /// <summary>把按帧推进的位移登记成受管动作票据，让 <c>@wait_motion</c> 也能等到它。</summary>
        private PevtWait<bool> Track(PevtWait<bool> wait)
        {
            _clock?.RegisterMotion(() => wait.IsCompleted);
            return wait;
        }

        /// <summary>登记一个由 PEVT 每帧推进的受管跟随；不使用原版 MoveScript。</summary>
        public bool StartFollow(string entityId, string targetId, float distance, float speed)
        {
            if (string.Equals(entityId, targetId, StringComparison.OrdinalIgnoreCase)
                || Find(entityId) == null
                || !TryResolveTarget(targetId)
                || distance < 0f
                || speed <= 0f)
            {
                return false;
            }

            _follows[entityId] = new FollowState(targetId, distance, speed);
            return true;
        }

        public bool StopFollow(string entityId) =>
            !string.IsNullOrEmpty(entityId) && _follows.Remove(entityId);

        /// <summary>动作只接受显式登记的强类型委托。</summary>
        public bool TryResolveAction(string entityId, string actionId) =>
            Find(entityId) != null && CradleLoader.Event.PevtGameEntityActionRegistry.Contains(actionId);

        public PevtWait<bool> RunAction(string entityId, string actionId)
        {
            M2Attackable entity = Require(entityId);
            if (!CradleLoader.Event.PevtGameEntityActionRegistry.TryGet(actionId, out CradleLoader.Event.PevtGameEntityAction action))
                throw Failed($"实体动作 `{actionId}` 未登记。");

            PevtWait<bool> wait = action(entity);
            return wait ?? throw Failed($"实体动作 `{actionId}` 返回了空等待句柄。");
        }

        /// <summary>由游戏侧运行时每帧调用；目标或跟随者消失时自动撤销对应跟随。</summary>
        internal void UpdateFollows()
        {
            if (_follows.Count == 0)
                return;

            List<string> stopped = null;
            foreach (KeyValuePair<string, FollowState> pair in _follows)
            {
                M2Attackable mover = Find(pair.Key);
                M2Attackable target = Find(pair.Value.TargetId);
                if (mover == null || target == null)
                {
                    (stopped ??= new List<string>()).Add(pair.Key);
                    continue;
                }

                float dx = target.x - mover.x;
                float dy = target.y - mover.y;
                float distance = (float)Math.Sqrt((dx * dx) + (dy * dy));
                float remaining = distance - pair.Value.Distance;
                if (remaining <= 0f || distance <= 0f)
                    continue;

                float step = Math.Min(pair.Value.Speed, remaining);
                if (!MoveBy(mover, dx / distance * step, dy / distance * step))
                    (stopped ??= new List<string>()).Add(pair.Key);
            }

            if (stopped == null)
                return;
            foreach (string entityId in stopped)
                _follows.Remove(entityId);
        }

        internal void ClearFollows() => _follows.Clear();

        private sealed class FollowState
        {
            internal FollowState(string targetId, float distance, float speed)
            {
                TargetId = targetId;
                Distance = distance;
                Speed = speed;
            }

            internal string TargetId { get; }
            internal float Distance { get; }
            internal float Speed { get; }
        }

        private static PevtWait<bool> Step(string entityId, float speed, Func<(float dx, float dy, bool alive)> remaining) =>
            new PevtGameApproachWait(entityId, speed, remaining);

        private static PevtWait<bool> Done(bool result) => new PevtGameSettledWait(result);

        private static M2Attackable Find(string entityId)
        {
            if (string.IsNullOrEmpty(entityId))
                return null;

            if (string.Equals(entityId, "player", StringComparison.OrdinalIgnoreCase))
                return CLAPI.Game.World.CurrentPlayer;

            return FindOnMap(entityId);
        }

        /// <summary>
        /// 按名字从当前地图取出角色；不是可受击角色、找不到或没有地图时返回 null。
        /// <c>no_error: true</c>——查不到是正常分支，不该让游戏往日志里写错误。
        /// </summary>
        internal static M2Attackable FindOnMap(string key)
        {
            Map2d map = CLAPI.Game.World.CurrentMap;
            if (map == null || string.IsNullOrEmpty(key))
                return null;

            M2Attackable found = null;
            Try("FindOnMap", () =>
            {
                found = map.getMoverByName(key, true) as M2Attackable;
                return true;
            });
            return found;
        }

        /// <summary>当前地图上有没有这个名字的锚点（标签点）。</summary>
        internal static bool HasAnchor(Map2d map, string anchorKey) =>
            !string.IsNullOrEmpty(anchorKey) && Try("HasAnchor", () => map.getLabelPoint(anchorKey) != null);

        /// <summary>带落脚判定的位移（原版 <c>moveWithFoot</c>），返回原版给出的是否移动成功。</summary>
        internal static bool MoveBy(M2Attackable mover, float dx, float dy) =>
            Try("MoveBy", () => mover.moveWithFoot(dx, dy, null, null, null, false, false));

        /// <summary>瞬时定位到当前地图的具名锚点；锚点不存在时返回 false。</summary>
        internal static bool MoveToAnchor(M2Attackable mover, string anchorKey) => Try("MoveToAnchor", () =>
        {
            if (string.IsNullOrEmpty(anchorKey) || mover.Mp?.getLabelPoint(anchorKey) == null)
                return false;

            mover.setToLabelPt(anchorKey);
            return true;
        });

        /// <summary>走原版 <c>SpSetPose</c> 切换精灵姿态，不生成也不解析 MoveScript 文本。</summary>
        private static bool SetPose(M2Attackable mover, string pose) => Try("SetPose", () =>
        {
            if (string.IsNullOrEmpty(pose))
                return false;

            mover.SpSetPose(pose);
            return true;
        });

        /// <summary>原版调用的统一边界：原版抛异常时记进错误日志并返回 false，不让一次失败的位移、地图操作拖垮整个事件。</summary>
        internal static bool Try(string operation, Func<bool> action)
        {
            try
            {
                return action();
            }
            catch (Exception ex)
            {
                CLAPI.Errors.Report(ex, "CradleLoader.Event.Game." + operation);
                return false;
            }
        }

        private static M2Attackable Require(string entityId)
        {
            M2Attackable mover = Find(entityId);
            if (mover == null)
                throw Failed($"当前地图上没有实体 `{entityId}`。");

            return mover;
        }

        private static PevtRoutineFailureException Failed(string message) =>
            new PevtRoutineFailureException("PEVTR4001", message);
    }

    /// <summary>
    /// PEVT-E03 的按帧位移：把剩余位移平均分到剩下的帧里，每帧走一段，由 PEVT 时钟推进而不依赖地图主循环（事件期间主循环是停着的）。
    /// 每一步都走带落脚判定的位移（原版 <c>moveWithFoot</c>），被挡住时立刻以 false 结束，实体停在已经走到的位置。
    /// </summary>
    internal sealed class PevtGameEntityPixelWait : PevtWait<bool>
    {
        private readonly string _entityId;
        private readonly int _frames;

        /// <summary>每帧回答"终点在哪"；返回 null 表示参照目标已经消失。</summary>
        private readonly Func<M2Attackable, Vector2?> _destination;

        private long _startFrame = -1;

        public PevtGameEntityPixelWait(string entityId, int frames, Func<M2Attackable, Vector2?> destination)
        {
            _entityId = entityId;
            _frames = frames < 0 ? 0 : frames;
            _destination = destination;
        }

        public override string ProgressSource => "实体按帧位移";

        protected override void OnTick(PevtWaitContext context)
        {
            M2Attackable mover = PevtGameEntity.FindOnMap(_entityId);
            if (mover == null)
            {
                CompleteSucceeded(false);
                return;
            }

            if (_startFrame < 0)
                _startFrame = context.Frame;

            Vector2? destination = _destination(mover);
            if (destination == null)
            {
                CompleteSucceeded(false);
                return;
            }

            float dx = destination.Value.x - mover.x;
            float dy = destination.Value.y - mover.y;

            // 与 PevtFrameWait 同一套帧计数：frames 为 0 时第一次推进就到位。
            long remaining = _frames - (context.Frame - _startFrame);
            if (remaining <= 0)
            {
                CompleteSucceeded(Step(mover, dx, dy));
                return;
            }

            float step = 1f / remaining;
            if (!Step(mover, dx * step, dy * step))
                CompleteSucceeded(false);
        }

        private static bool Step(M2Attackable mover, float dx, float dy)
        {
            if (dx == 0f && dy == 0f)
                return true;

            return PevtGameHost.Safe(() => PevtGameEntity.MoveBy(mover, dx, dy), false);
        }
    }

    /// <summary>结果已经确定的位移等待，用于瞬时定位这类不需要跨帧推进的情形。</summary>
    internal sealed class PevtGameSettledWait : PevtWait<bool>
    {
        private readonly bool _result;

        public PevtGameSettledWait(bool result) => _result = result;

        public override string ProgressSource => "实体位移";

        protected override void OnTick(PevtWaitContext context) => CompleteSucceeded(_result);
    }

    /// <summary>
    /// 由 PEVT 每帧推进的逼近移动：每帧按步长走一段剩余位移，进入步长内即算到达。
    /// 实体或目标中途消失时按契约以 false 结束，而不是抛异常——那是脚本可预期的情况。
    /// </summary>
    internal sealed class PevtGameApproachWait : PevtWait<bool>
    {
        private readonly string _entityId;
        private readonly float _step;
        private readonly Func<(float dx, float dy, bool alive)> _remaining;

        public PevtGameApproachWait(string entityId, float speed, Func<(float dx, float dy, bool alive)> remaining)
        {
            _entityId = entityId;
            _step = Math.Max(Math.Abs(speed), 0.01f);
            _remaining = remaining;
        }

        public override string ProgressSource => "实体逼近移动";

        protected override void OnTick(PevtWaitContext context)
        {
            M2Attackable mover = PevtGameEntity.FindOnMap(_entityId);
            if (mover == null)
            {
                CompleteSucceeded(false);
                return;
            }

            (float dx, float dy, bool alive) = _remaining();
            if (!alive)
            {
                CompleteSucceeded(false);
                return;
            }

            float distance = (float)Math.Sqrt((dx * dx) + (dy * dy));
            if (distance <= _step)
            {
                PevtGameEntity.MoveBy(mover, dx, dy);
                CompleteSucceeded(true);
                return;
            }

            PevtGameEntity.MoveBy(mover, dx / distance * _step, dy / distance * _step);
        }
    }
}
