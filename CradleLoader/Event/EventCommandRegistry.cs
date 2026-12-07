using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;

namespace CradleLoader.Events
{
    /// <summary>A registered event command.</summary>
    internal sealed class EventCommand
    {
        internal EventCommand(string name, string source, Func<string[], EventCommandResult> handler)
        {
            Name = name;
            Source = source;
            Handler = handler;
        }

        internal string Name { get; }

        /// <summary>Registrant: the mod name, or the assembly name if unavailable.</summary>
        internal string Source { get; }

        internal Func<string[], EventCommandResult> Handler { get; }
    }

    /// <summary>
    /// Mod event command table. Both code registration and <see cref="CLEventCommandAttribute"/> scanning write here; scripts look commands up by name at run time.
    /// </summary>
    internal static class EventCommandRegistry
    {
        private const string Tag = "[CradleLoader.Events]";

        private static readonly Regex NamePattern = new Regex("^[A-Z_][A-Z0-9_]*$", RegexOptions.CultureInvariant);

        private static readonly Dictionary<string, EventCommand> Commands = new Dictionary<string, EventCommand>(StringComparer.Ordinal);

        /// <summary>Trims whitespace and converts to upper case; returns false if the result does not match ^[A-Z_][A-Z0-9_]*$.</summary>
        internal static bool TryNormalize(string name, out string key)
        {
            key = null;
            if (string.IsNullOrWhiteSpace(name))
            {
                return false;
            }

            string upper = name.Trim().ToUpperInvariant();
            if (!NamePattern.IsMatch(upper))
            {
                return false;
            }

            key = upper;
            return true;
        }

        /// <summary>Looks up by the name written in the script (case-insensitive).</summary>
        internal static bool TryGet(string cmd, out EventCommand command)
        {
            command = null;
            if (Commands.Count == 0 || string.IsNullOrEmpty(cmd))
            {
                return false;
            }

            return Commands.TryGetValue(cmd.ToUpperInvariant(), out command);
        }

        /// <summary>Registers a command; key must already be normalized by TryNormalize. Duplicate or reserved names log an error and return false; <paramref name="who"/> appears in the log.</summary>
        internal static bool Add(string key, Func<string[], EventCommandResult> handler, string source, string who)
        {
            if (EventCommandNames.IsReserved(key))
            {
                Errors.ErrorLog.ReportContent(source, $"{Tag} {who} cannot register '{key}': it is a vanilla or built-in event command.");
                return false;
            }

            if (Commands.TryGetValue(key, out EventCommand existing))
            {
                Errors.ErrorLog.ReportContent(source, $"{Tag} {who} cannot register '{key}': it is already registered by {existing.Source}.");
                return false;
            }

            Commands[key] = new EventCommand(key, source, handler);
            return true;
        }

        /// <summary>Scans all plugin assemblies for static methods marked with <see cref="CLEventCommandAttribute"/>.</summary>
        internal static void ScanAll()
        {
            foreach (Assembly assembly in CLAPI.Modules.PluginAssemblies)
            {
                string source = Loader.ModulesAPI.ModNameOf(assembly) ?? assembly.GetName().Name;
                foreach (Type type in CLAPI.Types.Of(assembly))
                {
                    MethodInfo[] methods;
                    try
                    {
                        methods = type.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                    }
                    catch (Exception ex)
                    {
                        Plugin.Logger.LogWarning($"{Tag} Could not read methods of {type.FullName}: {ex.Message}");
                        continue;
                    }

                    foreach (MethodInfo method in methods)
                    {
                        CLEventCommandAttribute attribute = method.GetCustomAttribute<CLEventCommandAttribute>();
                        if (attribute != null)
                        {
                            RegisterAttributed(method, attribute, source);
                        }
                    }
                }
            }
        }

        private static void RegisterAttributed(MethodInfo method, CLEventCommandAttribute attribute, string source)
        {
            string who = "[CLEventCommand] " + method.DeclaringType?.FullName + "." + method.Name;
            if (!method.IsPublic || !method.IsStatic)
            {
                Errors.ErrorLog.ReportContent(source, $"{Tag} {who} is rejected: the method must be public static.");
                return;
            }

            ParameterInfo[] parameters = method.GetParameters();
            if (method.ReturnType != typeof(EventCommandResult) || method.ContainsGenericParameters
                || parameters.Length != 1 || parameters[0].ParameterType != typeof(string[]))
            {
                Errors.ErrorLog.ReportContent(source, $"{Tag} {who} is rejected: the signature must be 'public static EventCommandResult {method.Name}(string[] args)'.");
                return;
            }

            if (!TryNormalize(attribute.Name, out string key))
            {
                Errors.ErrorLog.ReportContent(source, $"{Tag} {who} is rejected: invalid command name '{attribute.Name}'.");
                return;
            }

            Func<string[], EventCommandResult> handler;
            try
            {
                handler = (Func<string[], EventCommandResult>)Delegate.CreateDelegate(typeof(Func<string[], EventCommandResult>), method);
            }
            catch (Exception ex)
            {
                CLAPI.Errors.Report(ex, $"binding event command {method.DeclaringType?.FullName}.{method.Name} from {source}");
                return;
            }

            Add(key, handler, source, who);
        }

        /// <summary>
        /// Runs a command. If the handler throws, the exception is reported through <see cref="CLAPI.Errors"/> and the result is treated as <see cref="EventCommandResult.Error"/>;
        /// a return value outside the enum is also treated as Error. <paramref name="where"/> is the failing event and line (result of <see cref="EventLine.Where"/>, may be null), appended to error messages.
        /// </summary>
        internal static EventCommandResult Dispatch(EventCommand command, string[] args, string where)
        {
            EventCommandResult result;
            try
            {
                result = command.Handler(args);
            }
            catch (Exception ex)
            {
                CLAPI.Errors.Report(ex, "event command " + command.Name + " from " + command.Source + EventLine.At(where));
                result = EventCommandResult.Error;
            }

            if (!Enum.IsDefined(typeof(EventCommandResult), result))
            {
                Errors.ErrorLog.ReportContent(command.Source, $"{Tag} '{command.Name}' from {command.Source} returned an unknown result ({(int)result}){EventLine.At(where)}.");
                return EventCommandResult.Error;
            }

            if (result == EventCommandResult.Error)
            {
                Plugin.Logger.LogError($"{Tag} '{command.Name}' with args [{string.Join(", ", args)}] failed (from {command.Source}){EventLine.At(where)}.");
            }

            return result;
        }
    }
}
