using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;

namespace CradleLoader.Events
{
    /// <summary>一条已登记的事件命令。</summary>
    internal sealed class EventCommand
    {
        internal EventCommand(string name, string source, Func<string[], EventCommandResult> handler)
        {
            Name = name;
            Source = source;
            Handler = handler;
        }

        internal string Name { get; }

        /// <summary>登记者：模组名，取不到时为程序集名。</summary>
        internal string Source { get; }

        internal Func<string[], EventCommandResult> Handler { get; }
    }

    /// <summary>
    /// 模组事件命令表。代码登记和 <see cref="CLEventCommandAttribute"/> 扫描都写这里，脚本执行时按名字查表。
    /// </summary>
    internal static class EventCommandRegistry
    {
        private const string Tag = "[CradleLoader.Events]";

        private static readonly Regex NamePattern = new Regex("^[A-Z_][A-Z0-9_]*$", RegexOptions.CultureInvariant);

        private static readonly Dictionary<string, EventCommand> Commands = new Dictionary<string, EventCommand>(StringComparer.Ordinal);

        /// <summary>去掉首尾空白并转大写；不符合 ^[A-Z_][A-Z0-9_]*$ 时返回 false。</summary>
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

        /// <summary>按脚本里写的名字查表（不分大小写）。</summary>
        internal static bool TryGet(string cmd, out EventCommand command)
        {
            command = null;
            if (Commands.Count == 0 || string.IsNullOrEmpty(cmd))
            {
                return false;
            }

            return Commands.TryGetValue(cmd.ToUpperInvariant(), out command);
        }

        /// <summary>登记一条命令，key 须已由 TryNormalize 规范化。同名或保留名记错误日志并返回 false；<paramref name="who"/> 出现在日志里。</summary>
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

        /// <summary>扫描所有插件程序集里标了 <see cref="CLEventCommandAttribute"/> 的静态方法。</summary>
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
        /// 执行一条命令。处理器抛异常时交给 <see cref="CLAPI.Errors"/> 上报，结果按 <see cref="EventCommandResult.Error"/> 处理；
        /// 返回值不在枚举里的也按 Error。<paramref name="where"/> 是出错的事件和行号（<see cref="EventLine.Where"/> 的结果，可以为 null），报错时接在后面。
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
