# Pixel Factory Unity — Shared Architecture & Interface Contract

Project root: `/home/antigravity/PixelFactoryUnity`
Namespace root: `PixelFactory`
- Pure C# simulation (NO `UnityEngine` imports): `PixelFactory.Core.Data`, `PixelFactory.Core.Grid`, `PixelFactory.Core.Simulation`, `PixelFactory.Core.Persistence`
- Unity presentation & runtime (`UnityEngine` allowed): `PixelFactory.Unity`

Target C# version: C# 9.0 (compatible with Unity 2021.3 / 2022.3 LTS / Unity 6 and .NET 8 `dotnet test`).
Do NOT use `record`, `init`, `required`, or `file`-scoped types unless safe; stick to standard classes/structs/enums for maximum Unity 2022.3 LTS compatibility (Unity 2022.3 uses C# 9 with .NET Standard 2.1, no `IsExternalInit` by default, so avoid `init` and `record`).

---

## 1. Exact Enumerations & IDs (`PixelFactory.Core.Data`)

### `ResourceCategory`
```csharp
public enum ResourceCategory { Wood, Gem, Ore }
```

### `ResourceType` (21 total, soft -> hard per category, exact spelling)
```csharp
public enum ResourceType
{
    // Trees (Wood) - soft to hard (tier 1..7)
    Aspen = 0,
    Cherry = 1,
    Oak = 2,
    Maple = 3,
    Hickory = 4,
    Purpleheart = 5,
    Ebony = 6,

    // Gems - soft to hard (tier 1..7)
    Amethyst = 10,
    Garnet = 11,
    Aquamarine = 12,
    Topaz = 13,
    Chrysoberyl = 14,
    Ruby = 15,
    Diamond = 16,

    // Ores - soft to hard (tier 1..7)
    Galena = 20,
    Gold = 21,
    Chalcopyrite = 22,
    Hematite = 23,
    Ilmenite = 24,
    Wolframite = 25,
    Chromite = 26
}
```

### `ItemStage`
```csharp
public enum ItemStage { Raw, Processed }
```

### `ItemId` (string constants or struct `ItemKey` with `string Id` - use `string` IDs in canonical snake_case!)
Canonical Item IDs:
- Raw Wood: `raw_aspen`, `raw_cherry`, `raw_oak`, `raw_maple`, `raw_hickory`, `raw_purpleheart`, `raw_ebony`
- Processed Wood (Planks): `plank_aspen`, `plank_cherry`, `plank_oak`, `plank_maple`, `plank_hickory`, `plank_purpleheart`, `plank_ebony`
- Raw Gems: `raw_amethyst`, `raw_garnet`, `raw_aquamarine`, `raw_topaz`, `raw_chrysoberyl`, `raw_ruby`, `raw_diamond`
- Processed Gems (Cut & Polished): `polished_amethyst`, `polished_garnet`, `polished_aquamarine`, `polished_topaz`, `polished_chrysoberyl`, `polished_ruby`, `polished_diamond`
- Raw Ores: `raw_galena`, `raw_gold`, `raw_chalcopyrite`, `raw_hematite`, `raw_ilmenite`, `raw_wolframite`, `raw_chromite`
- Processed Ores (Refined Ingots): `refined_galena`, `refined_gold`, `refined_chalcopyrite`, `refined_hematite`, `refined_ilmenite`, `refined_wolframite`, `refined_chromite`

Helper methods on `ItemCatalog`:
- `GetRawItemId(ResourceType resource)` -> `"raw_" + resource.ToString().ToLowerInvariant()`
- `GetProcessedItemId(ResourceType resource)` -> `"plank_..."` / `"polished_..."` / `"refined_..."`

### `MachineType` (13 placeable tile types)
```csharp
public enum MachineCategory { Conveyor, Processor, Harvester, Storage }

public enum MachineType
{
    // Conveyors (6)
    ConveyorNormal = 0,
    ConveyorSplitter = 1,
    ConveyorCombiner = 2,
    ConveyorCurveLeft = 3,
    ConveyorCurveRight = 4,
    ConveyorBridge = 5,

    // Processors (3)
    Sawmill = 10,
    Polisher = 11,
    Refiner = 12,

    // Harvesters (3)
    Drill = 20,
    Sawblade = 21,
    RoboticArm = 22,

    // Storage (1)
    Storage = 30
}
```

### `Direction` (`PixelFactory.Core.Grid`)
```csharp
public enum Direction
{
    North = 0, // (0, +1)
    East = 1,  // (+1, 0)
    South = 2, // (0, -1)
    West = 3   // (-1, 0)
}
```
Static `DirectionExtensions`:
- `RotateCW(this Direction d)` -> `(Direction)(((int)d + 1) & 3)`
- `RotateCCW(this Direction d)` -> `(Direction)(((int)d + 3) & 3)`
- `Opposite(this Direction d)` -> `(Direction)(((int)d + 2) & 3)`
- `ToDelta(this Direction d)` -> `GridPos`: North=(0,1), East=(1,0), South=(0,-1), West=(-1,0)
- `ToUnityZRotation(this Direction d)` -> float degrees CCW for sprites facing North by default: North=0f, East=-90f, South=180f, West=90f
- `RelativeToWorld(this Direction facing, RelativeSide side)` -> world `Direction` where `RelativeSide { Front, Right, Back, Left }` maps Front->facing, Right->facing.RotateCW(), Back->facing.Opposite(), Left->facing.RotateCCW().

---

## 2. Shared Data Models

### `PixelFactory.Core.Data`
- `ResourceDefinition`:
  - `ResourceType Type`, `string DisplayName`, `ResourceCategory Category`, `int HardnessTier` (1..7)
  - `float MaxHp` (strictly increasing with HardnessTier, e.g. Tier 1..7: Wood 10, 22, 45, 90, 175, 340, 650; Ore 15, 32, 65, 130, 250, 480, 920; Gem 20, 42, 85, 170, 330, 640, 1250)
  - `float RegenDurationSeconds` (strictly increasing with HardnessTier, e.g. 4s, 8s, 14s, 22s, 34s, 50s, 72s, with slight category offsets so harder materials take longer!)
  - `int BaseYield` (1..2)
  - `string RawItemId`, `string ProcessedItemId`
  - `string PrimaryHexColor`, `string SecondaryHexColor`
  - `string FullSpriteName`, `string DepletedSpriteName`
- `ItemDefinition`:
  - `string Id`, `string DisplayName`, `ResourceCategory Category`, `ResourceType SourceResource`, `ItemStage Stage`, `int HardnessTier`, `int BaseValue`, `string SpriteName`
- `Ingredient`:
  - `string ItemId`, `int Amount`
- `ProcessingRecipe`:
  - `string Id`, `MachineType ProcessorType`, `string InputItemId`, `int InputAmount`, `string OutputItemId`, `int OutputAmount`, `float BaseDurationSeconds`, `int HardnessTier`
- `MachineCraftingRecipe`:
  - `MachineType MachineType`, `List<Ingredient> Ingredients`, `int OutputCount`
- `MachineDefinition`:
  - `MachineType Type`, `string DisplayName`, `string Description`, `MachineCategory Category`
  - `RelativeSide[] InputSides`, `RelativeSide[] OutputSides`
  - `float BaseSpeed` (items/sec or actions/sec)
  - `float BaseEfficiency` (1.0f; upgrades increase yield multiplier / bonus output chance or capacity)
  - `int BaseBufferCapacity`
  - `int MaxUpgradeLevel` (e.g. 10)
  - `int MinBridgeLength` (2 for Bridge, 0 otherwise), `int MaxBridgeLength` (8 for Bridge, 0 otherwise)
  - `string SpriteName`
- `ProgressionMilestone`:
  - `int Tier`, `string Name`, `string Description`, `List<Ingredient> Requirements`, `float GlobalSpeedMultiplierBonus`, `float GlobalYieldMultiplierBonus`
- Static catalogs:
  - `ResourceCatalog`: `All`, `Get(ResourceType)`, `GetByCategory(ResourceCategory)`, `GetAllOrdered()`
  - `ItemCatalog`: `All`, `Get(string id)`, `GetRawItemId(ResourceType)`, `GetProcessedItemId(ResourceType)`
  - `MachineCatalog`: `All`, `Get(MachineType)`, `GetByCategory(MachineCategory)`
  - `RecipeCatalog`: `ProcessingRecipes`, `GetProcessingRecipe(MachineType processor, string inputItemId)`, `GetMachineRecipe(MachineType type)`, `GetUpgradeCost(MachineType type, UpgradeStat stat, int nextLevel)`, `Milestones`
- `public enum UpgradeStat { Speed, Efficiency }`

### `PixelFactory.Core.Grid`
- `public struct GridPos : IEquatable<GridPos>` (`int X`, `int Y`, operators `+`, `-`, `*`, `ManhattanDistance`, `ToString`)
- `public enum TerrainType { Grass, Meadow, Stone, CrystalSoil, DeepSlate }`
- `public class ResourceNode`:
  - `GridPos Position`, `ResourceType ResourceType`
  - `float CurrentHp`, `float MaxHp`, `bool IsDepleted`
  - `float RegenTimer`, `float RegenDuration`
  - `float RegenProgress` (0..1 while depleted, 1 when full)
  - `bool ApplyDamage(float damage, out int harvestedCount)` (returns true if node became depleted; yields raw items on depletion or per harvest hit)
  - `void TickRegen(float deltaTime)` (when depleted, counts up `RegenTimer` until `RegenDuration`, then restores `IsDepleted = false`, `CurrentHp = MaxHp` at the exact same `Position`)
- `public class TileGrid`:
  - `int Width`, `int Height`
  - `TerrainType GetTerrain(GridPos pos)`, `void SetTerrain(GridPos pos, TerrainType terrain)`
  - `bool InBounds(GridPos pos)`
  - `ResourceNode GetResource(GridPos pos)`, `void SetResource(GridPos pos, ResourceNode node)`, `IReadOnlyDictionary<GridPos, ResourceNode> Resources`
  - `void TickResources(float deltaTime)`
- `public static class WorldGenerator`:
  - `TileGrid Generate(int width, int height, int seed)`
  - Guarantees starter clearing near center `(width/2, height/2)` with accessible Tier 1 resources (Aspen, Amethyst, Galena) nearby, and concentric progression rings for Tiers 2..7 so ALL 21 resource types are present on the map!

### `PixelFactory.Core.Simulation`
- `public class ConveyorItem`:
  - `string ItemId`
  - `float Progress` (0.0f to 1.0f along the belt or bridge)
  - `Direction EntryDirection` (which world side it entered from)
  - `Direction TargetExitDirection` (which world side it aims to exit toward)
- `public class MachineInstance`:
  - `int InstanceId`
  - `MachineType Type`
  - `GridPos Position`
  - `Direction Facing`
  - `int SpeedLevel` (starts at 1)
  - `int EfficiencyLevel` (starts at 1)
  - `int BridgeLength` (default 2 for `ConveyorBridge`, range 2..8; 0 for others)
  - `List<ConveyorItem> BeltItems` (items currently riding this conveyor/bridge)
  - `Dictionary<string, int> InputBuffer`
  - `Dictionary<string, int> OutputBuffer`
  - `float ActionProgress` (0..1 for processors & harvesters)
  - `string ActiveRecipeId`
  - `int SplitterNextOutputIndex` (round-robin index for Splitter)
  - `int CombinerNextInputIndex` (round-robin index for Combiner)
  - `float EffectiveSpeed(float globalSpeedMult)`
  - `float EffectiveEfficiency(float globalYieldMult)`
  - `int EffectiveBufferCapacity()`
  - `GridPos GetBridgeExitPosition()` -> `Position + Facing.ToDelta() * BridgeLength`
  - `bool AcceptsInputFrom(Direction worldIncomingDirection)` (world direction of the neighbor pushing into this machine, or side of this machine facing the sender — be explicit and well-documented: `AcceptsInputOnSide(Direction sideOfThisMachine)`)
  - `Direction[] GetOutputSides()` (world directions of this machine's output ports)
  - `Direction[] GetInputSides()` (world directions of this machine's input ports)
- `public class ConveyorNetwork`:
  - Handles ticking all conveyor types (`ConveyorNormal`, `ConveyorSplitter`, `ConveyorCombiner`, `ConveyorCurveLeft`, `ConveyorCurveRight`, `ConveyorBridge`) and routing items into downstream conveyors, processors, or storage!
  - Bridge rule: A `ConveyorBridge` sits at `Position`, accepts items on its `Back` port (`Facing.Opposite()`), moves them smoothly across `Progress` 0..1 (scaled by `BridgeLength`), and delivers them to the tile at `Position + Facing.ToDelta() * BridgeLength` (stepping OVER all intermediate tiles `1 .. BridgeLength - 1`, which may freely contain other conveyors, machines, or resources!).
- `public static class MachineProcessors`:
  - Ticks `Sawmill`, `Polisher`, `Refiner`: pulls matching raw item from `InputBuffer`, advances `ActionProgress` by `EffectiveSpeed`, produces processed item into `OutputBuffer` scaled by `EffectiveEfficiency` (guaranteed integer floor + fractional bonus chance or deterministic accumulator so tests are clean and deterministic!). Also pushes `OutputBuffer` items onto adjacent conveyor/machine at `Facing` output port!
- `public static class MachineHarvesters`:
  - Ticks `Drill`, `Sawblade`, `RoboticArm`:
    - Harvester targets the resource node at `Position + Facing.ToDelta()` (in front of it) OR on its own tile `Position` (if placed adjacent to or on a resource; wait: allowing harvesters to harvest the tile directly in front `Position + Facing.ToDelta()` OR if `RoboticArm` is behind a storage/machine it can also pull an item from `Back` and push to `Front`!). Wait: if a harvester harvests `Position + Facing.ToDelta()` and outputs out its `Back` (`Facing.Opposite()`) OR harvests `Back` and outputs `Front`? Let's make it super consistent and intuitive:
      - ALL machines output toward `Facing` (`Front`), and take input from `Back` (`Facing.Opposite()`).
      - For Harvesters (`Drill`, `Sawblade`, `RoboticArm`):
        - They harvest a resource node located at their `Back` (`Position + Facing.Opposite().ToDelta()`) OR underneath themselves (`Position`), and eject harvested items out their `Front` (`Facing`) directly onto a connected conveyor/processor/storage (or buffer if unconnected)!
        - Wait — what if a player rotates a Drill to face a resource node? Let's be super smart: if there is a resource node on `Position`, harvest it and output to `Facing`. Else if there is a resource node at `Position + Facing.Opposite().ToDelta()` (behind), harvest it and output to `Facing`. Else if there is a resource node at `Position + Facing.ToDelta()` (in front), harvest it and output to `Facing.Opposite()` (or any adjacent connected conveyor)! That way BOTH mental models work seamlessly, while `GetOutputSides()` defaults to `Front` (`Facing`)!
        - Specialization bonuses:
          - `Sawblade`: 2.5x harvest power vs `Wood` (Trees), 0.75x vs others
          - `Drill`: 2.5x harvest power vs `Ore` & `Gem`, 0.75x vs `Wood`
          - `RoboticArm`: 2.0x harvest power vs `Gem` & `Wood` & `Ore` (precision harvester) AND if no resource node is targeted, acts as a smart extractor pulling from a machine/storage at `Back` and pushing to `Front`!
- `public static class MachineStorage`:
  - Accepts items from `InputSides` (Left, Back, Right), stores them up to `EffectiveBufferCapacity()`, syncs/exposes them to the player's usable inventory, and outputs items from `Front` (`Facing`) onto a connected conveyor/machine if one is attached and can accept items!
- `public class FactoryMetrics`:
  - Tracks total items harvested, processed, delivered to storage, rolling 10-second items-per-second throughput, exponential score, unlocked milestone tier, global speed & yield multipliers.
- `public class FactorySimulation`:
  - Owns `TileGrid Grid`, `Dictionary<GridPos, MachineInstance> Machines`, `Dictionary<string, int> PlayerInventory`, `Dictionary<MachineType, int> MachineInventory`, `FactoryMetrics Metrics`, `int CurrentMilestoneTier`, `int Seed`.
  - Public API:
    - `FactorySimulation(int width = 48, int height = 48, int seed = 1337)`
    - `void Tick(float deltaTime)`
    - `bool ManualHarvest(GridPos pos, out string harvestedItemId, out int amount)`
    - `bool ManualProcess(string rawItemId, int count = 1)` (slow manual hand-crafting starter helper)
    - `bool CanPlaceMachine(MachineType type, GridPos pos, Direction facing, int bridgeLength = 2)`
    - `bool PlaceMachine(MachineType type, GridPos pos, Direction facing, int bridgeLength = 2, bool consumeFromInventory = true)`
    - `bool RemoveMachine(GridPos pos, bool refundToInventory = true)`
    - `bool RotateMachine(GridPos pos, bool clockwise = true)`
    - `bool SetBridgeLength(GridPos pos, int newLength)`
    - `bool CanUpgradeMachine(GridPos pos, UpgradeStat stat)`
    - `bool UpgradeMachine(GridPos pos, UpgradeStat stat)`
    - `bool CraftMachine(MachineType type, int count = 1)`
    - `bool ClaimNextMilestone()`
    - `int GetTotalItemCount(string itemId)` (PlayerInventory + all Storage machines)
    - `bool TryConsumeItems(IReadOnlyList<Ingredient> ingredients)` (consumes from PlayerInventory first, then Storage machines)
    - `void AddPlayerItem(string itemId, int amount)`
    - `MachineInstance GetMachine(GridPos pos)`
    - Events: `event Action<GridPos, string, int> OnItemHarvested`, `event Action<GridPos, string, int> OnItemProcessed`, `event Action<MachineInstance> OnMachinePlaced`, `event Action<MachineInstance, UpgradeStat> OnMachineUpgraded`, `event Action<ProgressionMilestone> OnMilestoneUnlocked`

### `PixelFactory.Core.Persistence`
- `SaveSystem`:
  - `string Serialize(FactorySimulation sim)` (using `System.Text.Json` or custom clean JSON serializer — wait: Unity 2022.3 LTS does NOT include `System.Text.Json` by default! Use a clean zero-dependency manual JSON writer/reader OR `SaveData` DTOs with simple pure C# JSON serializer so it compiles identically in both Unity 2022.3 AND .NET 8 with ZERO external packages!)
  - `FactorySimulation Deserialize(string json)`

---

## 3. Sprite Naming Convention (`Assets/Resources/Sprites/`)

All sprites are 16x16 crisp pixel art PNGs (or 32x32 for high detail — let's use **16x16** base tile sprites with `spritePixelsPerUnit: 16`, `filterMode: 0` Point, `textureCompression: 0` Uncompressed).
Folder structure under `Assets/Resources/Sprites/`:
- `Terrain/terrain_grass.png`, `terrain_meadow.png`, `terrain_stone.png`, `terrain_crystal_soil.png`, `terrain_deep_slate.png`
- `Resources/res_<resource_lowercase>.png` (21 full resource sprites, e.g. `res_aspen.png`, `res_diamond.png`, `res_chromite.png`)
- `Resources/res_<resource_lowercase>_depleted.png` (21 depleted/regenerating sprites)
- `Items/raw_<resource_lowercase>.png` (21 raw item icons)
- `Items/plank_<wood_lowercase>.png` (7 plank icons)
- `Items/polished_<gem_lowercase>.png` (7 cut & polished gem icons)
- `Items/refined_<ore_lowercase>.png` (7 refined ore ingot icons)
- `Machines/machine_conveyor_normal.png` (+ `_f1.png` animation frame)
- `Machines/machine_conveyor_splitter.png` (+ `_f1.png`)
- `Machines/machine_conveyor_combiner.png` (+ `_f1.png`)
- `Machines/machine_conveyor_curve_left.png` (+ `_f1.png`)
- `Machines/machine_conveyor_curve_right.png` (+ `_f1.png`)
- `Machines/machine_conveyor_bridge_entry.png`, `machine_conveyor_bridge_span.png`, `machine_conveyor_bridge_exit.png`
- `Machines/machine_sawmill.png` (+ `_active.png`)
- `Machines/machine_polisher.png` (+ `_active.png`)
- `Machines/machine_refiner.png` (+ `_active.png`)
- `Machines/machine_drill.png` (+ `_active.png`)
- `Machines/machine_sawblade.png` (+ `_active.png`)
- `Machines/machine_robotic_arm.png` (+ `_active.png`)
- `Machines/machine_storage.png`
- `UI/ui_arrow_out.png`, `ui_arrow_in.png`, `ui_selection.png`, `ui_bar_bg.png`, `ui_bar_fill.png`, `ui_star_badge.png`

Every `.png` MUST have a companion `.png.meta` file formatted for Unity Sprite import (`textureType: 8`, `spriteMode: 1`, `spritePixelsPerUnit: 16`, `filterMode: 0`, `textureCompression: 0`, unique 32-hex-char deterministic GUID).

---

## 4. File Ownership Matrix (Strict Disjoint Ownership)
- `unity-scaffolder`: `ProjectSettings/**`, `Packages/manifest.json`, `Assets/Scenes/MainGame.unity`, `Assets/Scripts/Core/PixelFactory.Core.asmdef`, `Assets/Scripts/Unity/PixelFactory.Unity.asmdef`
- `data-architect`: `Assets/Scripts/Core/Data/**`
- `grid-world-engineer`: `Assets/Scripts/Core/Grid/**`
- `pixel-art-resources`: `Tools/generate_resource_sprites.py`, `Assets/Resources/Sprites/Terrain/**`, `Assets/Resources/Sprites/Resources/**`, `Assets/Resources/Sprites/Items/**`
- `pixel-art-machines`: `Tools/generate_machine_sprites.py`, `Assets/Resources/Sprites/Machines/**`, `Assets/Resources/Sprites/UI/**`
- `audio-vfx-engineer`: `Assets/Scripts/Unity/ProceduralAudio.cs`, `Assets/Scripts/Unity/FloatingTextEffect.cs`
- `conveyor-logistics-engineer`: `Assets/Scripts/Core/Simulation/ConveyorItem.cs`, `Assets/Scripts/Core/Simulation/MachineInstance.cs`, `Assets/Scripts/Core/Simulation/ConveyorNetwork.cs`
- `machine-automation-engineer`: `Assets/Scripts/Core/Simulation/MachineProcessors.cs`, `Assets/Scripts/Core/Simulation/MachineHarvesters.cs`, `Assets/Scripts/Core/Simulation/MachineStorage.cs`, `Assets/Scripts/Core/Simulation/FactorySimulation.cs`
- `persistence-engineer`: `Assets/Scripts/Core/Persistence/SaveSystem.cs`, `Assets/Scripts/Core/Simulation/FactoryMetrics.cs`
- `unity-presentation-engineer`: `Assets/Scripts/Unity/SpriteLibrary.cs`, `Assets/Scripts/Unity/CameraController.cs`, `Assets/Scripts/Unity/GridRenderer.cs`, `Assets/Scripts/Unity/InputController.cs`, `Assets/Scripts/Unity/GameBootstrap.cs`
- `unity-ui-engineer`: `Assets/Scripts/Unity/UIManager.cs`, `Assets/Scripts/Unity/MachineInspectorUI.cs`, `Assets/Scripts/Unity/CraftingPanelUI.cs`
- `qa-test-engineer`: `Tests/**`
- `art-atlas-verifier`: `Tools/verify_assets.py` and contact preview generation
