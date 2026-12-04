using System;
using System.Collections.Generic;
using System.Linq;
using CradleLoader.Addons;
using CradleLoader.Addons.Adapters;
using nel;

namespace CradleLoader.DevConsole
{
    /// <summary>命令参数里的游戏对象：物品按 key、Addons id 或名字找；补全用的候选。</summary>
    internal static class GameTargets
    {
        internal static NelItem Item(string text)
        {
            string query = (text ?? string.Empty).Trim();
            if (query.Length == 0)
            {
                throw new ConsoleUsageException("Which item?");
            }

            if (NelItem.OData == null)
            {
                throw new ConsoleUsageException("The game hasn't loaded its items yet.");
            }

            NelItem exact = NelItem.GetById(query, true);
            if (exact != null)
            {
                return exact;
            }

            string addonKey = AddonItemKey(query);
            if (addonKey != null && NelItem.GetById(addonKey, true) is NelItem addonItem)
            {
                return addonItem;
            }

            var all = NelItem.OData.Values.Where(x => x != null).ToList();
            List<NelItem> named = all.Where(x => string.Equals(Name(x), query, StringComparison.OrdinalIgnoreCase)).ToList();
            if (named.Count == 1)
            {
                return named[0];
            }

            List<NelItem> partial = named.Count > 1
                ? named
                : all.Where(x => x.key.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0
                    || Name(x).IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
            if (partial.Count == 1)
            {
                return partial[0];
            }

            if (partial.Count == 0)
            {
                throw new ConsoleUsageException("No item matches '" + query + "'. Try items " + query + ".");
            }

            throw new ConsoleUsageException("'" + query + "' matches " + partial.Count + " items: "
                + string.Join(", ", partial.Take(8).Select(x => x.key)) + (partial.Count > 8 ? ", …" : "") + ". Use the key.");
        }

        /// <summary>Addons 的物品、插件、技能 id 对应的原版物品 key（插件是插件物品，技能是技能书）；不是 Addons id 时为 null。</summary>
        internal static string AddonItemKey(string id)
        {
            var catalog = CLAddonsAPI.Catalog;
            if (catalog == null)
            {
                return null;
            }

            if (catalog.GetItem(id) != null)
            {
                return AdapterKey.For("item", id);
            }

            if (catalog.GetPlugin(id) != null)
            {
                return ENHA.enhancer_item_header + AdapterKey.For("plugin", id);
            }

            if (catalog.GetSkill(id) != null)
            {
                return SkillManager.skillbook_item_header + AdapterKey.For("skill", id);
            }

            return null;
        }

        internal static string Name(NelItem item)
        {
            try
            {
                return item.getLocalizedName(0) ?? item.key;
            }
            catch
            {
                return item.key;
            }
        }

        internal static IEnumerable<string> ItemNames()
        {
            IEnumerable<string> keys = NelItem.OData?.Keys ?? Enumerable.Empty<string>();
            return Completions("addon").Concat(keys);
        }

        internal static IEnumerable<string> Completions(string kind)
        {
            var catalog = CLAddonsAPI.Catalog;
            if (catalog == null)
            {
                return Enumerable.Empty<string>();
            }

            switch (kind)
            {
                case "plugin":
                    return catalog.Plugins.Select(x => x.Id);
                case "skill":
                    return catalog.Skills.Select(x => x.Id);
                case "addon":
                    return catalog.Items.Select(x => x.Item.Id).Concat(catalog.Plugins.Select(x => x.Id)).Concat(catalog.Skills.Select(x => x.Id));
                case "command":
                    return CommandRegistry.All.Select(x => x.Name);
                default:
                    return Enumerable.Empty<string>();
            }
        }
    }
}
