#!/usr/bin/env python3
"""Generate crisp 16x16 pixel art PNGs and Unity .png.meta files for PixelFactoryUnity.

Generates:
- 5 Terrain tiles under Assets/Resources/Sprites/Terrain/
- 21 Full + 21 Depleted Resource nodes under Assets/Resources/Sprites/Resources/
- 42 Item icons (21 raw + 7 planks + 7 polished gems + 7 refined ingots) under Assets/Resources/Sprites/Items/
"""

from __future__ import annotations

import hashlib
import os
import sys
from pathlib import Path
from typing import Dict, List, Optional, Tuple

from PIL import Image

RGBA = Tuple[int, int, int, int]

PROJECT_ROOT = Path(__file__).resolve().parent.parent
SPRITES_ROOT = PROJECT_ROOT / "Assets" / "Resources" / "Sprites"


def hex_rgba(h: str, a: int = 255) -> RGBA:
    h = h.lstrip("#")
    if len(h) == 8:
        return (int(h[0:2], 16), int(h[2:4], 16), int(h[4:6], 16), int(h[6:8], 16))
    return (int(h[0:2], 16), int(h[2:4], 16), int(h[4:6], 16), a)


TRANSPARENT: RGBA = (0, 0, 0, 0)
SHADOW: RGBA = (14, 16, 24, 96)  # Subtle ground contact shadow


def render_grid(rows: List[str], palette: Dict[str, RGBA]) -> Image.Image:
    assert len(rows) == 16, f"Expected 16 rows, got {len(rows)}"
    img = Image.new("RGBA", (16, 16), TRANSPARENT)
    px = img.load()
    for y, row in enumerate(rows):
        assert len(row) == 16, f"Row {y} length {len(row)} != 16: {row!r}"
        for x, ch in enumerate(row):
            if ch == ".":
                continue
            if ch not in palette:
                raise KeyError(f"Unknown palette symbol {ch!r} at ({x}, {y})")
            px[x, y] = palette[ch]
    return img


def make_meta(rel_asset_path: str) -> str:
    """Create deterministic Unity TextureImporter .png.meta content for 16x16 point-filtered sprites."""
    guid = hashlib.md5(f"PixelFactoryUnity:{rel_asset_path}".encode("utf-8")).hexdigest()
    sprite_id = hashlib.md5(f"PixelFactoryUnity:sprite:{rel_asset_path}".encode("utf-8")).hexdigest()
    return f"""fileFormatVersion: 2
guid: {guid}
TextureImporter:
  internalIDToNameTable: []
  externalObjects: {{}}
  serializedVersion: 12
  mipmaps:
    mipMapMode: 0
    enableMipMap: 0
    sRGBTexture: 1
    linearTexture: 0
    fadeOut: 0
    borderMipMap: 0
    mipMapsPreserveCoverage: 0
    alphaTestReferenceValue: 0.5
    mipMapFadeDistanceStart: 1
    mipMapFadeDistanceEnd: 3
  bumpmap:
    convertToNormalMap: 0
    externalNormalMap: 0
    heightScale: 0.25
    normalMapFilter: 0
  isReadable: 0
  streamingMipmaps: 0
  streamingMipmapsPriority: 0
  vTOnly: 0
  ignoreMasterTextureLimit: 0
  grayScaleToAlpha: 0
  generateCubemap: 6
  cubemapConvolution: 0
  seamlessCubemap: 0
  textureFormat: 1
  maxTextureSize: 2048
  textureSettings:
    serializedVersion: 2
    filterMode: 0
    aniso: 1
    mipBias: 0
    wrapU: 1
    wrapV: 1
    wrapW: 1
  nPOTScale: 0
  lightmap: 0
  compressionQuality: 50
  spriteMode: 1
  spriteExtrude: 1
  spriteMeshType: 1
  alignment: 0
  spritePivot: {{x: 0.5, y: 0.5}}
  spritePixelsToUnits: 16
  spriteBorder: {{x: 0, y: 0, z: 0, w: 0}}
  spriteGenerateFallbackPhysicsShape: 1
  alphaUsage: 1
  alphaIsTransparency: 1
  spriteTessellationDetail: -1
  textureType: 8
  textureShape: 1
  singleChannelComponent: 0
  flipbookRows: 1
  flipbookColumns: 1
  maxTextureSizeSet: 0
  compressionQualitySet: 0
  textureFormatSet: 0
  ignorePngGamma: 0
  applyGammaDecoding: 0
  swizzle: 50462976
  cookieLightType: 0
  platformSettings:
  - serializedVersion: 3
    buildTarget: DefaultTexturePlatform
    maxTextureSize: 2048
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: 0
    compressionQuality: 50
    crunchedCompression: 0
    allowsAlphaSplitting: 0
    overridden: 0
    ignorePlatformSupport: 0
    androidETC2FallbackOverride: 0
    forceMaximumCompressionQuality_BC6H_BC7: 0
  spriteSheet:
    serializedVersion: 2
    sprites: []
    outline: []
    physicsShape: []
    bones: []
    spriteID: {sprite_id}
    internalID: 0
    vertices: []
    indices: []
    edges: []
    weights: []
    secondaryTextures: []
    nameFileIdTable: {{}}
  spritePackingTag: 
  pSDRemoveMatte: 0
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"""


def save_sprite(subdir: str, filename: str, img: Image.Image) -> Path:
    out_dir = SPRITES_ROOT / subdir
    out_dir.mkdir(parents=True, exist_ok=True)
    png_path = out_dir / filename
    assert img.size == (16, 16) and img.mode == "RGBA"
    img.save(png_path, format="PNG")

    rel_asset_path = png_path.relative_to(PROJECT_ROOT).as_posix()
    meta_path = out_dir / f"{filename}.meta"
    meta_path.write_text(make_meta(rel_asset_path), encoding="utf-8", newline="\n")
    return png_path


# ==============================================================================
# 1. TERRAIN TILES (5) — subtle low-contrast seamless textures
# ==============================================================================

TERRAIN_TEMPLATES: Dict[str, Tuple[List[str], Dict[str, RGBA]]] = {
    "terrain_grass.png": (
        [
            "bbbbbbabbbbbbbab",
            "bbcbbaabbbbcbbba",
            "bbccbbbbbbbcbbbb",
            "bbbbdbbbbbbbbbbb",
            "bbbbbbbbbabbbbbb",
            "abbbbbbbbaabbbcb",
            "aabbbdbbbbbbccbb",
            "bbbbbbbbbbbbbbbb",
            "bbbbbbabbbbbdbbb",
            "bbcbbbaabbbbbbbb",
            "bbccbbbbbbbbabbb",
            "bbbbbbbbbbbaabbb",
            "bbbdbbbbcbbbbbbb",
            "bbbbbbbccbbbbdbb",
            "abbbbbbbbbbbbbbb",
            "aabbbbbbbabbbbbb",
        ],
        {
            "b": hex_rgba("#5a8248"),  # calm mid grass
            "a": hex_rgba("#648e4f"),  # gentle light grass tuft
            "c": hex_rgba("#4f743f"),  # soft shaded blade
            "d": hex_rgba("#527042"),  # muted earthy speck
        },
    ),
    "terrain_meadow.png": (
        [
            "bbbbabbbbbbbabbb",
            "bbbaabbbcbbaabbb",
            "bbbbbbbbccbbbbbb",
            "bbebbbbbbbbbbbab",
            "bbbbbbabbbbbbaab",
            "bcbbbaabbbbbbbbb",
            "bccbbbbbbbfbbbbb",
            "bbbbbbbbbbbbbcbb",
            "bbabbbbbbbbbccbb",
            "baabbbbcbbbbbbbb",
            "bbbbbbccbbbbabbb",
            "bbbbbbbbbbbaabbb",
            "bbbbgbbbbbbbbbbb",
            "bcbbbbbbbabbbbbb",
            "bccbbbbbaabbbbbb",
            "bbbbbbbbbbbbbcbb",
        ],
        {
            "b": hex_rgba("#68944f"),  # bright lush meadow
            "a": hex_rgba("#76a357"),  # sunny clover light
            "c": hex_rgba("#5b8445"),  # shaded grass blade
            "e": hex_rgba("#b8b376"),  # subtle pale buttercup pixel
            "f": hex_rgba("#b996a8"),  # subtle wildflower dot
            "g": hex_rgba("#99b68e"),  # soft clover highlight
        },
    ),
    "terrain_stone.png": (
        [
            "cccccccacccccccd",
            "abbbbbbdbbbbbbba",
            "abbbbbbdabbbbbba",
            "abbbdbbdabbbbbba",
            "abbbbbbdabbbdbba",
            "abbbbbbdabbbbbba",
            "cccccccacccccccd",
            "dbbbbbbabbbbbbbd",
            "dbbbbbbabbbbbbbd",
            "dbbabbcdabbbbbbd",
            "dbbbbbbdabbbabbd",
            "dbbbbbbdabbbbbbd",
            "cccccccacccccccd",
            "abbbbbbdabbbbbba",
            "abbbabbdabbbbbba",
            "abbbbbbdabbbdbba",
        ],
        {
            "b": hex_rgba("#777c84"),  # neutral weathered stone
            "a": hex_rgba("#838890"),  # gentle top bevel highlight
            "c": hex_rgba("#676c74"),  # soft mortar / seam
            "d": hex_rgba("#6d727b"),  # subtle stone shadow grain
        },
    ),
    "terrain_crystal_soil.png": (
        [
            "bbbbbbabbbbbbccb",
            "bbcbbaabbbbbbbcb",
            "bbccbbbbbbdbbbbb",
            "bbbbbbbbbbbbbbab",
            "abbbbbbcbbbbbaab",
            "aabbbbccbbbbbbbb",
            "bbbbbbbbbbebbbbb",
            "bbbbdbbbbbbbbbcb",
            "bbbbbbbbabbbbccb",
            "bbcbbbbaabbbbbbb",
            "bbccbbbbbbbbdbbb",
            "bbbbbbabbbbbbbbb",
            "bbbbbaabbbbcbbbb",
            "bfbbbbbbbbccbbbb",
            "bbbbbbdbbbbbbbab",
            "bbccbbbbbbbbbaab",
        ],
        {
            "b": hex_rgba("#5c5272"),  # muted amethyst soil
            "a": hex_rgba("#675d7f"),  # soft violet highlight
            "c": hex_rgba("#504664"),  # deep twilight shadow
            "d": hex_rgba("#6e658a"),  # subtle mineral grain
            "e": hex_rgba("#8778a8"),  # faint crystal dust speck
            "f": hex_rgba("#7688a6"),  # faint cool glint speck
        },
    ),
    "terrain_deep_slate.png": (
        [
            "bbbbbccbbbbbbbbb",
            "bbbbccbbbbbbabbb",
            "bbbccbbbbbbaabbb",
            "bbccbbbbbbabbbbb",
            "bccbbbbbbbbbbbcb",
            "ccbbbbbbbbbbbccb",
            "bbbbbbabbbbbccbb",
            "bbbbbaabbbbccbbb",
            "bbbbdbbbbbccbbbb",
            "bbbbbbbbbccbbbbb",
            "abbbbbbbccbbbbbb",
            "aabbbbbccbbbbbbb",
            "bbbbbbccbbbbbbab",
            "bbbbbccbbbbbbaab",
            "bbbbccbbbbdbbbbb",
            "bbbccbbbbbbbbbbb",
        ],
        {
            "b": hex_rgba("#3b4150"),  # deep slate basalt
            "a": hex_rgba("#464d5e"),  # soft ridge sheen
            "c": hex_rgba("#323745"),  # slate strata shadow
            "d": hex_rgba("#4e586d"),  # faint mineral fleck
        },
    ),
}


# ==============================================================================
# 2. TREES (7 FULL + 7 DEPLETED STUMPS)
# Symbols:
#   o = canopy dark outline, d = canopy deep shadow, m = canopy mid/base,
#   l = canopy highlight, h = canopy bright tip/blossom accent
#   O = bark dark outline, k = bark shadow, t = bark mid, p = bark highlight/dash,
#   r = cut wood inner ring (stumps), s = ground shadow
# ==============================================================================

TREE_TEMPLATES: Dict[str, List[str]] = {
    # Aspen: tall slender graceful birch/aspen silhouette
    "aspen": [
        "......oooo......",
        ".....olhmlo.....",
        "....olhlmmlo....",
        "....olmmlmmo....",
        "...olhlmmmdmo...",
        "...olmmmmmdmo...",
        "...ommlmmddmo...",
        "...ommmmddmdo...",
        "....ommmdddo....",
        ".....ooOooo.....",
        "......OktO......",
        "......OptO......",
        "......OtkO......",
        ".....sOptOs.....",
        "....ssOkkOss....",
        ".....ssssss.....",
    ],
    # Cherry: wide billowy sakura blossom crown + curved dark trunk + drifting petal
    "cherry": [
        "....oooooooo....",
        "..oolhhllmmloo..",
        ".olhhlhllmmmlmo.",
        ".olhllllmmmmlmo.",
        "olhhllmmlmmmdmmo",
        "ollllmmmlmmmddmo",
        "omllmmmmmmddddmo",
        ".ommmddmdddddmo.",
        "..ooooodddoooo..",
        ".....oOkkOo.h...",
        "......OktO......",
        "......OtkO......",
        ".....OktkO......",
        "....sOktkkOs....",
        "...ssOOkkOOss...",
        "....ssssssss....",
    ],
    # Oak: sturdy broad classic multi-lobed canopy + thick gnarled roots
    "oak": [
        "....oooooooo....",
        "...olhllmmmlo...",
        "..olhlmmmmmmlo..",
        ".olhllmmlmmmdmo.",
        ".olllmmmmmmddmo.",
        "ollmmmmmmmmmddmo",
        "omlmmmdmmmmmddmo",
        "ommmmdddmmmdddmo",
        ".ommmddmmddddmo.",
        "..ooooddddoooo..",
        ".....OktpkO.....",
        ".....OktkkO.....",
        ".....OktkkO.....",
        "....OkptkkkO....",
        "...sOOkkkkOOs...",
        "....ssssssss....",
    ],
    # Maple: flared jagged autumn star-lobed silhouette
    "maple": [
        ".......oo.......",
        "......olho......",
        "...oo.olmo.oo...",
        "..olhoolmoolmo..",
        ".olhhlmllmmdmmo.",
        "..ollhmmmmmdmo..",
        ".olllmmmmmdddmo.",
        "ollmmmmmmddddmmo",
        "..oommmddddmoo..",
        "....ooOkkOoo....",
        "......OktO......",
        "......OptO......",
        ".....OktkO......",
        "....sOktkkOs....",
        "...ssOOkkOOss...",
        "....ssssssss....",
    ],
    # Hickory: tall majestic tiered oval canopy + shaggy furrowed bark
    "hickory": [
        ".....oooooo.....",
        "....olhlmmlo....",
        "...olhllmmmdo...",
        "....omlmmmmo....",
        "..oolhlmmmdloo..",
        ".olhllmmmmmdmmo.",
        ".ollmmmmmmmddmo.",
        "..ommmdddmmmmo..",
        ".ommmddddddmdmo.",
        "..ooooddddoooo..",
        "......OptO......",
        ".....OktpkO.....",
        ".....OktkkO.....",
        "....sOptkkOs....",
        "...ssOOkkOOss...",
        "....ssssssss....",
    ],
    # Purpleheart: exotic tropical tiered canopy + sleek violet-plum trunk
    "purpleheart": [
        ".....oooooo.....",
        "...oolhlllmoo...",
        "..olhhlhllmmmo..",
        ".olhllmmllmmmdo.",
        "olllmmmmmlmmmddo",
        "omlmmmddmmmmdddo",
        ".ommmddddddddmo.",
        "..ooooodddoooo..",
        ".....ooOktO.....",
        "......OktO......",
        "......OptO......",
        "......OktO......",
        ".....OktkO......",
        "....sOktkkOs....",
        "...ssOOkkOOss...",
        "....ssssssss....",
    ],
    # Ebony: dramatic dark jagged spire canopy + jet-black gnarled trunk
    "ebony": [
        ".......oo.......",
        "......olho......",
        ".....olhmlo.....",
        "....olllmdmo....",
        "...olhmmmddmo...",
        "....ommmddmo....",
        "..oollmmmddmoo..",
        ".olhmmmmddddmmo.",
        "..ommmdddddmdo..",
        ".ommmddddddddmo.",
        "..ooooOOOOoooo..",
        "......OptO......",
        ".....OktpkO.....",
        "....sOktkkOs....",
        "...ssOOkkOOss...",
        "....ssssssss....",
    ],
}

# Three varied cute stump-with-sprout templates for depleted trees
STUMP_TEMPLATES: Dict[str, List[str]] = {
    "slender": [
        "................",
        "................",
        "................",
        "................",
        "................",
        "........oo......",
        ".......olho.....",
        "......o.mo......",
        ".....ol.o.......",
        "......ooO.......",
        ".....OrrrO......",
        ".....OtkpO......",
        ".....OptkO......",
        "....sOtkkOs.....",
        "...ssOOkkOOss...",
        "....ssssssss....",
    ],
    "broad": [
        "................",
        "................",
        "................",
        "................",
        "................",
        "................",
        ".........oo.....",
        ".....oo.olho....",
        "....olho.mo.....",
        ".....omo.o......",
        "....OrrrrrO.....",
        "....OktpkpO.....",
        "....OktkkkO.....",
        "...sOktkkkOs....",
        "..ssOOkkkkOOss..",
        "...ssssssssss...",
    ],
    "gnarled": [
        "................",
        "................",
        "................",
        "................",
        "................",
        "......oo........",
        ".....olho.......",
        "......omoo......",
        ".......olho.....",
        "....OrrOmoO.....",
        "....OrrrrrO.....",
        "....OptkkkO.....",
        "....OktpkpO.....",
        "...sOktkkkOs....",
        "..ssOOkkkkOOss..",
        "...ssssssssss...",
    ],
}

TREE_SPECS = [
    (
        "aspen",
        "slender",
        {
            "o": hex_rgba("#273517"),
            "d": hex_rgba("#6e8b2e"),
            "m": hex_rgba("#9dbb3e"),
            "l": hex_rgba("#c8df56"),
            "h": hex_rgba("#ebf486"),
            "O": hex_rgba("#383a3f"),
            "k": hex_rgba("#9ea3a8"),  # pale birch shadow
            "t": hex_rgba("#d8dcd8"),  # pale birch bark
            "p": hex_rgba("#4c4e54"),  # birch horizontal dark lenticel
            "r": hex_rgba("#e8d9a8"),  # pale creamy aspen cut wood
            "s": SHADOW,
        },
    ),
    (
        "cherry",
        "broad",
        {
            "o": hex_rgba("#4e1c30"),
            "d": hex_rgba("#c4587e"),
            "m": hex_rgba("#ee8eb0"),
            "l": hex_rgba("#ffb8d0"),
            "h": hex_rgba("#ffe8f1"),
            "O": hex_rgba("#271112"),
            "k": hex_rgba("#4d2224"),
            "t": hex_rgba("#6e3232"),
            "p": hex_rgba("#8e4a44"),
            "r": hex_rgba("#d6967a"),
            "s": SHADOW,
        },
    ),
    (
        "oak",
        "broad",
        {
            "o": hex_rgba("#162e19"),
            "d": hex_rgba("#2a5e2f"),
            "m": hex_rgba("#42883e"),
            "l": hex_rgba("#6ab34e"),
            "h": hex_rgba("#9dd46c"),
            "O": hex_rgba("#26180f"),
            "k": hex_rgba("#523620"),
            "t": hex_rgba("#764e2e"),
            "p": hex_rgba("#966942"),
            "r": hex_rgba("#cfa776"),
            "s": SHADOW,
        },
    ),
    (
        "maple",
        "gnarled",
        {
            "o": hex_rgba("#421410"),
            "d": hex_rgba("#a6281c"),
            "m": hex_rgba("#dc5120"),
            "l": hex_rgba("#f4892a"),
            "h": hex_rgba("#ffcb54"),
            "O": hex_rgba("#2b201b"),
            "k": hex_rgba("#564137"),
            "t": hex_rgba("#755b4d"),
            "p": hex_rgba("#947766"),
            "r": hex_rgba("#ddb886"),
            "s": SHADOW,
        },
    ),
    (
        "hickory",
        "gnarled",
        {
            "o": hex_rgba("#262512"),
            "d": hex_rgba("#5a5d25"),
            "m": hex_rgba("#848534"),
            "l": hex_rgba("#b2a648"),
            "h": hex_rgba("#d9c868"),
            "O": hex_rgba("#241b12"),
            "k": hex_rgba("#4f3d29"),
            "t": hex_rgba("#6e563b"),
            "p": hex_rgba("#8e7250"),
            "r": hex_rgba("#c8a26a"),
            "s": SHADOW,
        },
    ),
    (
        "purpleheart",
        "broad",
        {
            "o": hex_rgba("#260f33"),
            "d": hex_rgba("#5e2478"),
            "m": hex_rgba("#8c38ab"),
            "l": hex_rgba("#bc64d6"),
            "h": hex_rgba("#e4a6f7"),
            "O": hex_rgba("#210d24"),
            "k": hex_rgba("#4a1f4f"),
            "t": hex_rgba("#6d3072"),
            "p": hex_rgba("#924a96"),
            "r": hex_rgba("#a848b8"),  # iconic purple heartwood ring!
            "s": SHADOW,
        },
    ),
    (
        "ebony",
        "gnarled",
        {
            "o": hex_rgba("#0d1520"),
            "d": hex_rgba("#183244"),
            "m": hex_rgba("#245266"),
            "l": hex_rgba("#3b7c8e"),
            "h": hex_rgba("#6cb8c4"),
            "O": hex_rgba("#09090d"),
            "k": hex_rgba("#1a1c24"),
            "t": hex_rgba("#2b2e3a"),
            "p": hex_rgba("#44495a"),
            "r": hex_rgba("#3a3d4a"),  # dark ebony heartwood
            "s": SHADOW,
        },
    ),
]


# ==============================================================================
# 3. GEMS (7 FULL CRYSTAL CLUSTERS + 7 DEPLETED CRYSTAL BEDS)
# Symbols:
#   o = crystal dark outline, d = deep facet, m = base crystal, l = bright facet,
#   w = specular white glint
#   R = rock outline, r = rock dark, g = rock mid, G = rock light, s = ground shadow
# ==============================================================================

GEM_TEMPLATES: Dict[str, List[str]] = {
    # Amethyst: classic tall triple-spire geode cluster
    "amethyst": [
        ".......oo.......",
        "......olwo......",
        ".....olmmlo.....",
        ".....olmdmo.....",
        "..oo.olmdmo.oo..",
        ".olwo.lmdm.olmo.",
        ".olmlolmdmolmdo.",
        "..olmlmmdmlmdo..",
        "..ommlmmdmmmdo..",
        ".RRommdmmddmoRR.",
        "RGgRommdmddoRgGR",
        "RgggrRooooRrgggR",
        "RrggggrrrrggggrR",
        ".sRrrggggggrrRs.",
        "..ssRRRRRRRRss..",
        "....ssssssss....",
    ],
    # Garnet: sharp angular faceted dodecahedron crystal cluster bursting from basalt
    "garnet": [
        "......oo........",
        ".....olwo...oo..",
        "....olwmdo.olwo.",
        "..oo.lmmdoolmdo.",
        ".olwolmmmdomddo.",
        ".olmlmddmmomddo.",
        "..olmmddmmmdmdo.",
        ".ooommdmmmdmdoo.",
        "olwmmddmmmddmmdo",
        "RGoomdddddddmoGR",
        "RgggrRoooddoRggR",
        "RgggrrRooooRrgrR",
        "RrggggrrrrrgggrR",
        ".sRrrggggggrrRs.",
        "..ssRRRRRRRRss..",
        "....ssssssss....",
    ],
    # Aquamarine: sleek angled hexagonal crystal pillars
    "aquamarine": [
        ".........oo.....",
        "........olwo....",
        "....oo.olmmlo...",
        "...olwo.lmdmo...",
        "...olmlolmdmo...",
        "....olmlmmdo.oo.",
        "....ommlmmdoolwo",
        ".oo.ommdmdmolmdo",
        "olwommddmdmmmdo.",
        "olmmmdmmddmmmdo.",
        "RGoommdddmddooGR",
        "RgggrRoooooRgggR",
        "RrggggrrrrggggrR",
        ".sRrrggggggrrRs.",
        "..ssRRRRRRRRss..",
        "....ssssssss....",
    ],
    # Topaz: bold wide fanning amber crystal spires
    "topaz": [
        "......oooo......",
        ".....olwwmo.....",
        "....olllmmdo....",
        ".ooo.olmmmd.ooo.",
        "olwmo.lmmd.olmdo",
        "olmmlolmdmolmmdo",
        ".olmmlmmdmlmmddo",
        ".ommmlmmdmmmddo.",
        "..ommdmmddddmdo.",
        ".RRomdmmddddoRR.",
        "RGgrRoodddooRggR",
        "RgggrrRooooRrggR",
        "RrggggrrrrggggrR",
        ".sRrrggggggrrRs.",
        "..ssRRRRRRRRss..",
        "....ssssssss....",
    ],
    # Chrysoberyl: sharp cat's-eye V-twin crystal blades
    "chrysoberyl": [
        "..oo........oo..",
        ".olwo......olwo.",
        ".olmlo....olmlo.",
        "..olmlo..olmdo..",
        "..omlmloolmdmo..",
        "...omlmwlmmmdo..",
        "...ommmwlmmddo..",
        "....ommdmmddo...",
        "...ooommdmdooo..",
        "..olwomddddmlmo.",
        ".RGommdmddddoGR.",
        "RgggrRoooooRgggR",
        "RrggggrrrrggggrR",
        ".sRrrggggggrrRs.",
        "..ssRRRRRRRRss..",
        "....ssssssss....",
    ],
    # Ruby: regal 4-spire scarlet crown cluster
    "ruby": [
        ".....oo..oo.....",
        "....olwoolwo....",
        "....olmlolmo....",
        "..oo.lmdolmd.oo.",
        ".olwolmdmlmdolmo",
        ".olmlmmdmmmdmmdo",
        "..olmmmdmmmddmdo",
        "..ommmddmmmdddo.",
        "..ommdmmddddmdo.",
        ".RRomdmmddddoRR.",
        "RGgrRooodddoRggR",
        "RgggrrRooooRrggR",
        "RrggggrrrrggggrR",
        ".sRrrggggggrrRs.",
        "..ssRRRRRRRRss..",
        "....ssssssss....",
    ],
    # Diamond: iconic brilliant octahedral starburst crystal cluster
    "diamond": [
        ".......oo.......",
        "......owwo......",
        ".....owlmlo.....",
        "....owllmdmo....",
        "..oo.ollmdm.oo..",
        ".owlo.lmmd.olmo.",
        ".ollmolmdmolmdo.",
        "..olllmmdmlmdo..",
        "..ommlmmdmmmdo..",
        ".RRommdmmddmoRR.",
        "RGgRommdmddoRgGR",
        "RgggrRooooRrgggR",
        "RrggggrrrrggggrR",
        ".sRrrggggggrrRs.",
        "..ssRRRRRRRRss..",
        "....ssssssss....",
    ],
}

GEM_DEPLETED_TEMPLATES: List[List[str]] = [
    [
        "................",
        "................",
        "................",
        "................",
        "................",
        "................",
        "................",
        ".......oo.......",
        "......olwo..oo..",
        "...oo.omdo.olmo.",
        "..RGooRddRRoomGR",
        ".RggggrRRrrggggR",
        ".RrggggrrrggggrR",
        "..sRrrgggggrrRs.",
        "...ssRRRRRRRss..",
        ".....sssssss....",
    ],
    [
        "................",
        "................",
        "................",
        "................",
        "................",
        "................",
        "................",
        ".....oo.........",
        "....olwo...oo...",
        "....omdo..olwo..",
        ".RGRRoomRRoomGGR",
        "RggggrRrrRrggggR",
        "RrggggrrrrggggrR",
        ".sRrrggggggrrRs.",
        "..ssRRRRRRRRss..",
        "....ssssssss....",
    ],
    [
        "................",
        "................",
        "................",
        "................",
        "................",
        "................",
        "................",
        "........oo......",
        "...oo..olwo.....",
        "..olmo.omdo.oo..",
        ".RGoomRRdoRomGR.",
        "RggggrrRRrrggggR",
        "RrggggrrrrggggrR",
        ".sRrrggggggrrRs.",
        "..ssRRRRRRRRss..",
        "....ssssssss....",
    ],
]

GEM_SPECS = [
    (
        "amethyst",
        0,
        {
            "o": hex_rgba("#27113b"),
            "d": hex_rgba("#64289c"),
            "m": hex_rgba("#9c4ce0"),
            "l": hex_rgba("#cf8eff"),
            "w": hex_rgba("#f9eeff"),
            "R": hex_rgba("#22212b"),
            "r": hex_rgba("#444354"),
            "g": hex_rgba("#656478"),
            "G": hex_rgba("#87869c"),
            "s": SHADOW,
        },
    ),
    (
        "garnet",
        1,
        {
            "o": hex_rgba("#300912"),
            "d": hex_rgba("#7c1428"),
            "m": hex_rgba("#b8223d"),
            "l": hex_rgba("#e85870"),
            "w": hex_rgba("#ffdbe2"),
            "R": hex_rgba("#1e1b22"),
            "r": hex_rgba("#3f3a44"),
            "g": hex_rgba("#5d5763"),
            "G": hex_rgba("#7a7382"),
            "s": SHADOW,
        },
    ),
    (
        "aquamarine",
        2,
        {
            "o": hex_rgba("#0d2c36"),
            "d": hex_rgba("#1d7b8c"),
            "m": hex_rgba("#3ec4cf"),
            "l": hex_rgba("#8ef0f2"),
            "w": hex_rgba("#ecffff"),
            "R": hex_rgba("#242b33"),
            "r": hex_rgba("#4b5561"),
            "g": hex_rgba("#6d7987"),
            "G": hex_rgba("#919eab"),
            "s": SHADOW,
        },
    ),
    (
        "topaz",
        0,
        {
            "o": hex_rgba("#3b1e08"),
            "d": hex_rgba("#b05a10"),
            "m": hex_rgba("#e8941e"),
            "l": hex_rgba("#ffd252"),
            "w": hex_rgba("#fff8d6"),
            "R": hex_rgba("#2b231e"),
            "r": hex_rgba("#54463d"),
            "g": hex_rgba("#78665a"),
            "G": hex_rgba("#9a877a"),
            "s": SHADOW,
        },
    ),
    (
        "chrysoberyl",
        1,
        {
            "o": hex_rgba("#1c2b08"),
            "d": hex_rgba("#5c8512"),
            "m": hex_rgba("#a2d424"),
            "l": hex_rgba("#d9f760"),
            "w": hex_rgba("#f8ffcf"),
            "R": hex_rgba("#21261e"),
            "r": hex_rgba("#454d40"),
            "g": hex_rgba("#636e5c"),
            "G": hex_rgba("#828f79"),
            "s": SHADOW,
        },
    ),
    (
        "ruby",
        2,
        {
            "o": hex_rgba("#380614"),
            "d": hex_rgba("#a10d2c"),
            "m": hex_rgba("#e82048"),
            "l": hex_rgba("#ff6b8b"),
            "w": hex_rgba("#ffeef2"),
            "R": hex_rgba("#1c1b22"),
            "r": hex_rgba("#3c3b47"),
            "g": hex_rgba("#585766"),
            "G": hex_rgba("#767587"),
            "s": SHADOW,
        },
    ),
    (
        "diamond",
        0,
        {
            "o": hex_rgba("#1a2b44"),
            "d": hex_rgba("#66a6d8"),
            "m": hex_rgba("#a8e2ff"),
            "l": hex_rgba("#dcf7ff"),
            "w": hex_rgba("#ffffff"),
            "R": hex_rgba("#151926"),
            "r": hex_rgba("#2f374f"),
            "g": hex_rgba("#4b5775"),
            "G": hex_rgba("#6d7c9e"),
            "s": SHADOW,
        },
    ),
]


# ==============================================================================
# 4. ORES (7 FULL BOULDERS + 7 DEPLETED HOLLOWED ROCKS)
# Symbols:
#   R = rock outline, r = rock dark shadow, g = rock base, G = rock highlight,
#   d = ore dark/deep, m = ore mid, l = ore bright sheen, w = specular glint,
#   a = secondary accent metallic glint (e.g. iridescent peacock/rust), s = shadow,
#   c = hollowed cavity shadow (for depleted)
# ==============================================================================

ORE_TEMPLATES: Dict[str, List[str]] = {
    # Galena: blocky granite boulder studded with crisp cubic silver-lead crystals
    "galena": [
        "................",
        "....RRRRRRR.....",
        "...RGGgggggRR...",
        "..RGglwmgGgggR..",
        ".RGgglmddgggggR.",
        ".RglwmgddgglwgR.",
        "RGglmddggGglmdgR",
        "RggddddggggdddgR",
        "RgggggglwmggrgrR",
        "RgrgggglmddgggrR",
        "RrgglwgddddggrrR",
        "RrrgmddgggggrrrR",
        ".RrrrgggggrrrrR.",
        ".sRRRRRRRRRRRRs.",
        "..ssssssssssss..",
        "................",
    ],
    # Gold: craggy boulder laced with rich gleaming gold veins & nuggets
    "gold": [
        "................",
        "......RRRRR.....",
        "...RRRGGgggRR...",
        "..RGggglwggggR..",
        ".RGggglwmdggggR.",
        ".RggglmdgglwmgR.",
        "RGggwmdgglmmddgR",
        "RgggddgglmddggrR",
        "RgggggggmddgggrR",
        "RgrglwggddgglwgR",
        "RrgglmddggggmddR",
        "RrrgdddggggrrrrR",
        ".RrrrrggggrrrrR.",
        ".sRRRRRRRRRRRRs.",
        "..ssssssssssss..",
        "................",
    ],
    # Chalcopyrite: angular jagged rock with brassy copper + iridescent peacock teal
    "chalcopyrite": [
        "................",
        ".....RRRRRR.....",
        "...RRGGggggRR...",
        "..RGggglaggggR..",
        ".RGggglwmdggggR.",
        ".RggglmddglwagR.",
        "RGggwmdgglmmddgR",
        "RggaddgglmddggrR",
        "RgggggggmddgggrR",
        "RgrglaggddgglagR",
        "RrgglmddggggmddR",
        "RrrgdddggggrrrrR",
        ".RrrrrggggrrrrR.",
        ".sRRRRRRRRRRRRs.",
        "..ssssssssssss..",
        "................",
    ],
    # Hematite: jagged dark boulder sliced with metallic steel-crimson bands
    "hematite": [
        "................",
        "....RRRRRR......",
        "...RGGggggRRR...",
        "..RGgggglwgggR..",
        ".RGgggalwmdgggR.",
        ".RggglmddgggggR.",
        "RGggwmdgggalwggR",
        "RggaddggglmdggrR",
        "RggggggglmdgggrR",
        "RgrgawggddgggrrR",
        "RrgglmdggggagrrR",
        "RrrgddggggmdrrrR",
        ".RrrrrggggrrrrR.",
        ".sRRRRRRRRRRRRs.",
        "..ssssssssssss..",
        "................",
    ],
    # Ilmenite: sleek angular slate boulder with dark titanium-violet streaks
    "ilmenite": [
        "................",
        "......RRRRR.....",
        "...RRRGGgggRR...",
        "..RGggglwagggR..",
        ".RGggglwmdggggR.",
        ".RggggdddgglwgR.",
        "RGgglwgggglmddgR",
        "RggalmddggmddgrR",
        "RgggdddggaddggrR",
        "RgrgggglwgggggrR",
        "RrggggalmddggrrR",
        "RrrggggdddggrrrR",
        ".RrrrrggggrrrrR.",
        ".sRRRRRRRRRRRRs.",
        "..ssssssssssss..",
        "................",
    ],
    # Wolframite: heavy craggy terraced boulder with thick tabular tungsten veins
    "wolframite": [
        "................",
        "...RRRRRRRRR....",
        "..RGGgggggggRR..",
        ".RGgglwmdgggggR.",
        ".RggglmmddggggR.",
        "RGggggdddgglwmgR",
        "RggggggggglmmddR",
        "RgglwmdggggdddgR",
        "RgglmmddggggggrR",
        "RgrgdddgglwmdgrR",
        "RrggggggglmmddrR",
        "RrrgggggggddrrrR",
        ".RrrrrggggrrrrR.",
        ".sRRRRRRRRRRRRs.",
        "..ssssssssssss..",
        "................",
    ],
    # Chromite: sharp volcanic obsidian spire-boulder with mirror-chrome streaks
    "chromite": [
        "................",
        "......RRRR......",
        "....RRGGggRR....",
        "...RGgglwgggR...",
        "..RGggwmdggggR..",
        ".RGggwmdgglwggR.",
        ".RggaddggwmdggR.",
        "RGggggggwmdgggrR",
        "RgglwggaddggggrR",
        "RggwmdgggglwggrR",
        "RrggddgggwmdgrrR",
        "RrrggggggddgrrrR",
        ".RrrrrggggrrrrR.",
        ".sRRRRRRRRRRRRs.",
        "..ssssssssssss..",
        "................",
    ],
}

ORE_DEPLETED_TEMPLATES: List[List[str]] = [
    [
        "................",
        "................",
        "................",
        "................",
        "................",
        "................",
        "....RRR..RRR....",
        "...RGgrRRgGGR...",
        "..RGgcrccrgGgR..",
        ".RGgccmlccrgggrR",
        ".RggcrccccrgggrR",
        ".RrrggrrrrgrrrrR",
        "..RrrrgggggrrrR.",
        "..sRRRRRRRRRRs..",
        "...ssssssssss...",
        "................",
    ],
    [
        "................",
        "................",
        "................",
        "................",
        "................",
        "................",
        ".....RRRRRR.....",
        "...RRGgrrgGRR...",
        "..RGgcrccrcggR..",
        ".RGgcccclmrggrR.",
        ".RggcrccccrgggrR",
        ".RrrggrrrrgrrrrR",
        "..RrrrgggggrrrR.",
        "..sRRRRRRRRRRs..",
        "...ssssssssss...",
        "................",
    ],
    [
        "................",
        "................",
        "................",
        "................",
        "................",
        "................",
        "...RRRR..RRRR...",
        "..RGggrRRrgGGR..",
        ".RGgccrcccgggrR.",
        ".RggclmcccrmggrR",
        ".RggcrccccrgggrR",
        ".RrrggrrrrgrrrrR",
        "..RrrrgggggrrrR.",
        "..sRRRRRRRRRRs..",
        "...ssssssssss...",
        "................",
    ],
]

ORE_SPECS = [
    (
        "galena",
        0,
        {
            "R": hex_rgba("#22252c"),
            "r": hex_rgba("#4c515c"),
            "g": hex_rgba("#6d7380"),
            "G": hex_rgba("#8e94a3"),
            "c": hex_rgba("#2f333c"),
            "d": hex_rgba("#6b798c"),
            "m": hex_rgba("#a8b8cc"),
            "l": hex_rgba("#d8e4f2"),
            "w": hex_rgba("#ffffff"),
            "a": hex_rgba("#90a4bd"),
            "s": SHADOW,
        },
    ),
    (
        "gold",
        1,
        {
            "R": hex_rgba("#24201c"),
            "r": hex_rgba("#4d463e"),
            "g": hex_rgba("#6e655b"),
            "G": hex_rgba("#8f8478"),
            "c": hex_rgba("#302b26"),
            "d": hex_rgba("#a86c10"),
            "m": hex_rgba("#e5a822"),
            "l": hex_rgba("#ffd954"),
            "w": hex_rgba("#fff9cc"),
            "a": hex_rgba("#f0be30"),
            "s": SHADOW,
        },
    ),
    (
        "chalcopyrite",
        2,
        {
            "R": hex_rgba("#261e1a"),
            "r": hex_rgba("#52423a"),
            "g": hex_rgba("#756156"),
            "G": hex_rgba("#968073"),
            "c": hex_rgba("#332924"),
            "d": hex_rgba("#8f481f"),
            "m": hex_rgba("#cf7a38"),
            "l": hex_rgba("#f2b063"),
            "w": hex_rgba("#ffebc2"),
            "a": hex_rgba("#4cb0a2"),  # iridescent peacock chalcopyrite sheen!
            "s": SHADOW,
        },
    ),
    (
        "hematite",
        0,
        {
            "R": hex_rgba("#1e1a1d"),
            "r": hex_rgba("#403a40"),
            "g": hex_rgba("#5c545c"),
            "G": hex_rgba("#7a707a"),
            "c": hex_rgba("#292429"),
            "d": hex_rgba("#4f2329"),
            "m": hex_rgba("#8c3b42"),
            "l": hex_rgba("#b8b2be"),
            "w": hex_rgba("#f2e8eb"),
            "a": hex_rgba("#c94646"),  # crimson iron oxide sheen
            "s": SHADOW,
        },
    ),
    (
        "ilmenite",
        1,
        {
            "R": hex_rgba("#1b1b26"),
            "r": hex_rgba("#3c3d4f"),
            "g": hex_rgba("#585a70"),
            "G": hex_rgba("#777a94"),
            "c": hex_rgba("#262736"),
            "d": hex_rgba("#2e2a47"),
            "m": hex_rgba("#5a5285"),
            "l": hex_rgba("#928bc2"),
            "w": hex_rgba("#e2e0ff"),
            "a": hex_rgba("#7769b8"),  # titanium-violet sheen
            "s": SHADOW,
        },
    ),
    (
        "wolframite",
        2,
        {
            "R": hex_rgba("#1e1c18"),
            "r": hex_rgba("#423d35"),
            "g": hex_rgba("#615a4f"),
            "G": hex_rgba("#80786a"),
            "c": hex_rgba("#2b2722"),
            "d": hex_rgba("#4a3a26"),
            "m": hex_rgba("#876e4c"),
            "l": hex_rgba("#c4ab82"),
            "w": hex_rgba("#f5ebd6"),
            "a": hex_rgba("#a88b5e"),
            "s": SHADOW,
        },
    ),
    (
        "chromite",
        0,
        {
            "R": hex_rgba("#11131a"),
            "r": hex_rgba("#282c38"),
            "g": hex_rgba("#3f4554"),
            "G": hex_rgba("#5b6375"),
            "c": hex_rgba("#191c24"),
            "d": hex_rgba("#4d596b"),
            "m": hex_rgba("#9fb0c4"),
            "l": hex_rgba("#e6f2ff"),
            "w": hex_rgba("#ffffff"),
            "a": hex_rgba("#738aa6"),
            "s": SHADOW,
        },
    ),
]


# ==============================================================================
# 5. ITEMS (42 TOTAL)
#   - 21 Raw items: 7 logs, 7 uncut gem shards, 7 rough ore nuggets
#   - 7 Planks: stacked milled timber planks
#   - 7 Cut & Polished Gems: faceted jewelry-cut gemstones
#   - 7 Refined Ores: gleaming beveled metallic ingots
# ==============================================================================

# 5A. Raw Wood Log (diagonal felled log with visible cut ring end!)
RAW_LOG_TEMPLATE: List[str] = [
    "................",
    "................",
    ".........oooo...",
    ".......oopppoo..",
    "......optttttpo.",
    ".....opttktttko.",
    "....optttkttkoO.",
    "...opttktktooerO",
    "..opttkttkoerrrO",
    "..otktttkoerwrrO",
    "..oktttkoorrrrrO",
    "...okkkooorrrro.",
    "....ooo...oooo..",
    "................",
    "................",
    "................",
]

# 5B. Planks (two neat stacked milled lumber boards with wood grain & end grain)
PLANK_TEMPLATE: List[str] = [
    "................",
    "................",
    "......oooooo....",
    "....oolllllloo..",
    "..oollhllllhllo.",
    ".ollhllhllllmmo.",
    ".ommmmmmmmmmddeO",
    ".oddddddddddeeeO",
    "..ooooooooodeeO.",
    ".olllllhlllooo..",
    ".ollhllllhllmmo.",
    ".ommmmmmmmmmddeO",
    ".oddddddddddeeeO",
    "..oooooooooooo..",
    "................",
    "................",
]

WOOD_ITEM_PALETTES: Dict[str, Dict[str, RGBA]] = {
    "aspen": {
        # Log bark + cut end
        "o": hex_rgba("#303338"),
        "O": hex_rgba("#303338"),
        "p": hex_rgba("#eef0ec"),
        "t": hex_rgba("#d2d6d0"),
        "k": hex_rgba("#52565c"),  # birch lenticels
        "e": hex_rgba("#cbb884"),
        "r": hex_rgba("#eadba8"),
        "w": hex_rgba("#fff6d4"),
        # Plank milled colors
        "h": hex_rgba("#fff7d9"),
        "l": hex_rgba("#eedfa8"),
        "m": hex_rgba("#d4be7d"),
        "d": hex_rgba("#ae9659"),
    },
    "cherry": {
        "o": hex_rgba("#291013"),
        "O": hex_rgba("#291013"),
        "p": hex_rgba("#914a46"),
        "t": hex_rgba("#6d3030"),
        "k": hex_rgba("#4a1d1f"),
        "e": hex_rgba("#b86b56"),
        "r": hex_rgba("#df957c"),
        "w": hex_rgba("#f7c2ab"),
        "h": hex_rgba("#f5baa2"),
        "l": hex_rgba("#d9856c"),
        "m": hex_rgba("#b85d4b"),
        "d": hex_rgba("#8c3d32"),
    },
    "oak": {
        "o": hex_rgba("#24170d"),
        "O": hex_rgba("#24170d"),
        "p": hex_rgba("#996a42"),
        "t": hex_rgba("#764e2e"),
        "k": hex_rgba("#52341d"),
        "e": hex_rgba("#b08654"),
        "r": hex_rgba("#d4ab74"),
        "w": hex_rgba("#ebd0a0"),
        "h": hex_rgba("#ebd09c"),
        "l": hex_rgba("#cfa468"),
        "m": hex_rgba("#ad8047"),
        "d": hex_rgba("#825c2e"),
    },
    "maple": {
        "o": hex_rgba("#2b1b12"),
        "O": hex_rgba("#2b1b12"),
        "p": hex_rgba("#9c785c"),
        "t": hex_rgba("#785842"),
        "k": hex_rgba("#543b2a"),
        "e": hex_rgba("#c98a4a"),
        "r": hex_rgba("#ebb068"),
        "w": hex_rgba("#ffd899"),
        "h": hex_rgba("#ffd58c"),
        "l": hex_rgba("#eba652"),
        "m": hex_rgba("#c77d32"),
        "d": hex_rgba("#99581e"),
    },
    "hickory": {
        "o": hex_rgba("#211910"),
        "O": hex_rgba("#211910"),
        "p": hex_rgba("#8f7450"),
        "t": hex_rgba("#6c5437"),
        "k": hex_rgba("#4a3822"),
        "e": hex_rgba("#9c7c48"),
        "r": hex_rgba("#c2a165"),
        "w": hex_rgba("#e0c489"),
        "h": hex_rgba("#dbc07f"),
        "l": hex_rgba("#b59454"),
        "m": hex_rgba("#8f7038"),
        "d": hex_rgba("#694f24"),
    },
    "purpleheart": {
        "o": hex_rgba("#220c29"),
        "O": hex_rgba("#220c29"),
        "p": hex_rgba("#964a9c"),
        "t": hex_rgba("#6e2e75"),
        "k": hex_rgba("#4a1b52"),
        "e": hex_rgba("#8e349e"),
        "r": hex_rgba("#ba55cc"),
        "w": hex_rgba("#e499f2"),
        "h": hex_rgba("#e094f0"),
        "l": hex_rgba("#b34ec7"),
        "m": hex_rgba("#87309c"),
        "d": hex_rgba("#5e1d70"),
    },
    "ebony": {
        "o": hex_rgba("#090a0f"),
        "O": hex_rgba("#090a0f"),
        "p": hex_rgba("#4c5163"),
        "t": hex_rgba("#2d313d"),
        "k": hex_rgba("#181a24"),
        "e": hex_rgba("#2a2f3b"),
        "r": hex_rgba("#434a5c"),
        "w": hex_rgba("#6b768f"),
        "h": hex_rgba("#6a748a"),
        "l": hex_rgba("#485063"),
        "m": hex_rgba("#2f3442"),
        "d": hex_rgba("#1b1e29"),
    },
}

# 5C. Raw Gems (3 varied jagged uncut crystal shard silhouettes)
RAW_GEM_TEMPLATES: List[List[str]] = [
    [
        "................",
        "........oo......",
        ".......olwo.....",
        "......olmmlo....",
        ".....ollmmdo....",
        "....olllmmdmo...",
        "...oollmmdmdo...",
        "..olwllmmdmdo...",
        "..ollmmmdmdmo...",
        "..ommmmddddo....",
        "...Rmmddddo.....",
        "...RrddddR......",
        "....RRrrR.......",
        ".....RRR........",
        "................",
        "................",
    ],
    [
        "................",
        "................",
        ".....oo.........",
        "....olwo...oo...",
        "....olmlo.olmo..",
        "...olllmoolmdo..",
        "...ollmmdmmdmo..",
        "..oolmmmdmddo...",
        ".olwlmmdmmddo...",
        ".olmmmdmdddo....",
        "..Rmmdddddo.....",
        "..RrrddddR......",
        "...RRrrrR.......",
        ".....RRR........",
        "................",
        "................",
    ],
    [
        "................",
        ".......oo.......",
        "......olwo......",
        ".....olmmlo.....",
        "....olllmmdo....",
        "...olllmmmdmo...",
        "...ollmmmdmdo...",
        "..oolmmmdmddoo..",
        "..olwmmmddddmo..",
        "...ommmdddddo...",
        "...RmmddddoR....",
        "....RrdddRR.....",
        ".....RRRR.......",
        "................",
        "................",
        "................",
    ],
]

# 5D. Polished & Cut Gems (crisp geometric faceted jewelry cuts with sparkles!)
POLISHED_GEM_TEMPLATES: Dict[str, List[str]] = {
    # Octagon Emerald Step-Cut with bright top table, dark bevel facets & sparkle
    "octagon": [
        "................",
        "..w.............",
        ".www.oooooo.....",
        "..w.olllllmo....",
        "...olwllmmmdo...",
        "...olwllllmdo...",
        "...olllllmmdo...",
        "...olllmmmmdo...",
        "...omlmmmdddo...",
        "...ommmlddddo...",
        "...omdmlddddo...",
        "....oddddddo....",
        ".....oooooo.....",
        "................",
        "................",
        "................",
    ],
    # Regal Cushion / Lozenge Brilliant-Cut with crisp star facets & sparkle
    "cushion": [
        "................",
        ".......oo...w...",
        "......olmo.www..",
        ".....olllmo.w...",
        "....olwllmdo....",
        "...olwlllmmdo...",
        "..olllllmmmmdo..",
        "..omllmmmmmddo..",
        "...ommmmmlmdo...",
        "....ommmlddo....",
        ".....omlddo.....",
        "......oddo......",
        ".......oo.......",
        "................",
        "................",
        "................",
    ],
    # Elongated Hexagonal Marquis-Cut with sharp prism facets
    "hexagon": [
        "................",
        ".......oo.......",
        "......olwo......",
        ".....olwlmo.....",
        "....olwllmdo....",
        "...olllllmmdo...",
        "...olllmmmdmo...",
        "...omllmmmmdo...",
        "...ommmmmlmdo...",
        "....ommmlddo....",
        ".....omlddo.....",
        "......oddo......",
        ".......oo.......",
        "................",
        "................",
        "................",
    ],
    # Oval Cat's-Eye Faceted Gem with dazzling diagonal chatoyant streak
    "catseye": [
        "................",
        "......oooo......",
        "....oolllmoo....",
        "...olllwllmmo...",
        "..olllwwllmdmo..",
        "..ollwwllmmddo..",
        "..olwwllmmmddo..",
        "..owwllmmmmddo..",
        "..omllmmmmlmdo..",
        "...ommmmmlmdo...",
        "....oomddddo....",
        "......oooo......",
        "................",
        "................",
        "................",
        "................",
    ],
    # Iconic Classic Brilliant Diamond Cut (crown + pointed pavilion + sparkle)
    "diamond": [
        "................",
        "..w.............",
        ".www.oooooooo...",
        "..w.olwllllmmo..",
        "...olwllwllmmmo.",
        "..oolllwllmmmmoo",
        "..olllllllllmmmo",
        "...omllmmmmdddo.",
        "....omlmmmdddo..",
        ".....ommmdddo...",
        "......ommddo....",
        ".......omdo.....",
        "........oo......",
        "................",
        "................",
        "................",
    ],
}

GEM_CUT_MAP: Dict[str, str] = {
    "amethyst": "octagon",
    "garnet": "cushion",
    "aquamarine": "hexagon",
    "topaz": "octagon",
    "chrysoberyl": "catseye",
    "ruby": "cushion",
    "diamond": "diamond",
}

# 5E. Raw Ore Nuggets (3 chunky jagged rock-with-metal silhouettes)
RAW_ORE_TEMPLATES: List[List[str]] = [
    [
        "................",
        "................",
        ".....RRRRRR.....",
        "...RRGGggggRR...",
        "..RGgglwgggggR..",
        ".RGgglmdggggggR.",
        ".RgggmddgglwggR.",
        ".RggggggglmdggR.",
        ".RgrglwggmddgrR.",
        "..RgglmdgggrrR..",
        "..RrrdddggrrrR..",
        "...RRrrrrrrRR...",
        ".....RRRRRR.....",
        "................",
        "................",
        "................",
    ],
    [
        "................",
        "................",
        "......RRRRR.....",
        "....RRGGgggRR...",
        "...RGgglwagggR..",
        "..RGgglmdgggggR.",
        ".RGggmddggglwgR.",
        ".RgggggggglmdgR.",
        ".RgrgawgggmddrR.",
        "..RrglmdgggrrR..",
        "...RrrddggrrR...",
        "....RRrrrrRR....",
        "......RRRR......",
        "................",
        "................",
        "................",
    ],
    [
        "................",
        "................",
        "....RRRRRRR.....",
        "...RGGgggggRR...",
        "..RGgglwmdgggR..",
        ".RGgglmmddggggR.",
        ".RggggdddgglwgR.",
        ".RgglwgggglmdgR.",
        ".RgglmdgggmddrR.",
        "..RrdddggggrrR..",
        "..RrrgggggrrrR..",
        "...RRrrrrrrRR...",
        ".....RRRRRR.....",
        "................",
        "................",
        "................",
    ],
]

# 5F. Refined Ore Ingot (crisp beveled trapezoidal isometric metal bar!)
# Symbols: o = dark outline, w = white specular sheen, l = bright top bevel,
#          m = front face mid metal, d = dark shaded side face, s = edge crease
INGOT_TEMPLATE: List[str] = [
    "................",
    "................",
    "................",
    ".......oooooo...",
    "......olwwlllo..",
    ".....olwwllllmo.",
    "....olwlllllmmdo",
    "...olwlllllmdddo",
    "..olllllllmddddo",
    ".osssssssmdddddo",
    ".ommmmmmmddddddo",
    ".ommmmmmddddddo.",
    "..ooooooodddoo..",
    "........oooo....",
    "................",
    "................",
]

INGOT_PALETTES: Dict[str, Dict[str, RGBA]] = {
    "galena": {
        "o": hex_rgba("#1c202b"),
        "d": hex_rgba("#525e70"),
        "s": hex_rgba("#6a788c"),
        "m": hex_rgba("#8796ad"),
        "l": hex_rgba("#b9c7db"),
        "w": hex_rgba("#edf4ff"),
    },
    "gold": {
        "o": hex_rgba("#3b2106"),
        "d": hex_rgba("#a8660c"),
        "s": hex_rgba("#cf8914"),
        "m": hex_rgba("#eba91e"),
        "l": hex_rgba("#ffdc52"),
        "w": hex_rgba("#fffbe0"),
    },
    "chalcopyrite": {
        "o": hex_rgba("#30160b"),
        "d": hex_rgba("#8c3e18"),
        "s": hex_rgba("#b35a27"),
        "m": hex_rgba("#d97b38"),
        "l": hex_rgba("#f7b76f"),
        "w": hex_rgba("#fff0d4"),
    },
    "hematite": {
        "o": hex_rgba("#1f1317"),
        "d": hex_rgba("#5c2d36"),
        "s": hex_rgba("#7d454f"),
        "m": hex_rgba("#9c6872"),
        "l": hex_rgba("#d1b4ba"),
        "w": hex_rgba("#ffeff2"),
    },
    "ilmenite": {
        "o": hex_rgba("#17132b"),
        "d": hex_rgba("#3f356e"),
        "s": hex_rgba("#594e94"),
        "m": hex_rgba("#766bb0"),
        "l": hex_rgba("#b0a8e6"),
        "w": hex_rgba("#f2f0ff"),
    },
    "wolframite": {
        "o": hex_rgba("#211a10"),
        "d": hex_rgba("#54432a"),
        "s": hex_rgba("#755f3e"),
        "m": hex_rgba("#967c54"),
        "l": hex_rgba("#cfb68a"),
        "w": hex_rgba("#fcf3de"),
    },
    "chromite": {
        "o": hex_rgba("#0d1017"),
        "d": hex_rgba("#354052"),
        "s": hex_rgba("#5e708a"),
        "m": hex_rgba("#a4bad4"),
        "l": hex_rgba("#eaf4ff"),
        "w": hex_rgba("#ffffff"),
    },
}


def generate_all() -> List[Path]:
    generated: List[Path] = []

    # 1. Terrain (5)
    for filename, (grid, palette) in TERRAIN_TEMPLATES.items():
        img = render_grid(grid, palette)
        generated.append(save_sprite("Terrain", filename, img))

    # 2. Trees (7 full + 7 depleted)
    for name, stump_kind, palette in TREE_SPECS:
        full_img = render_grid(TREE_TEMPLATES[name], palette)
        generated.append(save_sprite("Resources", f"res_{name}.png", full_img))

        stump_img = render_grid(STUMP_TEMPLATES[stump_kind], palette)
        generated.append(save_sprite("Resources", f"res_{name}_depleted.png", stump_img))

    # 3. Gems (7 full + 7 depleted)
    for name, dep_idx, palette in GEM_SPECS:
        full_img = render_grid(GEM_TEMPLATES[name], palette)
        generated.append(save_sprite("Resources", f"res_{name}.png", full_img))

        dep_img = render_grid(GEM_DEPLETED_TEMPLATES[dep_idx], palette)
        generated.append(save_sprite("Resources", f"res_{name}_depleted.png", dep_img))

    # 4. Ores (7 full + 7 depleted)
    for name, dep_idx, palette in ORE_SPECS:
        full_img = render_grid(ORE_TEMPLATES[name], palette)
        generated.append(save_sprite("Resources", f"res_{name}.png", full_img))

        dep_img = render_grid(ORE_DEPLETED_TEMPLATES[dep_idx], palette)
        generated.append(save_sprite("Resources", f"res_{name}_depleted.png", dep_img))

    # 5. Items: Woods (7 raw + 7 planks)
    for name, _, _ in TREE_SPECS:
        pal = WOOD_ITEM_PALETTES[name]
        raw_img = render_grid(RAW_LOG_TEMPLATE, pal)
        generated.append(save_sprite("Items", f"raw_{name}.png", raw_img))

        plank_img = render_grid(PLANK_TEMPLATE, pal)
        generated.append(save_sprite("Items", f"plank_{name}.png", plank_img))

    # 6. Items: Gems (7 raw + 7 polished)
    for idx, (name, _, pal) in enumerate(GEM_SPECS):
        raw_img = render_grid(RAW_GEM_TEMPLATES[idx % len(RAW_GEM_TEMPLATES)], pal)
        generated.append(save_sprite("Items", f"raw_{name}.png", raw_img))

        cut_kind = GEM_CUT_MAP[name]
        pol_img = render_grid(POLISHED_GEM_TEMPLATES[cut_kind], pal)
        generated.append(save_sprite("Items", f"polished_{name}.png", pol_img))

    # 7. Items: Ores (7 raw + 7 refined ingots)
    for idx, (name, _, pal) in enumerate(ORE_SPECS):
        raw_img = render_grid(RAW_ORE_TEMPLATES[idx % len(RAW_ORE_TEMPLATES)], pal)
        generated.append(save_sprite("Items", f"raw_{name}.png", raw_img))

        ingot_img = render_grid(INGOT_TEMPLATE, INGOT_PALETTES[name])
        generated.append(save_sprite("Items", f"refined_{name}.png", ingot_img))

    return generated


def verify_all(paths: List[Path]) -> None:
    expected_count = 5 + 21 * 2 + 42  # 89
    assert len(paths) == expected_count, f"Expected {expected_count} sprites, got {len(paths)}"
    guids = set()
    for png_path in paths:
        assert png_path.exists(), f"Missing PNG: {png_path}"
        meta_path = png_path.with_suffix(".png.meta")
        assert meta_path.exists(), f"Missing meta: {meta_path}"
        with Image.open(png_path) as im:
            assert im.size == (16, 16), f"{png_path} size {im.size} != (16, 16)"
            assert im.mode == "RGBA", f"{png_path} mode {im.mode} != RGBA"
        meta_text = meta_path.read_text(encoding="utf-8")
        for needle in (
            "textureType: 8",
            "spriteMode: 1",
            "spritePixelsToUnits: 16",
            "filterMode: 0",
            "textureCompression: 0",
        ):
            assert needle in meta_text, f"{meta_path} missing {needle!r}"
        guid_line = [ln for ln in meta_text.splitlines() if ln.startswith("guid: ")][0]
        guid = guid_line.split("guid: ", 1)[1].strip()
        assert len(guid) == 32 and all(c in "0123456789abcdef" for c in guid), f"Bad guid {guid}"
        assert guid not in guids, f"Duplicate guid {guid}"
        guids.add(guid)
    print(f"Verified {len(paths)} PNGs (all 16x16 RGBA) and {len(paths)} unique Unity .png.meta files.")


if __name__ == "__main__":
    out = generate_all()
    verify_all(out)
    sys.exit(0)
