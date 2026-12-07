using System;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace CradleLoader.DevConsole
{
    /// <summary>
    /// 游戏内的模组开发控制台，从 <see cref="CLAPI.DevConsole"/> 取。玩家在设置里打开"模组控制台"后按热键（默认 <c>`</c>）呼出，
    /// 输入命令测试内容：给物品、开关插件和技能、读写任意静态成员等，<c>help</c> 列出全部命令。
    /// <para>
    /// 模组加命令：在静态方法上标 <see cref="CLCommandAttribute"/>，参数按类型从命令行转换；或者调 <see cref="Register"/>。
    /// </para>
    /// </summary>
    public sealed class DevConsoleAPI
    {
        internal DevConsoleAPI() { }

        /// <summary>设置里开了控制台。</summary>
        public bool IsEnabled => ConsoleRuntime.IsEnabled;

        /// <summary>控制台窗口开着。</summary>
        public bool IsOpen => ConsoleView.IsOpen;

        /// <summary>往控制台输出一行（控制台没开也会记下，打开时能看到）。</summary>
        public void Print(string text) => ConsoleLog.Add(text, ConsoleLineKind.Normal);

        /// <summary>往控制台输出一行警告（黄色）。</summary>
        public void Warn(string text) => ConsoleLog.Add(text, ConsoleLineKind.Warning);

        /// <summary>往控制台输出一行错误（红色）。</summary>
        public void Error(string text) => ConsoleLog.Add(text, ConsoleLineKind.Error);

        /// <summary>执行一行命令（可以用 <c>;</c> 分隔多条），和在控制台里输入一样；全部成功时返回 true。控制台没开启也能用。</summary>
        public bool Execute(string line) => CommandRegistry.Execute(line, echo: false);

        /// <summary>
        /// 用代码登记命令。<paramref name="handler"/> 拿到命令名后面的参数（已按空格和引号拆好），返回值不为 null 时打印出来。
        /// 同名命令后登记的覆盖先登记的。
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

            // NoInlining 让 Register 保留自己的栈帧，GetCallingAssembly 才取到调用它的模组。
            Assembly caller = Assembly.GetCallingAssembly();
            string source = Loader.ModulesAPI.ModNameOf(caller) ?? caller.GetName().Name;
            CommandRegistry.Add(new ConsoleCommand(name.Trim(), description ?? string.Empty, usage ?? string.Empty, source, args => handler(args)) { FromCode = true });
        }
    }

    /// <summary>
    /// 标在静态方法上，变成一条控制台命令（模组程序集在用到命令时扫描）。
    /// 参数从命令行转换：<c>string</c>、整数、浮点、<c>bool</c>（true/false、on/off、yes/no、1/0）、枚举（名字，不分大小写）、
    /// <c>nel.NelItem</c>（物品 key、Addons id 或名字）；带默认值的参数可以不写；最后一个参数是 <c>params</c> 数组时收下剩余的全部（各自按元素类型转换）。
    /// 返回值不为 null 时打印；抛出的异常显示成红字。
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
        /// <summary>把方法登记为名为 <paramref name="name"/> 的控制台命令。</summary>
        public CLCommandAttribute(string name) => Name = name;

        /// <summary>命令名，输入时不分大小写。模组的命令建议带模组名前缀，如 <c>mymod.spawn</c>。</summary>
        public string Name { get; }

        /// <summary><c>help</c> 里的一句说明。</summary>
        public string Description { get; set; }

        /// <summary>参数写法，不填时按方法参数生成，如 <c>&lt;item&gt; [count=1]</c>。</summary>
        public string Usage { get; set; }
    }
}
