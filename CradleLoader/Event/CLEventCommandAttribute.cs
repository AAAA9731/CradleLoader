using System;

namespace CradleLoader.Events
{
    /// <summary>
    /// Put on a mod method to register it as an event command. The method must be <c>public static EventCommandResult Name(string[] args)</c>;
    /// methods with the wrong signature are logged as errors and skipped. Mod assemblies are scanned when CradleLoader starts.
    /// </summary>
    /// <example>
    /// <code>
    /// [CLEventCommand("MYMOD_GIVE_GOLD")]
    /// public static EventCommandResult GiveGold(string[] args)
    /// {
    ///     return EventCommandResult.Done;
    /// }
    /// </code>
    /// </example>
    [AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
    public sealed class CLEventCommandAttribute : Attribute
    {
        /// <summary>Registers the method as an event command named <paramref name="name"/>; see <see cref="Name"/> for naming rules.</summary>
        public CLEventCommandAttribute(string name) => Name = name;

        /// <summary>Command name. Case-insensitive, stored in upper case; only letters, digits and underscores, must not start with a digit, and must not match a vanilla or built-in command.</summary>
        public string Name { get; }
    }
}
