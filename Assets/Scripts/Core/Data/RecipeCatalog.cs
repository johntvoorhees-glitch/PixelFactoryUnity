using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace PixelFactory.Core.Data
{
    /// <summary>
    /// Static registry of all processing recipes, machine crafting recipes,
    /// exponential Speed &amp; Efficiency upgrade cost formulas, and 7 compounding ProgressionMilestones.
    /// </summary>
    public static class RecipeCatalog
    {
        private static readonly float[] WoodProcessingDurations = new float[] { 1.5f, 2.2f, 3.2f, 4.5f, 6.2f, 8.5f, 11.5f };
        private static readonly float[] OreProcessingDurations = new float[] { 2.0f, 3.0f, 4.4f, 6.2f, 8.6f, 11.8f, 16.0f };
        private static readonly float[] GemProcessingDurations = new float[] { 2.4f, 3.6f, 5.2f, 7.4f, 10.2f, 14.0f, 19.0f };

        private static readonly string[] PlankByTier = new string[]
        {
            ItemIds.PlankAspen,
            ItemIds.PlankCherry,
            ItemIds.PlankOak,
            ItemIds.PlankMaple,
            ItemIds.PlankHickory,
            ItemIds.PlankPurpleheart,
            ItemIds.PlankEbony
        };

        private static readonly string[] PolishedByTier = new string[]
        {
            ItemIds.PolishedAmethyst,
            ItemIds.PolishedGarnet,
            ItemIds.PolishedAquamarine,
            ItemIds.PolishedTopaz,
            ItemIds.PolishedChrysoberyl,
            ItemIds.PolishedRuby,
            ItemIds.PolishedDiamond
        };

        private static readonly string[] RefinedByTier = new string[]
        {
            ItemIds.RefinedGalena,
            ItemIds.RefinedGold,
            ItemIds.RefinedChalcopyrite,
            ItemIds.RefinedHematite,
            ItemIds.RefinedIlmenite,
            ItemIds.RefinedWolframite,
            ItemIds.RefinedChromite
        };

        private static readonly List<ProcessingRecipe> AllProcessingRecipes;
        private static readonly Dictionary<string, ProcessingRecipe> ProcessingById;
        private static readonly Dictionary<MachineType, Dictionary<string, ProcessingRecipe>> ProcessingLookup;
        private static readonly Dictionary<MachineType, IReadOnlyList<ProcessingRecipe>> ProcessingByProcessor;

        private static readonly Dictionary<MachineType, MachineCraftingRecipe> MachineRecipesByType;
        private static readonly IReadOnlyDictionary<MachineType, MachineCraftingRecipe> ReadOnlyMachineRecipes;

        private static readonly List<ProgressionMilestone> MilestoneList;

        public static IReadOnlyList<ProcessingRecipe> ProcessingRecipes
        {
            get { return AllProcessingRecipes.AsReadOnly(); }
        }

        public static IReadOnlyDictionary<MachineType, MachineCraftingRecipe> MachineRecipes
        {
            get { return ReadOnlyMachineRecipes; }
        }

        public static IReadOnlyList<ProgressionMilestone> Milestones
        {
            get { return MilestoneList.AsReadOnly(); }
        }

        static RecipeCatalog()
        {
            // 1. Build all 21 processing recipes (7 Sawmill, 7 Polisher, 7 Refiner)
            IReadOnlyList<ResourceDefinition> resources = ResourceCatalog.GetAllOrdered();
            AllProcessingRecipes = new List<ProcessingRecipe>(resources.Count);
            ProcessingById = new Dictionary<string, ProcessingRecipe>(resources.Count, StringComparer.Ordinal);
            ProcessingLookup = new Dictionary<MachineType, Dictionary<string, ProcessingRecipe>>(3)
            {
                { MachineType.Sawmill, new Dictionary<string, ProcessingRecipe>(7, StringComparer.Ordinal) },
                { MachineType.Polisher, new Dictionary<string, ProcessingRecipe>(7, StringComparer.Ordinal) },
                { MachineType.Refiner, new Dictionary<string, ProcessingRecipe>(7, StringComparer.Ordinal) }
            };

            var sawmillList = new List<ProcessingRecipe>(7);
            var polisherList = new List<ProcessingRecipe>(7);
            var refinerList = new List<ProcessingRecipe>(7);

            for (int i = 0; i < resources.Count; i++)
            {
                ResourceDefinition res = resources[i];
                MachineType processorType;
                float duration;

                switch (res.Category)
                {
                    case ResourceCategory.Wood:
                        processorType = MachineType.Sawmill;
                        duration = WoodProcessingDurations[res.HardnessTier - 1];
                        break;
                    case ResourceCategory.Gem:
                        processorType = MachineType.Polisher;
                        duration = GemProcessingDurations[res.HardnessTier - 1];
                        break;
                    case ResourceCategory.Ore:
                        processorType = MachineType.Refiner;
                        duration = OreProcessingDurations[res.HardnessTier - 1];
                        break;
                    default:
                        throw new ArgumentOutOfRangeException();
                }

                string recipeId = "process_" + res.Type.ToString().ToLowerInvariant();
                var recipe = new ProcessingRecipe(
                    id: recipeId,
                    processorType: processorType,
                    inputItemId: res.RawItemId,
                    inputAmount: 1,
                    outputItemId: res.ProcessedItemId,
                    outputAmount: 1,
                    baseDurationSeconds: duration,
                    hardnessTier: res.HardnessTier);

                AllProcessingRecipes.Add(recipe);
                ProcessingById.Add(recipe.Id, recipe);
                ProcessingLookup[processorType].Add(recipe.InputItemId, recipe);

                if (processorType == MachineType.Sawmill)
                {
                    sawmillList.Add(recipe);
                }
                else if (processorType == MachineType.Polisher)
                {
                    polisherList.Add(recipe);
                }
                else
                {
                    refinerList.Add(recipe);
                }
            }

            ProcessingByProcessor = new Dictionary<MachineType, IReadOnlyList<ProcessingRecipe>>(3)
            {
                { MachineType.Sawmill, sawmillList.AsReadOnly() },
                { MachineType.Polisher, polisherList.AsReadOnly() },
                { MachineType.Refiner, refinerList.AsReadOnly() }
            };

            // 2. Build crafting recipes for all 13 placeable machine types using processed materials
            MachineRecipesByType = new Dictionary<MachineType, MachineCraftingRecipe>(13)
            {
                {
                    MachineType.ConveyorNormal,
                    new MachineCraftingRecipe(
                        MachineType.ConveyorNormal,
                        new List<Ingredient>
                        {
                            new Ingredient(ItemIds.PlankAspen, 2),
                            new Ingredient(ItemIds.RefinedGalena, 1)
                        },
                        outputCount: 4)
                },
                {
                    MachineType.ConveyorCurveLeft,
                    new MachineCraftingRecipe(
                        MachineType.ConveyorCurveLeft,
                        new List<Ingredient>
                        {
                            new Ingredient(ItemIds.PlankAspen, 2),
                            new Ingredient(ItemIds.RefinedGalena, 1)
                        },
                        outputCount: 2)
                },
                {
                    MachineType.ConveyorCurveRight,
                    new MachineCraftingRecipe(
                        MachineType.ConveyorCurveRight,
                        new List<Ingredient>
                        {
                            new Ingredient(ItemIds.PlankAspen, 2),
                            new Ingredient(ItemIds.RefinedGalena, 1)
                        },
                        outputCount: 2)
                },
                {
                    MachineType.ConveyorSplitter,
                    new MachineCraftingRecipe(
                        MachineType.ConveyorSplitter,
                        new List<Ingredient>
                        {
                            new Ingredient(ItemIds.PlankAspen, 3),
                            new Ingredient(ItemIds.RefinedGalena, 2),
                            new Ingredient(ItemIds.PolishedAmethyst, 1)
                        },
                        outputCount: 1)
                },
                {
                    MachineType.ConveyorCombiner,
                    new MachineCraftingRecipe(
                        MachineType.ConveyorCombiner,
                        new List<Ingredient>
                        {
                            new Ingredient(ItemIds.PlankAspen, 3),
                            new Ingredient(ItemIds.RefinedGalena, 2),
                            new Ingredient(ItemIds.PolishedAmethyst, 1)
                        },
                        outputCount: 1)
                },
                {
                    MachineType.ConveyorBridge,
                    new MachineCraftingRecipe(
                        MachineType.ConveyorBridge,
                        new List<Ingredient>
                        {
                            new Ingredient(ItemIds.PlankAspen, 4),
                            new Ingredient(ItemIds.RefinedGalena, 3),
                            new Ingredient(ItemIds.PolishedAmethyst, 2)
                        },
                        outputCount: 1)
                },
                {
                    MachineType.Sawmill,
                    new MachineCraftingRecipe(
                        MachineType.Sawmill,
                        new List<Ingredient>
                        {
                            new Ingredient(ItemIds.PlankAspen, 6),
                            new Ingredient(ItemIds.RefinedGalena, 3)
                        },
                        outputCount: 1)
                },
                {
                    MachineType.Refiner,
                    new MachineCraftingRecipe(
                        MachineType.Refiner,
                        new List<Ingredient>
                        {
                            new Ingredient(ItemIds.PlankAspen, 4),
                            new Ingredient(ItemIds.RefinedGalena, 5),
                            new Ingredient(ItemIds.PolishedAmethyst, 2)
                        },
                        outputCount: 1)
                },
                {
                    MachineType.Polisher,
                    new MachineCraftingRecipe(
                        MachineType.Polisher,
                        new List<Ingredient>
                        {
                            new Ingredient(ItemIds.PlankAspen, 4),
                            new Ingredient(ItemIds.RefinedGalena, 4),
                            new Ingredient(ItemIds.PolishedAmethyst, 3)
                        },
                        outputCount: 1)
                },
                {
                    MachineType.Sawblade,
                    new MachineCraftingRecipe(
                        MachineType.Sawblade,
                        new List<Ingredient>
                        {
                            new Ingredient(ItemIds.PlankAspen, 5),
                            new Ingredient(ItemIds.RefinedGalena, 4),
                            new Ingredient(ItemIds.PolishedAmethyst, 1)
                        },
                        outputCount: 1)
                },
                {
                    MachineType.Drill,
                    new MachineCraftingRecipe(
                        MachineType.Drill,
                        new List<Ingredient>
                        {
                            new Ingredient(ItemIds.PlankAspen, 3),
                            new Ingredient(ItemIds.RefinedGalena, 6),
                            new Ingredient(ItemIds.PolishedAmethyst, 2)
                        },
                        outputCount: 1)
                },
                {
                    MachineType.RoboticArm,
                    new MachineCraftingRecipe(
                        MachineType.RoboticArm,
                        new List<Ingredient>
                        {
                            new Ingredient(ItemIds.PlankCherry, 4),
                            new Ingredient(ItemIds.RefinedGold, 4),
                            new Ingredient(ItemIds.PolishedGarnet, 3)
                        },
                        outputCount: 1)
                },
                {
                    MachineType.Storage,
                    new MachineCraftingRecipe(
                        MachineType.Storage,
                        new List<Ingredient>
                        {
                            new Ingredient(ItemIds.PlankAspen, 8),
                            new Ingredient(ItemIds.RefinedGalena, 4),
                            new Ingredient(ItemIds.PolishedAmethyst, 1)
                        },
                        outputCount: 1)
                }
            };

            ReadOnlyMachineRecipes = new ReadOnlyDictionary<MachineType, MachineCraftingRecipe>(MachineRecipesByType);

            // 3. Build 7 exponential ProgressionMilestones with compounding global multipliers
            MilestoneList = new List<ProgressionMilestone>(7)
            {
                new ProgressionMilestone(
                    tier: 1,
                    name: "Timber & Stone Foundations",
                    description: "Establish automated Tier 1 harvesting and processing pipelines.",
                    requirements: new List<Ingredient>
                    {
                        new Ingredient(ItemIds.PlankAspen, 15),
                        new Ingredient(ItemIds.RefinedGalena, 10),
                        new Ingredient(ItemIds.PolishedAmethyst, 8)
                    },
                    globalSpeedMultiplierBonus: 0.25f,
                    globalYieldMultiplierBonus: 0.20f),

                new ProgressionMilestone(
                    tier: 2,
                    name: "Gilded Workshop",
                    description: "Scale production into Cherry lumber, Gold ingots, and Garnet crystals.",
                    requirements: new List<Ingredient>
                    {
                        new Ingredient(ItemIds.PlankCherry, 35),
                        new Ingredient(ItemIds.RefinedGold, 25),
                        new Ingredient(ItemIds.PolishedGarnet, 20)
                    },
                    globalSpeedMultiplierBonus: 0.35f,
                    globalYieldMultiplierBonus: 0.30f),

                new ProgressionMilestone(
                    tier: 3,
                    name: "Copper & Crystal Conduits",
                    description: "Master multi-lane splitters, bridges, and Tier 3 resource refinement.",
                    requirements: new List<Ingredient>
                    {
                        new Ingredient(ItemIds.PlankOak, 80),
                        new Ingredient(ItemIds.RefinedChalcopyrite, 60),
                        new Ingredient(ItemIds.PolishedAquamarine, 45)
                    },
                    globalSpeedMultiplierBonus: 0.50f,
                    globalYieldMultiplierBonus: 0.40f),

                new ProgressionMilestone(
                    tier: 4,
                    name: "Ironclad Automation",
                    description: "Reinforce every assembly line with Maple, Hematite steel, and Topaz optics.",
                    requirements: new List<Ingredient>
                    {
                        new Ingredient(ItemIds.PlankMaple, 180),
                        new Ingredient(ItemIds.RefinedHematite, 140),
                        new Ingredient(ItemIds.PolishedTopaz, 100)
                    },
                    globalSpeedMultiplierBonus: 0.75f,
                    globalYieldMultiplierBonus: 0.60f),

                new ProgressionMilestone(
                    tier: 5,
                    name: "Titanium Resonance",
                    description: "Harness high-hardness Hickory, Ilmenite alloys, and Chrysoberyl resonators.",
                    requirements: new List<Ingredient>
                    {
                        new Ingredient(ItemIds.PlankHickory, 400),
                        new Ingredient(ItemIds.RefinedIlmenite, 320),
                        new Ingredient(ItemIds.PolishedChrysoberyl, 240)
                    },
                    globalSpeedMultiplierBonus: 1.10f,
                    globalYieldMultiplierBonus: 0.85f),

                new ProgressionMilestone(
                    tier: 6,
                    name: "Tungsten & Ruby Hyperfactory",
                    description: "Overdrive factory throughput using Purpleheart, Wolframite, and Ruby cores.",
                    requirements: new List<Ingredient>
                    {
                        new Ingredient(ItemIds.PlankPurpleheart, 900),
                        new Ingredient(ItemIds.RefinedWolframite, 720),
                        new Ingredient(ItemIds.PolishedRuby, 550)
                    },
                    globalSpeedMultiplierBonus: 1.60f,
                    globalYieldMultiplierBonus: 1.25f),

                new ProgressionMilestone(
                    tier: 7,
                    name: "Ebony & Diamond Singularity",
                    description: "Achieve apex exponential production with Ebony, Chromite, and Diamond.",
                    requirements: new List<Ingredient>
                    {
                        new Ingredient(ItemIds.PlankEbony, 2000),
                        new Ingredient(ItemIds.RefinedChromite, 1600),
                        new Ingredient(ItemIds.PolishedDiamond, 1250)
                    },
                    globalSpeedMultiplierBonus: 2.50f,
                    globalYieldMultiplierBonus: 2.00f)
            };
        }

        /// <summary>
        /// Looks up the processing recipe for a given processor machine and raw input item ID.
        /// Returns null if the processor cannot process that item.
        /// </summary>
        public static ProcessingRecipe GetProcessingRecipe(MachineType processor, string inputItemId)
        {
            if (string.IsNullOrEmpty(inputItemId))
            {
                return null;
            }

            if (ProcessingLookup.TryGetValue(processor, out Dictionary<string, ProcessingRecipe> byInput) &&
                byInput.TryGetValue(inputItemId, out ProcessingRecipe recipe))
            {
                return recipe;
            }

            return null;
        }

        /// <summary>
        /// Looks up a processing recipe by its canonical recipe ID (e.g., "process_aspen").
        /// Returns null if not found.
        /// </summary>
        public static ProcessingRecipe GetProcessingRecipeById(string recipeId)
        {
            if (string.IsNullOrEmpty(recipeId))
            {
                return null;
            }

            return ProcessingById.TryGetValue(recipeId, out ProcessingRecipe recipe) ? recipe : null;
        }

        /// <summary>
        /// Returns all 7 processing recipes supported by a processor machine type.
        /// Returns an empty list for non-processor machine types.
        /// </summary>
        public static IReadOnlyList<ProcessingRecipe> GetRecipesForProcessor(MachineType processor)
        {
            if (ProcessingByProcessor.TryGetValue(processor, out IReadOnlyList<ProcessingRecipe> recipes))
            {
                return recipes;
            }
            return Array.Empty<ProcessingRecipe>();
        }

        /// <summary>
        /// Gets the crafting recipe for the specified <see cref="MachineType"/>.
        /// </summary>
        public static MachineCraftingRecipe GetMachineRecipe(MachineType type)
        {
            if (MachineRecipesByType.TryGetValue(type, out MachineCraftingRecipe recipe))
            {
                return recipe;
            }
            throw new KeyNotFoundException("No crafting recipe registered for MachineType: " + type);
        }

        /// <summary>
        /// Computes the exponentially scaling ingredient cost to upgrade a machine's
        /// Speed or Efficiency to <paramref name="nextLevel"/> (valid range: 2..MaxUpgradeLevel).
        /// Returns an empty list if <paramref name="nextLevel"/> is outside valid upgrade bounds.
        /// </summary>
        public static List<Ingredient> GetUpgradeCost(MachineType type, UpgradeStat stat, int nextLevel)
        {
            MachineDefinition def = MachineCatalog.Get(type);
            if (nextLevel < 2 || nextLevel > def.MaxUpgradeLevel)
            {
                return new List<Ingredient>();
            }

            int step = nextLevel - 2; // 0 for level 2 .. 8 for level 10
            int tierIndex = Math.Min(6, step); // 0..6 mapping cleanly across tiers 1..7
            double growth = Math.Pow(1.75, step);
            int baseScale = GetMachineUpgradeBaseScale(type, def.Category);

            string plankId = PlankByTier[tierIndex];
            string oreId = RefinedByTier[tierIndex];
            string gemId = PolishedByTier[tierIndex];

            int primaryAmount = Math.Max(2, (int)Math.Ceiling(baseScale * growth));
            int secondaryAmount = Math.Max(1, (int)Math.Ceiling(baseScale * 0.65 * growth));

            var cost = new List<Ingredient>(3);
            if (stat == UpgradeStat.Speed)
            {
                // Speed upgrades emphasize refined ore mechanisms + structural planks, adding gems at level 4+
                cost.Add(new Ingredient(oreId, primaryAmount));
                cost.Add(new Ingredient(plankId, secondaryAmount));
                if (nextLevel >= 4)
                {
                    int catalystAmount = Math.Max(1, (int)Math.Ceiling(baseScale * 0.45 * Math.Pow(1.75, nextLevel - 4)));
                    cost.Add(new Ingredient(gemId, catalystAmount));
                }
            }
            else
            {
                // Efficiency upgrades emphasize polished gem resonators + planks, adding refined ore casings at level 4+
                cost.Add(new Ingredient(gemId, primaryAmount));
                cost.Add(new Ingredient(plankId, secondaryAmount));
                if (nextLevel >= 4)
                {
                    int casingAmount = Math.Max(1, (int)Math.Ceiling(baseScale * 0.45 * Math.Pow(1.75, nextLevel - 4)));
                    cost.Add(new Ingredient(oreId, casingAmount));
                }
            }

            return cost;
        }

        /// <summary>
        /// Gets the progression milestone for a 1-based tier (1..7), or null if out of range.
        /// </summary>
        public static ProgressionMilestone GetMilestone(int tier)
        {
            int index = tier - 1;
            if (index < 0 || index >= MilestoneList.Count)
            {
                return null;
            }
            return MilestoneList[index];
        }

        /// <summary>
        /// Computes the compounded global speed multiplier from all unlocked milestones up to <paramref name="unlockedTier"/>.
        /// </summary>
        public static float GetCompoundedSpeedMultiplier(int unlockedTier)
        {
            float mult = 1.0f;
            int clamped = Math.Min(unlockedTier, MilestoneList.Count);
            for (int i = 0; i < clamped; i++)
            {
                mult *= 1.0f + MilestoneList[i].GlobalSpeedMultiplierBonus;
            }
            return mult;
        }

        /// <summary>
        /// Computes the compounded global yield multiplier from all unlocked milestones up to <paramref name="unlockedTier"/>.
        /// </summary>
        public static float GetCompoundedYieldMultiplier(int unlockedTier)
        {
            float mult = 1.0f;
            int clamped = Math.Min(unlockedTier, MilestoneList.Count);
            for (int i = 0; i < clamped; i++)
            {
                mult *= 1.0f + MilestoneList[i].GlobalYieldMultiplierBonus;
            }
            return mult;
        }

        /// <summary>
        /// Exponential speed multiplier granted by a machine's SpeedLevel (1..10).
        /// </summary>
        public static float GetSpeedMultiplierForLevel(int level)
        {
            if (level <= 1)
            {
                return 1.0f;
            }
            return (float)Math.Pow(1.30, level - 1);
        }

        /// <summary>
        /// Exponential efficiency/yield multiplier granted by a machine's EfficiencyLevel (1..10).
        /// </summary>
        public static float GetEfficiencyMultiplierForLevel(int level)
        {
            if (level <= 1)
            {
                return 1.0f;
            }
            return (float)Math.Pow(1.22, level - 1);
        }

        /// <summary>
        /// Buffer capacity multiplier granted by a machine's EfficiencyLevel (1..10).
        /// </summary>
        public static float GetBufferCapacityMultiplierForLevel(int level)
        {
            if (level <= 1)
            {
                return 1.0f;
            }
            return (float)Math.Pow(1.35, level - 1);
        }

        private static int GetMachineUpgradeBaseScale(MachineType type, MachineCategory category)
        {
            switch (type)
            {
                case MachineType.ConveyorNormal:
                case MachineType.ConveyorCurveLeft:
                case MachineType.ConveyorCurveRight:
                    return 3;
                case MachineType.ConveyorSplitter:
                case MachineType.ConveyorCombiner:
                    return 4;
                case MachineType.ConveyorBridge:
                    return 5;
                case MachineType.Storage:
                    return 5;
                case MachineType.RoboticArm:
                    return 7;
                default:
                    return category == MachineCategory.Conveyor ? 3 : 6;
            }
        }
    }
}
