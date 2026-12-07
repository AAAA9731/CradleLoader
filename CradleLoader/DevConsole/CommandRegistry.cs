using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;

namespace CradleLoader.DevConsole
{
    /// <summary>One command: name, description, argument syntax, and how to run it with the arguments.</summary>
    internal sealed class ConsoleCommand
    {
        internal ConsoleCommand(string name, string description, string usage, string source, Func<string[], object> invoke)
        {
            Name = name;
            Description = description;
            Usage = usage;
            Source = source;
            Invoke = invoke;
        }

        internal string Name { get; }

        internal string Description { get; }

        internal string Usage { get; }

        /// <summary>Who registered it: CradleLoader or the mod name.</summary>
        internal string Source { get; }

        internal Func<string[], object> Invoke { get; }

        /// <summary>What to complete for which argument (counted from 0); null when none.</summary>
        internal Func<int, IEnumerable<string>> Completions { get; set; }

        /// <summary>Registered from code (<c>DevConsoleAPI.Register</c>): a scanned [CLCommand] with the same name does not override it.</summary>
        internal bool FromCode { get; set; }
    }

    /// <summary>Errors such as bad arguments that only need one sentence to the player: no stack trace is printed.</summary>
    internal sealed class ConsoleUsageException : Exception
    {
        internal ConsoleUsageException(string message) : base(message) { }
    }

    /// <summary>
    /// Command table and execution: on use, scans not-yet-scanned mod assemblies for <see cref="CLCommandAttribute"/> (CradleLoader's built-in commands are registered the same way);
    /// commands added later with <see cref="Add"/> override ones with the same name.
    /// </summary>
    internal static class CommandRegistry
    {
        private static readonly Dictionary<string, ConsoleCommand> commands = new Dictionary<string, ConsoleCommand>(StringComparer.OrdinalIgnoreCase);
        private static readonly HashSet<Assembly> scannedAssemblies = new HashSet<Assembly>();

        internal static IEnumerable<ConsoleCommand> All
        {
            get
            {
                EnsureScanned();
                return commands.Values.OrderBy(c => c.Name, StringComparer.OrdinalIgnoreCase).ToArray();
            }
        }

        internal static void Add(ConsoleCommand command)
        {
            EnsureScanned();
            commands[command.Name] = command;
        }

        internal static ConsoleCommand Find(string name)
        {
            EnsureScanned();
            return name != null && commands.TryGetValue(name, out ConsoleCommand command) ? command : null;
        }

        /// <summary>Runs one line (several <c>;</c>-separated commands run in order; later ones still run when an earlier one fails). Returns true when all succeed.</summary>
        internal static bool Execute(string line, bool echo)
        {
            return Execute(line, echo, deferred: null);
        }

        /// <summary>
        /// Same as above. Coroutines returned by commands: added to <paramref name="deferred"/> when it is not null, for the caller to run (scripts wait on it); otherwise started on the host by <see cref="ConsoleRuntime"/>.
        /// </summary>
        internal static bool Execute(string line, bool echo, List<IEnumerator> deferred)
        {
            if (echo)
            {
                ConsoleLog.Add("> " + line, ConsoleLineKind.Input);
            }

            bool ok = true;
            foreach (string statement in CommandLine.SplitStatements(line ?? string.Empty))
            {
                ok &= ExecuteOne(statement, deferred);
            }

            return ok;
        }

        private static bool ExecuteOne(string statement, List<IEnumerator> deferred)
        {
            List<string> tokens;
            try
            {
                tokens = CommandLine.Tokenize(statement);
            }
            catch (ConsoleUsageException ex)
            {
                ConsoleLog.Add(ex.Message, ConsoleLineKind.Error);
                return false;
            }

            if (tokens.Count == 0)
            {
                return true;
            }

            ConsoleCommand command = Find(tokens[0]);
            if (command == null)
            {
                ConsoleLog.Add("Unknown command '" + tokens[0] + "'. Type help for the list.", ConsoleLineKind.Error);
                return false;
            }

            try
            {
                object result = command.Invoke(tokens.Skip(1).ToArray());
                if (result is IEnumerator routine)
                {
                    if (deferred != null)
                    {
                        deferred.Add(routine);
                    }
                    else
                    {
                        ConsoleRuntime.Run(routine, command.Name);
                    }
                }
                else if (result != null)
                {
                    ConsoleLog.Add(result as string ?? ConsoleValues.Format(result), ConsoleLineKind.Normal);
                }

                return true;
            }
            catch (Exception raw)
            {
                Exception ex = raw is TargetInvocationException { InnerException: not null } wrapped ? wrapped.InnerException : raw;
                if (ex is ConsoleUsageException)
                {
                    ConsoleLog.Add(ex.Message, ConsoleLineKind.Error);
                    if (command.Usage.Length > 0)
                    {
                        ConsoleLog.Add("Usage: " + command.Name + " " + command.Usage, ConsoleLineKind.Dim);
                    }
                }
                else
                {
                    ConsoleLog.Add(ex.GetType().Name + ": " + ex.Message, ConsoleLineKind.Error);
                    ConsoleLog.Add(ex.StackTrace ?? string.Empty, ConsoleLineKind.Dim);
                }

                return false;
            }
        }

        /// <summary>Scans plugin assemblies not yet scanned (mods loaded later are scanned on next use).</summary>
        private static void EnsureScanned()
        {
            foreach (Assembly assembly in CLAPI.Modules.PluginAssemblies)
            {
                if (!scannedAssemblies.Add(assembly))
                {
                    continue;
                }

                foreach (Type type in CLAPI.Types.Of(assembly))
                {
                    MethodInfo[] methods;
                    try
                    {
                        methods = type.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                    }
                    catch
                    {
                        continue;
                    }

                    foreach (MethodInfo method in methods)
                    {
                        CLCommandAttribute attribute;
                        try
                        {
                            attribute = method.GetCustomAttribute<CLCommandAttribute>();
                        }
                        catch
                        {
                            continue;
                        }

                        if (attribute == null || string.IsNullOrWhiteSpace(attribute.Name))
                        {
                            continue;
                        }

                        if (method.ContainsGenericParameters)
                        {
                            Plugin.Logger.LogWarning("[CradleLoader.DevConsole] " + type.FullName + "." + method.Name + " is generic and can't be a command.");
                            continue;
                        }

                        string source = Loader.ModulesAPI.ModNameOf(type.Assembly) ?? type.Assembly.GetName().Name;
                        string usage = attribute.Usage ?? UsageOf(method);
                        var command = new ConsoleCommand(attribute.Name.Trim(), attribute.Description ?? string.Empty, usage, source, args => Bind(method, args));
                        command.Completions = CompletionsFor(method);
                        if (commands.TryGetValue(command.Name, out ConsoleCommand existing))
                        {
                            if (existing.FromCode)
                            {
                                Plugin.Logger.LogWarning("[CradleLoader.DevConsole] [CLCommand] '" + command.Name + "' from " + source + " is ignored: " + existing.Source + " registered a command with that name in code.");
                                continue;
                            }

                            if (existing.Source != source)
                            {
                                Plugin.Logger.LogWarning("[CradleLoader.DevConsole] Command '" + command.Name + "' from " + source + " replaces the one from " + existing.Source + ".");
                            }
                        }

                        commands[command.Name] = command;
                    }
                }
            }
        }

        /// <summary>Converts command-line arguments one by one by method parameter; a trailing params takes all the rest, and omitted optional parameters use their defaults.</summary>
        private static object Bind(MethodInfo method, string[] args)
        {
            ParameterInfo[] parameters = method.GetParameters();
            var values = new object[parameters.Length];
            int used = 0;
            for (int i = 0; i < parameters.Length; i++)
            {
                ParameterInfo parameter = parameters[i];
                bool rest = i == parameters.Length - 1 && parameter.ParameterType.IsArray && parameter.IsDefined(typeof(ParamArrayAttribute), false);
                if (rest)
                {
                    Type element = parameter.ParameterType.GetElementType();
                    var array = Array.CreateInstance(element, Math.Max(0, args.Length - used));
                    for (int j = 0; used < args.Length; j++, used++)
                    {
                        array.SetValue(ConsoleValues.Convert(args[used], element, parameter.Name), j);
                    }

                    values[i] = array;
                    continue;
                }

                if (used < args.Length)
                {
                    values[i] = ConsoleValues.Convert(args[used++], parameter.ParameterType, parameter.Name);
                }
                else if (parameter.IsOptional)
                {
                    values[i] = parameter.DefaultValue is DBNull || parameter.DefaultValue == Missing.Value
                        ? ConsoleValues.DefaultOf(parameter.ParameterType)
                        : EnumDefault(parameter.ParameterType, parameter.DefaultValue);
                }
                else
                {
                    throw new ConsoleUsageException("Missing <" + parameter.Name + ">.");
                }
            }

            if (used < args.Length)
            {
                throw new ConsoleUsageException("Too many arguments.");
            }

            return method.Invoke(null, values);
        }

        /// <summary>Mono may report an enum default value as its underlying integer; converts it back to the enum.</summary>
        private static object EnumDefault(Type type, object value)
        {
            Type enumType = Nullable.GetUnderlyingType(type) ?? type;
            if (!enumType.IsEnum || value == null || enumType.IsInstanceOfType(value))
            {
                return value;
            }

            return Enum.ToObject(enumType, value);
        }

        private static string UsageOf(MethodInfo method)
        {
            var text = new StringBuilder();
            foreach (ParameterInfo parameter in method.GetParameters())
            {
                if (text.Length > 0)
                {
                    text.Append(' ');
                }

                if (parameter.IsDefined(typeof(ParamArrayAttribute), false))
                {
                    text.Append('[').Append(parameter.Name).Append("...]");
                }
                else if (parameter.IsOptional)
                {
                    object value = parameter.DefaultValue;
                    text.Append('[').Append(parameter.Name);
                    if (value != null && !(value is DBNull) && value != Missing.Value)
                    {
                        text.Append('=').Append(value is bool b ? (b ? "true" : "false") : Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture));
                    }

                    text.Append(']');
                }
                else
                {
                    text.Append('<').Append(parameter.Name).Append('>');
                }
            }

            return text.ToString();
        }

        /// <summary>Completion by parameter type: items give keys and Addons ids, enums and bool give their values; other types use <see cref="CLCommandCompletionAttribute"/> (ignored for enum, bool and item parameters).</summary>
        private static Func<int, IEnumerable<string>> CompletionsFor(MethodInfo method)
        {
            ParameterInfo[] parameters = method.GetParameters();
            return index =>
            {
                if (index < 0 || index >= parameters.Length)
                {
                    return null;
                }

                Type type = parameters[index].ParameterType;
                type = Nullable.GetUnderlyingType(type) ?? type;
                if (type == typeof(nel.NelItem))
                {
                    return GameTargets.ItemNames();
                }

                if (type.IsEnum)
                {
                    return Enum.GetNames(type);
                }

                if (type == typeof(bool))
                {
                    return new[] { "true", "false" };
                }

                return method.GetCustomAttributes<CLCommandCompletionAttribute>()
                    .Where(a => a.Index == index)
                    .SelectMany(a => GameTargets.Completions(a.Kind))
                    .ToArray();
            };
        }
    }

    /// <summary>For built-in commands: argument <c>Index</c> (counted from 0) completes <c>Kind</c>; see <see cref="GameTargets.Completions"/>.</summary>
    [AttributeUsage(AttributeTargets.Method, AllowMultiple = true)]
    internal sealed class CLCommandCompletionAttribute : Attribute
    {
        internal CLCommandCompletionAttribute(int index, string kind)
        {
            Index = index;
            Kind = kind;
        }

        internal int Index { get; }

        internal string Kind { get; }
    }

    /// <summary>Command-line splitting. <see cref="SplitStatements"/> splits on <c>;</c> (not inside quotes); <see cref="Tokenize"/> splits on whitespace, a double-quoted part counts as one token, and <c>\"</c> and <c>\\</c> inside quotes are escapes.</summary>
    internal static class CommandLine
    {
        internal static IEnumerable<string> SplitStatements(string line)
        {
            var current = new StringBuilder();
            bool quoted = false;
            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i];
                if (c == '\\' && quoted && i + 1 < line.Length)
                {
                    current.Append(c).Append(line[++i]);
                    continue;
                }

                if (c == '"')
                {
                    quoted = !quoted;
                }

                if (c == ';' && !quoted)
                {
                    yield return current.ToString();
                    current.Clear();
                    continue;
                }

                current.Append(c);
            }

            yield return current.ToString();
        }

        internal static List<string> Tokenize(string statement)
        {
            var tokens = new List<string>();
            var current = new StringBuilder();
            bool quoted = false;
            bool hasToken = false;
            for (int i = 0; i < statement.Length; i++)
            {
                char c = statement[i];
                if (quoted)
                {
                    if (c == '\\' && i + 1 < statement.Length && (statement[i + 1] == '"' || statement[i + 1] == '\\'))
                    {
                        current.Append(statement[++i]);
                    }
                    else if (c == '"')
                    {
                        quoted = false;
                    }
                    else
                    {
                        current.Append(c);
                    }

                    continue;
                }

                if (c == '"')
                {
                    quoted = true;
                    hasToken = true;
                }
                else if (char.IsWhiteSpace(c))
                {
                    if (hasToken)
                    {
                        tokens.Add(current.ToString());
                        current.Clear();
                        hasToken = false;
                    }
                }
                else
                {
                    current.Append(c);
                    hasToken = true;
                }
            }

            if (quoted)
            {
                throw new ConsoleUsageException("Missing closing quote.");
            }

            if (hasToken)
            {
                tokens.Add(current.ToString());
            }

            return tokens;
        }
    }
}
