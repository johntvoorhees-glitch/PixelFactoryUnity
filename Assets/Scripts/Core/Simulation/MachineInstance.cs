using System;
using System.Collections.Generic;
using PixelFactory.Core.Data;
using PixelFactory.Core.Grid;

namespace PixelFactory.Core.Simulation
{
    /// <summary>
    /// Runtime instance of any placed machine tile (conveyors, bridges, processors,
    /// harvesters, or storage) including rotation, upgrade levels, I/O port geometry,
    /// belt items, and internal buffers.
    /// </summary>
    public class MachineInstance
    {
        public int InstanceId { get; set; }
        public MachineType Type { get; set; }
        public GridPos Position { get; set; }
        public Direction Facing { get; set; }

        public int SpeedLevel { get; set; }
        public int EfficiencyLevel { get; set; }

        /// <summary>
        /// Span distance for <see cref="MachineType.ConveyorBridge"/> (clamped to 2..8),
        /// or 0 for all other machine types.
        /// </summary>
        public int BridgeLength { get; set; }

        public List<ConveyorItem> BeltItems { get; }
        public Dictionary<string, int> InputBuffer { get; }
        public Dictionary<string, int> OutputBuffer { get; }

        public float ActionProgress { get; set; }
        public string ActiveRecipeId { get; set; }

        /// <summary>
        /// Deterministic fractional yield accumulator for efficiency upgrades so
        /// fractional bonus output accumulates reliably without RNG variance.
        /// </summary>
        public float BonusYieldAccumulator { get; set; }

        public int SplitterNextOutputIndex { get; set; }
        public int CombinerNextInputIndex { get; set; }

        public MachineDefinition Definition
        {
            get { return MachineCatalog.Get(Type); }
        }

        public MachineCategory Category
        {
            get { return MachineCatalog.Get(Type).Category; }
        }

        public bool IsConveyor
        {
            get { return MachineCatalog.Get(Type).Category == MachineCategory.Conveyor; }
        }

        public bool IsBridge
        {
            get { return Type == MachineType.ConveyorBridge; }
        }

        public MachineInstance(
            int instanceId,
            MachineType type,
            GridPos position,
            Direction facing,
            int bridgeLength = MachineCatalog.BridgeMinLength)
        {
            InstanceId = instanceId;
            Type = type;
            Position = position;
            Facing = facing;
            SpeedLevel = 1;
            EfficiencyLevel = 1;

            if (type == MachineType.ConveyorBridge)
            {
                BridgeLength = ClampBridgeLength(bridgeLength);
            }
            else
            {
                BridgeLength = 0;
            }

            BeltItems = new List<ConveyorItem>();
            InputBuffer = new Dictionary<string, int>(StringComparer.Ordinal);
            OutputBuffer = new Dictionary<string, int>(StringComparer.Ordinal);
            ActionProgress = 0f;
            ActiveRecipeId = null;
            BonusYieldAccumulator = 0f;
            SplitterNextOutputIndex = 0;
            CombinerNextInputIndex = 0;
        }

        /// <summary>
        /// Computes effective actions/sec or tiles/sec speed incorporating SpeedLevel and global multiplier.
        /// </summary>
        public float EffectiveSpeed(float globalSpeedMult = 1f)
        {
            MachineDefinition def = MachineCatalog.Get(Type);
            return def.BaseSpeed * RecipeCatalog.GetSpeedMultiplierForLevel(SpeedLevel) * globalSpeedMult;
        }

        /// <summary>
        /// Computes effective yield/efficiency multiplier incorporating EfficiencyLevel and global multiplier.
        /// </summary>
        public float EffectiveEfficiency(float globalYieldMult = 1f)
        {
            MachineDefinition def = MachineCatalog.Get(Type);
            return def.BaseEfficiency * RecipeCatalog.GetEfficiencyMultiplierForLevel(EfficiencyLevel) * globalYieldMult;
        }

        /// <summary>
        /// Computes effective buffer capacity (or conveyor slot capacity) scaled by EfficiencyLevel.
        /// </summary>
        public int EffectiveBufferCapacity()
        {
            MachineDefinition def = MachineCatalog.Get(Type);
            return (int)Math.Ceiling(def.BaseBufferCapacity * RecipeCatalog.GetBufferCapacityMultiplierForLevel(EfficiencyLevel));
        }

        /// <summary>
        /// Total item count currently stored across all item types in <see cref="InputBuffer"/>.
        /// </summary>
        public int TotalInputBufferCount()
        {
            return SumBuffer(InputBuffer);
        }

        /// <summary>
        /// Total item count currently stored across all item types in <see cref="OutputBuffer"/>.
        /// </summary>
        public int TotalOutputBufferCount()
        {
            return SumBuffer(OutputBuffer);
        }

        /// <summary>
        /// Total item count (summing <see cref="ConveyorItem.StackCount"/>) currently riding <see cref="BeltItems"/>.
        /// </summary>
        public int TotalBeltItemCount()
        {
            int total = 0;
            for (int i = 0; i < BeltItems.Count; i++)
            {
                total += BeltItems[i].StackCount;
            }
            return total;
        }

        /// <summary>
        /// Minimum normalized progress spacing between consecutive items on this conveyor.
        /// </summary>
        public float GetMinBeltSpacing()
        {
            int capacity = Math.Max(1, EffectiveBufferCapacity());
            return 1f / capacity;
        }

        /// <summary>
        /// Returns the world grid coordinate where a <see cref="MachineType.ConveyorBridge"/>
        /// delivers items (<c>Position + Facing.ToDelta() * BridgeLength</c>).
        /// </summary>
        public GridPos GetBridgeExitPosition()
        {
            return Position + (Facing.ToDelta() * BridgeLength);
        }

        /// <summary>
        /// Returns the intermediate tiles (<c>1 .. BridgeLength - 1</c>) stepped over by a bridge.
        /// Returns an empty array for non-bridge machines.
        /// </summary>
        public GridPos[] GetBridgeSpannedTiles()
        {
            if (Type != MachineType.ConveyorBridge || BridgeLength <= 1)
            {
                return Array.Empty<GridPos>();
            }

            int spanCount = BridgeLength - 1;
            GridPos delta = Facing.ToDelta();
            var spanned = new GridPos[spanCount];
            for (int i = 0; i < spanCount; i++)
            {
                spanned[i] = Position + (delta * (i + 1));
            }
            return spanned;
        }

        /// <summary>
        /// Returns the world cardinal sides on which this machine accepts incoming items.
        /// </summary>
        public Direction[] GetInputSides()
        {
            RelativeSide[] relativeSides = MachineCatalog.Get(Type).InputSides;
            if (relativeSides.Length == 0)
            {
                return Array.Empty<Direction>();
            }

            var worldSides = new Direction[relativeSides.Length];
            for (int i = 0; i < relativeSides.Length; i++)
            {
                worldSides[i] = Facing.RelativeToWorld(relativeSides[i]);
            }
            return worldSides;
        }

        /// <summary>
        /// Returns the world cardinal sides from which this machine outputs items.
        /// </summary>
        public Direction[] GetOutputSides()
        {
            RelativeSide[] relativeSides = MachineCatalog.Get(Type).OutputSides;
            if (relativeSides.Length == 0)
            {
                return Array.Empty<Direction>();
            }

            var worldSides = new Direction[relativeSides.Length];
            for (int i = 0; i < relativeSides.Length; i++)
            {
                worldSides[i] = Facing.RelativeToWorld(relativeSides[i]);
            }
            return worldSides;
        }

        /// <summary>
        /// Checks whether <paramref name="sideOfThisMachine"/> is one of this machine's world input ports.
        /// </summary>
        public bool AcceptsInputOnSide(Direction sideOfThisMachine)
        {
            RelativeSide[] relativeSides = MachineCatalog.Get(Type).InputSides;
            for (int i = 0; i < relativeSides.Length; i++)
            {
                if (Facing.RelativeToWorld(relativeSides[i]) == sideOfThisMachine)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Checks whether <paramref name="sideOfThisMachine"/> is one of this machine's world output ports.
        /// </summary>
        public bool OutputsOnSide(Direction sideOfThisMachine)
        {
            RelativeSide[] relativeSides = MachineCatalog.Get(Type).OutputSides;
            for (int i = 0; i < relativeSides.Length; i++)
            {
                if (Facing.RelativeToWorld(relativeSides[i]) == sideOfThisMachine)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Checks whether this machine can currently accept 1 unit of <paramref name="itemId"/>
        /// entering through its world side <paramref name="incomingFromWorldSide"/>.
        /// </summary>
        public bool CanAcceptItem(string itemId, Direction incomingFromWorldSide)
        {
            return CanAcceptItem(itemId, incomingFromWorldSide, 1);
        }

        /// <summary>
        /// Checks whether this machine can currently accept <paramref name="stackCount"/> units of
        /// <paramref name="itemId"/> entering through its world side <paramref name="incomingFromWorldSide"/>.
        /// </summary>
        public bool CanAcceptItem(string itemId, Direction incomingFromWorldSide, int stackCount)
        {
            if (string.IsNullOrEmpty(itemId) || stackCount <= 0)
            {
                return false;
            }

            if (!AcceptsInputOnSide(incomingFromWorldSide))
            {
                return false;
            }

            MachineDefinition def = MachineCatalog.Get(Type);
            switch (def.Category)
            {
                case MachineCategory.Conveyor:
                    return CanConveyorAcceptItem(itemId, stackCount);

                case MachineCategory.Processor:
                    if (RecipeCatalog.GetProcessingRecipe(Type, itemId) == null)
                    {
                        return false;
                    }
                    return TotalInputBufferCount() + stackCount <= EffectiveBufferCapacity();

                case MachineCategory.Storage:
                case MachineCategory.Harvester:
                    return TotalInputBufferCount() + stackCount <= EffectiveBufferCapacity();

                default:
                    return false;
            }
        }

        /// <summary>
        /// Attempts to insert <paramref name="stackCount"/> units of <paramref name="itemId"/>
        /// entering through this machine's world side <paramref name="incomingFromWorldSide"/>.
        /// </summary>
        public bool TryReceiveItem(string itemId, Direction incomingFromWorldSide, int stackCount = 1)
        {
            if (!CanAcceptItem(itemId, incomingFromWorldSide, stackCount))
            {
                return false;
            }

            MachineDefinition def = MachineCatalog.Get(Type);
            if (def.Category == MachineCategory.Conveyor)
            {
                // If an efficiency-upgraded conveyor already has a matching item in its entry zone
                // with stack capacity remaining, merge directly into that stack.
                if (TryMergeIntoEntryBeltItem(itemId, stackCount))
                {
                    return true;
                }

                Direction targetExit = DetermineInitialBeltExitDirection();
                BeltItems.Add(new ConveyorItem(itemId, incomingFromWorldSide, targetExit, 0f, stackCount));
                return true;
            }

            AddToBuffer(InputBuffer, itemId, stackCount);
            return true;
        }

        /// <summary>
        /// Adds <paramref name="amount"/> of <paramref name="itemId"/> to the specified buffer dictionary.
        /// </summary>
        public void AddToBuffer(Dictionary<string, int> buffer, string itemId, int amount)
        {
            if (buffer == null || string.IsNullOrEmpty(itemId) || amount <= 0)
            {
                return;
            }

            if (buffer.TryGetValue(itemId, out int current))
            {
                buffer[itemId] = current + amount;
            }
            else
            {
                buffer[itemId] = amount;
            }
        }

        /// <summary>
        /// Attempts to remove exactly <paramref name="amount"/> of <paramref name="itemId"/> from <paramref name="buffer"/>.
        /// </summary>
        public bool TryTakeFromBuffer(Dictionary<string, int> buffer, string itemId, int amount)
        {
            if (buffer == null || string.IsNullOrEmpty(itemId) || amount <= 0)
            {
                return false;
            }

            if (!buffer.TryGetValue(itemId, out int current) || current < amount)
            {
                return false;
            }

            int remaining = current - amount;
            if (remaining <= 0)
            {
                buffer.Remove(itemId);
            }
            else
            {
                buffer[itemId] = remaining;
            }

            return true;
        }

        /// <summary>
        /// Attempts to take up to <paramref name="maxCount"/> units of any available item from <paramref name="buffer"/>.
        /// </summary>
        public bool TryTakeAnyFromBuffer(Dictionary<string, int> buffer, out string itemId, int maxCount, out int taken)
        {
            itemId = null;
            taken = 0;

            if (buffer == null || maxCount <= 0 || buffer.Count == 0)
            {
                return false;
            }

            string foundKey = null;
            int foundCount = 0;
            foreach (KeyValuePair<string, int> kvp in buffer)
            {
                if (kvp.Value > 0)
                {
                    foundKey = kvp.Key;
                    foundCount = kvp.Value;
                    break;
                }
            }

            if (foundKey == null)
            {
                return false;
            }

            int takeAmount = Math.Min(maxCount, foundCount);
            int remaining = foundCount - takeAmount;
            if (remaining <= 0)
            {
                buffer.Remove(foundKey);
            }
            else
            {
                buffer[foundKey] = remaining;
            }

            itemId = foundKey;
            taken = takeAmount;
            return true;
        }

        /// <summary>
        /// Rotates this machine 90 degrees clockwise or counter-clockwise and updates any
        /// active belt item directions to match the new orientation.
        /// </summary>
        public void Rotate(bool clockwise = true)
        {
            Facing = clockwise ? Facing.RotateCW() : Facing.RotateCCW();

            if (IsConveyor && BeltItems.Count > 0)
            {
                Direction[] outputs = GetOutputSides();
                for (int i = 0; i < BeltItems.Count; i++)
                {
                    ConveyorItem item = BeltItems[i];
                    item.EntryDirection = clockwise ? item.EntryDirection.RotateCW() : item.EntryDirection.RotateCCW();
                    if (outputs.Length == 1)
                    {
                        item.TargetExitDirection = outputs[0];
                    }
                    else if (outputs.Length > 1)
                    {
                        item.TargetExitDirection = clockwise ? item.TargetExitDirection.RotateCW() : item.TargetExitDirection.RotateCCW();
                    }
                }
            }
        }

        /// <summary>
        /// Updates the span length of a <see cref="MachineType.ConveyorBridge"/> if <paramref name="length"/>
        /// lies within <see cref="MachineCatalog.BridgeMinLength"/>..<see cref="MachineCatalog.BridgeMaxLength"/>.
        /// Returns false for non-bridge machines or out-of-range lengths.
        /// </summary>
        public bool SetBridgeLength(int length)
        {
            if (Type != MachineType.ConveyorBridge)
            {
                return false;
            }

            MachineDefinition def = MachineCatalog.Get(Type);
            if (length < def.MinBridgeLength || length > def.MaxBridgeLength)
            {
                return false;
            }

            BridgeLength = length;
            return true;
        }

        /// <summary>
        /// Checks whether a conveyor currently has space and entry clearance to add a brand-new belt slot.
        /// </summary>
        internal bool CanAcceptNewBeltItem()
        {
            if (!IsConveyor)
            {
                return false;
            }

            int capacity = EffectiveBufferCapacity();
            if (BeltItems.Count >= capacity)
            {
                return false;
            }

            if (BeltItems.Count == 0)
            {
                return true;
            }

            float minSpacing = GetMinBeltSpacing();
            ConveyorItem lastItem = BeltItems[BeltItems.Count - 1];
            return lastItem.Progress >= minSpacing - 0.0001f;
        }

        /// <summary>
        /// Returns the trailing item in the entry zone if it matches <paramref name="itemId"/> and
        /// has remaining stack headroom for efficiency-upgraded conveyors, or null otherwise.
        /// </summary>
        internal ConveyorItem GetMergeableEntryItem(string itemId)
        {
            if (!IsConveyor || BeltItems.Count == 0 || string.IsNullOrEmpty(itemId))
            {
                return null;
            }

            int maxStack = ConveyorNetwork.GetConveyorStackSize(this);
            if (maxStack <= 1)
            {
                return null;
            }

            float minSpacing = GetMinBeltSpacing();
            ConveyorItem lastItem = BeltItems[BeltItems.Count - 1];
            if (lastItem.Progress < minSpacing - 0.0001f &&
                string.Equals(lastItem.ItemId, itemId, StringComparison.Ordinal) &&
                lastItem.StackCount < maxStack)
            {
                return lastItem;
            }

            return null;
        }

        private bool CanConveyorAcceptItem(string itemId, int stackCount)
        {
            if (CanAcceptNewBeltItem())
            {
                return true;
            }

            ConveyorItem mergeTarget = GetMergeableEntryItem(itemId);
            if (mergeTarget != null)
            {
                int maxStack = ConveyorNetwork.GetConveyorStackSize(this);
                return mergeTarget.StackCount + stackCount <= maxStack;
            }

            return false;
        }

        private bool TryMergeIntoEntryBeltItem(string itemId, int stackCount)
        {
            ConveyorItem mergeTarget = GetMergeableEntryItem(itemId);
            if (mergeTarget == null)
            {
                return false;
            }

            int maxStack = ConveyorNetwork.GetConveyorStackSize(this);
            if (mergeTarget.StackCount + stackCount > maxStack)
            {
                return false;
            }

            mergeTarget.StackCount += stackCount;
            return true;
        }

        private Direction DetermineInitialBeltExitDirection()
        {
            Direction[] outputs = GetOutputSides();
            if (outputs.Length == 0)
            {
                return Facing;
            }

            if (outputs.Length == 1)
            {
                return outputs[0];
            }

            // For splitters, preview the upcoming round-robin output side visually.
            int normalizedStart = ((SplitterNextOutputIndex % outputs.Length) + outputs.Length) % outputs.Length;
            int previewIndex = (normalizedStart + BeltItems.Count) % outputs.Length;
            return outputs[previewIndex];
        }

        private static int SumBuffer(Dictionary<string, int> buffer)
        {
            if (buffer == null || buffer.Count == 0)
            {
                return 0;
            }

            int total = 0;
            foreach (KeyValuePair<string, int> kvp in buffer)
            {
                if (kvp.Value > 0)
                {
                    total += kvp.Value;
                }
            }
            return total;
        }

        private static int ClampBridgeLength(int length)
        {
            if (length < MachineCatalog.BridgeMinLength)
            {
                return MachineCatalog.BridgeMinLength;
            }
            if (length > MachineCatalog.BridgeMaxLength)
            {
                return MachineCatalog.BridgeMaxLength;
            }
            return length;
        }

        public override string ToString()
        {
            string extra = Type == MachineType.ConveyorBridge ? ", Len=" + BridgeLength : string.Empty;
            return "#" + InstanceId + " " + Type + " @" + Position + " Facing=" + Facing +
                   " (Spd L" + SpeedLevel + ", Eff L" + EfficiencyLevel + extra + ")";
        }
    }
}
