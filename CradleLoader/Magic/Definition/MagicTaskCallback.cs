using System.Threading;
using System.Threading.Tasks;
using CradleLoader.Magic.Runtime;

namespace CradleLoader.Magic.Definitions
{
    /// <summary>
    /// Author callback, called once per actual cast. The magic runs while the returned Task is alive; it ends as soon as the Task completes, is canceled or throws.
    /// </summary>
    public delegate Task MagicTaskCallback(MagicRuntimeContext context, CancellationToken cancellationToken);
}
