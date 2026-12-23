using System;
using System.Collections.Generic;
using PixelFactory.Core.Data;
using PixelFactory.Core.Grid;
using PixelFactory.Core.Simulation;

namespace PixelFactory.Tests
{
    [TestClass]
    public class UpgradeCraftingProgressionTests
    {
        private static FactorySimulation CreateBlankSim(int width = 32, int height = 32)
        {
            return FactorySimulation.CreateForRestore(new TileGrid(width, height), seed: 303);
        }

        private static void GrantIngredients(FactorySimulation sim, IReadOnlyList<Ingredient> ingredients, int multiplier = 1)
        {
            foreach (Ingredient ing in ingredients)
            {
                sim.AddPlayerItem(ing.ItemId, ing.Amount * multiplier);
            }
        }

        [TestMethod]
        public void SpeedAndEfficiencyUpgrades_WorkOnAll13MachineTypes_AndIncreaseStatsMeasurably()
        {
            FactorySimulation sim = CreateBlankSim(32, 32);
            IReadOnlyList<MachineDefinition> allDefs = MachineCatalog.AllOrdered;
            Assert.AreEqual(13, allDefs.Count);

            for (int i = 0; i < allDefs.Count; i++)
            {
                MachineDefinition def = allDefs[i];
                GridPos pos = new GridPos(4 + (i % 4) * 5, 4 + (i / 4) * 5);

                Assert.IsTrue(sim.PlaceMachine(def.Type, pos, Direction.East, bridgeLength: 2, consumeFromInventory: false),
                    $"Failed to place {def.Type}.");
                MachineInstance machine = sim.GetMachine(pos);

                // Without materials, upgrades must fail
                Assert.IsFalse(sim.CanUpgradeMachine(pos, UpgradeStat.Speed));
                Assert.IsFalse(sim.CanUpgradeMachine(pos, UpgradeStat.Efficiency));
                Assert.IsFalse(sim.UpgradeMachine(pos, UpgradeStat.Speed));
                Assert.IsFalse(sim.UpgradeMachine(pos, UpgradeStat.Efficiency));

                float prevSpeed = machine.EffectiveSpeed(1f);
                float prevEff = machine.EffectiveEfficiency(1f);
                int prevCap = machine.EffectiveBufferCapacity();

                // Upgrade Speed & Efficiency from Level 1 all the way to MaxUpgradeLevel (10)
                for (int nextLv = 2; nextLv <= def.MaxUpgradeLevel; nextLv++)
                {
                    List<Ingredient> speedCost = RecipeCatalog.GetUpgradeCost(def.Type, UpgradeStat.Speed, nextLv);
                    Assert.IsGreater(speedCost.Count, 0, $"{def.Type} Speed Lv{nextLv} cost must be non-empty.");
                    GrantIngredients(sim, speedCost);
                    Assert.IsTrue(sim.CanUpgradeMachine(pos, UpgradeStat.Speed));
                    Assert.IsTrue(sim.UpgradeMachine(pos, UpgradeStat.Speed), $"{def.Type} Speed Lv{nextLv} upgrade failed.");
                    Assert.AreEqual(nextLv, machine.SpeedLevel);

                    float newSpeed = machine.EffectiveSpeed(1f);
                    Assert.IsGreater(newSpeed, prevSpeed, $"{def.Type} EffectiveSpeed must strictly increase at Lv{nextLv}.");
                    prevSpeed = newSpeed;

                    List<Ingredient> effCost = RecipeCatalog.GetUpgradeCost(def.Type, UpgradeStat.Efficiency, nextLv);
                    Assert.IsGreater(effCost.Count, 0, $"{def.Type} Efficiency Lv{nextLv} cost must be non-empty.");
                    GrantIngredients(sim, effCost);
                    Assert.IsTrue(sim.CanUpgradeMachine(pos, UpgradeStat.Efficiency));
                    Assert.IsTrue(sim.UpgradeMachine(pos, UpgradeStat.Efficiency), $"{def.Type} Efficiency Lv{nextLv} upgrade failed.");
                    Assert.AreEqual(nextLv, machine.EfficiencyLevel);

                    float newEff = machine.EffectiveEfficiency(1f);
                    int newCap = machine.EffectiveBufferCapacity();
                    Assert.IsGreater(newEff, prevEff, $"{def.Type} EffectiveEfficiency must strictly increase at Lv{nextLv}.");
                    Assert.IsGreaterOrEqual(newCap, prevCap, $"{def.Type} EffectiveBufferCapacity must not decrease at Lv{nextLv}.");
                    prevEff = newEff;
                    prevCap = newCap;
                }

                // Buffer capacity at max level must be strictly greater than base capacity on ALL 13 machine types
                Assert.IsGreater(machine.EffectiveBufferCapacity(), def.BaseBufferCapacity,
                    $"{def.Type} buffer capacity must strictly grow with Efficiency upgrades.");

                // Conveyors must also increase belt stack size with Efficiency upgrades
                if (machine.IsConveyor)
                {
                    Assert.IsGreater(ConveyorNetwork.GetConveyorStackSize(machine), 1,
                        $"{def.Type} max conveyor stack size must increase with Efficiency upgrades.");
                }

                // Beyond MaxUpgradeLevel must be rejected cleanly
                Assert.IsFalse(sim.CanUpgradeMachine(pos, UpgradeStat.Speed));
                Assert.IsFalse(sim.CanUpgradeMachine(pos, UpgradeStat.Efficiency));
                Assert.IsFalse(sim.UpgradeMachine(pos, UpgradeStat.Speed));
                Assert.IsFalse(sim.UpgradeMachine(pos, UpgradeStat.Efficiency));
            }
        }

        [TestMethod]
        public void Upgrades_ProduceMeasurableRuntimeThroughputAndYieldGains()
        {
            // 1. Processor Speed + Efficiency comparison (Lv1 vs Lv5)
            int RunProcessorSim(int speedLv, int effLv)
            {
                FactorySimulation sim = CreateBlankSim();
                GridPos millPos = new GridPos(10, 10);
                GridPos storePos = new GridPos(10, 11);
                sim.PlaceMachine(MachineType.Sawmill, millPos, Direction.North, consumeFromInventory: false);
                sim.PlaceMachine(MachineType.Storage, storePos, Direction.North, consumeFromInventory: false);

                MachineInstance mill = sim.GetMachine(millPos);
                mill.SpeedLevel = speedLv;
                mill.EfficiencyLevel = effLv;
                mill.AddToBuffer(mill.InputBuffer, ItemIds.RawAspen, 20);

                for (int i = 0; i < 120; i++) // 6 seconds
                {
                    sim.Tick(0.05f);
                }

                return sim.GetStoredItemCount(ItemIds.PlankAspen) +
                       (mill.OutputBuffer.TryGetValue(ItemIds.PlankAspen, out int rem) ? rem : 0);
            }

            int basePlanks = RunProcessorSim(1, 1);
            int fastPlanks = RunProcessorSim(5, 1);
            int efficientFastPlanks = RunProcessorSim(5, 5);

            Assert.IsGreater(fastPlanks, basePlanks, "Speed-upgraded Sawmill must produce strictly more planks in 6s.");
            Assert.IsGreater(efficientFastPlanks, fastPlanks, "Efficiency-upgraded Sawmill must yield bonus planks.");

            // 2. Conveyor Speed comparison (Lv1 vs Lv5)
            float MeasureBeltTransitTime(int speedLv)
            {
                FactorySimulation sim = CreateBlankSim();
                sim.PlaceMachine(MachineType.ConveyorNormal, new GridPos(10, 10), Direction.East, consumeFromInventory: false);
                sim.PlaceMachine(MachineType.ConveyorNormal, new GridPos(11, 10), Direction.East, consumeFromInventory: false);
                sim.PlaceMachine(MachineType.Storage, new GridPos(12, 10), Direction.East, consumeFromInventory: false);
                sim.GetMachine(new GridPos(10, 10)).SpeedLevel = speedLv;
                sim.GetMachine(new GridPos(11, 10)).SpeedLevel = speedLv;

                sim.GetMachine(new GridPos(10, 10)).TryReceiveItem(ItemIds.RawGalena, Direction.West);
                float elapsed = 0f;
                while (sim.GetStoredItemCount(ItemIds.RawGalena) == 0 && elapsed < 10f)
                {
                    sim.Tick(0.02f);
                    elapsed += 0.02f;
                }
                return elapsed;
            }

            float slowTransit = MeasureBeltTransitTime(1);
            float fastTransit = MeasureBeltTransitTime(5);
            Assert.IsLess(fastTransit, slowTransit * 0.6f, "Speed-upgraded conveyors must deliver items measurably faster.");

            // 3. Harvester Speed + Efficiency comparison (Lv1 vs Lv5)
            int RunHarvesterSim(int speedLv, int effLv)
            {
                FactorySimulation sim = CreateBlankSim();
                GridPos pos = new GridPos(10, 10);
                sim.Grid.SetResource(pos, new ResourceNode(pos, ResourceType.Oak)); // 45 HP
                sim.PlaceMachine(MachineType.Sawblade, pos, Direction.North, consumeFromInventory: false);
                sim.PlaceMachine(MachineType.Storage, new GridPos(10, 11), Direction.North, consumeFromInventory: false);
                MachineInstance saw = sim.GetMachine(pos);
                saw.SpeedLevel = speedLv;
                saw.EfficiencyLevel = effLv;

                for (int i = 0; i < 60; i++) // 3 seconds
                {
                    sim.Tick(0.05f);
                }

                return sim.GetStoredItemCount(ItemIds.RawOak);
            }

            int baseHarvest = RunHarvesterSim(1, 1);
            int upgradedHarvest = RunHarvesterSim(5, 5);
            Assert.IsGreater(upgradedHarvest, baseHarvest, "Upgraded Sawblade must harvest strictly more Oak.");
        }

        [TestMethod]
        public void CraftingAll13Machines_AndManualHandProcessing()
        {
            FactorySimulation sim = CreateBlankSim();

            // Test manual hand processing for Wood, Gem, Ore
            sim.AddPlayerItem(ItemIds.RawAspen, 3);
            sim.AddPlayerItem(ItemIds.RawAmethyst, 2);
            sim.AddPlayerItem(ItemIds.RawGalena, 2);

            Assert.IsTrue(sim.ManualProcess(ItemIds.RawAspen, 3));
            Assert.IsTrue(sim.ManualProcess(ItemIds.RawAmethyst, 2));
            Assert.IsTrue(sim.ManualProcess(ItemIds.RawGalena, 2));

            Assert.AreEqual(0, sim.GetPlayerItemCount(ItemIds.RawAspen));
            Assert.AreEqual(3, sim.GetPlayerItemCount(ItemIds.PlankAspen));
            Assert.AreEqual(2, sim.GetPlayerItemCount(ItemIds.PolishedAmethyst));
            Assert.AreEqual(2, sim.GetPlayerItemCount(ItemIds.RefinedGalena));
            Assert.IsFalse(sim.ManualProcess(ItemIds.PlankAspen, 1), "Cannot hand-process an already processed item.");

            // Test crafting EVERY SINGLE ONE of the 13 machines
            foreach (MachineDefinition def in MachineCatalog.AllOrdered)
            {
                MachineCraftingRecipe recipe = RecipeCatalog.GetMachineRecipe(def.Type);
                int beforeOwned = sim.GetMachineInventoryCount(def.Type);

                // Ensure empty player inventory for exact test
                sim.PlayerInventory.Clear();
                Assert.IsFalse(sim.CanCraftMachine(def.Type, 1));
                Assert.IsFalse(sim.CraftMachine(def.Type, 1));

                GrantIngredients(sim, recipe.Ingredients, multiplier: 2);
                Assert.IsTrue(sim.CanCraftMachine(def.Type, 2));
                Assert.IsTrue(sim.CraftMachine(def.Type, 2), $"Failed to craft 2 batches of {def.Type}.");

                Assert.AreEqual(beforeOwned + recipe.OutputCount * 2, sim.GetMachineInventoryCount(def.Type),
                    $"Unexpected crafted count for {def.Type}.");
                Assert.AreEqual(0, sim.PlayerInventory.Count, $"All exact ingredients for {def.Type} should be consumed.");
            }
        }

        [TestMethod]
        public void ExponentialMilestones_All7Tiers_CompoundingGlobalMultipliersAndScore()
        {
            FactorySimulation sim = CreateBlankSim();
            Assert.AreEqual(0, sim.CurrentMilestoneTier);
            Assert.Approximately(1.0f, sim.GetGlobalSpeedMultiplier());
            Assert.Approximately(1.0f, sim.GetGlobalYieldMultiplier());

            float expectedSpeed = 1.0f;
            float expectedYield = 1.0f;
            double prevScore = 0.0;
            int unlockedEvents = 0;

            sim.OnMilestoneUnlocked += m => unlockedEvents++;

            // Seed a small production baseline so score reflects compounding multipliers
            sim.Metrics.RecordProcessed(ItemIds.PlankAspen, 10);
            sim.Tick(0.1f);
            prevScore = sim.Metrics.ExponentialAutomationScore;

            for (int tier = 1; tier <= 7; tier++)
            {
                ProgressionMilestone next = sim.GetNextMilestone();
                Assert.IsNotNull(next);
                Assert.AreEqual(tier, next.Tier);
                Assert.IsFalse(sim.CanClaimNextMilestone(), $"Should not be able to claim Tier {tier} without materials.");
                Assert.IsFalse(sim.ClaimNextMilestone());

                GrantIngredients(sim, next.Requirements);
                Assert.IsTrue(sim.CanClaimNextMilestone(), $"Should be able to claim Tier {tier} after supplying requirements.");
                Assert.IsTrue(sim.ClaimNextMilestone(), $"ClaimNextMilestone failed at Tier {tier}.");

                Assert.AreEqual(tier, sim.CurrentMilestoneTier);
                Assert.AreEqual(tier, unlockedEvents);

                // Verify strict compounding (multiplicative, not additive!)
                expectedSpeed *= 1.0f + next.GlobalSpeedMultiplierBonus;
                expectedYield *= 1.0f + next.GlobalYieldMultiplierBonus;

                Assert.Approximately(expectedSpeed, sim.GetGlobalSpeedMultiplier(), 1e-3f,
                    $"Compounded GlobalSpeedMultiplier mismatch at Tier {tier}.");
                Assert.Approximately(expectedYield, sim.GetGlobalYieldMultiplier(), 1e-3f,
                    $"Compounded GlobalYieldMultiplier mismatch at Tier {tier}.");

                Assert.IsGreater(sim.Metrics.ExponentialAutomationScore, prevScore * 2.0,
                    $"ExponentialAutomationScore should grow exponentially at Tier {tier}.");
                prevScore = sim.Metrics.ExponentialAutomationScore;
            }

            // Verify final compounded multipliers are massive (truly exponential!)
            Assert.IsGreater(sim.GetGlobalSpeedMultiplier(), 50f, "Tier 7 compounded speed multiplier should be > 50x.");
            Assert.IsGreater(sim.GetGlobalYieldMultiplier(), 25f, "Tier 7 compounded yield multiplier should be > 25x.");

            // Claiming past Tier 7 must return null/false cleanly
            Assert.IsNull(sim.GetNextMilestone());
            Assert.IsFalse(sim.CanClaimNextMilestone());
            Assert.IsFalse(sim.ClaimNextMilestone());
        }
    }
}
