using System;
using System.Collections.Generic;
using PixelFactory.Core.Data;
using PixelFactory.Core.Grid;
using PixelFactory.Core.Simulation;

namespace PixelFactory.Tests
{
    [TestClass]
    public class EdgeCasesAndConservationTests
    {
        private static FactorySimulation CreateBlankSim(int width = 24, int height = 24)
        {
            return FactorySimulation.CreateForRestore(new TileGrid(width, height), seed: 505);
        }

        private static void TickSeconds(FactorySimulation sim, float totalSeconds, float dt = 0.05f)
        {
            int steps = (int)Math.Ceiling(totalSeconds / dt);
            for (int i = 0; i < steps; i++)
            {
                sim.Tick(dt);
            }
        }

        [TestMethod]
        public void PlacementRules_ResourceTiles_Bounds_InventoryStock_AndBridgeEdgeRotation()
        {
            FactorySimulation sim = CreateBlankSim(16, 16);
            GridPos resPos = new GridPos(8, 8);
            sim.Grid.SetResource(resPos, new ResourceNode(resPos, ResourceType.Oak));

            // Non-harvesters cannot be placed on a resource node
            Assert.IsFalse(sim.CanPlaceMachine(MachineType.ConveyorNormal, resPos, Direction.North));
            Assert.IsFalse(sim.CanPlaceMachine(MachineType.Sawmill, resPos, Direction.North));
            Assert.IsFalse(sim.CanPlaceMachine(MachineType.Storage, resPos, Direction.North));

            // Harvesters CAN be placed on a resource node
            Assert.IsTrue(sim.CanPlaceMachine(MachineType.Sawblade, resPos, Direction.North));
            Assert.IsTrue(sim.CanPlaceMachine(MachineType.Drill, resPos, Direction.North));
            Assert.IsTrue(sim.CanPlaceMachine(MachineType.RoboticArm, resPos, Direction.North));

            // Inventory consumption check
            Assert.IsFalse(sim.PlaceMachine(MachineType.Sawblade, resPos, Direction.North, consumeFromInventory: true),
                "Placing with 0 stock and consumeFromInventory=true must fail.");
            sim.AddMachineToInventory(MachineType.Sawblade, 1);
            Assert.IsTrue(sim.PlaceMachine(MachineType.Sawblade, resPos, Direction.North, consumeFromInventory: true));
            Assert.AreEqual(0, sim.GetMachineInventoryCount(MachineType.Sawblade));

            // Duplicate placement on occupied tile rejected
            Assert.IsFalse(sim.CanPlaceMachine(MachineType.Drill, resPos, Direction.North));

            // Out-of-bounds placement rejected
            Assert.IsFalse(sim.CanPlaceMachine(MachineType.ConveyorNormal, new GridPos(-1, 5), Direction.North));
            Assert.IsFalse(sim.CanPlaceMachine(MachineType.ConveyorNormal, new GridPos(16, 5), Direction.North));

            // Bridge placed near North edge facing South (valid), cannot rotate CW/CCW to face North (out of bounds!)
            GridPos nearTop = new GridPos(8, 14);
            Assert.IsTrue(sim.PlaceMachine(MachineType.ConveyorBridge, nearTop, Direction.South, bridgeLength: 4, consumeFromInventory: false));
            // Rotate South -> West (exit X=4, valid)
            Assert.IsTrue(sim.RotateMachine(nearTop, clockwise: true));
            Assert.AreEqual(Direction.West, sim.GetMachine(nearTop).Facing);
            // Rotate West -> North (exit Y=18 >= 16, INVALID!)
            Assert.IsFalse(sim.RotateMachine(nearTop, clockwise: true),
                "Bridge rotation that would place exit out of grid bounds must be rejected.");
            Assert.AreEqual(Direction.West, sim.GetMachine(nearTop).Facing);
        }

        [TestMethod]
        public void RemoveMachine_SalvagesAllBufferedAndBeltItems_AndRefundsTile()
        {
            FactorySimulation sim = CreateBlankSim();
            GridPos millPos = new GridPos(10, 10);
            GridPos beltPos = new GridPos(11, 10);

            sim.PlaceMachine(MachineType.Sawmill, millPos, Direction.East, consumeFromInventory: false);
            sim.PlaceMachine(MachineType.ConveyorNormal, beltPos, Direction.East, consumeFromInventory: false);

            MachineInstance mill = sim.GetMachine(millPos);
            mill.AddToBuffer(mill.InputBuffer, ItemIds.RawEbony, 5);
            mill.AddToBuffer(mill.OutputBuffer, ItemIds.PlankEbony, 3);

            MachineInstance belt = sim.GetMachine(beltPos);
            belt.BeltItems.Add(new ConveyorItem(ItemIds.RawDiamond, Direction.West, Direction.East, 0.5f, stackCount: 4));

            Assert.IsTrue(sim.RemoveMachine(millPos, refundToInventory: true));
            Assert.IsTrue(sim.RemoveMachine(beltPos, refundToInventory: true));

            Assert.IsNull(sim.GetMachine(millPos));
            Assert.IsNull(sim.GetMachine(beltPos));
            Assert.AreEqual(1, sim.GetMachineInventoryCount(MachineType.Sawmill));
            Assert.AreEqual(1, sim.GetMachineInventoryCount(MachineType.ConveyorNormal));
            Assert.AreEqual(5, sim.GetPlayerItemCount(ItemIds.RawEbony));
            Assert.AreEqual(3, sim.GetPlayerItemCount(ItemIds.PlankEbony));
            Assert.AreEqual(4, sim.GetPlayerItemCount(ItemIds.RawDiamond));
        }

        [TestMethod]
        public void ConveyorStackDowngrade_HighEfficiencyToLowEfficiency_ConservesEveryItem()
        {
            FactorySimulation sim = CreateBlankSim();
            GridPos fastHighEffBelt = new GridPos(8, 10);
            GridPos baseBelt = new GridPos(9, 10);
            GridPos storagePos = new GridPos(10, 10);

            sim.PlaceMachine(MachineType.ConveyorNormal, fastHighEffBelt, Direction.East, consumeFromInventory: false);
            sim.PlaceMachine(MachineType.ConveyorNormal, baseBelt, Direction.East, consumeFromInventory: false);
            sim.PlaceMachine(MachineType.Storage, storagePos, Direction.East, consumeFromInventory: false);

            // Efficiency Lv7 -> stack size 1 + (6/2) = 4
            MachineInstance upgraded = sim.GetMachine(fastHighEffBelt);
            upgraded.EfficiencyLevel = 7;
            Assert.AreEqual(4, ConveyorNetwork.GetConveyorStackSize(upgraded));

            // Push 4 items as a single stack of 4 into the Efficiency Lv7 belt, draining into a Lv1 belt (maxStack=1)
            Assert.IsTrue(upgraded.TryReceiveItem(ItemIds.RefinedChromite, Direction.West, 4));
            Assert.AreEqual(1, upgraded.BeltItems.Count);
            Assert.AreEqual(4, upgraded.BeltItems[0].StackCount);

            TickSeconds(sim, 6.0f);

            // Every single one of the 4 items must arrive safely in Storage with ZERO loss!
            Assert.AreEqual(4, sim.GetStoredItemCount(ItemIds.RefinedChromite),
                "Stack transfer from high-efficiency belt to base belt must conserve all 4 items.");
            Assert.AreEqual(0, upgraded.TotalBeltItemCount());
            Assert.AreEqual(0, sim.GetMachine(baseBelt).TotalBeltItemCount());
        }

        [TestMethod]
        public void BridgeAndSplitter_FeedingDirectlyIntoCombiner_WorkCleanly()
        {
            FactorySimulation sim = CreateBlankSim();
            // Combiner at (10,10) facing North -> accepts West (Left), South (Back), East (Right)
            GridPos combPos = new GridPos(10, 10);
            Assert.IsTrue(sim.PlaceMachine(MachineType.ConveyorCombiner, combPos, Direction.North, consumeFromInventory: false));
            Assert.IsTrue(sim.PlaceMachine(MachineType.Storage, new GridPos(10, 11), Direction.North, consumeFromInventory: false));

            // Bridge at (7,10) facing East length 3 -> exits directly into Combiner at (10,10) on West side!
            GridPos bridgePos = new GridPos(7, 10);
            Assert.IsTrue(sim.PlaceMachine(MachineType.ConveyorBridge, bridgePos, Direction.East, bridgeLength: 3, consumeFromInventory: false));

            // Splitter at (11,10) facing South -> Right output is West -> enters Combiner at (10,10) on East side!
            GridPos splitterPos = new GridPos(11, 10);
            Assert.IsTrue(sim.PlaceMachine(MachineType.ConveyorSplitter, splitterPos, Direction.South, consumeFromInventory: false));

            MachineInstance bridge = sim.GetMachine(bridgePos);
            MachineInstance splitter = sim.GetMachine(splitterPos);

            int fedBridge = 0, fedSplitter = 0;
            for (int tick = 0; tick < 300; tick++)
            {
                if (fedBridge < 4 && bridge.TryReceiveItem(ItemIds.PlankHickory, Direction.West, 1)) fedBridge++;
                if (fedSplitter < 4 && splitter.TryReceiveItem(ItemIds.PolishedTopaz, Direction.North, 1)) fedSplitter++;
                sim.Tick(0.05f);
            }

            Assert.AreEqual(4, fedBridge);
            Assert.AreEqual(4, fedSplitter);
            Assert.AreEqual(4, sim.GetStoredItemCount(ItemIds.PlankHickory), "Bridge -> Combiner items must arrive.");
            Assert.AreEqual(4, sim.GetStoredItemCount(ItemIds.PolishedTopaz), "Splitter -> Combiner items must arrive.");
        }

        [TestMethod]
        public void InventoryConsumption_AtomicRollback_AndPlayerBeforeStoragePriority()
        {
            FactorySimulation sim = CreateBlankSim();
            GridPos s1Pos = new GridPos(5, 5);
            GridPos s2Pos = new GridPos(6, 5);
            sim.PlaceMachine(MachineType.Storage, s1Pos, Direction.North, consumeFromInventory: false);
            sim.PlaceMachine(MachineType.Storage, s2Pos, Direction.North, consumeFromInventory: false);

            MachineInstance s1 = sim.GetMachine(s1Pos);
            MachineInstance s2 = sim.GetMachine(s2Pos);

            sim.AddPlayerItem(ItemIds.PlankAspen, 3);
            s1.AddToBuffer(s1.InputBuffer, ItemIds.PlankAspen, 4);
            s2.AddToBuffer(s2.InputBuffer, ItemIds.PlankAspen, 5);
            // Total = 12

            // Atomic failure: requesting 13 must consume ZERO items anywhere!
            var tooMuch = new List<Ingredient> { new Ingredient(ItemIds.PlankAspen, 13) };
            Assert.IsFalse(sim.TryConsumeItems(tooMuch));
            Assert.AreEqual(3, sim.GetPlayerItemCount(ItemIds.PlankAspen));
            Assert.AreEqual(4, s1.InputBuffer[ItemIds.PlankAspen]);
            Assert.AreEqual(5, s2.InputBuffer[ItemIds.PlankAspen]);

            // Requesting 8: consumes 3 from PlayerInventory, 4 from s1, 1 from s2 -> leaving 4 in s2!
            var exact8 = new List<Ingredient> { new Ingredient(ItemIds.PlankAspen, 8) };
            Assert.IsTrue(sim.TryConsumeItems(exact8));
            Assert.AreEqual(0, sim.GetPlayerItemCount(ItemIds.PlankAspen));
            Assert.AreEqual(0, s1.TotalInputBufferCount());
            Assert.AreEqual(4, s2.InputBuffer[ItemIds.PlankAspen]);
            Assert.AreEqual(4, sim.GetTotalItemCount(ItemIds.PlankAspen));
        }

        [TestMethod]
        public void ManualHarvest_DepletesNode_RespectsGlobalMultipliers_AndRejectsDepleted()
        {
            FactorySimulation sim = CreateBlankSim();
            GridPos pos = new GridPos(10, 10);
            sim.Grid.SetResource(pos, new ResourceNode(pos, ResourceType.Cherry)); // 22 HP, BaseYield 1

            int harvestEvents = 0;
            sim.OnItemHarvested += (p, id, amt) => harvestEvents += amt;

            // Strike 1: 10 dmg -> 12 HP left, not depleted
            Assert.IsTrue(sim.ManualHarvest(pos, out string id1, out int amt1));
            Assert.AreEqual(0, amt1);
            Assert.IsNull(id1);

            // Strike 2: 10 dmg -> 2 HP left
            Assert.IsTrue(sim.ManualHarvest(pos, out _, out int amt2));
            Assert.AreEqual(0, amt2);

            // Strike 3: 10 dmg -> depleted! Yields 1 raw_cherry
            Assert.IsTrue(sim.ManualHarvest(pos, out string id3, out int amt3));
            Assert.AreEqual(ItemIds.RawCherry, id3);
            Assert.AreEqual(1, amt3);
            Assert.AreEqual(1, harvestEvents);
            Assert.AreEqual(1, sim.GetPlayerItemCount(ItemIds.RawCherry));

            // Striking while depleted returns false
            Assert.IsFalse(sim.ManualHarvest(pos, out _, out _));
        }
    }
}
