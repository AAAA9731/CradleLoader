using System;
using System.Collections.Generic;
using System.Linq;
using CradleLoader.Enums;
using CradleLoader.Localization;
#if AIC_030_OR_GREATER
using nel;
#endif

namespace CradleLoader.Settings
{
    /// <summary>设置界面里的一个分类页：原版的七个，或模组声明的自定义分类。</summary>
    public sealed class SettingCategory
    {
        internal SettingCategory(string id, string displayName, bool vanilla)
        {
            Id = id;
            DisplayName = displayName;
            IsVanilla = vanilla;
        }

        /// <summary>分类标识，小写。原版分类就是原版枚举名（<c>general</c>、<c>sound</c> ……）。</summary>
        public string Id { get; }

        /// <summary>标题原始串，可能是 <c>&amp;</c> 开头的本地化键。</summary>
        public string DisplayName { get; internal set; }

        /// <summary>按当前语言求值后的标题。</summary>
        public string DisplayTitle => CLAPI.Localization.Text(DisplayName);

        /// <summary>页签图标的 mesh 名；null 时页签上直接画标题文字。原版分类恒为 null（沿用原版图标）。</summary>
        public string Icon { get; internal set; }

        /// <summary>说明框文字原始串；null 时用标题。</summary>
        public string Description { get; internal set; }

        /// <summary>按当前语言求值后的说明。</summary>
        public string DisplayDescription
            => string.IsNullOrEmpty(Description) ? DisplayTitle : CLAPI.Localization.Text(Description);

        /// <summary>自定义分类之间的排序权重，小的在前。</summary>
        public int Order { get; internal set; }

        /// <summary>是否原版分类。</summary>
        public bool IsVanilla { get; }

        /// <summary>是否经 <see cref="CLSettingCategoryAttribute"/> 显式声明过；未声明的自定义分类是被分区引用时自动建出来的。</summary>
        internal bool Declared { get; set; }

        /// <summary>注册先后，<see cref="Order"/> 相同时据此排序。</summary>
        internal int Sequence { get; set; }
    }

    /// <summary>
    /// 设置分类表。原版分类固定存在；自定义分类由 <see cref="CLSettingCategoryAttribute"/> 声明，或被分区的
    /// <see cref="CLSettingGroupAttribute.Category"/> 引用时自动建出。0.30 起原版设置界面按分类分页，自定义分类
    /// 会被映射成原版 <c>UiCFG.CATEG</c> 枚举之外的新值，由 <c>Patch_UiCFG_Categories</c> 接进界面。
    /// </summary>
    internal static class SettingsCategories
    {
        /// <summary>CradleLoader 自带的"模组"分类；分区不填分类时进这里。</summary>
        internal const string DefaultId = "cradleloader";

        /// <summary>原版分类，顺序与原版枚举值一致。</summary>
        static readonly string[] vanillaIds = ["general", "sound", "manipulate", "ui", "graphics", "effects", "effects_sp"];

        static readonly Dictionary<string, SettingCategory> byId = new(StringComparer.Ordinal);
        static readonly List<SettingCategory> custom = [];

        static SettingsCategories()
        {
            foreach (string id in vanillaIds)
            {
                byId[id] = new SettingCategory(id, id, vanilla: true) { Declared = true };
            }

            Add(new SettingCategory(DefaultId, CLStrings.DefaultCategory, vanilla: false)
            {
                Description = CLStrings.DefaultCategoryDesc,
                Declared = true,
                // 自带分类排在所有模组自定义分类前面。
                Order = int.MinValue,
            });
        }

        /// <summary>规范化分类 Id：去空白、转小写；空值视为 <see cref="DefaultId"/>。</summary>
        internal static string Normalize(string id)
            => string.IsNullOrWhiteSpace(id) ? DefaultId : id.Trim().ToLowerInvariant();

        internal static bool IsVanilla(string id) => Array.IndexOf(vanillaIds, Normalize(id)) >= 0;

        /// <summary>显式声明一个自定义分类；由 <see cref="SettingsAttributeScanner"/> 在扫描分区之前调用。</summary>
        internal static void Declare(string id, string displayName, string icon, string description, int order, Type declarer)
        {
            string key = Normalize(id);
            Validate(key);
            if (IsVanilla(key))
            {
                throw new ArgumentException($"Category id {key} is a vanilla category and cannot be redeclared.");
            }

            if (byId.TryGetValue(key, out SettingCategory existing))
            {
                if (existing.Declared)
                {
                    Plugin.Logger.LogWarning(
                        $"[CradleLoader.Settings] Category {key} is declared again by {declarer?.FullName}; the first declaration wins.");
                    return;
                }

                // 先被引用自动建出、后又被声明：补上声明里的信息。
                existing.DisplayName = string.IsNullOrEmpty(displayName) ? key : displayName;
                existing.Icon = icon;
                existing.Description = description;
                existing.Order = order;
                existing.Declared = true;
                return;
            }

            Add(new SettingCategory(key, string.IsNullOrEmpty(displayName) ? key : displayName, vanilla: false)
            {
                Icon = icon,
                Description = description,
                Order = order,
                Declared = true,
            });
        }

        /// <summary>取分类；未知的自定义 Id 会自动建出（标题就是 Id）并记一条提示。</summary>
        internal static SettingCategory Resolve(string id)
        {
            string key = Normalize(id);
            if (byId.TryGetValue(key, out SettingCategory category))
            {
                return category;
            }

            Validate(key);
            Plugin.Logger.LogInfo(
                $"[CradleLoader.Settings] Category {key} is used without a CLSettingCategory declaration; its title falls back to the id.");
            category = new SettingCategory(key, key, vanilla: false);
            Add(category);
            return category;
        }

        /// <summary>放进某个分类的分区，按分区排序。</summary>
        internal static IEnumerable<SettingGroup> GroupsIn(string id)
        {
            string key = Normalize(id);
            return CLAPI.Settings.Groups.Where(g => g.Category == key);
        }

        /// <summary>至少放了一个分区的自定义分类，按 <see cref="SettingCategory.Order"/> 再按注册先后排序。</summary>
        internal static IReadOnlyList<SettingCategory> CustomInUse()
        {
            foreach (SettingGroup group in CLAPI.Settings.Groups)
            {
                Resolve(group.Category);
            }

            return custom
                .Where(c => GroupsIn(c.Id).Any())
                .OrderBy(c => c.Order)
                .ThenBy(c => c.Sequence)
                .ToList();
        }

        static void Add(SettingCategory category)
        {
            category.Sequence = custom.Count;
            byId[category.Id] = category;
            custom.Add(category);
        }

        /// <summary>Id 会成为原版页签的 key，也会拼进本地化 key，只允许小写字母、数字和 <c>_ . -</c>。</summary>
        static void Validate(string key)
        {
            foreach (char c in key)
            {
                bool ok = (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '_' || c == '.' || c == '-';
                if (!ok)
                {
                    throw new ArgumentException($"Category id {key} contains the illegal character '{c}'; use [a-z0-9_.-].");
                }
            }

            // 纯数字会被 Enum.TryParse 当成枚举值，与原版分类混淆。
            if (key.All(char.IsDigit))
            {
                throw new ArgumentException($"Category id {key} cannot be purely numeric.");
            }
        }

#if AIC_030_OR_GREATER
        /// <summary>
        /// 原版设置分类枚举的扩展登记表。分配方式取缺省的"已定义值之后"：原版拿 <c>CATEG._MAX</c>（7）当"没有分类"的哨兵，
        /// 自定义分类从 8 起，原版按枚举值开的数组随 <see cref="EnumExtender{TEnum}.Capacity"/> 变长。
        /// </summary>
        static EnumExtender<UiCFG.CATEG> Tabs => CLAPI.Enums.For<UiCFG.CATEG>();

        static bool sealedSlots;

        /// <summary>
        /// 给用到的自定义分类登记扩展枚举值（名字 = 分类 Id，同时写进原版 <c>FEnum&lt;CATEG&gt;</c>），
        /// 使原版按页签 key 解析分类的代码（<c>fineTabVisibility</c>、<c>ResetVariables</c> ……）直接认得新分类。
        /// 在第一个设置界面构造时调用一次；之后注册的分区要等下一局（与 <see cref="SettingsAPI.ScreenBuilt"/> 的约定一致）。
        /// </summary>
        internal static void Seal()
        {
            if (sealedSlots)
            {
                return;
            }

            sealedSlots = true;
            foreach (SettingCategory category in CustomInUse())
            {
                try
                {
                    Tabs.Add(category.Id, category);
                }
                catch (Exception e)
                {
                    Plugin.Logger.LogError($"[CradleLoader.Settings] Category {category.Id} gets no tab: {e.Message}");
                }
            }
        }

        internal static bool TryGetCustom(UiCFG.CATEG value, out SettingCategory category)
        {
            category = Tabs.OwnerOf<SettingCategory>(value);
            return category != null;
        }

        /// <summary>枚举值对应的分类 Id：自定义分类取其 Id，原版取枚举名。</summary>
        internal static string IdOf(UiCFG.CATEG value) => Tabs.NameOf(value);

        /// <summary>页签 key 是否是自定义分类。</summary>
        internal static bool IsCustomKey(string key) => Tabs.TryGet(key, out _);
#endif
    }
}
