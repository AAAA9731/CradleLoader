using System.Threading;
using System.Threading.Tasks;
using CradleLoader.Magic.Runtime;

namespace CradleLoader.Magic.Definitions
{
    /// <summary>
    /// 作者回调，每次正式施法调用一次。返回的 Task 存活期间魔法运行；Task 完成、取消或抛异常时魔法立即结束。
    /// </summary>
    public delegate Task MagicTaskCallback(MagicRuntimeContext context, CancellationToken cancellationToken);
}
