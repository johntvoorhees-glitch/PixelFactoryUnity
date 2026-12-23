using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace PixelFactory.Core.Data
{
    /// <summary>
    /// Canonical snake_case item ID constants for all 42 raw and processed items.
    /// </summary>
    public static class ItemIds
    {
        // Raw Wood (7)
        public const string RawAspen = "raw_aspen";
        public const string RawCherry = "raw_cherry";
        public const string RawOak = "raw_oak";
        public const string RawMaple = "raw_maple";
        public const string RawHickory = "raw_hickory";
        public const string RawPurpleheart = "raw_purpleheart";
        public const string RawEbony = "raw_ebony";

        // Processed Wood - Planks (7)
        public const string PlankAspen = "plank_aspen";
        public const string PlankCherry = "plank_cherry";
        public const string PlankOak = "plank_oak";
        public const string PlankMaple = "plank_maple";
        public const string PlankHickory = "plank_hickory";
        public const string PlankPurpleheart = "plank_purpleheart";
        public const string PlankEbony = "plank_ebony";

        // Raw Gems (7)
        public const string RawAmethyst = "raw_amethyst";
        public const string RawGarnet = "raw_garnet";
        public const string RawAquamarine = "raw_aquamarine";
        public const string RawTopaz = "raw_topaz";
        public const string RawChrysoberyl = "raw_chrysoberyl";
        public const string RawRuby = "raw_ruby";
        public const string RawDiamond = "raw_diamond";

        // Processed Gems - Cut & Polished (7)
        public const string PolishedAmethyst = "polished_amethyst";
        public const string PolishedGarnet = "polished_garnet";
        public const string PolishedAquamarine = "polished_aquamarine";
        public const string PolishedTopaz = "polished_topaz";
        public const string PolishedChrysoberyl = "polished_chrysoberyl";
        public const string PolishedRuby = "polished_ruby";
        public const string PolishedDiamond = "polished_diamond";

        // Raw Ores (7)
        public const string RawGalena = "raw_galena";
        public const string RawGold = "raw_gold";
        public const string RawChalcopyrite = "raw_chalcopyrite";
        public const string RawHematite = "raw_hematite";
        public const string RawIlmenite = "raw_ilmenite";
        public const string RawWolframite = "raw_wolframite";
        public const string RawChromite = "raw_chromite";

        // Processed Ores - Refined Ingots (7)
        public const string RefinedGalena = "refined_galena";
        public const string RefinedGold = "refined_gold";
        public const string RefinedChalcopyrite = "refined_chalcopyrite";
        public const string RefinedHematite = "refined_hematite";
        public const string RefinedIlmenite = "refined_ilmenite";
        public const string RefinedWolframite = "refined_wolframite";
        public const string RefinedChromite = "refined_chromite";
    }

    /// <summary>
    /// Static registry of all 42 items: 21 raw materials and 21 processed outputs
    /// (wood planks, cut &amp; polished gems, and refined ore ingots).
    /// </summary>
    public static class ItemCatalog
    {
        private static readonly int[] WoodRawBaseValues = new int[] { 5, 12, 28, 65, 150, 340, 780 };
        private static readonly int[] OreRawBaseValues = new int[] { 8, 20, 48, 115, 270, 620, 1450 };
        private static readonly int[] GemRawBaseValues = new int[] { 12, 30, 75, 180, 430, 1000, 2400 };

        private static readonly Dictionary<string, ItemDefinition> ById;
        private static readonly IReadOnlyDictionary<string, ItemDefinition> ReadOnlyAll;
        private static readonly List<ItemDefinition> OrderedList;
        private static readonly List<ItemDefinition> RawItems;
        private static readonly List<ItemDefinition> ProcessedItems;

        public static IReadOnlyDictionary<string, ItemDefinition> All
        {
            get { return ReadOnlyAll; }
        }

        public static IReadOnlyList<ItemDefinition> AllOrdered
        {
            get { return OrderedList.AsReadOnly(); }
        }

        static ItemCatalog()
        {
            IReadOnlyList<ResourceDefinition> resources = ResourceCatalog.GetAllOrdered();
            ById = new Dictionary<string, ItemDefinition>(resources.Count * 2, StringComparer.Ordinal);
            OrderedList = new List<ItemDefinition>(resources.Count * 2);
            RawItems = new List<ItemDefinition>(resources.Count);
            ProcessedItems = new List<ItemDefinition>(resources.Count);

            for (int i = 0; i < resources.Count; i++)
            {
                ResourceDefinition res = resources[i];
                int rawValue = GetRawBaseValue(res.Category, res.HardnessTier);
                int processedValue = rawValue * 3;

                string rawDisplayName = FormatRawDisplayName(res);
                string processedDisplayName = FormatProcessedDisplayName(res);

                var rawItem = new ItemDefinition(
                    id: res.RawItemId,
                    displayName: rawDisplayName,
                    category: res.Category,
                    sourceResource: res.Type,
                    stage: ItemStage.Raw,
                    hardnessTier: res.HardnessTier,
                    baseValue: rawValue,
                    spriteName: res.RawItemId);

                var processedItem = new ItemDefinition(
                    id: res.ProcessedItemId,
                    displayName: processedDisplayName,
                    category: res.Category,
                    sourceResource: res.Type,
                    stage: ItemStage.Processed,
                    hardnessTier: res.HardnessTier,
                    baseValue: processedValue,
                    spriteName: res.ProcessedItemId);

                ById.Add(rawItem.Id, rawItem);
                ById.Add(processedItem.Id, processedItem);
                OrderedList.Add(rawItem);
                OrderedList.Add(processedItem);
                RawItems.Add(rawItem);
                ProcessedItems.Add(processedItem);
            }

            ReadOnlyAll = new ReadOnlyDictionary<string, ItemDefinition>(ById);
        }

        private static int GetRawBaseValue(ResourceCategory category, int hardnessTier)
        {
            int index = hardnessTier - 1;
            if (index < 0 || index >= 7)
            {
                throw new ArgumentOutOfRangeException(nameof(hardnessTier), hardnessTier, "HardnessTier must be in 1..7.");
            }

            switch (category)
            {
                case ResourceCategory.Wood:
                    return WoodRawBaseValues[index];
                case ResourceCategory.Ore:
                    return OreRawBaseValues[index];
                case ResourceCategory.Gem:
                    return GemRawBaseValues[index];
                default:
                    throw new ArgumentOutOfRangeException(nameof(category), category, "Unsupported ResourceCategory.");
            }
        }

        private static string FormatRawDisplayName(ResourceDefinition res)
        {
            switch (res.Category)
            {
                case ResourceCategory.Wood:
                    return res.DisplayName + " Log";
                case ResourceCategory.Gem:
                    return "Raw " + res.DisplayName;
                case ResourceCategory.Ore:
                    return res.DisplayName + " Ore";
                default:
                    return "Raw " + res.DisplayName;
            }
        }

        private static string FormatProcessedDisplayName(ResourceDefinition res)
        {
            switch (res.Category)
            {
                case ResourceCategory.Wood:
                    return res.DisplayName + " Plank";
                case ResourceCategory.Gem:
                    return "Polished " + res.DisplayName;
                case ResourceCategory.Ore:
                    return res.DisplayName + " Ingot";
                default:
                    return "Processed " + res.DisplayName;
            }
        }

        /// <summary>
        /// Gets the <see cref="ItemDefinition"/> for the given canonical snake_case item ID.
        /// </summary>
        public static ItemDefinition Get(string id)
        {
            if (id != null && ById.TryGetValue(id, out ItemDefinition def))
            {
                return def;
            }
            throw new KeyNotFoundException("Unknown item ID: " + (id ?? "<null>"));
        }

        /// <summary>
        /// Attempts to look up an item definition by canonical ID.
        /// </summary>
        public static bool TryGet(string id, out ItemDefinition definition)
        {
            if (id == null)
            {
                definition = null;
                return false;
            }
            return ById.TryGetValue(id, out definition);
        }

        /// <summary>
        /// Returns the canonical raw item ID for a resource (e.g., "raw_aspen").
        /// </summary>
        public static string GetRawItemId(ResourceType resource)
        {
            return ResourceCatalog.Get(resource).RawItemId;
        }

        /// <summary>
        /// Returns the canonical processed item ID for a resource
        /// (e.g., "plank_aspen", "polished_diamond", "refined_chromite").
        /// </summary>
        public static string GetProcessedItemId(ResourceType resource)
        {
            return ResourceCatalog.Get(resource).ProcessedItemId;
        }

        /// <summary>
        /// Returns all 21 items of the specified stage (<see cref="ItemStage.Raw"/> or <see cref="ItemStage.Processed"/>).
        /// </summary>
        public static IReadOnlyList<ItemDefinition> GetByStage(ItemStage stage)
        {
            return stage == ItemStage.Raw ? RawItems.AsReadOnly() : ProcessedItems.AsReadOnly();
        }

        /// <summary>
        /// Returns all 14 items (7 raw + 7 processed) belonging to a resource category.
        /// </summary>
        public static IReadOnlyList<ItemDefinition> GetByCategory(ResourceCategory category)
        {
            var result = new List<ItemDefinition>(14);
            for (int i = 0; i < OrderedList.Count; i++)
            {
                if (OrderedList[i].Category == category)
                {
                    result.Add(OrderedList[i]);
                }
            }
            return result.AsReadOnly();
        }
    }
}
