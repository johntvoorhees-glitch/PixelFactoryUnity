using System;
using System.Collections.Generic;
using PixelFactory.Core.Data;
using PixelFactory.Core.Grid;

namespace PixelFactory.Core.Simulation
{
    /// <summary>
    /// Master deterministic pure-C# factory simulation coordinating the regenerating world grid,
    /// placed machines (conveyors, bridges, harvesters, processors, storage), player &amp; machine inventories,
    /// crafting, machine Speed &amp; Efficiency upgrades, exponential progression milestones, and live metrics.
    /// </summary>
    public class FactorySimulation
    {
        /// <summary>
        /// Maximum sub-step duration used when ticking large deltaTime intervals so items
        /// advance smoothly across multi-tile conveyor chains without stalling or teleporting.
        /// </summary>
        public const float MaxSubStepSeconds = 0.2f;

        /// <summary>
        /// Base damage dealt by a single manual harvest action before milestone tier scaling.
        /// </summary>
        public const float BaseManualHarvestDamage = 10.0f;

        public TileGrid Grid { get; private set; }
        public Dictionary<GridPos, MachineInstance> Machines { get; private set; }
        public Dictionary<string, int> PlayerInventory { get; private set; }
        public Dictionary<MachineType, int> MachineInventory { get; private set; }
        public FactoryMetrics Metrics { get; private set; }
        public int CurrentMilestoneTier { get; private set; }
        public int Seed { get; private set; }
        public float ElapsedTime { get; private set; }
        public int NextInstanceId { get; private set; }

        public event Action<GridPos, string, int> OnItemHarvested;
        public event Action<GridPos, string, int> OnItemProcessed;
        public event Action<MachineInstance> OnMachinePlaced;
        public event Action<GridPos, MachineType> OnMachineRemoved;
        public event Action<MachineInstance, UpgradeStat> OnMachineUpgraded;
        public event Action<ProgressionMilestone> OnMilestoneUnlocked;
        public event Action<MachineInstance, string, int> OnItemDeliveredToStorage;

        /// <summary>
        /// Creates a brand-new factory simulation with a deterministically generated world and starter kit.
        /// </summary>
        public FactorySimulation(int width = 48, int height = 48, int seed = 1337)
        {
            if (width <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(width), "Grid width must be positive.");
            }
            if (height <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(height), "Grid height must be positive.");
            }

            Seed = seed;
            Grid = WorldGenerator.Generate(width, height, seed);
            Machines = new Dictionary<GridPos, MachineInstance>();
            PlayerInventory = new Dictionary<string, int>(StringComparer.Ordinal);
            MachineInventory = new Dictionary<MachineType, int>();
            Metrics = new FactoryMetrics();
            CurrentMilestoneTier = 0;
            ElapsedTime = 0f;
            NextInstanceId = 1;

            GrantStarterKit();
            Metrics.Tick(0f, CurrentMilestoneTier, 0);
        }

        private FactorySimulation(
            TileGrid grid,
            int seed,
            int currentMilestoneTier,
            float elapsedTime,
            int nextInstanceId)
        {
            Grid = grid ?? throw new ArgumentNullException(nameof(grid));
            Seed = seed;
            Machines = new Dictionary<GridPos, MachineInstance>();
            PlayerInventory = new Dictionary<string, int>(StringComparer.Ordinal);
            MachineInventory = new Dictionary<MachineType, int>();
            Metrics = new FactoryMetrics();
            CurrentMilestoneTier = currentMilestoneTier < 0 ? 0 : currentMilestoneTier;
            ElapsedTime = elapsedTime > 0f && !float.IsNaN(elapsedTime) && !float.IsInfinity(elapsedTime) ? elapsedTime : 0f;
            NextInstanceId = nextInstanceId < 1 ? 1 : nextInstanceId;
        }

        /// <summary>
        /// Creates an empty simulation container backed by a pre-built <see cref="TileGrid"/>
        /// for deterministic deserialization by <c>SaveSystem</c>.
        /// </summary>
        public static FactorySimulation CreateForRestore(
            TileGrid grid,
            int seed,
            int currentMilestoneTier = 0,
            float elapsedTime = 0f,
            int nextInstanceId = 1)
        {
            var sim = new FactorySimulation(grid, seed, currentMilestoneTier, elapsedTime, nextInstanceId);
            sim.Metrics.Tick(0f, sim.CurrentMilestoneTier, 0);
            return sim;
        }

        /// <summary>
        /// Replaces the simulation's full runtime state from deserialized save data.
        /// Call <see cref="FactoryMetrics.RestoreTotals"/> afterward if restoring historical metric totals.
        /// </summary>
        public void RestoreState(
            TileGrid grid,
            int seed,
            int currentMilestoneTier,
            float elapsedTime,
            int nextInstanceId,
            IEnumerable<MachineInstance> machines,
            IReadOnlyDictionary<string, int> playerInventory,
            IReadOnlyDictionary<MachineType, int> machineInventory)
        {
            if (grid == null)
            {
                throw new ArgumentNullException(nameof(grid));
            }

            Grid = grid;
            Seed = seed;
            CurrentMilestoneTier = currentMilestoneTier < 0 ? 0 : currentMilestoneTier;
            ElapsedTime = elapsedTime > 0f && !float.IsNaN(elapsedTime) && !float.IsInfinity(elapsedTime) ? elapsedTime : 0f;

            Machines.Clear();
            int maxInstanceId = 0;
            if (machines != null)
            {
                foreach (MachineInstance machine in machines)
                {
                    if (machine == null || !Grid.InBounds(machine.Position))
                    {
                        continue;
                    }

                    Machines[machine.Position] = machine;
                    if (machine.InstanceId > maxInstanceId)
                    {
                        maxInstanceId = machine.InstanceId;
                    }
                }
            }

            NextInstanceId = Math.Max(Math.Max(1, nextInstanceId), maxInstanceId + 1);

            PlayerInventory.Clear();
            if (playerInventory != null)
            {
                foreach (KeyValuePair<string, int> kvp in playerInventory)
                {
                    if (!string.IsNullOrEmpty(kvp.Key) && kvp.Value > 0)
                    {
                        PlayerInventory[kvp.Key] = kvp.Value;
                    }
                }
            }

            MachineInventory.Clear();
            if (machineInventory != null)
            {
                foreach (KeyValuePair<MachineType, int> kvp in machineInventory)
                {
                    if (kvp.Value > 0)
                    {
                        MachineInventory[kvp.Key] = kvp.Value;
                    }
                }
            }

            Metrics.Tick(0f, CurrentMilestoneTier, ComputeTotalMachineUpgradeLevels());
        }

        /// <summary>
        /// Advances the entire factory simulation by <paramref name="deltaTime"/> seconds.
        /// </summary>
        public void Tick(float deltaTime)
        {
            if (deltaTime <= 0f || float.IsNaN(deltaTime) || float.IsInfinity(deltaTime))
            {
                return;
            }

            float remaining = deltaTime;
            while (remaining > 0f)
            {
                float stepDt = remaining > MaxSubStepSeconds ? MaxSubStepSeconds : remaining;
                remaining -= stepDt;
                TickSingleStep(stepDt);
            }
        }

        /// <summary>
        /// Performs a manual harvest swing at <paramref name="pos"/> scaled by unlocked progression milestones.
        /// Returns true if a live resource node was struck; sets <paramref name="harvestedItemId"/> and
        /// <paramref name="amount"/> when the strike depletes the node and yields raw items into <see cref="PlayerInventory"/>.
        /// </summary>
        public bool ManualHarvest(GridPos pos, out string harvestedItemId, out int amount)
        {
            harvestedItemId = null;
            amount = 0;

            if (!Grid.InBounds(pos))
            {
                return false;
            }

            ResourceNode node = Grid.GetResource(pos);
            if (node == null || node.IsDepleted)
            {
                return false;
            }

            float manualDamage = BaseManualHarvestDamage * GetGlobalSpeedMultiplier();
            bool depleted = node.ApplyDamage(manualDamage, out int baseYield);
            if (depleted && baseYield > 0)
            {
                int scaledYield = (int)Math.Floor(baseYield * GetGlobalYieldMultiplier());
                if (scaledYield < 1)
                {
                    scaledYield = 1;
                }

                harvestedItemId = ItemCatalog.GetRawItemId(node.ResourceType);
                amount = scaledYield;

                AddPlayerItem(harvestedItemId, amount);
                Metrics.RecordHarvest(harvestedItemId, amount);
                OnItemHarvested?.Invoke(pos, harvestedItemId, amount);
            }

            return true;
        }

        /// <summary>
        /// Manually converts <paramref name="count"/> raw items into processed items (1:1 early-game helper)
        /// using items from <see cref="PlayerInventory"/> and placed <see cref="MachineType.Storage"/> units.
        /// </summary>
        public bool ManualProcess(string rawItemId, int count = 1)
        {
            if (string.IsNullOrEmpty(rawItemId) || count <= 0)
            {
                return false;
            }

            if (!ItemCatalog.TryGet(rawItemId, out ItemDefinition rawDef) || rawDef.Stage != ItemStage.Raw)
            {
                return false;
            }

            var cost = new List<Ingredient>(1) { new Ingredient(rawItemId, count) };
            if (!TryConsumeItems(cost))
            {
                return false;
            }

            string processedItemId = ItemCatalog.GetProcessedItemId(rawDef.SourceResource);
            AddPlayerItem(processedItemId, count);
            Metrics.RecordProcessed(processedItemId, count);
            OnItemProcessed?.Invoke(Grid.Center, processedItemId, count);
            return true;
        }

        /// <summary>
        /// Checks whether a machine of <paramref name="type"/> can be legally placed at <paramref name="pos"/>.
        /// Harvesters may be placed on resource tiles or adjacent empty tiles; other machines require non-resource tiles.
        /// Bridges require a valid length (2..8) whose exit position lies inside grid bounds.
        /// </summary>
        public bool CanPlaceMachine(MachineType type, GridPos pos, Direction facing, int bridgeLength = MachineCatalog.BridgeMinLength)
        {
            if (!Grid.InBounds(pos))
            {
                return false;
            }

            if (Machines.ContainsKey(pos))
            {
                return false;
            }

            MachineDefinition def = MachineCatalog.Get(type);
            if (def.Category != MachineCategory.Harvester && Grid.HasResource(pos))
            {
                return false;
            }

            if (type == MachineType.ConveyorBridge)
            {
                if (bridgeLength < def.MinBridgeLength || bridgeLength > def.MaxBridgeLength)
                {
                    return false;
                }

                GridPos exitPos = pos + (facing.ToDelta() * bridgeLength);
                if (!Grid.InBounds(exitPos))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// Places a machine at <paramref name="pos"/> facing <paramref name="facing"/>, optionally consuming
        /// 1 unit from <see cref="MachineInventory"/>.
        /// </summary>
        public bool PlaceMachine(
            MachineType type,
            GridPos pos,
            Direction facing,
            int bridgeLength = MachineCatalog.BridgeMinLength,
            bool consumeFromInventory = true)
        {
            if (!CanPlaceMachine(type, pos, facing, bridgeLength))
            {
                return false;
            }

            if (consumeFromInventory)
            {
                if (GetMachineInventoryCount(type) <= 0)
                {
                    return false;
                }

                DecrementMachineInventory(type, 1);
            }

            var instance = new MachineInstance(NextInstanceId++, type, pos, facing, bridgeLength);
            Machines[pos] = instance;
            OnMachinePlaced?.Invoke(instance);
            return true;
        }

        /// <summary>
        /// Removes the machine at <paramref name="pos"/>, salvaging any buffered/belt items into
        /// <see cref="PlayerInventory"/> and optionally refunding the machine tile to <see cref="MachineInventory"/>.
        /// </summary>
        public bool RemoveMachine(GridPos pos, bool refundToInventory = true)
        {
            if (!Machines.TryGetValue(pos, out MachineInstance machine))
            {
                return false;
            }

            SalvageMachineItemsToPlayer(machine);
            Machines.Remove(pos);

            if (refundToInventory)
            {
                AddMachineToInventory(machine.Type, 1);
            }

            Metrics.Tick(0f, CurrentMilestoneTier, ComputeTotalMachineUpgradeLevels());
            OnMachineRemoved?.Invoke(pos, machine.Type);
            return true;
        }

        /// <summary>
        /// Rotates the placed machine at <paramref name="pos"/> 90 degrees clockwise or counter-clockwise.
        /// </summary>
        public bool RotateMachine(GridPos pos, bool clockwise = true)
        {
            if (!Machines.TryGetValue(pos, out MachineInstance machine))
            {
                return false;
            }

            if (machine.Type == MachineType.ConveyorBridge)
            {
                Direction nextFacing = clockwise ? machine.Facing.RotateCW() : machine.Facing.RotateCCW();
                GridPos nextExit = machine.Position + (nextFacing.ToDelta() * machine.BridgeLength);
                if (!Grid.InBounds(nextExit))
                {
                    return false;
                }
            }

            machine.Rotate(clockwise);
            return true;
        }

        /// <summary>
        /// Updates the span length (2..8 tiles) of a placed <see cref="MachineType.ConveyorBridge"/> at <paramref name="pos"/>.
        /// </summary>
        public bool SetBridgeLength(GridPos pos, int newLength)
        {
            if (!Machines.TryGetValue(pos, out MachineInstance machine))
            {
                return false;
            }

            if (machine.Type != MachineType.ConveyorBridge)
            {
                return false;
            }

            MachineDefinition def = MachineCatalog.Get(MachineType.ConveyorBridge);
            if (newLength < def.MinBridgeLength || newLength > def.MaxBridgeLength)
            {
                return false;
            }

            GridPos nextExit = machine.Position + (machine.Facing.ToDelta() * newLength);
            if (!Grid.InBounds(nextExit))
            {
                return false;
            }

            return machine.SetBridgeLength(newLength);
        }

        /// <summary>
        /// Checks whether the placed machine at <paramref name="pos"/> can be upgraded along <paramref name="stat"/>
        /// and whether sufficient ingredients exist across <see cref="PlayerInventory"/> and <see cref="MachineType.Storage"/> units.
        /// </summary>
        public bool CanUpgradeMachine(GridPos pos, UpgradeStat stat)
        {
            if (!Machines.TryGetValue(pos, out MachineInstance machine))
            {
                return false;
            }

            int currentLevel = stat == UpgradeStat.Speed ? machine.SpeedLevel : machine.EfficiencyLevel;
            int nextLevel = currentLevel + 1;
            if (nextLevel > machine.Definition.MaxUpgradeLevel)
            {
                return false;
            }

            List<Ingredient> cost = RecipeCatalog.GetUpgradeCost(machine.Type, stat, nextLevel);
            if (cost.Count == 0)
            {
                return false;
            }

            return HasItems(cost);
        }

        /// <summary>
        /// Consumes upgrade ingredients from Player + Storage, increments the machine's <paramref name="stat"/> level,
        /// updates metrics, and raises <see cref="OnMachineUpgraded"/>.
        /// </summary>
        public bool UpgradeMachine(GridPos pos, UpgradeStat stat)
        {
            if (!CanUpgradeMachine(pos, stat))
            {
                return false;
            }

            MachineInstance machine = Machines[pos];
            int currentLevel = stat == UpgradeStat.Speed ? machine.SpeedLevel : machine.EfficiencyLevel;
            int nextLevel = currentLevel + 1;
            List<Ingredient> cost = RecipeCatalog.GetUpgradeCost(machine.Type, stat, nextLevel);

            if (!TryConsumeItems(cost))
            {
                return false;
            }

            if (stat == UpgradeStat.Speed)
            {
                machine.SpeedLevel = nextLevel;
            }
            else
            {
                machine.EfficiencyLevel = nextLevel;
            }

            Metrics.RecordUpgrade();
            Metrics.Tick(0f, CurrentMilestoneTier, ComputeTotalMachineUpgradeLevels());
            OnMachineUpgraded?.Invoke(machine, stat);
            return true;
        }

        /// <summary>
        /// Checks whether the player has sufficient ingredients across Player + Storage to craft
        /// <paramref name="count"/> batches of <paramref name="type"/>.
        /// </summary>
        public bool CanCraftMachine(MachineType type, int count = 1)
        {
            if (count <= 0)
            {
                return false;
            }

            MachineCraftingRecipe recipe = RecipeCatalog.GetMachineRecipe(type);
            return HasItems(ScaleIngredients(recipe.Ingredients, count));
        }

        /// <summary>
        /// Crafts <paramref name="count"/> batches of <paramref name="type"/> into <see cref="MachineInventory"/>.
        /// </summary>
        public bool CraftMachine(MachineType type, int count = 1)
        {
            if (count <= 0)
            {
                return false;
            }

            MachineCraftingRecipe recipe = RecipeCatalog.GetMachineRecipe(type);
            List<Ingredient> scaledCost = ScaleIngredients(recipe.Ingredients, count);
            if (!TryConsumeItems(scaledCost))
            {
                return false;
            }

            int totalProduced = recipe.OutputCount * count;
            AddMachineToInventory(type, totalProduced);
            Metrics.RecordCraft(totalProduced);
            return true;
        }

        /// <summary>
        /// Returns the next locked <see cref="ProgressionMilestone"/>, or null if all milestones are unlocked.
        /// </summary>
        public ProgressionMilestone GetNextMilestone()
        {
            return RecipeCatalog.GetMilestone(CurrentMilestoneTier + 1);
        }

        /// <summary>
        /// Checks whether the next progression milestone exists and its ingredient requirements are satisfied.
        /// </summary>
        public bool CanClaimNextMilestone()
        {
            ProgressionMilestone next = GetNextMilestone();
            if (next == null)
            {
                return false;
            }

            return HasItems(next.Requirements);
        }

        /// <summary>
        /// Consumes the next milestone's requirements from Player + Storage, advances <see cref="CurrentMilestoneTier"/>,
        /// updates compounded global multipliers, and raises <see cref="OnMilestoneUnlocked"/>.
        /// </summary>
        public bool ClaimNextMilestone()
        {
            ProgressionMilestone next = GetNextMilestone();
            if (next == null)
            {
                return false;
            }

            if (!TryConsumeItems(next.Requirements))
            {
                return false;
            }

            CurrentMilestoneTier = next.Tier;
            Metrics.Tick(0f, CurrentMilestoneTier, ComputeTotalMachineUpgradeLevels());
            OnMilestoneUnlocked?.Invoke(next);
            return true;
        }

        /// <summary>
        /// Returns the quantity of <paramref name="itemId"/> held directly in <see cref="PlayerInventory"/>.
        /// </summary>
        public int GetPlayerItemCount(string itemId)
        {
            if (string.IsNullOrEmpty(itemId))
            {
                return 0;
            }

            return PlayerInventory.TryGetValue(itemId, out int count) && count > 0 ? count : 0;
        }

        /// <summary>
        /// Returns the quantity of <paramref name="itemId"/> held across all placed <see cref="MachineType.Storage"/> units.
        /// </summary>
        public int GetStoredItemCount(string itemId)
        {
            return MachineStorage.GetStoredItemCount(Machines, itemId);
        }

        /// <summary>
        /// Returns the combined quantity of <paramref name="itemId"/> available across
        /// <see cref="PlayerInventory"/> and all placed <see cref="MachineType.Storage"/> units.
        /// </summary>
        public int GetTotalItemCount(string itemId)
        {
            return GetPlayerItemCount(itemId) + MachineStorage.GetStoredItemCount(Machines, itemId);
        }

        /// <summary>
        /// Returns a combined snapshot dictionary of all items available across
        /// <see cref="PlayerInventory"/> and all placed <see cref="MachineType.Storage"/> units.
        /// </summary>
        public Dictionary<string, int> GetAllAvailableItems()
        {
            Dictionary<string, int> combined = MachineStorage.GetAllStoredItems(Machines);
            foreach (KeyValuePair<string, int> kvp in PlayerInventory)
            {
                if (kvp.Value <= 0)
                {
                    continue;
                }

                if (combined.TryGetValue(kvp.Key, out int existing))
                {
                    combined[kvp.Key] = existing + kvp.Value;
                }
                else
                {
                    combined[kvp.Key] = kvp.Value;
                }
            }
            return combined;
        }

        /// <summary>
        /// Checks whether Player + Storage currently hold at least all required <paramref name="ingredients"/>.
        /// </summary>
        public bool HasItems(IReadOnlyList<Ingredient> ingredients)
        {
            if (ingredients == null || ingredients.Count == 0)
            {
                return true;
            }

            Dictionary<string, int> requiredTotals = AggregateIngredients(ingredients);
            foreach (KeyValuePair<string, int> kvp in requiredTotals)
            {
                if (GetTotalItemCount(kvp.Key) < kvp.Value)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// Atomically consumes all <paramref name="ingredients"/> from <see cref="PlayerInventory"/> first
        /// and then from placed <see cref="MachineType.Storage"/> units.
        /// </summary>
        public bool TryConsumeItems(IReadOnlyList<Ingredient> ingredients)
        {
            if (ingredients == null || ingredients.Count == 0)
            {
                return true;
            }

            Dictionary<string, int> requiredTotals = AggregateIngredients(ingredients);
            foreach (KeyValuePair<string, int> kvp in requiredTotals)
            {
                if (GetTotalItemCount(kvp.Key) < kvp.Value)
                {
                    return false;
                }
            }

            foreach (KeyValuePair<string, int> kvp in requiredTotals)
            {
                string itemId = kvp.Key;
                int remaining = kvp.Value;

                if (PlayerInventory.TryGetValue(itemId, out int playerCount) && playerCount > 0)
                {
                    int takeFromPlayer = Math.Min(playerCount, remaining);
                    int leftInPlayer = playerCount - takeFromPlayer;
                    if (leftInPlayer <= 0)
                    {
                        PlayerInventory.Remove(itemId);
                    }
                    else
                    {
                        PlayerInventory[itemId] = leftInPlayer;
                    }
                    remaining -= takeFromPlayer;
                }

                if (remaining > 0)
                {
                    MachineStorage.ConsumeFromStorage(Machines, itemId, remaining);
                }
            }

            return true;
        }

        /// <summary>
        /// Adds <paramref name="amount"/> of <paramref name="itemId"/> directly into <see cref="PlayerInventory"/>.
        /// </summary>
        public void AddPlayerItem(string itemId, int amount)
        {
            if (string.IsNullOrEmpty(itemId) || amount <= 0)
            {
                return;
            }

            if (PlayerInventory.TryGetValue(itemId, out int current))
            {
                PlayerInventory[itemId] = current + amount;
            }
            else
            {
                PlayerInventory[itemId] = amount;
            }
        }

        /// <summary>
        /// Returns the number of unplaced machines of <paramref name="type"/> currently in <see cref="MachineInventory"/>.
        /// </summary>
        public int GetMachineInventoryCount(MachineType type)
        {
            return MachineInventory.TryGetValue(type, out int count) && count > 0 ? count : 0;
        }

        /// <summary>
        /// Adds <paramref name="amount"/> unplaced machines of <paramref name="type"/> to <see cref="MachineInventory"/>.
        /// </summary>
        public void AddMachineToInventory(MachineType type, int amount)
        {
            if (amount <= 0)
            {
                return;
            }

            if (MachineInventory.TryGetValue(type, out int current))
            {
                MachineInventory[type] = current + amount;
            }
            else
            {
                MachineInventory[type] = amount;
            }
        }

        /// <summary>
        /// Returns the placed <see cref="MachineInstance"/> at <paramref name="pos"/>, or null if empty.
        /// </summary>
        public MachineInstance GetMachine(GridPos pos)
        {
            return Machines.TryGetValue(pos, out MachineInstance machine) ? machine : null;
        }

        /// <summary>
        /// Returns the compounded global speed multiplier granted by all unlocked milestones.
        /// </summary>
        public float GetGlobalSpeedMultiplier()
        {
            return RecipeCatalog.GetCompoundedSpeedMultiplier(CurrentMilestoneTier);
        }

        /// <summary>
        /// Returns the compounded global yield multiplier granted by all unlocked milestones.
        /// </summary>
        public float GetGlobalYieldMultiplier()
        {
            return RecipeCatalog.GetCompoundedYieldMultiplier(CurrentMilestoneTier);
        }

        /// <summary>
        /// Returns the total number of Speed and Efficiency upgrade levels purchased across all currently placed machines.
        /// </summary>
        public int GetTotalMachineUpgradeLevels()
        {
            return ComputeTotalMachineUpgradeLevels();
        }

        private void GrantStarterKit()
        {
            AddMachineToInventory(MachineType.ConveyorNormal, 6);
            AddMachineToInventory(MachineType.Sawblade, 1);
            AddMachineToInventory(MachineType.Drill, 1);
            AddMachineToInventory(MachineType.Sawmill, 1);
            AddMachineToInventory(MachineType.Storage, 1);
        }

        private void TickSingleStep(float stepDt)
        {
            ElapsedTime += stepDt;

            float globalSpeed = GetGlobalSpeedMultiplier();
            float globalYield = GetGlobalYieldMultiplier();

            Grid.TickResources(stepDt);

            MachineHarvesters.TickHarvesters(
                Grid,
                Machines,
                stepDt,
                globalSpeed,
                globalYield,
                HandleItemHarvested,
                HandleDeliveredToStorage);

            MachineProcessors.TickProcessors(
                Machines,
                stepDt,
                globalSpeed,
                globalYield,
                HandleItemProcessed,
                HandleDeliveredToStorage);

            ConveyorNetwork.TickConveyors(
                Machines,
                stepDt,
                globalSpeed,
                HandleDeliveredToStorage);

            MachineStorage.TickStorage(
                Machines,
                stepDt,
                globalSpeed,
                HandleDeliveredToStorage);

            Metrics.Tick(stepDt, CurrentMilestoneTier, ComputeTotalMachineUpgradeLevels());
        }

        private void HandleItemHarvested(GridPos resourcePos, string itemId, int amount)
        {
            Metrics.RecordHarvest(itemId, amount);
            OnItemHarvested?.Invoke(resourcePos, itemId, amount);
        }

        private void HandleItemProcessed(MachineInstance processor, string itemId, int amount)
        {
            Metrics.RecordProcessed(itemId, amount);
            GridPos pos = processor != null ? processor.Position : Grid.Center;
            OnItemProcessed?.Invoke(pos, itemId, amount);
        }

        private void HandleDeliveredToStorage(MachineInstance storage, string itemId, int amount)
        {
            Metrics.RecordStored(itemId, amount);
            OnItemDeliveredToStorage?.Invoke(storage, itemId, amount);
        }

        private void DecrementMachineInventory(MachineType type, int amount)
        {
            if (!MachineInventory.TryGetValue(type, out int current))
            {
                return;
            }

            int remaining = current - amount;
            if (remaining <= 0)
            {
                MachineInventory.Remove(type);
            }
            else
            {
                MachineInventory[type] = remaining;
            }
        }

        private void SalvageMachineItemsToPlayer(MachineInstance machine)
        {
            if (machine == null)
            {
                return;
            }

            foreach (KeyValuePair<string, int> kvp in machine.InputBuffer)
            {
                if (kvp.Value > 0)
                {
                    AddPlayerItem(kvp.Key, kvp.Value);
                }
            }

            foreach (KeyValuePair<string, int> kvp in machine.OutputBuffer)
            {
                if (kvp.Value > 0)
                {
                    AddPlayerItem(kvp.Key, kvp.Value);
                }
            }

            for (int i = 0; i < machine.BeltItems.Count; i++)
            {
                ConveyorItem beltItem = machine.BeltItems[i];
                if (beltItem != null && !string.IsNullOrEmpty(beltItem.ItemId) && beltItem.StackCount > 0)
                {
                    AddPlayerItem(beltItem.ItemId, beltItem.StackCount);
                }
            }
        }

        private int ComputeTotalMachineUpgradeLevels()
        {
            int total = 0;
            foreach (KeyValuePair<GridPos, MachineInstance> kvp in Machines)
            {
                MachineInstance machine = kvp.Value;
                if (machine == null)
                {
                    continue;
                }

                if (machine.SpeedLevel > 1)
                {
                    total += machine.SpeedLevel - 1;
                }
                if (machine.EfficiencyLevel > 1)
                {
                    total += machine.EfficiencyLevel - 1;
                }
            }
            return total;
        }

        private static List<Ingredient> ScaleIngredients(List<Ingredient> baseIngredients, int count)
        {
            var scaled = new List<Ingredient>(baseIngredients.Count);
            for (int i = 0; i < baseIngredients.Count; i++)
            {
                Ingredient ing = baseIngredients[i];
                scaled.Add(new Ingredient(ing.ItemId, ing.Amount * count));
            }
            return scaled;
        }

        private static Dictionary<string, int> AggregateIngredients(IReadOnlyList<Ingredient> ingredients)
        {
            var totals = new Dictionary<string, int>(ingredients.Count, StringComparer.Ordinal);
            for (int i = 0; i < ingredients.Count; i++)
            {
                Ingredient ing = ingredients[i];
                if (ing == null || ing.Amount <= 0)
                {
                    continue;
                }

                if (totals.TryGetValue(ing.ItemId, out int existing))
                {
                    totals[ing.ItemId] = existing + ing.Amount;
                }
                else
                {
                    totals[ing.ItemId] = ing.Amount;
                }
            }
            return totals;
        }
    }
}
