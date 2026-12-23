using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace PixelFactory.Core.Data
{
    /// <summary>
    /// Static registry of all 21 harvestable resources (7 trees, 7 gems, 7 ores)
    /// ordered strictly from softest (HardnessTier 1) to hardest (HardnessTier 7).
    /// </summary>
    public static class ResourceCatalog
    {
        private static readonly Dictionary<ResourceType, ResourceDefinition> ByType;
        private static readonly IReadOnlyDictionary<ResourceType, ResourceDefinition> ReadOnlyAll;
        private static readonly List<ResourceDefinition> OrderedList;
        private static readonly Dictionary<ResourceCategory, IReadOnlyList<ResourceDefinition>> ByCategory;

        public static IReadOnlyDictionary<ResourceType, ResourceDefinition> All
        {
            get { return ReadOnlyAll; }
        }

        static ResourceCatalog()
        {
            OrderedList = new List<ResourceDefinition>(21)
            {
                // Trees (Wood) - soft to hard (tier 1..7)
                CreateResource(
                    ResourceType.Aspen, "Aspen", ResourceCategory.Wood, 1,
                    maxHp: 10f, regenDurationSeconds: 4f, baseYield: 1,
                    primaryHex: "#E8DFC5", secondaryHex: "#8FBF5A"),
                CreateResource(
                    ResourceType.Cherry, "Cherry", ResourceCategory.Wood, 2,
                    maxHp: 22f, regenDurationSeconds: 8f, baseYield: 1,
                    primaryHex: "#B85A4A", secondaryHex: "#F2A7B8"),
                CreateResource(
                    ResourceType.Oak, "Oak", ResourceCategory.Wood, 3,
                    maxHp: 45f, regenDurationSeconds: 14f, baseYield: 1,
                    primaryHex: "#7A5638", secondaryHex: "#4E7F3B"),
                CreateResource(
                    ResourceType.Maple, "Maple", ResourceCategory.Wood, 4,
                    maxHp: 90f, regenDurationSeconds: 22f, baseYield: 1,
                    primaryHex: "#9E5E35", secondaryHex: "#D95B26"),
                CreateResource(
                    ResourceType.Hickory, "Hickory", ResourceCategory.Wood, 5,
                    maxHp: 175f, regenDurationSeconds: 34f, baseYield: 2,
                    primaryHex: "#6B4C3B", secondaryHex: "#4A6B3A"),
                CreateResource(
                    ResourceType.Purpleheart, "Purpleheart", ResourceCategory.Wood, 6,
                    maxHp: 340f, regenDurationSeconds: 50f, baseYield: 2,
                    primaryHex: "#6A2C70", secondaryHex: "#9E47A6"),
                CreateResource(
                    ResourceType.Ebony, "Ebony", ResourceCategory.Wood, 7,
                    maxHp: 650f, regenDurationSeconds: 72f, baseYield: 2,
                    primaryHex: "#242126", secondaryHex: "#47414D"),

                // Gems - soft to hard (tier 1..7)
                CreateResource(
                    ResourceType.Amethyst, "Amethyst", ResourceCategory.Gem, 1,
                    maxHp: 20f, regenDurationSeconds: 6f, baseYield: 1,
                    primaryHex: "#9B5DE5", secondaryHex: "#D3B3FF"),
                CreateResource(
                    ResourceType.Garnet, "Garnet", ResourceCategory.Gem, 2,
                    maxHp: 42f, regenDurationSeconds: 12f, baseYield: 1,
                    primaryHex: "#9E1B32", secondaryHex: "#E04F5F"),
                CreateResource(
                    ResourceType.Aquamarine, "Aquamarine", ResourceCategory.Gem, 3,
                    maxHp: 85f, regenDurationSeconds: 20f, baseYield: 1,
                    primaryHex: "#3EC1D3", secondaryHex: "#A8F0F5"),
                CreateResource(
                    ResourceType.Topaz, "Topaz", ResourceCategory.Gem, 4,
                    maxHp: 170f, regenDurationSeconds: 32f, baseYield: 1,
                    primaryHex: "#F4A226", secondaryHex: "#FFE082"),
                CreateResource(
                    ResourceType.Chrysoberyl, "Chrysoberyl", ResourceCategory.Gem, 5,
                    maxHp: 330f, regenDurationSeconds: 48f, baseYield: 2,
                    primaryHex: "#A8C92A", secondaryHex: "#E4F57A"),
                CreateResource(
                    ResourceType.Ruby, "Ruby", ResourceCategory.Gem, 6,
                    maxHp: 640f, regenDurationSeconds: 70f, baseYield: 2,
                    primaryHex: "#D90429", secondaryHex: "#FF6B81"),
                CreateResource(
                    ResourceType.Diamond, "Diamond", ResourceCategory.Gem, 7,
                    maxHp: 1250f, regenDurationSeconds: 100f, baseYield: 2,
                    primaryHex: "#D8F3FF", secondaryHex: "#FFFFFF"),

                // Ores - soft to hard (tier 1..7)
                CreateResource(
                    ResourceType.Galena, "Galena", ResourceCategory.Ore, 1,
                    maxHp: 15f, regenDurationSeconds: 5f, baseYield: 1,
                    primaryHex: "#6C757D", secondaryHex: "#ADB5BD"),
                CreateResource(
                    ResourceType.Gold, "Gold", ResourceCategory.Ore, 2,
                    maxHp: 32f, regenDurationSeconds: 10f, baseYield: 1,
                    primaryHex: "#E6B800", secondaryHex: "#FFF07C"),
                CreateResource(
                    ResourceType.Chalcopyrite, "Chalcopyrite", ResourceCategory.Ore, 3,
                    maxHp: 65f, regenDurationSeconds: 17f, baseYield: 1,
                    primaryHex: "#C67D3B", secondaryHex: "#E8B84B"),
                CreateResource(
                    ResourceType.Hematite, "Hematite", ResourceCategory.Ore, 4,
                    maxHp: 130f, regenDurationSeconds: 27f, baseYield: 1,
                    primaryHex: "#7D3C3C", secondaryHex: "#B5655C"),
                CreateResource(
                    ResourceType.Ilmenite, "Ilmenite", ResourceCategory.Ore, 5,
                    maxHp: 250f, regenDurationSeconds: 41f, baseYield: 2,
                    primaryHex: "#4A5568", secondaryHex: "#8EA2B8"),
                CreateResource(
                    ResourceType.Wolframite, "Wolframite", ResourceCategory.Ore, 6,
                    maxHp: 480f, regenDurationSeconds: 60f, baseYield: 2,
                    primaryHex: "#3A3D45", secondaryHex: "#7C8798"),
                CreateResource(
                    ResourceType.Chromite, "Chromite", ResourceCategory.Ore, 7,
                    maxHp: 920f, regenDurationSeconds: 86f, baseYield: 2,
                    primaryHex: "#2F3E46", secondaryHex: "#84A98C")
            };

            ByType = new Dictionary<ResourceType, ResourceDefinition>(OrderedList.Count);
            var woodList = new List<ResourceDefinition>(7);
            var gemList = new List<ResourceDefinition>(7);
            var oreList = new List<ResourceDefinition>(7);

            for (int i = 0; i < OrderedList.Count; i++)
            {
                ResourceDefinition def = OrderedList[i];
                ByType.Add(def.Type, def);

                switch (def.Category)
                {
                    case ResourceCategory.Wood:
                        woodList.Add(def);
                        break;
                    case ResourceCategory.Gem:
                        gemList.Add(def);
                        break;
                    case ResourceCategory.Ore:
                        oreList.Add(def);
                        break;
                }
            }

            ReadOnlyAll = new ReadOnlyDictionary<ResourceType, ResourceDefinition>(ByType);
            ByCategory = new Dictionary<ResourceCategory, IReadOnlyList<ResourceDefinition>>(3)
            {
                { ResourceCategory.Wood, woodList.AsReadOnly() },
                { ResourceCategory.Gem, gemList.AsReadOnly() },
                { ResourceCategory.Ore, oreList.AsReadOnly() }
            };
        }

        private static ResourceDefinition CreateResource(
            ResourceType type,
            string displayName,
            ResourceCategory category,
            int hardnessTier,
            float maxHp,
            float regenDurationSeconds,
            int baseYield,
            string primaryHex,
            string secondaryHex)
        {
            string key = type.ToString().ToLowerInvariant();
            string rawItemId = "raw_" + key;
            string processedPrefix;
            switch (category)
            {
                case ResourceCategory.Wood:
                    processedPrefix = "plank_";
                    break;
                case ResourceCategory.Gem:
                    processedPrefix = "polished_";
                    break;
                case ResourceCategory.Ore:
                    processedPrefix = "refined_";
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(category), category, "Unsupported resource category.");
            }

            return new ResourceDefinition(
                type: type,
                displayName: displayName,
                category: category,
                hardnessTier: hardnessTier,
                maxHp: maxHp,
                regenDurationSeconds: regenDurationSeconds,
                baseYield: baseYield,
                rawItemId: rawItemId,
                processedItemId: processedPrefix + key,
                primaryHexColor: primaryHex,
                secondaryHexColor: secondaryHex,
                fullSpriteName: "res_" + key,
                depletedSpriteName: "res_" + key + "_depleted");
        }

        /// <summary>
        /// Gets the resource definition for the given <see cref="ResourceType"/>.
        /// </summary>
        public static ResourceDefinition Get(ResourceType type)
        {
            if (ByType.TryGetValue(type, out ResourceDefinition def))
            {
                return def;
            }
            throw new KeyNotFoundException("Unknown ResourceType: " + type);
        }

        /// <summary>
        /// Attempts to retrieve the definition for a <see cref="ResourceType"/>.
        /// </summary>
        public static bool TryGet(ResourceType type, out ResourceDefinition definition)
        {
            return ByType.TryGetValue(type, out definition);
        }

        /// <summary>
        /// Returns the 7 resources in the specified category ordered softest (tier 1) to hardest (tier 7).
        /// </summary>
        public static IReadOnlyList<ResourceDefinition> GetByCategory(ResourceCategory category)
        {
            if (ByCategory.TryGetValue(category, out IReadOnlyList<ResourceDefinition> list))
            {
                return list;
            }
            throw new KeyNotFoundException("Unknown ResourceCategory: " + category);
        }

        /// <summary>
        /// Returns all 21 resources ordered by category (Wood, Gem, Ore) and soft-to-hard (tier 1..7).
        /// </summary>
        public static IReadOnlyList<ResourceDefinition> GetAllOrdered()
        {
            return OrderedList.AsReadOnly();
        }

        /// <summary>
        /// Returns the 3 resources (Wood, Gem, Ore) belonging to a specific hardness tier (1..7).
        /// </summary>
        public static IReadOnlyList<ResourceDefinition> GetByTier(int hardnessTier)
        {
            var result = new List<ResourceDefinition>(3);
            for (int i = 0; i < OrderedList.Count; i++)
            {
                if (OrderedList[i].HardnessTier == hardnessTier)
                {
                    result.Add(OrderedList[i]);
                }
            }
            return result.AsReadOnly();
        }
    }
}
