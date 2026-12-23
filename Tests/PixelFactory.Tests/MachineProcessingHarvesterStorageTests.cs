using System;
using System.Collections.Generic;
using PixelFactory.Core.Data;
using PixelFactory.Core.Grid;
using PixelFactory.Core.Simulation;

namespace PixelFactory.Tests
{
    [TestClass]
    public class MachineProcessingHarvesterStorageTests
    {
        private static FactorySimulation CreateBlankSim(int width = 24, int height = 24)
        {
            return FactorySimulation.CreateForRestore(new TileGrid(width, height), seed: 202);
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
        public void Sawmill_ProcessesAll7WoodsIntoPlanks_AndRejectsNonWood()
        {
            IReadOnlyList<ResourceDefinition> woods = ResourceCatalog.GetByCategory(ResourceCategory.Wood);
            Assert.AreEqual(7, woods.Count);

            foreach (ResourceDefinition wood in woods)
            {
                FactorySimulation sim = CreateBlankSim();
                GridPos millPos = new GridPos(10, 10);
                GridPos beltPos = new GridPos(10, 11);
                GridPos storagePos = new GridPos(10, 12);

                Assert.IsTrue(sim.PlaceMachine(MachineType.Sawmill, millPos, Direction.North, consumeFromInventory: false));
                Assert.IsTrue(sim.PlaceMachine(MachineType.ConveyorNormal, beltPos, Direction.North, consumeFromInventory: false));
                Assert.IsTrue(sim.PlaceMachine(MachineType.Storage, storagePos, Direction.North, consumeFromInventory: false));

                MachineInstance sawmill = sim.GetMachine(millPos);
                // Must reject gems and ores
                Assert.IsFalse(sawmill.CanAcceptItem(ItemIds.RawAmethyst, Direction.South));
                Assert.IsFalse(sawmill.CanAcceptItem(ItemIds.RawGalena, Direction.South));
                // Must accept raw wood on Back side (South)
                Assert.IsTrue(sawmill.TryReceiveItem(wood.RawItemId, Direction.South, 1));

                ProcessingRecipe recipe = RecipeCatalog.GetProcessingRecipe(MachineType.Sawmill, wood.RawItemId);
                Assert.IsNotNull(recipe);

                TickSeconds(sim, recipe.BaseDurationSeconds + 3.0f);

                Assert.AreEqual(1, sim.GetStoredItemCount(wood.ProcessedItemId),
                    $"Sawmill failed to process {wood.RawItemId} -> {wood.ProcessedItemId} onto conveyor & storage.");
            }
        }

        [TestMethod]
        public void Polisher_ProcessesAll7GemsIntoCutAndPolishedGems_AndRejectsNonGems()
        {
            IReadOnlyList<ResourceDefinition> gems = ResourceCatalog.GetByCategory(ResourceCategory.Gem);
            Assert.AreEqual(7, gems.Count);

            foreach (ResourceDefinition gem in gems)
            {
                FactorySimulation sim = CreateBlankSim();
                GridPos polisherPos = new GridPos(10, 10);
                GridPos beltPos = new GridPos(11, 10);
                GridPos storagePos = new GridPos(12, 10);

                Assert.IsTrue(sim.PlaceMachine(MachineType.Polisher, polisherPos, Direction.East, consumeFromInventory: false));
                Assert.IsTrue(sim.PlaceMachine(MachineType.ConveyorNormal, beltPos, Direction.East, consumeFromInventory: false));
                Assert.IsTrue(sim.PlaceMachine(MachineType.Storage, storagePos, Direction.East, consumeFromInventory: false));

                MachineInstance polisher = sim.GetMachine(polisherPos);
                Assert.IsFalse(polisher.CanAcceptItem(ItemIds.RawAspen, Direction.West));
                Assert.IsFalse(polisher.CanAcceptItem(ItemIds.RawGalena, Direction.West));
                Assert.IsTrue(polisher.TryReceiveItem(gem.RawItemId, Direction.West, 1));

                ProcessingRecipe recipe = RecipeCatalog.GetProcessingRecipe(MachineType.Polisher, gem.RawItemId);
                Assert.IsNotNull(recipe);

                TickSeconds(sim, recipe.BaseDurationSeconds + 3.0f);

                Assert.AreEqual(1, sim.GetStoredItemCount(gem.ProcessedItemId),
                    $"Polisher failed to process {gem.RawItemId} -> {gem.ProcessedItemId}.");
            }
        }

        [TestMethod]
        public void Refiner_ProcessesAll7OresIntoRefinedIngots_AndRejectsNonOres()
        {
            IReadOnlyList<ResourceDefinition> ores = ResourceCatalog.GetByCategory(ResourceCategory.Ore);
            Assert.AreEqual(7, ores.Count);

            foreach (ResourceDefinition ore in ores)
            {
                FactorySimulation sim = CreateBlankSim();
                GridPos refinerPos = new GridPos(10, 10);
                GridPos beltPos = new GridPos(10, 9);
                GridPos storagePos = new GridPos(10, 8);

                Assert.IsTrue(sim.PlaceMachine(MachineType.Refiner, refinerPos, Direction.South, consumeFromInventory: false));
                Assert.IsTrue(sim.PlaceMachine(MachineType.ConveyorNormal, beltPos, Direction.South, consumeFromInventory: false));
                Assert.IsTrue(sim.PlaceMachine(MachineType.Storage, storagePos, Direction.South, consumeFromInventory: false));

                MachineInstance refiner = sim.GetMachine(refinerPos);
                Assert.IsFalse(refiner.CanAcceptItem(ItemIds.RawAspen, Direction.North));
                Assert.IsFalse(refiner.CanAcceptItem(ItemIds.RawDiamond, Direction.North));
                Assert.IsTrue(refiner.TryReceiveItem(ore.RawItemId, Direction.North, 1));

                ProcessingRecipe recipe = RecipeCatalog.GetProcessingRecipe(MachineType.Refiner, ore.RawItemId);
                Assert.IsNotNull(recipe);

                TickSeconds(sim, recipe.BaseDurationSeconds + 3.0f);

                Assert.AreEqual(1, sim.GetStoredItemCount(ore.ProcessedItemId),
                    $"Refiner failed to process {ore.RawItemId} -> {ore.ProcessedItemId}.");
            }
        }

        [TestMethod]
        public void Harvesters_Drill_Sawblade_RoboticArm_HarvestAndOutputToConveyors_WithSpecialization()
        {
            // Verify specialization damage multipliers
            Assert.Approximately(2.5f, MachineHarvesters.GetSpecializationMultiplier(MachineType.Sawblade, ResourceCategory.Wood));
            Assert.Approximately(0.75f, MachineHarvesters.GetSpecializationMultiplier(MachineType.Sawblade, ResourceCategory.Ore));
            Assert.Approximately(2.5f, MachineHarvesters.GetSpecializationMultiplier(MachineType.Drill, ResourceCategory.Ore));
            Assert.Approximately(2.5f, MachineHarvesters.GetSpecializationMultiplier(MachineType.Drill, ResourceCategory.Gem));
            Assert.Approximately(0.75f, MachineHarvesters.GetSpecializationMultiplier(MachineType.Drill, ResourceCategory.Wood));
            Assert.Approximately(2.0f, MachineHarvesters.GetSpecializationMultiplier(MachineType.RoboticArm, ResourceCategory.Wood));
            Assert.Approximately(2.0f, MachineHarvesters.GetSpecializationMultiplier(MachineType.RoboticArm, ResourceCategory.Gem));
            Assert.Approximately(2.0f, MachineHarvesters.GetSpecializationMultiplier(MachineType.RoboticArm, ResourceCategory.Ore));

            // 1. Sawblade placed ON Aspen tree -> outputs onto North conveyor -> Storage
            {
                FactorySimulation sim = CreateBlankSim();
                GridPos treePos = new GridPos(10, 10);
                sim.Grid.SetResource(treePos, new ResourceNode(treePos, ResourceType.Aspen));

                Assert.IsTrue(sim.PlaceMachine(MachineType.Sawblade, treePos, Direction.North, consumeFromInventory: false));
                Assert.IsTrue(sim.PlaceMachine(MachineType.ConveyorNormal, new GridPos(10, 11), Direction.North, consumeFromInventory: false));
                Assert.IsTrue(sim.PlaceMachine(MachineType.Storage, new GridPos(10, 12), Direction.North, consumeFromInventory: false));

                TickSeconds(sim, 10.0f);
                Assert.IsGreaterOrEqual(sim.GetStoredItemCount(ItemIds.RawAspen), 2,
                    "Sawblade should harvest Aspen multiple times (with regen) and push onto conveyor.");
            }

            // 2. Drill placed ADJACENT (behind) Galena ore -> outputs onto East conveyor -> Storage
            {
                FactorySimulation sim = CreateBlankSim();
                GridPos orePos = new GridPos(9, 10);
                sim.Grid.SetResource(orePos, new ResourceNode(orePos, ResourceType.Galena));

                Assert.IsTrue(sim.PlaceMachine(MachineType.Drill, new GridPos(10, 10), Direction.East, consumeFromInventory: false));
                Assert.IsTrue(sim.PlaceMachine(MachineType.ConveyorNormal, new GridPos(11, 10), Direction.East, consumeFromInventory: false));
                Assert.IsTrue(sim.PlaceMachine(MachineType.Storage, new GridPos(12, 10), Direction.East, consumeFromInventory: false));

                TickSeconds(sim, 10.0f);
                Assert.IsGreaterOrEqual(sim.GetStoredItemCount(ItemIds.RawGalena), 1,
                    "Drill should harvest behind Galena ore and push onto East conveyor.");
            }

            // 3. RoboticArm harvesting Amethyst gem in front -> outputs out Back onto South conveyor -> Storage
            {
                FactorySimulation sim = CreateBlankSim();
                GridPos gemPos = new GridPos(10, 11);
                sim.Grid.SetResource(gemPos, new ResourceNode(gemPos, ResourceType.Amethyst));

                // RoboticArm at (10,10) facing North (toward gem at 10,11) -> ejects South to (10,9)
                Assert.IsTrue(sim.PlaceMachine(MachineType.RoboticArm, new GridPos(10, 10), Direction.North, consumeFromInventory: false));
                Assert.IsTrue(sim.PlaceMachine(MachineType.ConveyorNormal, new GridPos(10, 9), Direction.South, consumeFromInventory: false));
                Assert.IsTrue(sim.PlaceMachine(MachineType.Storage, new GridPos(10, 8), Direction.South, consumeFromInventory: false));

                TickSeconds(sim, 10.0f);
                Assert.IsGreaterOrEqual(sim.GetStoredItemCount(ItemIds.RawAmethyst), 1,
                    "RoboticArm facing a gem node should harvest it and output onto rear conveyor.");
            }
        }

        [TestMethod]
        public void RoboticArm_TransfersItemsBetweenAdjacentMachinesAndStorage()
        {
            FactorySimulation sim = CreateBlankSim();

            // Storage A (facing West, so it does NOT auto-push East!) -> RoboticArm facing East -> Sawmill facing East -> Storage B
            GridPos storageAPos = new GridPos(8, 10);
            GridPos armPos = new GridPos(9, 10);
            GridPos sawmillPos = new GridPos(10, 10);
            GridPos storageBPos = new GridPos(11, 10);

            Assert.IsTrue(sim.PlaceMachine(MachineType.Storage, storageAPos, Direction.West, consumeFromInventory: false));
            Assert.IsTrue(sim.PlaceMachine(MachineType.RoboticArm, armPos, Direction.East, consumeFromInventory: false));
            Assert.IsTrue(sim.PlaceMachine(MachineType.Sawmill, sawmillPos, Direction.East, consumeFromInventory: false));
            Assert.IsTrue(sim.PlaceMachine(MachineType.Storage, storageBPos, Direction.East, consumeFromInventory: false));

            MachineInstance storageA = sim.GetMachine(storageAPos);
            MachineInstance storageB = sim.GetMachine(storageBPos);
            storageA.AddToBuffer(storageA.InputBuffer, ItemIds.RawAspen, 4);

            TickSeconds(sim, 12.0f);

            Assert.AreEqual(0, storageA.TotalInputBufferCount(), "RoboticArm should have pulled all 4 logs from Storage A.");
            Assert.AreEqual(4, storageB.InputBuffer.TryGetValue(ItemIds.PlankAspen, out int planks) ? planks : 0,
                "RoboticArm should feed Sawmill, delivering 4 Aspen Planks into Storage B.");
        }

        [TestMethod]
        public void Storage_ReceivesFrom3Sides_ExposesToGlobalCrafting_AndOutputsOnRotatedConveyor()
        {
            FactorySimulation sim = CreateBlankSim();
            GridPos storagePos = new GridPos(10, 10);

            // Storage facing North accepts Back (South), Left (West), Right (East)
            Assert.IsTrue(sim.PlaceMachine(MachineType.Storage, storagePos, Direction.North, consumeFromInventory: false));
            Assert.IsTrue(sim.PlaceMachine(MachineType.ConveyorNormal, new GridPos(10, 9), Direction.North, consumeFromInventory: false));
            Assert.IsTrue(sim.PlaceMachine(MachineType.ConveyorNormal, new GridPos(9, 10), Direction.East, consumeFromInventory: false));
            Assert.IsTrue(sim.PlaceMachine(MachineType.ConveyorNormal, new GridPos(11, 10), Direction.West, consumeFromInventory: false));

            Assert.IsTrue(sim.GetMachine(new GridPos(10, 9)).TryReceiveItem(ItemIds.PlankAspen, Direction.South, 2));
            Assert.IsTrue(sim.GetMachine(new GridPos(9, 10)).TryReceiveItem(ItemIds.RefinedGalena, Direction.West, 1));
            Assert.IsTrue(sim.GetMachine(new GridPos(11, 10)).TryReceiveItem(ItemIds.PolishedAmethyst, Direction.East, 1));

            TickSeconds(sim, 2.5f);

            // Verify received into Storage and exposed to global inventory
            Assert.AreEqual(2, sim.GetStoredItemCount(ItemIds.PlankAspen));
            Assert.AreEqual(1, sim.GetStoredItemCount(ItemIds.RefinedGalena));
            Assert.AreEqual(1, sim.GetStoredItemCount(ItemIds.PolishedAmethyst));
            Assert.AreEqual(2, sim.GetTotalItemCount(ItemIds.PlankAspen));
            Assert.AreEqual(1, sim.GetTotalItemCount(ItemIds.RefinedGalena));
            Assert.AreEqual(0, sim.GetPlayerItemCount(ItemIds.PlankAspen));

            // Craft a ConveyorNormal (costs 2 plank_aspen + 1 refined_galena) directly from Storage!
            int beforeBelts = sim.GetMachineInventoryCount(MachineType.ConveyorNormal);
            Assert.IsTrue(sim.CraftMachine(MachineType.ConveyorNormal, 1), "Should craft using items in Storage.");
            Assert.AreEqual(beforeBelts + 4, sim.GetMachineInventoryCount(MachineType.ConveyorNormal));
            Assert.AreEqual(0, sim.GetStoredItemCount(ItemIds.PlankAspen));
            Assert.AreEqual(0, sim.GetStoredItemCount(ItemIds.RefinedGalena));
            Assert.AreEqual(1, sim.GetStoredItemCount(ItemIds.PolishedAmethyst));

            // Now test rotated output: remove East input belt, place East-facing output belt + second Storage at (12,10),
            // rotate first Storage CW (North -> East), and verify PolishedAmethyst exits East!
            Assert.IsTrue(sim.RemoveMachine(new GridPos(11, 10), refundToInventory: false));
            Assert.IsTrue(sim.PlaceMachine(MachineType.ConveyorNormal, new GridPos(11, 10), Direction.East, consumeFromInventory: false));
            Assert.IsTrue(sim.PlaceMachine(MachineType.Storage, new GridPos(12, 10), Direction.East, consumeFromInventory: false));

            Assert.IsTrue(sim.RotateMachine(storagePos, clockwise: true));
            Assert.AreEqual(Direction.East, sim.GetMachine(storagePos).Facing);

            TickSeconds(sim, 3.0f);

            MachineInstance firstStorage = sim.GetMachine(storagePos);
            MachineInstance secondStorage = sim.GetMachine(new GridPos(12, 10));
            Assert.AreEqual(0, firstStorage.TotalInputBufferCount(), "First storage should have pushed item out rotated East port.");
            Assert.AreEqual(1, secondStorage.InputBuffer.TryGetValue(ItemIds.PolishedAmethyst, out int gemCount) ? gemCount : 0,
                "Second storage should receive PolishedAmethyst from rotated first storage.");
        }
    }
}
