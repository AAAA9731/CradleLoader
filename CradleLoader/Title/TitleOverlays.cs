using nel.title;

namespace CradleLoader.Title
{
    /// <summary>标题画面一次性告知页的注册表，按固定优先级顺序问一遍：致命错误 > 模组环境提示 > 模组加载失败 > 本次运行的错误。</summary>
    internal static class TitleOverlays
    {
        static readonly TitleNotice[] all =
        [
            CLFatalNotice.Instance,
            CLModWarning.Instance,
            CLModLoadNotice.Instance,
            CLErrorNotice.Instance,
        ];

        /// <summary>当前是否有告知页正占着标题画面；由 <see cref="Gate"/> 每次被问到时更新，不会有残留的过期 true。</summary>
        internal static bool IsShowing { get; private set; }

        /// <summary>依次问过去，第一个返回 true 的页面独占当前帧，同一时刻只显示一页。
        /// 选出当前页后，其余页面（包括排在它前面、已问过并返回 false 的）都调用 <see cref="TitleNotice.Hide"/> 拆掉宿主，
        /// 避免被顶掉的页与当前页叠在一起；被拆的页下次轮到时由它自己的 Gate 重建。</summary>
        internal static bool Gate(SceneTitleTemp scene)
        {
            TitleNotice shown = null;
            foreach (TitleNotice overlay in all)
            {
                if (overlay.Gate(scene))
                {
                    shown = overlay;
                    break;
                }
            }

            foreach (TitleNotice overlay in all)
            {
                if (overlay != shown)
                {
                    overlay.Hide();
                }
            }

            IsShowing = shown != null;
            return IsShowing;
        }

        /// <summary>全部页面都推进一次淡入动画；未展示的页面内部会直接短路返回。</summary>
        internal static void AdvanceFade(float deltaSeconds)
        {
            foreach (TitleNotice overlay in all)
            {
                overlay.AdvanceFade(deltaSeconds);
            }
        }
    }
}
