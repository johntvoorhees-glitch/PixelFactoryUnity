using System;
using System.Collections.Generic;
using PixelFactory.Core.Data;
using PixelFactory.Core.Grid;

namespace PixelFactory.Core.Simulation
{
    /// <summary>
    /// Pure C# simulation engine and inventory query helpers for <see cref="MachineType.Storage"/> units.
    /// Storage accepts incoming items on Left, Back, and Right ports into <see cref="MachineInstance.InputBuffer"/>,
    /// exposes stored items to the player's global factory inventory, and pushes stored items out its
    /// rotated Front (<see cref="MachineInstance.Facing"/>) port when connected to a downstream receiver.
    /// </summary>
    public static class MachineStorage
    {
        private const int MaxPushesPerTick = 64;

        private static readonly Comparison<MachineInstance> CompareByInstanceId =
            (a, b) => a.InstanceId.CompareTo(b.InstanceId);

        /// <summary>
        /// Advances all <see cref="MachineType.Storage"/> units in deterministic <see cref="MachineInstance.InstanceId"/> order,
        /// pushing stored items out each storage unit's rotated <see cref="MachineInstance.Facing"/> port onto any
        /// connected conveyor, processor, or downstream storage.
        /// </summary>
        public static void TickStorage(
            IReadOnlyDictionary<GridPos, MachineInstance> machines,
            float deltaTime,
            float globalSpeedMult,
            Action<MachineInstance, string, int> onDeliveredToStorage = null)
        {
            if (machines == null || machines.Count == 0 || deltaTime <= 0f)
            {
                return;
            }

            float clampedSpeedMult = globalSpeedMult < 0f ? 0f : globalSpeedMult;

            var storages = new List<MachineInstance>();
            foreach (KeyValuePair<GridPos, MachineInstance> kvp in machines)
            {
                MachineInstance machine = kvp.Value;
                if (machine != null && machine.Type == MachineType.Storage)
                {
                    storages.Add(machine);
                }
            }

            if (storages.Count == 0)
            {
                return;
            }

            storages.Sort(CompareByInstanceId);

            for (int i = 0; i < storages.Count; i++)
            {
                TickSingleStorage(machines, storages[i], deltaTime, clampedSpeedMult, onDeliveredToStorage);
            }
        }

        /// <summary>
        /// Returns the total quantity of <paramref name="itemId"/> stored across all placed <see cref="MachineType.Storage"/> units.
        /// </summary>
        public static int GetStoredItemCount(IReadOnlyDictionary<GridPos, MachineInstance> machines, string itemId)
        {
            if (machines == null || string.IsNullOrEmpty(itemId))
            {
                return 0;
            }

            int total = 0;
            foreach (KeyValuePair<GridPos, MachineInstance> kvp in machines)
            {
                MachineInstance machine = kvp.Value;
                if (machine == null || machine.Type != MachineType.Storage)
                {
                    continue;
                }

                if (machine.InputBuffer.TryGetValue(itemId, out int inCount) && inCount > 0)
                {
                    total += inCount;
                }
                if (machine.OutputBuffer.TryGetValue(itemId, out int outCount) && outCount > 0)
                {
                    total += outCount;
                }
            }

            return total;
        }

        /// <summary>
        /// Returns an aggregated map of all items currently stored across all placed <see cref="MachineType.Storage"/> units.
        /// </summary>
        public static Dictionary<string, int> GetAllStoredItems(IReadOnlyDictionary<GridPos, MachineInstance> machines)
        {
            var totals = new Dictionary<string, int>(StringComparer.Ordinal);
            if (machines == null)
            {
                return totals;
            }

            foreach (KeyValuePair<GridPos, MachineInstance> kvp in machines)
            {
                MachineInstance machine = kvp.Value;
                if (machine == null || machine.Type != MachineType.Storage)
                {
                    continue;
                }

                AccumulateBuffer(totals, machine.InputBuffer);
                AccumulateBuffer(totals, machine.OutputBuffer);
            }

            return totals;
        }

        /// <summary>
        /// Deterministically consumes up to <paramref name="amount"/> units of <paramref name="itemId"/>
        /// from placed <see cref="MachineType.Storage"/> units ordered by <see cref="MachineInstance.InstanceId"/>.
        /// Returns the exact number of units consumed.
        /// </summary>
        public static int ConsumeFromStorage(
            IReadOnlyDictionary<GridPos, MachineInstance> machines,
            string itemId,
            int amount)
        {
            if (machines == null || string.IsNullOrEmpty(itemId) || amount <= 0)
            {
                return 0;
            }

            var storages = new List<MachineInstance>();
            foreach (KeyValuePair<GridPos, MachineInstance> kvp in machines)
            {
                MachineInstance machine = kvp.Value;
                if (machine != null && machine.Type == MachineType.Storage)
                {
                    storages.Add(machine);
                }
            }

            if (storages.Count == 0)
            {
                return 0;
            }

            storages.Sort(CompareByInstanceId);

            int remaining = amount;
            for (int i = 0; i < storages.Count && remaining > 0; i++)
            {
                MachineInstance storage = storages[i];
                remaining -= TakeUpTo(storage, storage.InputBuffer, itemId, remaining);
                if (remaining > 0)
                {
                    remaining -= TakeUpTo(storage, storage.OutputBuffer, itemId, remaining);
                }
            }

            return amount - remaining;
        }

        /// <summary>
        /// Returns the total number of items currently stored across all <see cref="MachineType.Storage"/> units.
        /// </summary>
        public static int GetTotalStorageUsed(IReadOnlyDictionary<GridPos, MachineInstance> machines)
        {
            if (machines == null)
            {
                return 0;
            }

            int total = 0;
            foreach (KeyValuePair<GridPos, MachineInstance> kvp in machines)
            {
                MachineInstance machine = kvp.Value;
                if (machine != null && machine.Type == MachineType.Storage)
                {
                    total += machine.TotalInputBufferCount() + machine.TotalOutputBufferCount();
                }
            }

            return total;
        }

        /// <summary>
        /// Returns the combined effective buffer capacity across all placed <see cref="MachineType.Storage"/> units.
        /// </summary>
        public static int GetTotalStorageCapacity(IReadOnlyDictionary<GridPos, MachineInstance> machines)
        {
            if (machines == null)
            {
                return 0;
            }

            int total = 0;
            foreach (KeyValuePair<GridPos, MachineInstance> kvp in machines)
            {
                MachineInstance machine = kvp.Value;
                if (machine != null && machine.Type == MachineType.Storage)
                {
                    total += machine.EffectiveBufferCapacity();
                }
            }

            return total;
        }

        private static void TickSingleStorage(
            IReadOnlyDictionary<GridPos, MachineInstance> machines,
            MachineInstance storage,
            float deltaTime,
            float globalSpeedMult,
            Action<MachineInstance, string, int> onDeliveredToStorage)
        {
            // Consolidate any stray OutputBuffer entries back into InputBuffer so storage has one unified inventory.
            ConsolidateOutputIntoInput(storage);

            if (storage.InputBuffer.Count == 0)
            {
                storage.ActionProgress = 0f;
                return;
            }

            Direction exitSide = storage.Facing;
            GridPos targetPos = storage.Position + exitSide.ToDelta();
            if (!machines.TryGetValue(targetPos, out MachineInstance target) || target == null || target == storage)
            {
                storage.ActionProgress = 0f;
                return;
            }

            Direction targetIncomingSide = exitSide.Opposite();
            if (!target.AcceptsInputOnSide(targetIncomingSide))
            {
                storage.ActionProgress = 0f;
                return;
            }

            float actionsPerSecond = storage.EffectiveSpeed(globalSpeedMult);
            if (actionsPerSecond <= 0f)
            {
                return;
            }

            int maxNonConveyorBatch = Math.Max(1, (int)Math.Floor(storage.EffectiveEfficiency(1f)));
            storage.ActionProgress += actionsPerSecond * deltaTime;

            int pushes = 0;
            while (storage.ActionProgress >= 1f && pushes < MaxPushesPerTick)
            {
                pushes++;

                string itemId = MachineProcessors.FindFirstPushableItem(
                    storage.InputBuffer,
                    target,
                    targetIncomingSide,
                    out int available);

                if (itemId == null || available <= 0)
                {
                    storage.ActionProgress = 1f;
                    break;
                }

                int cappedAvailable = target.IsConveyor
                    ? available
                    : Math.Min(available, maxNonConveyorBatch);

                int pushCount = MachineProcessors.DeterminePushCount(target, targetIncomingSide, itemId, cappedAvailable);
                if (pushCount <= 0)
                {
                    storage.ActionProgress = 1f;
                    break;
                }

                if (!ConveyorNetwork.TryPushItemFromMachine(machines, storage, exitSide, itemId, pushCount, onDeliveredToStorage))
                {
                    if (pushCount > 1 &&
                        ConveyorNetwork.TryPushItemFromMachine(machines, storage, exitSide, itemId, 1, onDeliveredToStorage))
                    {
                        storage.TryTakeFromBuffer(storage.InputBuffer, itemId, 1);
                        storage.ActionProgress -= 1f;
                        continue;
                    }

                    storage.ActionProgress = 1f;
                    break;
                }

                storage.TryTakeFromBuffer(storage.InputBuffer, itemId, pushCount);
                storage.ActionProgress -= 1f;
            }

            if (storage.ActionProgress > 1f)
            {
                storage.ActionProgress = 1f;
            }
        }

        private static void ConsolidateOutputIntoInput(MachineInstance storage)
        {
            if (storage.OutputBuffer.Count == 0)
            {
                return;
            }

            var keys = new List<string>(storage.OutputBuffer.Keys);
            for (int i = 0; i < keys.Count; i++)
            {
                string key = keys[i];
                if (storage.OutputBuffer.TryGetValue(key, out int count) && count > 0)
                {
                    storage.AddToBuffer(storage.InputBuffer, key, count);
                }
            }
            storage.OutputBuffer.Clear();
        }

        private static void AccumulateBuffer(Dictionary<string, int> totals, Dictionary<string, int> buffer)
        {
            if (buffer == null || buffer.Count == 0)
            {
                return;
            }

            foreach (KeyValuePair<string, int> kvp in buffer)
            {
                if (kvp.Value <= 0)
                {
                    continue;
                }

                if (totals.TryGetValue(kvp.Key, out int existing))
                {
                    totals[kvp.Key] = existing + kvp.Value;
                }
                else
                {
                    totals[kvp.Key] = kvp.Value;
                }
            }
        }

        private static int TakeUpTo(MachineInstance storage, Dictionary<string, int> buffer, string itemId, int maxTake)
        {
            if (buffer == null || maxTake <= 0)
            {
                return 0;
            }

            if (!buffer.TryGetValue(itemId, out int available) || available <= 0)
            {
                return 0;
            }

            int take = Math.Min(available, maxTake);
            storage.TryTakeFromBuffer(buffer, itemId, take);
            return take;
        }
    }
}
