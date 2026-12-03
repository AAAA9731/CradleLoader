using System;
using nel;
using UnityEngine;
using XX;
using CradleLoader.Errors;

namespace CradleLoader.Title
{
    /// <summary>
    /// 标题画面的致命错误页：本局被判定不能继续时展示原因，唯一出口是退出游戏。只要有致命错误就一直拦着，确认不掉；
    /// 建页失败时直接请求退出。
    /// </summary>
    internal sealed class CLFatalNotice : TitleNotice
    {
        internal static readonly CLFatalNotice Instance = new();

        /// <summary>明细最多列几条；其余归到"另有 N 条"。</summary>
        const int MaxDetailLines = 6;

        /// <summary>单条明细的字数上限。明细是 key 名、dll 名，太长的撑破一行也没意义。</summary>
        const int DetailClip = 78;

        static readonly Color32 HeadingColor = new(255, 196, 196, 255);
        static readonly Color32 ReasonColor = new(240, 240, 240, 255);
        static readonly Color32 DetailColor = new(206, 206, 206, 255);
        static readonly Color32 MoreColor = new(178, 178, 178, 255);
        static readonly Color32 ActionColor = new(226, 226, 226, 255);
        static readonly Color32 PathColor = new(150, 150, 150, 255);
        static readonly Color32 HintColor = new(200, 200, 200, 255);

        bool quitRequested;

        CLFatalNotice() { }

        protected override string HostName => "-cl_fatal_notice";

        protected override float ContentWidth => 860f;

        /// <summary>底板比另外两页更实：这一页没有"确认后照常玩"的可能。</summary>
        protected override uint BackdropColor => 0xF8000000u;

        protected override bool IsPending => ErrorLog.FatalCount > 0;

        /// <summary>
        /// 建页失败也要继续拦住标题菜单：退出要等约 30 帧，这期间放行的话原版顶部菜单会被激活，玩家退出前还能操作它。
        /// </summary>
        protected override bool OnBuildFailed()
        {
            RequestQuit();
            return true;
        }

        protected override aBtn BuildContent()
        {
            FatalError fatal = ErrorLog.FirstFatal;
            int detailCount = fatal?.Details.Count ?? 0;
            int shownDetails = Math.Min(detailCount, MaxDetailLines);
            int otherFatals = ErrorLog.FatalCount - 1;

            Paragraph(Text(NoticeStrings.FatalHeading), 20f, HeadingColor, height: 44f, border: true);

            // 按最长的语言留高度，避免其它语言撞出框外。
            Paragraph(fatal?.Reason?.Pick(Localization.Locales.Current) ?? "", 15f, ReasonColor, height: 66f);
            Paragraph(string.Format(Text(NoticeStrings.FatalSource), fatal?.Source ?? MyPluginInfo.PLUGIN_NAME), 13f, MoreColor, height: 24f);
            for (int i = 0; i < shownDetails; i++)
            {
                Paragraph("· " + Clip(fatal.Details[i], DetailClip), 13f, DetailColor, height: 24f);
            }

            if (detailCount > shownDetails)
            {
                Paragraph(string.Format(Text(NoticeStrings.FatalMoreDetails), detailCount - shownDetails), 13f, MoreColor, height: 24f);
            }

            if (otherFatals > 0)
            {
                Paragraph(string.Format(Text(NoticeStrings.FatalOthers), otherFatals), 13f, MoreColor, height: 24f);
            }

            string action = fatal?.Action?.Pick(Localization.Locales.Current) ?? Text(NoticeStrings.FatalDefaultAction);
            Paragraph(action, 13.5f, ActionColor, height: 88f);
            Paragraph(Text(NoticeStrings.SeeLog), 12f, PathColor, height: 40f);

            aBtn quit = Button("cl_fatal_notice_quit", Text(NoticeStrings.FatalQuit), 300f, 38f, RequestQuit);
            Paragraph(Text(NoticeStrings.FatalHint), 13f, HintColor, height: 32f, border: true, html: true);
            return quit;
        }

        /// <summary>走原版"退出游戏"路径；页面留在原地，让玩家在淡出期间看清原因。</summary>
        void RequestQuit()
        {
            if (quitRequested)
            {
                return;
            }

            quitRequested = true;
            try
            {
                CLAPI.MainMenu.QuitGame();
            }
            catch (Exception e)
            {
                // 走不了原版流程也必须退出，否则玩家被永久锁在标题菜单外，还不知道为什么。
                Plugin.Logger.LogError($"[CradleLoader] Failed to use the vanilla quit path; terminating the process directly: {e}");
                Application.Quit();
            }
        }
    }
}
