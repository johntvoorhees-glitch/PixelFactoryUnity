using System;
using System.Collections.Generic;
using PixelFactory.Core.Data;
using PixelFactory.Core.Grid;

namespace PixelFactory.Core.Simulation
{
    /// <summary>
    /// Pure C# simulation engine for all three harvester machines:
    /// <see cref="MachineType.Drill"/> (specialized for Ore &amp; Gem),
    /// <see cref="MachineType.Sawblade"/> (specialized for Wood), and
    /// <see cref="MachineType.RoboticArm"/> (precision harvester for all resources + smart transfer arm between adjacent machines/storage).
    /// </summary>
    public static class MachineHarvesters
    {
        /// <summary>
        /// Baseline damage applied per harvest swing before specialization and efficiency multipliers.
        /// </summary>
        public const float BaseDamagePerAction = 5.0f;

        private const int MaxActionsPerTick = 64;

        private static readonly Comparison<MachineInstance> CompareByInstanceId =
            (a, b) => a.InstanceId.CompareTo(b.InstanceId);

        /// <summary>
        /// Advances all harvester machines in deterministic <see cref="MachineInstance.InstanceId"/> order.
        /// </summary>
        public static void TickHarvesters(
            TileGrid grid,
            IReadOnlyDictionary<GridPos, MachineInstance> machines,
            float deltaTime,
            float globalSpeedMult,
            float globalYieldMult,
            Action<GridPos, string, int> onItemHarvested = null,
            Action<MachineInstance, string, int> onDeliveredToStorage = null)
        {
            if (grid == null || machines == null || machines.Count == 0 || deltaTime <= 0f)
            {
                return;
            }

            float clampedSpeedMult = globalSpeedMult < 0f ? 0f : globalSpeedMult;
            float clampedYieldMult = globalYieldMult < 0f ? 0f : globalYieldMult;

            var harvesters = new List<MachineInstance>();
            foreach (KeyValuePair<GridPos, MachineInstance> kvp in machines)
            {
                MachineInstance machine = kvp.Value;
                if (machine != null && machine.Category == MachineCategory.Harvester)
                {
                    harvesters.Add(machine);
                }
            }

            if (harvesters.Count == 0)
            {
                return;
            }

            harvesters.Sort(CompareByInstanceId);

            for (int i = 0; i < harvesters.Count; i++)
            {
                TickSingleHarvester(
                    grid,
                    machines,
                    harvesters[i],
                    deltaTime,
                    clampedSpeedMult,
                    clampedYieldMult,
                    onItemHarvested,
                    onDeliveredToStorage);
            }
        }

        /// <summary>
        /// Resolves the target <see cref="ResourceNode"/> and canonical output direction for a harvester:
        /// 1) Underneath (<see cref="MachineInstance.Position"/>) -&gt; outputs <see cref="MachineInstance.Facing"/>;
        /// 2) Behind (<c>Position + Facing.Opposite().ToDelta()</c>) -&gt; outputs <see cref="MachineInstance.Facing"/>;
        /// 3) In front (<c>Position + Facing.ToDelta()</c>) -&gt; outputs <see cref="DirectionExtensions.Opposite(Direction)"/>.
        /// </summary>
        public static bool TryResolveHarvestTarget(
            TileGrid grid,
            MachineInstance harvester,
            out ResourceNode targetNode,
            out Direction outputDirection)
        {
            targetNode = null;
            outputDirection = harvester != null ? harvester.Facing : Direction.North;

            if (grid == null || harvester == null)
            {
                return false;
            }

            // 1. Resource directly underneath the harvester
            ResourceNode underneath = grid.GetResource(harvester.Position);
            if (underneath != null)
            {
                targetNode = underneath;
                outputDirection = harvester.Facing;
                return true;
            }

            // 2. Resource behind (Back port) -> harvest and eject toward Front (Facing)
            GridPos behindPos = harvester.Position + harvester.Facing.Opposite().ToDelta();
            if (grid.InBounds(behindPos))
            {
                ResourceNode behind = grid.GetResource(behindPos);
                if (behind != null)
                {
                    targetNode = behind;
                    outputDirection = harvester.Facing;
                    return true;
                }
            }

            // 3. Resource only in front (Front port) -> harvest and eject toward Back (Facing.Opposite)
            GridPos frontPos = harvester.Position + harvester.Facing.ToDelta();
            if (grid.InBounds(frontPos))
            {
                ResourceNode inFront = grid.GetResource(frontPos);
                if (inFront != null)
                {
                    targetNode = inFront;
                    outputDirection = harvester.Facing.Opposite();
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Returns the specialization harvest damage multiplier for a harvester type against a resource category.
        /// Sawblade: 2.5x Wood, 0.75x others; Drill: 2.5x Ore &amp; Gem, 0.75x Wood; RoboticArm: 2.0x all.
        /// </summary>
        public static float GetSpecializationMultiplier(MachineType harvesterType, ResourceCategory category)
        {
            switch (harvesterType)
            {
                case MachineType.Sawblade:
                    return category == ResourceCategory.Wood ? 2.5f : 0.75f;

                case MachineType.Drill:
                    return (category == ResourceCategory.Ore || category == ResourceCategory.Gem) ? 2.5f : 0.75f;

                case MachineType.RoboticArm:
                    return 2.0f;

                default:
                    return 1.0f;
            }
        }

        /// <summary>
        /// Computes harvest damage per completed swing for <paramref name="harvester"/> against <paramref name="category"/>.
        /// </summary>
        public static float GetDamagePerSwing(MachineInstance harvester, ResourceCategory category)
        {
            if (harvester == null)
            {
                return 0f;
            }

            float specMult = GetSpecializationMultiplier(harvester.Type, category);
            float levelDamageBonus = 1f + (0.20f * Math.Max(0, harvester.EfficiencyLevel - 1));
            return BaseDamagePerAction * specMult * levelDamageBonus;
        }

        private static void TickSingleHarvester(
            TileGrid grid,
            IReadOnlyDictionary<GridPos, MachineInstance> machines,
            MachineInstance harvester,
            float deltaTime,
            float globalSpeedMult,
            float globalYieldMult,
            Action<GridPos, string, int> onItemHarvested,
            Action<MachineInstance, string, int> onDeliveredToStorage)
        {
            bool hasResourceTarget = TryResolveHarvestTarget(grid, harvester, out ResourceNode targetNode, out Direction outputDirection);

            // Always try pushing buffered items out the resolved output side.
            MachineProcessors.TryPushFromOutputBuffer(machines, harvester, onDeliveredToStorage, outputDirection);

            if (hasResourceTarget)
            {
                TickResourceHarvesting(
                    machines,
                    harvester,
                    targetNode,
                    outputDirection,
                    deltaTime,
                    globalSpeedMult,
                    globalYieldMult,
                    onItemHarvested,
                    onDeliveredToStorage);
                return;
            }

            // No resource target: RoboticArm acts as a smart transfer arm pulling from Back -> pushing to Front.
            if (harvester.Type == MachineType.RoboticArm)
            {
                TickRoboticArmTransfer(
                    machines,
                    harvester,
                    deltaTime,
                    globalSpeedMult,
                    onDeliveredToStorage);
            }
            else
            {
                harvester.ActionProgress = 0f;
            }
        }

        private static void TickResourceHarvesting(
            IReadOnlyDictionary<GridPos, MachineInstance> machines,
            MachineInstance harvester,
            ResourceNode targetNode,
            Direction outputDirection,
            float deltaTime,
            float globalSpeedMult,
            float globalYieldMult,
            Action<GridPos, string, int> onItemHarvested,
            Action<MachineInstance, string, int> onDeliveredToStorage)
        {
            if (targetNode == null || targetNode.IsDepleted)
            {
                harvester.ActionProgress = 0f;
                return;
            }

            int outputCapacity = harvester.EffectiveBufferCapacity();
            if (harvester.TotalOutputBufferCount() >= outputCapacity)
            {
                return;
            }

            float actionsPerSecond = harvester.EffectiveSpeed(globalSpeedMult);
            if (actionsPerSecond <= 0f)
            {
                return;
            }

            ResourceDefinition resDef = ResourceCatalog.Get(targetNode.ResourceType);
            float damagePerSwing = GetDamagePerSwing(harvester, resDef.Category);

            harvester.ActionProgress += actionsPerSecond * deltaTime;

            int actions = 0;
            while (harvester.ActionProgress >= 1f && actions < MaxActionsPerTick)
            {
                actions++;

                if (targetNode.IsDepleted)
                {
                    harvester.ActionProgress = 0f;
                    break;
                }

                if (harvester.TotalOutputBufferCount() >= outputCapacity)
                {
                    harvester.ActionProgress = 1f;
                    break;
                }

                harvester.ActionProgress -= 1f;

                bool depleted = targetNode.ApplyDamage(damagePerSwing, out int baseHarvested);
                if (depleted && baseHarvested > 0)
                {
                    int yielded = MachineProcessors.CalculateEfficiencyYield(
                        baseHarvested,
                        harvester.EffectiveEfficiency(globalYieldMult),
                        harvester);

                    if (yielded > 0)
                    {
                        string rawItemId = resDef.RawItemId;
                        harvester.AddToBuffer(harvester.OutputBuffer, rawItemId, yielded);
                        onItemHarvested?.Invoke(targetNode.Position, rawItemId, yielded);
                        MachineProcessors.TryPushFromOutputBuffer(machines, harvester, onDeliveredToStorage, outputDirection);
                    }

                    // Node is now depleted and regenerating; clear excess swing progress.
                    harvester.ActionProgress = 0f;
                    break;
                }
            }

            if (harvester.ActionProgress > 1f)
            {
                harvester.ActionProgress = 1f;
            }

            MachineProcessors.TryPushFromOutputBuffer(machines, harvester, onDeliveredToStorage, outputDirection);
        }

        private static void TickRoboticArmTransfer(
            IReadOnlyDictionary<GridPos, MachineInstance> machines,
            MachineInstance arm,
            float deltaTime,
            float globalSpeedMult,
            Action<MachineInstance, string, int> onDeliveredToStorage)
        {
            Direction frontDir = arm.Facing;
            Direction backDir = arm.Facing.Opposite();
            GridPos backPos = arm.Position + backDir.ToDelta();
            GridPos frontPos = arm.Position + frontDir.ToDelta();

            machines.TryGetValue(backPos, out MachineInstance sourceMachine);
            machines.TryGetValue(frontPos, out MachineInstance targetMachine);

            bool hasOwnInput = arm.InputBuffer.Count > 0;
            bool canPullFromSource = sourceMachine != null && sourceMachine != arm && HasPullableItem(sourceMachine);

            if (!hasOwnInput && !canPullFromSource)
            {
                arm.ActionProgress = 0f;
                return;
            }

            float actionsPerSecond = arm.EffectiveSpeed(globalSpeedMult);
            if (actionsPerSecond <= 0f)
            {
                return;
            }

            int maxBatch = Math.Max(1, (int)Math.Floor(arm.EffectiveEfficiency(1f)));
            arm.ActionProgress += actionsPerSecond * deltaTime;

            int transfers = 0;
            while (arm.ActionProgress >= 1f && transfers < MaxActionsPerTick)
            {
                transfers++;

                bool moved = TryExecuteArmTransfer(
                    machines,
                    arm,
                    sourceMachine,
                    targetMachine,
                    frontDir,
                    maxBatch,
                    onDeliveredToStorage);

                if (!moved)
                {
                    arm.ActionProgress = 1f;
                    break;
                }

                arm.ActionProgress -= 1f;
            }

            if (arm.ActionProgress > 1f)
            {
                arm.ActionProgress = 1f;
            }

            MachineProcessors.TryPushFromOutputBuffer(machines, arm, onDeliveredToStorage, frontDir);
        }

        private static bool HasPullableItem(MachineInstance source)
        {
            if (source == null)
            {
                return false;
            }

            if (source.Category == MachineCategory.Storage)
            {
                return source.InputBuffer.Count > 0 || source.OutputBuffer.Count > 0;
            }

            if (source.Category == MachineCategory.Processor || source.Category == MachineCategory.Harvester)
            {
                return source.OutputBuffer.Count > 0;
            }

            if (source.IsConveyor)
            {
                return source.BeltItems.Count > 0 && source.BeltItems[0].Progress >= 1f;
            }

            return false;
        }

        private static bool TryExecuteArmTransfer(
            IReadOnlyDictionary<GridPos, MachineInstance> machines,
            MachineInstance arm,
            MachineInstance sourceMachine,
            MachineInstance targetMachine,
            Direction frontDir,
            int maxBatch,
            Action<MachineInstance, string, int> onDeliveredToStorage)
        {
            Direction targetIncomingSide = frontDir.Opposite();
            bool hasAcceptingTarget = targetMachine != null &&
                                      targetMachine != arm &&
                                      targetMachine.AcceptsInputOnSide(targetIncomingSide);

            // 1. First relay any items already delivered into the RoboticArm's own InputBuffer.
            if (arm.InputBuffer.Count > 0)
            {
                if (TryTransferFromBuffer(
                    machines,
                    arm,
                    arm.InputBuffer,
                    hasAcceptingTarget ? targetMachine : null,
                    frontDir,
                    targetIncomingSide,
                    maxBatch,
                    onDeliveredToStorage))
                {
                    return true;
                }
            }

            if (sourceMachine == null || sourceMachine == arm)
            {
                return false;
            }

            // 2. Pull from an adjacent Storage, Processor, or Harvester behind the arm.
            if (sourceMachine.Category == MachineCategory.Storage)
            {
                if (TryTransferFromBuffer(
                    machines,
                    arm,
                    sourceMachine.InputBuffer,
                    hasAcceptingTarget ? targetMachine : null,
                    frontDir,
                    targetIncomingSide,
                    maxBatch,
                    onDeliveredToStorage))
                {
                    return true;
                }

                if (sourceMachine.OutputBuffer.Count > 0)
                {
                    return TryTransferFromBuffer(
                        machines,
                        arm,
                        sourceMachine.OutputBuffer,
                        hasAcceptingTarget ? targetMachine : null,
                        frontDir,
                        targetIncomingSide,
                        maxBatch,
                        onDeliveredToStorage);
                }

                return false;
            }

            if (sourceMachine.Category == MachineCategory.Processor || sourceMachine.Category == MachineCategory.Harvester)
            {
                return TryTransferFromBuffer(
                    machines,
                    arm,
                    sourceMachine.OutputBuffer,
                    hasAcceptingTarget ? targetMachine : null,
                    frontDir,
                    targetIncomingSide,
                    maxBatch,
                    onDeliveredToStorage);
            }

            // 3. Pull from a ready front item on an adjacent conveyor behind the arm.
            if (sourceMachine.IsConveyor && sourceMachine.BeltItems.Count > 0)
            {
                ConveyorItem frontItem = sourceMachine.BeltItems[0];
                if (frontItem.Progress < 1f || frontItem.StackCount <= 0)
                {
                    return false;
                }

                int available = Math.Min(frontItem.StackCount, maxBatch);
                if (hasAcceptingTarget)
                {
                    int pushCount = MachineProcessors.DeterminePushCount(targetMachine, targetIncomingSide, frontItem.ItemId, available);
                    if (pushCount > 0 &&
                        ConveyorNetwork.TryPushItemFromMachine(machines, arm, frontDir, frontItem.ItemId, pushCount, onDeliveredToStorage))
                    {
                        frontItem.StackCount -= pushCount;
                        if (frontItem.StackCount <= 0)
                        {
                            sourceMachine.BeltItems.RemoveAt(0);
                        }
                        return true;
                    }
                }
                else
                {
                    int armRoom = arm.EffectiveBufferCapacity() - arm.TotalOutputBufferCount();
                    int moveCount = Math.Min(available, armRoom);
                    if (moveCount > 0)
                    {
                        arm.AddToBuffer(arm.OutputBuffer, frontItem.ItemId, moveCount);
                        frontItem.StackCount -= moveCount;
                        if (frontItem.StackCount <= 0)
                        {
                            sourceMachine.BeltItems.RemoveAt(0);
                        }
                        return true;
                    }
                }
            }

            return false;
        }

        private static bool TryTransferFromBuffer(
            IReadOnlyDictionary<GridPos, MachineInstance> machines,
            MachineInstance arm,
            Dictionary<string, int> sourceBuffer,
            MachineInstance acceptingTarget,
            Direction frontDir,
            Direction targetIncomingSide,
            int maxBatch,
            Action<MachineInstance, string, int> onDeliveredToStorage)
        {
            if (sourceBuffer == null || sourceBuffer.Count == 0)
            {
                return false;
            }

            if (acceptingTarget != null)
            {
                string itemId = MachineProcessors.FindFirstPushableItem(sourceBuffer, acceptingTarget, targetIncomingSide, out int available);
                if (itemId == null || available <= 0)
                {
                    return false;
                }

                int desired = Math.Min(available, maxBatch);
                int pushCount = MachineProcessors.DeterminePushCount(acceptingTarget, targetIncomingSide, itemId, desired);
                if (pushCount <= 0)
                {
                    return false;
                }

                if (!ConveyorNetwork.TryPushItemFromMachine(machines, arm, frontDir, itemId, pushCount, onDeliveredToStorage))
                {
                    if (pushCount > 1 &&
                        ConveyorNetwork.TryPushItemFromMachine(machines, arm, frontDir, itemId, 1, onDeliveredToStorage))
                    {
                        arm.TryTakeFromBuffer(sourceBuffer, itemId, 1);
                        return true;
                    }
                    return false;
                }

                arm.TryTakeFromBuffer(sourceBuffer, itemId, pushCount);
                return true;
            }

            // No front receiver: pull into the arm's own OutputBuffer if headroom exists.
            int room = arm.EffectiveBufferCapacity() - arm.TotalOutputBufferCount();
            if (room <= 0)
            {
                return false;
            }

            string anyItemId = MachineProcessors.FindFirstPushableItem(sourceBuffer, null, targetIncomingSide, out int anyCount);
            if (anyItemId == null || anyCount <= 0)
            {
                return false;
            }

            int take = Math.Min(Math.Min(anyCount, maxBatch), room);
            if (take <= 0 || !arm.TryTakeFromBuffer(sourceBuffer, anyItemId, take))
            {
                return false;
            }

            arm.AddToBuffer(arm.OutputBuffer, anyItemId, take);
            return true;
        }
    }
}
