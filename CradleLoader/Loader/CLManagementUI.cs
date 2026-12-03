using System;
using System.Collections.Generic;
using System.IO;
using nel;
using CradleLoader.Localization;
using UnityEngine;
using XX;
using CradleLoader.UI;
using CradleLoader.Title;
using CradleLoader.Loader.Packages;

namespace CradleLoader.Loader
{
    /// <summary>标题菜单"设置"按钮后的"CradleLoader"模组管理页：列出 <c>Mods/</c> 下各模组包的启停状态并可切换。启停改动只缓存在内存里，点"确定"才改名落盘并重启游戏；"取消"始终无条件放弃改动。</summary>
    internal static class CLManagementUI
    {
        /// <summary>按钮键沿用原版 <c>&amp;&amp;键</c> 写法，原版按钮经 <c>TX.getTX</c> 查表，由 <see cref="Localization.Patch.Patch_TX_getTX"/> 按当前语言给出产品名（中文为"摇篮模组"）。</summary>
        const string ButtonName = "&&" + CLStrings.NameKey;

        /// <summary>页面自身的操作提示行。每次用时现拼——玩家随时可能在标题画面换语言。</summary>
        static string PageHint =>
            $"{KeyHint.Submit} {ModManagerStrings.Text(ModManagerStrings.CmdSubmit)}"
            + $"    {KeyHint.Cancel} {ModManagerStrings.Text(ModManagerStrings.CmdCancel)}";

        /// <summary>确认窗弹着时的操作提示行：此刻取消键的含义是"退回列表"。</summary>
        static string PromptHint =>
            $"{KeyHint.Cancel} {ModManagerStrings.Text(ModManagerStrings.CmdBack)}";

        const float WindowW = 500f;
        const float WindowH = 320f; // 视口高度，比内容矮，靠滚动查看

        /// <summary>同族内每个 <c>Create</c> 之间的 z 间隔；默认值会导致相邻窗口在 z 上打平，拉开到 0.05 让三层各自分明。</summary>
        const float DesignerSlipZ = 0.05f;

        static readonly Color32 TitleColor = new Color32(56, 56, 56, 255);

        static GameObject host;
        static UiBoxDesignerFamily family;
        static UiBoxDesigner designer;
        static bool isOpen;

        /// <summary>本次打开页面期间缓存的启停改动，按模组包对象（引用相等）记；只记与包现状不同的项，<c>Count == 0</c> 即无待应用改动。</summary>
        static readonly Dictionary<ModPackage, bool> pending = new Dictionary<ModPackage, bool>();

        /// <summary>上一次启停失败的原因，按模组包对象记。</summary>
        static readonly Dictionary<ModPackage, string> lastErrors = new Dictionary<ModPackage, string>();

        /// <summary>一条模组行：它在行管理器里的显隐开关，以及这一行代表的模组包。</summary>
        readonly struct ModRow
        {
            internal ModRow(DesignerRowMem.DsnMem mem, ModPackage package)
            {
                Mem = mem;
                Package = package;
            }

            internal DesignerRowMem.DsnMem Mem { get; }

            internal ModPackage Package { get; }
        }

        /// <summary>本次 <see cref="Rebuild"/> 画出来的模组行，供 <see cref="Filter"/> 收放。</summary>
        static readonly List<ModRow> rowMems = new List<ModRow>();

        /// <summary>列表上方那条搜索栏。栏本身的画法与设置界面那条共用，见 <see cref="CLSearchRow"/>。</summary>
        static readonly CLSearchRow search = new CLSearchRow(
            "plrs:manager:search", UI.SearchStrings.HintMods, Filter);

        /// <summary>必须在 Plugin.Start() 最开始调用，赶在其它模组注册按钮之前占住"设置"后面的位置。</summary>
        internal static void RegisterButton()
        {
            ModManagerStrings.Register();

            CLAPI.MainMenu.AllocateButtonState(ButtonName);
            CLAPI.MainMenu.SetWindowOpenChecker(ButtonName, () => isOpen);
            CLAPI.MainMenu.Escaped += key =>
            {
                if (key != MainMenuAPI.ResolveKey(ButtonName))
                {
                    return;
                }

                // 确认窗弹着时 ESC 只作用于确认窗本身，不越过它去关页面。
                if (CLRestartPrompt.IsOpen)
                {
                    DismissRestartPrompt();
                    return;
                }

                // 取消键 == 底部的"取消"按钮：无条件放弃。
                CancelAll();
            };

            CLAPI.MainMenu.AddButton(ButtonName, _ =>
            {
                // 文案在点击时（而非注册时）写入，跟随玩家可能已切换的语言；放在 EnterButtonState 之前避免多余重建。
                ApplyCommandButtons();
                CLAPI.MainMenu.EnterButtonState(ButtonName);
                Open();
                return true;
            }, insertIndex: 3);
        }

        /// <summary>按当前语言写入底部确定/取消两个按钮的文案与回调。</summary>
        static void ApplyCommandButtons()
        {
            CLAPI.MainMenu.SetCommandButton(
                ButtonName, submit: true, ModManagerStrings.Text(ModManagerStrings.CmdSubmit), _ =>
                {
                    RequestApply();
                    return true;
                });

            CLAPI.MainMenu.SetCommandButton(
                ButtonName, submit: false, ModManagerStrings.Text(ModManagerStrings.CmdCancel), _ =>
                {
                    CancelAll();
                    return true;
                });

            CLAPI.MainMenu.SetOperationHint(ButtonName, PageHint);
        }

        static void Open()
        {
            if (host == null)
            {
                host = new GameObject("CradleLoader.ModuleManager");
                UnityEngine.Object.DontDestroyOnLoad(host);
                // 提到盖住标题画面常驻 UI 的层级，否则版本号文本会糊在面板上（同 UiDepth 用于 PUI 窗口）。
                IN.setZ(host.transform, UiDepth.Window);
                family = host.AddComponent<UiBoxDesignerFamily>();
                family.slip_z = DesignerSlipZ; // 必须赶在下面这些 Create 之前设
                designer = family.Create(
                    "CLModuleManager", 0f, 0f, WindowW, WindowH,
                    -1, 30f, UiBoxDesignerFamily.MASKTYPE.BOX);
                designer.use_scroll = true;
                designer.getBox().frametype = UiBox.FRAMETYPE.MAIN;

                // 建在主面板之后才会画在其上层；初始隐藏，首次悬停模组行时才亮起。
                CLModDetailPopup.Ensure(family, designer);

                // 最后建，拿到这一族最靠前的 z，盖住主面板和详情浮窗。
                CLRestartPrompt.Ensure(family);
            }

            // 每次打开都从磁盘现状重新开始缓存，不继承上次被放弃的改动。
            pending.Clear();
            lastErrors.Clear();

            // 按钮条的显隐恢复留给这里的 ApplyCommandButtons（而非 Close），避免关闭前一帧闪现。

            Rebuild();
            family.activate();
            isOpen = true;
        }

        /// <summary>底部"确定"：有缓存改动就弹确认窗，否则直接关页面。</summary>
        static void RequestApply()
        {
            if (pending.Count == 0)
            {
                Close();
                return;
            }

            ShowRestartPrompt();
        }

        /// <summary>底部"取消"（以及取消键）：无条件放弃本次全部改动并关页面，不反问。</summary>
        static void CancelAll()
        {
            pending.Clear();
            lastErrors.Clear();
            Close();
        }

        static void Close()
        {
            CLRestartPrompt.Hide();
            // 搜索留到下次打开会让玩家对着半过滤的列表发懵；须在 deactivate 前做，控件还得活着。
            search.Reset();
            // 须先清掉浮窗记住的当前项，否则下次 Open 的 Rebuild 会抢在主面板之前点亮它。
            CLModDetailPopup.Reset();
            family?.deactivate();
            isOpen = false;
            // 不手动调用 ReturnToTop：每帧的 SetWindowOpenChecker 探测会在 isOpen 变 false 后自动归位。
        }

        static void Rebuild()
        {
            designer.Clear();
            designer.init();
            rowMems.Clear();

            // 包列表在本次启动扫描登记好且对象稳定（改名后就地更新），不再重扫磁盘；列表与浮窗共用同一份。
            IReadOnlyList<ModPackage> packages = ModPackageRegistry.All;
            BuildContent(designer, packages);

            // 重建后搜索过滤需要重新过一遍；不走 search.Apply()，避免重复刷新状态文字。
            Filter(search.Query);

            // 重建后按钮全是新实例，旧悬停状态失效，主动刷新一次浮窗内容。
            CLModDetailPopup.Refresh(packages, TargetEnabled, lastErrors);
        }

        /// <summary>按查询串收放模组行，返回命中条数。刻意不重建页面（会打断玩家正在输入的搜索框），只就地拨显隐。</summary>
        static int Filter(string query)
        {
            if (designer == null)
            {
                return 0;
            }

            string[] tokens = UI.SearchQuery.Tokenize(query);
            int matched = 0;

            try
            {
                foreach (ModRow row in rowMems)
                {
                    ModPackage package = row.Package;

                    // 匹配文件名、Name、Id、作者、简介。
                    bool hit = UI.SearchQuery.MatchesAny(
                        tokens, Path.GetFileName(package.SourcePath),
                        package.Name, package.Id, package.Author, package.Description);

                    if (hit)
                    {
                        matched++;
                    }

                    CLSearchRow.SetVisible(row.Mem, hit);
                }

                designer.rowRemakeCheck(force: true);
            }
            catch (Exception e)
            {
                // 从输入框回调里跑，异常不能顺手掀掉整个管理页；最坏是列表停在半过滤状态。
                CLAPI.Errors.Report(e, "filtering the mod manager list");
                Plugin.Logger.LogError($"[CradleLoader] Failed to apply the mod manager search filter \"{query}\".");
            }

            return matched;
        }

        // ================== 启停改动的缓存与应用 ==================

        /// <summary>玩家期望的启停状态：有缓存改动就用缓存值，否则就是包现状。</summary>
        static bool TargetEnabled(ModPackage package)
        {
            return pending.TryGetValue(package, out bool target) ? target : package.Enabled;
        }

        /// <summary>翻转一个包的期望状态；翻回包现状时把这条改动从缓存里撤销掉。</summary>
        static void Toggle(ModPackage package)
        {
            bool target = !TargetEnabled(package);
            if (target == package.Enabled)
            {
                pending.Remove(package);
            }
            else
            {
                pending[package] = target;
            }

            // 上一轮失败提示只对那次操作有意义，重新改动后应消失。
            lastErrors.Remove(package);
        }

        static void ShowRestartPrompt()
        {
            // 确认窗弹出期间收起主列表：同族窗口没有遮挡关系，否则鼠标仍能点到下面的按钮。
            CLModDetailPopup.Reset();
            designer.deactivate();
            SetPageChromeVisible(false);

            CLRestartPrompt.Show(
                string.Format(ModManagerStrings.Text(ModManagerStrings.PromptMessage), pending.Count),
                ConfirmRestartPrompt,
                DismissRestartPrompt);
        }

        /// <summary>确认窗"确定"：把缓存的改动落到磁盘，成功就关页面并退出游戏。</summary>
        static void ConfirmRestartPrompt()
        {
            if (!ApplyPending())
            {
                // 有改名失败的：不能吞掉错误退出游戏，退回列表把失败原因展示出来，让玩家能重试。
                BackToList();
                return;
            }

            Close();
            CLAPI.MainMenu.QuitGame();
        }

        /// <summary>确认窗"取消"：只收起确认窗、退回列表，缓存的改动原样留着（放弃改动是底部"取消"按钮的职责）。</summary>
        static void DismissRestartPrompt()
        {
            BackToList();
        }

        /// <summary>收起确认窗、把主列表和底部按钮条放回来。</summary>
        static void BackToList()
        {
            CLRestartPrompt.Hide();
            SetPageChromeVisible(true);
            // 先重建再 activate：Clear() 会触发尺寸归零动画，面板已亮着时做会先塌一下再撑开。
            Rebuild();
            designer.activate();
        }

        /// <summary>切换页面自身外壳（确定/取消按钮条与提示行）的显隐；确认窗弹出期间要收起，避免两对按钮并排混淆。</summary>
        static void SetPageChromeVisible(bool visible)
        {
            CLAPI.MainMenu.SetCommandButtonVisible(ButtonName, submit: true, visible);
            CLAPI.MainMenu.SetCommandButtonVisible(ButtonName, submit: false, visible);
            CLAPI.MainMenu.SetOperationHint(ButtonName, visible ? PageHint : PromptHint);
        }

        /// <summary>把缓存的改动逐条落到磁盘，之后 <see cref="pending"/> 里只剩改名失败的项；返回是否全部应用完毕。</summary>
        static bool ApplyPending()
        {
            // 包对象在本次启动内稳定，直接按缓存逐个落盘，不再重扫磁盘。
            foreach (ModPackage package in new List<ModPackage>(pending.Keys))
            {
                bool target = pending[package];

                // 包已被外部删改：留在缓存里只会让确认窗反复弹，记日志后直接丢掉。
                if (!File.Exists(package.SourcePath) && !Directory.Exists(package.SourcePath))
                {
                    lastErrors.Remove(package);
                    pending.Remove(package);
                    Plugin.Logger.LogWarning($"[CradleLoader] Mod package \"{package.Name}\" is no longer in the Mods folder; skipping its enable/disable change.");
                    continue;
                }

                if (ModPackageScanner.SetEnabled(package, target, out string error))
                {
                    lastErrors.Remove(package);
                    pending.Remove(package);
                }
                else
                {
                    // 改名失败的留在 pending 里，回到列表后玩家可以重试。
                    lastErrors[package] = error;
                }
            }

            return pending.Count == 0;
        }

        static void BuildContent(UiBoxDesigner box, IReadOnlyList<ModPackage> packages)
        {
            Logo(box);
            Title(box, ModManagerStrings.Text(ModManagerStrings.Title));
            HrGap(box, 6f, 6f);

            Section(box, ModManagerStrings.Text(ModManagerStrings.SectionMods));

            if (packages.Count == 0)
            {
                Muted(box, ModManagerStrings.Text(ModManagerStrings.Empty));
            }
            else
            {
                // 一个模组包都没有时不画搜索栏，摆一个搜不出东西的框只是碍事。
                search.Build(box);

                foreach (ModPackage package in packages)
                {
                    bool target = TargetEnabled(package);
                    string prefix = target ? "[✓] " : "[ ] ";
                    string dirtyMark = target != package.Enabled ? "  *" : "";
                    lastErrors.TryGetValue(package, out string error);
                    string problemMark = HasProblem(package) ? ModManagerStrings.Text(ModManagerStrings.RowProblem) : "";
                    aBtnNel rowButton = box.addButtonT<aBtnNel>(new DsnDataButton
                    {
                        name = Path.GetFileName(package.SourcePath),
                        title = prefix + Headline(package) + dirtyMark
                                + (error != null ? ModManagerStrings.Text(ModManagerStrings.RowFailed) : "")
                                + problemMark,
                        w = box.use_w,
                        h = 26f,
                        fnClick = _ =>
                        {
                            Toggle(package);
                            Rebuild();
                            return true;
                        },
                        fnHover = button =>
                        {
                            lastErrors.TryGetValue(package, out string hoverError);
                            CLModDetailPopup.Show(button, package, TargetEnabled(package), hoverError);
                            return true;
                        }
                    });

                    // 登记这一行的显隐开关；搜索过滤就是拨它，而不是重建页面（理由见 Filter）。
                    rowMems.Add(new ModRow(box.getRowManager().getBlockMemory(rowButton), package));
                }
            }

            if (pending.Count > 0)
            {
                Muted(box, string.Format(
                    ModManagerStrings.Text(ModManagerStrings.PendingNote), pending.Count));
            }

            HrGap(box, 6f, 6f);
        }

        /// <summary>页面最上方居中的 CradleLoader logo；图片取不到就整行跳过。换算交给 <see cref="UI.PuiImage.Assign"/>，与 PUI 的 Image 元素共用实现。</summary>
        static void Logo(UiBoxDesigner box)
        {
            MImage image = CLBrandImages.Logo;
            if (image == null)
            {
                return;
            }

            const float sheight = 72f;
            var data = new DsnDataImg
            {
                name = "logo",
                swidth = box.use_w,
                sheight = sheight,
            };
            UI.PuiImage.Assign(data, image, 0f, 0f, 1f, 1f, sheight, sheight, 1f);

            box.addImg(data);
            box.Br();
        }

        // 标题：整行居中、字号加大。
        static void Title(UiBoxDesigner box, string text)
        {
            const float sheight = 30f;
            box.addP(new DsnDataP(text, false)
            {
                swidth = box.use_w,
                sheight = sheight,
                size = 20f,
                alignx = ALIGN.CENTER,
                TxCol = TitleColor,
            });
            box.Br();
        }

        // 分区小标题：整行底色条 + 不透明文字，保证在任意面板背景上都看得清。
        static void Section(UiBoxDesigner box, string text)
        {
            const float sheight = 24f;
            box.addP(new DsnDataP(text, false)
            {
                swidth = box.use_w,
                sheight = sheight,
                size = 16f,
                radius = 4f,
                TxCol = TitleColor,
                text_margin_x = 12f,
            });
            box.Br();
        }

        /// <summary>标题行与详情浮窗共用的标题：展示名，有版本号时后缀 <c>  v版本</c>。</summary>
        internal static string Headline(ModPackage package)
        {
            return package.Version == null ? package.Name : $"{package.Name}  v{package.Version}";
        }

        /// <summary>本次启动没加载上、需要向玩家说明原因的状态；单纯禁用不算，那是玩家自己关的。</summary>
        internal static bool HasProblem(ModPackage package)
        {
            return package.State is ModPackageState.Invalid or ModPackageState.Unsupported
                or ModPackageState.Failed or ModPackageState.NotLoaded;
        }

        // 只读说明文字：缩进 + 淡底色条，和分区标题、可交互勾选行区分层级。
        static void Muted(UiBoxDesigner box, string text)
        {
            const float sheight = 20f;
            box.addP(new DsnDataP(text, false)
            {
                swidth = box.use_w,
                sheight = sheight,
                size = 13f,
                radius = 3f,
                TxCol = TitleColor,
                text_margin_x = 18f,
            });
            box.Br();
        }

        // 一条分隔线，上下各留一段空白。
        static void HrGap(UiBoxDesigner box, float marginT, float marginB, float widthRatio = 0.94f)
        {
            box.Hr(widthRatio, marginT, marginB);
        }
    }
}
