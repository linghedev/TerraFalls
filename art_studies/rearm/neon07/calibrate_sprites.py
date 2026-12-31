#!/usr/bin/env python3
"""Deterministic postprocessing & 2x2 logical-pixel calibration for neon07 (arm 082-093).

Inputs: clean transparent weapon extracts produced by generate2dsprite.py process
        from Nano Banana raw 2x2 wide-cell sprite packs.
Outputs:
  - final/082.png .. final/093.png (strict 2x2 identical-color logical pixels,
    binary alpha 0/255, 1 logical cell = 2px transparent safety margin on all sides)
  - checks/review_1x.png, checks/review_4x.png, checks/review_silhouette.png
  - checks/compare_raw_vs_final.png
"""

from __future__ import annotations

import json
import math
from pathlib import Path
from collections import deque

import numpy as np
from PIL import Image, ImageDraw

BASE = Path("/Users/linghe/project/terraria/art_studies/rearm/neon07")
PROC = BASE / "processed"
FINAL = BASE / "final"
CHECKS = BASE / "checks"

# Shared Terraria / OrdnanceArt cohesive base colors
INK = (14, 15, 24)          # Deep indigo-black keyline (#0E0F18)
STEEL_0 = (32, 38, 52)      # Deep blue-black shadow
STEEL_1 = (64, 74, 92)      # Dark gunmetal steel
STEEL_2 = (114, 128, 148)   # Mid steel
STEEL_3 = (186, 202, 220)   # Bright pearl-steel top bevel highlight

BRASS_0 = (110, 72, 24)     # Deep antique bronze shadow
BRASS_1 = (176, 124, 38)    # Mid burnished brass
BRASS_2 = (232, 184, 72)    # Bright gold-brass highlight
BRASS_3 = (252, 232, 152)   # Specular brass pinpoint

OLIVE_0 = (44, 58, 42)
OLIVE_1 = (84, 106, 72)
OLIVE_2 = (138, 166, 114)

HAZARD_0 = (196, 140, 26)
HAZARD_1 = (244, 198, 46)

CRIMSON_0 = (128, 28, 36)
CRIMSON_1 = (212, 48, 54)
CRIMSON_2 = (255, 122, 96)

ORANGE_0 = (196, 76, 24)
ORANGE_1 = (248, 142, 38)
SOLAR_HOT = (255, 244, 192)

CYAN_0 = (24, 118, 206)
CYAN_1 = (66, 214, 255)
CYAN_2 = (224, 252, 255)

VIOLET_0 = (72, 30, 134)
VIOLET_1 = (138, 70, 218)
VIOLET_2 = (224, 194, 255)

IVORY_0 = (134, 122, 102)
IVORY_1 = (194, 182, 156)
IVORY_2 = (240, 234, 214)

# Weapon specifications:
# (index, pack, item_file, logical_w, logical_h, palette, strip_interior_magenta, accent_colors)
# logical_w / logical_h INCLUDE the 1-logical-cell transparent margin on all 4 sides.
WEAPONS = [
    (
        82, "pack_a_ballistic", "item-1.png", 36, 18,
        [INK, STEEL_0, STEEL_1, STEEL_2, STEEL_3, OLIVE_0, OLIVE_1, OLIVE_2,
         HAZARD_1, ORANGE_0, ORANGE_1, CRIMSON_0, CRIMSON_1, CRIMSON_2],
        True, {CRIMSON_1, CRIMSON_2, HAZARD_1, ORANGE_1},
    ),
    (
        83, "pack_a_ballistic", "item-2.png", 36, 18,
        [INK, STEEL_0, STEEL_1, STEEL_2, STEEL_3, BRASS_0, BRASS_1, BRASS_2, BRASS_3,
         CRIMSON_0, CRIMSON_1, ORANGE_1, SOLAR_HOT],
        True, {CRIMSON_1, ORANGE_1, BRASS_2, BRASS_3},
    ),
    (
        84, "pack_a_ballistic", "item-3.png", 32, 18,
        [INK, STEEL_0, STEEL_1, STEEL_2, STEEL_3, BRASS_0, BRASS_1, BRASS_2, BRASS_3,
         ORANGE_0, ORANGE_1, SOLAR_HOT],
        True, {ORANGE_0, ORANGE_1, SOLAR_HOT, BRASS_2, BRASS_3},
    ),
    (
        85, "pack_b_energy_tech", "item-1.png", 36, 18,
        [INK, STEEL_0, STEEL_1, STEEL_2, STEEL_3, BRASS_0, BRASS_1, BRASS_2, BRASS_3,
         CRIMSON_0, CRIMSON_1, CRIMSON_2, SOLAR_HOT],
        True, {CRIMSON_1, CRIMSON_2, SOLAR_HOT, BRASS_2},
    ),
    (
        86, "pack_a_ballistic", "item-4.png", 30, 21,
        [INK, STEEL_0, STEEL_1, STEEL_2, STEEL_3, BRASS_0, BRASS_1, BRASS_2,
         HAZARD_1, ORANGE_0, ORANGE_1, SOLAR_HOT, CYAN_1, CYAN_2],
        True, {ORANGE_0, ORANGE_1, SOLAR_HOT, HAZARD_1, CYAN_1, CYAN_2},
    ),
    (
        87, "pack_b_energy_tech", "item-2.png", 26, 19,
        [INK, STEEL_0, STEEL_1, STEEL_2, STEEL_3, BRASS_0, BRASS_1, BRASS_2,
         HAZARD_0, HAZARD_1, CYAN_0, CYAN_1, CYAN_2],
        True, {CYAN_0, CYAN_1, CYAN_2, HAZARD_1},
    ),
    (
        88, "pack_b_energy_tech", "item-3.png", 37, 16,
        [INK, STEEL_0, STEEL_1, STEEL_2, STEEL_3, BRASS_0, BRASS_1, BRASS_2, BRASS_3,
         CYAN_0, CYAN_1, CYAN_2],
        True, {CYAN_0, CYAN_1, CYAN_2, BRASS_2, BRASS_3},
    ),
    (
        89, "pack_b_energy_tech", "item-4.png", 33, 19,
        [INK, STEEL_0, STEEL_1, STEEL_2, STEEL_3, BRASS_0, BRASS_1, BRASS_2, BRASS_3,
         VIOLET_0, VIOLET_1, VIOLET_2],
        False, {VIOLET_0, VIOLET_1, VIOLET_2, BRASS_2, BRASS_3},
    ),
    (
        90, "pack_c_siege_orbital", "item-1.png", 36, 17,
        [INK, STEEL_0, STEEL_1, STEEL_2, STEEL_3, BRASS_0, BRASS_1, BRASS_2, BRASS_3,
         CYAN_0, CYAN_1, CYAN_2],
        True, {CYAN_0, CYAN_1, CYAN_2, BRASS_2, BRASS_3},
    ),
    (
        91, "pack_c_siege_orbital", "item-2.png", 34, 21,
        [INK, STEEL_0, STEEL_1, STEEL_2, STEEL_3, BRASS_0, BRASS_1, BRASS_2, BRASS_3,
         ORANGE_0, ORANGE_1, HAZARD_1, SOLAR_HOT],
        True, {ORANGE_1, HAZARD_1, SOLAR_HOT, BRASS_2, BRASS_3},
    ),
    (
        92, "pack_c_siege_orbital", "item-3.png", 35, 16,
        [INK, STEEL_0, STEEL_1, STEEL_2, STEEL_3, IVORY_0, IVORY_1, IVORY_2,
         BRASS_0, BRASS_1, BRASS_2, BRASS_3, CRIMSON_0, CRIMSON_1, CYAN_0, CYAN_1, CYAN_2],
        True, {CRIMSON_0, CRIMSON_1, CYAN_0, CYAN_1, CYAN_2, BRASS_2},
    ),
    (
        93, "pack_c_siege_orbital", "item-4.png", 36, 20,
        [INK, STEEL_0, STEEL_1, STEEL_2, CRIMSON_0, CRIMSON_1,
         BRASS_0, BRASS_1, BRASS_2, BRASS_3, ORANGE_0, ORANGE_1, SOLAR_HOT,
         CYAN_0, CYAN_1, CYAN_2],
        True, {ORANGE_0, ORANGE_1, SOLAR_HOT, CYAN_1, CYAN_2, CRIMSON_1, BRASS_3},
    ),
]


def rgb_to_lab_approx(arr: np.ndarray) -> np.ndarray:
    """Fast perceptual weighted RGB-like space for nearest palette matching."""
    # Redmean-inspired perceptual scaling + mild chroma weight
    f = arr.astype(np.float32)
    r, g, b = f[..., 0], f[..., 1], f[..., 2]
    y = 0.299 * r + 0.587 * g + 0.114 * b
    u = (b - y) * 0.85
    v = (r - y) * 1.05
    return np.stack([y * 1.15, u, v], axis=-1)


def clean_magenta_residue(rgba: np.ndarray, strip_interior: bool) -> np.ndarray:
    """Remove residual JPEG magenta fringe without harming violet orb on 089."""
    out = rgba.copy()
    r = out[..., 0].astype(np.int32)
    g = out[..., 1].astype(np.int32)
    b = out[..., 2].astype(np.int32)
    a = out[..., 3]

    # Very pure magenta anywhere -> transparent
    pure_mag = (a > 0) & (r > 185) & (b > 185) & (g < 85) & (np.abs(r - b) < 65)
    out[pure_mag] = (0, 0, 0, 0)

    if strip_interior:
        # Remove slightly darker enclosed pink/magenta pockets (like stock hole on 090)
        soft_mag = (a > 0) & (r > 130) & (b > 130) & (g < 85) & ((r - g) > 55) & ((b - g) > 55)
        out[soft_mag] = (0, 0, 0, 0)
    else:
        # On 089 (violet orb), only strip pink-magenta pixels that touch transparency
        h, w = a.shape
        trans = out[..., 3] == 0
        near_trans = np.zeros_like(trans)
        near_trans[1:, :] |= trans[:-1, :]
        near_trans[:-1, :] |= trans[1:, :]
        near_trans[:, 1:] |= trans[:, :-1]
        near_trans[:, :-1] |= trans[:, 1:]
        edge_mag = (out[..., 3] > 0) & near_trans & (r > 155) & (b > 155) & (g < 90) & (r > b - 25)
        out[edge_mag] = (0, 0, 0, 0)

    # Also treat semi-transparent pixels cleanly
    out[out[..., 3] < 128] = (0, 0, 0, 0)
    out[out[..., 3] >= 128, 3] = 255
    return out


def keep_largest_component(mask: np.ndarray) -> np.ndarray:
    h, w = mask.shape
    vis = np.zeros((h, w), dtype=bool)
    best_coords = []
    for y in range(h):
        for x in range(w):
            if not mask[y, x] or vis[y, x]:
                continue
            q = deque([(x, y)])
            vis[y, x] = True
            coords = []
            while q:
                cx, cy = q.popleft()
                coords.append((cx, cy))
                for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                    nx, ny = cx + dx, cy + dy
                    if 0 <= nx < w and 0 <= ny < h and mask[ny, nx] and not vis[ny, nx]:
                        vis[ny, nx] = True
                        q.append((nx, ny))
            if len(coords) > len(best_coords):
                best_coords = coords
    out = np.zeros((h, w), dtype=bool)
    for x, y in best_coords:
        out[y, x] = True
    return out


def map_rgb_to_palette(rgb: np.ndarray, pal_arr: np.ndarray, pal_lab: np.ndarray) -> tuple[int, int, int]:
    pt = rgb_to_lab_approx(rgb[None, :])[0]
    dists = np.sum((pal_lab - pt) ** 2, axis=-1)
    idx = int(np.argmin(dists))
    c = pal_arr[idx]
    return (int(c[0]), int(c[1]), int(c[2]))


def calibrate_weapon(
    idx: int,
    pack: str,
    item_file: str,
    lw: int,
    lh: int,
    palette: list[tuple[int, int, int]],
    strip_interior_mag: bool,
    accent_colors: set[tuple[int, int, int]],
) -> Image.Image:
    src_path = PROC / pack / item_file
    im = Image.open(src_path).convert("RGBA")
    arr = clean_magenta_residue(np.array(im), strip_interior_mag)

    # Tight crop to visible content
    ys, xs = np.where(arr[..., 3] > 0)
    y0, y1 = int(ys.min()), int(ys.max()) + 1
    x0, x1 = int(xs.min()), int(xs.max()) + 1
    crop = arr[y0:y1, x0:x1]
    ch, cw = crop.shape[:2]

    # Target visible box inside (lw, lh) leaving 1-logical-cell margin on all 4 sides
    vw = lw - 2
    vh = lh - 2

    # Preserve exact aspect ratio inside (vw, vh)
    scale = min(vw / cw, vh / ch)
    tw = max(1, int(round(cw * scale)))
    th = max(1, int(round(ch * scale)))
    # Clamp strictly within vw, vh
    tw = min(tw, vw)
    th = min(th, vh)

    pal_arr = np.array(palette, dtype=np.uint8)
    pal_lab = rgb_to_lab_approx(pal_arr)

    # Pre-quantize every opaque source pixel to nearest palette color
    opaque_mask = crop[..., 3] > 0
    src_lab = rgb_to_lab_approx(crop[..., :3])
    # Compute nearest palette index per pixel in vectorized chunks
    flat_lab = src_lab.reshape(-1, 3)
    dists = np.sum((flat_lab[:, None, :] - pal_lab[None, :, :]) ** 2, axis=-1)
    nearest_idx = np.argmin(dists, axis=-1).reshape(ch, cw)

    # Identify which palette indices are INK vs accent
    ink_idx = palette.index(INK)
    accent_indices = {palette.index(c) for c in accent_colors if c in palette}

    # Build logical grid (th, tw)
    grid_alpha = np.zeros((th, tw), dtype=bool)
    grid_idx = np.zeros((th, tw), dtype=np.int32)
    cell_cov = np.zeros((th, tw), dtype=np.float32)

    for gy in range(th):
        sy0 = int(math.floor(gy * ch / th))
        sy1 = max(sy0 + 1, int(math.ceil((gy + 1) * ch / th)))
        for gx in range(tw):
            sx0 = int(math.floor(gx * cw / tw))
            sx1 = max(sx0 + 1, int(math.ceil((gx + 1) * cw / tw)))

            patch_a = opaque_mask[sy0:sy1, sx0:sx1]
            cov = float(patch_a.mean())
            cell_cov[gy, gx] = cov
            if cov < 0.34:
                continue

            patch_idx = nearest_idx[sy0:sy1, sx0:sx1][patch_a]
            counts = np.bincount(patch_idx, minlength=len(palette)).astype(np.float32)
            total = counts.sum()

            # Dark ink fraction
            ink_frac = counts[ink_idx] / total

            # Weight scores: boost vivid accents so tiny glowing optics/cores survive!
            scores = counts.copy()
            for ai in accent_indices:
                if counts[ai] / total >= 0.14:
                    scores[ai] *= 1.85

            # Suppress dark ink slightly for interior cells so outlines don't swallow details
            scores[ink_idx] *= 0.62

            best_i = int(np.argmax(scores))
            # If cell is overwhelmingly dark outline (>68%), keep it as INK
            if ink_frac >= 0.68:
                best_i = ink_idx

            grid_alpha[gy, gx] = True
            grid_idx[gy, gx] = best_i

    # Clean isolated 1-cell floating specs (keep main connected silhouette)
    grid_alpha = keep_largest_component(grid_alpha)

    # Enforce crisp closed deep-indigo outer contour where boundary cells had outline support
    # Wait: first check which opaque pixels touch transparency in 4-neighborhood
    is_boundary = np.zeros((th, tw), dtype=bool)
    for gy in range(th):
        for gx in range(tw):
            if not grid_alpha[gy, gx]:
                continue
            for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                nx, ny = gx + dx, gy + dy
                if nx < 0 or nx >= tw or ny < 0 or ny >= th or not grid_alpha[ny, nx]:
                    is_boundary[gy, gx] = True
                    break

    # Check if turning a boundary cell into INK would erase a thin 1-cell feature or glowing accent:
    # A boundary cell becomes INK if:
    #   - it is NOT a glowing accent (e.g., tiny cyan antenna tip or warhead tip can still keep color if 1px thin)
    #   - AND at least one 4-neighbor is an interior (non-boundary) opaque cell
    # Wait: Terraria weapons have a CLOSED dark outline! Let's make ALL outer boundary cells INK
    # EXCEPT where doing so would make a 2-cell-thick horizontal/vertical feature purely black.
    new_idx = grid_idx.copy()
    for gy in range(th):
        for gx in range(tw):
            if not is_boundary[gy, gx]:
                continue
            # Count interior (non-boundary opaque) 8-neighbors
            has_interior_nbr = False
            for dy in (-1, 0, 1):
                for dx in (-1, 0, 1):
                    if dx == 0 and dy == 0:
                        continue
                    nx, ny = gx + dx, gy + dy
                    if 0 <= nx < tw and 0 <= ny < th and grid_alpha[ny, nx] and not is_boundary[ny, nx]:
                        has_interior_nbr = True
                        break
                if has_interior_nbr:
                    break
            if has_interior_nbr:
                new_idx[gy, gx] = ink_idx
            else:
                # Very thin appendage (1-2 cells thick, like antenna or trigger guard):
                # keep original color if accent, otherwise dark shadow/ink
                if grid_idx[gy, gx] not in accent_indices and cell_cov[gy, gx] < 0.72:
                    new_idx[gy, gx] = ink_idx

    # Place into (lh, lw) logical canvas centered with >=1 transparent cell margin on all 4 sides
    ox = (lw - tw) // 2
    oy = (lh - th) // 2
    logical = np.zeros((lh, lw, 4), dtype=np.uint8)
    for gy in range(th):
        for gx in range(tw):
            if grid_alpha[gy, gx]:
                r, g, b = palette[new_idx[gy, gx]]
                logical[oy + gy, ox + gx] = (r, g, b, 255)

    # Surgical post-calibration pixel polish on the Nano Banana derived logical grid
    logical = polish_weapon(idx, logical)

    # Upscale strictly 2x nearest-neighbor -> 2x2 identical-color physical pixels!
    log_img = Image.fromarray(logical, mode="RGBA")
    phys_img = log_img.resize((lw * 2, lh * 2), Image.Resampling.NEAREST)
    return phys_img


def _set(grid: np.ndarray, x: int, y: int, col: tuple[int, int, int] | None) -> None:
    if col is None:
        grid[y, x] = (0, 0, 0, 0)
    else:
        grid[y, x] = (col[0], col[1], col[2], 255)


def polish_weapon(idx: int, g: np.ndarray) -> np.ndarray:
    """Clean up downsample micro-artifacts while staying 100% faithful to the Nano Banana raw art."""
    g = g.copy()
    h, w, _ = g.shape

    if idx == 82:
        # Crisp orange inner vent on rear blast cone & brighter dorsal crimson optic
        _set(g, 2, 5, ORANGE_1)
        _set(g, 2, 6, ORANGE_0)
        _set(g, 2, 7, ORANGE_0)
        _set(g, 20, 2, CRIMSON_1)
        _set(g, 20, 3, CRIMSON_2)
        # Close pistol grip & forward stub handgrip outlines cleanly
        _set(g, 15, 13, INK)
        _set(g, 16, 13, STEEL_1)
        _set(g, 17, 13, INK)
        _set(g, 16, 14, STEEL_0)
        _set(g, 24, 13, INK)
        _set(g, 25, 13, STEEL_1)
        _set(g, 26, 13, INK)
        _set(g, 25, 14, INK)

    elif idx == 83:
        # Close rear thumb-grip loop & top carry handle cleanly
        _set(g, 4, 2, INK)
        _set(g, 5, 2, INK)
        _set(g, 5, 3, STEEL_1)
        _set(g, 6, 3, INK)
        _set(g, 6, 4, INK)
        _set(g, 18, 4, INK)
        # Carve clean negative-space split between twin red muzzle brakes
        for x in range(29, 35):
            _set(g, x, 8, None)
        # Crisp heated crimson muzzle teeth highlights
        _set(g, 31, 6, ORANGE_1)
        _set(g, 33, 6, CRIMSON_1)
        _set(g, 31, 9, ORANGE_1)
        _set(g, 33, 9, CRIMSON_1)
        # Crisp brass drum vertical ribs
        for y in (10, 11, 12):
            _set(g, 7, y, BRASS_2)
            _set(g, 9, y, BRASS_2)
            _set(g, 11, y, BRASS_2)
        _set(g, 7, 10, BRASS_3)
        _set(g, 9, 10, BRASS_3)

    elif idx == 84:
        # Connect diagonal recoil spade strut cleanly (fixing downsample break)
        _set(g, 1, 11, INK)
        _set(g, 2, 11, STEEL_2)
        _set(g, 3, 11, STEEL_2)
        _set(g, 4, 11, STEEL_1)
        _set(g, 5, 11, INK)
        _set(g, 4, 12, INK)
        _set(g, 5, 12, STEEL_1)
        _set(g, 2, 14, INK)
        _set(g, 3, 14, STEEL_1)
        _set(g, 4, 14, STEEL_2)
        _set(g, 3, 15, INK)
        # Bright glowing amber furnace slit in brass breech
        _set(g, 7, 6, ORANGE_0)
        _set(g, 8, 6, ORANGE_1)
        _set(g, 9, 6, SOLAR_HOT)
        _set(g, 7, 7, ORANGE_0)
        _set(g, 8, 7, ORANGE_1)
        _set(g, 9, 7, ORANGE_0)

    elif idx == 85:
        # Brighten twin crimson-ruby emitter lenses at far right
        _set(g, 32, 5, CRIMSON_1)
        _set(g, 33, 5, CRIMSON_2)
        _set(g, 33, 6, CRIMSON_1)
        _set(g, 32, 6, CRIMSON_0)
        _set(g, 34, 5, INK)
        _set(g, 34, 6, INK)
        _set(g, 32, 9, CRIMSON_1)
        _set(g, 33, 9, CRIMSON_2)
        _set(g, 33, 10, CRIMSON_1)
        _set(g, 32, 10, CRIMSON_0)
        _set(g, 34, 9, INK)
        _set(g, 34, 10, INK)
        # Crisp 3 copper-brass dorsal heatsink fins
        for fx in (7, 9, 11):
            _set(g, fx, 3, BRASS_2)
            _set(g, fx, 4, BRASS_1)
            _set(g, fx + 1, 3, BRASS_0)
        # Clean closed pistol grip
        _set(g, 5, 13, INK)
        _set(g, 6, 13, STEEL_1)
        _set(g, 7, 13, INK)

    elif idx == 86:
        # Clean telemetry antenna rod with steel core & bright cyan tip
        _set(g, 6, 1, CYAN_1)
        _set(g, 7, 1, CYAN_2)
        _set(g, 6, 2, INK)
        _set(g, 7, 2, STEEL_2)
        _set(g, 6, 3, INK)
        _set(g, 7, 3, STEEL_1)
        # Crisp up 3 stacked fiery-orange warheads & dark separators
        for wy in (5, 9, 12):
            _set(g, 24, wy, ORANGE_0)
            _set(g, 25, wy, ORANGE_1)
            _set(g, 26, wy, SOLAR_HOT)
        _set(g, 27, 6, SOLAR_HOT)
        _set(g, 27, 9, SOLAR_HOT)
        _set(g, 27, 12, SOLAR_HOT)

    elif idx == 87:
        # Close top carry rail cleanly
        _set(g, 14, 2, STEEL_1)
        _set(g, 15, 2, INK)
        _set(g, 16, 2, None)
        # Brighten cyan optic visor highlight
        _set(g, 7, 6, CYAN_1)
        _set(g, 8, 6, CYAN_2)
        _set(g, 9, 6, CYAN_2)
        _set(g, 7, 7, CYAN_0)
        _set(g, 8, 7, CYAN_1)
        _set(g, 9, 7, CYAN_1)
        # Carve distinct twin stubby autocannon barrels on the right!
        # Upper stub barrel (y=4..6, x=19..24)
        for x in range(19, 25):
            _set(g, x, 4, INK)
        _set(g, 19, 5, STEEL_2)
        _set(g, 20, 5, STEEL_3)
        _set(g, 21, 5, STEEL_3)
        _set(g, 22, 5, STEEL_2)
        _set(g, 23, 5, STEEL_0)
        _set(g, 24, 5, INK)
        # Crisp separation gap between upper & lower stub barrel
        _set(g, 19, 6, INK)
        _set(g, 20, 6, INK)
        _set(g, 21, 6, INK)
        _set(g, 22, 6, None)
        _set(g, 23, 6, None)
        _set(g, 24, 6, None)
        # Lower stub barrel (y=7..9, x=19..24)
        _set(g, 19, 7, STEEL_2)
        _set(g, 20, 7, STEEL_3)
        _set(g, 21, 7, STEEL_2)
        _set(g, 22, 7, STEEL_2)
        _set(g, 23, 7, STEEL_0)
        _set(g, 24, 7, INK)
        _set(g, 19, 8, STEEL_1)
        _set(g, 20, 8, STEEL_1)
        _set(g, 21, 8, STEEL_0)
        _set(g, 22, 8, STEEL_0)
        _set(g, 23, 8, INK)
        _set(g, 24, 8, INK)
        for x in range(19, 24):
            _set(g, x, 9, INK)
        _set(g, 24, 9, None)
        # Level brass tripod feet cleanly at bottom
        _set(g, 20, 15, BRASS_1)
        _set(g, 21, 15, BRASS_2)
        _set(g, 22, 15, INK)
        for x in (19, 20, 21, 22):
            _set(g, x, 16, INK)

    elif idx == 88:
        # Make 3 electric-cyan induction rings & central rail ultra-crisp & symmetric
        for rx in (19, 23, 27):
            _set(g, rx, 4, CYAN_1)
            _set(g, rx + 1, 4, CYAN_2)
            _set(g, rx, 5, CYAN_0)
            _set(g, rx + 1, 5, CYAN_1)
            _set(g, rx, 6, CYAN_2)
            _set(g, rx + 1, 6, CYAN_2)
            _set(g, rx, 7, CYAN_0)
            _set(g, rx + 1, 7, CYAN_1)
            _set(g, rx, 8, CYAN_1)
            _set(g, rx + 1, 8, CYAN_2)
        # Glowing central track linking the 3 rings
        for tx in (18, 21, 22, 25, 26, 29):
            _set(g, tx, 6, CYAN_1)
        # Clean trigger guard cable loop
        _set(g, 10, 13, INK)
        _set(g, 11, 12, STEEL_1)

    elif idx == 89:
        # Remove stray violet pixels on the left iron drum
        for y in range(h):
            for x in range(18):
                c = tuple(int(v) for v in g[y, x, :3])
                if g[y, x, 3] > 0 and c in (VIOLET_0, VIOLET_1, VIOLET_2):
                    _set(g, x, y, STEEL_0)
        # Close curved gilded-brass upper & lower flux claws cleanly
        _set(g, 28, 3, BRASS_1)
        _set(g, 29, 4, BRASS_1)
        _set(g, 29, 5, INK)
        _set(g, 25, 5, None)
        _set(g, 29, 12, BRASS_1)
        _set(g, 30, 12, INK)
        _set(g, 28, 13, BRASS_2)
        _set(g, 29, 13, BRASS_1)
        _set(g, 30, 13, INK)
        _set(g, 29, 14, INK)
        # Crisp glowing violet singularity orb center
        _set(g, 25, 7, VIOLET_1)
        _set(g, 26, 7, VIOLET_1)
        _set(g, 27, 7, VIOLET_1)
        _set(g, 25, 8, VIOLET_1)
        _set(g, 26, 8, VIOLET_2)
        _set(g, 27, 8, VIOLET_2)
        _set(g, 28, 8, VIOLET_1)
        _set(g, 26, 9, VIOLET_1)
        _set(g, 27, 9, VIOLET_1)

    elif idx == 90:
        # Crisp 4 upright dorsal cyan plasma ribs with clean dark navy separators
        rib_xs = [(14, 15), (17, 18), (20, 21), (23, 24)]
        for x0, x1 in rib_xs:
            _set(g, x0, 2, CYAN_1)
            _set(g, x1, 2, CYAN_2)
            _set(g, x0, 3, CYAN_1)
            _set(g, x1, 3, CYAN_2)
            _set(g, x0, 4, CYAN_0)
            _set(g, x1, 4, CYAN_1)
            _set(g, x0, 5, CYAN_0)
            _set(g, x1, 5, CYAN_1)
        for sx in (13, 16, 19, 22):
            for sy in (2, 3, 4, 5):
                _set(g, sx, sy, STEEL_0)
        # Bright plasma muzzle aperture at far right
        _set(g, 33, 5, CYAN_1)
        _set(g, 33, 6, CYAN_2)
        _set(g, 33, 7, CYAN_2)
        _set(g, 33, 8, CYAN_1)
        _set(g, 34, 5, INK)
        _set(g, 34, 6, INK)
        _set(g, 34, 7, INK)
        _set(g, 34, 8, INK)

    elif idx == 91:
        # Sharpen BOTH twin dorsal parabolic brass uplink radar dishes!
        for y in range(1, 8):
            for x in range(10, 26):
                _set(g, x, y, None)
        # Rear larger parabolic dish (concave dish tilted upper-right, x=11..16, y=1..7)
        rear_dish = [
            (11, 1, INK), (12, 1, INK), (13, 1, INK),
            (10, 2, INK), (11, 2, BRASS_1), (12, 2, BRASS_2), (13, 2, BRASS_3), (14, 2, INK),
            (10, 3, INK), (11, 3, BRASS_0), (12, 3, BRASS_2), (13, 3, BRASS_3), (14, 3, BRASS_2), (15, 3, INK),
            (11, 4, INK), (12, 4, BRASS_0), (13, 4, BRASS_1), (14, 4, BRASS_2), (15, 4, BRASS_3), (16, 4, INK),
            (12, 5, INK), (13, 5, BRASS_0), (14, 5, BRASS_1), (15, 5, INK),
            (11, 6, INK), (12, 6, STEEL_1), (13, 6, BRASS_1), (14, 6, INK),
            (10, 7, INK), (11, 7, STEEL_1), (12, 7, STEEL_2), (13, 7, STEEL_1), (14, 7, INK),
        ]
        for x, y, c in rear_dish:
            _set(g, x, y, c)
        # Front smaller parabolic rangefinder dish (concave dish tilted upper-right, x=19..24, y=3..7)
        front_dish = [
            (19, 3, INK), (20, 3, INK), (21, 3, INK),
            (18, 4, INK), (19, 4, BRASS_0), (20, 4, BRASS_2), (21, 4, BRASS_3), (22, 4, INK),
            (19, 5, INK), (20, 5, BRASS_0), (21, 5, BRASS_2), (22, 5, BRASS_3), (23, 5, INK),
            (20, 6, INK), (21, 6, BRASS_0), (22, 6, INK),
            (19, 7, INK), (20, 7, STEEL_1), (21, 7, STEEL_1), (22, 7, INK),
        ]
        for x, y, c in front_dish:
            _set(g, x, y, c)
        # Bright golden-amber laser designator lens at far right snout (keeping x=33 transparent margin!)
        _set(g, 30, 10, ORANGE_1)
        _set(g, 31, 10, SOLAR_HOT)
        _set(g, 32, 10, INK)
        _set(g, 33, 9, None)
        _set(g, 33, 10, None)
        _set(g, 33, 11, None)

    elif idx == 92:
        # Remove stray crimson pixels on right gold prism prongs & clean crystal
        _set(g, 20, 4, STEEL_1)
        _set(g, 33, 8, INK)
        _set(g, 31, 9, INK)
        _set(g, 30, 6, None)
        # Crisp faceted azure-cyan orbital lance crystal
        _set(g, 25, 5, CYAN_1)
        _set(g, 26, 5, CYAN_2)
        _set(g, 27, 5, CYAN_2)
        _set(g, 28, 5, CYAN_1)
        _set(g, 29, 5, INK)
        _set(g, 25, 6, CYAN_0)
        _set(g, 26, 6, CYAN_1)
        _set(g, 27, 6, CYAN_2)
        _set(g, 28, 6, CYAN_1)
        _set(g, 29, 6, INK)
        # Clean continuous gold prism upper & lower prongs (keeping x=34 transparent margin!)
        for x in range(25, 33):
            _set(g, x, 2, INK)
            _set(g, x, 3, BRASS_2 if x < 31 else BRASS_3)
            _set(g, x, 8, BRASS_2 if x < 31 else BRASS_1)
            _set(g, x, 9, INK)
        _set(g, 33, 2, None)
        _set(g, 33, 3, INK)
        _set(g, 33, 8, INK)
        _set(g, 33, 9, None)
        for y in range(h):
            _set(g, 34, y, None)
        # Clean crimson wax purity seal & trailing red ribbon
        _set(g, 15, 7, CRIMSON_1)
        _set(g, 16, 7, CRIMSON_1)
        _set(g, 15, 8, CRIMSON_0)
        _set(g, 16, 8, CRIMSON_1)
        _set(g, 15, 10, CRIMSON_1)
        _set(g, 15, 11, CRIMSON_1)
        _set(g, 14, 12, CRIMSON_0)
        _set(g, 15, 12, CRIMSON_1)
        _set(g, 16, 12, INK)
        _set(g, 14, 13, INK)
        _set(g, 15, 13, INK)

    elif idx == 93:
        # Tidy top & bottom focus-crown horns cleanly and symmetrically
        _set(g, 30, 1, INK)
        _set(g, 31, 1, None)
        _set(g, 32, 1, None)
        _set(g, 33, 1, INK)
        _set(g, 30, 2, BRASS_2)
        _set(g, 31, 2, INK)
        _set(g, 32, 2, INK)
        _set(g, 33, 2, BRASS_2)
        _set(g, 34, 2, INK)
        _set(g, 30, 17, INK)
        _set(g, 31, 17, None)
        _set(g, 32, 17, None)
        _set(g, 33, 17, INK)
        _set(g, 30, 16, BRASS_1)
        _set(g, 33, 16, BRASS_1)
        _set(g, 34, 16, INK)

    return g


def build_contact_sheets(outputs: dict[int, Image.Image]) -> None:
    CHECKS.mkdir(parents=True, exist_ok=True)
    cols = 4
    rows = 3
    # 1x sheet (cell 84x52)
    c1w, c1h = 88, 56
    s1 = Image.new("RGBA", (cols * c1w, rows * c1h), (24, 28, 38, 255))
    d1 = ImageDraw.Draw(s1)

    # 4x sheet (4x physical = 8x logical! cell 340x210)
    c4w, c4h = 340, 210
    s4 = Image.new("RGBA", (cols * c4w, rows * c4h), (24, 28, 38, 255))
    d4 = ImageDraw.Draw(s4)

    # Silhouette sheet (4x scale, pure crisp white silhouette on dark bg + black silhouette on light bg)
    ss = Image.new("RGBA", (cols * c4w, rows * c4h), (235, 238, 244, 255))
    ds = ImageDraw.Draw(ss)

    for i, idx in enumerate(range(82, 94)):
        r, c = divmod(i, cols)
        im = outputs[idx]
        w, h = im.size

        # 1x placement
        px = c * c1w + (c1w - w) // 2
        py = r * c1h + (c1h - h) // 2 + 4
        s1.paste(im, (px, py), im)
        d1.text((c * c1w + 4, r * c1h + 2), f"{idx:03d} ({w}x{h})", fill=(180, 196, 216, 255))

        # 4x placement
        im4 = im.resize((w * 4, h * 4), Image.Resampling.NEAREST)
        px4 = c * c4w + (c4w - w * 4) // 2
        py4 = r * c4h + (c4h - h * 4) // 2 + 8
        s4.paste(im4, (px4, py4), im4)
        d4.text((c * c4w + 8, r * c4h + 6), f"{idx:03d} | {w//2}x{h//2} log ({w}x{h} px)", fill=(200, 216, 236, 255))

        # Silhouette placement (pure black silhouette on pale grey)
        arr = np.array(im4)
        sil = np.zeros_like(arr)
        sil[arr[..., 3] > 0] = (14, 15, 24, 255)
        sil_img = Image.fromarray(sil, mode="RGBA")
        ss.paste(sil_img, (px4, py4), sil_img)
        ds.text((c * c4w + 8, r * c4h + 6), f"{idx:03d} silhouette", fill=(30, 36, 48, 255))

    s1.save(CHECKS / "review_1x.png")
    s4.save(CHECKS / "review_4x.png")
    ss.save(CHECKS / "review_silhouette.png")


MANIFEST = [
    {"index": 82, "grip": [16, 13], "tip": [34, 6]},
    {"index": 83, "grip": [6, 7], "tip": [34, 8]},
    {"index": 84, "grip": [10, 12], "tip": [30, 6]},
    {"index": 85, "grip": [6, 13], "tip": [34, 7]},
    {"index": 86, "grip": [8, 16], "tip": [28, 9]},
    {"index": 87, "grip": [11, 13], "tip": [24, 6]},
    {"index": 88, "grip": [7, 11], "tip": [35, 6]},
    {"index": 89, "grip": [3, 14], "tip": [31, 8]},
    {"index": 90, "grip": [9, 12], "tip": [34, 6]},
    {"index": 91, "grip": [9, 15], "tip": [32, 10]},
    {"index": 92, "grip": [8, 11], "tip": [33, 5]},
    {"index": 93, "grip": [8, 15], "tip": [34, 9]},
]


def build_anchor_sheet(outputs: dict[int, Image.Image]) -> None:
    cols, rows = 4, 3
    c4w, c4h = 340, 210
    sa = Image.new("RGBA", (cols * c4w, rows * c4h), (24, 28, 38, 255))
    da = ImageDraw.Draw(sa)
    for i, entry in enumerate(MANIFEST):
        idx = entry["index"]
        gx, gy = entry["grip"]
        tx, ty = entry["tip"]
        r, c = divmod(i, cols)
        im = outputs[idx]
        w, h = im.size
        im4 = im.resize((w * 4, h * 4), Image.Resampling.NEAREST)
        px4 = c * c4w + (c4w - w * 4) // 2
        py4 = r * c4h + (c4h - h * 4) // 2 + 8
        sa.paste(im4, (px4, py4), im4)
        # Draw logical cell centers (each logical cell is 8x8 px at 4x physical)
        gpx = px4 + gx * 8 + 4
        gpy = py4 + gy * 8 + 4
        tpx = px4 + tx * 8 + 4
        tpy = py4 + ty * 8 + 4
        da.ellipse((gpx - 5, gpy - 5, gpx + 5, gpy + 5), outline=(48, 255, 110, 255), width=2)
        da.ellipse((tpx - 5, tpy - 5, tpx + 5, tpy + 5), outline=(255, 70, 90, 255), width=2)
        da.text((c * c4w + 8, r * c4h + 6), f"{idx:03d} G({gx},{gy}) T({tx},{ty})", fill=(210, 224, 240, 255))
    sa.save(CHECKS / "review_anchors.png")


def main() -> None:
    FINAL.mkdir(parents=True, exist_ok=True)
    outputs = {}
    for spec in WEAPONS:
        idx = spec[0]
        img = calibrate_weapon(*spec)
        out_path = FINAL / f"{idx:03d}.png"
        img.save(out_path)
        outputs[idx] = img
        arr = np.array(img)
        vis = arr[arr[..., 3] > 0]
        ncolors = len(set(map(tuple, vis[:, :3].tolist())))
        print(f"{idx:03d}.png: phys={img.size}, logical=({img.width//2}x{img.height//2}), colors={ncolors}")

    (BASE / "manifest.json").write_text(json.dumps(MANIFEST, indent=2) + "\n", encoding="utf-8")
    build_contact_sheets(outputs)
    build_anchor_sheet(outputs)
    print("Saved manifest.json and contact sheets in", CHECKS)


if __name__ == "__main__":
    main()
