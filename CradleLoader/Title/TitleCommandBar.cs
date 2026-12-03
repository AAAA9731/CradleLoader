using System;
using nel.title;
using XX;

namespace CradleLoader.Title
{
    /// <summary>
    /// 标题画面底部的确定/取消按钮条与操作提示行，在自定义按钮打开窗口期间按 <see cref="MainMenuAPI"/> 登记的配置驱动原版场景。
    /// DsBlack 是按钮条的黑底；<c>remakeSumitCancelButton(false, false)</c> 不会真的隐藏两侧，必须直接 <c>DsBlack.hide()</c>。
    /// 提示行文本只在 <c>state &gt;= STATE.TOP</c> 时由原版刷新，我们的负数哨兵状态要手动写。场景为 null 时整体跳过。
    /// </summary>
    internal static class TitleCommandBar
    {
        /// <summary>按钮条一侧的配置；<c>default</c> 表示该侧不显示。</summary>
        internal readonly struct Side
        {
            internal Side(string label, FnBtnBindings callback, bool visible)
            {
                Label = label;
                Callback = callback;
                Visible = visible;
            }

            internal string Label { get; }

            internal FnBtnBindings Callback { get; }

            internal bool Visible { get; }
        }

        /// <summary>
        /// DsBlack 初始样式是透明的（给"first_ask"提示用），不透明黑底要 <c>initDsBlackAfter()</c> 设一次，
        /// 原版用 stencil_ref = 70 标记已设过。玩家在原版首次进入 TOP 之前就点开自定义按钮时，需要我们补这一次。
        /// </summary>
        const int DsBlackStyledStencilRef = 70;

        /// <summary>原版淡入只在真实 STATE 下触发，哨兵状态不满足，自己按时间线性淡入。</summary>
        const float FadeSeconds = 0.3f;

        static float fadeTime = FadeSeconds;
        static bool warnedButtons;
        static bool warnedHint;

        /// <summary>按配置显示按钮条两侧与提示行；<paramref name="hint"/> 为空时提示行保持原样。</summary>
        internal static void Apply(SceneTitleTemp scene, Side submit, Side cancel, string hint)
        {
            ApplyButtons(scene, submit, cancel);
            ApplyHint(scene, hint);
        }

        /// <summary>每帧推进按钮条淡入；淡入已完成时不做事。</summary>
        internal static void AdvanceFade(SceneTitleTemp scene, float deltaSeconds)
        {
            if (fadeTime >= FadeSeconds || !TryGetDsBlack(scene, out Designer ds))
            {
                return;
            }

            fadeTime = Math.Min(FadeSeconds, fadeTime + deltaSeconds);
            ds.alpha = fadeTime / FadeSeconds;
        }

        static void ApplyButtons(SceneTitleTemp scene, Side submit, Side cancel)
        {
            if (scene == null)
            {
                WarnOnce(ref warnedButtons, "submit/cancel button bar customization");
                return;
            }

            if (!submit.Visible && !cancel.Visible)
            {
                Hide(scene);
                return;
            }

            try
            {
                // 顺序不能换：initDsBlackAfter 先定样式，remakeSumitCancelButton 才加按钮；反过来按钮会被清掉。
                EnsureDsBlackStyled(scene);
                scene.remakeSumitCancelButton(submit.Visible, cancel.Visible);
                Show(scene);
                ApplySlot(scene.SubmitBtn, submit);
                ApplySlot(scene.CancelBtn, cancel);
            }
            catch (Exception ex)
            {
                Plugin.Logger.LogWarning($"[CradleLoader] remakeSumitCancelButton call failed; ignored: {ex.Message}");
            }
        }

        static void EnsureDsBlackStyled(SceneTitleTemp scene)
        {
            if (!TryGetDsBlack(scene, out Designer ds) || ds.stencil_ref == DsBlackStyledStencilRef)
            {
                return;
            }

            try
            {
                scene.initDsBlackAfter();
            }
            catch (Exception ex)
            {
                Plugin.Logger.LogWarning($"[CradleLoader] SceneTitleTemp.initDsBlackAfter call failed; ignored: {ex.Message}");
            }
        }

        /// <summary>显示按钮条；alpha 从 0 起，交给 <see cref="AdvanceFade"/> 逐帧淡入。</summary>
        static void Show(SceneTitleTemp scene)
        {
            if (TryGetDsBlack(scene, out Designer ds))
            {
                ds.gameObject.SetActive(true);
                ds.activate();
                ds.alpha = 0f;
                fadeTime = 0f;
            }
        }

        /// <summary>等同原版 changeState 进入 TOP 时的 <c>DsBlack.hide()</c> + <c>SetActive(false)</c>。</summary>
        static void Hide(SceneTitleTemp scene)
        {
            if (TryGetDsBlack(scene, out Designer ds))
            {
                ds.hide();
                ds.gameObject.SetActive(false);
                ds.alpha = 0f;
            }
            else
            {
                WarnOnce(ref warnedButtons, "submit/cancel button bar customization");
            }

            fadeTime = FadeSeconds;
            ApplySlot(scene.SubmitBtn, default);
            ApplySlot(scene.CancelBtn, default);
        }

        /// <summary>
        /// 取出场景的 DsBlack。判活必须用 <c>!= null</c>（走 Unity 的 == 重载，已销毁的对象判为 null），
        /// 不能用 <c>?.</c> 或 is 模式——它们只看 C# 引用，会把已销毁的对象当成活的。
        /// </summary>
        static bool TryGetDsBlack(SceneTitleTemp scene, out Designer ds)
        {
            if (scene != null && scene.DsBlack != null)
            {
                ds = scene.DsBlack;
                return true;
            }

            ds = null;
            return false;
        }

        static void ApplySlot(aBtn button, Side side)
        {
            if (button == null)
            {
                if (side.Visible)
                {
                    WarnOnce(ref warnedButtons, "submit/cancel button bar customization");
                }

                return;
            }

            button.gameObject.SetActive(side.Visible);
            if (!side.Visible)
            {
                return;
            }

            button.title = side.Label;
            FnBtnBindings callback = side.Callback;
            string label = side.Label;

            // 点击是引擎直接调委托，异常隔离必须包在委托内部，否则会从按钮点击处理里抛出去。
            button.addClickFn(b =>
            {
                try
                {
                    return callback(b);
                }
                catch (Exception ex)
                {
                    CLAPI.Errors.Report(ex, $"the callback of submit/cancel button \"{label}\"", callback.Method?.DeclaringType?.Assembly);
                    return true;
                }
            });
        }

        static void ApplyHint(SceneTitleTemp scene, string hint)
        {
            // 为空时保持原样：ReturnToTop 已通过 changeState(TOP) 恢复默认提示。
            if (string.IsNullOrEmpty(hint))
            {
                return;
            }

            // 判活同 TryGetDsBlack。
            TextRenderer tx = scene != null ? scene.TxOnePoint : null;
            if (tx == null)
            {
                WarnOnce(ref warnedHint, "key hint line customization");
                return;
            }

            try
            {
                tx.text_content = hint;
            }
            catch (Exception ex)
            {
                Plugin.Logger.LogWarning($"[CradleLoader] Failed to write the key hint line; ignored: {ex.Message}");
            }
        }

        /// <summary>场景没就绪时提醒作者，每种情况只说一次——这些方法可能每帧被调到。</summary>
        static void WarnOnce(ref bool warned, string what)
        {
            if (warned)
            {
                return;
            }

            warned = true;
            Plugin.Logger.LogWarning($"[CradleLoader] The title scene is not initialized yet; {what} has no effect for now.");
        }
    }
}
