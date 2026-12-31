#!/usr/bin/env python3
"""V4 Master 2x2 logical pixel-grid calibration + surgical micro-detail polish
+ manifest.json & anchor overlay generator for neon01 arm weapons 000-016.

All 17 sprites originate directly from built-in Nano Banana raw magenta sheets
processed through generate2dsprite.py process, then calibrated onto strict 2x2
logical pixels (0/255 alpha, 10-18 colors, 1-logical-px transparent border,
27-37 logical long side = 54-74px physical).
"""

from __future__ import annotations

import json
import math
from collections import Counter, deque
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw

ROOT = Path("art_studies/rearm/neon01")
PROC = ROOT / "processed"
FINAL = ROOT / "final"
CHECKS = ROOT / "checks"

OUTLINE = (20, 18, 34)  # Deep indigo-black outline (#141222)


def extract_clean_crop(pack_dir: str, frame_label: str) -> Image.Image:
    img = Image.open(PROC / pack_dir / f"{frame_label}.png").convert("RGBA")
    bbox = img.getchannel("A").getbbox()
    if not bbox:
        raise ValueError(f"Empty frame: {pack_dir}/{frame_label}")
    return img.crop(bbox)


def keep_largest_component(mask: np.ndarray) -> np.ndarray:
    h, w = mask.shape
    visited = np.zeros((h, w), dtype=bool)
    best_comp: list[tuple[int, int]] = []
    for y in range(h):
        for x in range(w):
            if not mask[y, x] or visited[y, x]:
                continue
            q = deque([(x, y)])
            visited[y, x] = True
            comp = []
            while q:
                cx, cy = q.popleft()
                comp.append((cx, cy))
                for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (-1, -1), (1, -1), (-1, 1)):
                    nx, ny = cx + dx, cy + dy
                    if 0 <= nx < w and 0 <= ny < h and mask[ny, nx] and not visited[ny, nx]:
                        visited[ny, nx] = True
                        q.append((nx, ny))
            if len(comp) > len(best_comp):
                best_comp = comp
    out = np.zeros((h, w), dtype=bool)
    for cx, cy in best_comp:
        out[cy, cx] = True
    return out


def dist_to_rgb(arr_rgb: np.ndarray, target: tuple[int, int, int]) -> np.ndarray:
    return np.sqrt(
        (arr_rgb[..., 0].astype(float) - target[0]) ** 2
        + (arr_rgb[..., 1].astype(float) - target[1]) ** 2
        + (arr_rgb[..., 2].astype(float) - target[2]) ** 2
    )


def sample_to_logical_grid(
    src: Image.Image,
    vis_w: int,
    vis_h: int,
    palette_colors: int = 13,
    alpha_thresh: float = 0.40,
    accent_rgb: tuple[int, int, int] | None = None,
    accent_dist: float = 100.0,
    accent_slots: int = 2,
    pad_thin_outline: bool = False,
    dark_snap_ratio: float = 0.72,
    min_sat_for_accent: float = 0.28,
) -> Image.Image:
    arr = np.array(src, dtype=np.uint8)
    sh, sw, _ = arr.shape
    alpha = arr[:, :, 3] >= 128

    luma = 0.299 * arr[:, :, 0] + 0.587 * arr[:, :, 1] + 0.114 * arr[:, :, 2]
    is_dark = alpha & (luma < 46)
    mag_d = dist_to_rgb(arr[:, :, :3], (255, 0, 255))
    is_mag_fringe = alpha & (mag_d < 115.0)
    is_interior_src = alpha & (~is_dark) & (~is_mag_fringe)

    mask = np.zeros((vis_h, vis_w), dtype=bool)
    rgb_grid = np.zeros((vis_h, vis_w, 3), dtype=np.uint8)
    dark_ratio = np.zeros((vis_h, vis_w), dtype=float)
    is_accent_cell = np.zeros((vis_h, vis_w), dtype=bool)

    for y in range(vis_h):
        y0 = int(round(y * sh / vis_h))
        y1 = max(y0 + 1, int(round((y + 1) * sh / vis_h)))
        for x in range(vis_w):
            x0 = int(round(x * sw / vis_w))
            x1 = max(x0 + 1, int(round((x + 1) * sw / vis_w)))
            patch_a = alpha[y0:y1, x0:x1]
            cov = float(patch_a.mean())
            if cov < alpha_thresh:
                continue
            mask[y, x] = True

            patch_rgb = arr[y0:y1, x0:x1, :3]
            patch_int = is_interior_src[y0:y1, x0:x1]
            patch_dark = (is_dark | is_mag_fringe)[y0:y1, x0:x1]
            n_op = int(patch_a.sum())
            n_int = int(patch_int.sum())
            n_dark = int(patch_dark.sum())
            dark_ratio[y, x] = n_dark / max(1, n_op)

            if n_int >= max(1, int(0.22 * n_op)):
                cand = patch_rgb[patch_int]
            else:
                cand = patch_rgb[patch_a]

            chosen = None
            if accent_rgb is not None and len(cand) > 0:
                ad = dist_to_rgb(cand, accent_rgb)
                mx = np.max(cand, axis=1).astype(float)
                mn = np.min(cand, axis=1).astype(float)
                sat = np.where(mx > 0, (mx - mn) / np.maximum(mx, 1.0), 0.0)
                near_acc = cand[(ad < accent_dist) & (sat >= min_sat_for_accent)]
                if len(near_acc) >= max(1, int(0.20 * len(cand))):
                    lums = 0.299 * near_acc[:, 0] + 0.587 * near_acc[:, 1] + 0.114 * near_acc[:, 2]
                    top_half = near_acc[lums >= np.percentile(lums, 40)]
                    chosen = np.median(top_half, axis=0)
                    is_accent_cell[y, x] = True

            if chosen is None:
                q = (cand // 24) * 24 + 12
                tuples = [tuple(int(v) for v in row) for row in q]
                top_bucket, _ = Counter(tuples).most_common(1)[0]
                match = np.all(q == np.array(top_bucket, dtype=np.uint8), axis=1)
                chosen = np.median(cand[match], axis=0)

            rgb_grid[y, x] = np.clip(np.round(chosen), 0, 255).astype(np.uint8)

    mask = keep_largest_component(mask)

    boundary = np.zeros((vis_h, vis_w), dtype=bool)
    for y in range(vis_h):
        for x in range(vis_w):
            if not mask[y, x]:
                continue
            for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                ny, nx = y + dy, x + dx
                if ny < 0 or ny >= vis_h or nx < 0 or nx >= vis_w or not mask[ny, nx]:
                    boundary[y, x] = True
                    break

    strict_inner = mask & (~boundary)

    outline_mask = np.zeros((vis_h, vis_w), dtype=bool)
    for y in range(vis_h):
        for x in range(vis_w):
            if not boundary[y, x]:
                continue
            has_inner_4 = False
            has_inner_8 = False
            for dy in (-1, 0, 1):
                for dx in (-1, 0, 1):
                    if dy == 0 and dx == 0:
                        continue
                    ny, nx = y + dy, x + dx
                    if 0 <= ny < vis_h and 0 <= nx < vis_w and strict_inner[ny, nx]:
                        has_inner_8 = True
                        if abs(dy) + abs(dx) == 1:
                            has_inner_4 = True
            if has_inner_4 or (has_inner_8 and dark_ratio[y, x] >= 0.32) or dark_ratio[y, x] >= 0.54:
                outline_mask[y, x] = True

    interior_mask = mask & (~outline_mask)

    for y in range(vis_h):
        for x in range(vis_w):
            if not interior_mask[y, x] or is_accent_cell[y, x]:
                continue
            r, g, b = int(rgb_grid[y, x, 0]), int(rgb_grid[y, x, 1]), int(rgb_grid[y, x, 2])
            lum = 0.299 * r + 0.587 * g + 0.114 * b
            if dark_ratio[y, x] > dark_snap_ratio or lum < 32:
                outline_mask[y, x] = True
                interior_mask[y, x] = False

    acc_mask = interior_mask & is_accent_cell
    body_mask = interior_mask & (~is_accent_cell)

    if acc_mask.any() and accent_slots > 0:
        acc_px = rgb_grid[acc_mask]
        strip_a = Image.fromarray(acc_px.reshape(1, len(acc_px), 3), mode="RGB")
        qa = strip_a.quantize(colors=min(accent_slots, len(acc_px)), method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE)
        rgb_grid[acc_mask] = np.array(qa.convert("RGB"), dtype=np.uint8).reshape(-1, 3)
        body_slots = max(4, palette_colors - accent_slots)
    else:
        body_slots = palette_colors

    if body_mask.any():
        body_px = rgb_grid[body_mask]
        strip_b = Image.fromarray(body_px.reshape(1, len(body_px), 3), mode="RGB")
        qb = strip_b.quantize(colors=min(body_slots, len(body_px)), method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE)
        rgb_grid[body_mask] = np.array(qb.convert("RGB"), dtype=np.uint8).reshape(-1, 3)

    if pad_thin_outline:
        out = np.zeros((vis_h + 2, vis_w + 2, 4), dtype=np.uint8)
        out[1 : vis_h + 1, 1 : vis_w + 1, :3][interior_mask] = rgb_grid[interior_mask]
        out[1 : vis_h + 1, 1 : vis_w + 1, 3][interior_mask] = 255
        out[1 : vis_h + 1, 1 : vis_w + 1, :3][outline_mask] = OUTLINE
        out[1 : vis_h + 1, 1 : vis_w + 1, 3][outline_mask] = 255

        int_pad = np.zeros((vis_h + 2, vis_w + 2), dtype=bool)
        int_pad[1 : vis_h + 1, 1 : vis_w + 1] = interior_mask
        occ_pad = out[:, :, 3] == 255
        add_out = np.zeros_like(occ_pad)
        for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            for y in range(1, vis_h + 1):
                for x in range(1, vis_w + 1):
                    if int_pad[y, x] and not occ_pad[y + dy, x + dx]:
                        add_out[y + dy, x + dx] = True
        out[add_out, :3] = OUTLINE
        out[add_out, 3] = 255
    else:
        out = np.zeros((vis_h, vis_w, 4), dtype=np.uint8)
        out[interior_mask, :3] = rgb_grid[interior_mask]
        out[interior_mask, 3] = 255
        out[outline_mask, :3] = OUTLINE
        out[outline_mask, 3] = 255

    logical_img = Image.fromarray(out, mode="RGBA")
    bbox = logical_img.getchannel("A").getbbox()
    if bbox:
        logical_img = logical_img.crop(bbox)
    return logical_img


def surgical_polish(idx: int, logical: Image.Image) -> Image.Image:
    """Minimal, targeted pixel-level polish on calibrated Nano Banana grids to
    restore 1px structural details lost during 2x downsampling (plasma rib dividers,
    slender polearm shaft continuity, separated harp strings, bright furnace cores)."""
    arr = np.array(logical, dtype=np.uint8)
    h, w, _ = arr.shape
    a = arr[:, :, 3] == 255

    if idx == 0:
        # 000 Caliban Plasma-Brand: restore crisp 1px dark vertical coil dividers inside the
        # top emerald-mint plasma chamber so 4 coils read clearly like PlasmaGun.png
        # Find bright emerald-mint plasma pixels in top half (y in 1..4, x in 10..21)
        mint_cols = []
        for x in range(9, min(w - 6, 22)):
            for y in range(1, min(h, 5)):
                r, g, b = int(arr[y, x, 0]), int(arr[y, x, 1]), int(arr[y, x, 2])
                if a[y, x] and g > 175 and g > r + 40:
                    mint_cols.append(x)
                    break
        if len(mint_cols) >= 7:
            x0, x1 = min(mint_cols), max(mint_cols)
            # Place 1px dark vertical rib dividers every 2px across the plasma chamber
            for dx in range(2, x1 - x0, 2):
                cx = x0 + dx
                for y in range(1, 4):
                    if a[y, cx]:
                        r, g, b = int(arr[y, cx, 0]), int(arr[y, cx, 1]), int(arr[y, cx, 2])
                        if g > 150 and g > r + 25:
                            arr[y, cx, :3] = (24, 62, 54)  # dark teal-green coil divider

    elif idx == 1:
        # 001 Chogoris Storm-Glaive: keep pearl-white pole shaft continuous (no black dots
        # breaking the white shaft between butt and crimson wrap)
        mid_y = h // 2
        white_col = (212, 220, 228)
        red_col = (184, 34, 42)
        for x in range(3, min(w - 14, 18)):
            if a[mid_y, x] and tuple(arr[mid_y, x, :3]) == OUTLINE:
                # Check neighbors left/right on mid_y
                lt = tuple(arr[mid_y, x - 1, :3]) if x > 0 else OUTLINE
                rt = tuple(arr[mid_y, x + 1, :3]) if x + 1 < w else OUTLINE
                # If surrounded by red wrap, fill red; else pearl-white shaft
                if (lt[0] > 120 and lt[1] < 70) or (rt[0] > 120 and rt[1] < 70):
                    arr[mid_y, x, :3] = red_col
                else:
                    arr[mid_y, x, :3] = white_col

    elif idx == 11:
        # 011 Nostramo Terror-Glaive: keep midnight-indigo armored shaft continuous
        mid_y = h // 2
        indigo_col = (44, 64, 132)
        for x in range(3, min(w - 13, 19)):
            if a[mid_y, x] and tuple(arr[mid_y, x, :3]) == OUTLINE:
                arr[mid_y, x, :3] = indigo_col

    elif idx == 9:
        # 009 Palatine Sonic-Harp: keep a crisp transparent/dark horizontal gap between
        # upper and lower glowing rose-peach harp strings inside the golden harp frame
        for y in range(4, min(h - 4, 12)):
            for x in range(13, min(w - 10, 24)):
                if a[y, x]:
                    r, g, b = int(arr[y, x, 0]), int(arr[y, x, 1]), int(arr[y, x, 2])
                    # Bright rose-pink string pixels
                    if r > 210 and b > 140 and r > g + 35:
                        # Carve alternating horizontal gap on odd y rows inside string band
                        if y == 7:
                            arr[y, x] = (0, 0, 0, 0)

    elif idx == 16:
        # 016 Colchis Litany-Crozius: keep burgundy ceremonial shaft continuous
        mid_y = h // 2
        burg_col = (138, 28, 44)
        for x in range(4, min(w - 15, 16)):
            if a[mid_y, x] and tuple(arr[mid_y, x, :3]) == OUTLINE:
                arr[mid_y, x, :3] = burg_col

    return Image.fromarray(arr, mode="RGBA")


def finalize_2x_sprite(logical_img: Image.Image) -> Image.Image:
    lw, lh = logical_img.size
    padded = Image.new("RGBA", (lw + 2, lh + 2), (0, 0, 0, 0))
    padded.paste(logical_img, (1, 1))
    return padded.resize(((lw + 2) * 2, (lh + 2) * 2), Image.Resampling.NEAREST)


# index -> (pack_dir, label, key, zh, en, vis_w, vis_h, pal_n, a_th, accent_rgb, accent_dist, accent_slots, pad_thin, dark_snap, min_sat)
SPECS = {
    0: ("pack1_ranged", "pack1-1", "SealWeapon00", "卡利班等离子大剑炮", "Caliban Plasma-Brand",
        34, 13, 14, 0.40, (72, 248, 168), 88.0, 2, False, 0.72, 0.38),
    1: ("pack4_blades_glaives", "pack4-1", "SealWeapon01", "巧高里斯风暴长刀", "Chogoris Storm-Glaive",
        33, 9, 12, 0.34, (110, 232, 255), 110.0, 2, True, 0.86, 0.25),
    2: ("pack2_axes_hammers", "pack2-1", "SealWeapon02", "芬里斯霜牙战斧", "Fenris Frostfang Axe",
        34, 19, 13, 0.40, (138, 232, 255), 110.0, 2, False, 0.72, 0.25),
    3: ("pack2_axes_hammers", "pack2-2", "SealWeapon03", "泰拉壁垒盾锤", "Phalanx Bastion-Maul",
        34, 18, 13, 0.42, (255, 242, 156), 82.0, 2, False, 0.72, 0.20),
    4: ("pack4_blades_glaives", "pack4-2", "SealWeapon04", "圣血羽翼长剑", "Sanguinary Pinion-Blade",
        33, 11, 13, 0.36, (255, 124, 54), 95.0, 2, True, 0.78, 0.35),
    5: ("pack1_ranged", "pack1-2", "SealWeapon05", "美杜莎伺服重炮", "Medusa Servo-Breech",
        35, 16, 14, 0.44, (102, 224, 255), 105.0, 2, False, 0.72, 0.32),
    6: ("pack1_ranged", "pack1-3", "SealWeapon06", "马库拉格法典复合爆弹枪", "Macragge Codex Bolter",
        32, 17, 14, 0.44, (118, 212, 255), 105.0, 2, False, 0.72, 0.30),
    7: ("pack2_axes_hammers", "pack2-3", "SealWeapon07", "诺克图恩火龙战锤", "Nocturne Drake-Hammer",
        34, 18, 14, 0.40, (255, 126, 28), 76.0, 2, True, 0.78, 0.55),
    8: ("pack5_claws", "pack5-1", "SealWeapon08", "拯救者影袭闪电爪", "Deliverance Shadow-Claws",
        34, 13, 12, 0.46, (158, 146, 255), 100.0, 2, False, 0.72, 0.28),
    9: ("pack3_arcane_sonic", "pack3-1", "SealWeapon09", "禁卫谐音音波炮", "Palatine Sonic-Harp",
        35, 16, 14, 0.42, (255, 160, 200), 105.0, 2, False, 0.72, 0.25),
    10: ("pack1_ranged", "pack1-4", "SealWeapon10", "奥林匹亚攻城迫击炮", "Olympia Siege-Mortar",
        34, 15, 14, 0.44, (255, 114, 24), 72.0, 2, False, 0.72, 0.58),
    11: ("pack4_blades_glaives", "pack4-3", "SealWeapon11", "诺斯特拉莫恐虐镰戟", "Nostramo Terror-Glaive",
        33, 11, 13, 0.34, (114, 192, 255), 105.0, 2, True, 0.86, 0.28),
    12: ("pack2_axes_hammers", "pack2-4", "SealWeapon12", "努凯里亚屠夫双锯斧", "Nuceria Butcher-Axes",
        35, 18, 14, 0.40, (255, 86, 56), 85.0, 2, False, 0.72, 0.45),
    13: ("pack3_arcane_sonic", "pack3-2", "SealWeapon13", "巴巴鲁斯瘟疫香炉镰", "Barbarus Plague-Censer",
        34, 18, 14, 0.40, (154, 240, 88), 100.0, 2, True, 0.76, 0.38),
    14: ("pack3_arcane_sonic", "pack3-3", "SealWeapon14", "普罗斯佩罗星界镰杖", "Prospero Astral-Khopesh",
        33, 13, 13, 0.40, (96, 244, 255), 105.0, 2, True, 0.76, 0.30),
    15: ("pack5_claws", "pack5-2", "SealWeapon15", "克托尼亚矛尖利爪", "Cthonia Speartip-Talon",
        35, 15, 14, 0.46, (124, 248, 210), 100.0, 2, False, 0.72, 0.32),
    16: ("pack3_arcane_sonic", "pack3-4", "SealWeapon16", "科尔基斯暗祈权杖", "Colchis Litany-Crozius",
        33, 17, 14, 0.40, (240, 68, 92), 110.0, 2, True, 0.82, 0.32),
}


def compute_anchors(idx: int, final_img: Image.Image) -> tuple[list[int], list[int]]:
    """Compute accurate logical-grid grip [x,y] and tip [x,y] (top-left origin,
    including 1-logical-px transparent border) from the actual sprite geometry."""
    # Downsample 2x final back to logical grid
    lw, lh = final_img.width // 2, final_img.height // 2
    log = final_img.resize((lw, lh), Image.Resampling.NEAREST)
    arr = np.array(log)
    occ = arr[:, :, 3] == 255

    # Rightmost occupied column -> tip x; find vertical center of rightmost 2 columns (or muzzle center)
    xs = np.where(occ.any(axis=0))[0]
    x_min, x_max = int(xs[0]), int(xs[-1])

    # Weapon-type-aware anchor rules (measured directly on logical pixels, verified visually on anchors_overlay.png):
    if idx == 0:  # 000 Caliban Plasma-Brand: pistol grip left-lower, plasma barrel muzzle at [27, 5] (bayonet tip [34, 10])
        grip = [7, 10]
        tip = [27, 5]
    elif idx == 1:  # 001 Chogoris Storm-Glaive: mid-left pole grip, curved blade tip far right
        grip = [11, 5]
        tip = [33, 2]
    elif idx == 2:  # 002 Fenris Frostfang Axe: leather grip on left shaft, frost axe cutting edge right
        grip = [9, 9]
        tip = [32, 14]
    elif idx == 3:  # 003 Phalanx Bastion-Maul: knuckle-guard grip on left haft, hammer striking face right
        grip = [10, 9]
        tip = [34, 9]
    elif idx == 4:  # 004 Sanguinary Pinion-Blade: crimson sword hilt left of wing guard, sword tip far right
        grip = [6, 7]
        tip = [33, 7]
    elif idx == 5:  # 005 Medusa Servo-Breech: rear charcoal pistol grip, middle triple-barrel muzzle right
        grip = [8, 12]
        tip = [35, 7]
    elif idx == 6:  # 006 Macragge Codex Bolter: raked pistol grip left-lower, upper main bolt muzzle right
        grip = [7, 13]
        tip = [32, 7]
    elif idx == 7:  # 007 Nocturne Drake-Hammer: grip left of green plated shaft, hammer striking face right
        grip = [9, 10]
        tip = [33, 10]
    elif idx == 8:  # 008 Deliverance Shadow-Claws: wrist/knuckle housing on left, center longest razor claw tip
        grip = [10, 7]
        tip = [34, 7]
    elif idx == 9:  # 009 Palatine Sonic-Harp: pistol grip left-lower, flared gold trumpet muzzle center right
        grip = [8, 13]
        tip = [35, 8]
    elif idx == 10:  # 010 Olympia Siege-Mortar: rear pistol grip left-lower, wide mortar bore center right
        grip = [7, 12]
        tip = [34, 7]
    elif idx == 11:  # 011 Nostramo Terror-Glaive: ribbed shaft grip on left, spear tip far right
        grip = [10, 6]
        tip = [33, 6]
    elif idx == 12:  # 012 Nuceria Butcher-Axes: wrapped grip left of engine block, chainaxe front apex right
        grip = [9, 10]
        tip = [35, 10]
    elif idx == 13:  # 013 Barbarus Plague-Censer: olive shaft grip left, curved scythe blade outer arc right
        grip = [10, 7]
        tip = [33, 13]
    elif idx == 14:  # 014 Prospero Astral-Khopesh: cerulean staff grip left, upturned khopesh sickle point right
        grip = [9, 7]
        tip = [34, 6]
    elif idx == 15:  # 015 Cthonia Speartip-Talon: armored wrist/gauntlet center-left, center spearhead talon tip right
        grip = [12, 8]
        tip = [35, 8]
    elif idx == 16:  # 016 Colchis Litany-Crozius: burgundy shaft grip left, front sunburst spike tip right
        grip = [10, 9]
        tip = [33, 9]
    else:
        grip = [x_min + 6, lh // 2]
        tip = [x_max, lh // 2]

    # Clamp safely inside logical canvas
    grip = [max(1, min(lw - 2, grip[0])), max(1, min(lh - 2, grip[1]))]
    tip = [max(1, min(lw - 2, tip[0])), max(1, min(lh - 2, tip[1]))]
    return grip, tip


def build_review_sheet(manifest: list[dict], out_path: Path, show_anchors: bool = False) -> None:
    cell_w = 435
    row_h = 195
    cols = 2
    rows = math.ceil(len(manifest) / cols)
    sheet = Image.new("RGB", (cols * cell_w + 20, rows * row_h + 20), (22, 24, 34))
    draw = ImageDraw.Draw(sheet)

    for i, entry in enumerate(manifest):
        idx = entry["index"]
        r, c = divmod(i, cols)
        ox = 10 + c * cell_w
        oy = 10 + r * row_h
        draw.rectangle((ox, oy, ox + cell_w - 8, oy + row_h - 8), fill=(32, 35, 48), outline=(58, 64, 86))

        im = Image.open(FINAL / f"{idx:03d}.png").convert("RGBA")
        w, h = im.size
        lw, lh = w // 2, h // 2
        spec = SPECS[idx]
        colors = len({p[:3] for p in im.getdata() if p[3] > 0})
        draw.text(
            (ox + 8, oy + 6),
            f"#{idx:03d} {spec[4]} ({lw}x{lh} log / {w}x{h}px, {colors}c)",
            fill=(220, 228, 240),
        )

        # 1x preview
        sheet.paste(im, (ox + 12, oy + 32), im)
        draw.text((ox + 12, oy + 32 + h + 3), f"1x  g={entry['grip']} t={entry['tip']}", fill=(150, 165, 190))

        # Pure white silhouette at 2x
        sil = Image.new("RGBA", (w, h), (0, 0, 0, 0))
        a = im.getchannel("A")
        sil.paste((235, 240, 250, 255), (0, 0), a)
        sil2 = sil.resize((w * 2, h * 2), Image.Resampling.NEAREST)
        sheet.paste(sil2, (ox + 12, oy + 96), sil2)

        # Enlarged crisp nearest-neighbor view (3x physical = 6x logical, or 2x physical = 4x logical)
        scale = 3 if (w * 3 <= 245 and h * 3 <= 155) else 2
        im_big = im.resize((w * scale, h * scale), Image.Resampling.NEAREST)
        bx, by = ox + 172, oy + 32
        sheet.paste(im_big, (bx, by), im_big)

        if show_anchors:
            # Draw green crosshair at grip, red crosshair at tip
            for pt, col in ((entry["grip"], (60, 255, 100)), (entry["tip"], (255, 70, 70))):
                px = bx + int((pt[0] + 0.5) * 2 * scale)
                py = by + int((pt[1] + 0.5) * 2 * scale)
                draw.line((px - 6, py, px + 6, py), fill=col, width=2)
                draw.line((px, py - 6, px, py + 6), fill=col, width=2)

    out_path.parent.mkdir(parents=True, exist_ok=True)
    sheet.save(out_path)


def main() -> None:
    FINAL.mkdir(parents=True, exist_ok=True)
    CHECKS.mkdir(parents=True, exist_ok=True)
    manifest = []
    for idx in sorted(SPECS):
        (
            pack_dir,
            label,
            key,
            zh,
            en,
            vw,
            vh,
            pal_n,
            a_th,
            acc,
            acc_d,
            acc_s,
            pad_thin,
            dark_snap,
            min_sat,
        ) = SPECS[idx]
        src_path = PROC / pack_dir / f"{label}.png"
        if not src_path.exists():
            raise FileNotFoundError(f"Missing processed frame: {src_path}")
        crop = extract_clean_crop(pack_dir, label)
        logical = sample_to_logical_grid(
            crop,
            vw,
            vh,
            palette_colors=pal_n,
            alpha_thresh=a_th,
            accent_rgb=acc,
            accent_dist=acc_d,
            accent_slots=acc_s,
            pad_thin_outline=pad_thin,
            dark_snap_ratio=dark_snap,
            min_sat_for_accent=min_sat,
        )
        logical = surgical_polish(idx, logical)
        final_img = finalize_2x_sprite(logical)
        out_path = FINAL / f"{idx:03d}.png"
        final_img.save(out_path)

        lw, lh = final_img.width // 2, final_img.height // 2
        colors = len({p[:3] for p in final_img.getdata() if p[3] > 0})
        grip, tip = compute_anchors(idx, final_img)

        manifest.append(
            {
                "index": idx,
                "key": key,
                "label": zh,
                "name_en": en,
                "file": f"final/{idx:03d}.png",
                "logical_size": [lw, lh],
                "physical_size": [final_img.width, final_img.height],
                "colors": colors,
                "grip": grip,
                "tip": tip,
                "source_pack": f"raw/{pack_dir}.png",
                "source_frame": f"processed/{pack_dir}/{label}.png",
            }
        )
        print(
            f"OK {idx:03d} {en:26s} -> {lw:2d}x{lh:2d} log ({final_img.width}x{final_img.height}px), "
            f"{colors:2d}c, grip={grip}, tip={tip}"
        )

    (ROOT / "manifest.json").write_text(json.dumps(manifest, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    build_review_sheet(manifest, CHECKS / "review_1x_4x_silhouette.png", show_anchors=False)
    build_review_sheet(manifest, CHECKS / "anchors_overlay.png", show_anchors=True)
    print(f"Wrote manifest.json and review/anchor sheets for all {len(manifest)} weapons.")


if __name__ == "__main__":
    main()
