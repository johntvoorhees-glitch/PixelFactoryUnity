using System;
using PixelFactory.Core.Grid;

namespace PixelFactory.Core.Simulation
{
    /// <summary>
    /// Represents an item (or efficiency-upgraded stack of identical items) currently
    /// riding a conveyor belt or conveyor bridge tile.
    /// </summary>
    public class ConveyorItem
    {
        public string ItemId { get; set; }

        /// <summary>
        /// Normalized progress along the current conveyor or bridge span in the range [0, 1].
        /// </summary>
        public float Progress { get; set; }

        /// <summary>
        /// World side of the hosting conveyor tile that this item entered from.
        /// </summary>
        public Direction EntryDirection { get; set; }

        /// <summary>
        /// World side of the hosting conveyor tile that this item aims to exit toward.
        /// </summary>
        public Direction TargetExitDirection { get; set; }

        /// <summary>
        /// Number of identical items carried in this belt slot (default 1; scales up on
        /// efficiency-upgraded conveyors to boost throughput).
        /// </summary>
        public int StackCount { get; set; }

        public ConveyorItem()
        {
            ItemId = string.Empty;
            Progress = 0f;
            EntryDirection = Direction.South;
            TargetExitDirection = Direction.North;
            StackCount = 1;
        }

        public ConveyorItem(
            string itemId,
            Direction entryDirection,
            Direction targetExitDirection,
            float progress = 0f,
            int stackCount = 1)
        {
            if (string.IsNullOrEmpty(itemId))
            {
                throw new ArgumentException("ItemId cannot be null or empty.", nameof(itemId));
            }

            ItemId = itemId;
            EntryDirection = entryDirection;
            TargetExitDirection = targetExitDirection;
            Progress = Clamp01(progress);
            StackCount = stackCount < 1 ? 1 : stackCount;
        }

        /// <summary>
        /// Creates a shallow value copy of this belt item.
        /// </summary>
        public ConveyorItem Clone()
        {
            return new ConveyorItem(
                ItemId,
                EntryDirection,
                TargetExitDirection,
                Progress,
                StackCount);
        }

        public override string ToString()
        {
            return StackCount + "x " + ItemId + " (" + Progress.ToString("0.00") + ", " + EntryDirection + " -> " + TargetExitDirection + ")";
        }

        private static float Clamp01(float value)
        {
            if (value < 0f)
            {
                return 0f;
            }
            if (value > 1f)
            {
                return 1f;
            }
            return value;
        }
    }
}
