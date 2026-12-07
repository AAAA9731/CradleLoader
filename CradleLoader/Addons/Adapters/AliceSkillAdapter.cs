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
    /// Catalog and UI mirror of skills (the game's PrSkill and skill book items): only projects definitions into vanilla objects and syncs vanilla state
    /// back to <see cref="FacetRuntime"/>. Gameplay state and effects belong to FacetRuntime.
    /// </summary>
    internal sealed class AliceSkillAdapter
    {
        private const int DefaultSkillBookIcon = 18;

        private readonly AddonCatalog catalog;
        private readonly FacetRuntime runtime;

        private readonly Dictionary<string, SkillBinding> skills =
            new Dictionary<string, SkillBinding>(StringComparer.Ordinal);

        /// <summary>Number of bindings receiving callbacks; unsubscribes from <c>SkillChanged</c> when it drops to 0.</summary>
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

            // Project vanilla skills from the current catalog first, then install custom skills, so PrSkills newly built on first install
            // are not mirrored into the catalog as vanilla content.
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
            // Enabling/obtaining a vanilla PrSkill needs the player object, which the title screen lacks, so nothing can be done then.
            if (API.GameBinding.Player == null)
            {
                return false;
            }

            if (!skills.TryGetValue(id, out SkillBinding binding) || !binding.Skill.visible)
            {
                return false;
            }

            // After the game changes enabled it must recalculate skill connections: the ENABLESKILL event calls resetSkillConnection right after writing (NelM2DEventListener.cs:454–455),
            // and the menu calls resetSkillConnectionWhole when leaving edit mode (UiSkillManageBox.cs:176–186). Here it recalculates on the spot, like CLGameSkillsAPI.SetEnabled.
            // The write and recalculation are wrapped in SkillStateWatch: otherwise the enabled setter dispatches SkillChanged on exit, before the recalculation, breaking the SkillChangedEventArgs promise.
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
            // The game's PrSkill.Obtain/ReleaseObtain need the player object, which the title screen lacks, so nothing can be done then.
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
        /// Uses a custom skill book: unlocks its skill, vanilla return code 1 (consumed); a book already learned is not consumed and returns 0.
        /// A probe (the menu asking whether it can be used) only reports and changes nothing: 1 if not learned, 0 if learned.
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
        /// <c>SkillManager.writeBinaryTo</c> writes only ids of visible or first_visible skills; custom skills are not in the vanilla skill table, so they are hidden while writing and restored by <see cref="RestoreCustomSkills"/> afterwards.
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
        /// After vanilla menus, event commands or skill books change a custom skill's obtained, removed or enabled state, records the state in Addons save data.
        /// This callback does not fire on new game or load; <see cref="ApplySavedState"/> syncs then.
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
        /// <c>SkillChanged</c> is a static event shared by all skills: only obtain/enable changes of skills bound here count (changes of control style do not).
        /// The event fires synchronously in the game's skill-writing call stack; saving is deferred to CradleLoader's next per-frame dispatch.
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

        /// <summary>Old objects are void after the game reruns initScript; drop bindings pointing to them before reinstalling.</summary>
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

        /// <summary>Vanilla skills without a real skill book still need an item identity, so virtual skill books are projected too.</summary>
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
                    // On first install the icon atlas may not be ready, so retry every time (already placed ones return directly).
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

        /// <summary>With a Res image, the skill book uses its item icon index and color white (no tint).</summary>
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
        /// The skill menu pages by category bits (attack, magic, defense, HP, MP); only skills with one of these bits are listed.
        /// The controls column shows the trigger keys; passive skills get an empty string so the game does not look up a nonexistent Skill_manipulate_ text.
        /// The skill menu finds its large image by desc_key (<c>UiSkillManageBox</c> passes it to <c>FillImageBlock</c>); with a null frame FillImageBlock draws the whole <c>_icons_l</c>, so every skill gets a frame.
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

        /// <summary>Result of one vanilla skill projection: the skill mirror plus virtual skill book items to fill in.</summary>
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

            /// <summary>Whether <c>SkillChanged</c> callbacks for this skill are being received.</summary>
            internal bool Watched { get; set; }
        }
    }

    /// <summary>Original visibility of custom skills hidden while writing, restored as is afterwards.</summary>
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
    /// The skill menu remembers the last selected skill per category (<c>UiSkillManageBox.ASelected</c>) and saves each slot's id.
    /// Custom skill ids are <c>ushort.MaxValue</c> and not in the vanilla skill table, so they are written as empty slots and put back afterwards.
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
