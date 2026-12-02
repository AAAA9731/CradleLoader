using System;
using nel.title;

namespace CradleLoader
{
    /// <summary>标题画面里临时接管顶部按钮行的告知页的共用接口；新增一页无需改动补丁代码。</summary>
    internal interface ITitleOverlay
    {
        /// <summary>每帧从原版闸门问一次：返回 true 表示这一页仍要拦住标题菜单。首次调用时建页。</summary>
        bool Gate(SceneTitleTemp scene);

        /// <summary>推进淡入动画；由 <see cref="Patch.Patch_SceneTitleTemp_runIRD"/> 每帧调用。</summary>
        void AdvanceFade(float deltaSeconds);

        /// <summary>拆掉本页已建好的宿主并重置淡入等显示状态；被更高优先级的页顶掉时由 <see cref="TitleOverlays"/> 调用。
        /// 不改变待显示/已确认等业务状态，下次 <see cref="Gate"/> 轮到时会自己重建。</summary>
        void Hide();
    }

    /// <summary>把三个方法转发出去的适配器：各告知页都是全静态类，用它把静态方法接到接口上，省得每页各写一份同样的壳。</summary>
    internal sealed class TitleOverlay : ITitleOverlay
    {
        readonly Func<SceneTitleTemp, bool> gate;
        readonly Action<float> advanceFade;
        readonly Action hide;

        internal TitleOverlay(Func<SceneTitleTemp, bool> gate, Action<float> advanceFade, Action hide)
        {
            this.gate = gate;
            this.advanceFade = advanceFade;
            this.hide = hide;
        }

        public bool Gate(SceneTitleTemp scene) => gate(scene);

        public void AdvanceFade(float deltaSeconds) => advanceFade(deltaSeconds);

        public void Hide() => hide();
    }
}
