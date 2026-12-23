using System;
using System.Collections.Generic;
using PixelFactory.Core.Data;
using PixelFactory.Core.Grid;
using PixelFactory.Core.Persistence;
using PixelFactory.Core.Simulation;

namespace PixelFactory.Tests
{
    [TestClass]
    public class EndToEndAndPersistenceTests
    {
        [TestMethod]
        public void EndToEnd_MultiMinuteAutomatedFactoryPipeline_WithBridgeOverCrossingBeltAndRegen()
        {
            // Clean 32x32 grid with placed natural resources for a rich multi-branch automated factory:
            //
            // Pipeline 1 (Wood -> Bridge OVER crossing Ore belt -> Sawmill -> CurveRight -> Splitter -> Storage A & Combiner->Storage B):
            //   (4,10)  Aspen tree + Sawblade facing East
            //   (5,10)  ConveyorNormal facing East
            //   (6,10)  ConveyorBridge facing East, BridgeLength = 4 -> jumps OVER (7,10), (8,10), (9,10) -> lands at (10,10)
            //   (10,10) Sawmill facing East -> outputs plank_aspen to (11,10)
            //   (11,10) ConveyorCurveRight facing East -> turns South to (11,9)
            //   (11,9)  ConveyorSplitter facing South -> Front=(11,8), Left=(12,9), Right=(10,9)
            //           - Right (10,9): Storage A (receives half of plank_aspen + polished_amethyst)
            //           - Front (11,8): ConveyorCombiner facing South (merges plank_aspen from North + refined_galena from West) -> (11,7) Storage B
            //
            // Pipeline 2 (Ore crossing UNDERNEATH Bridge at (8,10) -> Refiner -> Combiner -> Storage B):
            //   (8,12)  Galena ore + Drill facing South
            //   (8,11)  ConveyorNormal facing South
            //   (8,10)  ConveyorNormal facing South  <-- DIRECTLY UNDERNEATH the Aspen ConveyorBridge!
            //   (8,9)   Refiner facing South         --> turns raw_galena into refined_galena -> (8,8)
            //   (8,8)   ConveyorCurveLeft facing South -> turns East to (9,8)
            //   (9,8)   ConveyorNormal facing East
            //   (10,8)  ConveyorNormal facing East   --> enters Combiner at (11,8) from West (Right input of South-facing Combiner)!
            //
            // Pipeline 3 (Gem -> Polisher -> Storage A):
            //   (10,12) Amethyst gem + RoboticArm facing South
            //   (10,11) Polisher facing South (no wait: 10,10 is Sawmill! Put Gem pipeline feeding Storage A at (10,9) from West (9,9)!)
            //   Let's place:
            //   (7,9)   Amethyst gem + Drill facing East -> (8,9) is Refiner, so let's place Gem at (10,6)? Even cleaner:
            //   (9,10)  is underneath the bridge! Place an Amethyst gem at (9,11), RoboticArm at (9,10) facing North? No, place Gem line south-west:
            //   (10,10) is Sawmill; let's route Gem into Storage A (10,9) from South? Wait: Storage A at (10,9) facing North accepts South, West, East!
            //   Splitter at (11,9) outputs West into Storage A's East port!
            //   So put Gem pipeline feeding Storage A's West port at (9,9):
            //   (6,9)   Amethyst gem + RoboticArm facing East -> (7,9) Polisher facing East -> (8,9) is Refiner!
            //   Let's put Ore line at x=7 instead of x=8 so (7,10) is underneath bridge, leaving (8,9) free? Wait:
            //   Even cleaner: Bridge at (6,10) len 4 spans (7,10), (8,10), (9,10) -> lands at (10,10).
            //   Ore line at x=7:
            //     (7,12) Galena + Drill (South)
            //     (7,11) ConveyorNormal (South)
            //     (7,10) ConveyorNormal (South)  <-- UNDERNEATH BRIDGE!
            //     (7,9)  ConveyorNormal (South)
            //     (7,8)  Refiner (South) -> outputs to (7,7)
            //     (7,7)  ConveyorCurveLeft (South -> East) -> (8,7)
            //     (8,7)  ConveyorNormal (East) -> (9,7)
            //     (9,7)  ConveyorNormal (East) -> (10,7) -> Storage B at (11,7)? Let's feed Combiner at (11,8)!
            //     Actually: Refiner at (7,8) facing East! (Back=West? No, belt enters from North!)
            //     Let's put CurveLeft at (7,9) turning South->East into (8,9) Refiner facing East -> (9,9) Belt East -> (10,9) Belt East -> ...
            //   Let's keep coordinates super clean and zero overlap:

            FactorySimulation sim = FactorySimulation.CreateForRestore(new TileGrid(32, 32), seed: 777);

            // --- Resources ---
            GridPos aspenPos = new GridPos(4, 14);
            GridPos galenaPos = new GridPos(7, 16);
            GridPos amethystPos = new GridPos(13, 12);
            sim.Grid.SetResource(aspenPos, new ResourceNode(aspenPos, ResourceType.Aspen));
            sim.Grid.SetResource(galenaPos, new ResourceNode(galenaPos, ResourceType.Galena));
            sim.Grid.SetResource(amethystPos, new ResourceNode(amethystPos, ResourceType.Amethyst));

            // --- Pipeline 1: Aspen Wood -> Bridge (len 4) over Galena belt -> Sawmill -> CurveRight -> Splitter ---
            Assert.IsTrue(sim.PlaceMachine(MachineType.Sawblade, aspenPos, Direction.East, consumeFromInventory: false));
            Assert.IsTrue(sim.PlaceMachine(MachineType.ConveyorNormal, new GridPos(5, 14), Direction.East, consumeFromInventory: false));
            Assert.IsTrue(sim.PlaceMachine(MachineType.ConveyorBridge, new GridPos(6, 14), Direction.East, bridgeLength: 4, consumeFromInventory: false));
            // Spans (7,14), (8,14), (9,14) -> lands at (10,14)
            Assert.IsTrue(sim.PlaceMachine(MachineType.Sawmill, new GridPos(10, 14), Direction.East, consumeFromInventory: false));
            Assert.IsTrue(sim.PlaceMachine(MachineType.ConveyorCurveRight, new GridPos(11, 14), Direction.East, consumeFromInventory: false)); // exits South to (11,13)
            Assert.IsTrue(sim.PlaceMachine(MachineType.ConveyorSplitter, new GridPos(11, 13), Direction.South, consumeFromInventory: false));
            // Splitter facing South outputs: Front=(11,12), Left=(12,13), Right=(10,13)
            // Branch 1A (Left -> East): (12,13) Storage A (facing North -> accepts West, South, East)
            GridPos storageAPos = new GridPos(12, 13);
            Assert.IsTrue(sim.PlaceMachine(MachineType.Storage, storageAPos, Direction.North, consumeFromInventory: false));
            // Branch 1B (Front -> South): (11,12) Belt South -> (11,11) Combiner facing South -> (11,10) Storage B
            Assert.IsTrue(sim.PlaceMachine(MachineType.ConveyorNormal, new GridPos(11, 12), Direction.South, consumeFromInventory: false));
            Assert.IsTrue(sim.PlaceMachine(MachineType.ConveyorCombiner, new GridPos(11, 11), Direction.South, consumeFromInventory: false));
            GridPos storageBPos = new GridPos(11, 10);
            Assert.IsTrue(sim.PlaceMachine(MachineType.Storage, storageBPos, Direction.South, consumeFromInventory: false));

            // --- Pipeline 2: Galena Ore crossing UNDERNEATH Bridge at (7,14) -> Refiner -> Combiner at (11,11) -> Storage B ---
            Assert.IsTrue(sim.PlaceMachine(MachineType.Drill, galenaPos, Direction.South, consumeFromInventory: false));
            Assert.IsTrue(sim.PlaceMachine(MachineType.ConveyorNormal, new GridPos(7, 15), Direction.South, consumeFromInventory: false));
            Assert.IsTrue(sim.PlaceMachine(MachineType.ConveyorNormal, new GridPos(7, 14), Direction.South, consumeFromInventory: false)); // UNDER BRIDGE!
            Assert.IsTrue(sim.PlaceMachine(MachineType.ConveyorNormal, new GridPos(7, 13), Direction.South, consumeFromInventory: false));
            Assert.IsTrue(sim.PlaceMachine(MachineType.ConveyorNormal, new GridPos(7, 12), Direction.South, consumeFromInventory: false));
            Assert.IsTrue(sim.PlaceMachine(MachineType.ConveyorCurveLeft, new GridPos(7, 11), Direction.South, consumeFromInventory: false)); // exits East to (8,11)
            Assert.IsTrue(sim.PlaceMachine(MachineType.Refiner, new GridPos(8, 11), Direction.East, consumeFromInventory: false));
            Assert.IsTrue(sim.PlaceMachine(MachineType.ConveyorNormal, new GridPos(9, 11), Direction.East, consumeFromInventory: false));
            Assert.IsTrue(sim.PlaceMachine(MachineType.ConveyorNormal, new GridPos(10, 11), Direction.East, consumeFromInventory: false)); // enters Combiner West port (Right of South)

            // --- Pipeline 3: Amethyst Gem -> Polisher -> Storage A (from South port of North-facing Storage A at 12,13) ---
            Assert.IsTrue(sim.PlaceMachine(MachineType.RoboticArm, amethystPos, Direction.West, consumeFromInventory: false)); // outputs West to (12,12)
            Assert.IsTrue(sim.PlaceMachine(MachineType.Polisher, new GridPos(12, 12), Direction.North, consumeFromInventory: false)); // Wait: Polisher facing North accepts South (Back), not East!
            // Let's fix Polisher orientation cleanly: Amethyst at (12,10), RoboticArm at (12,10) facing North -> (12,11) Belt North -> (12,12) Polisher North -> (12,13) Storage A (South input)!
            Assert.IsTrue(sim.RemoveMachine(amethystPos, refundToInventory: false));
            Assert.IsTrue(sim.RemoveMachine(new GridPos(12, 12), refundToInventory: false));
            sim.Grid.RemoveResource(amethystPos);

            GridPos gemPos = new GridPos(12, 10);
            sim.Grid.SetResource(gemPos, new ResourceNode(gemPos, ResourceType.Amethyst));
            Assert.IsTrue(sim.PlaceMachine(MachineType.RoboticArm, gemPos, Direction.North, consumeFromInventory: false));
            Assert.IsTrue(sim.PlaceMachine(MachineType.ConveyorNormal, new GridPos(12, 11), Direction.North, consumeFromInventory: false));
            Assert.IsTrue(sim.PlaceMachine(MachineType.Polisher, new GridPos(12, 12), Direction.North, consumeFromInventory: false));

            // Track regeneration cycles for all 3 nodes during 180 simulated seconds (3 full minutes!)
            int aspenRegens = 0, galenaRegens = 0, amethystRegens = 0;
            bool wasAspenDepleted = false, wasGalenaDepleted = false, wasAmethystDepleted = false;

            ResourceNode aspenNode = sim.Grid.GetResource(aspenPos);
            ResourceNode galenaNode = sim.Grid.GetResource(galenaPos);
            ResourceNode amethystNode = sim.Grid.GetResource(gemPos);

            const float dt = 0.05f;
            const int totalTicks = 3600; // 180 seconds = 3 minutes
            for (int t = 0; t < totalTicks; t++)
            {
                sim.Tick(dt);

                if (wasAspenDepleted && !aspenNode.IsDepleted) aspenRegens++;
                if (wasGalenaDepleted && !galenaNode.IsDepleted) galenaRegens++;
                if (wasAmethystDepleted && !amethystNode.IsDepleted) amethystRegens++;

                wasAspenDepleted = aspenNode.IsDepleted;
                wasGalenaDepleted = galenaNode.IsDepleted;
                wasAmethystDepleted = amethystNode.IsDepleted;
            }

            // Assert multi-cycle resource regeneration happened on exact same tiles
            Assert.IsGreaterOrEqual(aspenRegens, 10, $"Aspen should regenerate many times in 3 mins (got {aspenRegens}).");
            Assert.IsGreaterOrEqual(galenaRegens, 8, $"Galena should regenerate many times in 3 mins (got {galenaRegens}).");
            Assert.IsGreaterOrEqual(amethystRegens, 5, $"Amethyst should regenerate many times in 3 mins (got {amethystRegens}).");

            MachineInstance storageA = sim.GetMachine(storageAPos);
            MachineInstance storageB = sim.GetMachine(storageBPos);

            int planksA = storageA.InputBuffer.TryGetValue(ItemIds.PlankAspen, out int pa) ? pa : 0;
            int planksB = storageB.InputBuffer.TryGetValue(ItemIds.PlankAspen, out int pb) ? pb : 0;
            int ingotsB = storageB.InputBuffer.TryGetValue(ItemIds.RefinedGalena, out int ib) ? ib : 0;
            int gemsA = storageA.InputBuffer.TryGetValue(ItemIds.PolishedAmethyst, out int ga) ? ga : 0;

            // Verify splitter delivered planks to BOTH Storage A and Storage B
            Assert.IsGreaterOrEqual(planksA, 5, $"Storage A should receive split Aspen Planks (got {planksA}).");
            Assert.IsGreaterOrEqual(planksB, 5, $"Storage B should receive split Aspen Planks via Combiner (got {planksB}).");
            // Verify crossing belt under bridge delivered Galena -> Refiner -> Combiner -> Storage B
            Assert.IsGreaterOrEqual(ingotsB, 8, $"Storage B should receive Refined Galena Ingots via crossing belt & Combiner (got {ingotsB}).");
            // Verify Gem pipeline delivered Polished Amethyst to Storage A
            Assert.IsGreaterOrEqual(gemsA, 5, $"Storage A should receive Polished Amethyst (got {gemsA}).");

            // Verify zero cross-contamination on bridge / crossing belt!
            Assert.IsFalse(storageA.InputBuffer.ContainsKey(ItemIds.RefinedGalena), "Storage A should not have Galena.");
            Assert.IsFalse(storageA.InputBuffer.ContainsKey(ItemIds.RawGalena), "Storage A should not have Raw Galena.");
            Assert.IsFalse(storageB.InputBuffer.ContainsKey(ItemIds.PolishedAmethyst), "Storage B should not have Amethyst.");

            // Verify Global Inventory & Metrics
            Assert.AreEqual(planksA + planksB, sim.GetTotalItemCount(ItemIds.PlankAspen));
            Assert.AreEqual(ingotsB, sim.GetTotalItemCount(ItemIds.RefinedGalena));
            Assert.AreEqual(gemsA, sim.GetTotalItemCount(ItemIds.PolishedAmethyst));
            Assert.IsGreater(sim.Metrics.TotalHarvested, 30);
            Assert.IsGreater(sim.Metrics.TotalProcessed, 25);
            Assert.IsGreater(sim.Metrics.TotalStored, 25);
            Assert.IsGreater(sim.Metrics.ItemsPerSecond, 0f);
            Assert.IsGreater(sim.Metrics.ExponentialAutomationScore, 100.0);
        }

        [TestMethod]
        public void SaveSystem_SerializeDeserialize_FullRoundtripFidelity_AndContinuedSimulation()
        {
            var sim = new FactorySimulation(width: 36, height: 36, seed: 4242);

            // Grant materials and unlock Milestone Tier 1 + Tier 2
            for (int tier = 1; tier <= 2; tier++)
            {
                ProgressionMilestone m = RecipeCatalog.GetMilestone(tier);
                foreach (Ingredient ing in m.Requirements)
                {
                    sim.AddPlayerItem(ing.ItemId, ing.Amount);
                }
                Assert.IsTrue(sim.ClaimNextMilestone());
            }

            // Add diverse player inventory & machine inventory
            sim.AddPlayerItem(ItemIds.PlankEbony, 17);
            sim.AddPlayerItem(ItemIds.PolishedDiamond, 9);
            sim.AddPlayerItem(ItemIds.RefinedChromite, 23);
            sim.AddMachineToInventory(MachineType.ConveyorBridge, 3);
            sim.AddMachineToInventory(MachineType.RoboticArm, 2);

            // Place diverse machines inside the clear spawn pad around (18,18)
            GridPos center = sim.Grid.Center;
            GridPos beltPos = new GridPos(center.X - 2, center.Y);
            GridPos bridgePos = new GridPos(center.X - 1, center.Y);
            GridPos splitterPos = new GridPos(center.X - 2, center.Y + 1);
            GridPos combinerPos = new GridPos(center.X - 1, center.Y + 1);
            GridPos sawmillPos = new GridPos(center.X, center.Y + 1);
            GridPos storagePos = new GridPos(center.X + 1, center.Y + 1);

            Assert.IsTrue(sim.PlaceMachine(MachineType.ConveyorNormal, beltPos, Direction.East, consumeFromInventory: false));
            Assert.IsTrue(sim.PlaceMachine(MachineType.ConveyorBridge, bridgePos, Direction.East, bridgeLength: 5, consumeFromInventory: false));
            Assert.IsTrue(sim.PlaceMachine(MachineType.ConveyorSplitter, splitterPos, Direction.South, consumeFromInventory: false));
            Assert.IsTrue(sim.PlaceMachine(MachineType.ConveyorCombiner, combinerPos, Direction.West, consumeFromInventory: false));
            Assert.IsTrue(sim.PlaceMachine(MachineType.Sawmill, sawmillPos, Direction.East, consumeFromInventory: false));
            Assert.IsTrue(sim.PlaceMachine(MachineType.Storage, storagePos, Direction.East, consumeFromInventory: false));

            // Upgrade machines and populate mid-operation runtime state
            MachineInstance belt = sim.GetMachine(beltPos);
            belt.SpeedLevel = 4;
            belt.EfficiencyLevel = 3;
            belt.BeltItems.Add(new ConveyorItem(ItemIds.RawOak, Direction.West, Direction.East, 0.42f, stackCount: 2));

            MachineInstance bridge = sim.GetMachine(bridgePos);
            bridge.SpeedLevel = 3;
            bridge.EfficiencyLevel = 2;
            bridge.BeltItems.Add(new ConveyorItem(ItemIds.RawDiamond, Direction.West, Direction.East, 0.73f, stackCount: 1));

            MachineInstance splitter = sim.GetMachine(splitterPos);
            splitter.SplitterNextOutputIndex = 2;

            MachineInstance combiner = sim.GetMachine(combinerPos);
            combiner.CombinerNextInputIndex = 1;

            MachineInstance sawmill = sim.GetMachine(sawmillPos);
            sawmill.SpeedLevel = 5;
            sawmill.EfficiencyLevel = 4;
            sawmill.AddToBuffer(sawmill.InputBuffer, ItemIds.RawMaple, 6);
            sawmill.AddToBuffer(sawmill.OutputBuffer, ItemIds.PlankMaple, 3);
            sawmill.ActiveRecipeId = "process_maple";
            sawmill.ActionProgress = 0.65f;
            sawmill.BonusYieldAccumulator = 0.37f;

            MachineInstance storage = sim.GetMachine(storagePos);
            storage.AddToBuffer(storage.InputBuffer, ItemIds.RefinedGold, 14);
            storage.AddToBuffer(storage.InputBuffer, ItemIds.PolishedRuby, 5);

            // Damage one resource node and deplete another so partial HP & RegenTimer are serialized
            Assert.IsTrue(sim.Grid.TryFindNearestResource(center, ResourceType.Aspen, out ResourceNode aspenNode));
            Assert.IsTrue(sim.Grid.TryFindNearestResource(center, ResourceType.Galena, out ResourceNode galenaNode));
            aspenNode.ApplyDamage(aspenNode.MaxHp * 0.5f, out _);
            Assert.IsTrue(galenaNode.ApplyDamage(galenaNode.MaxHp, out _));
            sim.Tick(0.5f); // Advances ElapsedTime, RegenTimer, belts, sawmill, metrics

            // Serialize -> Deserialize roundtrip
            string json = SaveSystem.Serialize(sim);
            Assert.IsFalse(string.IsNullOrWhiteSpace(json));

            FactorySimulation restored = SaveSystem.Deserialize(json);
            Assert.IsNotNull(restored);

            // Core metadata
            Assert.AreEqual(sim.Seed, restored.Seed);
            Assert.AreEqual(sim.Grid.Width, restored.Grid.Width);
            Assert.AreEqual(sim.Grid.Height, restored.Grid.Height);
            Assert.AreEqual(sim.CurrentMilestoneTier, restored.CurrentMilestoneTier);
            Assert.AreEqual(sim.NextInstanceId, restored.NextInstanceId);
            Assert.Approximately(sim.ElapsedTime, restored.ElapsedTime, 1e-3f);
            Assert.Approximately(sim.GetGlobalSpeedMultiplier(), restored.GetGlobalSpeedMultiplier(), 1e-4f);
            Assert.Approximately(sim.GetGlobalYieldMultiplier(), restored.GetGlobalYieldMultiplier(), 1e-4f);

            // Terrain fidelity
            for (int y = 0; y < sim.Grid.Height; y++)
            {
                for (int x = 0; x < sim.Grid.Width; x++)
                {
                    var p = new GridPos(x, y);
                    Assert.AreEqual(sim.Grid.GetTerrain(p), restored.Grid.GetTerrain(p), $"Terrain mismatch at {p}.");
                }
            }

            // ResourceNodes fidelity (including damaged & depleted regen timers!)
            Assert.AreEqual(sim.Grid.Resources.Count, restored.Grid.Resources.Count);
            foreach (KeyValuePair<GridPos, ResourceNode> kvp in sim.Grid.Resources)
            {
                ResourceNode orig = kvp.Value;
                ResourceNode copy = restored.Grid.GetResource(kvp.Key);
                Assert.IsNotNull(copy, $"Missing restored resource node at {kvp.Key}.");
                Assert.AreEqual(orig.ResourceType, copy.ResourceType);
                Assert.AreEqual(orig.IsDepleted, copy.IsDepleted);
                Assert.Approximately(orig.CurrentHp, copy.CurrentHp, 1e-3f);
                Assert.Approximately(orig.MaxHp, copy.MaxHp, 1e-3f);
                Assert.Approximately(orig.RegenTimer, copy.RegenTimer, 1e-3f);
                Assert.Approximately(orig.RegenDuration, copy.RegenDuration, 1e-3f);
                Assert.AreEqual(orig.BaseYield, copy.BaseYield);
            }

            // PlayerInventory & MachineInventory fidelity
            Assert.AreEqual(sim.PlayerInventory.Count, restored.PlayerInventory.Count);
            foreach (KeyValuePair<string, int> kvp in sim.PlayerInventory)
            {
                Assert.AreEqual(kvp.Value, restored.GetPlayerItemCount(kvp.Key), $"PlayerInventory mismatch for {kvp.Key}.");
            }

            Assert.AreEqual(sim.MachineInventory.Count, restored.MachineInventory.Count);
            foreach (KeyValuePair<MachineType, int> kvp in sim.MachineInventory)
            {
                Assert.AreEqual(kvp.Value, restored.GetMachineInventoryCount(kvp.Key), $"MachineInventory mismatch for {kvp.Key}.");
            }

            // Machines fidelity (buffers, belt items, progress, bridge length, splitter/combiner indices, upgrade levels)
            Assert.AreEqual(sim.Machines.Count, restored.Machines.Count);
            foreach (KeyValuePair<GridPos, MachineInstance> kvp in sim.Machines)
            {
                MachineInstance orig = kvp.Value;
                MachineInstance copy = restored.GetMachine(kvp.Key);
                Assert.IsNotNull(copy, $"Missing restored machine at {kvp.Key}.");
                Assert.AreEqual(orig.InstanceId, copy.InstanceId);
                Assert.AreEqual(orig.Type, copy.Type);
                Assert.AreEqual(orig.Facing, copy.Facing);
                Assert.AreEqual(orig.SpeedLevel, copy.SpeedLevel);
                Assert.AreEqual(orig.EfficiencyLevel, copy.EfficiencyLevel);
                Assert.AreEqual(orig.BridgeLength, copy.BridgeLength);
                Assert.AreEqual(orig.ActiveRecipeId, copy.ActiveRecipeId);
                Assert.Approximately(orig.ActionProgress, copy.ActionProgress, 1e-3f);
                Assert.Approximately(orig.BonusYieldAccumulator, copy.BonusYieldAccumulator, 1e-3f);
                Assert.AreEqual(orig.SplitterNextOutputIndex, copy.SplitterNextOutputIndex);
                Assert.AreEqual(orig.CombinerNextInputIndex, copy.CombinerNextInputIndex);

                Assert.AreEqual(orig.InputBuffer.Count, copy.InputBuffer.Count);
                foreach (KeyValuePair<string, int> b in orig.InputBuffer)
                {
                    Assert.AreEqual(b.Value, copy.InputBuffer[b.Key]);
                }

                Assert.AreEqual(orig.OutputBuffer.Count, copy.OutputBuffer.Count);
                foreach (KeyValuePair<string, int> b in orig.OutputBuffer)
                {
                    Assert.AreEqual(b.Value, copy.OutputBuffer[b.Key]);
                }

                Assert.AreEqual(orig.BeltItems.Count, copy.BeltItems.Count);
                for (int i = 0; i < orig.BeltItems.Count; i++)
                {
                    Assert.AreEqual(orig.BeltItems[i].ItemId, copy.BeltItems[i].ItemId);
                    Assert.AreEqual(orig.BeltItems[i].EntryDirection, copy.BeltItems[i].EntryDirection);
                    Assert.AreEqual(orig.BeltItems[i].TargetExitDirection, copy.BeltItems[i].TargetExitDirection);
                    Assert.AreEqual(orig.BeltItems[i].StackCount, copy.BeltItems[i].StackCount);
                    Assert.Approximately(orig.BeltItems[i].Progress, copy.BeltItems[i].Progress, 1e-3f);
                }
            }

            // Metrics fidelity
            Assert.AreEqual(sim.Metrics.TotalHarvested, restored.Metrics.TotalHarvested);
            Assert.AreEqual(sim.Metrics.TotalProcessed, restored.Metrics.TotalProcessed);
            Assert.AreEqual(sim.Metrics.TotalStored, restored.Metrics.TotalStored);
            Assert.AreEqual(sim.Metrics.TotalMachinesCrafted, restored.Metrics.TotalMachinesCrafted);
            Assert.AreEqual(sim.Metrics.TotalUpgradesPurchased, restored.Metrics.TotalUpgradesPurchased);
            Assert.Approximately(sim.Metrics.TotalValueProduced, restored.Metrics.TotalValueProduced, 1e-2);
            Assert.Approximately(sim.Metrics.TotalProcessedValue, restored.Metrics.TotalProcessedValue, 1e-2);

            // Re-serialize restored simulation and verify deterministic continuation by ticking both 10s
            for (int i = 0; i < 200; i++)
            {
                sim.Tick(0.05f);
                restored.Tick(0.05f);
            }

            Assert.AreEqual(sim.GetTotalItemCount(ItemIds.PlankMaple), restored.GetTotalItemCount(ItemIds.PlankMaple),
                "Original and restored simulation should produce identical Maple Planks after 10s continuation.");
            Assert.AreEqual(sim.Grid.GetResource(galenaNode.Position).IsDepleted,
                restored.Grid.GetResource(galenaNode.Position).IsDepleted,
                "Depleted resource node should regenerate identically in both simulations.");

            // Error handling on malformed JSON
            Assert.IsFalse(SaveSystem.TryDeserialize("", out _, out string err1));
            Assert.IsNotNull(err1);
            Assert.IsFalse(SaveSystem.TryDeserialize("{ invalid json", out _, out string err2));
            Assert.IsNotNull(err2);
        }
    }
}
