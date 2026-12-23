using System;
using System.Collections.Generic;
using PixelFactory.Core.Data;
using PixelFactory.Core.Grid;

namespace PixelFactory.Core.Simulation
{
    /// <summary>
    /// Pure C# simulation engine for all three processor machines:
    /// <see cref="MachineType.Sawmill"/> (Wood -&gt; Planks),
    /// <see cref="MachineType.Polisher"/> (Gems -&gt; Cut &amp; Polished Gems), and
    /// <see cref="MachineType.Refiner"/> (Ores -&gt; Refined Ingots).
    /// </summary>
    public static class MachineProcessors
    {
        private const int MaxCyclesPerTick = 64;
        private const float AccumulatorEpsilon = 0.0001f;

        private static readonly Comparison<MachineInstance> CompareByInstanceId =
            (a, b) => a.InstanceId.CompareTo(b.InstanceId);

        /// <summary>
        /// Advances all processor machines in deterministic <see cref="MachineInstance.InstanceId"/> order,
        /// converting matching raw inputs into processed outputs scaled by efficiency and pushing
        /// finished outputs out each processor's <see cref="MachineInstance.Facing"/> port.
        /// </summary>
        public static void TickProcessors(
            IReadOnlyDictionary<GridPos, MachineInstance> machines,
            float deltaTime,
            float globalSpeedMult,
            float globalYieldMult,
            Action<MachineInstance, string, int> onItemProcessed = null,
            Action<MachineInstance, string, int> onDeliveredToStorage = null)
        {
            if (machines == null || machines.Count == 0 || deltaTime <= 0f)
            {
                return;
            }

            float clampedSpeedMult = globalSpeedMult < 0f ? 0f : globalSpeedMult;
            float clampedYieldMult = globalYieldMult < 0f ? 0f : globalYieldMult;

            var processors = new List<MachineInstance>();
            foreach (KeyValuePair<GridPos, MachineInstance> kvp in machines)
            {
                MachineInstance machine = kvp.Value;
                if (machine != null && machine.Category == MachineCategory.Processor)
                {
                    processors.Add(machine);
                }
            }

            if (processors.Count == 0)
            {
                return;
            }

            processors.Sort(CompareByInstanceId);

            for (int i = 0; i < processors.Count; i++)
            {
                TickSingleProcessor(
                    machines,
                    processors[i],
                    deltaTime,
                    clampedSpeedMult,
                    clampedYieldMult,
                    onItemProcessed,
                    onDeliveredToStorage);
            }
        }

        /// <summary>
        /// Attempts to find a startable <see cref="ProcessingRecipe"/> for <paramref name="processor"/>
        /// using items currently buffered in its <see cref="MachineInstance.InputBuffer"/>.
        /// </summary>
        public static ProcessingRecipe FindStartableRecipe(MachineInstance processor)
        {
            if (processor == null || processor.Category != MachineCategory.Processor || processor.InputBuffer.Count == 0)
            {
                return null;
            }

            IReadOnlyList<ProcessingRecipe> recipes = RecipeCatalog.GetRecipesForProcessor(processor.Type);
            for (int i = 0; i < recipes.Count; i++)
            {
                ProcessingRecipe recipe = recipes[i];
                if (processor.InputBuffer.TryGetValue(recipe.InputItemId, out int available) &&
                    available >= recipe.InputAmount)
                {
                    return recipe;
                }
            }

            return null;
        }

        private static void TickSingleProcessor(
            IReadOnlyDictionary<GridPos, MachineInstance> machines,
            MachineInstance processor,
            float deltaTime,
            float globalSpeedMult,
            float globalYieldMult,
            Action<MachineInstance, string, int> onItemProcessed,
            Action<MachineInstance, string, int> onDeliveredToStorage)
        {
            // First try pushing existing output items to open output buffer space.
            TryPushFromOutputBuffer(machines, processor, onDeliveredToStorage);

            float remainingDt = deltaTime;
            float effectiveSpeed = processor.EffectiveSpeed(globalSpeedMult);
            int outputCapacity = processor.EffectiveBufferCapacity();
            int cycles = 0;

            while (remainingDt > 0f && cycles < MaxCyclesPerTick)
            {
                cycles++;

                ProcessingRecipe activeRecipe = ResolveActiveRecipe(processor);
                if (activeRecipe == null)
                {
                    // Start a new recipe only if output buffer has headroom.
                    if (processor.TotalOutputBufferCount() >= outputCapacity)
                    {
                        break;
                    }

                    activeRecipe = FindStartableRecipe(processor);
                    if (activeRecipe == null)
                    {
                        processor.ActionProgress = 0f;
                        break;
                    }

                    if (!processor.TryTakeFromBuffer(processor.InputBuffer, activeRecipe.InputItemId, activeRecipe.InputAmount))
                    {
                        break;
                    }

                    processor.ActiveRecipeId = activeRecipe.Id;
                    processor.ActionProgress = 0f;
                }

                if (effectiveSpeed <= 0f)
                {
                    break;
                }

                float duration = activeRecipe.BaseDurationSeconds > 0.05f ? activeRecipe.BaseDurationSeconds : 0.05f;
                float progressPerSecond = effectiveSpeed / duration;
                float progressNeeded = 1f - processor.ActionProgress;

                if (progressNeeded <= 0f)
                {
                    // Already at 100% progress, waiting for output buffer headroom.
                    TryPushFromOutputBuffer(machines, processor, onDeliveredToStorage);
                    if (processor.TotalOutputBufferCount() >= outputCapacity)
                    {
                        processor.ActionProgress = 1f;
                        break;
                    }

                    CompleteRecipe(machines, processor, activeRecipe, globalYieldMult, onItemProcessed, onDeliveredToStorage);
                    continue;
                }

                float timeToFinish = progressNeeded / progressPerSecond;
                if (remainingDt < timeToFinish)
                {
                    processor.ActionProgress += progressPerSecond * remainingDt;
                    if (processor.ActionProgress > 1f)
                    {
                        processor.ActionProgress = 1f;
                    }
                    remainingDt = 0f;
                    break;
                }

                // Recipe reaches 100% completion within this tick.
                remainingDt -= timeToFinish;
                TryPushFromOutputBuffer(machines, processor, onDeliveredToStorage);

                if (processor.TotalOutputBufferCount() >= outputCapacity)
                {
                    processor.ActionProgress = 1f;
                    break;
                }

                CompleteRecipe(machines, processor, activeRecipe, globalYieldMult, onItemProcessed, onDeliveredToStorage);
            }

            // Try pushing any newly finished output items out the Front port immediately.
            TryPushFromOutputBuffer(machines, processor, onDeliveredToStorage);
        }

        private static ProcessingRecipe ResolveActiveRecipe(MachineInstance processor)
        {
            if (string.IsNullOrEmpty(processor.ActiveRecipeId))
            {
                return null;
            }

            ProcessingRecipe recipe = RecipeCatalog.GetProcessingRecipeById(processor.ActiveRecipeId);
            if (recipe == null || recipe.ProcessorType != processor.Type)
            {
                processor.ActiveRecipeId = null;
                processor.ActionProgress = 0f;
                return null;
            }

            return recipe;
        }

        private static void CompleteRecipe(
            IReadOnlyDictionary<GridPos, MachineInstance> machines,
            MachineInstance processor,
            ProcessingRecipe recipe,
            float globalYieldMult,
            Action<MachineInstance, string, int> onItemProcessed,
            Action<MachineInstance, string, int> onDeliveredToStorage)
        {
            int outputAmount = CalculateEfficiencyYield(
                recipe.OutputAmount,
                processor.EffectiveEfficiency(globalYieldMult),
                processor);

            if (outputAmount > 0)
            {
                processor.AddToBuffer(processor.OutputBuffer, recipe.OutputItemId, outputAmount);
                onItemProcessed?.Invoke(processor, recipe.OutputItemId, outputAmount);
            }

            processor.ActiveRecipeId = null;
            processor.ActionProgress = 0f;

            TryPushFromOutputBuffer(machines, processor, onDeliveredToStorage);
        }

        internal static int CalculateEfficiencyYield(int baseAmount, float effectiveEfficiency, MachineInstance machine)
        {
            if (baseAmount <= 0 || effectiveEfficiency <= 0f)
            {
                return 0;
            }

            float rawOut = baseAmount * effectiveEfficiency;
            int whole = (int)Math.Floor(rawOut);
            float fraction = rawOut - whole;

            machine.BonusYieldAccumulator += fraction;
            while (machine.BonusYieldAccumulator >= 1f - AccumulatorEpsilon)
            {
                whole++;
                machine.BonusYieldAccumulator -= 1f;
            }

            if (machine.BonusYieldAccumulator < 0f)
            {
                machine.BonusYieldAccumulator = 0f;
            }

            return whole;
        }

        internal static bool TryPushFromOutputBuffer(
            IReadOnlyDictionary<GridPos, MachineInstance> machines,
            MachineInstance source,
            Action<MachineInstance, string, int> onDeliveredToStorage,
            Direction? overrideExitSide = null)
        {
            if (source == null || source.OutputBuffer.Count == 0)
            {
                return false;
            }

            Direction exitSide = overrideExitSide.HasValue ? overrideExitSide.Value : source.Facing;
            GridPos targetPos = ConveyorNetwork.GetExitTargetPosition(source, exitSide);
            if (!machines.TryGetValue(targetPos, out MachineInstance target) || target == null || target == source)
            {
                return false;
            }

            Direction incomingSide = exitSide.Opposite();
            if (!target.AcceptsInputOnSide(incomingSide))
            {
                return false;
            }

            string candidateItemId = FindFirstPushableItem(source.OutputBuffer, target, incomingSide, out int availableCount);
            if (candidateItemId == null || availableCount <= 0)
            {
                return false;
            }

            int pushCount = DeterminePushCount(target, incomingSide, candidateItemId, availableCount);
            if (pushCount <= 0)
            {
                return false;
            }

            if (!ConveyorNetwork.TryPushItemFromMachine(machines, source, exitSide, candidateItemId, pushCount, onDeliveredToStorage))
            {
                if (pushCount > 1 &&
                    ConveyorNetwork.TryPushItemFromMachine(machines, source, exitSide, candidateItemId, 1, onDeliveredToStorage))
                {
                    source.TryTakeFromBuffer(source.OutputBuffer, candidateItemId, 1);
                    return true;
                }
                return false;
            }

            source.TryTakeFromBuffer(source.OutputBuffer, candidateItemId, pushCount);
            return true;
        }

        internal static string FindFirstPushableItem(
            Dictionary<string, int> buffer,
            MachineInstance target,
            Direction targetIncomingSide,
            out int availableCount)
        {
            availableCount = 0;
            if (buffer == null || buffer.Count == 0)
            {
                return null;
            }

            string bestKey = null;
            int bestCount = 0;

            foreach (KeyValuePair<string, int> kvp in buffer)
            {
                if (kvp.Value <= 0)
                {
                    continue;
                }

                if (target != null && !target.CanAcceptItem(kvp.Key, targetIncomingSide, 1))
                {
                    continue;
                }

                if (bestKey == null || string.CompareOrdinal(kvp.Key, bestKey) < 0)
                {
                    bestKey = kvp.Key;
                    bestCount = kvp.Value;
                }
            }

            availableCount = bestCount;
            return bestKey;
        }

        internal static int DeterminePushCount(
            MachineInstance target,
            Direction targetIncomingSide,
            string itemId,
            int availableCount)
        {
            if (target == null || availableCount <= 0)
            {
                return 0;
            }

            if (target.IsConveyor)
            {
                int maxStack = ConveyorNetwork.GetConveyorStackSize(target);
                int desired = Math.Min(availableCount, maxStack);
                if (target.CanAcceptItem(itemId, targetIncomingSide, desired))
                {
                    return desired;
                }

                // Fallback for partial merge headroom on efficiency-upgraded conveyors.
                for (int count = desired - 1; count >= 1; count--)
                {
                    if (target.CanAcceptItem(itemId, targetIncomingSide, count))
                    {
                        return count;
                    }
                }

                return 0;
            }

            int room = target.EffectiveBufferCapacity() - target.TotalInputBufferCount();
            if (room <= 0)
            {
                return 0;
            }

            int transfer = Math.Min(availableCount, room);
            return target.CanAcceptItem(itemId, targetIncomingSide, transfer) ? transfer : 0;
        }
    }
}
