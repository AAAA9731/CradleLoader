using System;

namespace CradleLoader.Content
{
    /// <summary>
    /// Scans plugins for classes marked with a given attribute, instantiates each and hands it to a callback. It only discovers and calls;
    /// the registration protocol is defined by the registrar type the caller specifies (<c>TRegistrar</c>).
    /// </summary>
    internal static class ContentRegistrarScanner
    {
        /// <summary>
        /// Instantiates each type found by <c>CLAPI.Types.InPluginsWith&lt;TAttr&gt;()</c> (non-public constructors allowed), casts it to
        /// <typeparamref name="TRegistrar"/> and passes it with the scanned type to <paramref name="run"/> (for example to set the "current source" used for conflict checks).
        /// A type that fails to instantiate or process does not affect the others; failures are reported through <see cref="CLAPI.Errors"/> by default.
        /// </summary>
        /// <returns>Number of types processed successfully.</returns>
        public static int ScanAndRun<TAttr, TRegistrar>(Action<TRegistrar, Type> run, Action<Exception, Type> onError = null)
            where TAttr : Attribute
            where TRegistrar : class
        {
            if (run == null)
            {
                throw new ArgumentNullException(nameof(run));
            }

            int count = 0;
            foreach ((Type type, TAttr _) in CLAPI.Types.InPluginsWith<TAttr>())
            {
                if (type.IsAbstract || type.IsInterface || !typeof(TRegistrar).IsAssignableFrom(type))
                {
                    continue;
                }

                try
                {
                    var registrar = (TRegistrar)Activator.CreateInstance(type, true);
                    run(registrar, type);
                    count++;
                }
                catch (Exception e)
                {
                    if (onError != null)
                    {
                        onError(e, type);
                    }
                    else
                    {
                        CLAPI.Errors.Report(e, $"Auto-registering {type.FullName}");
                    }
                }
            }

            return count;
        }
    }
}
