using System;
using System.Runtime.CompilerServices;
using nel;
using CradleLoader.Magic.Runtime;

namespace CradleLoader.Magic.Game
{
    /// <summary>
    /// 往每个 <c>MGContainer</c> 的 <c>OHoldFD</c> 里装自定义 holder。<c>OHoldFD</c> 是 private 字典，
    /// 原版没有写入方法，这里用 Krafs.Publicizer 直接写原字典（不另建旁路字典），
    /// 所以 <c>MGContainer.destruct</c> 会逐个调用这些 holder 的 <c>destruct</c>。
    /// </summary>
    internal static class MagicHolderInstaller
    {
        /// <summary>已装过 holder 的容器。用弱表，不让这张表延长容器的生命周期。</summary>
        private static readonly ConditionalWeakTable<MGContainer, object> Installed =
            new ConditionalWeakTable<MGContainer, object>();

        /// <summary>幂等安装。容器构造 Postfix 与首次施法前的兜底都会调它。</summary>
        internal static void Install(MGContainer container)
        {
            if (container == null || !MagicRegistry.IsReady)
            {
                return;
            }

            if (Installed.TryGetValue(container, out _))
            {
                return;
            }

            Installed.Add(container, string.Empty);

            foreach (MagicRegistration registration in MagicRegistry.All)
            {
                try
                {
                    if (!container.OHoldFD.ContainsKey(registration.Kind))
                    {
                        container.OHoldFD[registration.Kind] = new MagicTaskHolder(registration, container);
                    }
                }
                catch (Exception ex)
                {
                    MagicLog.Error(
                        "Failed to install the holder for magic '" + registration.Definition.Id +
                        "' into an MGContainer; casting it in this map would do nothing: " + ex.Message);
                }
            }
        }

        /// <summary>取这个容器里某种自定义魔法的 holder，必要时先补装。</summary>
        internal static MagicTaskHolder Require(MGContainer container, MagicRegistration registration)
        {
            Install(container);
            return container.GetHoldFD(registration.Kind) as MagicTaskHolder;
        }
    }
}
