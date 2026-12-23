#!/usr/bin/env python3
"""
Procedural 16x16 Industrial Pixel Art Sprite Generator for PixelFactoryUnity.

Generates crisp 16x16 RGBA pixel art PNGs and deterministic Unity .png.meta files for:
- All 13 Machines (including _f1 conveyor animation frames, bridge entry/span/exit,
  and _active frames for processors and harvesters) under Assets/Resources/Sprites/Machines/
- All 6 UI sprites under Assets/Resources/Sprites/UI/

All directional sprites are authored facing NORTH (top of image, y=0) by default
so Unity Z-rotation (North=0, East=-90, South=180, West=90) aligns consistently.
"""

import hashlib
import os
from pathlib import Path
from typing import Dict, List, Tuple
from PIL import Image

# Project paths
SCRIPT_DIR = Path(__file__).resolve().parent
PROJECT_ROOT = SCRIPT_DIR.parent
SPRITES_ROOT = PROJECT_ROOT / "Assets" / "Resources" / "Sprites"
MACHINES_DIR = SPRITES_ROOT / "Machines"
UI_DIR = SPRITES_ROOT / "UI"

RGBA = Tuple[int, int, int, int]


def hx(hex_str: str, alpha: int = 255) -> RGBA:
    """Convert '#RRGGBB' (or '#RRGGBBAA') hex string to RGBA tuple."""
    s = hex_str.lstrip("#")
    if len(s) == 8:
        return (int(s[0:2], 16), int(s[2:4], 16), int(s[4:6], 16), int(s[6:8], 16))
    return (int(s[0:2], 16), int(s[2:4], 16), int(s[4:6], 16), alpha)


# ---------------------------------------------------------------------------
# Shared Industrial Pixel Art Palette
# ---------------------------------------------------------------------------
T = (0, 0, 0, 0)  # Transparent
SHAD = (14, 16, 24, 128)  # Drop shadow for elevated bridge span

# Core Neutrals & Steel
OUT = hx("#171923")       # Deep industrial outline
INK = hx("#232736")       # Dark recessed shadow
RUB_D = hx("#262b38")     # Belt rubber dark
RUB_M = hx("#33394a")     # Belt rubber mid
RUB_L = hx("#454e63")     # Belt tread highlight

STL_DD = hx("#343b4a")    # Darkest steel
STL_D = hx("#495368")     # Dark steel
STL_M = hx("#6e7b94")     # Mid steel
STL_L = hx("#9aa8c2")     # Light steel
STL_H = hx("#cfd9eb")     # Steel specular highlight
WHITE = hx("#ffffff")     # Pure glint

# Directional Chevron / Hazard Yellow
YLW_D = hx("#b56c12")
YLW_M = hx("#eba923")
YLW_L = hx("#ffdb52")
YLW_H = hx("#fff4a8")

# Splitter Teal-Steel
TEL_DD = hx("#163942")
TEL_D = hx("#215866")
TEL_M = hx("#328396")
TEL_L = hx("#54b3c7")
TEL_G = hx("#8ef7ff")

# Combiner Copper-Steel
COP_DD = hx("#4d2214")
COP_D = hx("#7a3922")
COP_M = hx("#b35b36")
COP_L = hx("#e08b53")
COP_G = hx("#ffd085")

# Sawmill Timber
WOD_DD = hx("#3d2212")
WOD_D = hx("#633920")
WOD_M = hx("#8f5732")
WOD_L = hx("#bd7c4d")
WOD_H = hx("#dea573")

# Polisher Cyan Crystal / Lens
CYN_DD = hx("#123c54")
CYN_D = hx("#1e6b8f")
CYN_M = hx("#33a5cf")
CYN_L = hx("#6cdcf7")
CYN_H = hx("#d4fbff")

# Refiner Furnace / Molten
FUR_D = hx("#3d2a2d")
FUR_M = hx("#5c4448")
FUR_L = hx("#7d6468")
MLT_D = hx("#8a1e16")
MLT_M = hx("#d94418")
MLT_L = hx("#ff8824")
MLT_H = hx("#ffe054")
MLT_C = hx("#fff8c7")

# Drill Construction Yellow
DRL_D = hx("#8c5c0e")
DRL_M = hx("#cf911b")
DRL_L = hx("#f7c63b")
DRL_H = hx("#fff094")

# Forestry Sawblade Green
GRN_DD = hx("#1c3827")
GRN_D = hx("#2b593c")
GRN_M = hx("#438259")
GRN_L = hx("#6bb080")

# Robotic Arm Industrial Orange
ORG_DD = hx("#57200b")
ORG_D = hx("#8f3915")
ORG_M = hx("#d45d22")
ORG_L = hx("#f78b40")
ORG_H = hx("#ffc78a")

# Storage Brass Vault
BRS_DD = hx("#473211")
BRS_D = hx("#785721")
BRS_M = hx("#b38836")
BRS_L = hx("#e0b958")
BRS_H = hx("#fae396")

# Status LEDs
LED_OFF = hx("#2b3640")
LED_GRN = hx("#4dff64")
LED_GRN_H = hx("#c7ffd0")
LED_RED = hx("#ff4a4a")
LED_AMB = hx("#ffbb2e")


# ---------------------------------------------------------------------------
# Canvas Helper
# ---------------------------------------------------------------------------
class Canvas16:
    """Crisp 16x16 pixel buffer with helper drawing primitives."""

    def __init__(self) -> None:
        self.px: List[List[RGBA]] = [[T for _ in range(16)] for _ in range(16)]

    def set(self, x: int, y: int, color: RGBA) -> None:
        if 0 <= x < 16 and 0 <= y < 16:
            self.px[y][x] = color

    def get(self, x: int, y: int) -> RGBA:
        if 0 <= x < 16 and 0 <= y < 16:
            return self.px[y][x]
        return T

    def rect(self, x0: int, y0: int, x1: int, y1: int, color: RGBA) -> None:
        for y in range(y0, y1 + 1):
            for x in range(x0, x1 + 1):
                self.set(x, y, color)

    def hline(self, x0: int, x1: int, y: int, color: RGBA) -> None:
        for x in range(x0, x1 + 1):
            self.set(x, y, color)

    def vline(self, x: int, y0: int, y1: int, color: RGBA) -> None:
        for y in range(y0, y1 + 1):
            self.set(x, y, color)

    def box_outline(self, x0: int, y0: int, x1: int, y1: int, color: RGBA) -> None:
        self.hline(x0, x1, y0, color)
        self.hline(x0, x1, y1, color)
        self.vline(x0, y0, y1, color)
        self.vline(x1, y0, y1, color)

    def plot(self, coords: List[Tuple[int, int]], color: RGBA) -> None:
        for x, y in coords:
            self.set(x, y, color)

    def flip_x(self) -> "Canvas16":
        out = Canvas16()
        for y in range(16):
            for x in range(16):
                out.px[y][15 - x] = self.px[y][x]
        return out

    def to_image(self) -> Image.Image:
        img = Image.new("RGBA", (16, 16), T)
        flat = [self.px[y][x] for y in range(16) for x in range(16)]
        img.putdata(flat)
        return img


def draw_pattern(rows: List[str], palette: Dict[str, RGBA]) -> Canvas16:
    """Build a 16x16 Canvas16 from 16 strings of length 16."""
    assert len(rows) == 16, f"Expected 16 rows, got {len(rows)}"
    c = Canvas16()
    for y, row in enumerate(rows):
        assert len(row) == 16, f"Row {y} length {len(row)} != 16"
        for x, ch in enumerate(row):
            c.set(x, y, palette[ch])
    return c


# ---------------------------------------------------------------------------
# Shared Industrial Building Blocks
# ---------------------------------------------------------------------------
def draw_north_output_chute(c: Canvas16, accent_mid: RGBA = YLW_M, accent_hi: RGBA = YLW_L) -> None:
    """Consistent North (top) output port aligned at x=4..11, y=0..2."""
    c.hline(4, 11, 0, OUT)
    c.set(4, 1, OUT)
    c.set(11, 1, OUT)
    c.hline(5, 10, 1, STL_D)
    c.hline(5, 10, 2, STL_M)
    c.set(5, 1, STL_L)
    c.set(10, 1, STL_DD)
    # Tiny upward chevron indicator at chute mouth
    c.set(7, 1, accent_hi)
    c.set(8, 1, accent_hi)
    c.set(6, 2, accent_mid)
    c.set(9, 2, accent_mid)


def draw_south_input_chute(c: Canvas16) -> None:
    """Consistent South (bottom) input hopper aligned at x=4..11, y=13..15."""
    c.hline(4, 11, 15, OUT)
    c.set(4, 14, OUT)
    c.set(11, 14, OUT)
    c.hline(5, 10, 14, RUB_D)
    c.hline(6, 9, 14, RUB_M)
    c.hline(5, 10, 13, STL_D)
    c.set(5, 13, STL_M)
    c.set(10, 13, STL_DD)


def draw_chassis(
    c: Canvas16,
    dark: RGBA,
    mid: RGBA,
    light: RGBA,
    hi: RGBA,
    y0: int = 2,
    y1: int = 14,
    x0: int = 1,
    x1: int = 14,
) -> None:
    """Rounded-corner beveled industrial machine housing."""
    c.rect(x0 + 1, y0, x1 - 1, y1, OUT)
    c.rect(x0, y0 + 1, x1, y1 - 1, OUT)
    c.rect(x0 + 1, y0 + 1, x1 - 1, y1 - 1, mid)
    # Bevel lighting (top-left bright, bottom-right shaded)
    c.hline(x0 + 2, x1 - 2, y0 + 1, light)
    c.vline(x0 + 1, y0 + 2, y1 - 2, light)
    c.set(x0 + 1, y0 + 1, hi)
    c.hline(x0 + 2, x1 - 1, y1 - 1, dark)
    c.vline(x1 - 1, y0 + 2, y1 - 1, dark)
    # Corner rivets
    c.set(x0 + 2, y0 + 2, dark)
    c.set(x1 - 2, y0 + 2, dark)
    c.set(x0 + 2, y1 - 2, dark)
    c.set(x1 - 2, y1 - 2, dark)


# ---------------------------------------------------------------------------
# 1. CONVEYORS (6 machine types -> 13 PNGs)
# ---------------------------------------------------------------------------
def make_conveyor_normal(frame: int) -> Canvas16:
    """Steel rails, dark rubber belt treads, bright North-pointing yellow-amber chevrons."""
    c = Canvas16()
    shift = 0 if frame == 0 else -2  # Shift North (upward) on frame 1

    # Outer outline and steel rails (x=1..2 and x=13..14)
    c.vline(1, 0, 15, OUT)
    c.vline(14, 0, 15, OUT)
    for y in range(16):
        # Subtle riveted rail texture
        rail_l = STL_H if (y % 4 == 1) else (STL_L if (y % 4 == 2) else STL_M)
        rail_r = STL_M if (y % 4 == 1) else (STL_D if (y % 4 == 2) else STL_DD)
        c.set(2, y, rail_l)
        c.set(13, y, rail_r)
        if y % 4 == 0:
            c.set(2, y, STL_D)
            c.set(13, y, OUT)

    # Dark belt surface with inner rail shadows
    for y in range(16):
        tread_phase = (y - shift) % 4
        belt_col = RUB_L if tread_phase == 0 else (RUB_M if tread_phase == 1 else RUB_D)
        c.hline(3, 12, y, belt_col)
        c.set(3, y, INK)
        c.set(12, y, INK)

    # Two repeating North-pointing chevrons spaced 8px apart
    for base_y in (3, 11):
        cy = (base_y + shift) % 16
        # Tip at (7..8, cy), arms stepping down-left and down-right
        for dx, dy, col in [
            (0, 0, YLW_H),
            (1, 0, YLW_H),
            (-1, 1, YLW_L),
            (0, 1, YLW_M),
            (1, 1, YLW_M),
            (2, 1, YLW_L),
            (-2, 2, YLW_M),
            (-1, 2, YLW_D),
            (2, 2, YLW_D),
            (3, 2, YLW_M),
        ]:
            c.set(7 + dx, (cy + dy) % 16, col)

    return c


def make_conveyor_splitter(frame: int) -> Canvas16:
    """Teal-steel splitter housing: 1 South input -> 3 glowing outputs (West, North, East)."""
    c = Canvas16()
    tip = WHITE if frame == 1 else TEL_G
    body = YLW_H if frame == 1 else YLW_L
    base = YLW_L if frame == 1 else YLW_M
    off = 1 if frame == 1 else 0

    # Belt bed extending to all 4 edges (aligned at 3..12)
    c.rect(3, 0, 12, 15, RUB_D)
    c.rect(0, 3, 15, 12, RUB_D)

    # Port side rails at all 4 edges so adjacent belts connect cleanly
    c.vline(1, 0, 2, OUT)
    c.vline(14, 0, 2, OUT)
    c.vline(2, 0, 2, STL_L)
    c.vline(13, 0, 2, STL_D)
    c.vline(1, 13, 15, OUT)
    c.vline(14, 13, 15, OUT)
    c.vline(2, 13, 15, STL_L)
    c.vline(13, 13, 15, STL_D)
    c.hline(0, 2, 1, OUT)
    c.hline(0, 2, 14, OUT)
    c.hline(0, 2, 2, STL_L)
    c.hline(0, 2, 13, STL_D)
    c.hline(13, 15, 1, OUT)
    c.hline(13, 15, 14, OUT)
    c.hline(13, 15, 2, STL_L)
    c.hline(13, 15, 13, STL_D)

    # Belt tread bars inside the 4 stubs
    for y in (0, 1, 14, 15):
        c.hline(4, 11, y, RUB_M if (y + frame) % 2 == 0 else RUB_D)
    for x in (0, 1, 14, 15):
        c.vline(x, 4, 11, RUB_M if (x + frame) % 2 == 0 else RUB_D)

    # Teal-steel central splitter housing
    c.rect(3, 2, 12, 13, OUT)
    c.rect(2, 3, 13, 12, OUT)
    c.rect(3, 3, 12, 12, TEL_M)
    c.hline(4, 11, 3, TEL_L)
    c.vline(3, 4, 11, TEL_L)
    c.hline(4, 12, 12, TEL_D)
    c.vline(12, 4, 12, TEL_D)
    for rx, ry in [(3, 3), (12, 3), (3, 12), (12, 12)]:
        c.set(rx, ry, TEL_DD)

    # Dark recessed routing chamber
    c.rect(5, 5, 10, 10, TEL_DD)
    c.rect(6, 6, 9, 9, INK)

    # Glowing central distributor core
    c.rect(7, 7, 8, 8, TEL_G if frame == 1 else TEL_L)
    if frame == 1:
        c.set(7, 7, WHITE)

    # Crisp North output triangle arrow (pointing UP)
    ny = 1 - off
    c.plot([(7, ny), (8, ny)], tip)
    c.plot([(6, ny + 1), (7, ny + 1), (8, ny + 1), (9, ny + 1)], body)
    c.plot([(5, ny + 2), (6, ny + 2), (9, ny + 2), (10, ny + 2)], base)

    # Crisp West output triangle arrow (pointing LEFT)
    wx = 1 - off
    c.plot([(wx, 7), (wx, 8)], tip)
    c.plot([(wx + 1, 6), (wx + 1, 7), (wx + 1, 8), (wx + 1, 9)], body)
    c.plot([(wx + 2, 5), (wx + 2, 6), (wx + 2, 9), (wx + 2, 10)], base)

    # Crisp East output triangle arrow (pointing RIGHT)
    ex = 14 + off
    c.plot([(ex, 7), (ex, 8)], tip)
    c.plot([(ex - 1, 6), (ex - 1, 7), (ex - 1, 8), (ex - 1, 9)], body)
    c.plot([(ex - 2, 5), (ex - 2, 6), (ex - 2, 9), (ex - 2, 10)], base)

    # South input slot indicator
    c.hline(6, 9, 13, RUB_L if frame == 0 else RUB_M)
    c.hline(6, 9, 12, TEL_DD)
    c.plot([(7, 11), (8, 11)], TEL_L)

    return c


def make_conveyor_combiner(frame: int) -> Canvas16:
    """Copper-steel combiner housing: 3 inputs (West, South, East) -> 1 North output."""
    c = Canvas16()
    off = 1 if frame == 1 else 0
    in_tip = WHITE if frame == 1 else COP_G
    in_body = YLW_H if frame == 1 else COP_G
    in_base = COP_L
    out_tip = WHITE if frame == 1 else YLW_H
    out_body = YLW_H if frame == 1 else YLW_L

    # Belt bed on all 4 sides
    c.rect(3, 0, 12, 15, RUB_D)
    c.rect(0, 3, 15, 12, RUB_D)

    # Port side rails
    for x0, x1, y0, y1 in [(1, 1, 0, 2), (14, 14, 0, 2), (1, 1, 13, 15), (14, 14, 13, 15)]:
        c.rect(x0, y0, x1, y1, OUT)
    for x, col in [(2, STL_L), (13, STL_D)]:
        c.vline(x, 0, 2, col)
        c.vline(x, 13, 15, col)
    for y0 in (1, 14):
        c.hline(0, 2, y0, OUT)
        c.hline(13, 15, y0, OUT)
    c.hline(0, 2, 2, STL_L)
    c.hline(13, 15, 2, STL_L)
    c.hline(0, 2, 13, STL_D)
    c.hline(13, 15, 13, STL_D)

    # Belt stubs
    for y in (0, 1, 14, 15):
        c.hline(4, 11, y, RUB_M if (y + frame) % 2 == 0 else RUB_D)
    for x in (0, 1, 14, 15):
        c.vline(x, 4, 11, RUB_M if (x + frame) % 2 == 0 else RUB_D)

    # Copper-steel housing
    c.rect(3, 2, 12, 13, OUT)
    c.rect(2, 3, 13, 12, OUT)
    c.rect(3, 3, 12, 12, COP_M)
    c.hline(4, 11, 3, COP_L)
    c.vline(3, 4, 11, COP_L)
    c.hline(4, 12, 12, COP_D)
    c.vline(12, 4, 12, COP_D)
    for rx, ry in [(3, 3), (12, 3), (3, 12), (12, 12)]:
        c.set(rx, ry, COP_DD)

    # Dark central merge funnel
    c.rect(5, 5, 10, 10, COP_DD)
    c.rect(6, 5, 9, 9, INK)

    # Crisp West IN triangle (pointing RIGHT > into center)
    wx = 2 + off
    c.plot([(wx, 5), (wx, 6), (wx, 9), (wx, 10)], in_base)
    c.plot([(wx + 1, 6), (wx + 1, 7), (wx + 1, 8), (wx + 1, 9)], in_body)
    c.plot([(wx + 2, 7), (wx + 2, 8)], in_tip)

    # Crisp East IN triangle (pointing LEFT < into center)
    ex = 13 - off
    c.plot([(ex, 5), (ex, 6), (ex, 9), (ex, 10)], in_base)
    c.plot([(ex - 1, 6), (ex - 1, 7), (ex - 1, 8), (ex - 1, 9)], in_body)
    c.plot([(ex - 2, 7), (ex - 2, 8)], in_tip)

    # Crisp South IN triangle (pointing UP ^ into center)
    sy = 13 - off
    c.plot([(5, sy), (6, sy), (9, sy), (10, sy)], in_base)
    c.plot([(6, sy - 1), (7, sy - 1), (8, sy - 1), (9, sy - 1)], in_body)
    c.plot([(7, sy - 2), (8, sy - 2)], in_tip)

    # Bold North OUTPUT triangle arrow (pointing UP ^ out)
    ny = 1 - off
    c.plot([(7, ny), (8, ny)], out_tip)
    c.plot([(6, ny + 1), (7, ny + 1), (8, ny + 1), (9, ny + 1)], out_body)
    c.plot([(5, ny + 2), (6, ny + 2), (9, ny + 2), (10, ny + 2)], YLW_M)
    c.plot([(7, 6), (8, 6)], COP_G if frame == 1 else COP_M)

    return c


def make_conveyor_curve_left(frame: int) -> Canvas16:
    """Curved belt turning smoothly from South input (bottom) to West output (left)."""
    import math

    c = Canvas16()
    # Concentric arcs centered at (-0.5, 15.5) so r aligns with South x=1..14 and West y=1..14
    cx, cy = -0.5, 15.5
    for y in range(16):
        for x in range(16):
            dx = x - cx
            dy = cy - y
            r = (dx * dx + dy * dy) ** 0.5

            if r < 1.1:
                c.set(x, y, T)
            elif r < 2.2:
                c.set(x, y, OUT)
            elif r < 3.25:
                c.set(x, y, STL_L if (x + y) % 2 == 0 else STL_M)
            elif r < 4.0:
                c.set(x, y, INK)
            elif r < 12.15:
                ang = math.atan2(dy, dx)
                step = int((ang / (math.pi / 2.0)) * 8.0 - (0.5 if frame == 1 else 0.0))
                c.set(x, y, RUB_L if (step % 2 == 0) else RUB_D)
            elif r < 12.95:
                c.set(x, y, INK)
            elif r < 14.05:
                c.set(x, y, STL_H if (x + y) % 3 == 0 else (STL_L if y < 6 else STL_M))
            elif r < 15.15:
                c.set(x, y, OUT)
            else:
                c.set(x, y, T)

    # Guarantee exact edge-port alignment at y=15 (South) and x=0 (West)
    for x, col in [(1, OUT), (2, STL_L), (3, INK), (12, INK), (13, STL_D), (14, OUT)]:
        c.set(x, 15, col)
    for y, col in [(1, OUT), (2, STL_L), (3, INK), (12, INK), (13, STL_D), (14, OUT)]:
        c.set(0, y, col)
    # Clean inner South-West elbow corner block
    c.set(0, 15, T)
    c.set(1, 14, OUT)
    c.set(2, 13, STL_L)

    # Bold curved directional arrow following center radius r=8 from South -> West
    if frame == 0:
        c.plot([(7, 13), (8, 13), (7, 12), (8, 12)], YLW_D)
        c.plot([(7, 11), (8, 11), (6, 10), (7, 10), (6, 9), (7, 9)], YLW_M)
        c.plot([(5, 8), (6, 8), (4, 7), (5, 7), (4, 8)], YLW_L)
        # Arrowhead pointing West
        c.plot([(2, 7), (2, 8)], YLW_H)
        c.plot([(3, 6), (3, 7), (3, 8), (3, 9)], YLW_L)
        c.plot([(4, 5), (4, 6), (4, 9), (4, 10)], YLW_M)
    else:
        c.plot([(7, 12), (8, 12), (6, 11), (7, 11), (6, 10), (7, 10)], YLW_D)
        c.plot([(5, 9), (6, 9), (4, 8), (5, 8), (3, 7), (4, 7)], YLW_M)
        # Arrowhead shifted 1px West
        c.plot([(1, 7), (1, 8)], WHITE)
        c.plot([(2, 6), (2, 7), (2, 8), (2, 9)], YLW_H)
        c.plot([(3, 5), (3, 6), (3, 9), (3, 10)], YLW_L)

    return c


def make_conveyor_curve_right(frame: int) -> Canvas16:
    """Curved belt turning smoothly from South input (bottom) to East output (right)."""
    return make_conveyor_curve_left(frame).flip_x()


def make_conveyor_bridge_entry() -> Canvas16:
    """Ramp ascending North with heavy steel support pylons and hazard girders."""
    c = Canvas16()
    c.vline(0, 0, 8, SHAD)
    c.vline(15, 0, 8, SHAD)

    c.vline(1, 0, 15, OUT)
    c.vline(14, 0, 15, OUT)

    for y in range(16):
        if y <= 7:
            haz = YLW_M if (y % 3 == 1) else STL_L
            c.set(2, y, haz)
            c.set(3, y, STL_D)
            c.set(12, y, STL_DD)
            c.set(13, y, YLW_D if (y % 3 == 1) else STL_M)
        else:
            c.set(2, y, STL_L if y % 2 == 0 else STL_M)
            c.set(13, y, STL_D if y % 2 == 0 else STL_DD)

    c.plot([(0, 6), (0, 7), (15, 6), (15, 7)], OUT)
    c.plot([(1, 6), (1, 7)], STL_H)
    c.plot([(14, 6), (14, 7)], STL_M)

    for y in range(16):
        x0, x1 = (4, 11) if y <= 7 else (3, 12)
        if y <= 4:
            col = RUB_L if y % 2 == 0 else RUB_M
        elif y <= 10:
            col = RUB_M if y % 2 == 0 else RUB_D
        else:
            col = RUB_D if y % 2 == 0 else INK
        c.hline(x0, x1, y, col)

    c.hline(3, 12, 8, STL_L)
    c.hline(3, 12, 9, OUT)

    for base_y, tip_col, arm_col in [(2, YLW_H, YLW_L), (10, YLW_L, YLW_M)]:
        c.plot([(7, base_y), (8, base_y)], tip_col)
        c.plot([(6, base_y + 1), (7, base_y + 1), (8, base_y + 1), (9, base_y + 1)], arm_col)
        c.plot([(5, base_y + 2), (6, base_y + 2), (9, base_y + 2), (10, base_y + 2)], YLW_D)

    return c


def make_conveyor_bridge_span() -> Canvas16:
    """Elevated catwalk belt deck with steel truss side girders & outer drop shadow."""
    c = Canvas16()
    c.vline(0, 0, 15, SHAD)
    c.vline(15, 0, 15, SHAD)

    c.vline(1, 0, 15, OUT)
    c.vline(14, 0, 15, OUT)
    for y in range(16):
        brace = (y % 4 == 0) or (y % 4 == 2)
        c.set(2, y, STL_H if brace else STL_M)
        c.set(3, y, STL_D if brace else YLW_M)
        c.set(12, y, STL_DD if brace else YLW_D)
        c.set(13, y, STL_L if brace else STL_D)

    for y in range(16):
        col = RUB_L if (y % 3 == 0) else RUB_M
        c.hline(4, 11, y, col)
        c.set(4, y, INK)
        c.set(11, y, INK)

    for y in (0, 8):
        c.hline(4, 11, y, STL_D)

    for base_y in (2, 10):
        c.plot([(7, base_y), (8, base_y)], WHITE)
        c.plot([(6, base_y + 1), (7, base_y + 1), (8, base_y + 1), (9, base_y + 1)], YLW_H)
        c.plot([(5, base_y + 2), (6, base_y + 2), (9, base_y + 2), (10, base_y + 2)], YLW_M)

    return c


def make_conveyor_bridge_exit() -> Canvas16:
    """Ramp descending North from elevated South deck down to ground-level North exit."""
    c = Canvas16()
    c.vline(0, 7, 15, SHAD)
    c.vline(15, 7, 15, SHAD)

    c.vline(1, 0, 15, OUT)
    c.vline(14, 0, 15, OUT)

    for y in range(16):
        if y >= 8:
            haz = YLW_M if (y % 3 == 1) else STL_L
            c.set(2, y, haz)
            c.set(3, y, STL_D)
            c.set(12, y, STL_DD)
            c.set(13, y, YLW_D if (y % 3 == 1) else STL_M)
        else:
            c.set(2, y, STL_L if y % 2 == 0 else STL_M)
            c.set(13, y, STL_D if y % 2 == 0 else STL_DD)

    c.plot([(0, 8), (0, 9), (15, 8), (15, 9)], OUT)
    c.plot([(1, 8), (1, 9)], STL_H)
    c.plot([(14, 8), (14, 9)], STL_M)

    for y in range(16):
        x0, x1 = (4, 11) if y >= 8 else (3, 12)
        if y >= 11:
            col = RUB_L if y % 2 == 0 else RUB_M
        elif y >= 5:
            col = RUB_M if y % 2 == 0 else RUB_D
        else:
            col = RUB_D if y % 2 == 0 else INK
        c.hline(x0, x1, y, col)

    c.hline(3, 12, 7, OUT)
    c.hline(3, 12, 8, STL_L)

    for base_y, tip_col, arm_col in [(1, YLW_H, YLW_L), (10, YLW_L, YLW_M)]:
        c.plot([(7, base_y), (8, base_y)], tip_col)
        c.plot([(6, base_y + 1), (7, base_y + 1), (8, base_y + 1), (9, base_y + 1)], arm_col)
        c.plot([(5, base_y + 2), (6, base_y + 2), (9, base_y + 2), (10, base_y + 2)], YLW_D)

    return c


# ---------------------------------------------------------------------------
# 2. PROCESSORS (3 machine types -> 6 PNGs)
# ---------------------------------------------------------------------------
def make_sawmill(active: bool) -> Canvas16:
    """Timber-framed steel sawmill with visible spinning silver circular sawblade & wood chute."""
    c = Canvas16()
    draw_chassis(c, WOD_D, WOD_M, WOD_L, WOD_H, y0=2, y1=14, x0=1, x1=14)
    for bx, by in [(1, 2), (13, 2), (1, 13), (13, 13)]:
        c.rect(bx, by, bx + 1, by + 1, STL_D)
        c.set(bx, by, OUT)
    c.set(2, 3, STL_L)
    c.set(13, 3, STL_M)

    c.rect(3, 4, 12, 12, OUT)
    c.rect(4, 5, 11, 11, INK)
    c.vline(4, 5, 11, WOD_L)
    c.vline(5, 5, 11, WOD_H if active else WOD_M)
    c.vline(6, 5, 11, WOD_D)

    blade_core = [
        (8, 6), (9, 6), (10, 6),
        (7, 7), (8, 7), (9, 7), (10, 7), (11, 7),
        (7, 8), (8, 8), (9, 8), (10, 8), (11, 8),
        (7, 9), (8, 9), (9, 9), (10, 9), (11, 9),
        (8, 10), (9, 10), (10, 10),
    ]
    c.plot(blade_core, STL_L if active else STL_M)

    if not active:
        teeth = [(9, 5), (12, 8), (9, 11), (6, 8), (7, 6), (11, 6), (7, 10), (11, 10)]
        c.plot(teeth, STL_H)
        c.plot([(8, 7), (9, 7), (8, 8)], WHITE)
        c.plot([(10, 9), (10, 10)], STL_D)
    else:
        teeth = [(8, 5), (10, 5), (12, 7), (12, 9), (10, 11), (8, 11), (6, 7), (6, 9)]
        c.plot(teeth, WHITE)
        c.plot([(8, 7), (9, 6), (10, 7), (10, 8)], STL_H)
        c.plot([(7, 8), (8, 9)], WHITE)
        c.plot([(5, 6), (6, 5), (5, 10)], YLW_H)
        c.plot([(4, 7), (6, 11)], YLW_M)

    c.set(9, 8, OUT)
    c.set(9, 7, STL_D)

    c.set(2, 12, LED_GRN if active else LED_OFF)
    if active:
        c.set(2, 11, LED_GRN_H)

    draw_north_output_chute(c, WOD_L, YLW_L if active else WOD_H)
    draw_south_input_chute(c)
    return c


def make_polisher(active: bool) -> Canvas16:
    """Precision jewel-cutter bench with spinning cyan abrasive wheel & optical lens."""
    c = Canvas16()
    draw_chassis(c, STL_DD, STL_M, STL_L, STL_H, y0=2, y1=14, x0=1, x1=14)
    c.vline(2, 4, 12, CYN_D)
    c.vline(13, 4, 12, CYN_DD)

    c.rect(4, 4, 11, 12, OUT)
    c.rect(5, 5, 10, 11, INK)

    # Circular cyan abrasive wheel centered at (8..9, 8)
    wheel_rim = [
        (7, 5), (8, 5), (9, 5), (10, 5),
        (6, 6), (11, 6),
        (6, 7), (11, 7),
        (6, 8), (11, 8),
        (6, 9), (11, 9),
        (6, 10), (11, 10),
        (7, 11), (8, 11), (9, 11), (10, 11),
    ]
    wheel_inner = [
        (7, 6), (8, 6), (9, 6), (10, 6),
        (7, 7), (8, 7), (9, 7), (10, 7),
        (7, 8), (8, 8), (9, 8), (10, 8),
        (7, 9), (8, 9), (9, 9), (10, 9),
        (7, 10), (8, 10), (9, 10), (10, 10),
    ]
    c.plot(wheel_rim, CYN_M if active else CYN_D)
    c.plot(wheel_inner, CYN_L if active else CYN_M)

    if not active:
        c.plot([(7, 6), (8, 6), (7, 7)], CYN_H)
        c.plot([(9, 9), (10, 9), (10, 10)], CYN_DD)
        c.plot([(8, 8), (9, 8)], STL_H)
    else:
        # Crisp rotating faceted highlight ring + white gem sparkles
        c.plot([(8, 6), (9, 6), (10, 7), (10, 8), (7, 9), (7, 10)], CYN_H)
        c.plot([(8, 9), (9, 9), (7, 7)], CYN_D)
        c.plot([(8, 8), (9, 8)], WHITE)
        # Sharp optical sparkle glints around the rim
        c.plot([(11, 5), (5, 10), (10, 11)], WHITE)
        c.plot([(11, 6), (5, 9)], CYN_H)

    # Precision brass magnifying lens arm on upper-left with dark crisp outline
    c.plot([(2, 5), (3, 5)], BRS_L)
    c.set(2, 6, OUT)
    c.set(4, 5, OUT)
    c.plot([(3, 6), (4, 6)], CYN_H if active else CYN_L)
    c.plot([(3, 7), (4, 7)], OUT)

    c.set(13, 12, CYN_H if active else LED_OFF)
    if active:
        c.set(13, 11, CYN_L)

    draw_north_output_chute(c, CYN_M, CYN_H if active else CYN_L)
    draw_south_input_chute(c)
    return c


def make_refiner(active: bool) -> Canvas16:
    """Smelter furnace with glowing molten orange crucible & twin chimney vents."""
    c = Canvas16()
    draw_chassis(c, FUR_D, FUR_M, FUR_L, STL_L, y0=2, y1=14, x0=1, x1=14)

    for cx in (2, 12):
        c.rect(cx, 2, cx + 1, 4, OUT)
        c.set(cx, 3, STL_L)
        c.set(cx + 1, 3, STL_D)
        c.set(cx, 2, MLT_L if active else INK)
        c.set(cx + 1, 2, MLT_M if active else FUR_D)

    c.rect(3, 5, 12, 12, OUT)
    c.rect(4, 6, 11, 11, FUR_D)

    if not active:
        c.rect(5, 6, 10, 10, MLT_D)
        c.rect(6, 7, 9, 9, MLT_M)
        c.plot([(7, 8), (8, 8)], MLT_L)
        c.vline(6, 6, 10, OUT)
        c.vline(9, 6, 10, OUT)
    else:
        c.rect(4, 6, 11, 11, MLT_D)
        c.rect(5, 6, 10, 10, MLT_M)
        c.rect(6, 7, 9, 9, MLT_L)
        c.rect(7, 7, 8, 9, MLT_H)
        c.plot([(7, 8), (8, 8)], MLT_C)
        c.plot([(6, 6), (6, 10), (9, 6), (9, 10)], FUR_D)
        c.plot([(3, 7), (3, 8), (3, 9), (12, 7), (12, 8), (12, 9)], MLT_M)
        c.plot([(5, 11), (10, 11)], MLT_L)

    c.set(2, 11, MLT_H if active else LED_OFF)
    c.set(13, 11, MLT_L if active else LED_OFF)

    draw_north_output_chute(c, MLT_L, MLT_H if active else YLW_L)
    draw_south_input_chute(c)
    return c


# ---------------------------------------------------------------------------
# 3. HARVESTERS (3 machine types -> 6 PNGs)
# ---------------------------------------------------------------------------
def make_drill(active: bool) -> Canvas16:
    """Heavy industrial yellow-steel mining drill rig with spiral auger bit."""
    c = Canvas16()
    draw_chassis(c, DRL_D, DRL_M, DRL_L, DRL_H, y0=2, y1=14, x0=1, x1=14)

    for y in range(4, 13):
        c.set(2, y, OUT if y % 2 == 0 else DRL_H)
        c.set(13, y, OUT if y % 2 == 0 else DRL_M)

    c.rect(4, 4, 11, 13, OUT)
    c.rect(5, 5, 10, 12, INK)

    c.hline(4, 11, 4, STL_L)
    c.hline(4, 11, 5, STL_D)
    c.set(5, 4, STL_H)
    c.set(10, 4, STL_H)

    auger_rows = [
        (6, 5, 10),
        (7, 5, 10),
        (8, 6, 9),
        (9, 6, 9),
        (10, 6, 9),
        (11, 7, 8),
        (12, 7, 8),
    ]
    phase = 1 if active else 0
    for y, x0, x1 in auger_rows:
        for x in range(x0, x1 + 1):
            flute = (x + y + phase) % 3
            if flute == 0:
                col = WHITE if (active and x <= x0 + 1) else STL_H
            elif flute == 1:
                col = STL_M
            else:
                col = STL_DD
            c.set(x, y, col)

    if active:
        c.plot([(4, 11), (11, 11), (6, 12), (9, 12)], YLW_H)
        c.plot([(5, 12), (10, 12), (7, 13), (8, 13)], WHITE)
        c.set(3, 3, LED_GRN)
        c.set(12, 3, LED_AMB)
    else:
        c.set(3, 3, LED_OFF)
        c.set(12, 3, LED_OFF)

    draw_north_output_chute(c, DRL_L, DRL_H if active else YLW_L)
    return c


def make_sawblade(active: bool) -> Canvas16:
    """Forestry harvester chassis with dual distinct serrated silver buzzsaw blades."""
    c = Canvas16()
    # Rugged forestry-green & steel harvester body
    draw_chassis(c, GRN_D, GRN_M, GRN_L, STL_H, y0=2, y1=14, x0=1, x1=14)
    c.hline(3, 12, 3, GRN_L)
    c.hline(3, 12, 13, GRN_DD)

    # Wide dark cutting bay so both buzzsaws pop with crisp dark separation
    c.rect(2, 5, 13, 12, OUT)
    c.rect(3, 6, 12, 11, INK)

    # Steel harvester arms mounting the two staggered circular buzzsaws
    c.plot([(5, 5), (5, 6), (10, 5), (10, 6)], STL_D)
    c.plot([(4, 5), (10, 5)], STL_L)

    # Dual separated circular buzzsaws: left blade at (5, 8) and right blade at (10, 10)
    # Staggered diagonal placement lets both 5x5 toothed discs read cleanly with zero overlap!
    for cx, cy in ((5, 8), (10, 10)):
        # Inner metallic disc
        for dy in (-1, 0, 1):
            for dx in (-1, 0, 1):
                c.set(cx + dx, cy + dy, STL_L if active else STL_M)
        if not active:
            teeth = [
                (cx, cy - 2), (cx + 2, cy), (cx, cy + 2), (cx - 2, cy),
                (cx - 1, cy - 2), (cx + 2, cy - 1), (cx + 1, cy + 2), (cx - 2, cy + 1),
            ]
            c.plot(teeth, STL_H)
            c.plot([(cx - 1, cy - 1), (cx, cy - 1)], WHITE)
        else:
            teeth = [
                (cx - 1, cy - 2), (cx + 1, cy - 2),
                (cx + 2, cy - 1), (cx + 2, cy + 1),
                (cx + 1, cy + 2), (cx - 1, cy + 2),
                (cx - 2, cy + 1), (cx - 2, cy - 1),
            ]
            c.plot(teeth, WHITE)
            c.plot([(cx - 1, cy - 1), (cx + 1, cy + 1)], STL_H)
        # High-contrast red/orange hub arbor
        c.set(cx, cy, MLT_M if active else OUT)

    # Active sparks & woodchips + forestry status LEDs
    if active:
        c.plot([(3, 11), (8, 7), (12, 7)], YLW_H)
        c.plot([(7, 11), (9, 6)], WOD_H)
        c.set(2, 3, LED_GRN)
        c.set(13, 3, LED_GRN)
    else:
        c.set(2, 3, LED_OFF)
        c.set(13, 3, LED_OFF)

    draw_north_output_chute(c, YLW_M, YLW_H if active else YLW_L)
    return c


def make_robotic_arm(active: bool) -> Canvas16:
    """Articulated orange-and-steel mechanical picker arm with bold twin claw gripper."""
    c = Canvas16()
    draw_chassis(c, STL_DD, STL_D, STL_M, STL_L, y0=2, y1=14, x0=1, x1=14)
    c.rect(3, 4, 12, 12, INK)
    c.rect(4, 5, 11, 11, STL_DD)

    # Heavy circular turret base at bottom-right (8..11, 9..12)
    c.rect(7, 9, 11, 12, OUT)
    c.rect(8, 10, 10, 11, ORG_M)
    c.set(8, 10, ORG_H)
    c.set(10, 11, ORG_D)

    if not active:
        # Bold dark-outlined lower boom (turret -> elbow)
        c.rect(9, 6, 12, 9, OUT)
        c.plot([(10, 9), (10, 8), (11, 8), (11, 7)], ORG_M)
        c.plot([(10, 7), (10, 8)], ORG_L)
        # Elbow pivot joint
        c.rect(9, 5, 11, 7, OUT)
        c.set(10, 6, STL_H)
        # Bold dark-outlined forearm reaching to wrist at (5, 6)
        c.rect(5, 5, 9, 8, OUT)
        c.hline(6, 9, 6, ORG_L)
        c.hline(6, 9, 7, ORG_D)
        c.set(6, 6, ORG_H)
        # Wrist joint
        c.set(5, 6, STL_H)
        # Outlined open twin-claw steel gripper
        c.plot([(2, 4), (3, 3), (4, 3), (5, 4)], OUT)
        c.plot([(2, 8), (3, 9), (4, 9), (5, 8)], OUT)
        c.plot([(3, 4), (4, 4), (4, 5)], STL_H)
        c.plot([(3, 8), (4, 8), (4, 7)], STL_L)
        c.plot([(2, 5), (2, 7)], STL_H)
        c.set(3, 12, LED_OFF)
    else:
        # Active extended pose reaching forward toward North-West
        c.rect(9, 6, 12, 9, OUT)
        c.plot([(10, 9), (10, 8), (11, 8), (11, 7)], ORG_L)
        c.plot([(10, 7), (10, 8)], ORG_H)
        # Elbow pivot
        c.rect(9, 5, 11, 7, OUT)
        c.set(10, 6, WHITE)
        # Raised forearm
        c.rect(5, 4, 9, 7, OUT)
        c.hline(6, 9, 5, ORG_L)
        c.hline(6, 9, 6, ORG_M)
        c.set(6, 5, ORG_H)
        c.set(5, 5, WHITE)
        # Closed gripping steel claw with bright cyan-white energy lock
        c.plot([(2, 4), (3, 3), (4, 3)], OUT)
        c.plot([(2, 6), (3, 7), (4, 7)], OUT)
        c.plot([(3, 4), (4, 4), (4, 5)], STL_H)
        c.plot([(3, 6), (4, 6), (4, 5)], STL_L)
        c.plot([(2, 5), (3, 5)], CYN_H)
        c.set(3, 5, WHITE)
        c.set(3, 12, LED_GRN)
        c.set(4, 12, LED_GRN_H)

    draw_north_output_chute(c, ORG_L, ORG_H if active else YLW_L)
    return c


# ---------------------------------------------------------------------------
# 4. STORAGE (1 machine type -> 1 PNG)
# ---------------------------------------------------------------------------
def make_storage() -> Canvas16:
    """Reinforced industrial vault crate/silo with brass trim, capacity window, and North chute."""
    c = Canvas16()
    draw_chassis(c, STL_DD, STL_D, STL_M, STL_L, y0=2, y1=14, x0=1, x1=14)

    c.hline(2, 13, 3, BRS_L)
    c.hline(2, 13, 4, BRS_D)
    c.hline(2, 13, 12, BRS_M)
    c.hline(2, 13, 13, BRS_DD)
    for bx, by in [(2, 3), (13, 3), (2, 12), (13, 12)]:
        c.set(bx, by, BRS_H)
    c.vline(2, 4, 12, BRS_M)
    c.vline(13, 4, 12, BRS_D)

    c.rect(4, 5, 11, 10, OUT)
    c.rect(5, 6, 10, 9, INK)
    c.hline(6, 9, 9, BRS_L)
    c.hline(6, 9, 8, CYN_M)
    c.hline(6, 9, 7, CYN_L)
    c.set(6, 6, CYN_H)
    c.set(7, 6, CYN_D)
    c.vline(8, 6, 9, STL_DD)

    c.vline(1, 6, 9, BRS_M)
    c.vline(14, 6, 9, BRS_D)
    draw_south_input_chute(c)
    draw_north_output_chute(c, BRS_L, BRS_H)
    return c


# ---------------------------------------------------------------------------
# 5. UI SPRITES (6 PNGs)
# ---------------------------------------------------------------------------
def make_ui_arrow_out() -> Canvas16:
    """Bright lime-green directional arrow pointing North."""
    pal = {
        ".": T,
        "O": hx("#0f2b14"),
        "D": hx("#1d8a31"),
        "M": hx("#44de52"),
        "L": hx("#8eff80"),
        "H": hx("#dbffd6"),
    }
    rows = [
        ".......OO.......",
        "......OHLO......",
        ".....OHLLMO.....",
        "....OHLLMMMO....",
        "...OHLLMMMMMO...",
        "..OHLLMMMMMMMO..",
        ".OHLLMMMMMMMMDO.",
        ".ODDDDLMMMDDDDO.",
        "..OOOOLMMMOOOO..",
        ".....OLLMDO.....",
        ".....OLLMDO.....",
        ".....OLLMDO.....",
        ".....OLMMDO.....",
        ".....ODDDDO.....",
        "......OOOO......",
        "................",
    ]
    return draw_pattern(rows, pal)


def make_ui_arrow_in() -> Canvas16:
    """Bright sky-blue directional arrow pointing North."""
    pal = {
        ".": T,
        "O": hx("#0e1f38"),
        "D": hx("#1c62ad"),
        "M": hx("#3ab0ff"),
        "L": hx("#87d7ff"),
        "H": hx("#d9f4ff"),
    }
    rows = [
        ".......OO.......",
        "......OHLO......",
        ".....OHLLMO.....",
        "....OHLLMMMO....",
        "...OHLLMMMMMO...",
        "..OHLLMMMMMMMO..",
        ".OHLLMMMMMMMMDO.",
        ".ODDDDLMMMDDDDO.",
        "..OOOOLMMMOOOO..",
        ".....OLLMDO.....",
        ".....OLLMDO.....",
        ".....OLLMDO.....",
        ".....OLMMDO.....",
        ".....ODDDDO.....",
        "......OOOO......",
        "................",
    ]
    return draw_pattern(rows, pal)


def make_ui_selection() -> Canvas16:
    """16x16 crisp corner bracket selection cursor with high-contrast shadow."""
    pal = {
        ".": T,
        "O": hx("#141824"),
        "S": hx("#f5b82e"),
        "H": hx("#fff4a3"),
        "W": hx("#ffffff"),
    }
    rows = [
        "WHHHHO....OHHHHW",
        "HSSSO......OSSSH",
        "HSO..........OSH",
        "HSO..........OSH",
        "HSO..........OSH",
        "OO............OO",
        "................",
        "................",
        "................",
        "................",
        "OO............OO",
        "HSO..........OSH",
        "HSO..........OSH",
        "HSO..........OSH",
        "HSSSO......OSSSH",
        "WHHHHO....OHHHHW",
    ]
    return draw_pattern(rows, pal)


def make_ui_bar_bg() -> Canvas16:
    """Dark industrial pixel frame bar background."""
    c = Canvas16()
    c.rect(0, 0, 15, 15, OUT)
    c.rect(1, 1, 14, 14, STL_D)
    c.hline(1, 14, 1, STL_M)
    c.vline(1, 1, 14, STL_M)
    c.hline(1, 14, 14, STL_DD)
    c.vline(14, 1, 14, STL_DD)
    c.rect(2, 2, 13, 13, hx("#1a1e2b"))
    c.hline(2, 13, 2, hx("#12151f"))
    return c


def make_ui_bar_fill() -> Canvas16:
    """White pixel bar fill with clean vertical bevel shading for UI color tinting."""
    c = Canvas16()
    for y in range(16):
        if y <= 2:
            col = WHITE
        elif y <= 4:
            col = hx("#f2f6fc")
        elif y <= 11:
            col = hx("#e4ebf5")
        else:
            col = hx("#c8d3e3")
        c.hline(0, 15, y, col)
    return c


def make_ui_star_badge() -> Canvas16:
    """Symmetric golden 5-pointed pixel upgrade star with warm outline and specular glint."""
    pal = {
        ".": T,
        "O": hx("#4a2608"),
        "D": hx("#bd740e"),
        "M": hx("#f5b922"),
        "L": hx("#ffe259"),
        "H": hx("#fff9c4"),
    }
    rows = [
        ".......OO.......",
        "......OHLO......",
        "......OLLO......",
        ".....OHLLMO.....",
        ".....OLLMMO.....",
        ".OOOOLLMMMMOOOO.",
        "OHLLLLMMMMMMMDDO",
        ".OLLLLMMMMMMMDO.",
        "..OLLMMLMMMMDO..",
        "...OLLMMMMMDO...",
        "...OLLMMMMMDO...",
        "..OLLMOOOMMMDO..",
        "..OLMO....OMDO..",
        ".OLMO......OMDO.",
        ".OOO........OOO.",
        "................",
    ]
    return draw_pattern(rows, pal)


# ---------------------------------------------------------------------------
# Unity .png.meta Generator
# ---------------------------------------------------------------------------
def deterministic_guid(seed_key: str) -> str:
    return hashlib.md5(seed_key.encode("utf-8")).hexdigest()


def build_unity_sprite_meta(rel_asset_path: str) -> str:
    guid = deterministic_guid(f"PixelFactoryUnity:guid:{rel_asset_path}")
    sprite_id = deterministic_guid(f"PixelFactoryUnity:sprite:{rel_asset_path}")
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
  ignoreMipmapLimit: 0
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
  mipmapLimitGroupName: 
  pSDRemoveMatte: 0
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"""


def save_sprite(folder: Path, filename: str, canvas: Canvas16) -> Tuple[Path, Path]:
    folder.mkdir(parents=True, exist_ok=True)
    png_path = folder / filename
    meta_path = folder / f"{filename}.meta"

    img = canvas.to_image()
    img.save(png_path, format="PNG")

    rel_asset_path = png_path.relative_to(PROJECT_ROOT).as_posix()
    meta_path.write_text(build_unity_sprite_meta(rel_asset_path), encoding="utf-8")
    return png_path, meta_path


def generate_all() -> List[Tuple[Path, Path]]:
    machine_specs: List[Tuple[str, Canvas16]] = [
        # Conveyors (6 types, 13 sprites)
        ("machine_conveyor_normal.png", make_conveyor_normal(0)),
        ("machine_conveyor_normal_f1.png", make_conveyor_normal(1)),
        ("machine_conveyor_splitter.png", make_conveyor_splitter(0)),
        ("machine_conveyor_splitter_f1.png", make_conveyor_splitter(1)),
        ("machine_conveyor_combiner.png", make_conveyor_combiner(0)),
        ("machine_conveyor_combiner_f1.png", make_conveyor_combiner(1)),
        ("machine_conveyor_curve_left.png", make_conveyor_curve_left(0)),
        ("machine_conveyor_curve_left_f1.png", make_conveyor_curve_left(1)),
        ("machine_conveyor_curve_right.png", make_conveyor_curve_right(0)),
        ("machine_conveyor_curve_right_f1.png", make_conveyor_curve_right(1)),
        ("machine_conveyor_bridge_entry.png", make_conveyor_bridge_entry()),
        ("machine_conveyor_bridge_span.png", make_conveyor_bridge_span()),
        ("machine_conveyor_bridge_exit.png", make_conveyor_bridge_exit()),
        # Processors (3 types, 6 sprites)
        ("machine_sawmill.png", make_sawmill(False)),
        ("machine_sawmill_active.png", make_sawmill(True)),
        ("machine_polisher.png", make_polisher(False)),
        ("machine_polisher_active.png", make_polisher(True)),
        ("machine_refiner.png", make_refiner(False)),
        ("machine_refiner_active.png", make_refiner(True)),
        # Harvesters (3 types, 6 sprites)
        ("machine_drill.png", make_drill(False)),
        ("machine_drill_active.png", make_drill(True)),
        ("machine_sawblade.png", make_sawblade(False)),
        ("machine_sawblade_active.png", make_sawblade(True)),
        ("machine_robotic_arm.png", make_robotic_arm(False)),
        ("machine_robotic_arm_active.png", make_robotic_arm(True)),
        # Storage (1 type, 1 sprite)
        ("machine_storage.png", make_storage()),
    ]

    ui_specs: List[Tuple[str, Canvas16]] = [
        ("ui_arrow_out.png", make_ui_arrow_out()),
        ("ui_arrow_in.png", make_ui_arrow_in()),
        ("ui_selection.png", make_ui_selection()),
        ("ui_bar_bg.png", make_ui_bar_bg()),
        ("ui_bar_fill.png", make_ui_bar_fill()),
        ("ui_star_badge.png", make_ui_star_badge()),
    ]

    outputs: List[Tuple[Path, Path]] = []
    for name, canvas in machine_specs:
        outputs.append(save_sprite(MACHINES_DIR, name, canvas))
    for name, canvas in ui_specs:
        outputs.append(save_sprite(UI_DIR, name, canvas))
    return outputs


def verify_outputs(outputs: List[Tuple[Path, Path]]) -> None:
    seen_guids = set()
    for png_path, meta_path in outputs:
        assert png_path.is_file(), f"Missing PNG: {png_path}"
        assert meta_path.is_file(), f"Missing .meta: {meta_path}"

        with Image.open(png_path) as im:
            assert im.size == (16, 16), f"{png_path.name} has size {im.size}, expected (16, 16)"
            assert im.mode == "RGBA", f"{png_path.name} has mode {im.mode}, expected RGBA"

        meta_text = meta_path.read_text(encoding="utf-8")
        for token in (
            "textureType: 8",
            "spriteMode: 1",
            "spritePixelsToUnits: 16",
            "indices: []",
            "filterMode: 0",
            "textureCompression: 0",
        ):
            assert token in meta_text, f"{meta_path.name} missing '{token}'"

        guid_line = [ln for ln in meta_text.splitlines() if ln.startswith("guid: ")][0]
        guid = guid_line.split(": ", 1)[1].strip()
        assert len(guid) == 32 and all(ch in "0123456789abcdef" for ch in guid), (
            f"Invalid GUID '{guid}' in {meta_path.name}"
        )
        assert guid not in seen_guids, f"Duplicate GUID '{guid}'"
        seen_guids.add(guid)

    print(
        f"Verified {len(outputs)} sprites (26 Machines + 6 UI) and {len(outputs)} Unity .meta files: "
        "all 16x16 RGBA with unique deterministic GUIDs."
    )


if __name__ == "__main__":
    generated = generate_all()
    verify_outputs(generated)
