using System;
using System.Collections.Generic;
using System.Linq;

namespace CradleLoader.Settings
{
    /// <summary>
    /// 设置项 API，从 <see cref="CLAPI.Settings"/> 取。声明设置项只有一条途径：给静态字段标 <see cref="CLSettingAttribute"/>（类上再标 <see cref="CLSettingGroupAttribute"/>），
    /// 统一由 <see cref="SettingsAttributeScanner.ScanAll"/> 在 <c>Plugin.Start</c>（各模块初始化之后）扫描注册，避免注册晚于设置界面构造导致本局不生效。
    /// 声明后的设置项自动渲染到原版设置界面，并持久化到 <c>BepInEx/config/CradleLoader/&lt;modId&gt;.cfg</c>。
    /// 字段就是值本身：代码里直接读写字段，设置界面显示的就是字段的当前值。配置文件在启动时灌进字段，
    /// 玩家在设置界面确认时（或调 <see cref="Save"/>）再把字段写回文件；玩家点取消时，字段回到打开设置界面那一刻的值。
    /// </summary>
    public class SettingsAPI
    {
        internal SettingsAPI() { }

        readonly List<SettingGroup> groups = [];
        readonly Dictionary<string, SettingGroup> byModId = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>按 <see cref="SettingGroup.Order"/> 排好的 <see cref="groups"/> 快照；为 null 表示需要重排，登记新分组时置空。</summary>
        IReadOnlyList<SettingGroup> sortedGroups;

        /// <summary>原版设置界面是否已经建好。建好之后再注册只能等下一局，这里用来给出明确警告。</summary>
        internal bool ScreenBuilt { get; set; }

        /// <summary>
        /// 取得某个模组的设置分组（内部用，由 <see cref="SettingsAttributeScanner"/> 调用）；同一 <paramref name="modId"/> 重复调用返回已有组，不新建。
        /// 新建的组要经 <see cref="Register"/> 才会登记。
        /// </summary>
        /// <param name="modId">模组标识，直接用作配置文件名，不能含非法文件名字符</param>
        /// <param name="displayName">分区标题，缺省用 <paramref name="modId"/></param>
        /// <param name="order">分区排序权重，小的在前</param>
        /// <param name="owner">声明分区的类所在的程序集，用于区分加载器自己的分区与第三方模组的分区</param>
        internal SettingGroup BuildFor(string modId, string displayName = null, int order = 0,
                                       System.Reflection.Assembly owner = null)
        {
            if (byModId.TryGetValue(modId, out SettingGroup existing))
            {
                existing.OwnerAssembly ??= owner;
                if (!string.IsNullOrEmpty(displayName))
                {
                    existing.DisplayName = displayName;
                }

                // order 不覆盖，避免后来类的默认权重 0 打乱先声明者设定的排序。
                return existing;
            }

            return new SettingGroup(modId, displayName)
            {
                Order = order,
                OwnerAssembly = owner,
            };
        }

        /// <summary>由 <see cref="SettingsAttributeScanner"/> 调用：登记 + 立刻绑定存储并回灌上次存的值。</summary>
        internal SettingGroup Register(SettingGroup group)
        {
            if (!byModId.ContainsKey(group.ModId))
            {
                byModId[group.ModId] = group;
                groups.Add(group);
                sortedGroups = null;
            }

            SettingsStore.Bind(group);

            if (ScreenBuilt)
            {
                Plugin.Logger.LogWarning(
                    $"[CradleLoader.Settings] Group {group.ModId} registered after the settings screen was built, so it will not show this session. " +
                    "Move the registration into the plugin's Awake.");
            }

            return group;
        }

        /// <summary>按注册顺序 + <see cref="SettingGroup.Order"/> 排好的分区列表；结果缓存，只在登记新分组后重排。</summary>
        internal IReadOnlyList<SettingGroup> Groups
            => sortedGroups ??= groups.OrderBy(g => g.Order).ToList();

        internal IEnumerable<ValueSettingDefinition> AllValues
            => groups.SelectMany(g => g.Settings).OfType<ValueSettingDefinition>();

        /// <summary>
        /// 把所有模组设置字段的当前值写进配置文件。玩家在设置界面确认时会自动调用；
        /// 模组在代码里改了设置字段、又想立刻保存（而不是等玩家下次确认设置）时调它。
        /// </summary>
        public void Save() => SettingsStore.Commit();
    }
}
