using System;
using System.Collections.Generic;
using PixelFactory.Core.Data;

namespace PixelFactory.Core.Simulation
{
    /// <summary>
    /// Tracks lifetime production totals, rolling 10-second throughput rates,
    /// global progression multipliers, and the exponential automation score.
    /// Pure C# 9.0 / .NET Standard 2.1 with zero UnityEngine dependencies.
    /// </summary>
    public class FactoryMetrics
    {
        /// <summary>
        /// Duration in seconds of the rolling throughput measurement window.
        /// </summary>
        public const float ThroughputWindowSeconds = 10.0f;

        private const int MaxExponentialUpgradeLevels = 200;

        private struct ThroughputSample
        {
            public readonly float Timestamp;
            public readonly int Count;
            public readonly double Value;

            public ThroughputSample(float timestamp, int count, double value)
            {
                Timestamp = timestamp;
                Count = count;
                Value = value;
            }
        }

        private readonly Queue<ThroughputSample> _harvestWindow = new Queue<ThroughputSample>();
        private readonly Queue<ThroughputSample> _processWindow = new Queue<ThroughputSample>();
        private readonly Queue<ThroughputSample> _storeWindow = new Queue<ThroughputSample>();

        private long _windowHarvestCount;
        private double _windowHarvestValue;
        private long _windowProcessCount;
        private double _windowProcessValue;
        private long _windowStoreCount;

        /// <summary>Total number of raw items harvested over the factory's lifetime.</summary>
        public long TotalHarvested { get; private set; }

        /// <summary>Total number of processed items produced over the factory's lifetime.</summary>
        public long TotalProcessed { get; private set; }

        /// <summary>Total number of items delivered to storage over the factory's lifetime.</summary>
        public long TotalStored { get; private set; }

        /// <summary>Total number of machines crafted over the factory's lifetime.</summary>
        public long TotalMachinesCrafted { get; private set; }

        /// <summary>Total number of machine upgrades purchased over the factory's lifetime.</summary>
        public long TotalUpgradesPurchased { get; private set; }

        /// <summary>Cumulative base value of all harvested and processed items.</summary>
        public double TotalValueProduced { get; private set; }

        /// <summary>Cumulative base value of all processed items.</summary>
        public double TotalProcessedValue { get; private set; }

        /// <summary>Rolling 10-second throughput of harvested + processed items per second.</summary>
        public float ItemsPerSecond { get; private set; }

        /// <summary>Rolling 10-second throughput of harvested items per second.</summary>
        public float HarvestedPerSecond { get; private set; }

        /// <summary>Rolling 10-second throughput of processed items per second.</summary>
        public float ProcessedPerSecond { get; private set; }

        /// <summary>Rolling 10-second throughput of items delivered to storage per second.</summary>
        public float StoredPerSecond { get; private set; }

        /// <summary>Rolling 10-second base value produced per second (harvested + processed).</summary>
        public double ValuePerSecond { get; private set; }

        /// <summary>Rolling 10-second base value of processed items per second.</summary>
        public double ProcessedValuePerSecond { get; private set; }

        /// <summary>
        /// Exponential automation score combining rolling throughput, tier value of processed items,
        /// total machine upgrade levels, and unlocked milestone tier multipliers.
        /// </summary>
        public double ExponentialAutomationScore { get; private set; }

        /// <summary>Most recently ticked unlocked progression milestone tier (0..7).</summary>
        public int UnlockedMilestoneTier { get; private set; }

        /// <summary>Most recently ticked sum of upgrade levels across placed machines.</summary>
        public int TotalMachineUpgradeLevels { get; private set; }

        /// <summary>Compounded global speed multiplier for the current unlocked milestone tier.</summary>
        public float GlobalSpeedMultiplier { get; private set; } = 1.0f;

        /// <summary>Compounded global yield multiplier for the current unlocked milestone tier.</summary>
        public float GlobalYieldMultiplier { get; private set; } = 1.0f;

        /// <summary>Total simulated seconds tracked by this metrics instance.</summary>
        public float ElapsedTime { get; private set; }

        /// <summary>
        /// Records harvested raw items.
        /// </summary>
        public void RecordHarvest(string itemId, int amount)
        {
            if (amount <= 0)
            {
                return;
            }

            double value = GetItemBaseValue(itemId) * (double)amount;
            TotalHarvested += amount;
            TotalValueProduced += value;

            _harvestWindow.Enqueue(new ThroughputSample(ElapsedTime, amount, value));
            _windowHarvestCount += amount;
            _windowHarvestValue += value;
        }

        /// <summary>
        /// Records finished items output by a processor (or manual processing).
        /// </summary>
        public void RecordProcessed(string itemId, int amount)
        {
            if (amount <= 0)
            {
                return;
            }

            double value = GetItemBaseValue(itemId) * (double)amount;
            TotalProcessed += amount;
            TotalValueProduced += value;
            TotalProcessedValue += value;

            _processWindow.Enqueue(new ThroughputSample(ElapsedTime, amount, value));
            _windowProcessCount += amount;
            _windowProcessValue += value;
        }

        /// <summary>
        /// Records items delivered into storage.
        /// </summary>
        public void RecordStored(string itemId, int amount)
        {
            if (amount <= 0)
            {
                return;
            }

            double value = GetItemBaseValue(itemId) * (double)amount;
            TotalStored += amount;

            _storeWindow.Enqueue(new ThroughputSample(ElapsedTime, amount, value));
            _windowStoreCount += amount;
        }

        /// <summary>
        /// Records a single machine craft operation.
        /// </summary>
        public void RecordCraft()
        {
            TotalMachinesCrafted += 1;
        }

        /// <summary>
        /// Records crafting one or more machines.
        /// </summary>
        public void RecordCraft(int count)
        {
            if (count <= 0)
            {
                return;
            }

            TotalMachinesCrafted += count;
        }

        /// <summary>
        /// Records a machine upgrade purchase.
        /// </summary>
        public void RecordUpgrade()
        {
            TotalUpgradesPurchased += 1;
        }

        /// <summary>
        /// Advances the rolling 10-second throughput window and recomputes
        /// throughput rates, global multipliers, and <see cref="ExponentialAutomationScore"/>.
        /// </summary>
        public void Tick(float deltaTime, int milestoneTier, int totalMachineUpgradeLevels)
        {
            if (deltaTime > 0f && !float.IsNaN(deltaTime) && !float.IsInfinity(deltaTime))
            {
                ElapsedTime += deltaTime;
            }

            int clampedMilestone = milestoneTier < 0 ? 0 : milestoneTier;
            int clampedUpgrades = totalMachineUpgradeLevels < 0 ? 0 : totalMachineUpgradeLevels;

            UnlockedMilestoneTier = clampedMilestone;
            TotalMachineUpgradeLevels = clampedUpgrades;
            GlobalSpeedMultiplier = RecipeCatalog.GetCompoundedSpeedMultiplier(clampedMilestone);
            GlobalYieldMultiplier = RecipeCatalog.GetCompoundedYieldMultiplier(clampedMilestone);

            float cutoff = ElapsedTime - ThroughputWindowSeconds;
            PruneWindow(_harvestWindow, cutoff, ref _windowHarvestCount, ref _windowHarvestValue);
            PruneWindow(_processWindow, cutoff, ref _windowProcessCount, ref _windowProcessValue);
            double unusedStoreValue = 0.0;
            PruneWindow(_storeWindow, cutoff, ref _windowStoreCount, ref unusedStoreValue);

            float effectiveWindow = Math.Min(Math.Max(ElapsedTime, 1.0f), ThroughputWindowSeconds);

            HarvestedPerSecond = _windowHarvestCount / effectiveWindow;
            ProcessedPerSecond = _windowProcessCount / effectiveWindow;
            StoredPerSecond = _windowStoreCount / effectiveWindow;
            ItemsPerSecond = HarvestedPerSecond + ProcessedPerSecond;

            double harvestedValPerSec = _windowHarvestValue / effectiveWindow;
            ProcessedValuePerSecond = _windowProcessValue / effectiveWindow;
            ValuePerSecond = harvestedValPerSec + ProcessedValuePerSecond;

            RecalculateScore(harvestedValPerSec);
        }

        /// <summary>
        /// Restores persisted lifetime totals and progression state (used by <c>SaveSystem</c>).
        /// Clears the transient rolling 10-second sample buffers and recomputes multipliers and score.
        /// </summary>
        public void RestoreTotals(
            long totalHarvested,
            long totalProcessed,
            long totalStored,
            long totalMachinesCrafted,
            long totalUpgradesPurchased,
            double totalValueProduced = 0.0,
            double totalProcessedValue = 0.0,
            float elapsedTime = 0f,
            int milestoneTier = 0,
            int totalMachineUpgradeLevels = 0)
        {
            TotalHarvested = totalHarvested < 0 ? 0 : totalHarvested;
            TotalProcessed = totalProcessed < 0 ? 0 : totalProcessed;
            TotalStored = totalStored < 0 ? 0 : totalStored;
            TotalMachinesCrafted = totalMachinesCrafted < 0 ? 0 : totalMachinesCrafted;
            TotalUpgradesPurchased = totalUpgradesPurchased < 0 ? 0 : totalUpgradesPurchased;
            TotalValueProduced = totalValueProduced > 0.0 && !double.IsNaN(totalValueProduced) && !double.IsInfinity(totalValueProduced)
                ? totalValueProduced
                : 0.0;
            TotalProcessedValue = totalProcessedValue > 0.0 && !double.IsNaN(totalProcessedValue) && !double.IsInfinity(totalProcessedValue)
                ? totalProcessedValue
                : 0.0;
            ElapsedTime = elapsedTime > 0f && !float.IsNaN(elapsedTime) && !float.IsInfinity(elapsedTime)
                ? elapsedTime
                : 0f;

            _harvestWindow.Clear();
            _processWindow.Clear();
            _storeWindow.Clear();
            _windowHarvestCount = 0;
            _windowHarvestValue = 0.0;
            _windowProcessCount = 0;
            _windowProcessValue = 0.0;
            _windowStoreCount = 0;

            HarvestedPerSecond = 0f;
            ProcessedPerSecond = 0f;
            StoredPerSecond = 0f;
            ItemsPerSecond = 0f;
            ProcessedValuePerSecond = 0.0;
            ValuePerSecond = 0.0;

            int clampedMilestone = milestoneTier < 0 ? 0 : milestoneTier;
            int clampedUpgrades = totalMachineUpgradeLevels < 0 ? 0 : totalMachineUpgradeLevels;

            UnlockedMilestoneTier = clampedMilestone;
            TotalMachineUpgradeLevels = clampedUpgrades;
            GlobalSpeedMultiplier = RecipeCatalog.GetCompoundedSpeedMultiplier(clampedMilestone);
            GlobalYieldMultiplier = RecipeCatalog.GetCompoundedYieldMultiplier(clampedMilestone);

            RecalculateScore(0.0);
        }

        /// <summary>
        /// Resets all metrics, rolling throughput windows, and progression multipliers to initial defaults.
        /// </summary>
        public void Reset()
        {
            RestoreTotals(0L, 0L, 0L, 0L, 0L, 0.0, 0.0, 0f, 0, 0);
        }

        private void RecalculateScore(double harvestedValuePerSecond)
        {
            double activeComponent =
                (ItemsPerSecond * 10.0) +
                (ProcessedPerSecond * 25.0) +
                (ProcessedValuePerSecond * 1.5) +
                (harvestedValuePerSecond * 0.25);

            double cumulativeComponent =
                TotalHarvested +
                (TotalProcessed * 3.0) +
                (TotalStored * 1.5) +
                (TotalProcessedValue * 0.1) +
                (TotalMachinesCrafted * 10.0) +
                (TotalUpgradesPurchased * 25.0);

            double baseScore = activeComponent + cumulativeComponent;
            if (baseScore <= 0.0 && UnlockedMilestoneTier == 0 && TotalMachineUpgradeLevels == 0)
            {
                ExponentialAutomationScore = 0.0;
                return;
            }

            if (baseScore <= 0.0)
            {
                baseScore = 1.0;
            }

            double milestoneMultiplier =
                Math.Pow(2.25, UnlockedMilestoneTier) *
                GlobalSpeedMultiplier *
                GlobalYieldMultiplier;

            int expUpgrades = Math.Min(TotalMachineUpgradeLevels, MaxExponentialUpgradeLevels);
            int overflowUpgrades = Math.Max(0, TotalMachineUpgradeLevels - MaxExponentialUpgradeLevels);
            double upgradeMultiplier = Math.Pow(1.12, expUpgrades) * (1.0 + overflowUpgrades * 0.15);

            double score = baseScore * milestoneMultiplier * upgradeMultiplier;
            ExponentialAutomationScore = double.IsNaN(score) || double.IsInfinity(score) ? double.MaxValue : score;
        }

        private static void PruneWindow(
            Queue<ThroughputSample> queue,
            float cutoffTimestamp,
            ref long runningCount,
            ref double runningValue)
        {
            while (queue.Count > 0 && queue.Peek().Timestamp < cutoffTimestamp)
            {
                ThroughputSample expired = queue.Dequeue();
                runningCount -= expired.Count;
                runningValue -= expired.Value;
            }

            if (queue.Count == 0)
            {
                runningCount = 0;
                runningValue = 0.0;
            }
            else
            {
                if (runningCount < 0)
                {
                    runningCount = 0;
                }
                if (runningValue < 0.0)
                {
                    runningValue = 0.0;
                }
            }
        }

        private static int GetItemBaseValue(string itemId)
        {
            if (ItemCatalog.TryGet(itemId, out ItemDefinition definition))
            {
                return definition.BaseValue;
            }
            return 1;
        }
    }
}
