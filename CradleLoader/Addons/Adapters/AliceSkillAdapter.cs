using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using nel;
using CradleLoader.API;
using CradleLoader.Addons.Authoring;
using CradleLoader.Addons.Catalog;
using CradleLoader.Addons.Definitions;
using CradleLoader.Addons.Runtime;

namespace CradleLoader.Addons.Adapters
{
    /// <summary>
    /// 技能（原版 PrSkill 与技能书物品）的目录与 UI 镜像：只负责把定义投影成原版对象、把原版状态
    /// 同步回 <see cref="FacetRuntime"/>。玩法状态与效果本身归 FacetRuntime。
    /// </summary>
    internal sealed class AliceSkillAdapter
    {
        private const int DefaultSkillBookIcon = 18;

        private readonly AddonCatalog catalog;
        private readonly FacetRuntime runtime;

        private readonly Dictionary<string, SkillBinding> skills =
            new Dictionary<string, SkillBinding>(StringComparer.Ordinal);

        /// <summary>正在收回调的绑定数；降到 0 时退订 <c>SkillChanged</c>。</summary>
        private int watchedCount;

        private readonly Dictionary<string, string> skillIdsByBookKey =
            new Dictionary<string, string>(StringComparer.Ordinal);


        internal AliceSkillAdapter(AddonCatalog catalog, FacetRuntime runtime)
        {
            this.catalog = catalog;
            this.runtime = runtime;
        }

        internal void InstallSkills()
        {
            Dictionary<string, PrSkill> dictionary = SkillManager.getSkillDictionary();
            if (dictionary == null)
            {
                return;
            }

            DropStaleBindings(dictionary);

            // 先按当前目录投影原版技能，再安装自定义技能：这样首次安装新建的 PrSkill
            // 不会被当成原版内容镜像进目录。
            NativeSkillProjection projection = ProjectNativeSkills(dictionary);
            InstallCustomSkills(dictionary);

            PublishVirtualBooks(projection.VirtualBooks);
            catalog.ReplaceNativeSkills(projection.Skills);
            ApplySavedState();
        }

        internal void ObserveSkills(bool persist)
        {
            foreach (SkillBinding binding in skills.Values)
            {
                runtime.SyncSkill(binding.Definition.Id, binding.Skill.visible, binding.Skill.enabled, persist);
            }
        }

        internal void ApplySavedState()
        {
            foreach (SkillBinding binding in skills.Values)
            {
                binding.Skill.visible = runtime.IsObtained(binding.Definition.Id);
                binding.Skill.enabled = binding.Skill.visible && runtime.IsEnabled(binding.Definition.Id);
                runtime.SyncSkill(binding.Definition.Id, binding.Skill.visible, binding.Skill.enabled, false);
            }
        }

        internal bool SetSkillEnabled(string id, bool enabled)
        {
            // 原版 PrSkill 的启用/获得要取玩家对象，标题画面没有，这时不能动。
            if (API.GameBinding.Player == null)
            {
                return false;
            }

            if (!skills.TryGetValue(id, out SkillBinding binding) || !binding.Skill.visible)
            {
                return false;
            }

            // 原版改启用后要重算技能连接：事件 ENABLESKILL 写完立即 resetSkillConnection（NelM2DEventListener.cs:454–455），
            // 菜单则在退出编辑时 resetSkillConnectionWhole（UiSkillManageBox.cs:176–186）。这里和 CLGameSkillsAPI.SetEnabled 一样当场重算。
            // 写入和重算包在 SkillStateWatch 里：否则 enabled 的 setter 退出时就派发 SkillChanged，早于重算，与 SkillChangedEventArgs 的约定不符。
            SkillStateWatch.Instance.Enter();
            try
            {
                binding.Skill.enabled = enabled;
                M2PrSkill.resetSkillConnectionWhole();
            }
            finally
            {
                SkillStateWatch.Instance.Exit();
            }

            ObserveSkills(true);
            return true;
        }

        internal bool SetSkillObtained(string id, bool obtained)
        {
            // 原版 PrSkill.Obtain/ReleaseObtain 要取玩家对象，标题画面没有，这时不能动。
            if (API.GameBinding.Player == null)
            {
                return false;
            }

            if (!skills.TryGetValue(id, out SkillBinding binding))
            {
                return false;
            }

            if (obtained)
            {
                binding.Skill.Obtain(false);
            }
            else
            {
                binding.Skill.ReleaseObtain();
            }

            ObserveSkills(true);
            return binding.Skill.visible == obtained;
        }

        /// <summary>
        /// 使用自定义技能书：解锁对应技能，原版返回码为 1（已消费）；已经学过的书不消费，返回 0。
        /// 探测（菜单查能不能用）只报告结果、不改状态：没学过返回 1，学过返回 0。
        /// </summary>
        internal bool TryUseSkillBook(string nativeKey, bool probe, out int result)
        {
            result = 0;
            if (!skillIdsByBookKey.TryGetValue(nativeKey, out string id))
            {
                return false;
            }

            bool learned = skills.TryGetValue(id, out SkillBinding binding) && binding.Skill.visible;
            if (probe)
            {
                result = learned ? 0 : 1;
                return true;
            }

            if (learned)
            {
                result = 0;
                return true;
            }

            runtime.SyncSkill(id, true, true, true);
            if (skills.TryGetValue(id, out binding))
            {
                binding.Skill.Obtain(false);
            }

            result = 1;
            return true;
        }

        internal string SkillTitle(PrSkill skill, bool description)
        {
            SkillBinding binding = skills.Values.FirstOrDefault(x => ReferenceEquals(x.Skill, skill));
            if (binding == null)
            {
                return null;
            }

            return AdapterText.Resolve(
                description ? binding.Definition.DescriptionKey : binding.Definition.TitleKey,
                binding.Definition.Id);
        }

        /// <summary>
        /// <c>SkillManager.writeBinaryTo</c> 只写 visible 或 first_visible 的技能 id，自定义技能不在原版技能表里，写盘期间先隐藏，写完由 <see cref="RestoreCustomSkills"/> 恢复。
        /// </summary>
        internal List<SkillSerializationState> SuppressCustomSkills()
        {
            var states = new List<SkillSerializationState>(skills.Count);
            foreach (SkillBinding binding in skills.Values)
            {
                states.Add(new SkillSerializationState(binding.Skill));
                binding.Skill.visible = false;
                binding.Skill.first_visible = false;
            }

            return states;
        }

        internal void RestoreCustomSkills(IEnumerable<SkillSerializationState> states)
        {
            if (states == null)
            {
                return;
            }

            foreach (SkillSerializationState state in states)
            {
                state.Restore();
            }
        }

        /// <summary>
        /// 原版菜单、事件指令、技能书改变自定义技能的获得、移除或开关后，把状态记进 Addons 存档。
        /// 新游戏或读档时不会收到这个回调，那时由 <see cref="ApplySavedState"/> 同步。
        /// </summary>
        private void Watch(SkillBinding binding)
        {
            if (binding.Watched)
            {
                return;
            }

            binding.Watched = true;
            if (watchedCount++ == 0)
            {
                CLAPI.Game.Callbacks.SkillChanged += OnSkillChanged;
            }
        }

        private void Unwatch(SkillBinding binding)
        {
            if (!binding.Watched)
            {
                return;
            }

            binding.Watched = false;
            if (--watchedCount == 0)
            {
                CLAPI.Game.Callbacks.SkillChanged -= OnSkillChanged;
            }
        }

        /// <summary>
        /// <c>SkillChanged</c> 是全部技能共用的静态事件：只认自己绑定的技能的获得/启用变化（操作方式变化不算）。
        /// 事件在原版写技能的调用栈里同步发，记存档的活排到 CradleLoader 的下一次每帧派发再做。
        /// </summary>
        private void OnSkillChanged(object sender, SkillChangedEventArgs data)
        {
            if (data.WasObtained == data.IsObtained && data.WasEnabled == data.IsEnabled)
            {
                return;
            }

            foreach (SkillBinding binding in skills.Values)
            {
                if (binding.Watched && ReferenceEquals(binding.Skill, data.Skill))
                {
                    Infra.CallbackRuntime.Enqueue(() => ObserveSkills(true));
                    return;
                }
            }
        }

        /// <summary>原版重跑 initScript 后旧对象作废；重新安装前先丢掉指向它们的绑定。</summary>
        private void DropStaleBindings(IReadOnlyDictionary<string, PrSkill> dictionary)
        {
            string[] stale = skills
                .Where(x => !dictionary.TryGetValue(x.Value.Skill.key, out PrSkill current)
                    || !ReferenceEquals(current, x.Value.Skill)
                    || !ReferenceEquals(NelItem.GetById(x.Value.Book.key, true), x.Value.Book))
                .Select(x => x.Key)
                .ToArray();
            foreach (string id in stale)
            {
                Unwatch(skills[id]);
                skillIdsByBookKey.Remove(skills[id].Book.key);
                skills.Remove(id);
            }
        }

        /// <summary>没有实体技能书的原版技能仍要有物品身份，因此一并投影出虚拟技能书。</summary>
        private NativeSkillProjection ProjectNativeSkills(Dictionary<string, PrSkill> dictionary)
        {
            var native = new List<NativeSkillDescriptor>();
            var virtualBooks = new List<NativeItemDescriptor>();
            foreach (KeyValuePair<string, PrSkill> entry in dictionary.ToArray())
            {
                if (skills.Values.Any(x => ReferenceEquals(x.Skill, entry.Value)))
                {
                    continue;
                }

                string bookKey = SkillManager.skillbook_item_header + entry.Key;
                NelItem book = NelItem.GetById(bookKey, true);
                string itemId = NativeItemId.FromKey(bookKey);
                string title = AdapterSafe.Read(() => entry.Value.title, entry.Key);
                string description = AdapterSafe.Read(() => entry.Value.descript, string.Empty);
                if (book == null)
                {
                    virtualBooks.Add(new NativeItemDescriptor(
                        itemId, bookKey, title, description, string.Empty, 0, 1, "Virtual", true));
                }

                native.Add(new NativeSkillDescriptor(
                    NativeFacetId.Skill(entry.Key),
                    itemId,
                    entry.Key,
                    title,
                    description,
                    book?.specific_icon_id.ToString() ?? string.Empty));
            }

            return new NativeSkillProjection(native, virtualBooks);
        }

        private void InstallCustomSkills(IDictionary<string, PrSkill> dictionary)
        {
            foreach (SkillDefinition definition in catalog.Skills.OrderBy(x => x.Id, StringComparer.Ordinal))
            {
                if (skills.TryGetValue(definition.Id, out SkillBinding existing))
                {
                    // 首次安装时图标图集可能还没好，之后每次都再试（已放好的直接返回）。
                    ApplyCustomIcon(definition, existing.Book);
                    ApplyMenuEntry(definition, existing.Skill, existing.Book);
                    continue;
                }

                try
                {
                    string key = AdapterKey.For("skill", definition.Id);
                    string bookKey = SkillManager.skillbook_item_header + key;
                    PrSkill skill = SkillManager.Get(key);
                    if (skill == null)
                    {
                        skill = CreateSkill(key);
                        dictionary[key] = skill;
                    }

                    NelItem book = NelItem.GetById(bookKey, true) ?? CreateSkillBook(bookKey, definition);
                    ApplyCustomIcon(definition, book);
                    ApplyMenuEntry(definition, skill, book);
                    if (!string.IsNullOrEmpty(definition.TriggerKey))
                    {
                        AliceSkillTriggers.Register(definition.Id, definition.TriggerKey);
                    }
                    book.value = ushort.MaxValue;
                    var binding = new SkillBinding(definition, skill, book);
                    skills.Add(definition.Id, binding);
                    skillIdsByBookKey[bookKey] = definition.Id;
                    Watch(binding);
                }
                catch (Exception ex)
                {
                    AddonDiagnostics.Report(ex, "installing Addons skill " + definition.Id);
                }
            }
        }

        /// <summary>Res 里有图时，技能书用它的物品图标编号，颜色取白色（不染色）。</summary>
        private static void ApplyCustomIcon(SkillDefinition definition, NelItem book)
        {
            if (AliceIconAtlas.TryItemIcon("skill:" + definition.Id, definition.IconImage, out int customIcon))
            {
                book.specific_icon_id = customIcon;
                book.SpecificColor = new UnityEngine.Color32(255, 255, 255, 255);
            }
        }

        private static PrSkill CreateSkill(string key) => new PrSkill(key, ushort.MaxValue)
        {
            desc_key_replace = key,
        };

        /// <summary>
        /// 技能菜单按分类位分页（攻击、魔法、防御、HP、MP），只有带其中一位的技能才列得出来。
        /// 操作说明那一栏写触发键；被动技能写空串，避免原版去查不存在的 Skill_manipulate_ 文案。
        /// 技能菜单的大图按 desc_key 找帧（<c>UiSkillManageBox</c> 交给 <c>FillImageBlock</c>），帧为 null 时 FillImageBlock 把整张 <c>_icons_l</c> 画出来，所以每个技能都补一帧。
        /// </summary>
        private static void ApplyMenuEntry(SkillDefinition definition, PrSkill skill, NelItem book)
        {
            AliceIconAtlas.SkillPicture("skill:" + definition.Id, skill.desc_key, definition.IconImage,
                book != null && book.specific_icon_id >= 0 ? book.specific_icon_id : DefaultSkillBookIcon);
            skill.category = definition.Tab switch
            {
                AddonSkillTab.Magic => SkillManager.SKILL_CTG.MAGIC,
                AddonSkillTab.Defense => SkillManager.SKILL_CTG.GUARD,
                AddonSkillTab.HP => SkillManager.SKILL_CTG.HP,
                AddonSkillTab.MP => SkillManager.SKILL_CTG.MP,
                _ => SkillManager.SKILL_CTG.PUNCH,
            };
            skill.kd_manip_replace = string.IsNullOrEmpty(definition.TriggerKey)
                ? string.Empty
                : AddonSkillKeys.GameText(definition.TriggerKey);
        }

        private static NelItem CreateSkillBook(string bookKey, SkillDefinition definition) =>
            NelItem.CreateItemEntry(
                bookKey,
                new NelItem(bookKey, 0, 300, 1)
                {
                    category = (NelItem.CATEG)2097153u,
                    FnGetName = NelItem.fnGetNameSkillBook,
                    FnGetDesc = NelItem.fnGetDescSkillBook,
                    FnGetDetail = NelItem.fnGetDetailSkillBook,
                    specific_icon_id = ParseIcon(definition.Icon, DefaultSkillBookIcon),
                },
                ushort.MaxValue);

        private void PublishVirtualBooks(IReadOnlyCollection<NativeItemDescriptor> virtualBooks)
        {
            if (virtualBooks.Count == 0)
            {
                return;
            }

            string[] virtualIds = virtualBooks.Select(x => x.Id).ToArray();
            catalog.ReplaceNativeItems(catalog.NativeItems
                .Where(x => !virtualIds.Contains(x.Id, StringComparer.Ordinal))
                .Concat(virtualBooks));
        }

        private static int ParseIcon(string value, int fallback) =>
            int.TryParse(value, out int result) ? result : fallback;

        /// <summary>一次原版技能投影的结果：技能镜像，以及需要补齐的虚拟技能书物品。</summary>
        private sealed class NativeSkillProjection
        {
            internal NativeSkillProjection(
                List<NativeSkillDescriptor> skills,
                List<NativeItemDescriptor> virtualBooks)
            {
                Skills = skills;
                VirtualBooks = virtualBooks;
            }

            internal List<NativeSkillDescriptor> Skills { get; }

            internal List<NativeItemDescriptor> VirtualBooks { get; }
        }

        private sealed class SkillBinding
        {
            internal SkillBinding(SkillDefinition definition, PrSkill skill, NelItem book)
            {
                Definition = definition;
                Skill = skill;
                Book = book;
            }

            internal SkillDefinition Definition { get; }

            internal PrSkill Skill { get; }

            internal NelItem Book { get; }

            /// <summary>是否在收这个技能的 <c>SkillChanged</c> 回调。</summary>
            internal bool Watched { get; set; }
        }
    }

    /// <summary>写盘期间被隐藏的自定义技能的原始可见性，用于写盘后原样恢复。</summary>
    internal sealed class SkillSerializationState
    {
        private readonly PrSkill skill;
        private readonly bool visible;
        private readonly bool firstVisible;

        internal SkillSerializationState(PrSkill skill)
        {
            this.skill = skill;
            visible = skill.visible;
            firstVisible = skill.first_visible;
        }

        internal void Restore()
        {
            skill.visible = visible;
            skill.first_visible = firstVisible;
        }
    }

    /// <summary>
    /// 技能菜单按分类记下最后选中的技能（<c>UiSkillManageBox.ASelected</c>），存盘时写每格的 id。
    /// 自定义技能的 id 是 <c>ushort.MaxValue</c>，不在原版技能表里，写盘时先当作空位，写完再放回去。
    /// </summary>
    [HarmonyPatch(typeof(UiSkillManageBox), nameof(UiSkillManageBox.writeBinaryTo))]
    internal static class Patch_UiSkillManageBox_WriteBinaryTo_Addons
    {
        [HarmonyPrefix]
        private static void Prefix(out PrSkill[] __state)
        {
            __state = null;
            PrSkill[] selected = UiSkillManageBox.ASelected;
            if (selected == null)
            {
                return;
            }

            __state = (PrSkill[])selected.Clone();
            for (int i = 0; i < selected.Length; i++)
            {
                if (selected[i] != null && selected[i].id == ushort.MaxValue)
                {
                    selected[i] = null;
                }
            }
        }

        [HarmonyFinalizer]
        private static Exception Finalizer(Exception __exception, PrSkill[] __state)
        {
            PrSkill[] selected = UiSkillManageBox.ASelected;
            if (selected != null && __state != null)
            {
                Array.Copy(__state, selected, Math.Min(__state.Length, selected.Length));
            }

            return __exception;
        }
    }
}
