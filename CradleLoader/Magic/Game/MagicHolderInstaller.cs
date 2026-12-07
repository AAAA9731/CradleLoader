using System;
using System.Runtime.CompilerServices;
using nel;
using CradleLoader.Magic.Runtime;

namespace CradleLoader.Magic.Game
{
    /// <summary>
    /// Installs custom holders into each <c>MGContainer</c>'s <c>OHoldFD</c>. <c>OHoldFD</c> is a private dictionary
    /// with no vanilla write method, so Krafs.Publicizer is used to write the original dictionary directly (no side dictionary),
    /// and <c>MGContainer.destruct</c> therefore calls <c>destruct</c> on each of these holders.
    /// </summary>
    internal static class MagicHolderInstaller
    {
        /// <summary>Containers that already have holders. A weak table, so it does not extend container lifetimes.</summary>
        private static readonly ConditionalWeakTable<MGContainer, object> Installed =
            new ConditionalWeakTable<MGContainer, object>();

        /// <summary>Idempotent install. Called by the container constructor Postfix and by the fallback before the first cast.</summary>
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
                    CLAPI.Errors.Report(ex, "installing the holder for magic '" + registration.Definition.Id + "' into an MGContainer");
                }
            }
        }

        /// <summary>Gets this container's holder for a custom magic kind, installing it first if needed.</summary>
        internal static MagicTaskHolder Require(MGContainer container, MagicRegistration registration)
        {
            Install(container);
            return container.GetHoldFD(registration.Kind) as MagicTaskHolder;
        }
    }
}
