using System;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace CradleLoader.Events
{
    /// <summary>
    /// Entry point for registering event commands, from <see cref="CLAPI.Events"/>. When a script has <c>MYMOD_CMD a b c</c>, the handler receives <c>{ "a", "b", "c" }</c>.
    /// Commands work in map events (events handled by the game's <c>NelM2DEventListener</c>).
    /// Static methods marked with <see cref="CLEventCommandAttribute"/> are equivalent to registering here in code.
    /// </summary>
    public sealed class EventAPI
    {
        internal EventAPI() { }

        /// <summary>
        /// Registers an event command in code and returns whether it succeeded. Names are case-insensitive and stored in upper case. A name that matches a vanilla or built-in command (<c>TX_LOAD</c>, <c>PIC_LOAD</c>)
        /// or is already registered returns false and logs an error. Throws <see cref="ArgumentException"/> if the name is empty, starts with a digit, or contains characters other than A-Z, 0-9 and underscore.
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public bool RegisterCommand(string name, Func<string[], EventCommandResult> handler)
        {
            if (!EventCommandRegistry.TryNormalize(name, out string key))
            {
                throw new ArgumentException("Event command names use only A-Z, 0-9 and '_', and cannot be empty.", nameof(name));
            }

            if (handler == null)
            {
                throw new ArgumentNullException(nameof(handler));
            }

            // NoInlining lets GetCallingAssembly return the calling mod.
            Assembly caller = Assembly.GetCallingAssembly();
            string source = Loader.ModulesAPI.ModNameOf(caller) ?? caller.GetName().Name;
            return EventCommandRegistry.Add(key, handler, source, source);
        }
    }
}
