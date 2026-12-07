using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using XX;
using CradleLoader.Loader;
using CradleLoader.Loader.Packages;

namespace CradleLoader.Title
{
    /// <summary>
    /// Title-screen notice "These mods failed to load": lists the mod packages that did not load this run, one row each as "mod name: short reason"
    /// (invalid manifest, cannot load (circular dependency), missing dependency, unpack or generation error, ...).
    /// Shows once per launch while there are failures; after confirming it does not show again this run. Failed packages are also marked "Not loaded" in the mod manager, with the English text on hover.
    /// </summary>
    internal sealed class CLModLoadNotice : TitleNotice
    {
        internal static readonly CLModLoadNotice Instance = new();

        /// <summary>Maximum number of rows; the rest are summarized as "N more".</summary>
        const int MaxLines = 8;

        const int LineClip = 90;

        static readonly Color32 HeadingColor = new(255, 255, 255, 255);
        static readonly Color32 LineColor = new(206, 206, 206, 255);
        static readonly Color32 MoreColor = new(178, 178, 178, 255);
        static readonly Color32 DetailsColor = new(150, 150, 150, 255);
        static readonly Color32 HintColor = new(200, 200, 200, 255);

        bool acknowledged;

        CLModLoadNotice() { }

        protected override string HostName => "-cl_mod_load_notice";

        protected override float ContentWidth => 760f;

        protected override bool IsPending => !acknowledged && ModPackageRegistry.All.Any(CLManagementUI.HasProblem);

        protected override aBtn BuildContent()
        {
            List<ModPackage> failed = ModPackageRegistry.All.Where(CLManagementUI.HasProblem).ToList();
            int shown = Mathf.Min(failed.Count, MaxLines);

            Paragraph(Text(NoticeStrings.ModLoadHeading), 19f, HeadingColor, height: 40f, border: true);
            for (int i = 0; i < shown; i++)
            {
                string line = string.Format(Text(NoticeStrings.ModLoadLine), failed[i].Name, Reason(failed[i]));
                Paragraph("· " + Clip(line, LineClip), 13f, LineColor, height: 26f);
            }

            if (failed.Count > shown)
            {
                Paragraph(string.Format(Text(NoticeStrings.ModLoadMore), failed.Count - shown), 13f, MoreColor, height: 24f);
            }

            Paragraph(Text(NoticeStrings.ModLoadDetails), 12f, DetailsColor, height: 40f);

            // Rows have no spacing and the button is taller than its nominal height; an empty row keeps the button off the text above.
            Spacer(24f);
            aBtn confirm = Button("cl_mod_load_notice_confirm", Text(NoticeStrings.ErrorConfirm), 260f, 38f, () =>
            {
                acknowledged = true;
                Close();
            });
            Paragraph(Text(NoticeStrings.ErrorHint), 13f, HintColor, height: 32f, border: true, html: true);
            return confirm;
        }

        /// <summary>Localized one-line reason by failure kind; shows the other package's name when one is involved.</summary>
        static string Reason(ModPackage package)
        {
            string subject = package.ProblemSubject == null ? null : ModPackageRegistry.Find(package.ProblemSubject)?.Name ?? package.ProblemSubject;
            return package.ProblemKind switch
            {
                ModProblemKind.Manifest => Text(NoticeStrings.ModLoadManifest),
                ModProblemKind.IdConflict => string.Format(Text(NoticeStrings.ModLoadIdConflict), subject),
                ModProblemKind.Cycle => Text(NoticeStrings.ModLoadCycle),
                ModProblemKind.Install => Text(NoticeStrings.ModLoadInstall),
                ModProblemKind.MissingDependency => string.Format(Text(NoticeStrings.ModLoadMissingDependency), subject),
                ModProblemKind.DependencyVersion => string.Format(Text(NoticeStrings.ModLoadDependencyVersion), subject),
                ModProblemKind.DependencyNotLoaded => string.Format(Text(NoticeStrings.ModLoadDependencyNotLoaded), subject),
                _ => Text(NoticeStrings.ModLoadOther),
            };
        }
    }
}
