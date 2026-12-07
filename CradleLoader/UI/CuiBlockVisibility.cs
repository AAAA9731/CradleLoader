using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using XX;

namespace CradleLoader.UI
{
    /// <summary>
    /// Block visibility: toggles DsnMem.active in the row manager (a hidden block takes no space) and hide()/bind()s the buttons in the block.
    /// The game's arrow-key navigation skips hide()n buttons (aBtn.isActive is false); buttons whose GameObject is merely deactivated are still reachable.
    /// </summary>
    internal static class CuiBlockVisibility
    {
        /// <summary>
        /// Panels with hidden blocks. The game's Designer.bind() (window shown, ESC menu switching back to a category) rebinds every button in the panel,
        /// so <see cref="Patch_Designer_bind_CuiHidden"/> hides them again afterwards.
        /// </summary>
        static readonly HashSet<Designer> hidingOwners = new HashSet<Designer>();

        /// <summary>
        /// Sets the visibility of <paramref name="block"/> and returns the panel holding it (the one to relay out); returns null if the state did not change or the panel's row manager does not hold this block.
        /// A button group is found by its carrier block in the row; a slider with a value box (addSliderCT) is hidden together with the value box.
        /// </summary>
        /// <param name="block">The block to show or hide.</param>
        /// <param name="visible"><c>true</c> to show, <c>false</c> to hide (takes no space).</param>
        /// <param name="window">The block's window: used when the panel holding the block cannot be found; if it is not shown, the revealed buttons are not bound, and the game binds them together when the window shows.</param>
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
                // Enable first, then bind (bind changes the skin); blocks hidden individually inside the panel stay hidden.
                mem.active = true;
                if (setter != null)
                {
                    setter.active = true;
                }

                // Do not bind while an outer panel is still hidden: the buttons would be invisible yet selectable with arrow keys; the outer panel binds them together when it shows.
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
                // hide first, then deactivate: hide changes the skin and drops hover and selection.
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

        /// <summary>After the game's Designer.bind(): hide() the buttons of the hidden blocks in <paramref name="designer"/> again.</summary>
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

        /// <summary>Buttons in <paramref name="panel"/> reachable by arrow keys, in placement order; those in hidden blocks do not count.</summary>
        internal static List<aBtn> Selectable(Designer panel)
        {
            var buttons = new List<aBtn>();
            Collect(panel, buttons, onlyShown: true);
            return buttons;
        }

        /// <summary>These panels are no longer under CUI visibility control (bindings unsubscribed: window rebuilt or torn down, ESC menu switched category).</summary>
        internal static void Forget(IEnumerable<Designer> owners)
        {
            foreach (Designer owner in owners)
            {
                hidingOwners.Remove(owner);
            }
        }

        /// <summary>The panel holding this block: the block sits under the panel's row node, so walk up to the first Designer (the block itself may be a sub-panel, so start from the parent).</summary>
        static Designer OwnerOf(IDesignerBlock block)
        {
            Transform parent = block.getTransform()?.parent;
            return parent != null ? parent.GetComponentInParent<Designer>(true) : null;
        }

        /// <summary>Whether <paramref name="panel"/> and each enclosing panel up to <paramref name="window"/> are not hidden in their parent panel's rows.</summary>
        static bool AncestorsShown(Designer panel, Designer window)
        {
            // The depth limit only guards against an unexpected cycle.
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

            // A button group is registered in the row as its carrier block (ObjCarrierConBlockBtnContainer, or ScrollAppendBtnContainer for scroll lists), not the container itself.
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
        /// Buttons in the block reachable by arrow keys. A panel's own AddSelectableItems only gives buttons placed directly in it, so nested panels and button groups are searched block by block;
        /// with <paramref name="onlyShown"/>, blocks hidden individually inside the panel are skipped.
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

    /// <summary>The game's Designer.bind() rebinds buttons in hidden blocks too, letting arrow keys enter invisible blocks: hide them again after bind.</summary>
    [HarmonyPatch(typeof(Designer), nameof(Designer.bind))]
    internal static class Patch_Designer_bind_CuiHidden
    {
        [HarmonyPostfix]
        private static void Postfix(Designer __instance) => CuiBlockVisibility.Rehide(__instance);
    }
}
