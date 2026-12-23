using System;
using System.Collections.Generic;
using PixelFactory.Core.Data;
using PixelFactory.Core.Grid;

namespace PixelFactory.Core.Simulation
{
    /// <summary>
    /// Pure C# logistics simulation engine governing all 6 conveyor types:
    /// Normal, CurveLeft, CurveRight, Splitter (round-robin with non-blocking fallback),
    /// Combiner (fair multi-side merging), and variable-length Bridge (2..8 tiles stepping
    /// cleanly over all intermediate occupied tiles).
    /// </summary>
    public static class ConveyorNetwork
    {
        private static readonly Comparison<MachineInstance> CompareByInstanceId =
            (a, b) => a.InstanceId.CompareTo(b.InstanceId);

        /// <summary>
        /// Maximum stack count carried per belt slot on a conveyor, scaling with EfficiencyLevel:
        /// <c>1 + (EfficiencyLevel - 1) / 2</c>.
        /// </summary>
        public static int GetConveyorStackSize(MachineInstance conveyor)
        {
            if (conveyor == null)
            {
                return 1;
            }

            int levelOffset = conveyor.EfficiencyLevel - 1;
            if (levelOffset <= 0)
            {
                return 1;
            }

            return 1 + (levelOffset / 2);
        }

        /// <summary>
        /// Computes normalized progress/sec travel speed for a conveyor or bridge.
        /// Bridges scale their normalized speed by <c>EffectiveSpeed / Math.Max(1, BridgeLength * 0.6f)</c>.
        /// </summary>
        public static float GetConveyorTravelSpeed(MachineInstance conveyor, float globalSpeedMult = 1f)
        {
            if (conveyor == null)
            {
                return 0f;
            }

            float clampedGlobal = globalSpeedMult < 0f ? 0f : globalSpeedMult;
            float effectiveSpeed = conveyor.EffectiveSpeed(clampedGlobal);
            if (conveyor.Type == MachineType.ConveyorBridge)
            {
                float lengthDivisor = Math.Max(1f, conveyor.BridgeLength * 0.6f);
                return effectiveSpeed / lengthDivisor;
            }

            return effectiveSpeed;
        }

        /// <summary>
        /// Computes the target tile coordinate reached when exiting <paramref name="source"/>
        /// through world side <paramref name="exitSide"/>. Bridges jump directly to
        /// <see cref="MachineInstance.GetBridgeExitPosition"/> when exiting their Front port.
        /// </summary>
        public static GridPos GetExitTargetPosition(MachineInstance source, Direction exitSide)
        {
            if (source == null)
            {
                return GridPos.Zero;
            }

            if (source.Type == MachineType.ConveyorBridge && exitSide == source.Facing)
            {
                return source.GetBridgeExitPosition();
            }

            return source.Position + exitSide.ToDelta();
        }

        /// <summary>
        /// Advances all items on all conveyors and bridges and routes ready items into
        /// downstream conveyors, bridges, processors, harvesters, or storage units.
        /// Runs in two phases (advance then transfer) so items never teleport across multiple
        /// tiles within a single tick.
        /// </summary>
        public static void TickConveyors(
            IReadOnlyDictionary<GridPos, MachineInstance> machines,
            float deltaTime,
            float globalSpeedMult,
            Action<MachineInstance, string, int> onDeliveredToStorage = null)
        {
            if (machines == null || machines.Count == 0 || deltaTime <= 0f)
            {
                return;
            }

            var conveyors = new List<MachineInstance>();
            var combiners = new List<MachineInstance>();

            foreach (KeyValuePair<GridPos, MachineInstance> kvp in machines)
            {
                MachineInstance machine = kvp.Value;
                if (machine == null || !machine.IsConveyor)
                {
                    continue;
                }

                conveyors.Add(machine);
                if (machine.Type == MachineType.ConveyorCombiner)
                {
                    combiners.Add(machine);
                }
            }

            if (conveyors.Count == 0)
            {
                return;
            }

            conveyors.Sort(CompareByInstanceId);
            if (combiners.Count > 1)
            {
                combiners.Sort(CompareByInstanceId);
            }

            // Phase 1: Advance all existing belt items respecting front-to-back spacing.
            for (int i = 0; i < conveyors.Count; i++)
            {
                AdvanceBeltItems(conveyors[i], deltaTime, globalSpeedMult);
            }

            // Phase 2a: Fair round-robin pull into Combiners from adjacent single-output conveyors
            // so saturated Left, Back, and Right branches never starve one another.
            for (int i = 0; i < combiners.Count; i++)
            {
                PullFairlyIntoCombiner(machines, combiners[i], onDeliveredToStorage);
            }

            // Phase 2b: Push ready front items out of all conveyors/bridges into downstream machines.
            for (int i = 0; i < conveyors.Count; i++)
            {
                TransferReadyItemsFromConveyor(machines, conveyors[i], onDeliveredToStorage);
            }
        }

        /// <summary>
        /// Atomically pushes <paramref name="count"/> units of <paramref name="itemId"/> from
        /// <paramref name="source"/> out its world side <paramref name="exitSide"/> into the
        /// connected target machine. Fires <paramref name="onDeliveredToStorage"/> if delivered
        /// into a <see cref="MachineType.Storage"/> unit.
        /// </summary>
        public static bool TryPushItemFromMachine(
            IReadOnlyDictionary<GridPos, MachineInstance> machines,
            MachineInstance source,
            Direction exitSide,
            string itemId,
            int count = 1,
            Action<MachineInstance, string, int> onDeliveredToStorage = null)
        {
            if (machines == null || source == null || string.IsNullOrEmpty(itemId) || count <= 0)
            {
                return false;
            }

            GridPos targetPos = GetExitTargetPosition(source, exitSide);
            if (!machines.TryGetValue(targetPos, out MachineInstance target) || target == null || target == source)
            {
                return false;
            }

            Direction incomingSideOnTarget = exitSide.Opposite();
            if (!target.TryReceiveItem(itemId, incomingSideOnTarget, count))
            {
                return false;
            }

            if (target.Type == MachineType.Storage)
            {
                onDeliveredToStorage?.Invoke(target, itemId, count);
            }

            return true;
        }

        private static void AdvanceBeltItems(MachineInstance conveyor, float deltaTime, float globalSpeedMult)
        {
            List<ConveyorItem> items = conveyor.BeltItems;
            if (items.Count == 0)
            {
                return;
            }

            float travelSpeed = GetConveyorTravelSpeed(conveyor, globalSpeedMult);
            float progressDelta = travelSpeed * deltaTime;
            if (progressDelta <= 0f)
            {
                return;
            }

            float minSpacing = conveyor.GetMinBeltSpacing();

            // Index 0 is the frontmost item (highest Progress); index Count-1 is the rearmost.
            for (int i = 0; i < items.Count; i++)
            {
                ConveyorItem item = items[i];
                float maxProgress = 1f;
                if (i > 0)
                {
                    maxProgress = items[i - 1].Progress - minSpacing;
                    if (maxProgress < 0f)
                    {
                        maxProgress = 0f;
                    }
                }

                float nextProgress = item.Progress + progressDelta;
                if (nextProgress > maxProgress)
                {
                    nextProgress = maxProgress;
                }

                if (nextProgress > item.Progress)
                {
                    item.Progress = nextProgress;
                }
            }
        }

        private static void PullFairlyIntoCombiner(
            IReadOnlyDictionary<GridPos, MachineInstance> machines,
            MachineInstance combiner,
            Action<MachineInstance, string, int> onDeliveredToStorage)
        {
            Direction[] inputSides = combiner.GetInputSides();
            if (inputSides.Length == 0)
            {
                return;
            }

            int startIdx = NormalizeIndex(combiner.CombinerNextInputIndex, inputSides.Length);
            for (int offset = 0; offset < inputSides.Length; offset++)
            {
                int idx = (startIdx + offset) % inputSides.Length;
                Direction inputSide = inputSides[idx];
                GridPos upstreamPos = combiner.Position + inputSide.ToDelta();

                if (!machines.TryGetValue(upstreamPos, out MachineInstance upstream) || upstream == null || upstream == combiner)
                {
                    continue;
                }

                // Only pull from non-splitter, non-bridge adjacent conveyors that aim directly into this combiner.
                // Splitters and bridges run their own routing in Phase 2b.
                if (!upstream.IsConveyor ||
                    upstream.Type == MachineType.ConveyorSplitter ||
                    upstream.Type == MachineType.ConveyorBridge)
                {
                    continue;
                }

                if (upstream.BeltItems.Count == 0 || upstream.BeltItems[0].Progress < 1f)
                {
                    continue;
                }

                Direction[] upstreamOutputs = upstream.GetOutputSides();
                Direction expectedExitFromUpstream = inputSide.Opposite();
                if (upstreamOutputs.Length != 1 || upstreamOutputs[0] != expectedExitFromUpstream)
                {
                    continue;
                }

                ConveyorItem frontItem = upstream.BeltItems[0];
                if (TryTransferBeltItemToTarget(machines, upstream, frontItem, combiner.Position, inputSide, onDeliveredToStorage))
                {
                    frontItem.TargetExitDirection = expectedExitFromUpstream;
                    if (frontItem.StackCount <= 0)
                    {
                        upstream.BeltItems.RemoveAt(0);
                    }

                    combiner.CombinerNextInputIndex = (idx + 1) % inputSides.Length;

                    // If combiner can still accept another merged item on this tick, continue cycling cleanly,
                    // otherwise stop once entry slot is occupied.
                    if (!combiner.CanAcceptNewBeltItem())
                    {
                        break;
                    }
                }
            }
        }

        private static void TransferReadyItemsFromConveyor(
            IReadOnlyDictionary<GridPos, MachineInstance> machines,
            MachineInstance conveyor,
            Action<MachineInstance, string, int> onDeliveredToStorage)
        {
            if (conveyor.BeltItems.Count == 0)
            {
                return;
            }

            ConveyorItem frontItem = conveyor.BeltItems[0];
            if (frontItem.Progress < 1f)
            {
                return;
            }

            if (conveyor.Type == MachineType.ConveyorSplitter)
            {
                TransferFromSplitter(machines, conveyor, frontItem, onDeliveredToStorage);
                return;
            }

            if (conveyor.Type == MachineType.ConveyorBridge)
            {
                Direction exitSide = conveyor.Facing;
                GridPos targetPos = conveyor.GetBridgeExitPosition();
                Direction incomingSide = exitSide.Opposite();
                frontItem.TargetExitDirection = exitSide;

                if (TryTransferBeltItemToTarget(machines, conveyor, frontItem, targetPos, incomingSide, onDeliveredToStorage))
                {
                    if (frontItem.StackCount <= 0)
                    {
                        conveyor.BeltItems.RemoveAt(0);
                    }
                }
                return;
            }

            // ConveyorNormal, ConveyorCurveLeft, ConveyorCurveRight, ConveyorCombiner
            Direction[] outputs = conveyor.GetOutputSides();
            if (outputs.Length == 0)
            {
                return;
            }

            Direction singleExit = outputs[0];
            GridPos nextPos = conveyor.Position + singleExit.ToDelta();
            Direction targetIncomingSide = singleExit.Opposite();
            frontItem.TargetExitDirection = singleExit;

            if (TryTransferBeltItemToTarget(machines, conveyor, frontItem, nextPos, targetIncomingSide, onDeliveredToStorage))
            {
                if (frontItem.StackCount <= 0)
                {
                    conveyor.BeltItems.RemoveAt(0);
                }
            }
        }

        private static void TransferFromSplitter(
            IReadOnlyDictionary<GridPos, MachineInstance> machines,
            MachineInstance splitter,
            ConveyorItem frontItem,
            Action<MachineInstance, string, int> onDeliveredToStorage)
        {
            Direction[] outputs = splitter.GetOutputSides();
            if (outputs.Length == 0)
            {
                return;
            }

            int startIdx = NormalizeIndex(splitter.SplitterNextOutputIndex, outputs.Length);
            for (int offset = 0; offset < outputs.Length; offset++)
            {
                int idx = (startIdx + offset) % outputs.Length;
                Direction exitSide = outputs[idx];
                GridPos targetPos = splitter.Position + exitSide.ToDelta();
                Direction incomingSide = exitSide.Opposite();

                if (TryTransferBeltItemToTarget(machines, splitter, frontItem, targetPos, incomingSide, onDeliveredToStorage))
                {
                    frontItem.TargetExitDirection = exitSide;
                    splitter.SplitterNextOutputIndex = (idx + 1) % outputs.Length;

                    if (frontItem.StackCount <= 0)
                    {
                        splitter.BeltItems.RemoveAt(0);
                    }
                    return;
                }
            }
        }

        private static bool TryTransferBeltItemToTarget(
            IReadOnlyDictionary<GridPos, MachineInstance> machines,
            MachineInstance source,
            ConveyorItem item,
            GridPos targetPos,
            Direction targetIncomingSide,
            Action<MachineInstance, string, int> onDeliveredToStorage)
        {
            if (item == null || item.StackCount <= 0)
            {
                return false;
            }

            if (!machines.TryGetValue(targetPos, out MachineInstance target) || target == null || target == source)
            {
                return false;
            }

            if (!target.AcceptsInputOnSide(targetIncomingSide))
            {
                return false;
            }

            if (target.IsConveyor)
            {
                return TryTransferToConveyorTarget(item, target, targetIncomingSide);
            }

            // Processor validation: must have a valid recipe for this item.
            if (target.Category == MachineCategory.Processor &&
                RecipeCatalog.GetProcessingRecipe(target.Type, item.ItemId) == null)
            {
                return false;
            }

            int availableCapacity = target.EffectiveBufferCapacity() - target.TotalInputBufferCount();
            if (availableCapacity <= 0)
            {
                return false;
            }

            int moveCount = Math.Min(item.StackCount, availableCapacity);
            if (!target.TryReceiveItem(item.ItemId, targetIncomingSide, moveCount))
            {
                return false;
            }

            item.StackCount -= moveCount;
            if (target.Type == MachineType.Storage)
            {
                onDeliveredToStorage?.Invoke(target, item.ItemId, moveCount);
            }

            return true;
        }

        private static bool TryTransferToConveyorTarget(
            ConveyorItem item,
            MachineInstance targetConveyor,
            Direction targetIncomingSide)
        {
            int targetMaxStack = GetConveyorStackSize(targetConveyor);

            if (targetConveyor.CanAcceptNewBeltItem())
            {
                int moveCount = Math.Min(item.StackCount, targetMaxStack);
                if (targetConveyor.TryReceiveItem(item.ItemId, targetIncomingSide, moveCount))
                {
                    item.StackCount -= moveCount;
                    return true;
                }
            }

            // If entry slot is still occupied by a matching item with stack headroom on an
            // efficiency-upgraded conveyor, merge up to the remaining headroom.
            ConveyorItem mergeTarget = targetConveyor.GetMergeableEntryItem(item.ItemId);
            if (mergeTarget != null)
            {
                int room = targetMaxStack - mergeTarget.StackCount;
                int moveCount = Math.Min(item.StackCount, room);
                if (moveCount > 0)
                {
                    mergeTarget.StackCount += moveCount;
                    item.StackCount -= moveCount;
                    return true;
                }
            }

            return false;
        }

        private static int NormalizeIndex(int index, int length)
        {
            if (length <= 0)
            {
                return 0;
            }

            int mod = index % length;
            return mod < 0 ? mod + length : mod;
        }
    }
}
