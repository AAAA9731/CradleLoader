using CradleLoader.Components;
using CradleLoader.Save.Runtime;

namespace CradleLoader.Save
{
    /// <summary>模组存档能力的组件入口。</summary>
    public sealed class CLSaveComponent : CLComponent
    {
        public override string Id => "CradleLoader.Save";
        public override int Order => 700;

        /// <summary>把纯内核的通知派发接到 CradleLoader 的回调队列和错误上报上。</summary>
        public override void Bootstrap()
        {
            SaveRuntime.DispatchNotification = Infra.CallbackRuntime.Enqueue;
            SaveRuntime.ReportSubscriberError = (ex, context, owner) => CLAPI.Errors.Report(ex, context, owner);
        }
    }
}
