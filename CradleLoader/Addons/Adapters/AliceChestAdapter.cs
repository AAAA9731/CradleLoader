using System;
using System.Collections.Generic;
using HarmonyLib;
using nel;
using XX;
using CradleLoader.Addons.Definitions;
using CradleLoader.Localization;

namespace CradleLoader.Addons.Adapters
{
    /// <summary>
    /// 扩展宝箱的开箱容器（原版 <c>ReelManager.OItemR</c> 里的 ItemReelContainer）。奖品按权重展开成行。
    /// 原版重建 OItemR 后由 <c>Publish</c> 补回宝箱。
    /// </summary>
    internal static class AliceChestAdapter
    {
        // 没有可用奖品时的兜底行：容器不能为空，否则原版转盘除零崩溃。
        private const string FallbackItemKey = "mtr_coal0";

        private static readonly Dictionary<string, Chest> chests = new Dictionary<string, Chest>(StringComparer.Ordinal);

        // 上次 Publish 写入的 OItemR 实例。
        private static NDic<ReelManager.ItemReelContainer> publishedInto;

        /// <summary>登记宝箱，<paramref name="item"/> 是原版的 <c>itemreelC_</c> 物品。颜色组每个宝箱单独建，名字文案在这里登记。</summary>
        internal static void Register(NelItem item, ItemDefinition definition)
        {
            if (definition.Chest == null)
            {
                throw new InvalidOperationException("Addons chest '" + definition.Id + "' has no chest info.");
            }

            string container = AliceItemCatalogAdapter.BaseKeyOf(definition);
            chests[item.key] = new Chest(definition, container, MakeColor(definition.Chest.ColorArgb));
            RegisterName(container, definition);
        }

        /// <summary>物品不是宝箱时调用，移除登记。</summary>
        internal static void Unregister(string key)
        {
            if (key != null)
            {
                chests.Remove(key);
            }
        }

        /// <summary>按原版宝箱 key 取定义。</summary>
        internal static bool TryGet(string key, out ItemDefinition definition)
        {
            definition = null;
            if (key != null && chests.TryGetValue(key, out Chest chest))
            {
                definition = chest.Definition;
                return true;
            }

            return false;
        }

        /// <summary>安装结束后调用：奖品里的插件、技能书此时才可能建好，重新填一遍。</summary>
        internal static void Refresh() => Publish(true);

        // 名字文案的 key 是 _ItemReel_name_<K>。NameKey 写成 &&key 时由 TX.getTX 补丁再解析一层，跟随游戏语言。
        private static void RegisterName(string container, ItemDefinition definition)
        {
            string key = "_ItemReel_name_" + container;
            LocalizationAPI localization = CLAPI.Localization;
            if (!localization.Contains(key))
            {
                string name = string.IsNullOrWhiteSpace(definition.NameKey) ? definition.Id : definition.NameKey;
                localization.Register(key, new LocalizedText(name), "[CradleLoader.Addons]");
            }
        }

        // 颜色组：top 是箱子亮面（不透明的 ARGB），bottom 是暗面（RGB 乘 0.55），icon 是图案亮色（与白色各半）。
        // 原版 fnGeneralDraw 再把 icon 乘 0.6 作暗色。
        private static ReelManager.ItemReelColor MakeColor(uint argb)
        {
            float r = (argb >> 16) & 0xFFu;
            float g = (argb >> 8) & 0xFFu;
            float b = argb & 0xFFu;
            return new ReelManager.ItemReelColor(
                0xFF000000u | (argb & 0xFFFFFFu),
                Pack(r * 0.55f, g * 0.55f, b * 0.55f),
                Pack(r + (255f - r) * 0.5f, g + (255f - g) * 0.5f, b + (255f - b) * 0.5f));
        }

        private static uint Pack(float r, float g, float b) =>
            0xFF000000u | ((uint)Math.Round(r) << 16) | ((uint)Math.Round(g) << 8) | (uint)Math.Round(b);

        // 重建时每个宝箱建新容器，颜色组沿用登记时的那一个。OItemR 为 null 时（原版还没读表）什么也不做。
        // force 为假时：OItemR 仍是上次写入的那个，且各宝箱的容器都还在里面，就不重建。
        private static void Publish(bool force)
        {
            NDic<ReelManager.ItemReelContainer> reels = ReelManager.OItemR;
            if (reels == null)
            {
                return;
            }

            if (!force && ReferenceEquals(reels, publishedInto) && StillPublished(reels))
            {
                return;
            }

            foreach (Chest chest in chests.Values)
            {
                ReelManager.ItemReelContainer container = Build(chest);
                chest.Published = container;
                if (container != null)
                {
                    reels[chest.Container] = container;
                }
            }
            publishedInto = reels;
        }

        // Build 返回 null 的宝箱（Published 为 null）不检查，留给 Refresh 重试。
        private static bool StillPublished(NDic<ReelManager.ItemReelContainer> reels)
        {
            foreach (Chest chest in chests.Values)
            {
                if (chest.Published != null
                    && (!reels.TryGetValue(chest.Container, out ReelManager.ItemReelContainer current) || !ReferenceEquals(current, chest.Published)))
                {
                    return false;
                }
            }
            return true;
        }

        private static ReelManager.ItemReelContainer Build(Chest chest)
        {
            var info = chest.Definition.Chest;
            var prizes = new List<(NelItem Item, int Count, byte Grade, int Weight)>();
            int waiting = 0;
            foreach (var prize in info.Prizes)
            {
                NelItem item = ResolvePrize(prize.Item, out bool pending);
                if (item == null)
                {
                    if (pending)
                    {
                        waiting++;
                    }
                    else
                    {
                        Report(chest, prize.Item, "Prize '" + prize.Item + "' of chest " + chest.Definition.Id + " isn't a known item.");
                    }

                    continue;
                }

                prizes.Add((item, Math.Max(1, prize.Count), (byte)Math.Min(4, Math.Max(0, prize.Grade)), Math.Max(1, prize.Weight)));
            }

            // 权重是重复行数。每轮每个奖品放一行，相同的行不会挤在一起。
            var rows = new List<NelItemEntry>();
            int rounds = 0;
            foreach (var prize in prizes)
            {
                rounds = Math.Max(rounds, prize.Weight);
            }

            for (int round = 0; round < rounds; round++)
            {
                foreach (var prize in prizes)
                {
                    if (round < prize.Weight)
                    {
                        rows.Add(new NelItemEntry(prize.Item, prize.Count, prize.Grade));
                    }
                }
            }

            if (rows.Count == 0)
            {
                NelItem fallback = NelItem.GetById(FallbackItemKey, true);
                if (fallback == null)
                {
                    return null;
                }

                // 还有奖品等插件、技能书建好时，先放兜底行，不报错。
                if (waiting == 0)
                {
                    Report(chest, string.Empty, "Chest " + chest.Definition.Id + " has no prize that resolves; " + FallbackItemKey + " is used.");
                }

                rows.Add(new NelItemEntry(fallback, 1, 0));
            }

            var container = new ReelManager.ItemReelContainer(chest.Container, chest.Color, "&&_ItemReel_name_" + chest.Container);
            container.rarelity = info.Rare ? (byte)100 : (byte)0;
            container.useableItem = true;
            foreach (NelItemEntry row in rows)
            {
                container.Add(row);
            }

            return container;
        }

        // 奖品写原版 key 或 Addons id。Addons 的插件和技能书要等安装完才有物品：找不到时 pending 为真，下次 Refresh 再填。
        private static NelItem ResolvePrize(string text, out bool pending)
        {
            pending = false;
            NelItem native = NelItem.GetById(text, true);
            if (native != null)
            {
                return native;
            }

            string key = AliceItemCatalogAdapter.NativeKeyOfAddonId(AddonRuntime.Catalog, text);
            if (key == null)
            {
                return null;
            }

            native = NelItem.GetById(key, true);
            pending = native == null;
            return native;
        }

        // 同一个宝箱、同一个奖品文本只报一次；每次重建都会重新解析奖品。
        private static void Report(Chest chest, string dedupeKey, string message)
        {
            if (chest.Reported.Add(dedupeKey))
            {
                AddonDiagnostics.Report(new InvalidOperationException(message), "filling Addons chest " + chest.Definition.Id);
            }
        }

        private sealed class Chest
        {
            internal Chest(ItemDefinition definition, string container, ReelManager.ItemReelColor color)
            {
                Definition = definition;
                Container = container;
                Color = color;
            }

            internal ItemDefinition Definition { get; }

            /// <summary>容器在 ReelManager.OItemR 里的 key，即不带 itemreelC_ 前缀的基础 key。</summary>
            internal string Container { get; }

            internal ReelManager.ItemReelColor Color { get; }

            /// <summary>上次 Publish 写入 OItemR 的容器；Build 失败时为 null。</summary>
            internal ReelManager.ItemReelContainer Published { get; set; }

            /// <summary>已报过的奖品文本。</summary>
            internal HashSet<string> Reported { get; } = new HashSet<string>(StringComparer.Ordinal);
        }

        /// <summary>initReelScript 只在数据变化时重建 OItemR（LoadDate 守卫）。GetIR 每次都会调它，这里每次检查宝箱是否还在，不在才补回。</summary>
        [HarmonyPatch(typeof(ReelManager), nameof(ReelManager.initReelScript))]
        private static class Patch_ReelManager_InitReelScript_Addons
        {
            [HarmonyPostfix]
            private static void Postfix() => Publish(false);
        }
    }
}
