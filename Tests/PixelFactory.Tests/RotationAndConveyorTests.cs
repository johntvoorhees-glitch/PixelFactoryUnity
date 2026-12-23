using System;
using System.Collections.Generic;
using PixelFactory.Core.Data;
using PixelFactory.Core.Grid;
using PixelFactory.Core.Simulation;

namespace PixelFactory.Tests
{
    [TestClass]
    public class RotationAndConveyorTests
    {
        private static FactorySimulation CreateBlankSim(int width = 32, int height = 32)
        {
            return FactorySimulation.CreateForRestore(new TileGrid(width, height), seed: 101);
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
        public void DirectionHelpers_All4Orientations_CW_CCW_Opposite_Delta_Relative()
        {
            Assert.AreEqual(Direction.East, Direction.North.RotateCW());
            Assert.AreEqual(Direction.South, Direction.East.RotateCW());
            Assert.AreEqual(Direction.West, Direction.South.RotateCW());
            Assert.AreEqual(Direction.North, Direction.West.RotateCW());

            Assert.AreEqual(Direction.West, Direction.North.RotateCCW());
            Assert.AreEqual(Direction.South, Direction.West.RotateCCW());
            Assert.AreEqual(Direction.East, Direction.South.RotateCCW());
            Assert.AreEqual(Direction.North, Direction.East.RotateCCW());

            Assert.AreEqual(Direction.South, Direction.North.Opposite());
            Assert.AreEqual(Direction.West, Direction.East.Opposite());
            Assert.AreEqual(Direction.North, Direction.South.Opposite());
            Assert.AreEqual(Direction.East, Direction.West.Opposite());

            Assert.AreEqual(new GridPos(0, 1), Direction.North.ToDelta());
            Assert.AreEqual(new GridPos(1, 0), Direction.East.ToDelta());
            Assert.AreEqual(new GridPos(0, -1), Direction.South.ToDelta());
            Assert.AreEqual(new GridPos(-1, 0), Direction.West.ToDelta());

            Assert.Approximately(0f, Direction.North.ToUnityZRotation());
            Assert.Approximately(-90f, Direction.East.ToUnityZRotation());
            Assert.Approximately(180f, Direction.South.ToUnityZRotation());
            Assert.Approximately(90f, Direction.West.ToUnityZRotation());

            foreach (Direction facing in DirectionExtensions.AllDirections)
            {
                Assert.AreEqual(facing, facing.RelativeToWorld(RelativeSide.Front));
                Assert.AreEqual(facing.RotateCW(), facing.RelativeToWorld(RelativeSide.Right));
                Assert.AreEqual(facing.Opposite(), facing.RelativeToWorld(RelativeSide.Back));
                Assert.AreEqual(facing.RotateCCW(), facing.RelativeToWorld(RelativeSide.Left));

                foreach (RelativeSide side in new[] { RelativeSide.Front, RelativeSide.Right, RelativeSide.Back, RelativeSide.Left })
                {
                    Direction world = facing.RelativeToWorld(side);
                    Assert.AreEqual(side, facing.WorldToRelative(world));
                }
            }
        }

        [TestMethod]
        public void All13Placeables_RotateCWAndCCW_AndPortConnectivityInAll4Directions()
        {
            FactorySimulation sim = CreateBlankSim(32, 32);
            IReadOnlyList<MachineDefinition> allDefs = MachineCatalog.AllOrdered;
            Assert.AreEqual(13, allDefs.Count, "Must test all 13 placeables.");

            for (int i = 0; i < allDefs.Count; i++)
            {
                MachineDefinition def = allDefs[i];
                GridPos pos = new GridPos(10 + (i % 4) * 3, 10 + (i / 4) * 3);

                Assert.IsTrue(
                    sim.PlaceMachine(def.Type, pos, Direction.North, bridgeLength: 2, consumeFromInventory: false),
                    $"Failed to place {def.Type}.");

                MachineInstance machine = sim.GetMachine(pos);
                Assert.IsNotNull(machine);
                Assert.AreEqual(Direction.North, machine.Facing);

                // Rotate CW through North -> East -> South -> West -> North
                Direction expected = Direction.North;
                for (int step = 0; step < 4; step++)
                {
                    Assert.AreEqual(expected, machine.Facing, $"{def.Type} facing mismatch at CW step {step}.");

                    // Verify every relative input & output side maps cleanly to world sides
                    Direction[] worldInputs = machine.GetInputSides();
                    Direction[] worldOutputs = machine.GetOutputSides();
                    Assert.AreEqual(def.InputSides.Length, worldInputs.Length);
                    Assert.AreEqual(def.OutputSides.Length, worldOutputs.Length);

                    for (int k = 0; k < def.InputSides.Length; k++)
                    {
                        Direction expectedIn = expected.RelativeToWorld(def.InputSides[k]);
                        Assert.AreEqual(expectedIn, worldInputs[k]);
                        Assert.IsTrue(machine.AcceptsInputOnSide(expectedIn));
                    }

                    for (int k = 0; k < def.OutputSides.Length; k++)
                    {
                        Direction expectedOut = expected.RelativeToWorld(def.OutputSides[k]);
                        Assert.AreEqual(expectedOut, worldOutputs[k]);
                        Assert.IsTrue(machine.OutputsOnSide(expectedOut));
                    }

                    Assert.IsTrue(sim.RotateMachine(pos, clockwise: true), $"CW rotation failed for {def.Type}.");
                    expected = expected.RotateCW();
                }

                Assert.AreEqual(Direction.North, machine.Facing, $"{def.Type} should return to North after 4 CW rotations.");

                // Rotate CCW back 4 times
                for (int step = 0; step < 4; step++)
                {
                    Assert.IsTrue(sim.RotateMachine(pos, clockwise: false), $"CCW rotation failed for {def.Type}.");
                    expected = expected.RotateCCW();
                    Assert.AreEqual(expected, machine.Facing, $"{def.Type} facing mismatch at CCW step {step}.");
                }

                Assert.AreEqual(Direction.North, machine.Facing);
            }
        }

        [TestMethod]
        public void ConveyorNormal_TransportsItemsInAll4Directions()
        {
            foreach (Direction dir in DirectionExtensions.AllDirections)
            {
                FactorySimulation sim = CreateBlankSim(24, 24);
                GridPos start = new GridPos(12, 12);
                GridPos delta = dir.ToDelta();

                for (int step = 0; step < 3; step++)
                {
                    GridPos beltPos = start + (delta * step);
                    Assert.IsTrue(sim.PlaceMachine(MachineType.ConveyorNormal, beltPos, dir, consumeFromInventory: false));
                }

                GridPos storagePos = start + (delta * 3);
                Assert.IsTrue(sim.PlaceMachine(MachineType.Storage, storagePos, dir, consumeFromInventory: false));

                MachineInstance firstBelt = sim.GetMachine(start);
                // Insert item into the Back port of the first belt
                Assert.IsTrue(firstBelt.TryReceiveItem(ItemIds.RawAspen, dir.Opposite(), 1));

                TickSeconds(sim, 4.0f);

                Assert.AreEqual(1, sim.GetStoredItemCount(ItemIds.RawAspen),
                    $"Straight conveyor line facing {dir} failed to deliver item to storage.");
            }
        }

        [TestMethod]
        public void ConveyorCurveLeft_And_CurveRight_Turn90DegreesInAll4Orientations()
        {
            foreach (Direction facing in DirectionExtensions.AllDirections)
            {
                // --- CurveLeft: Back -> Left (facing.RotateCCW()) ---
                {
                    FactorySimulation sim = CreateBlankSim(20, 20);
                    GridPos curvePos = new GridPos(10, 10);
                    Direction leftOutDir = facing.RotateCCW();
                    GridPos entryBeltPos = curvePos + facing.Opposite().ToDelta();
                    GridPos storagePos = curvePos + leftOutDir.ToDelta();

                    Assert.IsTrue(sim.PlaceMachine(MachineType.ConveyorNormal, entryBeltPos, facing, consumeFromInventory: false));
                    Assert.IsTrue(sim.PlaceMachine(MachineType.ConveyorCurveLeft, curvePos, facing, consumeFromInventory: false));
                    Assert.IsTrue(sim.PlaceMachine(MachineType.Storage, storagePos, leftOutDir, consumeFromInventory: false));

                    Assert.IsTrue(sim.GetMachine(entryBeltPos).TryReceiveItem(ItemIds.RawCherry, facing.Opposite()));
                    TickSeconds(sim, 3.0f);

                    Assert.AreEqual(1, sim.GetStoredItemCount(ItemIds.RawCherry),
                        $"CurveLeft facing {facing} failed to turn item toward {leftOutDir}.");
                }

                // --- CurveRight: Back -> Right (facing.RotateCW()) ---
                {
                    FactorySimulation sim = CreateBlankSim(20, 20);
                    GridPos curvePos = new GridPos(10, 10);
                    Direction rightOutDir = facing.RotateCW();
                    GridPos entryBeltPos = curvePos + facing.Opposite().ToDelta();
                    GridPos storagePos = curvePos + rightOutDir.ToDelta();

                    Assert.IsTrue(sim.PlaceMachine(MachineType.ConveyorNormal, entryBeltPos, facing, consumeFromInventory: false));
                    Assert.IsTrue(sim.PlaceMachine(MachineType.ConveyorCurveRight, curvePos, facing, consumeFromInventory: false));
                    Assert.IsTrue(sim.PlaceMachine(MachineType.Storage, storagePos, rightOutDir, consumeFromInventory: false));

                    Assert.IsTrue(sim.GetMachine(entryBeltPos).TryReceiveItem(ItemIds.RawOak, facing.Opposite()));
                    TickSeconds(sim, 3.0f);

                    Assert.AreEqual(1, sim.GetStoredItemCount(ItemIds.RawOak),
                        $"CurveRight facing {facing} failed to turn item toward {rightOutDir}.");
                }
            }
        }

        [TestMethod]
        public void ConveyorSplitter_RoundRobinDistributesAcross3Outputs_AndFallsBackWhenBlocked()
        {
            FactorySimulation sim = CreateBlankSim(20, 20);
            GridPos splitPos = new GridPos(10, 10);
            // Facing North -> Input South, Outputs: Front=North, Left=West, Right=East
            Assert.IsTrue(sim.PlaceMachine(MachineType.ConveyorSplitter, splitPos, Direction.North, consumeFromInventory: false));

            GridPos frontPos = new GridPos(10, 11);
            GridPos leftPos = new GridPos(9, 10);
            GridPos rightPos = new GridPos(11, 10);

            Assert.IsTrue(sim.PlaceMachine(MachineType.Storage, frontPos, Direction.North, consumeFromInventory: false));
            Assert.IsTrue(sim.PlaceMachine(MachineType.Storage, leftPos, Direction.West, consumeFromInventory: false));
            Assert.IsTrue(sim.PlaceMachine(MachineType.Storage, rightPos, Direction.East, consumeFromInventory: false));

            MachineInstance splitter = sim.GetMachine(splitPos);
            MachineInstance sFront = sim.GetMachine(frontPos);
            MachineInstance sLeft = sim.GetMachine(leftPos);
            MachineInstance sRight = sim.GetMachine(rightPos);

            // Feed 9 items cleanly one by one
            int fed = 0;
            for (int tick = 0; tick < 300; tick++)
            {
                if (fed < 9 && splitter.TryReceiveItem(ItemIds.PlankAspen, Direction.South, 1))
                {
                    fed++;
                }
                sim.Tick(0.05f);
            }

            Assert.AreEqual(9, fed, "All 9 items should have entered splitter.");
            Assert.AreEqual(3, sFront.TotalInputBufferCount(), "Front branch should receive exactly 3 of 9 items.");
            Assert.AreEqual(3, sLeft.TotalInputBufferCount(), "Left branch should receive exactly 3 of 9 items.");
            Assert.AreEqual(3, sRight.TotalInputBufferCount(), "Right branch should receive exactly 3 of 9 items.");

            // Now remove right storage (blocking/disconnecting right output) and feed 4 more items -> should split 2 Front / 2 Left without stalling!
            Assert.IsTrue(sim.RemoveMachine(rightPos, refundToInventory: false));
            int fed2 = 0;
            for (int tick = 0; tick < 200; tick++)
            {
                if (fed2 < 4 && splitter.TryReceiveItem(ItemIds.PlankAspen, Direction.South, 1))
                {
                    fed2++;
                }
                sim.Tick(0.05f);
            }

            Assert.AreEqual(4, fed2);
            Assert.AreEqual(5, sFront.TotalInputBufferCount(), "Front should receive 2 additional items.");
            Assert.AreEqual(5, sLeft.TotalInputBufferCount(), "Left should receive 2 additional items.");
        }

        [TestMethod]
        public void ConveyorCombiner_MergesAll3InputsFairlyWithoutStarvation()
        {
            FactorySimulation sim = CreateBlankSim(20, 20);
            GridPos combPos = new GridPos(10, 10);
            // Facing North -> Inputs: South (Back), West (Left), East (Right); Output: North (Front)
            Assert.IsTrue(sim.PlaceMachine(MachineType.ConveyorCombiner, combPos, Direction.North, consumeFromInventory: false));

            GridPos backBeltPos = new GridPos(10, 9);
            GridPos leftBeltPos = new GridPos(9, 10);
            GridPos rightBeltPos = new GridPos(11, 10);
            GridPos storagePos = new GridPos(10, 11);

            Assert.IsTrue(sim.PlaceMachine(MachineType.ConveyorNormal, backBeltPos, Direction.North, consumeFromInventory: false));
            Assert.IsTrue(sim.PlaceMachine(MachineType.ConveyorNormal, leftBeltPos, Direction.East, consumeFromInventory: false));
            Assert.IsTrue(sim.PlaceMachine(MachineType.ConveyorNormal, rightBeltPos, Direction.West, consumeFromInventory: false));
            Assert.IsTrue(sim.PlaceMachine(MachineType.Storage, storagePos, Direction.North, consumeFromInventory: false));

            MachineInstance backBelt = sim.GetMachine(backBeltPos);
            MachineInstance leftBelt = sim.GetMachine(leftBeltPos);
            MachineInstance rightBelt = sim.GetMachine(rightBeltPos);

            int fedWood = 0, fedGem = 0, fedOre = 0;
            for (int tick = 0; tick < 400; tick++)
            {
                if (fedWood < 6 && backBelt.TryReceiveItem(ItemIds.RawAspen, Direction.South, 1)) fedWood++;
                if (fedGem < 6 && leftBelt.TryReceiveItem(ItemIds.RawAmethyst, Direction.West, 1)) fedGem++;
                if (fedOre < 6 && rightBelt.TryReceiveItem(ItemIds.RawGalena, Direction.East, 1)) fedOre++;
                sim.Tick(0.05f);
            }

            Assert.AreEqual(6, fedWood);
            Assert.AreEqual(6, fedGem);
            Assert.AreEqual(6, fedOre);
            Assert.AreEqual(6, sim.GetStoredItemCount(ItemIds.RawAspen), "All 6 wood items from Back input must merge.");
            Assert.AreEqual(6, sim.GetStoredItemCount(ItemIds.RawAmethyst), "All 6 gem items from Left input must merge.");
            Assert.AreEqual(6, sim.GetStoredItemCount(ItemIds.RawGalena), "All 6 ore items from Right input must merge.");
        }

        [TestMethod]
        public void ConveyorBridge_VariableLengths2To8_AndCleanTransportOverOccupiedCrossingTiles()
        {
            // 1. Validate length range 2..8 and bounds rejection
            {
                FactorySimulation sim = CreateBlankSim(20, 20);
                GridPos bridgePos = new GridPos(5, 10);

                Assert.IsFalse(sim.CanPlaceMachine(MachineType.ConveyorBridge, bridgePos, Direction.East, bridgeLength: 1));
                Assert.IsFalse(sim.CanPlaceMachine(MachineType.ConveyorBridge, bridgePos, Direction.East, bridgeLength: 9));
                // Out of bounds exit: X=16 facing East with len 5 -> exit X=21 >= 20
                Assert.IsFalse(sim.CanPlaceMachine(MachineType.ConveyorBridge, new GridPos(16, 10), Direction.East, bridgeLength: 5));

                Assert.IsTrue(sim.PlaceMachine(MachineType.ConveyorBridge, bridgePos, Direction.East, bridgeLength: 2, consumeFromInventory: false));
                MachineInstance bridge = sim.GetMachine(bridgePos);

                for (int len = 2; len <= 8; len++)
                {
                    Assert.IsTrue(sim.SetBridgeLength(bridgePos, len), $"SetBridgeLength({len}) should succeed.");
                    Assert.AreEqual(len, bridge.BridgeLength);
                    Assert.AreEqual(new GridPos(5 + len, 10), bridge.GetBridgeExitPosition());
                    GridPos[] spanned = bridge.GetBridgeSpannedTiles();
                    Assert.AreEqual(len - 1, spanned.Length);
                    for (int s = 0; s < spanned.Length; s++)
                    {
                        Assert.AreEqual(new GridPos(5 + s + 1, 10), spanned[s]);
                    }
                }

                Assert.IsFalse(sim.SetBridgeLength(bridgePos, 1));
                Assert.IsFalse(sim.SetBridgeLength(bridgePos, 9));
                Assert.AreEqual(8, bridge.BridgeLength);
            }

            // 2. Test items crossing CLEANLY OVER occupied belts & machines at lengths 2, 5, and 8!
            foreach (int bridgeLen in new int[] { 2, 5, 8 })
            {
                FactorySimulation sim = CreateBlankSim(24, 24);
                GridPos bridgeStart = new GridPos(4, 10);
                GridPos bridgeExit = new GridPos(4 + bridgeLen, 10);

                // Place East-facing bridge spanning (4,10) -> (4+bridgeLen, 10)
                Assert.IsTrue(sim.PlaceMachine(MachineType.ConveyorBridge, bridgeStart, Direction.East, bridgeLength: bridgeLen, consumeFromInventory: false));
                // Storage at the bridge's landing tile
                Assert.IsTrue(sim.PlaceMachine(MachineType.Storage, bridgeExit, Direction.East, consumeFromInventory: false));

                // Occupy EVERY intermediate tile (5..4+bridgeLen-1, 10) underneath the bridge!
                // First intermediate tile (5,10) is an active North-bound crossing conveyor carrying raw_galena!
                GridPos crossStart = new GridPos(5, 9);
                GridPos crossMid = new GridPos(5, 10);
                GridPos crossStoragePos = new GridPos(5, 11);
                Assert.IsTrue(sim.PlaceMachine(MachineType.ConveyorNormal, crossStart, Direction.North, consumeFromInventory: false));
                Assert.IsTrue(sim.PlaceMachine(MachineType.ConveyorNormal, crossMid, Direction.North, consumeFromInventory: false));
                Assert.IsTrue(sim.PlaceMachine(MachineType.Storage, crossStoragePos, Direction.North, consumeFromInventory: false));

                // Fill all remaining intermediate tiles under the bridge with processors/belts
                for (int x = 6; x < 4 + bridgeLen; x++)
                {
                    MachineType filler = (x % 2 == 0) ? MachineType.Sawmill : MachineType.ConveyorNormal;
                    Assert.IsTrue(sim.PlaceMachine(filler, new GridPos(x, 10), Direction.North, consumeFromInventory: false),
                        $"Should be able to place {filler} underneath bridge at ({x}, 10).");
                }

                MachineInstance bridge = sim.GetMachine(bridgeStart);
                MachineInstance crossBelt = sim.GetMachine(crossStart);
                MachineInstance bridgeStorage = sim.GetMachine(bridgeExit);
                MachineInstance crossStorage = sim.GetMachine(crossStoragePos);

                int fedBridge = 0, fedCross = 0;
                for (int tick = 0; tick < 500; tick++)
                {
                    if (fedBridge < 5 && bridge.TryReceiveItem(ItemIds.RawDiamond, Direction.West, 1))
                    {
                        fedBridge++;
                    }
                    if (fedCross < 5 && crossBelt.TryReceiveItem(ItemIds.RawGalena, Direction.South, 1))
                    {
                        fedCross++;
                    }
                    sim.Tick(0.05f);
                }

                Assert.AreEqual(5, fedBridge, $"Bridge len {bridgeLen}: failed to feed 5 diamonds.");
                Assert.AreEqual(5, fedCross, $"Bridge len {bridgeLen}: failed to feed 5 galena.");

                // Verify ZERO collision and ZERO cross-contamination!
                Assert.AreEqual(5, bridgeStorage.InputBuffer.TryGetValue(ItemIds.RawDiamond, out int dCount) ? dCount : 0,
                    $"Bridge len {bridgeLen} must deliver all 5 diamonds to exit storage.");
                Assert.IsFalse(bridgeStorage.InputBuffer.ContainsKey(ItemIds.RawGalena),
                    $"Bridge len {bridgeLen} exit storage was contaminated by crossing belt!");

                Assert.AreEqual(5, crossStorage.InputBuffer.TryGetValue(ItemIds.RawGalena, out int gCount) ? gCount : 0,
                    $"Crossing belt under bridge len {bridgeLen} must deliver all 5 galena.");
                Assert.IsFalse(crossStorage.InputBuffer.ContainsKey(ItemIds.RawDiamond),
                    $"Crossing belt under bridge len {bridgeLen} was contaminated by bridge items!");
            }
        }
    }
}
