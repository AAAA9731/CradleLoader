using System;
using nel;
using nel.title;
using UnityEngine;
using XX;

namespace CradleLoader.Title
{
    /// <summary>
    /// Shared skeleton of the full-screen title notices: building the page, centering by actual height, fade-in, teardown, and common paragraph and button styles.
    /// Subclasses only decide "should it show now" and "what goes on the page". Which page shows is decided by <see cref="TitleOverlays"/> by priority; only one page at a time.
    /// </summary>
    internal abstract class TitleNotice
    {
        const float ContentMinSideMargin = 40f;

        /// <summary>z of the page in the title scene; the same for every page, <see cref="TitleOverlays"/> ensures they never overlap.</summary>
        const float OverlayZ = -3f;

        const float FadeSeconds = 0.22f;

        /// <summary>Page background color (ARGB).</summary>
        const uint BackdropColor = 0xF0000000u;

        static readonly Color32 BorderColor = C32.d2c(3707764736u);

        GameObject host;
        float fade;
        bool buildFailed;

        /// <summary>Designer holding the body; null when the page is not built (also null after the scene is rebuilt and the old instance is destroyed).</summary>
        protected Designer Page { get; private set; }

        /// <summary>Title scene the page is currently attached to.</summary>
        protected SceneTitleTemp Scene { get; private set; }

        /// <summary>Host object name, also used in logs.</summary>
        protected abstract string HostName { get; }

        /// <summary>Maximum body width (pixels); when the window is too narrow, 40 pixels are kept on each side.</summary>
        protected abstract float ContentWidth { get; }

        /// <summary>Vertical spacing between blocks.</summary>
        protected virtual float RowGap => 0f;

        protected virtual float LineSpacing => 1.15f;

        /// <summary>Whether this page should block the title menu now.</summary>
        protected abstract bool IsPending { get; }

        /// <summary>Puts content on <see cref="Page"/>; returns the button to select once built.</summary>
        protected abstract aBtn BuildContent();

        /// <summary>Called after the body is laid out and before activation; adds things outside the body (corner buttons and the like).</summary>
        protected virtual void BuildExtras() { }

        /// <summary>Called every frame while the page is shown.</summary>
        protected virtual void OnFrame() { }

        protected virtual void OnAlpha(float alpha) { }

        /// <summary>On teardown, removes what <see cref="BuildExtras"/> built.</summary>
        protected virtual void OnTeardown() { }

        /// <summary>Asked once per frame from the vanilla gate: true means this page still blocks the title menu. Builds the page on the first call.</summary>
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

            // If building fails, let the menu through: locking the player out is far worse than missing a notice.
            return !buildFailed;
        }

        /// <summary>Advances the fade-in; called every frame by <see cref="Patch.Patch_SceneTitleTemp_runIRD"/>.</summary>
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

        /// <summary>Removes the host when a higher-priority page takes over; state is kept and the page is rebuilt on its next turn.</summary>
        internal void Hide() => Teardown();

        /// <summary>Closes the page after the player confirms.</summary>
        protected void Close() => Teardown();

        /// <summary>Rebuilds in place (e.g. on a language change) without fading in again: the page is already visible, and a fresh fade looks like a new notice.</summary>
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
                CLAPI.Errors.Report(e, $"building the title-screen page {HostName}");
                Teardown();
                return false;
            }
        }

        void Build(SceneTitleTemp scene)
        {
            Scene = scene;

            // IN.wh / IN.hh are the half width/height of the actual viewport and change with the window aspect; the backdrop must use them to cover the screen.
            float screenW = IN.wh * 2f;
            float screenH = IN.hh * 2f;
            float contentW = Mathf.Min(ContentWidth, screenW - ContentMinSideMargin * 2f);

            // Parented to the title scene object so it is destroyed with the scene; CreateGob inherits the layer so the GUI camera renders the UI.
            host = IN.CreateGob(scene.gameObject, HostName);
            IN.setZ(host.transform, OverlayZ);
            Page = host.AddComponent<Designer>();

            // Smallest() clears corner radius, line spacing and appear-animation scale; only the needed values are written back below.
            Page.Smallest();
            Page.WH(screenW, screenH);
            Page.bgcol = C32.d2c(BackdropColor);
            Page.margin_in_lr = (screenW - contentW) / 2f;
            Page.alignx = ALIGN.CENTER;
            Page.item_margin_y_px = RowGap;
            Page.margin_in_tb = 0f;
            Page.init();

            aBtn focus = BuildContent();

            // Block heights are known only after layout: lay out once against the top edge, then lay out again with the centering margin from the actual height.
            Page.margin_in_tb = Mathf.Max(0f, (screenH - Page.maxh_pixel) / 2f);
            Page.init();

            // Create extra buttons first, then select the body button: otherwise a button created later may steal the selection.
            BuildExtras();
            Page.activate();
            focus?.Select();

            // alpha must be set after all blocks are added, otherwise later blocks miss the value.
            fade = 0f;
            SetAlpha(0f);

            // Clear unconsumed key presses, otherwise this press clicks the button in the same frame.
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

        /// <summary>A centered paragraph. A <paramref name="height"/> of 0 uses the text's actual height.</summary>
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

                // Set explicitly: the default is false under Chinese, and the body overflows the box.
                text_auto_wrap = true,
                lineSpacing = LineSpacing,
                do_not_error_unknown_tag = true,
            });
            Page.Br();
        }

        /// <summary>Spacer row: empty text still takes up its height, with a transparent background.</summary>
        protected void Spacer(float height)
        {
            Page.addP(new DsnDataP("", false)
            {
                swidth = Page.use_w,
                sheight = height,
            });
            Page.Br();
        }

        /// <summary>A button on its own row, skinned like the vanilla title-screen dialog pages.</summary>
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
        /// Text for this page; <paramref name="key"/> is a <see cref="NoticeStrings"/> constant. Looks up only CradleLoader's string table, not the game's, so notices still show when localization itself is broken.
        /// <paramref name="locale"/> defaults to the game's current language.
        /// </summary>
        protected static string Text(string key, string locale = null) => CLAPI.Localization.Builtin(key, locale);

        protected static string Clip(string text, int max)
        {
            return string.IsNullOrEmpty(text) || text.Length <= max ? text : text.Substring(0, max) + "…";
        }
    }
}
