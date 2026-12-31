#!/usr/bin/env python3
"""Deterministic postprocessing, palette calibration, alignment, and QC for VelvetCantorNpc.

Consumes the cleaned outputs produced by generate2dsprite.py process on the two
Nano Banana 2x2 raw sprite sheets, and produces:
  - clean/00.png .. clean/07.png  (original-resolution 512x512 transparent RGBA, defringed)
  - final/00.png .. final/07.png  (native 160x160 transparent RGBA, 80x80 logical 2x2 blocks,
                                   binary alpha, chest/abdomen aligned to (80, 80), 23-color palette)
  - final/velvet_cantor_1x8.png   (8-frame horizontal 1280x160 strip)
  - final/velvet_cantor_2x4.png   (2x4 640x320 grid)
  - qc/*                          (1x, 3x, 4x, silhouette, anchor-crosshair, ref-compare, GIFs)
  - process_params.json & manifest.json
"""

from __future__ import annotations

import json
from collections import deque
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw

ROOT = Path("/Users/linghe/project/terraria/art_studies/rearm/boss-velvet")
S1_CLEAN = ROOT / "process_sheet1" / "raw-sheet-clean.png"
S2_CLEAN = ROOT / "process_sheet2" / "raw-sheet-clean.png"
REF_CAMPAIGN = Path("/Users/linghe/project/terraria/art_studies/rearm/boss-ref/campaign.png")

CLEAN_DIR = ROOT / "clean"
FINAL_DIR = ROOT / "final"
QC_DIR = ROOT / "qc"

# Action ordering matching VelvetCantorNpc combat states
ACTIONS = [
    {"index": 0, "file": "00.png", "sheet": 1, "grid": [0, 0], "key": "hover_idle", "zh": "悬浮待机", "pose": "Hover"},
    {"index": 1, "file": "01.png", "sheet": 1, "grid": [0, 1], "key": "breath_billow", "zh": "呼吸扬袍", "pose": "Hover"},
    {"index": 2, "file": "02.png", "sheet": 1, "grid": [1, 0], "key": "windup_coil", "zh": "蓄力缩臂", "pose": "Windup"},
    {"index": 3, "file": "03.png", "sheet": 1, "grid": [1, 1], "key": "dash_slash", "zh": "突进挥臂", "pose": "Dash"},
    {"index": 4, "file": "04.png", "sheet": 2, "grid": [0, 0], "key": "chant_unfurl", "zh": "吟唱展开", "pose": "Toll"},
    {"index": 5, "file": "05.png", "sheet": 2, "grid": [0, 1], "key": "phase_ascend", "zh": "升阶", "pose": "Transition"},
    {"index": 6, "file": "06.png", "sheet": 2, "grid": [1, 0], "key": "hurt_recoil", "zh": "受创蜷缩", "pose": "Staggered"},
    {"index": 7, "file": "07.png", "sheet": 2, "grid": [1, 1], "key": "death_bow", "zh": "死亡低头", "pose": "Death"},
]

# Paired (name, source_key_rgb, target_render_rgb):
# Matching happens in CIE Lab against source_key_rgb (calibrated to Nano Banana's raw color clusters),
# and renders into target_render_rgb (calibrated to campaign.png's crisp contrast & VelvetPalette!).
# Total: 23 curated colors (strictly within 18-27 range).
PALETTE_SPEC = [
    # 0-1: Coherent dark outline & deepest plum shadow
    ("ink_outline",   (22, 12, 28),   (20, 12, 32)),
    ("void_shadow",   (36, 18, 44),   (38, 20, 58)),
    # 2-6: Deep velvet-purple robes & slate-violet gauntlets/armor
    ("robe_dark",     (52, 24, 58),   (64, 28, 96)),
    ("robe_mid",      (72, 34, 68),   (98, 44, 146)),
    ("robe_bright",   (100, 50, 92),  (138, 72, 192)),
    ("armor_mid",     (78, 66, 86),   (92, 78, 120)),
    ("armor_hi",      (124, 110, 132),(148, 134, 178)),
    # 7-10: Crimson-burgundy inner robes & trailing ribbons
    ("crimson_dark",  (92, 22, 38),   (106, 22, 48)),
    ("crimson_mid",   (116, 30, 46),  (156, 34, 66)),
    ("crimson_bright",(144, 46, 56),  (204, 54, 82)),
    ("crimson_hi",    (174, 76, 74),  (234, 96, 112)),
    # 11-15: Cracked bone-porcelain mask, curved horns, bone shoulders & organ-pipe ribs
    ("bone_deep",     (112, 92, 86),  (112, 92, 102)),
    ("bone_shadow",   (154, 132, 112),(158, 138, 130)),
    ("bone_mid",      (194, 170, 140),(206, 188, 162)),
    ("bone_bright",   (224, 206, 176),(236, 222, 196)),
    ("bone_spec",     (244, 234, 212),(252, 246, 232)),
    # 16-19: Antique tarnished gold trim & gilded organ-rib brass
    ("gold_dark",     (120, 78, 42),  (124, 78, 30)),
    ("gold_mid",      (164, 114, 58), (186, 130, 44)),
    ("gold_bright",   (202, 158, 88), (232, 182, 68)),
    ("gold_spec",     (232, 200, 128),(252, 226, 132)),
    # 20-22: Blazing rose-magenta vocal slit focal accent
    ("rose_deep",     (190, 36, 98),  (198, 34, 112)),
    ("rose_hot",      (248, 68, 140), (255, 76, 168)),
    ("rose_core",     (255, 196, 220),(255, 220, 240)),
]

SRC_KEY_RGB = np.array([row[1] for row in PALETTE_SPEC], dtype=np.float32)
DST_RENDER_RGB = np.array([row[2] for row in PALETTE_SPEC], dtype=np.uint8)
INK_RGB = PALETTE_SPEC[0][2]

LOGICAL_SIZE = 80
NATIVE_SIZE = 160
SHARED_LOGICAL_SCALE = 70.0 / 480.0  # 480 raw px -> 70 logical px (140 physical px); ~128x138 average boss footprint


def defringe_cell(cell_rgba: np.ndarray) -> np.ndarray:
    """Clean enclosed magenta background pockets and 1-2px magenta JPEG fringe without touching mask rose slit."""
    arr = cell_rgba.copy()
    h, w, _ = arr.shape
    r = arr[:, :, 0].astype(np.float32)
    g = arr[:, :, 1].astype(np.float32)
    b = arr[:, :, 2].astype(np.float32)
    a = arr[:, :, 3]

    dist_mag = np.sqrt((r - 255.0) ** 2 + g ** 2 + (b - 255.0) ** 2)

    # 1. Remove any enclosed interior magenta pockets (high B > 145, low G < 115, excluding upper mask slit y < 200)
    ys_grid = np.arange(h)[:, None]
    enclosed_mag = (a > 0) & (dist_mag < 138.0) & (b > 145.0) & (g < 115.0) & ((ys_grid > 195) | (b > 170.0))
    arr[enclosed_mag] = (0, 0, 0, 0)

    # 2. Flood-fill magenta-tinted JPEG halo pixels directly touching transparent background
    a = arr[:, :, 3]
    is_bg = a == 0
    for _ in range(3):
        nbr_bg = np.zeros((h, w), dtype=bool)
        nbr_bg[1:, :] |= is_bg[:-1, :]
        nbr_bg[:-1, :] |= is_bg[1:, :]
        nbr_bg[:, 1:] |= is_bg[:, :-1]
        nbr_bg[:, :-1] |= is_bg[:, 1:]

        r = arr[:, :, 0].astype(np.float32)
        g = arr[:, :, 1].astype(np.float32)
        b = arr[:, :, 2].astype(np.float32)
        dist_mag = np.sqrt((r - 255.0) ** 2 + g ** 2 + (b - 255.0) ** 2)
        mag_chroma = np.minimum(r, b) - g
        fringe = (~is_bg) & nbr_bg & (
            (dist_mag < 175.0) | ((mag_chroma > 65.0) & (b > 115.0) & (r > 105.0))
        )
        if not np.any(fringe):
            break
        arr[fringe] = (0, 0, 0, 0)
        is_bg = arr[:, :, 3] == 0

    # 3. Keep only largest connected component to drop stray JPEG dust
    alpha_mask = arr[:, :, 3] > 0
    visited = np.zeros((h, w), dtype=bool)
    best_comp = []
    for y in range(h):
        for x in range(w):
            if not alpha_mask[y, x] or visited[y, x]:
                continue
            q = deque([(x, y)])
            visited[y, x] = True
            comp = []
            while q:
                cx, cy = q.popleft()
                comp.append((cx, cy))
                for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                    nx, ny = cx + dx, cy + dy
                    if 0 <= nx < w and 0 <= ny < h and alpha_mask[ny, nx] and not visited[ny, nx]:
                        visited[ny, nx] = True
                        q.append((nx, ny))
            if len(comp) > len(best_comp):
                best_comp = comp

    clean = np.zeros_like(arr)
    for cx, cy in best_comp:
        clean[cy, cx] = arr[cy, cx]

    # 4. De-magenta dark outer edge pixels that absorbed magenta JPEG ringing
    a = clean[:, :, 3]
    is_bg = a == 0
    nbr_bg = np.zeros((h, w), dtype=bool)
    nbr_bg[1:, :] |= is_bg[:-1, :]
    nbr_bg[:-1, :] |= is_bg[1:, :]
    nbr_bg[:, 1:] |= is_bg[:, :-1]
    nbr_bg[:, :-1] |= is_bg[:, 1:]
    r = clean[:, :, 0].astype(np.float32)
    g = clean[:, :, 1].astype(np.float32)
    b = clean[:, :, 2].astype(np.float32)
    ring_dark = (~is_bg) & nbr_bg & ((r + g + b) < 260.0) & ((b - g) > 35.0) & ((r - g) > 35.0)
    clean[ring_dark, 0] = INK_RGB[0]
    clean[ring_dark, 1] = INK_RGB[1]
    clean[ring_dark, 2] = INK_RGB[2]
    clean[clean[:, :, 3] > 0, 3] = 255
    return clean


def find_chest_abdomen_anchor(cell_rgba: np.ndarray, frame_index: int) -> tuple[float, float, dict]:
    """Locate the anatomical chest-abdomen center (midpoint of sternum ribcage & waist belt buckle)."""
    alpha = cell_rgba[:, :, 3] > 0
    ys, xs = np.where(alpha)
    x0, x1, y0, y1 = int(xs.min()), int(xs.max()) + 1, int(ys.min()), int(ys.max()) + 1
    h = y1 - y0

    r = cell_rgba[:, :, 0].astype(np.float32)
    g = cell_rgba[:, :, 1].astype(np.float32)
    b = cell_rgba[:, :, 2].astype(np.float32)

    # Locate the central torso column via longest contiguous opaque run across the chest/waist band
    run_centers = []
    for y in range(int(y0 + 0.42 * h), int(y0 + 0.60 * h)):
        row = alpha[y]
        best_len = 0
        best_mid = None
        cur_start = None
        for x in range(x0, x1 + 1):
            val = row[x] if x < x1 else False
            if val and cur_start is None:
                cur_start = x
            elif not val and cur_start is not None:
                seg_len = x - cur_start
                if seg_len > best_len:
                    best_len = seg_len
                    best_mid = 0.5 * (cur_start + x - 1)
                cur_start = None
        if best_mid is not None and best_len >= 40:
            run_centers.append(best_mid)

    torso_x = float(np.median(run_centers)) if run_centers else 0.5 * (x0 + x1)

    xs_grid = np.arange(cell_rgba.shape[1])[None, :]
    # Search window centered on torso_x (use slightly wider right reach on slumped Frame 07 where arms hang left)
    search_x = torso_x + (14.0 if frame_index == 7 else 0.0)
    in_core_x = np.abs(xs_grid - search_x) <= 46

    bone_mask = alpha & in_core_x & (r > 155) & (g > 130) & (b > 85)
    rib_band = np.zeros_like(alpha)
    rib_band[int(y0 + 0.30 * h):int(y0 + 0.52 * h), :] = True
    ry, rx = np.where(bone_mask & rib_band)
    rib_cx = float(rx.mean()) if len(rx) else search_x
    rib_cy = float(ry.mean()) if len(ry) else y0 + 0.42 * h

    gold_mask = alpha & (np.abs(xs_grid - search_x) <= 34) & (r > 140) & (g > 100) & (b < 95) & ((r - b) > 55)
    belt_band = np.zeros_like(alpha)
    belt_band[int(y0 + 0.53 * h):int(y0 + 0.65 * h), :] = True
    by, bx = np.where(gold_mask & belt_band)
    belt_cx = float(bx.mean()) if len(bx) else search_x
    belt_cy = float(by.mean()) if len(by) else y0 + 0.59 * h

    anchor_x = 0.45 * rib_cx + 0.55 * belt_cx
    anchor_y = 0.45 * rib_cy + 0.55 * belt_cy

    info = {
        "raw_bbox": [x0, y0, x1, y1],
        "raw_size": [x1 - x0, y1 - y0],
        "torso_x": round(torso_x, 2),
        "rib_center": [round(rib_cx, 2), round(rib_cy, 2)],
        "belt_center": [round(belt_cx, 2), round(belt_cy, 2)],
        "chest_abdomen_anchor_raw": [round(anchor_x, 2), round(anchor_y, 2)],
    }
    return anchor_x, anchor_y, info


def rgb_to_lab(rgb: np.ndarray) -> np.ndarray:
    c = np.clip(rgb / 255.0, 0.0, 1.0)
    lin = np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)
    x = lin[..., 0] * 0.4124564 + lin[..., 1] * 0.3575761 + lin[..., 2] * 0.1804375
    y = lin[..., 0] * 0.2126729 + lin[..., 1] * 0.7151522 + lin[..., 2] * 0.0721750
    z = lin[..., 0] * 0.0193339 + lin[..., 1] * 0.1191920 + lin[..., 2] * 0.9503041
    x /= 0.95047
    z /= 1.08883
    eps = 0.008856
    kappa = 903.3
    fx = np.where(x > eps, np.cbrt(x), (kappa * x + 16.0) / 116.0)
    fy = np.where(y > eps, np.cbrt(y), (kappa * y + 16.0) / 116.0)
    fz = np.where(z > eps, np.cbrt(z), (kappa * z + 16.0) / 116.0)
    L = 116.0 * fy - 16.0
    a = 500.0 * (fx - fy)
    b = 200.0 * (fy - fz)
    return np.stack([L, a, b], axis=-1)


SRC_KEY_LAB = rgb_to_lab(SRC_KEY_RGB)


def downsample_to_logical(
    clean_rgba: np.ndarray,
    anchor_x: float,
    anchor_y: float,
    scale: float,
    frame_index: int,
) -> tuple[np.ndarray, dict]:
    """Place clean_rgba onto an 80x80 logical pixel grid with chest-abdomen anchor mapped to (40.0, 40.0)."""
    h, w, _ = clean_rgba.shape
    out_rgba = np.zeros((LOGICAL_SIZE, LOGICAL_SIZE, 4), dtype=np.uint8)
    sub = np.linspace(0.1, 0.9, 5)
    inv_s = 1.0 / scale

    r_src = clean_rgba[:, :, 0].astype(np.float32)
    g_src = clean_rgba[:, :, 1].astype(np.float32)
    b_src = clean_rgba[:, :, 2].astype(np.float32)
    a_src = clean_rgba[:, :, 3].astype(np.float32) / 255.0

    is_rose_src = (a_src > 0.5) & (r_src > 185) & (g_src < 115) & (b_src > 70) & (b_src < 210) & ((r_src - g_src) > 100)
    lum_src = 0.299 * r_src + 0.587 * g_src + 0.114 * b_src
    is_dark_src = (a_src > 0.5) & (lum_src < 42.0)

    avg_rgb = np.zeros((LOGICAL_SIZE, LOGICAL_SIZE, 3), dtype=np.float32)
    cov = np.zeros((LOGICAL_SIZE, LOGICAL_SIZE), dtype=np.float32)
    rose_cov = np.zeros((LOGICAL_SIZE, LOGICAL_SIZE), dtype=np.float32)
    dark_cov = np.zeros((LOGICAL_SIZE, LOGICAL_SIZE), dtype=np.float32)
    max_lum = np.zeros((LOGICAL_SIZE, LOGICAL_SIZE), dtype=np.float32)

    for v in range(LOGICAL_SIZE):
        for u in range(LOGICAL_SIZE):
            rx_vals = anchor_x + (u + sub - 40.0) * inv_s
            ry_vals = anchor_y + (v + sub - 40.0) * inv_s
            gx, gy = np.meshgrid(rx_vals, ry_vals)
            ix = np.rint(gx).astype(np.int32)
            iy = np.rint(gy).astype(np.int32)
            valid = (ix >= 0) & (ix < w) & (iy >= 0) & (iy < h)
            if not np.any(valid):
                continue
            vx = ix[valid]
            vy = iy[valid]
            asamp = a_src[vy, vx]
            c_frac = float(asamp.sum()) / 25.0
            cov[v, u] = c_frac
            if c_frac < 0.01:
                continue
            opaque = asamp > 0.5
            if not np.any(opaque):
                continue
            ox, oy = vx[opaque], vy[opaque]
            n_op = float(len(ox))
            dark_cov[v, u] = float(is_dark_src[oy, ox].sum()) / n_op
            rose_cov[v, u] = float(is_rose_src[oy, ox].sum()) / n_op
            max_lum[v, u] = float(lum_src[oy, ox].max())

            # Preserve crisp ink outline when predominantly dark, else use non-dark interior color so highlights stay vibrant
            if dark_cov[v, u] >= 0.54:
                avg_rgb[v, u] = [
                    float(r_src[oy, ox][is_dark_src[oy, ox]].mean()),
                    float(g_src[oy, ox][is_dark_src[oy, ox]].mean()),
                    float(b_src[oy, ox][is_dark_src[oy, ox]].mean()),
                ]
            else:
                non_dark = ~is_dark_src[oy, ox]
                if np.any(non_dark):
                    avg_rgb[v, u] = [
                        float(r_src[oy, ox][non_dark].mean()),
                        float(g_src[oy, ox][non_dark].mean()),
                        float(b_src[oy, ox][non_dark].mean()),
                    ]
                else:
                    avg_rgb[v, u] = [
                        float(r_src[oy, ox].mean()),
                        float(g_src[oy, ox].mean()),
                        float(b_src[oy, ox].mean()),
                    ]

    # Binary alpha mask on 80x80 grid
    mask = cov >= 0.42

    # Keep only largest 8-connected component (removes stray 1px specks)
    visited = np.zeros_like(mask)
    best_comp = []
    for y in range(LOGICAL_SIZE):
        for x in range(LOGICAL_SIZE):
            if not mask[y, x] or visited[y, x]:
                continue
            q = deque([(x, y)])
            visited[y, x] = True
            comp = []
            while q:
                cx, cy = q.popleft()
                comp.append((cx, cy))
                for dx in (-1, 0, 1):
                    for dy in (-1, 0, 1):
                        if dx == 0 and dy == 0:
                            continue
                        nx, ny = cx + dx, cy + dy
                        if 0 <= nx < LOGICAL_SIZE and 0 <= ny < LOGICAL_SIZE and mask[ny, nx] and not visited[ny, nx]:
                            visited[ny, nx] = True
                            q.append((nx, ny))
            if len(comp) > len(best_comp):
                best_comp = comp
    mask = np.zeros_like(mask)
    for cx, cy in best_comp:
        mask[cy, cx] = True

    # Quantize every visible logical pixel against source-key Lab centroids
    lab_img = rgb_to_lab(avg_rgb)
    idx_map = np.full((LOGICAL_SIZE, LOGICAL_SIZE), -1, dtype=np.int32)
    for y in range(LOGICAL_SIZE):
        for x in range(LOGICAL_SIZE):
            if not mask[y, x]:
                continue
            is_upper = y < 32
            if is_upper and frame_index <= 5 and rose_cov[y, x] >= 0.22:
                if rose_cov[y, x] >= 0.55 and avg_rgb[y, x, 0] > 225 and avg_rgb[y, x, 1] > 110:
                    idx_map[y, x] = 22
                elif rose_cov[y, x] >= 0.35:
                    idx_map[y, x] = 21
                else:
                    idx_map[y, x] = 20
                continue
            diff = SRC_KEY_LAB[:20] - lab_img[y, x][None, :]
            d2 = (diff[:, 0] ** 2) * 1.15 + (diff[:, 1] ** 2) * 1.1 + (diff[:, 2] ** 2) * 1.1
            idx_map[y, x] = int(np.argmin(d2))

    # Coherent dark outline pass that protects thin bright horn tips, scythe talons, and ribbon tips!
    perimeter = np.zeros_like(mask)
    for y in range(LOGICAL_SIZE):
        for x in range(LOGICAL_SIZE):
            if not mask[y, x]:
                continue
            for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                nx, ny = x + dx, y + dy
                if nx < 0 or nx >= LOGICAL_SIZE or ny < 0 or ny >= LOGICAL_SIZE or not mask[ny, nx]:
                    perimeter[y, x] = True
                    break

    new_idx = idx_map.copy()
    for y in range(LOGICAL_SIZE):
        for x in range(LOGICAL_SIZE):
            if not perimeter[y, x]:
                continue
            ci = idx_map[y, x]
            if ci in (0, 20, 21, 22):
                continue
            # Check if this perimeter pixel borders an interior (non-perimeter) body pixel
            has_interior = False
            for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                nx, ny = x + dx, y + dy
                if 0 <= nx < LOGICAL_SIZE and 0 <= ny < LOGICAL_SIZE and mask[ny, nx] and not perimeter[ny, nx]:
                    has_interior = True
                    break
            if has_interior:
                # Exterior border of thick anatomy (robes, pauldrons, torso, thick arms): coherent dark outline!
                new_idx[y, x] = 0
            else:
                # Thin 1-2px tip (curving horn tip, scythe claw tip, thin ribbon tip):
                # Keep bright core readable on dark backgrounds unless raw art was predominantly dark outline!
                if dark_cov[y, x] >= 0.42:
                    new_idx[y, x] = 0
                elif ci in (13, 14, 15) and y < 22:
                    # Upper curving horn tip: preserve crisp bone readability (step down 1 shade if specular, never vanish into dark)
                    new_idx[y, x] = max(12, ci - 1)
                elif ci in (5, 6, 13, 14, 15, 9, 10, 18, 19) and max_lum[y, x] > 120:
                    # Thin claw or ribbon highlight tip: keep visible mid-tone edge
                    pass
                else:
                    new_idx[y, x] = 0
    idx_map = new_idx

    # Refine the vocal slit on frames 00..05 -> crisp blazing vertical rose-magenta vocal light slit (NO star/symbol)
    if frame_index <= 5:
        rose_mask = (idx_map >= 20) & (idx_map <= 22)
        rys, rxs = np.where(rose_mask)
        if len(rxs) > 0:
            cx_slit = int(round(float(np.median(rxs))))
            y_min_s, y_max_s = int(rys.min()), int(rys.max())
            # Restore horizontal star flare pixels (both rose and stray crimson cheek bleed) back to bone-porcelain mask shading
            for ry in range(max(0, y_min_s - 2), min(LOGICAL_SIZE, y_max_s + 3)):
                for rx in range(max(0, cx_slit - 3), min(LOGICAL_SIZE, cx_slit + 4)):
                    if abs(rx - cx_slit) >= 1 and idx_map[ry, rx] in (7, 8, 9, 10, 20, 21, 22):
                        # Only replace if adjacent to bone mask pixels
                        has_bone_nbr = any(
                            0 <= ry + dy < LOGICAL_SIZE
                            and 0 <= rx + dx < LOGICAL_SIZE
                            and idx_map[ry + dy, rx + dx] in (12, 13, 14, 15)
                            for dx in (-1, 0, 1)
                            for dy in (-1, 0, 1)
                        )
                        if has_bone_nbr:
                            idx_map[ry, rx] = 14 if rx <= cx_slit else 13
            mid_y = int(round(float(rys.mean())))
            slit_top = min(y_min_s, mid_y - 2)
            slit_bot = max(y_max_s, mid_y + 2)
            if slit_bot - slit_top > 5:
                slit_top = mid_y - 2
                slit_bot = mid_y + 2
            for sy in range(slit_top, slit_bot + 1):
                if 0 <= sy < LOGICAL_SIZE and mask[sy, cx_slit]:
                    if sy == slit_top or sy == slit_bot:
                        idx_map[sy, cx_slit] = 20  # rose_deep
                    elif sy == mid_y:
                        idx_map[sy, cx_slit] = 22  # rose_core
                    else:
                        idx_map[sy, cx_slit] = 21  # rose_hot
            if frame_index in (2, 4, 5):
                for sy in (mid_y - 1, mid_y):
                    if 0 <= sy < LOGICAL_SIZE and mask[sy, cx_slit]:
                        idx_map[sy, cx_slit] = 22
    elif frame_index == 6:
        # Staggered hurt: locate the vertical dark vocal crack inside the lower-middle porcelain mask (y in 20..28)
        crack_pts = []
        for y in range(20, 29):
            for x in range(38, 52):
                if idx_map[y, x] in (0, 1, 11, 12):
                    left_bone = any(idx_map[y, x - d] in (13, 14, 15) for d in (1, 2) if x - d >= 0)
                    right_bone = any(idx_map[y, x + d] in (13, 14, 15) for d in (1, 2) if x + d < LOGICAL_SIZE)
                    if left_bone and right_bone:
                        crack_pts.append((x, y))
        if crack_pts:
            cx_c = int(round(float(np.median([p[0] for p in crack_pts]))))
            ys_c = sorted([p[1] for p in crack_pts if p[0] == cx_c])
            if ys_c:
                my = ys_c[len(ys_c) // 2]
                idx_map[my, cx_c] = 20
                if my + 1 in ys_c:
                    idx_map[my + 1, cx_c] = 20

    # Assemble logical 80x80 RGBA image using target_render_rgb
    for y in range(LOGICAL_SIZE):
        for x in range(LOGICAL_SIZE):
            ci = idx_map[y, x]
            if ci >= 0:
                rgb = DST_RENDER_RGB[ci]
                out_rgba[y, x] = (int(rgb[0]), int(rgb[1]), int(rgb[2]), 255)

    ys, xs = np.where(out_rgba[:, :, 3] > 0)
    lx0, lx1, ly0, ly1 = int(xs.min()), int(xs.max()) + 1, int(ys.min()), int(ys.max()) + 1
    used_colors = sorted({int(v) for v in idx_map[idx_map >= 0]})
    meta = {
        "logical_bbox": [lx0, ly0, lx1, ly1],
        "logical_size": [lx1 - lx0, ly1 - ly0],
        "physical_bbox": [lx0 * 2, ly0 * 2, lx1 * 2, ly1 * 2],
        "physical_size": [(lx1 - lx0) * 2, (ly1 - ly0) * 2],
        "chest_abdomen_physical": [80, 80],
        "used_color_count": len(used_colors),
        "used_color_indices": used_colors,
        "edges_touched": [
            name
            for name, cond in [
                ("left", lx0 == 0),
                ("top", ly0 == 0),
                ("right", lx1 == LOGICAL_SIZE),
                ("bottom", ly1 == LOGICAL_SIZE),
            ]
            if cond
        ],
    }
    return out_rgba, meta


def save_gif(frames: list[Image.Image], path: Path, duration: int = 200) -> None:
    key = (255, 0, 254)
    w, h = frames[0].size
    stacked = Image.new("RGB", (w, h * len(frames)), key)
    for i, fr in enumerate(frames):
        r, g, b, a = fr.split()
        mask = a.point(lambda v: 255 if v >= 128 else 0)
        stacked.paste(Image.merge("RGB", (r, g, b)), (0, i * h), mask)
    pal = stacked.convert("P", palette=Image.Palette.ADAPTIVE, colors=64, dither=Image.Dither.NONE)
    palette = list(pal.getpalette() or [])
    while len(palette) < 256 * 3:
        palette.append(0)
    key_idx = 0
    best_d = 10**9
    for idx in range(256):
        pr, pg, pb = palette[idx * 3 : idx * 3 + 3]
        d = (pr - key[0]) ** 2 + (pg - key[1]) ** 2 + (pb - key[2]) ** 2
        if d < best_d:
            best_d = d
            key_idx = idx
    if key_idx != 0:
        lut = np.arange(256, dtype=np.uint8)
        lut[0], lut[key_idx] = key_idx, 0
        pal = Image.fromarray(lut[np.array(pal)], mode="P")
        for ch in range(3):
            palette[ch], palette[key_idx * 3 + ch] = palette[key_idx * 3 + ch], palette[ch]
        pal.putpalette(palette)
    gif_frames = [pal.crop((0, i * h, w, (i + 1) * h)) for i in range(len(frames))]
    gif_frames[0].save(
        path,
        format="GIF",
        save_all=True,
        append_images=gif_frames[1:],
        duration=duration,
        loop=0,
        disposal=2,
        transparency=0,
        background=0,
    )


def build_qc_images(final_frames: list[Image.Image]) -> None:
    QC_DIR.mkdir(parents=True, exist_ok=True)
    bg_dark = (36, 29, 48, 255)
    bg_light = (212, 208, 220, 255)

    # 1. 1x dark & light contact sheets (2x4)
    for tag, bg in [("qc_1x_dark.png", bg_dark), ("qc_1x_light.png", bg_light)]:
        grid = Image.new("RGBA", (4 * NATIVE_SIZE, 2 * NATIVE_SIZE), bg)
        for i, fr in enumerate(final_frames):
            r, c = divmod(i, 4)
            grid.paste(fr, (c * NATIVE_SIZE, r * NATIVE_SIZE), fr)
        grid.save(QC_DIR / tag)

    # 2. 3x combined grid & 4x split grids
    scale_z = 3
    zw, zh = NATIVE_SIZE * scale_z, NATIVE_SIZE * scale_z
    grid_3x = Image.new("RGBA", (4 * zw, 2 * zh), bg_dark)
    draw_3x = ImageDraw.Draw(grid_3x)
    for i, fr in enumerate(final_frames):
        r, c = divmod(i, 4)
        up = fr.resize((zw, zh), Image.Resampling.NEAREST)
        ox, oy = c * zw, r * zh
        grid_3x.paste(up, (ox, oy), up)
        draw_3x.rectangle([ox, oy, ox + zw - 1, oy + zh - 1], outline=(70, 58, 92, 255))
    grid_3x.save(QC_DIR / "qc_3x_grid.png")

    for half, subset in [("sheet1_4x", final_frames[:4]), ("sheet2_4x", final_frames[4:])]:
        z4 = NATIVE_SIZE * 4
        canvas = Image.new("RGBA", (2 * z4, 2 * z4), bg_dark)
        for i, fr in enumerate(subset):
            r, c = divmod(i, 2)
            up = fr.resize((z4, z4), Image.Resampling.NEAREST)
            canvas.paste(up, (c * z4, r * z4), up)
        canvas.save(QC_DIR / f"qc_{half}.png")

    # 3. Pure Silhouette check
    sw, sh = NATIVE_SIZE * 2, NATIVE_SIZE * 2
    sil_canvas = Image.new("RGBA", (4 * sw, 2 * sh), (20, 16, 28, 255))
    for i, fr in enumerate(final_frames):
        r, c = divmod(i, 4)
        arr = np.array(fr)
        sil = np.zeros_like(arr)
        sil[arr[:, :, 3] > 0] = (238, 232, 245, 255)
        sil_img = Image.fromarray(sil, "RGBA").resize((sw, sh), Image.Resampling.NEAREST)
        sil_canvas.paste(sil_img, (c * sw, r * sh), sil_img)
    sil_canvas.save(QC_DIR / "qc_silhouettes.png")

    # 4. Anchor alignment & bounding-box overlay
    anc_canvas = Image.new("RGBA", (4 * sw, 2 * sh), bg_dark)
    adraw = ImageDraw.Draw(anc_canvas)
    for i, fr in enumerate(final_frames):
        r, c = divmod(i, 4)
        ox, oy = c * sw, r * sh
        up = fr.resize((sw, sh), Image.Resampling.NEAREST)
        anc_canvas.paste(up, (ox, oy), up)
        adraw.rectangle([ox, oy, ox + sw - 1, oy + sh - 1], outline=(76, 62, 100, 255))
        bb = fr.getchannel("A").getbbox()
        if bb:
            adraw.rectangle(
                [ox + bb[0] * 2, oy + bb[1] * 2, ox + bb[2] * 2 - 1, oy + bb[3] * 2 - 1],
                outline=(240, 200, 70, 200),
            )
        cx, cy = ox + 160, oy + 160
        adraw.line([(ox, cy), (ox + sw - 1, cy)], fill=(80, 240, 210, 180))
        adraw.line([(cx, oy), (cx, oy + sh - 1)], fill=(80, 240, 210, 180))
        adraw.rectangle([cx - 4, cy - 4, cx + 4, cy + 4], outline=(255, 80, 170, 255))
    anc_canvas.save(QC_DIR / "qc_alignment_anchor.png")

    # 5. Side-by-side style comparison with campaign.png
    ref_im = Image.open(REF_CAMPAIGN).convert("RGBA")
    comp_w = max(ref_im.width, 3 * 320)
    comp_h = ref_im.height + 320
    comp = Image.new("RGBA", (comp_w, comp_h), bg_dark)
    comp.paste(ref_im, ((comp_w - ref_im.width) // 2, 0))
    for slot, idx in enumerate([0, 3, 5]):
        up = final_frames[idx].resize((320, 320), Image.Resampling.NEAREST)
        comp.paste(up, (slot * 320 + (comp_w - 960) // 2, ref_im.height), up)
    comp.save(QC_DIR / "qc_ref_compare.png")

    # 6. Animated transparent GIFs
    save_gif(final_frames, QC_DIR / "velvet_all_8_poses.gif", duration=360)
    save_gif([final_frames[0], final_frames[1]], QC_DIR / "velvet_hover_loop.gif", duration=340)


def main() -> None:
    CLEAN_DIR.mkdir(parents=True, exist_ok=True)
    FINAL_DIR.mkdir(parents=True, exist_ok=True)
    QC_DIR.mkdir(parents=True, exist_ok=True)

    s1 = np.array(Image.open(S1_CLEAN).convert("RGBA"))
    s2 = np.array(Image.open(S2_CLEAN).convert("RGBA"))

    final_frames: list[Image.Image] = []
    manifest_frames = []
    all_used_colors: set[int] = set()

    for act in ACTIONS:
        idx = act["index"]
        sheet_arr = s1 if act["sheet"] == 1 else s2
        r, c = act["grid"]
        raw_cell = sheet_arr[r * 512 : (r + 1) * 512, c * 512 : (c + 1) * 512]

        clean_cell = defringe_cell(raw_cell)
        Image.fromarray(clean_cell, "RGBA").save(CLEAN_DIR / act["file"])

        ax, ay, raw_info = find_chest_abdomen_anchor(clean_cell, idx)
        logical_rgba, fin_info = downsample_to_logical(clean_cell, ax, ay, SHARED_LOGICAL_SCALE, idx)
        all_used_colors.update(fin_info["used_color_indices"])

        native_im = Image.fromarray(logical_rgba, "RGBA").resize(
            (NATIVE_SIZE, NATIVE_SIZE), Image.Resampling.NEAREST
        )
        native_im.save(FINAL_DIR / act["file"])
        final_frames.append(native_im)

        entry = {
            **act,
            "clean_path": f"clean/{act['file']}",
            "final_path": f"final/{act['file']}",
            **raw_info,
            **fin_info,
        }
        manifest_frames.append(entry)
        print(
            f"Frame {idx:02d} ({act['key']:13s}): raw={raw_info['raw_size']} "
            f"anchor_raw={raw_info['chest_abdomen_anchor_raw']} -> "
            f"final_phys={fin_info['physical_size']} bbox={fin_info['physical_bbox']} "
            f"colors={fin_info['used_color_count']} edges={fin_info['edges_touched']}"
        )

    strip = Image.new("RGBA", (8 * NATIVE_SIZE, NATIVE_SIZE), (0, 0, 0, 0))
    grid2x4 = Image.new("RGBA", (4 * NATIVE_SIZE, 2 * NATIVE_SIZE), (0, 0, 0, 0))
    for i, fr in enumerate(final_frames):
        strip.paste(fr, (i * NATIVE_SIZE, 0))
        r, c = divmod(i, 4)
        grid2x4.paste(fr, (c * NATIVE_SIZE, r * NATIVE_SIZE))
    strip.save(FINAL_DIR / "velvet_cantor_1x8.png")
    grid2x4.save(FINAL_DIR / "velvet_cantor_2x4.png")

    build_qc_images(final_frames)

    palette_used = [
        {
            "index": i,
            "name": PALETTE_SPEC[i][0],
            "source_key_rgb": list(PALETTE_SPEC[i][1]),
            "render_rgb": list(PALETTE_SPEC[i][2]),
            "hex": f"#{PALETTE_SPEC[i][2][0]:02X}{PALETTE_SPEC[i][2][1]:02X}{PALETTE_SPEC[i][2][2]:02X}",
        }
        for i in sorted(all_used_colors)
    ]

    manifest = {
        "unit": "VelvetCantorNpc",
        "title_zh": "丝绒无面咏者",
        "facing": "3/4 right",
        "canvas_physical": [NATIVE_SIZE, NATIVE_SIZE],
        "canvas_logical": [LOGICAL_SIZE, LOGICAL_SIZE],
        "pixel_pitch": 2,
        "alpha_mode": "binary_0_255",
        "chest_abdomen_anchor_physical": [80, 80],
        "chest_abdomen_anchor_logical": [40, 40],
        "shared_logical_scale": SHARED_LOGICAL_SCALE,
        "total_unique_colors_across_all_frames": len(all_used_colors),
        "palette": palette_used,
        "provenance": {
            "raw_generator": "built-in image-generator (Nano Banana)",
            "style_reference_only": "art_studies/rearm/boss-ref/campaign.png",
            "sheet1_raw": "raw/sheet1_raw.png",
            "sheet2_raw": "raw/sheet2_raw.png",
            "sheet2_identity_reference": "raw/sheet1_raw.png",
            "skill_processor": "/Users/linghe/.codex/skills/generate2dsprite/scripts/generate2dsprite.py process",
            "calibration_script": "scripts/build_boss_velvet.py",
        },
        "frames": manifest_frames,
    }
    (ROOT / "manifest.json").write_text(json.dumps(manifest, indent=2, ensure_ascii=False), encoding="utf-8")

    process_params = {
        "generate2dsprite_sheet1": {
            "input": "raw/sheet1_raw.png",
            "target": "creature",
            "mode": "actions",
            "rows": 2,
            "cols": 2,
            "threshold": 90,
            "edge_threshold": 155,
            "cell_size": 512,
            "fit_scale": 0.90,
            "align": "center",
            "shared_scale": True,
            "component_mode": "largest",
            "component_padding": 4,
            "trim_border": 4,
            "edge_clean_depth": 3,
            "edge_touch_margin": 2,
            "duration": 220,
        },
        "generate2dsprite_sheet2": {
            "input": "raw/sheet2_raw.png",
            "target": "creature",
            "mode": "actions",
            "rows": 2,
            "cols": 2,
            "threshold": 90,
            "edge_threshold": 155,
            "cell_size": 512,
            "fit_scale": 0.90,
            "align": "center",
            "shared_scale": True,
            "component_mode": "largest",
            "component_padding": 4,
            "trim_border": 4,
            "edge_clean_depth": 3,
            "edge_touch_margin": 2,
            "duration": 220,
        },
        "pixel_calibration": {
            "shared_logical_scale": SHARED_LOGICAL_SCALE,
            "logical_canvas": [LOGICAL_SIZE, LOGICAL_SIZE],
            "native_canvas": [NATIVE_SIZE, NATIVE_SIZE],
            "pitch": 2,
            "anchor_rule": "anatomical chest-abdomen midpoint (45% ribcage + 55% waist belt) mapped to logical (40,40) / physical (80,80)",
            "alpha_coverage_threshold": 0.42,
            "palette_color_count": len(all_used_colors),
            "outline_color": "#140C20",
            "palette_calibration": "Source-key Lab centroid matching mapped to campaign.png-grade 23-color Velvet palette",
            "vocal_slit_refinement": "Clean vertical rose-magenta vocal slit on frames 00-05 (removing horizontal star flare), dimmed crack ember on 06, extinguished crack on 07",
        },
    }
    (ROOT / "process_params.json").write_text(json.dumps(process_params, indent=2, ensure_ascii=False), encoding="utf-8")
    print(f"Total unique colors across all 8 frames: {len(all_used_colors)}")


if __name__ == "__main__":
    main()
