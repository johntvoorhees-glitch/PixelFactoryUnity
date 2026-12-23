using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using PixelFactory.Core.Grid;

namespace PixelFactory.Core.Data
{
    /// <summary>
    /// Static registry of all 13 placeable machine types:
    /// 6 conveyors, 3 processors, 3 harvesters, and 1 storage unit.
    /// </summary>
    public static class MachineCatalog
    {
        public const int DefaultMaxUpgradeLevel = 10;
        public const int BridgeMinLength = 2;
        public const int BridgeMaxLength = 8;

        private static readonly Dictionary<MachineType, MachineDefinition> ByType;
        private static readonly IReadOnlyDictionary<MachineType, MachineDefinition> ReadOnlyAll;
        private static readonly List<MachineDefinition> OrderedList;
        private static readonly Dictionary<MachineCategory, IReadOnlyList<MachineDefinition>> ByCategory;

        public static IReadOnlyDictionary<MachineType, MachineDefinition> All
        {
            get { return ReadOnlyAll; }
        }

        public static IReadOnlyList<MachineDefinition> AllOrdered
        {
            get { return OrderedList.AsReadOnly(); }
        }

        static MachineCatalog()
        {
            OrderedList = new List<MachineDefinition>(13)
            {
                // Conveyors (6)
                new MachineDefinition(
                    type: MachineType.ConveyorNormal,
                    displayName: "Conveyor Belt",
                    description: "Transports items straight from Back to Front.",
                    category: MachineCategory.Conveyor,
                    inputSides: new RelativeSide[] { RelativeSide.Back },
                    outputSides: new RelativeSide[] { RelativeSide.Front },
                    baseSpeed: 1.5f,
                    baseEfficiency: 1.0f,
                    baseBufferCapacity: 2,
                    maxUpgradeLevel: DefaultMaxUpgradeLevel,
                    minBridgeLength: 0,
                    maxBridgeLength: 0,
                    spriteName: "machine_conveyor_normal"),

                new MachineDefinition(
                    type: MachineType.ConveyorSplitter,
                    displayName: "Conveyor Splitter",
                    description: "Divides incoming Back items evenly across Front, Left, and Right outputs.",
                    category: MachineCategory.Conveyor,
                    inputSides: new RelativeSide[] { RelativeSide.Back },
                    outputSides: new RelativeSide[] { RelativeSide.Front, RelativeSide.Left, RelativeSide.Right },
                    baseSpeed: 1.5f,
                    baseEfficiency: 1.0f,
                    baseBufferCapacity: 3,
                    maxUpgradeLevel: DefaultMaxUpgradeLevel,
                    minBridgeLength: 0,
                    maxBridgeLength: 0,
                    spriteName: "machine_conveyor_splitter"),

                new MachineDefinition(
                    type: MachineType.ConveyorCombiner,
                    displayName: "Conveyor Combiner",
                    description: "Merges items from Back, Left, and Right inputs onto a single Front output.",
                    category: MachineCategory.Conveyor,
                    inputSides: new RelativeSide[] { RelativeSide.Back, RelativeSide.Left, RelativeSide.Right },
                    outputSides: new RelativeSide[] { RelativeSide.Front },
                    baseSpeed: 1.5f,
                    baseEfficiency: 1.0f,
                    baseBufferCapacity: 3,
                    maxUpgradeLevel: DefaultMaxUpgradeLevel,
                    minBridgeLength: 0,
                    maxBridgeLength: 0,
                    spriteName: "machine_conveyor_combiner"),

                new MachineDefinition(
                    type: MachineType.ConveyorCurveLeft,
                    displayName: "Left Curve Conveyor",
                    description: "Redirects items entering from the Back to exit toward the Left.",
                    category: MachineCategory.Conveyor,
                    inputSides: new RelativeSide[] { RelativeSide.Back },
                    outputSides: new RelativeSide[] { RelativeSide.Left },
                    baseSpeed: 1.5f,
                    baseEfficiency: 1.0f,
                    baseBufferCapacity: 2,
                    maxUpgradeLevel: DefaultMaxUpgradeLevel,
                    minBridgeLength: 0,
                    maxBridgeLength: 0,
                    spriteName: "machine_conveyor_curve_left"),

                new MachineDefinition(
                    type: MachineType.ConveyorCurveRight,
                    displayName: "Right Curve Conveyor",
                    description: "Redirects items entering from the Back to exit toward the Right.",
                    category: MachineCategory.Conveyor,
                    inputSides: new RelativeSide[] { RelativeSide.Back },
                    outputSides: new RelativeSide[] { RelativeSide.Right },
                    baseSpeed: 1.5f,
                    baseEfficiency: 1.0f,
                    baseBufferCapacity: 2,
                    maxUpgradeLevel: DefaultMaxUpgradeLevel,
                    minBridgeLength: 0,
                    maxBridgeLength: 0,
                    spriteName: "machine_conveyor_curve_right"),

                new MachineDefinition(
                    type: MachineType.ConveyorBridge,
                    displayName: "Conveyor Bridge",
                    description: "Carries items over 2 to 8 intermediate tiles without interfering with belts or machines underneath.",
                    category: MachineCategory.Conveyor,
                    inputSides: new RelativeSide[] { RelativeSide.Back },
                    outputSides: new RelativeSide[] { RelativeSide.Front },
                    baseSpeed: 2.0f,
                    baseEfficiency: 1.0f,
                    baseBufferCapacity: 4,
                    maxUpgradeLevel: DefaultMaxUpgradeLevel,
                    minBridgeLength: BridgeMinLength,
                    maxBridgeLength: BridgeMaxLength,
                    spriteName: "machine_conveyor_bridge_entry"),

                // Processors (3)
                new MachineDefinition(
                    type: MachineType.Sawmill,
                    displayName: "Sawmill",
                    description: "Cuts raw timber logs into finished wood planks.",
                    category: MachineCategory.Processor,
                    inputSides: new RelativeSide[] { RelativeSide.Back },
                    outputSides: new RelativeSide[] { RelativeSide.Front },
                    baseSpeed: 1.0f,
                    baseEfficiency: 1.0f,
                    baseBufferCapacity: 24,
                    maxUpgradeLevel: DefaultMaxUpgradeLevel,
                    minBridgeLength: 0,
                    maxBridgeLength: 0,
                    spriteName: "machine_sawmill"),

                new MachineDefinition(
                    type: MachineType.Polisher,
                    displayName: "Gem Polisher",
                    description: "Facets and polishes raw gemstones into luminous cut gems.",
                    category: MachineCategory.Processor,
                    inputSides: new RelativeSide[] { RelativeSide.Back },
                    outputSides: new RelativeSide[] { RelativeSide.Front },
                    baseSpeed: 1.0f,
                    baseEfficiency: 1.0f,
                    baseBufferCapacity: 24,
                    maxUpgradeLevel: DefaultMaxUpgradeLevel,
                    minBridgeLength: 0,
                    maxBridgeLength: 0,
                    spriteName: "machine_polisher"),

                new MachineDefinition(
                    type: MachineType.Refiner,
                    displayName: "Ore Refiner",
                    description: "Smelts raw metal ores into pure refined ingots.",
                    category: MachineCategory.Processor,
                    inputSides: new RelativeSide[] { RelativeSide.Back },
                    outputSides: new RelativeSide[] { RelativeSide.Front },
                    baseSpeed: 1.0f,
                    baseEfficiency: 1.0f,
                    baseBufferCapacity: 24,
                    maxUpgradeLevel: DefaultMaxUpgradeLevel,
                    minBridgeLength: 0,
                    maxBridgeLength: 0,
                    spriteName: "machine_refiner"),

                // Harvesters (3)
                new MachineDefinition(
                    type: MachineType.Drill,
                    displayName: "Mining Drill",
                    description: "Heavy rotary harvester specialized for Ores and Gems (2.5x power vs Ore & Gem, 0.75x vs Wood).",
                    category: MachineCategory.Harvester,
                    inputSides: Array.Empty<RelativeSide>(),
                    outputSides: new RelativeSide[] { RelativeSide.Front },
                    baseSpeed: 1.4f,
                    baseEfficiency: 1.0f,
                    baseBufferCapacity: 16,
                    maxUpgradeLevel: DefaultMaxUpgradeLevel,
                    minBridgeLength: 0,
                    maxBridgeLength: 0,
                    spriteName: "machine_drill"),

                new MachineDefinition(
                    type: MachineType.Sawblade,
                    displayName: "Auto Sawblade",
                    description: "High-RPM logging saw specialized for Trees (2.5x power vs Wood, 0.75x vs Ore & Gem).",
                    category: MachineCategory.Harvester,
                    inputSides: Array.Empty<RelativeSide>(),
                    outputSides: new RelativeSide[] { RelativeSide.Front },
                    baseSpeed: 1.6f,
                    baseEfficiency: 1.0f,
                    baseBufferCapacity: 16,
                    maxUpgradeLevel: DefaultMaxUpgradeLevel,
                    minBridgeLength: 0,
                    maxBridgeLength: 0,
                    spriteName: "machine_sawblade"),

                new MachineDefinition(
                    type: MachineType.RoboticArm,
                    displayName: "Robotic Arm",
                    description: "Precision harvester (2.0x power vs all resources) and smart extractor pulling from Back machines to Front.",
                    category: MachineCategory.Harvester,
                    inputSides: new RelativeSide[] { RelativeSide.Back },
                    outputSides: new RelativeSide[] { RelativeSide.Front },
                    baseSpeed: 1.8f,
                    baseEfficiency: 1.0f,
                    baseBufferCapacity: 16,
                    maxUpgradeLevel: DefaultMaxUpgradeLevel,
                    minBridgeLength: 0,
                    maxBridgeLength: 0,
                    spriteName: "machine_robotic_arm"),

                // Storage (1)
                new MachineDefinition(
                    type: MachineType.Storage,
                    displayName: "Storage Vault",
                    description: "Stores items from Left, Back, and Right inputs into the global factory inventory and feeds Front belts.",
                    category: MachineCategory.Storage,
                    inputSides: new RelativeSide[] { RelativeSide.Back, RelativeSide.Left, RelativeSide.Right },
                    outputSides: new RelativeSide[] { RelativeSide.Front },
                    baseSpeed: 2.0f,
                    baseEfficiency: 1.0f,
                    baseBufferCapacity: 250,
                    maxUpgradeLevel: DefaultMaxUpgradeLevel,
                    minBridgeLength: 0,
                    maxBridgeLength: 0,
                    spriteName: "machine_storage")
            };

            ByType = new Dictionary<MachineType, MachineDefinition>(OrderedList.Count);
            var conveyors = new List<MachineDefinition>(6);
            var processors = new List<MachineDefinition>(3);
            var harvesters = new List<MachineDefinition>(3);
            var storages = new List<MachineDefinition>(1);

            for (int i = 0; i < OrderedList.Count; i++)
            {
                MachineDefinition def = OrderedList[i];
                ByType.Add(def.Type, def);

                switch (def.Category)
                {
                    case MachineCategory.Conveyor:
                        conveyors.Add(def);
                        break;
                    case MachineCategory.Processor:
                        processors.Add(def);
                        break;
                    case MachineCategory.Harvester:
                        harvesters.Add(def);
                        break;
                    case MachineCategory.Storage:
                        storages.Add(def);
                        break;
                }
            }

            ReadOnlyAll = new ReadOnlyDictionary<MachineType, MachineDefinition>(ByType);
            ByCategory = new Dictionary<MachineCategory, IReadOnlyList<MachineDefinition>>(4)
            {
                { MachineCategory.Conveyor, conveyors.AsReadOnly() },
                { MachineCategory.Processor, processors.AsReadOnly() },
                { MachineCategory.Harvester, harvesters.AsReadOnly() },
                { MachineCategory.Storage, storages.AsReadOnly() }
            };
        }

        /// <summary>
        /// Gets the <see cref="MachineDefinition"/> for a <see cref="MachineType"/>.
        /// </summary>
        public static MachineDefinition Get(MachineType type)
        {
            if (ByType.TryGetValue(type, out MachineDefinition def))
            {
                return def;
            }
            throw new KeyNotFoundException("Unknown MachineType: " + type);
        }

        /// <summary>
        /// Attempts to retrieve the definition for a <see cref="MachineType"/>.
        /// </summary>
        public static bool TryGet(MachineType type, out MachineDefinition definition)
        {
            return ByType.TryGetValue(type, out definition);
        }

        /// <summary>
        /// Returns all machines in the requested <see cref="MachineCategory"/>.
        /// </summary>
        public static IReadOnlyList<MachineDefinition> GetByCategory(MachineCategory category)
        {
            if (ByCategory.TryGetValue(category, out IReadOnlyList<MachineDefinition> list))
            {
                return list;
            }
            throw new KeyNotFoundException("Unknown MachineCategory: " + category);
        }
    }
}
