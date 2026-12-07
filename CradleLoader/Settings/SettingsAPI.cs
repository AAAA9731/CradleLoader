using System;
using System.Collections.Generic;
using System.Linq;

namespace CradleLoader.Settings
{
    /// <summary>
    /// 设置项 API，从 <see cref="CLAPI.Settings"/> 取。设置项用 <see cref="CLSettingAttribute"/> 标在静态字段上声明（类上标 <see cref="CLSettingGroupAttribute"/>），
    /// <c>Plugin.Start</c> 时扫描注册，显示在原版设置界面里，存到 <c>BepInEx/config/CradleLoader/&lt;modId&gt;.cfg</c>。
    /// 字段就是值：启动时从配置文件读进字段，玩家在设置界面确认（或调 <see cref="Save"/>）时写回文件；玩家点取消时字段回到打开设置界面那一刻的值。
    /// </summary>
    public class SettingsAPI
    {
        internal SettingsAPI() { }

        readonly List<SettingGroup> groups = [];
        readonly Dictionary<string, SettingGroup> byModId = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>按 <see cref="SettingGroup.Order"/> 排好的 <see cref="groups"/> 快照；为 null 表示需要重排，登记新分组时置空。</summary>
        IReadOnlyList<SettingGroup> sortedGroups;

        /// <summary>
        /// 由 <see cref="SettingsAttributeScanner"/> 调用：取得某个模组的设置分组（同一 <paramref name="modId"/> 已有就沿用，否则新建），
        /// 交给 <paramref name="populate"/> 往里加设置项；加进了设置项时登记分组，并立刻绑定存储、把上次存的值灌进字段。
        /// 返回 <paramref name="populate"/> 加进的设置项数；为 0 时新建的分组不登记。
        /// </summary>
        /// <param name="modId">模组标识，直接用作配置文件名，不能含非法文件名字符</param>
        /// <param name="displayName">分区标题，缺省用 <paramref name="modId"/></param>
        /// <param name="order">分区排序权重，小的在前</param>
        /// <param name="owner">声明分区的类所在的程序集，用于区分加载器自己的分区与第三方模组的分区</param>
        /// <param name="populate">往分组里加设置项的回调，返回加进的设置项数</param>
        internal int Declare(string modId, string displayName, int order, System.Reflection.Assembly owner, Func<SettingGroup, int> populate)
        {
            bool known = byModId.TryGetValue(modId, out SettingGroup group);
            if (!known)
            {
                group = new SettingGroup(modId, displayName)
                {
                    Order = order,
                    OwnerAssembly = owner,
                };
            }
            else if (!string.IsNullOrEmpty(displayName))
            {
                // order 和 owner 不覆盖：避免后来类的默认权重 0 打乱先声明者设定的排序，分区仍归第一个声明它的程序集。
                group.DisplayName = displayName;
            }

            int added = populate(group);
            if (added == 0)
            {
                return 0;
            }

            if (!known)
            {
                byModId[modId] = group;
                groups.Add(group);
                sortedGroups = null;
            }

            SettingsStore.Bind(group);
            return added;
        }

        /// <summary>按注册顺序 + <see cref="SettingGroup.Order"/> 排好的分区列表；结果缓存，只在登记新分组后重排。</summary>
        internal IReadOnlyList<SettingGroup> Groups
            => sortedGroups ??= groups.OrderBy(g => g.Order).ToList();

        internal IEnumerable<SettingDefinition> AllSettings
            => groups.SelectMany(g => g.Settings);

        /// <summary>
        /// 把所有模组设置字段的当前值写进配置文件。玩家在设置界面确认时会自动调用；
        /// 模组在代码里改了设置字段、又想立刻保存（而不是等玩家下次确认设置）时调它。
        /// 设置界面还开着时调它不影响"取消"：玩家取消仍回到打开界面时的值，配置文件也会改回去。
        /// </summary>
        public void Save() => SettingsStore.Commit(retakeSnapshot: false);
    }
}
