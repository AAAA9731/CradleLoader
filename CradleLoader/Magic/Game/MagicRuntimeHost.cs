using System;
using System.Collections.Generic;
using System.Threading;
using nel;
using CradleLoader.Magic.Runtime;

namespace CradleLoader.Magic.Game
{
    /// <summary>
    /// 施法实例的总表：把原版 <c>MagicItem</c> 映射到中间层实例，并驱动它们的 Tick。
    /// <c>MagicItem</c> 是池对象，会被后续施法复用，<c>MGContainer.clear</c> 还会把 <c>id</c> 归零。
    /// 因此身份要同时比对引用和 <c>id</c>（见 <see cref="MagicRuntimeInstance.OwnsItem"/>），只比引用会把复用的对象当成旧实例。
    /// </summary>
    internal static class MagicRuntimeHost
    {
        private static readonly Dictionary<MagicItem, MagicRuntimeInstance> Active =
            new Dictionary<MagicItem, MagicRuntimeInstance>();

        private static readonly MagicCancellationPump Pump = new MagicCancellationPump();

        private static int nextInstanceId;
        private static int mainThreadId;

        /// <summary>记下游戏主线程。作者续体只允许在这个线程上恢复。</summary>
        internal static void Initialize()
        {
            mainThreadId = Thread.CurrentThread.ManagedThreadId;
        }

        /// <summary>
        /// holder 每 Tick 的入口。首次见到某个正式态的 <c>MagicItem</c> 时创建中间层实例并调用一次作者回调，
        /// 之后只推进它。返回 false 时原版实体立即结束。
        /// </summary>
        internal static bool Run(MagicRegistration registration, MagicItem item, float fcnt)
        {
            if (item == null)
            {
                return false;
            }

            MagicRuntimeInstance instance = Resolve(registration, item);
            if (instance == null)
            {
                return false;
            }

            bool alive;
            try
            {
                alive = instance.Tick(fcnt);
            }
            catch (Exception ex)
            {
                CLAPI.Errors.Report(
                    ex,
                    "ticking magic " + registration.Definition.Id);
                alive = false;
            }

            if (alive)
            {
                return true;
            }

            Active.Remove(item);
            instance.Release();
            return false;
        }

        /// <summary>
        /// 原版 <c>MagicItem.kill</c> 之后调用：请求取消，把实例交给取消泵。之后只由泵推进，holder 停止 Tick；
        /// 作者 Task 的 <c>finally</c> 由泵推完。重复调用无效果。
        /// </summary>
        internal static void OnKilled(MagicItem item)
        {
            if (item == null || !Active.TryGetValue(item, out MagicRuntimeInstance instance))
            {
                return;
            }

            Active.Remove(item);
            instance.RequestCancel("the vanilla MagicItem was killed");
            Pump.Adopt(instance);
        }

        /// <summary>容器销毁（换图）时，取消它名下的全部实例，交给取消泵。</summary>
        internal static void DropContainer(MGContainer container)
        {
            if (container == null)
            {
                return;
            }

            List<MagicItem> doomed = null;
            foreach (KeyValuePair<MagicItem, MagicRuntimeInstance> entry in Active)
            {
                if (ReferenceEquals(entry.Key.MGC, container))
                {
                    (doomed ?? (doomed = new List<MagicItem>())).Add(entry.Key);
                }
            }

            if (doomed == null)
            {
                return;
            }

            foreach (MagicItem item in doomed)
            {
                MagicRuntimeInstance instance = Active[item];
                Active.Remove(item);
                instance.RequestCancel("the owning MGContainer was destroyed");
                Pump.Adopt(instance);
            }
        }

        /// <summary>每帧由 Plugin 调用，只驱动取消泵。存活实例由原版的魔法循环驱动。</summary>
        internal static void Update()
        {
            // 泵里的实例已脱离原版魔法循环，拿不到 fcnt，固定按 1 帧推进。
            Pump.Update(1f);
        }

        private static MagicRuntimeInstance Resolve(MagicRegistration registration, MagicItem item)
        {
            if (Active.TryGetValue(item, out MagicRuntimeInstance existing))
            {
                if (existing.OwnsItem(item))
                {
                    return existing;
                }

                // 池对象已被新一代施法复用，但上一代没有经过 kill。上一代交给泵收尾。
                Active.Remove(item);
                existing.RequestCancel("the pooled MagicItem was reused by a newer cast");
                Pump.Adopt(existing);
            }

            MagicRuntimeInstance created;
            try
            {
                created = new MagicRuntimeInstance(
                    registration.Definition,
                    item,
                    ++nextInstanceId,
                    mainThreadId);
                created.Start();
            }
            catch (Exception ex)
            {
                CLAPI.Errors.Report(
                    ex,
                    "starting magic " + registration.Definition.Id);
                return null;
            }

            Active.Add(item, created);
            return created;
        }
    }
}
