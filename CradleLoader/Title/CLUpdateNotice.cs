using UnityEngine;
using XX;

namespace CradleLoader.Title
{
    /// <summary>
    /// Title-screen notice "CradleLoader update available": shown once per launch when the startup check (<see cref="Infra.UpdateCheck"/>) found a newer version.
    /// "Open download page" opens the release page in the browser; "Later" only closes the notice. Either choice ends it for this run.
    /// </summary>
    internal sealed class CLUpdateNotice : TitleNotice
    {
        internal static readonly CLUpdateNotice Instance = new();

        /// <summary>Maximum length of the release notes shown on the page.</summary>
        const int NotesClip = 300;

        static readonly Color32 HeadingColor = new(255, 255, 255, 255);
        static readonly Color32 BodyColor = new(238, 238, 238, 255);
        static readonly Color32 NotesColor = new(206, 206, 206, 255);
        static readonly Color32 HintColor = new(200, 200, 200, 255);

        bool acknowledged;

        CLUpdateNotice() { }

        protected override string HostName => "-cl_update_notice";

        protected override float ContentWidth => 760f;

        protected override bool IsPending => Infra.UpdateCheck.Available && !acknowledged;

        protected override aBtn BuildContent()
        {
            Paragraph(Text(NoticeStrings.UpdateHeading), 19f, HeadingColor, height: 40f, border: true);
            Paragraph(string.Format(Text(NoticeStrings.UpdateBody), Infra.UpdateCheck.Latest, Infra.UpdateCheck.Current), 14f, BodyColor, height: 32f);

            string notes = Infra.UpdateCheck.Notes(null);
            if (!string.IsNullOrEmpty(notes))
            {
                Paragraph(Clip(notes, NotesClip), 13f, NotesColor);
            }

            // Same spacing as the other notices: an empty row keeps the buttons off the text above.
            Spacer(24f);
            aBtn open = Button("cl_update_notice_open", Text(NoticeStrings.UpdateOpen), 260f, 38f, () =>
            {
                Application.OpenURL(Infra.UpdateCheck.PageUrl);
                acknowledged = true;
                Close();
            });
            Button("cl_update_notice_later", Text(NoticeStrings.UpdateLater), 260f, 38f, () =>
            {
                acknowledged = true;
                Close();
            });
            Paragraph(Text(NoticeStrings.ErrorHint), 13f, HintColor, height: 32f, border: true, html: true);
            return open;
        }
    }
}
