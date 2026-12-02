using System;
using evt;

namespace CradleLoader.API
{
    /// <summary>
    /// 一次游戏事件（剧情演出）。事件系统是<b>栈</b>式的，实例代表某 key 的事件在栈上的这一次存在，
    /// 从排进栈起就有效（<see cref="GameInstance.IsValid"/> 问的是"还在栈上吗"，排队中也算数）。
    /// 但控制操作（读写内容、跳过设置、<see cref="Stop"/> 等）只作用于<b>正在运行</b>的那一次：
    /// 排队中读取返回默认值，写入抛 <see cref="InvalidOperationException"/>；只有 <see cref="Stop"/> 例外，它会把排队中的事件移出队列。
    /// </summary>
    public sealed class GameEvent : GameInstance
    {
        // ── 事件（处理函数的 sender 是这个实例）────────────────────────────────

        internal GameCallbackChannel<EventClosedCallbackData> closedChannel;

        /// <summary>这一次执行的 Closed 是否已经发出过；没开始就被丢掉的实例靠它避免重复补发。</summary>
        internal bool closedSent;

        /// <summary>该事件实例成功关闭后触发。</summary>
        public event EventHandler<EventClosedCallbackData> Closed
        {
            add => Subscribe(ref closedChannel, value, "GameEvent.Closed");
            remove => closedChannel?.Remove(value);
        }

        // 键是事件名字符串，按值比较。
        static readonly InstanceTable<string, GameEvent> Table = new(StringComparer.Ordinal);

        readonly string key;

        GameEvent(string key)
        {
            this.key = key;
        }

        internal static GameEvent Wrap(string eventKey)
        {
            if (string.IsNullOrEmpty(eventKey))
            {
                return null;
            }

            // 排队中被整队丢弃、还没等到清扫补发 Closed 的旧实例：同 key 再次 Wrap 会被表静默替换，先给它补发。
            GameEvent stale = Table.Peek(eventKey);
            if (stale != null && !stale.closedSent && !stale.IsValid)
            {
                GameEventRuntime.CloseUnstarted(stale);
            }

            return Table.Get(eventKey, static k => new GameEvent(k));
        }

        internal static GameEvent Peek(string eventKey)
            => string.IsNullOrEmpty(eventKey) ? null : Table.Peek(eventKey);

        /// <summary>
        /// 低频清理：先给"没开始就被丢掉"的实例补发 <c>Closed</c>（<c>completed</c> 为假）并作废，再把失效条目清出表。
        /// 排队中被 <c>evEnd(_all)</c> 整队清掉的事件就是这种情况，它从没有过 Opened/Closed 的机会。
        /// </summary>
        internal static void SweepEvents()
        {
            Table.EachStale(static ev =>
            {
                if (!ev.closedSent)
                {
                    GameEventRuntime.CloseUnstarted(ev);
                }
            });

            Table.Sweep();
        }

        /// <summary>这一次执行结束：让包装器失效并移出表，同一个事件下次再跑换新包装器。</summary>
        internal static void Invalidate(string eventKey)
        {
            if (!string.IsNullOrEmpty(eventKey))
            {
                Table.Invalidate(eventKey);
            }
        }

        internal static void InvalidateAllEvents() => Table.InvalidateAll();

        /// <summary>排队中（还在栈上等）与正在运行都算有效；离开栈（结束，或整队被丢弃）才失效。异常由基类 <see cref="GameInstance.IsValid"/> 接住。</summary>
        private protected override bool IsNativeAlive
        {
            get
            {
                if (string.IsNullOrEmpty(key))
                {
                    return false;
                }

                return EV.isActive(key, false) || EV.getStacked(key) != null;
            }
        }

        /// <summary>这一次执行是否正在运行（有效，且处于当前栈顶）。控制操作只在它为真时可用。</summary>
        internal bool IsRunning => IsValid && EV.isActive(key, true);

        private protected override string Describe() => $"GameEvent({key})";

        /// <summary>获取该事件的键名。</summary>
        public string Key => key;

        /// <summary>
        /// 停止该事件实例；<paramref name="immediate"/> 为真时连同下方整个事件栈一起收掉，否则只结束当前层。
        /// 事件还在排队（没开始）时调用，则把它移出队列（此时 <paramref name="immediate"/> 不起作用），
        /// 并发出 <c>Closed</c>（<c>completed</c> 为假）后作废该实例。
        /// </summary>
        public void Stop(bool immediate = false)
        {
            EnsureUsable();

            if (!IsRunning)
            {
                Act("Stop", () =>
                {
                    EV.unstackReader(key);
                    GameEventRuntime.CloseUnstarted(this);
                });
                return;
            }

            Act("Stop", () => EV.evEnd(immediate));
        }

        /// <summary>获取该事件中的指定文本内容；没有这一项时返回 <c>null</c>。</summary>
        public string GetContent(string contentKey)
        {
            if (string.IsNullOrEmpty(contentKey))
            {
                return null;
            }

            // 直接读内容表，而不是 EV.getEventContent——它只返回"查到没有"，值本身拿不到。
            return Read(
                () => EV.Oevt_content != null && EV.Oevt_content.TryGetValue(contentKey, out string value) ? value : null,
                null);
        }

        /// <summary>设置该事件中的指定文本内容。</summary>
        public void SetContent(string contentKey, string value)
        {
            EnsureRunning();

            if (!string.IsNullOrEmpty(contentKey))
            {
                Act("SetContent", () => EV.setEventContent(contentKey, value));
            }
        }

        /// <summary>判断该事件的消息框当前是否可见。</summary>
        public bool IsMessageVisible => Read(static () => EV.msg_active, false);

        /// <summary>判断该事件消息是否正在等待玩家继续。</summary>
        public bool IsMessageWaiting() => Read(static () => EV.msg_active && EV.canProgress(), false);

        /// <summary>判断该事件当前是否允许继续推进。</summary>
        public bool CanProgress() => Read(static () => EV.canProgress(), false);

        /// <summary>
        /// 获取或设置该事件的跳过模式。0 表示不跳过，其余取值对应游戏自己的跳过档位
        /// （见 <c>EV.SKIP_ESC</c>/<c>EV.SKIP_X</c>）。
        /// </summary>
        public int SkipMode
        {
            get => Read(static () => EV.skipping, 0);
            set
            {
                EnsureRunning();
                Act("SkipMode", () => EV.skipping = value);
            }
        }

        /// <summary>获取或设置该事件是否禁止跳过。</summary>
        public bool IsSkipDenied
        {
            get => Read(static () => EV.deny_skip, false);
            set
            {
                EnsureRunning();
                Act("IsSkipDenied", () => EV.deny_skip = value);
            }
        }

        // ── 内部工具 ──────────────────
        // 事件状态挂在静态的 EV 上而非某个实例对象，故这两个包装不取 native 引用，
        // 只负责"未运行就给回退值"与"异常就上报"。

        /// <summary>只读访问的统一包装：事件未在运行（已失效或仍在排队）或读取抛异常时给回退值，不把异常丢给调用方。</summary>
        TValue Read<TValue>(Func<TValue> read, TValue fallback)
        {
            if (!IsRunning)
            {
                return fallback;
            }

            try
            {
                return read();
            }
            catch (Exception)
            {
                return fallback;
            }
        }

        /// <summary>控制操作的入口检查：先过 <see cref="GameInstance.EnsureUsable"/>（已失效抛基类异常），再要求事件真的在运行。</summary>
        void EnsureRunning()
        {
            EnsureUsable();

            if (!IsRunning)
            {
                throw new InvalidOperationException($"The event has not started yet: {key}");
            }
        }

        /// <summary>写操作的统一包装：调用方已完成入口检查（见 <see cref="EnsureRunning"/>）。</summary>
        static void Act(string what, Action action)
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                CLAPI.Errors.Report(ex, $"GameEvent.{what}");
            }
        }
    }
}
