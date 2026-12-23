#!/usr/bin/env python3
"""
PixelFactoryUnity — Asset & Scene Integrity Verifier + 4x Pixel Art Showcase Generator.

Verifies:
  1. Every sprite referenced in ARCHITECTURE.md and Assets/Scripts/Core/Data/*Catalog.cs
     exists under Assets/Resources/Sprites/ as a valid, non-blank 16x16 RGBA PNG.
  2. Every PNG has a companion .png.meta file with valid Unity Sprite import settings
     (textureType: 8, spriteMode: 1, filterMode: 0, spritePixelsToUnits/spritePixelsPerUnit: 16,
     textureCompression: 0), and all GUIDs across Assets/ are valid 32-hex and globally unique.
  3. MainGame.unity references valid GUIDs including GameBootstrap.cs.meta
     (e2a3b4c5d6e74f8a9b0c1d2e3f4a5b6c), and ProjectSettings/EditorBuildSettings.asset
     references MainGame.unity.meta. Also validates Packages/manifest.json & asmdef configs.
  4. Renders a crisp 4x nearest-neighbor labeled visual showcase contact sheet of all sprites.
"""

from __future__ import annotations

import json
import os
import re
import sys
from collections import defaultdict
from dataclasses import dataclass, field
from pathlib import Path
from typing import Dict, List, Optional, Set, Tuple

from PIL import Image, ImageDraw, ImageFont

PROJECT_ROOT = Path("/home/antigravity/PixelFactoryUnity")
ASSETS_DIR = PROJECT_ROOT / "Assets"
SPRITES_DIR = ASSETS_DIR / "Resources" / "Sprites"
DATA_DIR = ASSETS_DIR / "Scripts" / "Core" / "Data"
SCENES_DIR = ASSETS_DIR / "Scenes"
PROJECT_SETTINGS_DIR = PROJECT_ROOT / "ProjectSettings"
PACKAGES_DIR = PROJECT_ROOT / "Packages"
ARCH_MD = PROJECT_ROOT / "ARCHITECTURE.md"

DEFAULT_SHOWCASE_PATH = Path(
    "/home/antigravity/.gemini/jetski/brain/v1/default/"
    "jetski_remote_agents_3p_devbox/8d335a10-80c8-4635-8615-70a18711485a/"
    "pixel_art_showcase.png"
)

EXPECTED_GAMEBOOTSTRAP_GUID = "e2a3b4c5d6e74f8a9b0c1d2e3f4a5b6c"

# Known Unity built-in and official package GUIDs used in scenes
KNOWN_UNITY_PACKAGE_GUIDS = {
    "0000000000000000e000000000000000": ("Unity Built-in Extra", None),
    "76c392e42b5098c458856cdf6ecaaaa1": ("EventSystem (com.unity.ugui)", "com.unity.ugui"),
    "4f231c4fb786f3946a6b90b886c48677": ("StandaloneInputModule (com.unity.ugui)", "com.unity.ugui"),
}

WOOD_TIERS = ["aspen", "cherry", "oak", "maple", "hickory", "purpleheart", "ebony"]
GEM_TIERS = ["amethyst", "garnet", "aquamarine", "topaz", "chrysoberyl", "ruby", "diamond"]
ORE_TIERS = ["galena", "gold", "chalcopyrite", "hematite", "ilmenite", "wolframite", "chromite"]
TERRAIN_NAMES = ["grass", "meadow", "stone", "crystal_soil", "deep_slate"]
UI_NAMES = [
    "ui_arrow_out",
    "ui_arrow_in",
    "ui_selection",
    "ui_bar_bg",
    "ui_bar_fill",
    "ui_star_badge",
]


@dataclass
class AuditReport:
    errors: List[str] = field(default_factory=list)
    warnings: List[str] = field(default_factory=list)
    notes: List[str] = field(default_factory=list)
    stats: Dict[str, int] = field(default_factory=dict)


def extract_expected_sprites_from_arch() -> Dict[str, str]:
    """Build canonical expected sprite map (relative path under Sprites/ -> source label) from ARCHITECTURE.md."""
    text = ARCH_MD.read_text(encoding="utf-8")
    expected: Dict[str, str] = {}

    # Terrain
    for t in TERRAIN_NAMES:
        fname = f"terrain_{t}.png"
        assert fname in text, f"Expected {fname} mentioned in ARCHITECTURE.md"
        expected[f"Terrain/{fname}"] = "ARCHITECTURE.md (Terrain)"

    # Resources & Items
    for res in WOOD_TIERS:
        expected[f"Resources/res_{res}.png"] = "ARCHITECTURE.md (Wood Full)"
        expected[f"Resources/res_{res}_depleted.png"] = "ARCHITECTURE.md (Wood Depleted)"
        expected[f"Items/raw_{res}.png"] = "ARCHITECTURE.md (Wood Raw)"
        expected[f"Items/plank_{res}.png"] = "ARCHITECTURE.md (Wood Plank)"
    for res in GEM_TIERS:
        expected[f"Resources/res_{res}.png"] = "ARCHITECTURE.md (Gem Full)"
        expected[f"Resources/res_{res}_depleted.png"] = "ARCHITECTURE.md (Gem Depleted)"
        expected[f"Items/raw_{res}.png"] = "ARCHITECTURE.md (Gem Raw)"
        expected[f"Items/polished_{res}.png"] = "ARCHITECTURE.md (Gem Polished)"
    for res in ORE_TIERS:
        expected[f"Resources/res_{res}.png"] = "ARCHITECTURE.md (Ore Full)"
        expected[f"Resources/res_{res}_depleted.png"] = "ARCHITECTURE.md (Ore Depleted)"
        expected[f"Items/raw_{res}.png"] = "ARCHITECTURE.md (Ore Raw)"
        expected[f"Items/refined_{res}.png"] = "ARCHITECTURE.md (Ore Refined)"

    # Machines (base + animation/active variants explicitly listed in ARCHITECTURE.md section 3)
    machine_files = [
        "machine_conveyor_normal.png",
        "machine_conveyor_normal_f1.png",
        "machine_conveyor_splitter.png",
        "machine_conveyor_splitter_f1.png",
        "machine_conveyor_combiner.png",
        "machine_conveyor_combiner_f1.png",
        "machine_conveyor_curve_left.png",
        "machine_conveyor_curve_left_f1.png",
        "machine_conveyor_curve_right.png",
        "machine_conveyor_curve_right_f1.png",
        "machine_conveyor_bridge_entry.png",
        "machine_conveyor_bridge_span.png",
        "machine_conveyor_bridge_exit.png",
        "machine_sawmill.png",
        "machine_sawmill_active.png",
        "machine_polisher.png",
        "machine_polisher_active.png",
        "machine_refiner.png",
        "machine_refiner_active.png",
        "machine_drill.png",
        "machine_drill_active.png",
        "machine_sawblade.png",
        "machine_sawblade_active.png",
        "machine_robotic_arm.png",
        "machine_robotic_arm_active.png",
        "machine_storage.png",
    ]
    for mf in machine_files:
        expected[f"Machines/{mf}"] = "ARCHITECTURE.md (Machine)"

    # UI
    for ui in UI_NAMES:
        fname = f"{ui}.png"
        assert fname in text, f"Expected {fname} mentioned in ARCHITECTURE.md"
        expected[f"UI/{fname}"] = "ARCHITECTURE.md (UI)"

    return expected


def extract_catalog_sprite_refs(report: AuditReport) -> Set[str]:
    """Parse Assets/Scripts/Core/Data/*Catalog.cs and derive all sprite names referenced by catalogs."""
    refs: Set[str] = set()

    # 1. ResourceCatalog.cs -> CreateResource(ResourceType.<Name>, ..., ResourceCategory.<Cat>, ...)
    res_cat_path = DATA_DIR / "ResourceCatalog.cs"
    if not res_cat_path.exists():
        report.errors.append(f"Missing catalog file: {res_cat_path}")
    else:
        res_text = res_cat_path.read_text(encoding="utf-8")
        res_matches = re.findall(
            r"CreateResource\(\s*ResourceType\.(\w+)\s*,\s*\"[^\"]+\"\s*,\s*ResourceCategory\.(\w+)",
            res_text,
        )
        report.stats["catalog_resources"] = len(res_matches)
        for name, category in res_matches:
            key = name.lower()
            refs.add(f"Resources/res_{key}.png")
            refs.add(f"Resources/res_{key}_depleted.png")
            refs.add(f"Items/raw_{key}.png")
            if category == "Wood":
                refs.add(f"Items/plank_{key}.png")
            elif category == "Gem":
                refs.add(f"Items/polished_{key}.png")
            elif category == "Ore":
                refs.add(f"Items/refined_{key}.png")

    # 2. ItemCatalog.cs -> ItemIds string constants (spriteName == item id)
    item_cat_path = DATA_DIR / "ItemCatalog.cs"
    if not item_cat_path.exists():
        report.errors.append(f"Missing catalog file: {item_cat_path}")
    else:
        item_text = item_cat_path.read_text(encoding="utf-8")
        item_consts = re.findall(r'public const string \w+\s*=\s*"([a-z0-9_]+)"', item_text)
        report.stats["catalog_item_ids"] = len(item_consts)
        for item_id in item_consts:
            refs.add(f"Items/{item_id}.png")

    # 3. MachineCatalog.cs -> spriteName: "..."
    mach_cat_path = DATA_DIR / "MachineCatalog.cs"
    if not mach_cat_path.exists():
        report.errors.append(f"Missing catalog file: {mach_cat_path}")
    else:
        mach_text = mach_cat_path.read_text(encoding="utf-8")
        mach_sprites = re.findall(r'spriteName:\s*"([a-z0-9_]+)"', mach_text)
        report.stats["catalog_machine_sprites"] = len(mach_sprites)
        for sp in mach_sprites:
            refs.add(f"Machines/{sp}.png")

    # 4. RecipeCatalog.cs -> verify all ItemIds.<Const> references exist in ItemCatalog
    recipe_cat_path = DATA_DIR / "RecipeCatalog.cs"
    if not recipe_cat_path.exists():
        report.errors.append(f"Missing catalog file: {recipe_cat_path}")
    else:
        recipe_text = recipe_cat_path.read_text(encoding="utf-8")
        item_text = item_cat_path.read_text(encoding="utf-8") if item_cat_path.exists() else ""
        defined_const_names = set(re.findall(r"public const string (\w+)\s*=", item_text))
        used_const_names = set(re.findall(r"ItemIds\.(\w+)", recipe_text))
        unknown_consts = sorted(used_const_names - defined_const_names)
        if unknown_consts:
            report.errors.append(f"RecipeCatalog references undefined ItemIds: {unknown_consts}")

    return refs


def verify_sprites_and_metas(report: AuditReport) -> None:
    expected_arch = extract_expected_sprites_from_arch()
    catalog_refs = extract_catalog_sprite_refs(report)

    all_expected = set(expected_arch.keys()) | catalog_refs
    report.stats["expected_arch_sprites"] = len(expected_arch)
    report.stats["catalog_referenced_sprites"] = len(catalog_refs)
    report.stats["total_expected_sprites"] = len(all_expected)

    # Check catalog refs are subset of arch expected
    uncataloged_in_arch = sorted(catalog_refs - set(expected_arch.keys()))
    if uncataloged_in_arch:
        report.errors.append(
            f"Catalog references sprites not listed in ARCHITECTURE.md: {uncataloged_in_arch}"
        )

    # Discover all PNG files on disk under Assets/Resources/Sprites/
    actual_pngs = sorted(
        p.relative_to(SPRITES_DIR).as_posix() for p in SPRITES_DIR.rglob("*.png")
    )
    report.stats["actual_png_count"] = len(actual_pngs)

    missing_pngs = sorted(all_expected - set(actual_pngs))
    extra_pngs = sorted(set(actual_pngs) - all_expected)
    if missing_pngs:
        for m in missing_pngs:
            report.errors.append(f"Missing required sprite PNG: Assets/Resources/Sprites/{m}")
    if extra_pngs:
        for e in extra_pngs:
            report.warnings.append(f"Extra/unreferenced PNG in Sprites/: {e}")

    # Validate each PNG image
    valid_pngs = 0
    invalid_pngs = 0
    blank_pngs = 0
    for rel in actual_pngs:
        full_path = SPRITES_DIR / rel
        try:
            with Image.open(full_path) as img:
                img.load()
                if img.size != (16, 16):
                    report.errors.append(f"Wrong dimensions {img.size} (expected 16x16): {rel}")
                    invalid_pngs += 1
                    continue
                if img.mode != "RGBA":
                    report.errors.append(f"Wrong color mode {img.mode} (expected RGBA): {rel}")
                    invalid_pngs += 1
                    continue
                pixels = (
                    list(img.get_flattened_data())
                    if hasattr(img, "get_flattened_data")
                    else list(img.getdata())
                )
                non_transparent = [px for px in pixels if px[3] > 0]
                if not non_transparent:
                    report.errors.append(f"Blank/all-transparent PNG: {rel}")
                    blank_pngs += 1
                    continue
                valid_pngs += 1
        except Exception as exc:
            report.errors.append(f"Corrupt/unreadable PNG {rel}: {exc}")
            invalid_pngs += 1

    report.stats["valid_16x16_rgba_pngs"] = valid_pngs
    report.stats["invalid_pngs"] = invalid_pngs
    report.stats["blank_pngs"] = blank_pngs

    # Validate companion .png.meta files
    ppu_unity_yaml_count = 0       # spritePixelsToUnits: 16 (authentic Unity YAML field)
    ppu_csharp_name_count = 0      # spritePixelsPerUnit: 16 (C# API name; ignored by Unity YAML importer)
    ppu_mismatch_files: List[str] = []
    meta_ok = 0
    meta_missing = 0
    indices_empty_scalar: List[str] = []

    for rel in actual_pngs:
        meta_path = SPRITES_DIR / f"{rel}.meta"
        if not meta_path.exists():
            report.errors.append(f"Missing companion meta file: {rel}.meta")
            meta_missing += 1
            continue

        txt = meta_path.read_text(encoding="utf-8")
        ok = True

        # Check required fields
        if not re.search(r"(?m)^fileFormatVersion:\s*2\s*$", txt):
            report.errors.append(f"{rel}.meta missing 'fileFormatVersion: 2'")
            ok = False
        if not re.search(r"(?m)^guid:\s*[0-9a-f]{32}\s*$", txt):
            report.errors.append(f"{rel}.meta missing valid 32-hex lowercase guid")
            ok = False
        if not re.search(r"(?m)^\s*textureType:\s*8\s*$", txt):
            report.errors.append(f"{rel}.meta missing 'textureType: 8'")
            ok = False
        if not re.search(r"(?m)^\s*spriteMode:\s*1\s*$", txt):
            report.errors.append(f"{rel}.meta missing 'spriteMode: 1'")
            ok = False
        if not re.search(r"(?m)^\s*filterMode:\s*0\s*$", txt):
            report.errors.append(f"{rel}.meta missing 'filterMode: 0'")
            ok = False
        if not re.search(r"(?m)^\s*textureCompression:\s*0\s*$", txt):
            report.errors.append(f"{rel}.meta missing 'textureCompression: 0'")
            ok = False

        has_pixels_to_units = bool(re.search(r"(?m)^\s*spritePixelsToUnits:\s*16\s*$", txt))
        has_pixels_per_unit = bool(re.search(r"(?m)^\s*spritePixelsPerUnit:\s*16\s*$", txt))

        if has_pixels_to_units:
            ppu_unity_yaml_count += 1
        elif has_pixels_per_unit:
            ppu_csharp_name_count += 1
            ppu_mismatch_files.append(f"Assets/Resources/Sprites/{rel}.meta")
            report.errors.append(
                f"{rel}.meta uses 'spritePixelsPerUnit: 16' instead of Unity YAML key 'spritePixelsToUnits: 16'"
            )
            ok = False
        else:
            report.errors.append(
                f"{rel}.meta missing 'spritePixelsToUnits: 16'"
            )
            ok = False

        if re.search(r"(?m)^\s*indices:\s*$", txt):
            indices_empty_scalar.append(f"Assets/Resources/Sprites/{rel}.meta")
            report.errors.append(f"{rel}.meta has empty 'indices:' instead of 'indices: []'")
            ok = False

        if ok:
            meta_ok += 1

    report.stats["png_meta_checked"] = len(actual_pngs) - meta_missing
    report.stats["png_meta_missing"] = meta_missing
    report.stats["png_meta_all_fields_ok"] = meta_ok
    report.stats["png_meta_spritePixelsToUnits_16"] = ppu_unity_yaml_count
    report.stats["png_meta_spritePixelsPerUnit_16"] = ppu_csharp_name_count

    # Also verify all GetUISprite("...") calls in Assets/Scripts/Unity/*.cs resolve to existing UI PNGs
    unity_scripts_dir = ASSETS_DIR / "Scripts" / "Unity"
    ui_script_refs: Set[str] = set()
    if unity_scripts_dir.exists():
        for cs in sorted(unity_scripts_dir.glob("*.cs")):
            cs_txt = cs.read_text(encoding="utf-8")
            for name in re.findall(r'GetUISprite\(\s*"([a-zA-Z0-9_]+)"\s*\)', cs_txt):
                ui_script_refs.add(name)
                direct = SPRITES_DIR / "UI" / f"{name}.png"
                prefixed = SPRITES_DIR / "UI" / f"ui_{name}.png"
                if not direct.exists() and not prefixed.exists():
                    report.errors.append(
                        f"{cs.name} calls GetUISprite(\"{name}\") but neither UI/{name}.png nor UI/ui_{name}.png exists"
                    )
    report.stats["unity_script_ui_sprite_refs"] = len(ui_script_refs)


def verify_all_guids_and_metas(report: AuditReport) -> Dict[str, Path]:
    """Scan ALL .meta files under Assets/ and verify unique, valid 32-hex GUIDs."""
    guid_to_paths: Dict[str, List[Path]] = defaultdict(list)
    sprite_id_to_paths: Dict[str, List[Path]] = defaultdict(list)

    all_metas = sorted(ASSETS_DIR.rglob("*.meta"))
    report.stats["total_meta_files_in_assets"] = len(all_metas)

    orphan_metas: List[str] = []
    for meta_path in all_metas:
        target = Path(str(meta_path)[:-5])
        if not target.exists():
            orphan_metas.append(meta_path.relative_to(PROJECT_ROOT).as_posix())

        txt = meta_path.read_text(encoding="utf-8")
        m = re.search(r"(?m)^guid:\s*([0-9a-fA-F]+)\s*$", txt)
        if not m:
            report.errors.append(f"Meta file missing guid: {meta_path.relative_to(PROJECT_ROOT)}")
            continue
        guid = m.group(1)
        if not re.fullmatch(r"[0-9a-f]{32}", guid):
            report.errors.append(
                f"Invalid GUID format '{guid}' in {meta_path.relative_to(PROJECT_ROOT)}"
            )
        guid_to_paths[guid.lower()].append(meta_path)

        # Also check spriteID uniqueness inside TextureImporter metas
        sm = re.search(r"(?m)^\s*spriteID:\s*([0-9a-fA-F]+)\s*$", txt)
        if sm:
            sprite_id_to_paths[sm.group(1).lower()].append(meta_path)

    duplicate_guids = {g: ps for g, ps in guid_to_paths.items() if len(ps) > 1}
    report.stats["unique_guids"] = len(guid_to_paths)
    report.stats["duplicate_guid_count"] = len(duplicate_guids)
    for g, ps in duplicate_guids.items():
        rel_list = [p.relative_to(PROJECT_ROOT).as_posix() for p in ps]
        report.errors.append(f"DUPLICATE GUID {g} found in: {rel_list}")

    duplicate_sprite_ids = {s: ps for s, ps in sprite_id_to_paths.items() if len(ps) > 1}
    report.stats["duplicate_sprite_id_count"] = len(duplicate_sprite_ids)
    for s, ps in duplicate_sprite_ids.items():
        rel_list = [p.relative_to(PROJECT_ROOT).as_posix() for p in ps]
        report.errors.append(f"DUPLICATE spriteID {s} found in: {rel_list}")

    if orphan_metas:
        report.warnings.append(
            f"Orphan .meta file(s) whose target asset does not exist yet: {orphan_metas}"
        )

    # Check non-meta files under Assets/ missing .meta (informational for scripts since Unity auto-generates .cs.meta,
    # critical for PNGs/scenes/asmdefs)
    missing_script_metas: List[str] = []
    for p in sorted(ASSETS_DIR.rglob("*")):
        if p.is_file() and not p.name.endswith(".meta"):
            if not Path(str(p) + ".meta").exists():
                rel = p.relative_to(PROJECT_ROOT).as_posix()
                if p.suffix == ".cs":
                    missing_script_metas.append(rel)
                else:
                    report.errors.append(f"Non-script asset missing .meta: {rel}")

    if missing_script_metas:
        report.notes.append(
            f"{len(missing_script_metas)} .cs script(s) do not have pre-generated .cs.meta files "
            f"(Unity generates these automatically on project open; only scene-referenced scripts "
            f"like GameBootstrap.cs require pre-seeded GUIDs)."
        )

    return {g: ps[0] for g, ps in guid_to_paths.items()}


def verify_scene_build_and_packages(
    report: AuditReport, guid_map: Dict[str, Path]
) -> None:
    # 1. Packages/manifest.json
    manifest_path = PACKAGES_DIR / "manifest.json"
    installed_packages: Dict[str, str] = {}
    if not manifest_path.exists():
        report.errors.append("Missing Packages/manifest.json")
    else:
        try:
            manifest = json.loads(manifest_path.read_text(encoding="utf-8"))
            installed_packages = manifest.get("dependencies", {})
            report.stats["package_dependencies"] = len(installed_packages)
            for req_pkg in ("com.unity.2d.sprite", "com.unity.ugui", "com.unity.2d.tilemap"):
                if req_pkg not in installed_packages:
                    report.errors.append(f"Packages/manifest.json missing required package: {req_pkg}")
        except Exception as exc:
            report.errors.append(f"Invalid JSON in Packages/manifest.json: {exc}")

    # 2. GameBootstrap.cs.meta
    gb_meta = ASSETS_DIR / "Scripts" / "Unity" / "GameBootstrap.cs.meta"
    gb_cs = ASSETS_DIR / "Scripts" / "Unity" / "GameBootstrap.cs"
    if not gb_meta.exists():
        report.errors.append("Missing Assets/Scripts/Unity/GameBootstrap.cs.meta")
    else:
        m = re.search(r"(?m)^guid:\s*([0-9a-f]{32})\s*$", gb_meta.read_text(encoding="utf-8"))
        actual_gb_guid = m.group(1) if m else None
        if actual_gb_guid != EXPECTED_GAMEBOOTSTRAP_GUID:
            report.errors.append(
                f"GameBootstrap.cs.meta GUID mismatch: got {actual_gb_guid}, "
                f"expected {EXPECTED_GAMEBOOTSTRAP_GUID}"
            )
    if not gb_cs.exists():
        report.errors.append("Missing Assets/Scripts/Unity/GameBootstrap.cs")
    else:
        gb_src = gb_cs.read_text(encoding="utf-8")
        if not re.search(r"\bclass\s+GameBootstrap\s*:\s*MonoBehaviour\b", gb_src):
            report.errors.append(
                "Assets/Scripts/Unity/GameBootstrap.cs does not declare 'class GameBootstrap : MonoBehaviour'"
            )

    # 3. MainGame.unity & MainGame.unity.meta
    scene_path = SCENES_DIR / "MainGame.unity"
    scene_meta_path = SCENES_DIR / "MainGame.unity.meta"
    scene_guid: Optional[str] = None
    if not scene_meta_path.exists():
        report.errors.append("Missing Assets/Scenes/MainGame.unity.meta")
    else:
        m = re.search(r"(?m)^guid:\s*([0-9a-f]{32})\s*$", scene_meta_path.read_text(encoding="utf-8"))
        scene_guid = m.group(1) if m else None
        if not scene_guid:
            report.errors.append("MainGame.unity.meta missing valid 32-hex guid")

    if not scene_path.exists():
        report.errors.append("Missing Assets/Scenes/MainGame.unity")
    else:
        scene_txt = scene_path.read_text(encoding="utf-8")
        referenced_guids = sorted(set(re.findall(r"guid:\s*([0-9a-f]{32})", scene_txt)))
        report.stats["scene_referenced_guids"] = len(referenced_guids)

        if EXPECTED_GAMEBOOTSTRAP_GUID not in referenced_guids:
            report.errors.append(
                f"MainGame.unity does NOT reference GameBootstrap.cs.meta GUID "
                f"({EXPECTED_GAMEBOOTSTRAP_GUID})"
            )

        for g in referenced_guids:
            if g in guid_map:
                report.notes.append(
                    f"MainGame.unity GUID {g} -> {guid_map[g].relative_to(PROJECT_ROOT).as_posix()}"
                )
            elif g in KNOWN_UNITY_PACKAGE_GUIDS:
                desc, req_pkg = KNOWN_UNITY_PACKAGE_GUIDS[g]
                if req_pkg and req_pkg not in installed_packages:
                    report.errors.append(
                        f"MainGame.unity references {desc} ({g}), but {req_pkg} is missing from manifest.json"
                    )
                else:
                    report.notes.append(f"MainGame.unity GUID {g} -> {desc}")
            else:
                report.errors.append(
                    f"MainGame.unity references UNKNOWN GUID not found in Assets/ or known Unity packages: {g}"
                )

    # 4. ProjectSettings/EditorBuildSettings.asset
    ebs_path = PROJECT_SETTINGS_DIR / "EditorBuildSettings.asset"
    if not ebs_path.exists():
        report.errors.append("Missing ProjectSettings/EditorBuildSettings.asset")
    else:
        ebs_txt = ebs_path.read_text(encoding="utf-8")
        if "path: Assets/Scenes/MainGame.unity" not in ebs_txt:
            report.errors.append("EditorBuildSettings.asset missing path: Assets/Scenes/MainGame.unity")
        if not re.search(r"(?m)^\s*-\s*enabled:\s*1\s*$", ebs_txt):
            report.errors.append("EditorBuildSettings.asset MainGame.unity is not enabled (enabled: 1)")
        if scene_guid and f"guid: {scene_guid}" not in ebs_txt:
            report.errors.append(
                f"EditorBuildSettings.asset does not match MainGame.unity.meta GUID ({scene_guid})"
            )

    # 5. Assembly Definitions
    core_asmdef = ASSETS_DIR / "Scripts" / "Core" / "PixelFactory.Core.asmdef"
    unity_asmdef = ASSETS_DIR / "Scripts" / "Unity" / "PixelFactory.Unity.asmdef"
    if core_asmdef.exists():
        core_cfg = json.loads(core_asmdef.read_text(encoding="utf-8"))
        if not core_cfg.get("noEngineReferences", False):
            report.errors.append("PixelFactory.Core.asmdef should have noEngineReferences: true")
    else:
        report.errors.append("Missing PixelFactory.Core.asmdef")

    if unity_asmdef.exists():
        unity_cfg = json.loads(unity_asmdef.read_text(encoding="utf-8"))
        refs = unity_cfg.get("references", [])
        if "PixelFactory.Core" not in refs:
            report.errors.append("PixelFactory.Unity.asmdef missing reference to PixelFactory.Core")
        if "UnityEngine.UI" not in refs:
            report.errors.append("PixelFactory.Unity.asmdef missing reference to UnityEngine.UI")
    else:
        report.errors.append("Missing PixelFactory.Unity.asmdef")

    # 6. ProjectSettings sanity
    pv_path = PROJECT_SETTINGS_DIR / "ProjectVersion.txt"
    tm_path = PROJECT_SETTINGS_DIR / "TagManager.asset"
    if not pv_path.exists():
        report.errors.append("Missing ProjectSettings/ProjectVersion.txt")
    if not tm_path.exists():
        report.errors.append("Missing ProjectSettings/TagManager.asset")
    else:
        tm_txt = tm_path.read_text(encoding="utf-8")
        for layer in ("Terrain", "Resource", "Machine", "ConveyorItem", "BridgeSpan", "Overlay"):
            if f"name: {layer}" not in tm_txt:
                report.warnings.append(f"TagManager.asset missing expected sorting layer: {layer}")


# ---------------------------------------------------------------------------
# Visual Showcase Contact Sheet Generator (4x Nearest-Neighbor Upscaling)
# ---------------------------------------------------------------------------

def load_font(size: int, bold: bool = False) -> ImageFont.FreeTypeFont | ImageFont.ImageFont:
    candidates = (
        [
            "/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf",
            "/usr/share/fonts/truetype/liberation/LiberationSans-Bold.ttf",
        ]
        if bold
        else [
            "/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf",
            "/usr/share/fonts/truetype/liberation/LiberationSans-Regular.ttf",
            "/usr/share/fonts/truetype/freefont/FreeSans.ttf",
        ]
    )
    for path in candidates:
        if os.path.exists(path):
            return ImageFont.truetype(path, size)
    return ImageFont.load_default()


def make_checkerboard(size: int, cell: int = 8, c1=(34, 41, 56, 255), c2=(46, 54, 74, 255)) -> Image.Image:
    bg = Image.new("RGBA", (size, size), c1)
    draw = ImageDraw.Draw(bg)
    for y in range(0, size, cell):
        for x in range(0, size, cell):
            if ((x // cell) + (y // cell)) % 2 == 1:
                draw.rectangle([x, y, x + cell - 1, y + cell - 1], fill=c2)
    return bg


def paste_sprite_4x(
    canvas: Image.Image,
    draw: ImageDraw.ImageDraw,
    sprite_rel: str,
    x: int,
    y: int,
    label: str,
    font_label,
    checker: Image.Image,
    sublabel: Optional[str] = None,
    font_sub=None,
    accent_color=(72, 86, 115),
) -> bool:
    """Paste a 16x16 sprite scaled 4x nearest-neighbor (64x64) inside a crisp framed card."""
    scale = 4
    sz = 16 * scale  # 64
    pad = 6
    box_w = sz + pad * 2  # 76
    box_h = sz + pad * 2  # 76

    # Card frame
    draw.rounded_rectangle(
        [x, y, x + box_w, y + box_h],
        radius=6,
        fill=(26, 32, 46, 255),
        outline=accent_color,
        width=1,
    )
    canvas.paste(checker, (x + pad, y + pad))

    sp_path = SPRITES_DIR / sprite_rel
    ok = False
    if sp_path.exists():
        with Image.open(sp_path) as im:
            im_rgba = im.convert("RGBA")
            up = im_rgba.resize((sz, sz), resample=Image.Resampling.NEAREST)
            canvas.alpha_composite(up, (x + pad, y + pad))
            ok = True
    else:
        draw.line([x + pad, y + pad, x + pad + sz, y + pad + sz], fill=(235, 64, 52, 255), width=2)
        draw.line([x + pad + sz, y + pad, x + pad, y + pad + sz], fill=(235, 64, 52, 255), width=2)

    # Centered label below box
    cx = x + box_w // 2
    bbox = draw.textbbox((0, 0), label, font=font_label)
    tw = bbox[2] - bbox[0]
    draw.text((cx - tw // 2, y + box_h + 5), label, fill=(226, 232, 245, 255), font=font_label)

    if sublabel and font_sub:
        sb = draw.textbbox((0, 0), sublabel, font=font_sub)
        stw = sb[2] - sb[0]
        draw.text((cx - stw // 2, y + box_h + 21), sublabel, fill=(142, 156, 184, 255), font=font_sub)

    return ok


def draw_section_header(
    draw: ImageDraw.ImageDraw,
    x: int,
    y: int,
    width: int,
    title: str,
    subtitle: str,
    accent: Tuple[int, int, int],
    font_sec,
    font_sub,
) -> int:
    draw.rounded_rectangle(
        [x, y, x + width, y + 34],
        radius=6,
        fill=(24, 30, 44, 255),
        outline=(52, 63, 88, 255),
        width=1,
    )
    draw.rectangle([x, y + 4, x + 5, y + 30], fill=accent + (255,))
    draw.text((x + 14, y + 7), title, fill=(242, 246, 255, 255), font=font_sec)
    if subtitle:
        tb = draw.textbbox((0, 0), subtitle, font=font_sub)
        tw = tb[2] - tb[0]
        draw.text((x + width - tw - 14, y + 10), subtitle, fill=(160, 174, 200, 255), font=font_sub)
    return y + 46


def render_showcase(output_path: Path) -> int:
    """Render all 121 16x16 sprites at crisp 4x nearest-neighbor scale onto a labeled contact sheet."""
    font_title = load_font(26, bold=True)
    font_subtitle = load_font(13, bold=False)
    font_section = load_font(16, bold=True)
    font_sec_sub = load_font(12, bold=False)
    font_col_hdr = load_font(13, bold=True)
    font_row_hdr = load_font(12, bold=True)
    font_label = load_font(11, bold=False)
    font_sub = load_font(10, bold=False)

    checker = make_checkerboard(64, cell=8)

    margin = 36
    row_lbl_w = 104
    card_w = 76
    content_w = 1140
    canvas_w = content_w + margin * 2

    # Compute exact height dynamically by dry-layout or generous height then crop
    canvas_h = 3400
    canvas = Image.new("RGBA", (canvas_w, canvas_h), (16, 20, 30, 255))
    draw = ImageDraw.Draw(canvas)

    sprites_rendered = 0
    y = margin

    # Top Title Banner
    draw.rounded_rectangle(
        [margin, y, margin + content_w, y + 74],
        radius=10,
        fill=(22, 28, 42, 255),
        outline=(78, 130, 210, 255),
        width=2,
    )
    draw.text(
        (margin + 20, y + 12),
        "PIXEL FACTORY UNITY — 16x16 PIXEL ART SHOWCASE",
        fill=(245, 248, 255, 255),
        font=font_title,
    )
    draw.text(
        (margin + 20, y + 46),
        "All 121 Game Sprites  |  4x Nearest-Neighbor Upscale (64x64 px)  |  RGBA Uncompressed Point Filter",
        fill=(158, 182, 222, 255),
        font=font_subtitle,
    )
    y += 94

    # ------------------------------------------------------------------
    # SECTION 1: TERRAIN (5 Tiles)
    # ------------------------------------------------------------------
    y = draw_section_header(
        draw, margin, y, content_w,
        "1. TERRAIN TILES", "5 Biomes (16x16 tileable)",
        (92, 184, 92), font_section, font_sec_sub
    )
    terrain_items = [
        ("Terrain/terrain_grass.png", "Grass", "terrain_grass"),
        ("Terrain/terrain_meadow.png", "Meadow", "terrain_meadow"),
        ("Terrain/terrain_stone.png", "Stone", "terrain_stone"),
        ("Terrain/terrain_crystal_soil.png", "Crystal Soil", "terrain_crystal_soil"),
        ("Terrain/terrain_deep_slate.png", "Deep Slate", "terrain_deep_slate"),
    ]
    tx = margin + 24
    for rel, lbl, sub in terrain_items:
        if paste_sprite_4x(canvas, draw, rel, tx, y, lbl, font_label, checker, sub, font_sub, (82, 135, 86)):
            sprites_rendered += 1
        tx += card_w + 48
    y += 126

    # Helper for 7-Tier Resource Matrices (Trees, Gems, Ores)
    def render_resource_matrix(
        sec_title: str,
        sec_sub: str,
        accent: Tuple[int, int, int],
        tiers: List[str],
        processed_prefix: str,
        row_labels: List[str],
    ) -> None:
        nonlocal y, sprites_rendered
        y = draw_section_header(
            draw, margin, y, content_w, sec_title, sec_sub, accent, font_section, font_sec_sub
        )
        # Matrix column start
        grid_x0 = margin + row_lbl_w + 16
        step_x = (content_w - row_lbl_w - 24 - card_w) // 6  # evenly span 7 columns

        # Column headers (Tier 1..7)
        for col, name in enumerate(tiers):
            cx = grid_x0 + col * step_x + card_w // 2
            hdr = f"T{col + 1} {name.capitalize()}"
            hb = draw.textbbox((0, 0), hdr, font=font_col_hdr)
            tw = hb[2] - hb[0]
            draw.text((cx - tw // 2, y), hdr, fill=(215, 226, 248, 255), font=font_col_hdr)
        y += 24

        row_specs = [
            (row_labels[0], lambda r: f"Resources/res_{r}.png"),
            (row_labels[1], lambda r: f"Resources/res_{r}_depleted.png"),
            (row_labels[2], lambda r: f"Items/raw_{r}.png"),
            (row_labels[3], lambda r: f"Items/{processed_prefix}_{r}.png"),
        ]

        for r_idx, (r_label, path_fn) in enumerate(row_specs):
            # Row label pill on the left
            pill_y = y + 24
            draw.rounded_rectangle(
                [margin + 4, pill_y, margin + row_lbl_w, pill_y + 28],
                radius=5,
                fill=(28, 35, 50, 255),
                outline=(58, 70, 96, 255),
                width=1,
            )
            rb = draw.textbbox((0, 0), r_label, font=font_row_hdr)
            rw = rb[2] - rb[0]
            draw.text(
                (margin + 4 + (row_lbl_w - 4 - rw) // 2, pill_y + 6),
                r_label,
                fill=(206, 218, 240, 255),
                font=font_row_hdr,
            )

            for col, name in enumerate(tiers):
                cx = grid_x0 + col * step_x
                rel = path_fn(name)
                short_lbl = Path(rel).stem
                if paste_sprite_4x(
                    canvas, draw, rel, cx, y, short_lbl, font_sub, checker, accent_color=accent
                ):
                    sprites_rendered += 1
            y += 102
        y += 14

    # ------------------------------------------------------------------
    # SECTION 2: TREES (Wood)
    # ------------------------------------------------------------------
    render_resource_matrix(
        "2. TREES — WOOD (TIERS 1–7, SOFT → HARD)",
        "28 Sprites: Full + Depleted + Raw Logs + Planks",
        (110, 178, 96),
        WOOD_TIERS,
        "plank",
        ["Full Tree", "Depleted", "Raw Log", "Plank"],
    )

    # ------------------------------------------------------------------
    # SECTION 3: GEMS
    # ------------------------------------------------------------------
    render_resource_matrix(
        "3. GEMS (TIERS 1–7, SOFT → HARD)",
        "28 Sprites: Full + Depleted + Raw + Polished",
        (168, 108, 232),
        GEM_TIERS,
        "polished",
        ["Full Gem", "Depleted", "Raw Gem", "Polished"],
    )

    # ------------------------------------------------------------------
    # SECTION 4: ORES
    # ------------------------------------------------------------------
    render_resource_matrix(
        "4. ORES (TIERS 1–7, SOFT → HARD)",
        "28 Sprites: Full + Depleted + Raw Ore + Refined Ingots",
        (224, 158, 68),
        ORE_TIERS,
        "refined",
        ["Full Ore", "Depleted", "Raw Ore", "Refined"],
    )

    # ------------------------------------------------------------------
    # SECTION 5: CONVEYORS & BRIDGES (13 Sprites)
    # ------------------------------------------------------------------
    y = draw_section_header(
        draw, margin, y, content_w,
        "5. CONVEYORS & BRIDGES",
        "13 Sprites: 5 Belt Types (Base + Frame 1) + 3-Part Bridge",
        (74, 168, 224), font_section, font_sec_sub
    )
    conveyor_row1 = [
        ("Machines/machine_conveyor_normal.png", "Normal", "base"),
        ("Machines/machine_conveyor_normal_f1.png", "Normal F1", "anim"),
        ("Machines/machine_conveyor_splitter.png", "Splitter", "base"),
        ("Machines/machine_conveyor_splitter_f1.png", "Splitter F1", "anim"),
        ("Machines/machine_conveyor_combiner.png", "Combiner", "base"),
        ("Machines/machine_conveyor_combiner_f1.png", "Combiner F1", "anim"),
        ("Machines/machine_conveyor_curve_left.png", "Curve L", "base"),
    ]
    conveyor_row2 = [
        ("Machines/machine_conveyor_curve_left_f1.png", "Curve L F1", "anim"),
        ("Machines/machine_conveyor_curve_right.png", "Curve R", "base"),
        ("Machines/machine_conveyor_curve_right_f1.png", "Curve R F1", "anim"),
        ("Machines/machine_conveyor_bridge_entry.png", "Bridge Entry", "entry"),
        ("Machines/machine_conveyor_bridge_span.png", "Bridge Span", "span"),
        ("Machines/machine_conveyor_bridge_exit.png", "Bridge Exit", "exit"),
    ]
    step_c = (content_w - 40 - card_w) // 6
    for idx, (rel, lbl, sub) in enumerate(conveyor_row1):
        if paste_sprite_4x(canvas, draw, rel, margin + 20 + idx * step_c, y, lbl, font_label, checker, sub, font_sub, (74, 168, 224)):
            sprites_rendered += 1
    y += 118
    for idx, (rel, lbl, sub) in enumerate(conveyor_row2):
        if paste_sprite_4x(canvas, draw, rel, margin + 20 + idx * step_c, y, lbl, font_label, checker, sub, font_sub, (74, 168, 224)):
            sprites_rendered += 1
    y += 128

    # ------------------------------------------------------------------
    # SECTION 6: PROCESSORS, HARVESTERS & STORAGE (13 Sprites)
    # ------------------------------------------------------------------
    y = draw_section_header(
        draw, margin, y, content_w,
        "6. PROCESSORS, HARVESTERS & STORAGE",
        "13 Sprites: 3 Processors (Idle/Active) + 3 Harvesters (Idle/Active) + Storage",
        (232, 114, 74), font_section, font_sec_sub
    )
    mach_row1 = [
        ("Machines/machine_sawmill.png", "Sawmill", "processor"),
        ("Machines/machine_sawmill_active.png", "Sawmill On", "active"),
        ("Machines/machine_polisher.png", "Polisher", "processor"),
        ("Machines/machine_polisher_active.png", "Polisher On", "active"),
        ("Machines/machine_refiner.png", "Refiner", "processor"),
        ("Machines/machine_refiner_active.png", "Refiner On", "active"),
        ("Machines/machine_storage.png", "Storage", "vault"),
    ]
    mach_row2 = [
        ("Machines/machine_drill.png", "Drill", "harvester"),
        ("Machines/machine_drill_active.png", "Drill On", "active"),
        ("Machines/machine_sawblade.png", "Sawblade", "harvester"),
        ("Machines/machine_sawblade_active.png", "Sawblade On", "active"),
        ("Machines/machine_robotic_arm.png", "Robotic Arm", "harvester"),
        ("Machines/machine_robotic_arm_active.png", "Robotic On", "active"),
    ]
    for idx, (rel, lbl, sub) in enumerate(mach_row1):
        if paste_sprite_4x(canvas, draw, rel, margin + 20 + idx * step_c, y, lbl, font_label, checker, sub, font_sub, (232, 114, 74)):
            sprites_rendered += 1
    y += 118
    for idx, (rel, lbl, sub) in enumerate(mach_row2):
        if paste_sprite_4x(canvas, draw, rel, margin + 20 + idx * step_c, y, lbl, font_label, checker, sub, font_sub, (232, 114, 74)):
            sprites_rendered += 1
    y += 128

    # ------------------------------------------------------------------
    # SECTION 7: UI ICONS (6 Sprites)
    # ------------------------------------------------------------------
    y = draw_section_header(
        draw, margin, y, content_w,
        "7. UI ICONS & OVERLAYS",
        "6 Sprites: Port Arrows, Selection Frame, Progress Bars, Upgrade Star",
        (236, 202, 74), font_section, font_sec_sub
    )
    ui_items = [
        ("UI/ui_arrow_out.png", "Arrow Out", "ui_arrow_out"),
        ("UI/ui_arrow_in.png", "Arrow In", "ui_arrow_in"),
        ("UI/ui_selection.png", "Selection", "ui_selection"),
        ("UI/ui_bar_bg.png", "Bar BG", "ui_bar_bg"),
        ("UI/ui_bar_fill.png", "Bar Fill", "ui_bar_fill"),
        ("UI/ui_star_badge.png", "Star Badge", "ui_star_badge"),
    ]
    for idx, (rel, lbl, sub) in enumerate(ui_items):
        if paste_sprite_4x(canvas, draw, rel, margin + 20 + idx * step_c, y, lbl, font_label, checker, sub, font_sub, (236, 202, 74)):
            sprites_rendered += 1
    y += 124

    # Crop canvas cleanly to final height
    final_h = y + margin // 2
    cropped = canvas.crop((0, 0, canvas_w, final_h))
    output_path.parent.mkdir(parents=True, exist_ok=True)
    cropped.save(output_path, format="PNG")
    return sprites_rendered


def main() -> int:
    output_path = Path(sys.argv[1]) if len(sys.argv) > 1 else DEFAULT_SHOWCASE_PATH
    report = AuditReport()

    verify_sprites_and_metas(report)
    guid_map = verify_all_guids_and_metas(report)
    verify_scene_build_and_packages(report, guid_map)
    rendered_count = render_showcase(output_path)
    report.stats["showcase_sprites_rendered"] = rendered_count

    print("=" * 74)
    print("PIXEL FACTORY UNITY — ASSET & SCENE INTEGRITY AUDIT REPORT")
    print("=" * 74)
    for k, v in report.stats.items():
        print(f"  {k:36s}: {v}")
    print(f"  {'showcase_output_path':36s}: {output_path}")

    print("\n--- NOTES ---")
    for n in report.notes:
        print(f"  [NOTE] {n}")

    print("\n--- WARNINGS ---")
    if report.warnings:
        for w in report.warnings:
            print(f"  [WARN] {w}")
    else:
        print("  None")

    print("\n--- ERRORS ---")
    if report.errors:
        for e in report.errors:
            print(f"  [ERR]  {e}")
    else:
        print("  None")

    print("=" * 74)
    status = "PASS (with warnings)" if (not report.errors and report.warnings) else ("PASS" if not report.errors else "FAIL")
    print(f"OVERALL STATUS: {status} | Errors: {len(report.errors)} | Warnings: {len(report.warnings)}")
    return 1 if report.errors else 0


if __name__ == "__main__":
    sys.exit(main())
