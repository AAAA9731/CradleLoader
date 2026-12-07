using System;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace CradleLoader.DevConsole
{
    /// <summary>
    /// In-game mod development console, from <see cref="CLAPI.DevConsole"/>. Once the player turns on "Mod console" in settings, the hotkey (<c>`</c> by default) opens it
    /// to test content with commands: give items, toggle plugins and skills, read/write any static member, etc.; <c>help</c> lists all commands.
    /// <para>
    /// Adding commands from a mod: mark a static method with <see cref="CLCommandAttribute"/>, with arguments converted from the command line by type; or call <see cref="Register"/>.
    /// </para>
    /// </summary>
    public sealed class DevConsoleAPI
    {
        internal DevConsoleAPI() { }

        /// <summary>The console is enabled in settings.</summary>
        public bool IsEnabled => ConsoleRuntime.IsEnabled;

        /// <summary>The console window is open.</summary>
        public bool IsOpen => ConsoleView.IsOpen;

        /// <summary>Writes a line to the console (recorded even when the console is closed, visible on open).</summary>
        public void Print(string text) => ConsoleLog.Add(text, ConsoleLineKind.Normal);

        /// <summary>Writes a warning line (yellow) to the console.</summary>
        public void Warn(string text) => ConsoleLog.Add(text, ConsoleLineKind.Warning);

        /// <summary>Writes an error line (red) to the console.</summary>
        public void Error(string text) => ConsoleLog.Add(text, ConsoleLineKind.Error);

        /// <summary>Runs a command line (several can be separated by <c>;</c>), same as typing it in the console; returns true when all succeed. Works even when the console is not enabled.</summary>
        public bool Execute(string line) => CommandRegistry.Execute(line, echo: false);

        /// <summary>
        /// Registers a command from code. <paramref name="handler"/> gets the arguments after the command name (already split by spaces and quotes); a non-null return value is printed.
        /// A command registered later overrides one with the same name registered earlier.
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public void Register(string name, string description, Func<string[], object> handler, string usage = null)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                throw new ArgumentException("A command needs a name.", nameof(name));
            }

            if (handler == null)
            {
                throw new ArgumentNullException(nameof(handler));
            }

            // NoInlining keeps Register's own stack frame so GetCallingAssembly returns the calling mod.
            Assembly caller = Assembly.GetCallingAssembly();
            string source = Loader.ModulesAPI.ModNameOf(caller) ?? caller.GetName().Name;
            CommandRegistry.Add(new ConsoleCommand(name.Trim(), description ?? string.Empty, usage ?? string.Empty, source, args => handler(args)) { FromCode = true });
        }
    }

    /// <summary>
    /// Put on a static method to make it a console command (mod assemblies are scanned when commands are first used).
    /// Arguments are converted from the command line: <c>string</c>, integers, floats, <c>bool</c> (true/false, on/off, yes/no, 1/0), enums (name, case-insensitive),
    /// <c>nel.NelItem</c> (item key, Addons id or name); parameters with default values can be omitted; a final <c>params</c> array takes all the rest (each converted by element type).
    /// A non-null return value is printed; thrown exceptions show in red.
    /// </summary>
    /// <example>
    /// <code>
    /// [CLCommand("mymod.spawn", Description = "Spawn N slimes next to the player.")]
    /// static string Spawn(int count = 1) { ... return $"spawned {count}"; }
    /// </code>
    /// </example>
    [AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
    public sealed class CLCommandAttribute : Attribute
    {
        /// <summary>Registers the method as a console command named <paramref name="name"/>.</summary>
        public CLCommandAttribute(string name) => Name = name;

        /// <summary>Command name, case-insensitive when typed. Mod commands should carry a mod name prefix, e.g. <c>mymod.spawn</c>.</summary>
        public string Name { get; }

        /// <summary>One-line description shown in <c>help</c>.</summary>
        public string Description { get; set; }

        /// <summary>Argument syntax; generated from the method parameters when empty, e.g. <c>&lt;item&gt; [count=1]</c>.</summary>
        public string Usage { get; set; }
    }
}
