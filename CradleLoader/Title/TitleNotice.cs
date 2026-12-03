using System;
using nel;
using nel.title;
using UnityEngine;
using XX;

namespace CradleLoader.Title
{
    /// <summary>
    /// 标题画面整屏告知页的公共骨架：建页、按实际高度居中、淡入、拆页，以及段落和按钮的统一样式。
    /// 子类只管"现在该不该显示"和"页上放什么"。哪一页显示由 <see cref="TitleOverlays"/> 按优先级决定，同一时刻只有一页。
    /// </summary>
    internal abstract class TitleNotice
    {
        const float ContentMinSideMargin = 40f;

        /// <summary>整页在标题场景里的 z；各页相同，<see cref="TitleOverlays"/> 保证不会叠。</summary>
        const float OverlayZ = -3f;

        const float FadeSeconds = 0.22f;

        static readonly Color32 BorderColor = C32.d2c(3707764736u);

        GameObject host;
        float fade;
        bool buildFailed;

        /// <summary>正文所在的 Designer；没建页时为 null（场景重建后旧实例已销毁，同样如实返回 null）。</summary>
        protected Designer Page { get; private set; }

        /// <summary>本页当前依附的标题场景。</summary>
        protected SceneTitleTemp Scene { get; private set; }

        /// <summary>宿主对象名，也用于日志。</summary>
        protected abstract string HostName { get; }

        /// <summary>正文最大宽度（像素）；窗口太窄时两侧各留 40 像素。</summary>
        protected abstract float ContentWidth { get; }

        protected virtual uint BackdropColor => 0xF0000000u;

        /// <summary>块与块之间的竖直间距。</summary>
        protected virtual float RowGap => 0f;

        protected virtual float LineSpacing => 1.15f;

        /// <summary>这一页现在是否要拦住标题菜单。</summary>
        protected abstract bool IsPending { get; }

        /// <summary>往 <see cref="Page"/> 上放内容；返回建完后要选中的按钮。</summary>
        protected abstract aBtn BuildContent();

        /// <summary>正文排好、激活之前调用；放正文以外的东西（角上的按钮之类）。</summary>
        protected virtual void BuildExtras() { }

        /// <summary>建页失败时要不要继续拦住标题菜单。默认放行：锁死玩家比少看一页提示严重得多。</summary>
        protected virtual bool OnBuildFailed() => false;

        /// <summary>页面显示期间每帧调用。</summary>
        protected virtual void OnFrame() { }

        protected virtual void OnAlpha(float alpha) { }

        /// <summary>拆页时拆掉 <see cref="BuildExtras"/> 建的东西。</summary>
        protected virtual void OnTeardown() { }

        /// <summary>每帧从原版闸门问一次：返回 true 表示这一页仍要拦住标题菜单。首次调用时建页。</summary>
        internal bool Gate(SceneTitleTemp scene)
        {
            if (!IsPending)
            {
                return false;
            }

            if (!buildFailed && Page == null && !TryBuild(scene))
            {
                buildFailed = true;
            }

            return buildFailed ? OnBuildFailed() : true;
        }

        /// <summary>推进淡入；由 <see cref="Patch.Patch_SceneTitleTemp_runIRD"/> 每帧调用。</summary>
        internal void AdvanceFade(float deltaSeconds)
        {
            if (Page == null)
            {
                return;
            }

            if (fade < 1f)
            {
                fade = Mathf.Min(1f, fade + deltaSeconds / FadeSeconds);
                SetAlpha(fade);
            }

            OnFrame();
        }

        /// <summary>被更高优先级的页顶掉时拆掉宿主；业务状态不动，下次轮到时重建。</summary>
        internal void Hide() => Teardown();

        /// <summary>玩家确认后关页。</summary>
        protected void Close() => Teardown();

        /// <summary>原地重建（例如换语言），不重新淡入：页面已可见，从头淡一遍像是弹出了新的告知。</summary>
        protected void Rebuild()
        {
            SceneTitleTemp scene = Scene;
            float kept = fade;
            Teardown();
            if (scene != null && TryBuild(scene))
            {
                fade = kept;
                SetAlpha(kept);
            }
        }

        bool TryBuild(SceneTitleTemp scene)
        {
            try
            {
                Build(scene);
                return true;
            }
            catch (Exception e)
            {
                Plugin.Logger.LogError($"[CradleLoader] Failed to build the title-screen page {HostName}: {e}");
                Teardown();
                return false;
            }
        }

        void Build(SceneTitleTemp scene)
        {
            Scene = scene;

            // IN.wh / IN.hh 是实际视口的半宽半高，随窗口比例变化；底板要盖满屏幕必须用它们。
            float screenW = IN.wh * 2f;
            float screenH = IN.hh * 2f;
            float contentW = Mathf.Min(ContentWidth, screenW - ContentMinSideMargin * 2f);

            // 挂在标题场景对象下：场景卸载时跟着销毁；CreateGob 继承 layer，UI 才能被 GUI 相机拍到。
            host = IN.CreateGob(scene.gameObject, HostName);
            IN.setZ(host.transform, OverlayZ);
            Page = host.AddComponent<Designer>();

            // Smallest() 清掉圆角、行间距和出现动画缩放，下面只写回需要的项。
            Page.Smallest();
            Page.WH(screenW, screenH);
            Page.bgcol = C32.d2c(BackdropColor);
            Page.margin_in_lr = (screenW - contentW) / 2f;
            Page.alignx = ALIGN.CENTER;
            Page.item_margin_y_px = RowGap;
            Page.margin_in_tb = 0f;
            Page.init();

            aBtn focus = BuildContent();

            // 块高度要排完才知道：先贴顶边排一遍，再按实际高度算居中边距重排。
            Page.margin_in_tb = Mathf.Max(0f, (screenH - Page.maxh_pixel) / 2f);
            Page.init();

            // 额外的按钮先建、再选中正文按钮：否则后建的按钮可能抢走选中态。
            BuildExtras();
            Page.activate();
            focus?.Select();

            // alpha 必须在所有块加完之后再设，否则后加的块拿不到这个值。
            fade = 0f;
            SetAlpha(0f);

            // 清掉尚未消费的按键，否则按钮会在同一帧被这次按下直接点掉。
            IN.clearPushDown(strong: true);
        }

        void SetAlpha(float alpha)
        {
            Page.alpha = alpha;
            OnAlpha(alpha);
        }

        void Teardown()
        {
            OnTeardown();
            Page = null;
            fade = 0f;
            if (host != null)
            {
                UnityEngine.Object.Destroy(host);
                host = null;
            }
        }

        /// <summary>一段居中文字。<paramref name="height"/> 为 0 时按文字实际高度。</summary>
        protected void Paragraph(string text, float size, Color32 color, float height = 0f,
                                 bool border = false, bool html = false, MFont font = null)
        {
            Page.addP(new DsnDataP(text ?? "", html)
            {
                size = size,
                alignx = ALIGN.CENTER,
                aligny = ALIGNY.MIDDLE,
                TxCol = color,
                TxBorderCol = border ? BorderColor : default,
                TargetFont = font ?? TX.getDefaultFont(),
                swidth = Page.use_w,
                sheight = height,

                // 显式写死：默认值在中文环境下为 false，正文会撞出框外。
                text_auto_wrap = true,
                lineSpacing = LineSpacing,
                do_not_error_unknown_tag = true,
            });
            Page.Br();
        }

        /// <summary>占位空行：空文本仍按高度占位，底色透明。</summary>
        protected void Spacer(float height)
        {
            Page.addP(new DsnDataP("", false)
            {
                swidth = Page.use_w,
                sheight = height,
            });
            Page.Br();
        }

        /// <summary>独占一行的按钮，皮肤与原版标题画面的对话页一致。</summary>
        protected aBtn Button(string name, string title, float width, float height, Action onClick)
        {
            aBtn button = Page.addButtonT<aBtnNel>(new DsnDataButton
            {
                name = name,
                skin = "normal_dark",
                title = title,
                w = width,
                h = height,
                fnClick = _ =>
                {
                    onClick();
                    return true;
                },
            });
            Page.Br();
            return button;
        }

        /// <summary>
        /// 本页文案，<paramref name="key"/> 用 <see cref="NoticeStrings"/> 的常量。只查 CradleLoader 的文案表，不经过原版表——致命错误页要在本地化机制自身出问题时也能显示。
        /// <paramref name="locale"/> 省略时取游戏当前语言。
        /// </summary>
        protected static string Text(string key, string locale = null) => CLAPI.Localization.Builtin(key, locale);

        protected static string Clip(string text, int max)
        {
            return string.IsNullOrEmpty(text) || text.Length <= max ? text : text.Substring(0, max) + "…";
        }
    }
}
