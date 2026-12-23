# Pixel Factory Unity

A tile-based 2D pixel-art factory automation game built for **Unity 2022.3 LTS+** (Built-in 2D Render Pipeline) where you harvest regenerating trees, gems, and ores, process them into planks, cut & polished gems, and refined ingots, and build rotatable, upgradable conveyor networks with variable-length bridges to automate and exponentially scale production.

## Quick Start (Unity Editor)

1. Open **Unity Hub** -> **Add project from disk** -> select the `PixelFactoryUnity/` folder.
2. Open with **Unity 2022.3 LTS** (configured for `2022.3.40f1`, compatible with 2022.3+ / Unity 6).
3. Open `Assets/Scenes/MainGame.unity` and press **Play**.
   - `GameBootstrap` initializes the seeded 48x48 world, camera, pixel-art renderer, procedural chiptune audio, and full Canvas HUD automatically.

## Controls

| Input | Action |
|---|---|
| `WASD` / Arrow Keys / Middle-Mouse Drag | Pan camera |
| Scroll Wheel | Zoom in / out |
| `Home` / `Space` | Recenter camera on spawn |
| Left Click | Harvest resource / Place machine / Inspect placed tile |
| Right Click | Cancel placement mode or quick-rotate hovered tile |
| `R` / `Shift+R` | Rotate placement preview or selected machine (CW / CCW) |
| `[` / `]` or `Q` / `E` | Adjust Conveyor Bridge span length (`2`–`8` tiles) |
| `U` / `Shift+U` | Quick-upgrade selected machine Speed / Output Efficiency |
| `X` / `Delete` | Demolish selected/hovered machine (refunds to inventory) |
| `C` | Toggle Crafting, Hand-Processing & Milestones panel |
| `1`–`9`, `0` | Quick-select hotbar tools & machines |
| `F5` / `F9` | Quick Save / Quick Load (`SaveSystem` JSON) |

## Resources (21 Tiers — Soft to Hard)

Harder resources have higher HP and take longer to regenerate in the exact same tile:

- **Trees (Wood -> Sawmill -> Planks):** Aspen, Cherry, Oak, Maple, Hickory, Purpleheart, Ebony
- **Gems (Raw Gem -> Polisher -> Cut & Polished Gem):** Amethyst, Garnet, Aquamarine, Topaz, Chrysoberyl, Ruby, Diamond
- **Ores (Raw Ore -> Refiner -> Refined Ingot):** Galena, Gold, Chalcopyrite, Hematite, Ilmenite, Wolframite, Chromite

## Placeable Machines (All Rotatable, Conveyor-Connectable & Upgradable)

- **Conveyors:** Normal Belt, Splitter, Combiner, Curve Left, Curve Right, Bridge (configurable span 2–8 tiles passing over intermediate tiles)
- **Processors:** Sawmill, Polisher, Refiner
- **Harvesters:** Drill, Sawblade, Robotic Arm (harvester + smart item transfer)
- **Storage:** Upgradable Storage Vault (conveyor input/output + synced global crafting inventory)

Every placeable tile can be upgraded across Levels 1–10 in both **Speed** and **Output Efficiency** (yield multiplier, buffer capacity, and conveyor stack density), paired with 7 compounding **Exponential Progression Milestones**.

## Automated Verification (CLI)

Run the pure-C# simulation test suite and Unity script compilation check from `PixelFactoryUnity/`:

```bash
dotnet run --project Tests/PixelFactory.Tests/PixelFactory.Tests.csproj
dotnet build Tests/UnityCompileCheck/UnityCompileCheck.csproj --no-incremental
python3 Tools/verify_assets.py
```
