using System;
using nel;
using UnityEngine;
using XX;
using CradleLoader.Errors;

namespace CradleLoader.Title
{
    /// <summary>
    /// 标题画面的"本次运行出现的错误"告知页：列出本局记录到的错误类别（<see cref="ErrorLog"/>）。
    /// 确认后不再弹，直到又出现新的错误类别（比如进游戏玩了一会儿再回标题）。
    /// </summary>
    internal sealed class CLErrorNotice : TitleNotice
    {
        internal static readonly CLErrorNotice Instance = new();

        /// <summary>最多列几条；再多归到"另有 N 类"。</summary>
        const int MaxLines = 5;

        const int LineClip = 90;

        static readonly Color32 HeadingColor = new(255, 255, 255, 255);
        static readonly Color32 SummaryColor = new(238, 238, 238, 255);
        static readonly Color32 LineColor = new(206, 206, 206, 255);
        static readonly Color32 MoreColor = new(178, 178, 178, 255);
        static readonly Color32 PathColor = new(150, 150, 150, 255);
        static readonly Color32 HintColor = new(200, 200, 200, 255);

        /// <summary>玩家确认时已经看过的错误类别数。</summary>
        int acknowledged;

        CLErrorNotice() { }

        protected override string HostName => "-cl_error_notice";

        protected override float ContentWidth => 760f;

        protected override bool IsPending
            => Settings.CLSettings.ShowErrorNotice && ErrorLog.Entries.Length > acknowledged;

        protected override aBtn BuildContent()
        {
            ErrorLog.Entry[] entries = ErrorLog.Entries;
            int shown = Math.Min(entries.Length, MaxLines);

            Paragraph(Text(NoticeStrings.ErrorHeading), 19f, HeadingColor, height: 40f, border: true);
            Paragraph(string.Format(Text(NoticeStrings.ErrorSummary), entries.Length), 14f, SummaryColor, height: 32f);
            for (int i = 0; i < shown; i++)
            {
                Paragraph("· " + Clip(Describe(entries[i]), LineClip), 13f, LineColor, height: 26f);
            }

            if (entries.Length > shown)
            {
                Paragraph(string.Format(Text(NoticeStrings.ErrorMore), entries.Length - shown), 13f, MoreColor, height: 24f);
            }

            Paragraph(Text(NoticeStrings.SeeLog), 12f, PathColor, height: 40f);

            // 行间没有间距，按钮实际高度又比标称值大，空一行防止按钮顶到上一行文字。
            Spacer(24f);
            aBtn confirm = Button("cl_error_notice_confirm", Text(NoticeStrings.ErrorConfirm), 260f, 38f, () =>
            {
                acknowledged = entries.Length;
                Close();
            });
            Paragraph(Text(NoticeStrings.ErrorHint), 13f, HintColor, height: 32f, border: true, html: true);
            return confirm;
        }

        /// <summary>一行：[模组] 类型: 消息（上下文）×次数。内容错误的消息去掉开头的 <c>[CradleLoader.xxx]</c> 标签。</summary>
        internal static string Describe(ErrorLog.Entry entry)
        {
            string line = entry.Owner != null ? "[" + entry.Owner + "] " : "";
            line += entry.Type;
            string message = entry.Message;
            if (!string.IsNullOrEmpty(message))
            {
                if (entry.Type == ErrorLog.ContentType && message.StartsWith("[", StringComparison.Ordinal))
                {
                    int close = message.IndexOf("] ", StringComparison.Ordinal);
                    if (close > 0)
                    {
                        message = message.Substring(close + 2);
                    }
                }

                line += ": " + message.Replace("\r", "").Replace('\n', ' ');
            }

            if (entry.Context != null)
            {
                line += $" ({entry.Context})";
            }

            return entry.Count > 1 ? $"{line} ×{entry.Count}" : line;
        }
    }
}
