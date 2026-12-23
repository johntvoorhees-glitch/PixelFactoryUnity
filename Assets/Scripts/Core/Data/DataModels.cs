using System;
using System.Collections.Generic;
using PixelFactory.Core.Grid;

namespace PixelFactory.Core.Data
{
    /// <summary>
    /// Broad resource family grouping for trees, gemstones, and metal ores.
    /// </summary>
    public enum ResourceCategory
    {
        Wood,
        Gem,
        Ore
    }

    /// <summary>
    /// All 21 harvestable natural resources ordered strictly from softest (tier 1)
    /// to hardest (tier 7) within each category.
    /// </summary>
    public enum ResourceType
    {
        // Trees (Wood) - soft to hard (tier 1..7)
        Aspen = 0,
        Cherry = 1,
        Oak = 2,
        Maple = 3,
        Hickory = 4,
        Purpleheart = 5,
        Ebony = 6,

        // Gems - soft to hard (tier 1..7)
        Amethyst = 10,
        Garnet = 11,
        Aquamarine = 12,
        Topaz = 13,
        Chrysoberyl = 14,
        Ruby = 15,
        Diamond = 16,

        // Ores - soft to hard (tier 1..7)
        Galena = 20,
        Gold = 21,
        Chalcopyrite = 22,
        Hematite = 23,
        Ilmenite = 24,
        Wolframite = 25,
        Chromite = 26
    }

    /// <summary>
    /// Processing stage of a factory item.
    /// </summary>
    public enum ItemStage
    {
        Raw,
        Processed
    }

    /// <summary>
    /// Functional category of a placeable machine tile.
    /// </summary>
    public enum MachineCategory
    {
        Conveyor,
        Processor,
        Harvester,
        Storage
    }

    /// <summary>
    /// All 13 placeable machine tile types.
    /// </summary>
    public enum MachineType
    {
        // Conveyors (6)
        ConveyorNormal = 0,
        ConveyorSplitter = 1,
        ConveyorCombiner = 2,
        ConveyorCurveLeft = 3,
        ConveyorCurveRight = 4,
        ConveyorBridge = 5,

        // Processors (3)
        Sawmill = 10,
        Polisher = 11,
        Refiner = 12,

        // Harvesters (3)
        Drill = 20,
        Sawblade = 21,
        RoboticArm = 22,

        // Storage (1)
        Storage = 30
    }

    /// <summary>
    /// Individual upgradeable stat track available on every placed machine.
    /// </summary>
    public enum UpgradeStat
    {
        Speed,
        Efficiency
    }

    /// <summary>
    /// Static metadata describing one of the 21 harvestable resource nodes.
    /// </summary>
    public class ResourceDefinition
    {
        public ResourceType Type { get; }
        public string DisplayName { get; }
        public ResourceCategory Category { get; }
        public int HardnessTier { get; }
        public float MaxHp { get; }
        public float RegenDurationSeconds { get; }
        public int BaseYield { get; }
        public string RawItemId { get; }
        public string ProcessedItemId { get; }
        public string PrimaryHexColor { get; }
        public string SecondaryHexColor { get; }
        public string FullSpriteName { get; }
        public string DepletedSpriteName { get; }

        public ResourceDefinition(
            ResourceType type,
            string displayName,
            ResourceCategory category,
            int hardnessTier,
            float maxHp,
            float regenDurationSeconds,
            int baseYield,
            string rawItemId,
            string processedItemId,
            string primaryHexColor,
            string secondaryHexColor,
            string fullSpriteName,
            string depletedSpriteName)
        {
            Type = type;
            DisplayName = displayName ?? throw new ArgumentNullException(nameof(displayName));
            Category = category;
            HardnessTier = hardnessTier;
            MaxHp = maxHp;
            RegenDurationSeconds = regenDurationSeconds;
            BaseYield = baseYield;
            RawItemId = rawItemId ?? throw new ArgumentNullException(nameof(rawItemId));
            ProcessedItemId = processedItemId ?? throw new ArgumentNullException(nameof(processedItemId));
            PrimaryHexColor = primaryHexColor ?? throw new ArgumentNullException(nameof(primaryHexColor));
            SecondaryHexColor = secondaryHexColor ?? throw new ArgumentNullException(nameof(secondaryHexColor));
            FullSpriteName = fullSpriteName ?? throw new ArgumentNullException(nameof(fullSpriteName));
            DepletedSpriteName = depletedSpriteName ?? throw new ArgumentNullException(nameof(depletedSpriteName));
        }

        public override string ToString()
        {
            return DisplayName + " (Tier " + HardnessTier + " " + Category + ")";
        }
    }

    /// <summary>
    /// Static metadata describing one of the 42 raw or processed items.
    /// </summary>
    public class ItemDefinition
    {
        public string Id { get; }
        public string DisplayName { get; }
        public ResourceCategory Category { get; }
        public ResourceType SourceResource { get; }
        public ItemStage Stage { get; }
        public int HardnessTier { get; }
        public int BaseValue { get; }
        public string SpriteName { get; }

        public ItemDefinition(
            string id,
            string displayName,
            ResourceCategory category,
            ResourceType sourceResource,
            ItemStage stage,
            int hardnessTier,
            int baseValue,
            string spriteName)
        {
            Id = id ?? throw new ArgumentNullException(nameof(id));
            DisplayName = displayName ?? throw new ArgumentNullException(nameof(displayName));
            Category = category;
            SourceResource = sourceResource;
            Stage = stage;
            HardnessTier = hardnessTier;
            BaseValue = baseValue;
            SpriteName = spriteName ?? throw new ArgumentNullException(nameof(spriteName));
        }

        public override string ToString()
        {
            return DisplayName + " [" + Id + "]";
        }
    }

    /// <summary>
    /// Item quantity requirement used in crafting, upgrades, and progression milestones.
    /// </summary>
    public class Ingredient
    {
        public string ItemId { get; }
        public int Amount { get; }

        public Ingredient(string itemId, int amount)
        {
            if (string.IsNullOrEmpty(itemId))
            {
                throw new ArgumentException("ItemId cannot be null or empty.", nameof(itemId));
            }
            if (amount <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(amount), "Ingredient amount must be positive.");
            }

            ItemId = itemId;
            Amount = amount;
        }

        public override string ToString()
        {
            return Amount + "x " + ItemId;
        }
    }

    /// <summary>
    /// Conversion recipe executed inside a Sawmill, Polisher, or Refiner.
    /// </summary>
    public class ProcessingRecipe
    {
        public string Id { get; }
        public MachineType ProcessorType { get; }
        public string InputItemId { get; }
        public int InputAmount { get; }
        public string OutputItemId { get; }
        public int OutputAmount { get; }
        public float BaseDurationSeconds { get; }
        public int HardnessTier { get; }

        public ProcessingRecipe(
            string id,
            MachineType processorType,
            string inputItemId,
            int inputAmount,
            string outputItemId,
            int outputAmount,
            float baseDurationSeconds,
            int hardnessTier)
        {
            Id = id ?? throw new ArgumentNullException(nameof(id));
            ProcessorType = processorType;
            InputItemId = inputItemId ?? throw new ArgumentNullException(nameof(inputItemId));
            InputAmount = inputAmount;
            OutputItemId = outputItemId ?? throw new ArgumentNullException(nameof(outputItemId));
            OutputAmount = outputAmount;
            BaseDurationSeconds = baseDurationSeconds;
            HardnessTier = hardnessTier;
        }

        public override string ToString()
        {
            return ProcessorType + ": " + InputAmount + "x " + InputItemId + " -> " + OutputAmount + "x " + OutputItemId;
        }
    }

    /// <summary>
    /// Recipe to craft one or more placeable machine tiles from processed materials.
    /// </summary>
    public class MachineCraftingRecipe
    {
        public MachineType MachineType { get; }
        public List<Ingredient> Ingredients { get; }
        public int OutputCount { get; }

        public MachineCraftingRecipe(MachineType machineType, List<Ingredient> ingredients, int outputCount = 1)
        {
            if (ingredients == null)
            {
                throw new ArgumentNullException(nameof(ingredients));
            }
            if (outputCount <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(outputCount), "OutputCount must be positive.");
            }

            MachineType = machineType;
            Ingredients = new List<Ingredient>(ingredients);
            OutputCount = outputCount;
        }

        public override string ToString()
        {
            return MachineType + " x" + OutputCount;
        }
    }

    /// <summary>
    /// Static metadata defining behavior, ports, and baseline stats for a placeable machine type.
    /// </summary>
    public class MachineDefinition
    {
        public MachineType Type { get; }
        public string DisplayName { get; }
        public string Description { get; }
        public MachineCategory Category { get; }
        public RelativeSide[] InputSides { get; }
        public RelativeSide[] OutputSides { get; }
        public float BaseSpeed { get; }
        public float BaseEfficiency { get; }
        public int BaseBufferCapacity { get; }
        public int MaxUpgradeLevel { get; }
        public int MinBridgeLength { get; }
        public int MaxBridgeLength { get; }
        public string SpriteName { get; }

        public MachineDefinition(
            MachineType type,
            string displayName,
            string description,
            MachineCategory category,
            RelativeSide[] inputSides,
            RelativeSide[] outputSides,
            float baseSpeed,
            float baseEfficiency,
            int baseBufferCapacity,
            int maxUpgradeLevel,
            int minBridgeLength,
            int maxBridgeLength,
            string spriteName)
        {
            Type = type;
            DisplayName = displayName ?? throw new ArgumentNullException(nameof(displayName));
            Description = description ?? throw new ArgumentNullException(nameof(description));
            Category = category;
            InputSides = inputSides ?? Array.Empty<RelativeSide>();
            OutputSides = outputSides ?? Array.Empty<RelativeSide>();
            BaseSpeed = baseSpeed;
            BaseEfficiency = baseEfficiency;
            BaseBufferCapacity = baseBufferCapacity;
            MaxUpgradeLevel = maxUpgradeLevel;
            MinBridgeLength = minBridgeLength;
            MaxBridgeLength = maxBridgeLength;
            SpriteName = spriteName ?? throw new ArgumentNullException(nameof(spriteName));
        }

        public override string ToString()
        {
            return DisplayName + " (" + Category + ")";
        }
    }

    /// <summary>
    /// Exponential factory progression milestone granting compounding global speed and yield multipliers.
    /// </summary>
    public class ProgressionMilestone
    {
        public int Tier { get; }
        public string Name { get; }
        public string Description { get; }
        public List<Ingredient> Requirements { get; }
        public float GlobalSpeedMultiplierBonus { get; }
        public float GlobalYieldMultiplierBonus { get; }

        public ProgressionMilestone(
            int tier,
            string name,
            string description,
            List<Ingredient> requirements,
            float globalSpeedMultiplierBonus,
            float globalYieldMultiplierBonus)
        {
            if (requirements == null)
            {
                throw new ArgumentNullException(nameof(requirements));
            }

            Tier = tier;
            Name = name ?? throw new ArgumentNullException(nameof(name));
            Description = description ?? throw new ArgumentNullException(nameof(description));
            Requirements = new List<Ingredient>(requirements);
            GlobalSpeedMultiplierBonus = globalSpeedMultiplierBonus;
            GlobalYieldMultiplierBonus = globalYieldMultiplierBonus;
        }

        public override string ToString()
        {
            return "Tier " + Tier + ": " + Name;
        }
    }
}
