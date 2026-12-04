using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;

namespace CradleLoader.DevConsole
{
    /// <summary>一条命令：名字、说明、参数写法，以及拿到参数后怎么执行。</summary>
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

        /// <summary>谁登记的：CradleLoader 或模组名。</summary>
        internal string Source { get; }

        internal Func<string[], object> Invoke { get; }

        /// <summary>第几个参数（从 0 数）要补全什么，没有时为 null。</summary>
        internal Func<int, IEnumerable<string>> Completions { get; set; }

        /// <summary>用代码登记的（<c>DevConsoleAPI.Register</c>）：扫描到的同名 [CLCommand] 不覆盖它。</summary>
        internal bool FromCode { get; set; }
    }

    /// <summary>参数不对之类、只需要一句话告诉玩家的错误：不打印调用栈。</summary>
    internal sealed class ConsoleUsageException : Exception
    {
        internal ConsoleUsageException(string message) : base(message) { }
    }

    /// <summary>
    /// 命令表和执行：用到时扫描还没扫过的模组程序集里的 <see cref="CLCommandAttribute"/>（CradleLoader 自己的内置命令也是这样登记的），
    /// 之后 <see cref="Add"/> 的覆盖同名命令。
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

        /// <summary>执行一行（<c>;</c> 分隔的多条依次执行，前一条失败后面照样跑）。全部成功返回 true。</summary>
        internal static bool Execute(string line, bool echo)
        {
            return Execute(line, echo, deferred: null);
        }

        /// <summary>
        /// 同上。命令返回的协程：<paramref name="deferred"/> 不为 null 时加进去，由调用方跑（脚本靠它等待）；否则交给 <see cref="ConsoleRuntime"/> 在宿主上启动。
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

        /// <summary>扫描还没扫过的插件程序集（之后加载的模组下次用到时再扫）。</summary>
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

        /// <summary>按方法参数逐个转换命令行参数；末尾的 params 收剩下的全部，缺省的可选参数用默认值。</summary>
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

        /// <summary>Mono 可能把枚举的默认值报成底层整数，这里转回枚举。</summary>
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

        /// <summary>按参数类型给补全：物品给 key 和 Addons id，枚举和 bool 给可选值；其它类型看 <see cref="CLCommandCompletionAttribute"/>（枚举、bool、物品参数不看它）。</summary>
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

    /// <summary>内置命令用：第 <c>Index</c> 个参数（从 0 数）补全 <c>Kind</c>，见 <see cref="GameTargets.Completions"/>。</summary>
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

    /// <summary>命令行拆分。<see cref="SplitStatements"/> 按 <c>;</c> 切（引号里的不切）；<see cref="Tokenize"/> 按空白切，双引号括起来的算一个，引号里的 <c>\"</c> 和 <c>\\</c> 是转义。</summary>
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
