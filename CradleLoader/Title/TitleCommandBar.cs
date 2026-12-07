using System;
using nel.title;
using XX;

namespace CradleLoader.Title
{
    /// <summary>
    /// Bottom OK/Cancel button bar and control hint line of the title screen; drives the vanilla scene per <see cref="MainMenuWindow"/> while a custom button's window is open.
    /// DsBlack is the bar's black background; <c>remakeSumitCancelButton(false, false)</c> does not really hide both sides, so call <c>DsBlack.hide()</c> directly.
    /// Vanilla refreshes the hint text only when <c>state &gt;= STATE.TOP</c>; the negative sentinel states of custom windows need it written by hand. Everything is skipped when the scene is null.
    /// </summary>
    internal static class TitleCommandBar
    {
        /// <summary>Configuration of one side of the button bar; <c>default</c> means that side is hidden.</summary>
        internal readonly struct Side
        {
            internal Side(string label, Action callback, bool visible)
            {
                Label = label;
                Callback = callback;
                Visible = visible;
            }

            internal string Label { get; }

            internal Action Callback { get; }

            internal bool Visible { get; }
        }

        /// <summary>
        /// DsBlack starts with a transparent style (for the "first_ask" hint); the opaque black background is set once by <c>initDsBlackAfter()</c>,
        /// and vanilla marks it done with stencil_ref = 70. If the player opens a custom button before vanilla first enters TOP, it is set here.
        /// </summary>
        const int DsBlackStyledStencilRef = 70;

        /// <summary>Vanilla fade-in only triggers in real STATE values, not sentinel states, so the fade is done here linearly over time.</summary>
        const float FadeSeconds = 0.3f;

        static float fadeTime = FadeSeconds;
        static bool warnedButtons;
        static bool warnedHint;

        /// <summary>Shows the bar's sides and hint line per the configuration; an empty <paramref name="hint"/> leaves the hint line as is.</summary>
        internal static void Apply(SceneTitleTemp scene, Side submit, Side cancel, string hint)
        {
            ApplyButtons(scene, submit, cancel);
            ApplyHint(scene, hint);
        }

        /// <summary>Advances the bar's fade-in each frame; does nothing once finished.</summary>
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
                // Order matters: initDsBlackAfter sets the style before remakeSumitCancelButton adds buttons; the other way around clears the buttons.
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

        /// <summary>Shows the button bar; alpha starts at 0 and <see cref="AdvanceFade"/> fades it in frame by frame.</summary>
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

        /// <summary>Same as vanilla changeState's <c>DsBlack.hide()</c> + <c>SetActive(false)</c> on entering TOP.</summary>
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
        /// Gets the scene's DsBlack. Liveness must be checked with <c>!= null</c> (Unity's == overload treats destroyed objects as null),
        /// not <c>?.</c> or an is pattern: those only look at the C# reference and treat destroyed objects as alive.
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
            Action callback = side.Callback;
            string label = side.Label;

            // The engine invokes the click delegate directly; exception isolation must be inside the delegate, or it throws out of button click handling.
            button.addClickFn(_ =>
            {
                CLAPI.Errors.Guard(callback, $"the callback of submit/cancel button \"{label}\"");
                return true;
            });
        }

        static void ApplyHint(SceneTitleTemp scene, string hint)
        {
            // Empty leaves it as is: MainMenuAPI.ReturnToTop has already restored the default hint through changeState(TOP).
            if (string.IsNullOrEmpty(hint))
            {
                return;
            }

            // Liveness check as in TryGetDsBlack.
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

        /// <summary>Warns the author when the scene is not ready, once per case: these methods may be called every frame.</summary>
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
