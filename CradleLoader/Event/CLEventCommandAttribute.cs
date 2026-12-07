using System;

namespace CradleLoader.Events
{
    /// <summary>
    /// 标在模组的方法上，把它登记为事件命令。方法必须是 <c>public static EventCommandResult Name(string[] args)</c>，
    /// 签名不对的方法记错误日志后跳过。模组程序集在 CradleLoader 启动时扫描。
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
        /// <summary>把方法登记为名为 <paramref name="name"/> 的事件命令；命名规则见 <see cref="Name"/>。</summary>
        public CLEventCommandAttribute(string name) => Name = name;

        /// <summary>命令名。不分大小写，内部按大写保存；只含字母、数字、下划线，且不能以数字开头，也不能与原版或内置命令同名。</summary>
        public string Name { get; }
    }
}
