using System;
using System.Globalization;
using Better;
using nel;
using PixelLiner;
using CradleLoader.Addons.Adapters;
using CradleLoader.Localization;
using CradleLoader.Magic.Runtime;

namespace CradleLoader.Magic.Game
{
    /// <summary>
    /// 往原版 <c>MKind</c> 表里注入自定义魔法的基础数据。必须早于 <c>MagicSelector.readBinaryFrom</c>：
    /// 读档时查不到的记录会被静默跳过，玩家已学会的魔法会消失。因此注入挂在
    /// <c>MKind.reloadKindDataScript</c> 的 Postfix 上，读档补丁再兜一次底。
    /// </summary>
    internal static class MagicKindInjector
    {
        private static bool injected;

        /// <summary>两张图标都已换成自定义图标的魔法 Id，之后跳过。</summary>
        private static readonly System.Collections.Generic.HashSet<string> iconsDone = new System.Collections.Generic.HashSet<string>(StringComparer.Ordinal);

        /// <summary>幂等注入。表还没加载时什么都不做，等 Postfix 再来；每次调用都会补齐还没拿到自定义图标的魔法。</summary>
        internal static void Inject()
        {
            BDic<MGKIND, MKind> table = MKind.getAllKindObject();
            if (table == null || !MagicRegistry.IsReady)
            {
                return;
            }

            foreach (MagicRegistration registration in MagicRegistry.All)
            {
                if (table.ContainsKey(registration.Kind))
                {
                    continue;
                }

                try
                {
                    table[registration.Kind] = BuildKind(registration, table);
                    RegisterMenuText(registration);
                }
                catch (Exception ex)
                {
                    MagicLog.Error(
                        "Failed to inject MKind data for magic '" + registration.Definition.Id +
                        "'; it cannot be selected or saved this session: " + ex.Message);
                }
            }

            ApplyIcons(table);

            if (!injected)
            {
                injected = true;
                MagicLog.Info("Injected " + MagicRegistry.All.Count + " custom MKind entry(-ies).");
            }
        }

        /// <summary>
        /// 给表里的魔法换上自定义图标：大图写进 <c>icon_index</c>，小图写进 <c>PFSmallIcon</c>。两张互不影响，
        /// 失败的那张保留建表时借来的图标，下次调用再试。两张都成功后才记入 <c>iconsDone</c>。
        /// </summary>
        private static void ApplyIcons(BDic<MGKIND, MKind> table)
        {
            foreach (MagicRegistration registration in MagicRegistry.All)
            {
                Definitions.MagicDefinition definition = registration.Definition;
                if (iconsDone.Contains(definition.Id) || definition.IconImage == null
                    || !table.TryGetValue(registration.Kind, out MKind kind))
                {
                    continue;
                }

                string owner = "magic:" + definition.Id;
                var image = definition.IconImage;
                bool largeDone = false;
                bool smallDone = false;

                try
                {
                    int large = AliceIconAtlas.MagicIconLarge(owner, image);
                    if (large >= 0)
                    {
                        kind.icon_index = large;
                        largeDone = true;
                    }
                }
                catch (Exception ex)
                {
                    MagicLog.Warn("Failed to load the large icon for magic '" + definition.Id + "'; keeps the previous icon: " + ex.Message);
                }

                try
                {
                    PxlFrame small = AliceIconAtlas.MagicIconSmall(owner, image);
                    if (small != null)
                    {
                        kind.PFSmallIcon = small;
                        smallDone = true;
                    }
                }
                catch (Exception ex)
                {
                    MagicLog.Warn("Failed to load the small icon for magic '" + definition.Id + "'; keeps the previous icon: " + ex.Message);
                }

                if (largeDone && smallDone)
                {
                    iconsDone.Add(definition.Id);
                }
            }
        }

        private static MKind BuildKind(MagicRegistration registration, BDic<MGKIND, MKind> table)
        {
            // MKind 构造器会把 index 同时写进 icon_index，而大图标按 icon_index 取 MTR.AMagicIconL。
            // 数字 kind 作下标会越界，所以借用原版条目的下标。
            MKind donor = FindIconDonor(table);
            int iconIndex = donor?.icon_index ?? 0;

            var kind = new MKind(registration.Kind, iconIndex);
            if (kind.PFSmallIcon == null && donor != null)
            {
                kind.PFSmallIcon = donor.PFSmallIcon;
            }

            Definitions.MagicDefinition definition = registration.Definition;
            kind.reduce_mp = definition.MpCost;
            kind.casttime = (int)definition.CastTime;
            kind.mp_crystalize = definition.MpCrystalizeRatio;
            kind.crystalize_neutral_ratio = definition.NeutralCrystalizeRatio;
            kind.prepare_time = definition.PrepareTime;
            kind.mana_drain_lock = definition.ManaDrainLock;
            kind.projectile_power = definition.ProjectilePower;
            kind.shotgun_ratio = definition.ShotgunRatio;
            kind.tired_time_to_super_armor = definition.SuperArmorTiredTime;

            // def_aim 固定为 NORMAL。MAGA 的瞄准分支写死在原版代码里，自定义魔法不增加新的 MAGA 值。
            kind.def_aim = MagicSelector.MAGA.NORMAL;

            return kind;
        }

        /// <summary>借图标的来源：优先火球，否则取第一个非自定义条目；都没有时返回 null。</summary>
        private static MKind FindIconDonor(BDic<MGKIND, MKind> table)
        {
            if (table.TryGetValue(MGKIND.FIREBALL, out MKind fireball))
            {
                return fireball;
            }

            foreach (System.Collections.Generic.KeyValuePair<MGKIND, MKind> entry in table)
            {
                if (!MagicRegistry.IsCustom(entry.Key))
                {
                    return entry.Value;
                }
            }

            return null;
        }

        /// <summary>
        /// 原版按 <c>Mag_title_&lt;数字&gt;</c>、<c>Mag_desc_&lt;数字&gt;</c> 取菜单文案。这两个 key 登记进 CradleLoader 的
        /// 文案表，不写进 <c>MKind.localized_title_</c>：后者会被 <c>refineAllLanguageCache</c> 和
        /// <c>MagicSelector.newGame</c> 清掉。<c>TX.getTX</c> 在原版表查不到时会查文案表。
        /// 菜单名为 <c>Name</c>，空白时用 <c>Id</c>；<c>&amp;&amp;key</c> 形式由 <c>LocalizationAPI</c> 解析。
        /// 已登记过的 key 不重复登记。
        /// </summary>
        private static void RegisterMenuText(MagicRegistration registration)
        {
            string number = ((int)registration.Kind).ToString(CultureInfo.InvariantCulture);
            string titleKey = "Mag_title_" + number;
            string descKey = "Mag_desc_" + number;

            Definitions.MagicDefinition definition = registration.Definition;
            string title = string.IsNullOrWhiteSpace(definition.Name) ? definition.Id : definition.Name;

            LocalizationAPI localization = CLAPI.Localization;
            if (!localization.Contains(titleKey))
            {
                localization.Register(titleKey, new LocalizedText(title), "[CradleLoader.Magic]");
            }

            if (!localization.Contains(descKey))
            {
                localization.Register(descKey, new LocalizedText(definition.Description), "[CradleLoader.Magic]");
            }
        }
    }
}
