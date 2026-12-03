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
    /// 一次性的模组环境提示页：模组环境的注意事项与官方关系界定（含官方规则页地址）。
    /// 起始语言跟随游戏，可用方向键或右下角按钮在英、简中、繁中、日之间切换（只切这一页，不落盘）。
    /// 确认状态落在 <c>_cl_notice.cfg</c>，确认后不再弹。
    /// </summary>
    internal sealed class CLModWarning : TitleNotice
    {
        internal static readonly CLModWarning Instance = new();

        const string ConfigFileName = "_cl_notice.cfg";

        /// <summary>页面可切换的语言：查文案用的语言代码（同时是取字体用的 family 名）与正文字号。</summary>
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

        /// <summary>当前显示的语言在 <see cref="Languages"/> 里的下标；-1 表示还没按游戏语言选过。</summary>
        int language = -1;

        /// <summary>两个语言切换按钮共用的宿主，钉在屏幕右下角，独立于正文排版。</summary>
        GameObject langHost;
        Designer langDesigner;

        CLModWarning() { }

        protected override string HostName => "-cl_mod_warning";

        protected override float ContentWidth => 960f;

        protected override float RowGap => 22f;

        protected override float LineSpacing => 1.2f;

        /// <summary>配置读不出来时按"没确认过"处理：宁可多弹一次，也不要把这页永远吞掉。</summary>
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

            // 声明块紧跟正文、排在确认按钮之前：玩家确认前必须先看见它。
            Paragraph(Text(NoticeStrings.WarningDisclaimer, locale) + "\n" + CLMeta.ModGuidelinesUrl, 13.5f, NoticeColor, font: font);

            // 规则页做成按钮而非可点富文本：游戏文本不支持链接，网址仍原样印在声明块里作兜底。
            Button("cl_warning_guidelines", Text(NoticeStrings.WarningGuidelines, locale), 340f, 30f, OpenGuidelines);
            aBtn confirm = Button("cl_warning_confirm", Text(NoticeStrings.WarningConfirm, locale), 400f, 38f, Confirm);
            Paragraph(Text(NoticeStrings.WarningHint, locale), 13f, HintColor, border: true, html: true, font: font);
            return confirm;
        }

        protected override void BuildExtras()
        {
            // 两个按钮共一行，Designer 必须够宽，否则会自动换行叠起来。
            float rowW = LangButtonW * 2f + LangButtonGapX;
            langHost = IN.CreateGob(Scene.gameObject, "-cl_mod_warning_lang");
            langDesigner = langHost.AddComponent<Designer>();
            langDesigner.Smallest();
            langDesigner.WH(rowW, LangButtonH);
            langDesigner.alignx = ALIGN.CENTER;
            langDesigner.item_margin_x_px = LangButtonGapX;
            langDesigner.init();

            // 不 Br()：两个按钮留在同一行，先加的在左边，标题是切过去会显示的那门语言。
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

        /// <summary>按游戏当前语言选起始语言：繁中、其它中文（简中）、日文各自对应，其余用英文。</summary>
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

        /// <summary>按语言取字体：显示的语言可能不是游戏当前语言，当前语言的字体未必有对应字形。</summary>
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
                // 打不开浏览器不影响本页其它功能，网址还印在页面上。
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
                // 落不了盘只影响下次是否还弹一次，不影响本局。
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
