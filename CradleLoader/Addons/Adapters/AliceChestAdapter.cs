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
    /// Opening containers for extended chests (ItemReelContainers in the game's <c>ReelManager.OItemR</c>). Prizes are expanded into rows by weight.
    /// After the game rebuilds OItemR, <c>Publish</c> puts the chests back.
    /// </summary>
    internal static class AliceChestAdapter
    {
        // Fallback row when no prize is available: the container cannot be empty, or the vanilla reel crashes dividing by zero.
        private const string FallbackItemKey = "mtr_coal0";

        private static readonly Dictionary<string, Chest> chests = new Dictionary<string, Chest>(StringComparer.Ordinal);

        // The OItemR instance written by the last Publish.
        private static NDic<ReelManager.ItemReelContainer> publishedInto;

        /// <summary>Registers a chest; <paramref name="item"/> is the vanilla <c>itemreelC_</c> item. Each chest gets its own color group, and the name text is registered here.</summary>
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

        /// <summary>Called when the item is not a chest; removes the registration.</summary>
        internal static void Unregister(string key)
        {
            if (key != null)
            {
                chests.Remove(key);
            }
        }

        /// <summary>Gets the definition by vanilla chest key.</summary>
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

        /// <summary>Called after installation: plugins and skill books among the prizes may only exist now, so fill everything again.</summary>
        internal static void Refresh() => Publish(true);

        // The name text key is _ItemReel_name_<K>. When NameKey is written as &&key, the TX.getTX patch resolves one more level and follows the game language.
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

        // Color group: top is the chest's light face (opaque ARGB), bottom the dark face (RGB times 0.55), icon the pattern's light color (half white).
        // The game's fnGeneralDraw multiplies icon by 0.6 for the dark color.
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

        // On rebuild each chest gets a new container and keeps the color group from registration. Does nothing while OItemR is null (the game has not read the table yet).
        // With force false: no rebuild if OItemR is still the one last written and every chest's container is still in it.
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

        // Chests for which Build returned null (Published null) are not checked; Refresh retries them.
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

            // Weight is the number of repeated rows. Each round puts one row per prize, so identical rows are not bunched together.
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

                // While prizes still wait for plugins or skill books to be built, put the fallback row first without an error.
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

        // Prizes are written as vanilla keys or Addons ids. Addons plugins and skill books only have items after installation: when not found, pending is true and the next Refresh fills it.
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

        // Each prize text of a chest is reported only once; every rebuild parses the prizes again.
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

            /// <summary>Key of the container in ReelManager.OItemR: the base key without the itemreelC_ prefix.</summary>
            internal string Container { get; }

            internal ReelManager.ItemReelColor Color { get; }

            /// <summary>Container last written to OItemR by Publish; null when Build failed.</summary>
            internal ReelManager.ItemReelContainer Published { get; set; }

            /// <summary>Prize texts already reported.</summary>
            internal HashSet<string> Reported { get; } = new HashSet<string>(StringComparer.Ordinal);
        }

        /// <summary>initReelScript rebuilds OItemR only when data changes (the LoadDate guard). GetIR calls it every time, so each call checks whether the chests are still there and puts them back if not.</summary>
        [HarmonyPatch(typeof(ReelManager), nameof(ReelManager.initReelScript))]
        private static class Patch_ReelManager_InitReelScript_Addons
        {
            [HarmonyPostfix]
            private static void Postfix() => Publish(false);
        }
    }
}
