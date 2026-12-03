using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using XX;
using CradleLoader.Loader;
using CradleLoader.Loader.Packages;

namespace CradleLoader.Title
{
    /// <summary>
    /// 标题画面的"以下模组加载失败"告知页：列出本次没加载成功的模组包，每行"模组名：一句原因"
    /// （清单有误、无法加载（循环依赖）、缺少依赖、解包或生成出错……）。
    /// 有失败就每次启动弹一次，确认后本次不再弹。失败的包在模组管理页同样标"未加载"，悬停可看英文原文。
    /// </summary>
    internal sealed class CLModLoadNotice : TitleNotice
    {
        internal static readonly CLModLoadNotice Instance = new();

        /// <summary>最多列几条；再多归到"另有 N 个"。</summary>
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

            // 行间没有间距，按钮实际高度又比标称值大，空一行防止按钮顶到上一行文字。
            Spacer(24f);
            aBtn confirm = Button("cl_mod_load_notice_confirm", Text(NoticeStrings.ErrorConfirm), 260f, 38f, () =>
            {
                acknowledged = true;
                Close();
            });
            Paragraph(Text(NoticeStrings.ErrorHint), 13f, HintColor, height: 32f, border: true, html: true);
            return confirm;
        }

        /// <summary>按原因分类给出本地化的一句话；涉及别的包时显示它的名字。</summary>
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
