#!/usr/bin/env python3
"""Deterministic pixel-art calibration and micro-polish from Nano Banana raw sheets
(via generate2dsprite.py process) to strict 2x2 logical-pixel Terraria weapon sprites
for arm 046-057, plus manifest.json and 1x/4x/silhouette/anchor QC sheets."""

from __future__ import annotations

import json
import math
from collections import deque
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw

BASE = Path("/Users/linghe/project/terraria/art_studies/rearm/neon04")
PROCESSED = BASE / "processed"
FINAL = BASE / "final"
QC = BASE / "qc"

INK = (20, 18, 34)  # Deep blackish-indigo keyline (#141222)

# Target logical CONTENT dimensions (final canvas adds +2 logical cells = 1-cell transparent border all around).
WEAPON_SPECS = [
    # (index, pack, slot, name, key, max_w, max_h, n_colors, alpha_thresh, hot_mode, allow_purple)
    (46, "pack1_046-049", 0, "战壕自动步枪",   "SealWeapon46", 34, 14, 14, 0.44, "amber_dots", False),
    (47, "pack1_046-049", 1, "破门战斗霰弹枪", "SealWeapon47", 33, 14, 14, 0.44, "red_orange", False),
    (48, "pack1_046-049", 2, "圣炉喷火器",     "SealWeapon48", 34, 15, 15, 0.42, "warm",       False),
    (49, "pack1_046-049", 3, "守望长管激光枪", "SealWeapon49", 35, 13, 14, 0.42, "crimson",    False),
    (50, "pack2_050-053", 0, "双联风暴爆弹枪", "SealWeapon50", 29, 18, 14, 0.45, "gold",       False),
    (51, "pack2_050-053", 1, "尖塔毒针步枪",   "SealWeapon51", 35, 15, 14, 0.40, "emerald",    True),
    (52, "pack2_050-053", 2, "电磁电弧卡宾枪", "SealWeapon52", 35, 13, 15, 0.42, "cyan",       False),
    (53, "pack2_050-053", 3, "旋转突击机炮",   "SealWeapon53", 35, 17, 15, 0.44, "amber",      False),
    (54, "pack3_054-057", 0, "热能射线长炮",   "SealWeapon54", 34, 15, 15, 0.44, "fire",       False),
    (55, "pack3_054-057", 1, "脉冲加速卡宾枪", "SealWeapon55", 34, 15, 14, 0.44, "cyan",       False),
    (56, "pack3_054-057", 2, "引力通量炮",     "SealWeapon56", 34, 17, 15, 0.42, "violet",     True),
    (57, "pack3_054-057", 3, "双轨攻城狙击炮", "SealWeapon57", 35, 14, 15, 0.44, "cyan",       False),
]

# Verified logical grid anchors (top-left origin including the 1-cell transparent border).
# grip: where the player's trigger hand holds the pistol/spade grip.
# tip: exact muzzle exit on the far right (+X).
ANCHORS = {
    46: {"grip": [9, 8],  "tip": [34, 3]},
    47: {"grip": [8, 9],  "tip": [33, 3]},
    48: {"grip": [10, 9], "tip": [33, 4]},
    49: {"grip": [10, 8], "tip": [35, 5]},
    50: {"grip": [5, 12], "tip": [29, 6]},
    51: {"grip": [9, 9],  "tip": [34, 5]},
    52: {"grip": [10, 8], "tip": [35, 4]},
    53: {"grip": [3, 8],  "tip": [35, 8]},
    54: {"grip": [9, 10], "tip": [34, 6]},
    55: {"grip": [11, 10],"tip": [34, 6]},
    56: {"grip": [9, 12], "tip": [34, 7]},
    57: {"grip": [10, 9], "tip": [35, 6]},
}


def rgb_to_hsv_np(rgb: np.ndarray) -> tuple[np.ndarray, np.ndarray, np.ndarray]:
    r, g, b = rgb[..., 0], rgb[..., 1], rgb[..., 2]
    mx = np.maximum(np.maximum(r, g), b)
    mn = np.minimum(np.minimum(r, g), b)
    df = mx - mn
    h = np.zeros_like(mx)
    mask = df > 1e-6
    rm = mask & (mx == r)
    gm = mask & (mx == g)
    bm = mask & (mx == b)
    h[rm] = (60.0 * ((g[rm] - b[rm]) / df[rm]) + 360.0) % 360.0
    h[gm] = 60.0 * ((b[gm] - r[gm]) / df[gm]) + 120.0
    h[bm] = 60.0 * ((r[bm] - g[bm]) / df[bm]) + 240.0
    s = np.where(mx > 1e-6, df / mx, 0.0)
    return h, s, mx


def keep_largest_component(rgba: np.ndarray) -> np.ndarray:
    h, w, _ = rgba.shape
    alpha = rgba[:, :, 3] > 0
    visited = np.zeros((h, w), dtype=bool)
    best_pixels = []
    for y in range(h):
        for x in range(w):
            if not alpha[y, x] or visited[y, x]:
                continue
            q = deque([(x, y)])
            visited[y, x] = True
            comp = []
            while q:
                cx, cy = q.popleft()
                comp.append((cx, cy))
                for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                    nx, ny = cx + dx, cy + dy
                    if 0 <= nx < w and 0 <= ny < h and alpha[ny, nx] and not visited[ny, nx]:
                        visited[ny, nx] = True
                        q.append((nx, ny))
            if len(comp) > len(best_pixels):
                best_pixels = comp
    out = np.zeros_like(rgba)
    for x, y in best_pixels:
        out[y, x] = rgba[y, x]
    return out


def despill_magenta_edge_only(rgba: np.ndarray, allow_purple: bool) -> np.ndarray:
    """Remove pure #FF00FF edge fringe; for non-purple weapons also neutralize subtle JPEG magenta bleed near edges."""
    out = rgba.copy()
    out[:, :, 3] = np.where(out[:, :, 3] >= 128, 255, 0)
    passes = 2 if allow_purple else 4
    for p in range(passes):
        alpha = out[:, :, 3] > 0
        border = np.zeros_like(alpha)
        border[1:, :] |= alpha[1:, :] & (~alpha[:-1, :])
        border[:-1, :] |= alpha[:-1, :] & (~alpha[1:, :])
        border[:, 1:] |= alpha[:, 1:] & (~alpha[:, :-1])
        border[:, :-1] |= alpha[:, :-1] & (~alpha[:, 1:])
        r = out[:, :, 0].astype(np.int32)
        g = out[:, :, 1].astype(np.int32)
        b = out[:, :, 2].astype(np.int32)
        dist = np.sqrt((r - 255) ** 2 + g**2 + (b - 255) ** 2)
        if p < 2:
            fringe = border & (dist < 115) & (r > g + 55) & (b > g + 55)
            out[fringe] = (0, 0, 0, 0)
        elif not allow_purple:
            # Neutralize purplish JPEG chroma bleed on dark/grey edge pixels to deep indigo ink
            bleed = border & (r > g + 26) & (b > g + 26) & (b > r - 18) & (r < 180)
            out[bleed] = (*INK, 255)
    return keep_largest_component(out)


def is_hot_accent(rgb_u8: np.ndarray, mode: str) -> np.ndarray:
    rgb = rgb_u8.astype(np.float32) / 255.0
    h, s, v = rgb_to_hsv_np(rgb)
    if mode == "cyan":
        return (h >= 165) & (h <= 225) & (s >= 0.42) & (v >= 0.62)
    if mode == "emerald":
        return (h >= 82) & (h <= 162) & (s >= 0.42) & (v >= 0.52)
    if mode == "violet":
        is_vio = (h >= 245) & (h <= 315) & (v >= 0.62) & (s >= 0.16)
        is_core_white = (v >= 0.88) & (s <= 0.30)
        return is_vio | is_core_white
    if mode == "crimson":
        return ((h <= 18) | (h >= 340)) & (s >= 0.55) & (v >= 0.58)
    if mode == "fire":
        return (h <= 52) & (s >= 0.55) & (v >= 0.66)
    if mode == "red_orange":
        return (h <= 42) & (s >= 0.62) & (v >= 0.68)
    if mode == "gold":
        return (h >= 28) & (h <= 56) & (s >= 0.52) & (v >= 0.64)
    if mode == "amber":
        return (h >= 14) & (h <= 50) & (s >= 0.58) & (v >= 0.66)
    if mode == "amber_dots":
        return (h >= 32) & (h <= 58) & (s >= 0.58) & (v >= 0.72)
    return (h >= 18) & (h <= 55) & (s >= 0.55) & (v >= 0.65)


def extract_clean_weapon(pack: str, slot: int, allow_purple: bool) -> np.ndarray:
    pack_dir = PROCESSED / pack
    meta = json.loads((pack_dir / "pipeline-meta.json").read_text())
    finfo = meta["frames"][slot]
    sx0, sy0, sx1, sy1 = finfo["source_box"]
    cx0, cy0, cx1, cy1 = finfo["crop_bbox"]
    clean_sheet = Image.open(pack_dir / "raw-sheet-clean.png").convert("RGBA")
    cell = clean_sheet.crop((sx0, sy0, sx1, sy1))
    cropped = cell.crop((cx0, cy0, cx1, cy1))
    arr = despill_magenta_edge_only(np.array(cropped), allow_purple)
    ys, xs = np.where(arr[:, :, 3] > 0)
    return arr[ys.min() : ys.max() + 1, xs.min() : xs.max() + 1]


def downsample_weapon(arr: np.ndarray, max_w: int, max_h: int, alpha_thresh: float, hot_mode: str) -> tuple[np.ndarray, np.ndarray]:
    src_h, src_w, _ = arr.shape
    scale = min(max_w / src_w, max_h / src_h)
    out_w = max(8, int(round(src_w * scale)))
    out_h = max(6, int(round(src_h * scale)))

    grid = np.zeros((out_h, out_w, 4), dtype=np.uint8)
    hot_mask = np.zeros((out_h, out_w), dtype=bool)
    ink_ratio = np.zeros((out_h, out_w), dtype=np.float32)

    for gy in range(out_h):
        y0 = int(math.floor(gy * src_h / out_h))
        y1 = max(y0 + 1, int(math.ceil((gy + 1) * src_h / out_h)))
        for gx in range(out_w):
            x0 = int(math.floor(gx * src_w / out_w))
            x1 = max(x0 + 1, int(math.ceil((gx + 1) * src_w / out_w)))
            patch = arr[y0:y1, x0:x1]
            alpha = patch[:, :, 3] > 0
            cov = float(alpha.mean())
            if cov < alpha_thresh:
                continue

            op_rgb = patch[:, :, :3][alpha]
            luma = 0.299 * op_rgb[:, 0] + 0.587 * op_rgb[:, 1] + 0.114 * op_rgb[:, 2]
            ink_px = (luma < 48) & (op_rgb.max(axis=1) < 68)
            hot_px = is_hot_accent(op_rgb, hot_mode) & (~ink_px)
            fill_px = (~ink_px) & (~hot_px)
            ink_ratio[gy, gx] = float(ink_px.mean())

            hot_min_frac = 0.12 if hot_mode in ("amber_dots", "crimson") else 0.18
            if hot_px.sum() >= max(2, int(hot_min_frac * len(op_rgb))):
                h_cols = op_rgb[hot_px]
                hl = 0.299 * h_cols[:, 0] + 0.587 * h_cols[:, 1] + 0.114 * h_cols[:, 2]
                pick_idx = np.argsort(hl)[int(0.72 * (len(hl) - 1))]
                c = h_cols[pick_idx]
                grid[gy, gx] = (c[0], c[1], c[2], 255)
                hot_mask[gy, gx] = True
            elif ink_px.mean() >= 0.52:
                grid[gy, gx] = (*INK, 255)
            else:
                src_cols = op_rgb[fill_px] if fill_px.any() else op_rgb
                med = np.median(src_cols, axis=0)
                dists = np.sum((src_cols.astype(np.float32) - med) ** 2, axis=1)
                c = src_cols[int(np.argmin(dists))]
                grid[gy, gx] = (c[0], c[1], c[2], 255)

    grid = keep_largest_component(grid)
    hot_mask &= grid[:, :, 3] > 0

    # Non-bloating outer keyline cleanup
    opaque = grid[:, :, 3] > 0
    ext = np.zeros_like(opaque)
    ext[0, :] |= opaque[0, :]
    ext[-1, :] |= opaque[-1, :]
    ext[:, 0] |= opaque[:, 0]
    ext[:, -1] |= opaque[:, -1]
    ext[1:, :] |= opaque[1:, :] & (~opaque[:-1, :])
    ext[:-1, :] |= opaque[:-1, :] & (~opaque[1:, :])
    ext[:, 1:] |= opaque[:, 1:] & (~opaque[:, :-1])
    ext[:, :-1] |= opaque[:, :-1] & (~opaque[:, 1:])

    nbr_count = np.zeros((out_h, out_w), dtype=np.int32)
    nbr_count[1:, :] += opaque[:-1, :].astype(np.int32)
    nbr_count[:-1, :] += opaque[1:, :].astype(np.int32)
    nbr_count[:, 1:] += opaque[:, :-1].astype(np.int32)
    nbr_count[:, :-1] += opaque[:, 1:].astype(np.int32)

    snap_ink = ext & (~hot_mask) & (ink_ratio >= 0.24) & (nbr_count >= 2)
    grid[snap_ink] = (*INK, 255)

    ys, xs = np.where(grid[:, :, 3] > 0)
    return grid[ys.min() : ys.max() + 1, xs.min() : xs.max() + 1], hot_mask[ys.min() : ys.max() + 1, xs.min() : xs.max() + 1]


def quantize_palette(grid: np.ndarray, hot_mask: np.ndarray, n_colors: int) -> np.ndarray:
    out = grid.copy()
    opaque = out[:, :, 3] > 0
    is_ink = opaque & (
        (out[:, :, 0] == INK[0]) & (out[:, :, 1] == INK[1]) & (out[:, :, 2] == INK[2])
    )
    hot_sel = opaque & (~is_ink) & hot_mask
    body_sel = opaque & (~is_ink) & (~hot_mask)

    def kmeans_quant(pixels: np.ndarray, k: int) -> np.ndarray:
        if len(pixels) == 0 or k <= 0:
            return pixels
        uniq = np.unique(pixels, axis=0)
        if len(uniq) <= k:
            return pixels
        pts = pixels.astype(np.float32)
        w = np.array([0.30, 0.59, 0.11], dtype=np.float32)
        centers = [pts[int(np.argmax(np.sum(pts * w, axis=1)))]]
        for _ in range(1, k):
            d2 = np.min([np.sum(((pts - c) ** 2) * w, axis=1) for c in centers], axis=0)
            centers.append(pts[int(np.argmax(d2))])
        centers = np.array(centers, dtype=np.float32)
        for _ in range(20):
            d2 = np.stack([np.sum(((pts - c) ** 2) * w, axis=1) for c in centers], axis=1)
            labels = np.argmin(d2, axis=1)
            for ci in range(k):
                m = labels == ci
                if m.any():
                    centers[ci] = pts[m].mean(axis=0)
        d2 = np.stack([np.sum(((pts - c) ** 2) * w, axis=1) for c in centers], axis=1)
        labels = np.argmin(d2, axis=1)
        return np.clip(np.round(centers[labels]), 0, 255).astype(np.uint8)

    hot_k = 3 if hot_sel.sum() >= 6 else (2 if hot_sel.sum() >= 2 else (1 if hot_sel.sum() == 1 else 0))
    body_k = max(6, n_colors - 1 - hot_k)

    if body_sel.any():
        out[:, :, :3][body_sel] = kmeans_quant(out[:, :, :3][body_sel], body_k)
    if hot_sel.any():
        out[:, :, :3][hot_sel] = kmeans_quant(out[:, :, :3][hot_sel], hot_k)
    return out


def polish_padded_logical(idx: int, padded: np.ndarray) -> np.ndarray:
    """Surgical 1-logical-pixel micro-polish on the padded logical grid (already includes 1-cell border).
    Preserves the Nano Banana artwork while fixing tiny JPEG fringe pixels, opening clean structural
    notches, and sharpening signature accents at 1x."""
    g = padded.copy()
    h, w, _ = g.shape

    def set_px(x: int, y: int, rgba: tuple[int, int, int, int]) -> None:
        if 1 <= x < w - 1 and 1 <= y < h - 1:
            g[y, x] = rgba

    def pick_existing(target_rgb: tuple[int, int, int]) -> tuple[int, int, int, int]:
        """Return the closest color already present in this sprite's palette so color count stays tight."""
        op = g[g[:, :, 3] > 0][:, :3]
        uniq = np.unique(op, axis=0)
        t = np.array(target_rgb, dtype=np.float32)
        d = np.sum((uniq.astype(np.float32) - t) ** 2, axis=1)
        c = uniq[int(np.argmin(d))]
        return (int(c[0]), int(c[1]), int(c[2]), 255)

    ink4 = (*INK, 255)
    clr = (0, 0, 0, 0)

    if idx == 46:
        # Clean stray dot under grenade launcher & sharpen steel muzzle brake tip
        set_px(19, 9, clr)
        steel_hi = pick_existing((180, 190, 204))
        steel_mid = pick_existing((112, 120, 134))
        set_px(32, 3, steel_hi)
        set_px(33, 3, steel_mid)
        set_px(34, 3, steel_hi)

    elif idx == 47:
        # Restore crimson top casing stripe & crisp toothed breacher muzzle crown
        crimson = pick_existing((196, 48, 52))
        steel_hi = pick_existing((196, 202, 214))
        for x in (13, 14, 15, 16):
            set_px(x, 2, crimson)
        # Crisp breacher muzzle teeth (upper tooth y=2, notch y=3, lower tooth y=4)
        set_px(33, 2, steel_hi)
        set_px(33, 3, ink4)
        set_px(33, 4, steel_hi)

    elif idx == 48:
        # Remove tiny orphan dot below grip & tidy top stray dot; keep curved fuel tube clean
        set_px(10, 13, clr)
        bronze_hi = pick_existing((196, 152, 86))
        set_px(31, 10, bronze_hi)

    elif idx == 49:
        # Remove 1 stray dark dot above scope & ensure trigger guard pixel is clean dark indigo
        set_px(10, 1, clr)
        if g[7, 11, 3] > 0:
            set_px(11, 7, ink4)
        crimson = pick_existing((236, 62, 86))
        set_px(20, 2, crimson)
        set_px(21, 2, crimson)
        set_px(35, 5, crimson)

    elif idx == 50:
        # Simplify gold side emblem into a bold non-IP geometric chevron/shield plate
        # and crisp up the twin over-under barrels
        steel_mid = pick_existing((104, 122, 146))
        steel_hi = pick_existing((172, 192, 212))
        gold_hi = pick_existing((232, 184, 68))
        gold_mid = pick_existing((188, 134, 42))
        # Clear any wing tips around the side badge
        for x in (20, 21, 22, 23, 24, 25):
            for y in (4, 5, 6):
                if g[y, x, 3] > 0:
                    set_px(x, y, steel_mid)
        # Clean 4x2 geometric imperial shield plate
        set_px(21, 5, gold_hi)
        set_px(22, 5, gold_hi)
        set_px(23, 5, gold_hi)
        set_px(24, 5, gold_mid)
        set_px(22, 6, gold_mid)
        set_px(23, 6, gold_mid)
        # Crisp twin staggered over-under barrels
        set_px(28, 5, steel_hi)
        set_px(29, 5, steel_hi)
        set_px(27, 6, ink4)
        set_px(28, 6, ink4)
        set_px(29, 6, clr)
        set_px(27, 7, steel_hi)
        set_px(28, 7, steel_mid)
        set_px(29, 7, ink4)

    elif idx == 51:
        # Brighten razor needle tip so it reads cleanly against dark backgrounds
        bone_hi = pick_existing((212, 198, 168))
        emerald = pick_existing((108, 242, 114))
        set_px(32, 5, emerald)
        set_px(33, 5, bone_hi)
        set_px(34, 5, bone_hi)

    elif idx == 52:
        # Neutralize any remaining purple JPEG-fringe pixel next to first copper ring
        steel_mid = pick_existing((118, 128, 144))
        for y in range(1, h - 1):
            for x in range(1, w - 1):
                if g[y, x, 3] > 0:
                    r, gr, b = int(g[y, x, 0]), int(g[y, x, 1]), int(g[y, x, 2])
                    if r > gr + 24 and b > gr + 24:
                        set_px(x, y, steel_mid)

    elif idx == 53:
        # Sharpen 3 vertical molten-orange heat slits on rear motor drum
        # and crisp dark horizontal separators between the 3 stacked rotary barrels
        hot_orange = pick_existing((248, 164, 48))
        steel_hi = pick_existing((178, 188, 202))
        steel_mid = pick_existing((108, 118, 132))
        # 3 heat slits at x=7,9,11, y=9..10
        for sx in (7, 9, 11):
            set_px(sx, 9, hot_orange)
            set_px(sx, 10, hot_orange)
        for gx in (8, 10):
            set_px(gx, 9, ink4)
            set_px(gx, 10, ink4)
        # Clean horizontal grooves between 3 rotary barrels (x=22..31, y=7 and y=9)
        for bx in range(22, 32):
            if bx not in (26, 27):  # keep middle barrel clamp collar intact
                set_px(bx, 6, steel_hi)
                set_px(bx, 7, ink4)
                set_px(bx, 8, steel_mid)
                set_px(bx, 9, ink4)
                set_px(bx, 10, steel_mid)

    elif idx == 54:
        # Clean stray top bell tip dot & separate 3 glowing vermilion radiator coil columns crisply
        set_px(33, 1, clr)
        fire_hi = pick_existing((255, 166, 56))
        fire_mid = pick_existing((238, 92, 42))
        for y in (4, 5, 6, 7):
            set_px(24, y, ink4)
            set_px(26, y, ink4)
            set_px(22, y, fire_hi if y in (5, 6) else fire_mid)
            set_px(23, y, fire_mid)
            set_px(25, y, fire_hi if y in (5, 6) else fire_mid)
            set_px(27, y, fire_hi if y in (5, 6) else fire_mid)

    elif idx == 55:
        # Remove the 4 purple JPEG-fringe edge pixels cleanly
        white_hi = pick_existing((228, 236, 246))
        for y in range(1, h - 1):
            for x in range(1, w - 1):
                if g[y, x, 3] > 0:
                    r, gr, b = int(g[y, x, 0]), int(g[y, x, 1]), int(g[y, x, 2])
                    if r > gr + 20 and b > gr + 20:
                        set_px(x, y, ink4 if y == 3 and x < 26 else white_hi)
        # Clean stray edge dot at (31, 3) and (31, 10) if floating/jagged
        set_px(31, 3, clr)
        set_px(31, 10, clr)

    elif idx == 56:
        # Ensure bright lilac-white singularity center dot pops crisply inside violet core
        core_hi = pick_existing((242, 232, 255))
        set_px(17, 7, core_hi)
        set_px(17, 8, core_hi)

    elif idx == 57:
        # Separate dorsal cyan capacitors into 3 distinct stepped blocks (RailBanks 1-2-3)
        # and clean stray vertical cyan drips in the open twin-rail corridor
        cyan_hi = pick_existing((120, 244, 255))
        set_px(13, 1, clr)
        set_px(13, 2, ink4)
        set_px(16, 1, clr)
        set_px(16, 2, ink4)
        set_px(11, 1, cyan_hi)
        set_px(12, 1, cyan_hi)
        set_px(14, 1, cyan_hi)
        set_px(15, 1, cyan_hi)
        set_px(17, 1, cyan_hi)
        set_px(18, 1, cyan_hi)
        set_px(18, 2, cyan_hi)
        # Clean open horizontal rail corridor at y=6
        for x in range(21, 35):
            set_px(x, 6, clr)
        # Crisp continuous ionized cyan accelerator strip along inner upper rail edge (y=5)
        for x in range(21, 35):
            set_px(x, 5, cyan_hi if x % 2 == 1 else pick_existing((68, 176, 224)))

    return g


def build_qc_sheets(results: list[tuple[int, str, Image.Image]]) -> None:
    QC.mkdir(parents=True, exist_ok=True)
    cols, rows = 4, 3
    cell_w_1x, cell_h_1x = 96, 56
    bg_dark = (26, 28, 38, 255)
    bg_light = (232, 234, 240, 255)

    sheet_1x = Image.new("RGBA", (cols * cell_w_1x, rows * cell_h_1x), bg_dark)
    sheet_4x = Image.new("RGBA", (cols * cell_w_1x * 4, rows * cell_h_1x * 4), bg_dark)
    sheet_anc = Image.new("RGBA", (cols * cell_w_1x * 4, rows * cell_h_1x * 4), bg_dark)
    sheet_sil = Image.new("RGBA", (cols * cell_w_1x * 2, rows * cell_h_1x * 2), bg_light)

    d1 = ImageDraw.Draw(sheet_1x)
    d4 = ImageDraw.Draw(sheet_4x)
    da = ImageDraw.Draw(sheet_anc)
    ds = ImageDraw.Draw(sheet_sil)

    for i, (idx, name, im) in enumerate(results):
        r, c = divmod(i, cols)
        # 1x
        ox = c * cell_w_1x + (cell_w_1x - im.width) // 2
        oy = r * cell_h_1x + (cell_h_1x - im.height) // 2 + 4
        sheet_1x.paste(im, (ox, oy), im)
        d1.text((c * cell_w_1x + 4, r * cell_h_1x + 2), f"{idx:03d} {im.width}x{im.height}", fill=(180, 190, 210, 255))

        # 4x
        im4 = im.resize((im.width * 4, im.height * 4), Image.Resampling.NEAREST)
        ox4 = c * cell_w_1x * 4 + (cell_w_1x * 4 - im4.width) // 2
        oy4 = r * cell_h_1x * 4 + (cell_h_1x * 4 - im4.height) // 2 + 12
        sheet_4x.paste(im4, (ox4, oy4), im4)
        d4.text((c * cell_w_1x * 4 + 12, r * cell_h_1x * 4 + 8), f"{idx:03d} ({im.width//2}x{im.height//2} logic / {im.width}x{im.height}px)", fill=(210, 220, 240, 255))

        # 4x with grip (green) and tip (red) anchor crosshairs
        sheet_anc.paste(im4, (ox4, oy4), im4)
        anc = ANCHORS[idx]
        gx, gy = anc["grip"]
        tx, ty = anc["tip"]
        # Each logical cell = 2 physical px = 8 zoomed px in 4x view; center of cell (x,y) is x*8 + 4
        gpx, gpy = ox4 + gx * 8 + 4, oy4 + gy * 8 + 4
        tpx, tpy = ox4 + tx * 8 + 4, oy4 + ty * 8 + 4
        da.rectangle((ox4 + gx * 8, oy4 + gy * 8, ox4 + gx * 8 + 7, oy4 + gy * 8 + 7), outline=(72, 255, 118, 255), width=2)
        da.line((gpx - 10, gpy, gpx + 10, gpy), fill=(72, 255, 118, 255), width=1)
        da.line((gpx, gpy - 10, gpx, gpy + 10), fill=(72, 255, 118, 255), width=1)
        da.rectangle((ox4 + tx * 8, oy4 + ty * 8, ox4 + tx * 8 + 7, oy4 + ty * 8 + 7), outline=(255, 72, 88, 255), width=2)
        da.line((tpx - 10, tpy, tpx + 10, tpy), fill=(255, 72, 88, 255), width=1)
        da.line((tpx, tpy - 10, tpx, tpy + 10), fill=(255, 72, 88, 255), width=1)
        da.text((c * cell_w_1x * 4 + 12, r * cell_h_1x * 4 + 8), f"{idx:03d} grip={anc['grip']} tip={anc['tip']}", fill=(210, 220, 240, 255))

        # 2x pure black silhouette
        arr = np.array(im)
        sil = np.zeros_like(arr)
        sil[arr[:, :, 3] > 0] = (14, 14, 22, 255)
        im_sil = Image.fromarray(sil, mode="RGBA").resize((im.width * 2, im.height * 2), Image.Resampling.NEAREST)
        oxs = c * cell_w_1x * 2 + (cell_w_1x * 2 - im_sil.width) // 2
        oys = r * cell_h_1x * 2 + (cell_h_1x * 2 - im_sil.height) // 2 + 8
        sheet_sil.paste(im_sil, (oxs, oys), im_sil)
        ds.text((c * cell_w_1x * 2 + 8, r * cell_h_1x * 2 + 4), f"{idx:03d}", fill=(60, 66, 82, 255))

    sheet_1x.save(QC / "contact_1x.png")
    sheet_4x.save(QC / "contact_4x.png")
    sheet_anc.save(QC / "anchors_4x.png")
    sheet_sil.save(QC / "contact_silhouette.png")


def main() -> None:
    FINAL.mkdir(parents=True, exist_ok=True)
    results = []
    manifest = []

    for idx, pack, slot, name, key, max_w, max_h, n_colors, alpha_thresh, hot_mode, allow_purple in WEAPON_SPECS:
        raw_arr = extract_clean_weapon(pack, slot, allow_purple)
        grid, hot_mask = downsample_weapon(raw_arr, max_w, max_h, alpha_thresh, hot_mode)
        grid = quantize_palette(grid, hot_mask, n_colors)

        # Pad by 1 logical cell transparent border on all 4 sides
        gh, gw, _ = grid.shape
        padded = np.zeros((gh + 2, gw + 2, 4), dtype=np.uint8)
        padded[1 : gh + 1, 1 : gw + 1] = grid
        padded = polish_padded_logical(idx, padded)

        im_1x = Image.fromarray(padded, mode="RGBA")
        im_2x = im_1x.resize((padded.shape[1] * 2, padded.shape[0] * 2), Image.Resampling.NEAREST)
        out_path = FINAL / f"{idx:03d}.png"
        im_2x.save(out_path)

        n_uniq = len({tuple(p[:3]) for p in im_2x.getdata() if p[3] > 0})
        anc = ANCHORS[idx]
        manifest.append({
            "index": idx,
            "grip": anc["grip"],
            "tip": anc["tip"],
        })
        print(f"{idx:03d} {name}: logical={im_2x.width//2}x{im_2x.height//2} phys={im_2x.width}x{im_2x.height} colors={n_uniq} grip={anc['grip']} tip={anc['tip']}")
        results.append((idx, name, im_2x))

    (BASE / "manifest.json").write_text(json.dumps(manifest, indent=2) + "\n", encoding="utf-8")
    build_qc_sheets(results)
    print("Wrote manifest.json and QC sheets.")


if __name__ == "__main__":
    main()
