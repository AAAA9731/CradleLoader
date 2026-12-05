using System;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace CradleLoader.Events
{
    /// <summary>
    /// 事件命令的登记入口，从 <see cref="CLAPI.Events"/> 取。脚本里写 <c>MYMOD_CMD a b c</c> 时，处理器收到 <c>{ "a", "b", "c" }</c>。
    /// 命令在地图事件（原版 <c>NelM2DEventListener</c> 处理的事件）里生效。
    /// 标 <see cref="CLEventCommandAttribute"/> 的静态方法与这里的代码登记等效。
    /// </summary>
    public sealed class EventAPI
    {
        internal EventAPI() { }

        /// <summary>
        /// 用代码登记事件命令，返回是否登记成功。名字不分大小写，内部按大写保存。与原版或内置命令（<c>TX_LOAD</c>、<c>PIC_LOAD</c>）同名、
        /// 或已被登记过的，返回 false 并记错误日志。名字为空、以数字开头或含 A-Z、0-9、下划线以外的字符时抛 <see cref="ArgumentException"/>。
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

            // NoInlining 让 GetCallingAssembly 取到调用它的模组。
            Assembly caller = Assembly.GetCallingAssembly();
            string source = Loader.ModulesAPI.ModNameOf(caller) ?? caller.GetName().Name;
            return EventCommandRegistry.Add(key, handler, source, source);
        }
    }
}
