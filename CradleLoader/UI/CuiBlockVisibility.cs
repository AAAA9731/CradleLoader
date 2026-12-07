using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using XX;

namespace CradleLoader.UI
{
    /// <summary>
    /// 块的显隐：拨行管理器里的 DsnMem.active（藏起来的块不占位置），同时把块里的按钮 hide()/bind()。
    /// 原版方向键导航跳过 hide() 过的按钮（aBtn.isActive 为 false），只停用 GameObject 的按钮照样走得到。
    /// </summary>
    internal static class CuiBlockVisibility
    {
        /// <summary>
        /// 有块被藏起来的面板。原版 Designer.bind()（窗口显示、ESC 菜单切回分类）把面板里的按钮全部重新 bind，
        /// 之后要由 <see cref="Patch_Designer_bind_CuiHidden"/> 再藏一遍。
        /// </summary>
        static readonly HashSet<Designer> hidingOwners = new HashSet<Designer>();

        /// <summary>
        /// 设 <paramref name="block"/> 的显隐，返回放它的面板（要重排行的那个）；状态没变、或面板的行管理器里没有这个块时返回 null。
        /// 按钮组按它在行里的载体块找；带数值框的滑条（addSliderCT）连数值框一起藏。
        /// </summary>
        /// <param name="block">要显示或隐藏的块。</param>
        /// <param name="visible"><c>true</c> 显示，<c>false</c> 隐藏（不占位置）。</param>
        /// <param name="window">块所在的窗口：找不到放块的面板时用它；它没在显示时放出来的按钮不 bind，等窗口显示时原版一起 bind。</param>
        internal static Designer Set(IDesignerBlock block, bool visible, Designer window)
        {
            Designer owner = OwnerOf(block) ?? window;
            DesignerRowMem row = owner != null ? owner.Row : null;
            DesignerRowMem.DsnMem mem = row != null ? MemoryOf(row, block) : null;
            if (mem == null || mem.active == visible)
            {
                return null;
            }

            DesignerRowMem.DsnMem setter = block is aBtnMeter meter && meter.Setter != null ? row.getBlockMemory(meter.Setter) : null;
            var buttons = new List<aBtn>();
            if (visible)
            {
                // 先启用再 bind（bind 要改皮肤）；面板里单独藏起来的块不放出来。
                mem.active = true;
                if (setter != null)
                {
                    setter.active = true;
                }

                // 外层面板还藏着时不 bind：按钮看不见却能被方向键选到；等外层面板显示时由它一起 bind。
                if ((window == null || window.isActive()) && AncestorsShown(owner, window))
                {
                    Collect(mem.Blk, buttons, onlyShown: true);
                    foreach (aBtn button in buttons)
                    {
                        button.bind();
                    }
                }
            }
            else
            {
                // 先 hide 再停用：hide 要改皮肤、放掉悬停和选中。
                Collect(mem.Blk, buttons, onlyShown: false);
                foreach (aBtn button in buttons)
                {
                    button.hide();
                }

                mem.active = false;
                if (setter != null)
                {
                    setter.active = false;
                }

                hidingOwners.Add(owner);
            }

            return owner;
        }

        /// <summary>原版 Designer.bind() 之后：<paramref name="designer"/> 里藏起来的块的按钮再 hide() 一遍。</summary>
        internal static void Rehide(Designer designer)
        {
            if (hidingOwners.Count == 0 || !hidingOwners.Contains(designer) || designer.Row == null)
            {
                return;
            }

            DesignerRowMem row = designer.Row;
            var buttons = new List<aBtn>();
            for (int i = 0; i < row.block_count; i++)
            {
                DesignerRowMem.DsnMem mem = row.ABlk[i];
                if (mem?.Blk != null && !mem.active)
                {
                    Collect(mem.Blk, buttons, onlyShown: false);
                }
            }

            foreach (aBtn button in buttons)
            {
                button.hide();
            }
        }

        /// <summary><paramref name="panel"/> 里方向键能选到的按钮，按放的先后；藏起来的块里的不算。</summary>
        internal static List<aBtn> Selectable(Designer panel)
        {
            var buttons = new List<aBtn>();
            Collect(panel, buttons, onlyShown: true);
            return buttons;
        }

        /// <summary>这些面板不再由 CUI 管显隐（绑定退订：窗口重建、拆掉，ESC 菜单换了分类）。</summary>
        internal static void Forget(IEnumerable<Designer> owners)
        {
            foreach (Designer owner in owners)
            {
                hidingOwners.Remove(owner);
            }
        }

        /// <summary>放这个块的面板：块挂在面板的行节点下面，往上找第一个 Designer（块自己可能就是子面板，所以从父节点找起）。</summary>
        static Designer OwnerOf(IDesignerBlock block)
        {
            Transform parent = block.getTransform()?.parent;
            return parent != null ? parent.GetComponentInParent<Designer>(true) : null;
        }

        /// <summary><paramref name="panel"/> 和它往外到 <paramref name="window"/> 为止的各层面板，在各自父面板的行里都没被藏起来。</summary>
        static bool AncestorsShown(Designer panel, Designer window)
        {
            // 层数上限只防万一出现环。
            for (int depth = 0; panel != null && panel != window && depth < 64; depth++)
            {
                Designer parent = OwnerOf(panel);
                if (parent == null)
                {
                    break;
                }

                DesignerRowMem.DsnMem mem = parent.Row != null ? parent.Row.getBlockMemory(panel) : null;
                if (mem != null && !mem.active)
                {
                    return false;
                }

                panel = parent;
            }

            return true;
        }

        static DesignerRowMem.DsnMem MemoryOf(DesignerRowMem row, IDesignerBlock block)
        {
            DesignerRowMem.DsnMem mem = row.getBlockMemory(block);
            if (mem != null || !(block is BtnContainer<aBtn> container))
            {
                return mem;
            }

            // 按钮组在行里登记的是载体块（ObjCarrierConBlockBtnContainer，滚动列表是 ScrollAppendBtnContainer），不是容器本身。
            for (int i = 0; i < row.block_count; i++)
            {
                IDesignerBlock each = row.ABlk[i]?.Blk;
                if ((each is ObjCarrierConBlockBtnContainer<aBtn> carrier && carrier.BCon == container)
                    || (each is ScrollAppendBtnContainer<aBtn> scroll && scroll.BCon == container))
                {
                    return row.ABlk[i];
                }
            }

            return null;
        }

        /// <summary>
        /// 块里方向键能选到的按钮。面板自己的 AddSelectableItems 只给直接放在里面的按钮，嵌套的面板、按钮组要逐块往里找；
        /// <paramref name="onlyShown"/> 时跳过面板里单独藏起来的块。
        /// </summary>
        static void Collect(IDesignerBlock block, List<aBtn> into, bool onlyShown)
        {
            if (!(block is Designer panel))
            {
                block.AddSelectableItems(into, only_front: false);
                return;
            }

            DesignerRowMem row = panel.Row;
            if (row == null)
            {
                return;
            }

            for (int i = 0; i < row.block_count; i++)
            {
                DesignerRowMem.DsnMem mem = row.ABlk[i];
                if (mem?.Blk != null && (mem.active || !onlyShown))
                {
                    Collect(mem.Blk, into, onlyShown);
                }
            }
        }
    }

    /// <summary>原版 Designer.bind() 会把藏起来的块里的按钮也重新 bind，方向键能走进看不见的块：bind 完再藏一遍。</summary>
    [HarmonyPatch(typeof(Designer), nameof(Designer.bind))]
    internal static class Patch_Designer_bind_CuiHidden
    {
        [HarmonyPostfix]
        private static void Postfix(Designer __instance) => CuiBlockVisibility.Rehide(__instance);
    }
}
