using System;
using System.IO;
using BepInEx.Configuration;
using nel;
using UnityEngine;
using XX;
using CradleLoader.Localization;

namespace CradleLoader.Title
{
    /// <summary>
    /// One-time modded-environment notice: caveats of running mods and the relationship to the official game (including the official rules page URL).
    /// Starts in the game's language; arrow keys or the bottom-right buttons switch between English, Simplified Chinese, Traditional Chinese and Japanese (this page only, not saved).
    /// Confirmation is stored in <c>_cl_notice.cfg</c>; once confirmed it does not show again.
    /// </summary>
    internal sealed class CLModWarning : TitleNotice
    {
        internal static readonly CLModWarning Instance = new();

        const string ConfigFileName = "_cl_notice.cfg";

        /// <summary>A language the page can switch to: language code for string lookup (also the font family name) and body font size.</summary>
        static readonly (string Locale, float BodySize)[] Languages =
        [
            ("en", 15f),
            ("zh-cn", 16f),
            ("zh-tc", 16f),
            (Locales.DefaultFamily, 15.5f),
        ];

        const float LangButtonW = 90f;
        const float LangButtonH = 26f;
        const float LangMarginX = 32f;
        const float LangButtonGapX = 20f;
        const float LangMarginY = 64f;

        static readonly Color32 HeadingColor = new(255, 255, 255, 255);
        static readonly Color32 BodyColor = new(220, 220, 220, 255);
        static readonly Color32 HintColor = new(200, 200, 200, 255);
        static readonly Color32 NoticeColor = new(196, 196, 196, 255);

        ConfigEntry<bool> acknowledged;
        bool configResolved;
        bool sessionAcknowledged;

        /// <summary>Index of the displayed language in <see cref="Languages"/>; -1 until picked from the game language.</summary>
        int language = -1;

        /// <summary>Host shared by the two language buttons, pinned to the bottom-right corner, independent of the body layout.</summary>
        GameObject langHost;
        Designer langDesigner;

        CLModWarning() { }

        protected override string HostName => "-cl_mod_warning";

        protected override float ContentWidth => 960f;

        protected override float RowGap => 22f;

        protected override float LineSpacing => 1.2f;

        /// <summary>An unreadable config counts as "not confirmed": better to show the page once more than to hide it forever.</summary>
        protected override bool IsPending => !sessionAcknowledged && ResolveEntry()?.Value != true;

        protected override aBtn BuildContent()
        {
            if (language < 0)
            {
                language = InitialLanguage();
            }

            (string locale, float bodySize) = Languages[language];
            MFont font = FontOf(locale);

            Paragraph(Text(NoticeStrings.WarningHeading, locale), 20f, HeadingColor, border: true, font: font);
            Paragraph(string.Format(Text(NoticeStrings.WarningBody, locale), CLMeta.ReportTarget), bodySize, BodyColor, font: font);

            // The disclaimer block follows the body, before the confirm button: the player must see it before confirming.
            Paragraph(Text(NoticeStrings.WarningDisclaimer, locale) + "\n" + CLMeta.ModGuidelinesUrl, 13.5f, NoticeColor, font: font);

            // The rules page is a button, not clickable rich text: game text does not support links; the URL is still printed in the disclaimer as a fallback.
            Button("cl_warning_guidelines", Text(NoticeStrings.WarningGuidelines, locale), 340f, 30f, OpenGuidelines);
            aBtn confirm = Button("cl_warning_confirm", Text(NoticeStrings.WarningConfirm, locale), 400f, 38f, Confirm);
            Paragraph(Text(NoticeStrings.WarningHint, locale), 13f, HintColor, border: true, html: true, font: font);
            return confirm;
        }

        protected override void BuildExtras()
        {
            // Both buttons share one row; the Designer must be wide enough or they wrap and stack.
            float rowW = LangButtonW * 2f + LangButtonGapX;
            langHost = IN.CreateGob(Scene.gameObject, "-cl_mod_warning_lang");
            langDesigner = langHost.AddComponent<Designer>();
            langDesigner.Smallest();
            langDesigner.WH(rowW, LangButtonH);
            langDesigner.alignx = ALIGN.CENTER;
            langDesigner.item_margin_x_px = LangButtonGapX;
            langDesigner.init();

            // No Br(): the two buttons stay on one row, the first added on the left; each label is the language it switches to.
            AddLangButton("cl_warning_lang_prev", -1);
            AddLangButton("cl_warning_lang_next", 1);
            langDesigner.activate();
            IN.PosP(langHost.transform, IN.wh - LangMarginX - rowW / 2f, 0f - IN.hh + LangMarginY + LangButtonH / 2f, -3f);
        }

        void AddLangButton(string name, int step)
        {
            langDesigner.addButtonT<aBtnNel>(new DsnDataButton
            {
                name = name,
                skin = "normal_dark",
                title = Text(NoticeStrings.WarningSelfLabel, Languages[Wrap(language + step)].Locale),
                w = LangButtonW,
                h = LangButtonH,
                fnClick = _ =>
                {
                    SwitchLanguage(step);
                    return true;
                },
            });
        }

        protected override void OnFrame()
        {
            if (IN.isRP())
            {
                SwitchLanguage(1);
            }
            else if (IN.isLP())
            {
                SwitchLanguage(-1);
            }
        }

        protected override void OnAlpha(float alpha)
        {
            if (langDesigner != null)
            {
                langDesigner.alpha = alpha;
            }
        }

        protected override void OnTeardown()
        {
            langDesigner = null;
            if (langHost != null)
            {
                UnityEngine.Object.Destroy(langHost);
                langHost = null;
            }
        }

        void SwitchLanguage(int step)
        {
            language = Wrap(language + step);
            Rebuild();
        }

        static int Wrap(int index) => (index + Languages.Length) % Languages.Length;

        /// <summary>Picks the starting language from the game language: Traditional Chinese, other Chinese (Simplified) and Japanese map to themselves; everything else uses English.</summary>
        static int InitialLanguage()
        {
            string current = Locales.Current;
            if (string.Equals(current, "zh-tc", StringComparison.OrdinalIgnoreCase))
            {
                return 2;
            }

            if (current != null && current.StartsWith("zh", StringComparison.OrdinalIgnoreCase))
            {
                return 1;
            }

            return current == Locales.DefaultFamily || current?.StartsWith("ja", StringComparison.OrdinalIgnoreCase) == true ? 3 : 0;
        }

        /// <summary>Font by language: the displayed language may differ from the game language, whose font may lack the glyphs.</summary>
        static MFont FontOf(string family)
        {
            try
            {
                MFont font = TX.getFamilyByName(family)?.getDefaultFont();
                if (font != null)
                {
                    return font;
                }
            }
            catch (Exception e)
            {
                Plugin.Logger.LogWarning($"[CradleLoader] Failed to get the font for language family {family}; using the current language's font: {e.Message}");
            }

            return TX.getDefaultFont();
        }

        static void OpenGuidelines()
        {
            try
            {
                Application.OpenURL(CLMeta.ModGuidelinesUrl);
            }
            catch (Exception e)
            {
                // Failing to open the browser does not affect the rest of the page; the URL is still printed on it.
                Plugin.Logger.LogWarning($"[CradleLoader] Failed to open the official rules page: {e.Message}");
            }
        }

        void Confirm()
        {
            sessionAcknowledged = true;
            Close();
            try
            {
                ConfigEntry<bool> entry = ResolveEntry();
                if (entry != null)
                {
                    entry.Value = true;
                    entry.ConfigFile.Save();
                }
            }
            catch (Exception e)
            {
                // Failing to save only means the page shows once more next time; this session is unaffected.
                Plugin.Logger.LogWarning($"[CradleLoader] Could not save the acknowledged state of the mod warning page: {e.Message}");
            }
        }

        ConfigEntry<bool> ResolveEntry()
        {
            if (configResolved)
            {
                return acknowledged;
            }

            configResolved = true;
            try
            {
                Directory.CreateDirectory(CLAPI.Paths.ConfigDir);
                var file = new ConfigFile(Path.Combine(CLAPI.Paths.ConfigDir, ConfigFileName), saveOnInit: true);
                acknowledged = file.Bind("Notice", "ModEnvironmentWarningAcknowledged", false,
                    "Whether the player has acknowledged the mod environment warning page on the title screen. "
                    + "Setting it back to false (or deleting this file) makes it appear again.");
            }
            catch (Exception e)
            {
                Plugin.Logger.LogError($"[CradleLoader] Failed to open {ConfigFileName}; the mod warning page will show again next time: {e}");
                acknowledged = null;
            }

            return acknowledged;
        }
    }
}
