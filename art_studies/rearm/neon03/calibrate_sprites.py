#!/usr/bin/env python3
"""Deterministic 2x2 logical-pixel calibration (v6: zero magenta fringe + closed #12101C keyline + crisp negative spaces + verified anchors) for neon03."""

from __future__ import annotations

import json
import math
from collections import deque
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw

BASE = Path("/Users/linghe/project/terraria/art_studies/rearm/neon03")
INK = np.array([18, 16, 28], dtype=np.uint8)  # #12101C

# (pack, row, col, arm_index, target_logical_w, target_colors, cov_thresh, height_bonus)
SPECS = [
    ("pack1", 0, 0, 34, 26, 14, 0.36, 1),  # compact dirk
    ("pack1", 0, 1, 35, 32, 15, 0.36, 0),  # breacher maul
    ("pack1", 1, 0, 36, 34, 15, 0.34, 1),  # sabre-buckler
    ("pack2", 0, 0, 37, 37, 15, 0.32, 0),  # pike-halberd
    ("pack1", 1, 1, 38, 32, 15, 0.36, 0),  # hook-cleaver
    ("pack2", 0, 1, 39, 36, 14, 0.33, 0),  # wing-glaives
    ("pack2", 1, 0, 40, 36, 15, 0.35, 0),  # aegis tower-lance
    ("pack3", 0, 0, 41, 36, 15, 0.32, 0),  # phase-scythe
    ("pack3", 0, 1, 42, 36, 15, 0.32, 0),  # furnace chain-flail
    ("pack2", 1, 1, 43, 37, 14, 0.30, 1),  # tempest naginata
    ("pack3", 1, 0, 44, 37, 15, 0.36, 0),  # sun-anvil greatsword
    ("pack3", 1, 1, 45, 37, 14, 0.33, 1),  # void-crowned executioner
]

META = {
    34: ("SealWeapon34", "先锋战壕短刃", "Vanguard Trench Dirk", "pack1", [0, 0]),
    35: ("SealWeapon35", "堡垒破门重槌", "Bastion Breacher Maul", "pack1", [0, 1]),
    36: ("SealWeapon36", "决斗军刀圆盾", "Duelist Sabre-Buckler", "pack1", [1, 0]),
    37: ("SealWeapon37", "战壕长柄戟", "Trench Pike-Halberd", "pack2", [0, 0]),
    38: ("SealWeapon38", "锯齿钩刃砍刀", "Serrated Hook-Cleaver", "pack1", [1, 1]),
    39: ("SealWeapon39", "女武神双翼刃", "Valkyrie Wing-Glaives", "pack2", [0, 1]),
    40: ("SealWeapon40", "神盾塔枪", "Aegis Tower-Lance", "pack2", [1, 0]),
    41: ("SealWeapon41", "相位收割巨镰", "Phase-Scythe Reaver", "pack3", [0, 0]),
    42: ("SealWeapon42", "熔炉链锤", "Furnace Chain-Flail", "pack3", [0, 1]),
    43: ("SealWeapon43", "雷暴薙刀", "Tempest Naginata", "pack2", [1, 1]),
    44: ("SealWeapon44", "旭日铁砧巨剑", "Sun-Anvil Greatsword", "pack3", [1, 0]),
    45: ("SealWeapon45", "虚空冠冕处刑刃", "Void-Crowned Executioner", "pack3", [1, 1]),
}

# Verified logical coordinates (top-left origin, inclusive of 1-cell transparent border)
ANCHORS = {
    34: {"grip": [6, 5], "tip": [24, 6]},
    35: {"grip": [8, 8], "tip": [29, 8]},
    36: {"grip": [6, 6], "tip": [32, 3]},
    37: {"grip": [11, 7], "tip": [34, 7]},
    38: {"grip": [6, 5], "tip": [30, 5]},
    39: {"grip": [10, 6], "tip": [34, 2]},
    40: {"grip": [5, 8], "tip": [33, 8]},
    41: {"grip": [10, 13], "tip": [33, 10]},
    42: {"grip": [6, 7], "tip": [34, 7]},
    43: {"grip": [8, 6], "tip": [35, 2]},
    44: {"grip": [8, 7], "tip": [35, 7]},
    45: {"grip": [7, 8], "tip": [35, 8]},
}


def rgb_to_hsv_stats(rgb: np.ndarray) -> tuple[np.ndarray, np.ndarray]:
    f = rgb.astype(np.float32) / 255.0
    mx = f.max(axis=1)
    mn = f.min(axis=1)
    sat = np.where(mx > 1e-5, (mx - mn) / np.maximum(mx, 1e-5), 0.0)
    return sat, mx


def is_magenta_fringe(r: np.ndarray, g: np.ndarray, b: np.ndarray) -> np.ndarray:
    """Detect #FF00FF-blended chroma fringe (R~B, very low G) without touching royal violet (B >> R)."""
    ri = r.astype(np.int16)
    gi = g.astype(np.int16)
    bi = b.astype(np.int16)
    return (ri > 60) & (bi > 60) & (gi < 42) & (np.abs(ri - bi) <= 36) & (np.minimum(ri, bi) - gi >= 45)


def strip_raw_outer_outline(crop: Image.Image, max_depth: int = 18, dark_val: int = 44) -> np.ndarray:
    arr = np.asarray(crop.convert("RGBA")).copy()
    h, w, _ = arr.shape
    alpha = arr[:, :, 3]
    r, g, b = arr[:, :, 0], arr[:, :, 1], arr[:, :, 2]
    mx = arr[:, :, :3].max(axis=2)
    fringe = is_magenta_fringe(r, g, b)

    # First strip any residual #FF00FF chroma-key fringe
    arr[(alpha >= 128) & fringe] = (0, 0, 0, 0)
    alpha = arr[:, :, 3]

    dist = np.full((h, w), -1, dtype=np.int16)
    q: deque[tuple[int, int]] = deque()
    for y in range(h):
        for x in range(w):
            if alpha[y, x] < 128:
                dist[y, x] = 0
                q.append((x, y))
    for x in range(w):
        for y in (0, h - 1):
            if dist[y, x] == -1 and mx[y, x] < dark_val:
                dist[y, x] = 1
                q.append((x, y))
    for y in range(h):
        for x in (0, w - 1):
            if dist[y, x] == -1 and mx[y, x] < dark_val:
                dist[y, x] = 1
                q.append((x, y))

    while q:
        cx, cy = q.popleft()
        d = dist[cy, cx]
        if d >= max_depth:
            continue
        for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            nx, ny = cx + dx, cy + dy
            if 0 <= nx < w and 0 <= ny < h and dist[ny, nx] == -1:
                if mx[ny, nx] < dark_val:
                    dist[ny, nx] = d + 1
                    q.append((nx, ny))

    arr[dist > 0] = (0, 0, 0, 0)
    return arr


def sample_raw_alpha(crop: Image.Image, ow: int, oh: int) -> np.ndarray:
    arr = np.asarray(crop.convert("RGBA")).copy()
    fringe = is_magenta_fringe(arr[:, :, 0], arr[:, :, 1], arr[:, :, 2])
    arr[fringe, 3] = 0
    sh, sw, _ = arr.shape
    cov = np.zeros((oh, ow), dtype=np.float32)
    for ly in range(oh):
        y0 = int(math.floor(ly * sh / oh))
        y1 = max(y0 + 1, int(math.ceil((ly + 1) * sh / oh)))
        for lx in range(ow):
            x0 = int(math.floor(lx * sw / ow))
            x1 = max(x0 + 1, int(math.ceil((lx + 1) * sw / ow)))
            cov[ly, lx] = float((arr[y0:y1, x0:x1, 3] >= 128).mean())
    return cov


def sample_interior_grid(arr: np.ndarray, iw: int, ih: int, cov_thresh: float = 0.34) -> np.ndarray:
    ys, xs = np.where(arr[:, :, 3] >= 128)
    y0_b, y1_b = int(ys.min()), int(ys.max()) + 1
    x0_b, x1_b = int(xs.min()), int(xs.max()) + 1
    sub = arr[y0_b:y1_b, x0_b:x1_b]
    sh, sw, _ = sub.shape

    out = np.zeros((ih, iw, 4), dtype=np.uint8)
    for ly in range(ih):
        y0 = int(math.floor(ly * sh / ih))
        y1 = max(y0 + 1, int(math.ceil((ly + 1) * sh / ih)))
        for lx in range(iw):
            x0 = int(math.floor(lx * sw / iw))
            x1 = max(x0 + 1, int(math.ceil((lx + 1) * sw / iw)))
            patch = sub[y0:y1, x0:x1]
            mask = patch[:, :, 3] >= 128
            if float(mask.mean()) < cov_thresh:
                continue

            rgb = patch[:, :, :3][mask]
            sat, val = rgb_to_hsv_stats(rgb)
            is_dark_line = val < 0.20
            is_accent = (sat >= 0.45) & (val >= 0.52)
            is_hot = (val >= 0.88) & (sat <= 0.38)

            if float(is_dark_line.mean()) >= 0.55 and float(is_accent.mean()) < 0.22:
                out[ly, lx, :3] = INK
                out[ly, lx, 3] = 255
                continue

            non_dark = rgb[~is_dark_line]
            if len(non_dark) == 0:
                out[ly, lx, :3] = INK
                out[ly, lx, 3] = 255
                continue

            if float(is_accent.mean()) >= 0.22:
                chosen = np.median(rgb[is_accent], axis=0)
            elif float(is_hot.mean()) >= 0.26:
                chosen = np.median(rgb[is_hot], axis=0)
            else:
                vals = non_dark.max(axis=1)
                med_v = np.median(vals)
                band = non_dark[np.abs(vals - med_v) <= 42]
                chosen = np.median(band if len(band) > 0 else non_dark, axis=0)

            out[ly, lx, :3] = np.clip(np.round(chosen), 0, 255).astype(np.uint8)
            out[ly, lx, 3] = 255

    return out


def keep_connected_interior(grid: np.ndarray, min_size: int = 2) -> np.ndarray:
    h, w, _ = grid.shape
    vis = np.zeros((h, w), dtype=bool)
    out = grid.copy()
    for y in range(h):
        for x in range(w):
            if out[y, x, 3] == 0 or vis[y, x]:
                continue
            stack = [(x, y)]
            vis[y, x] = True
            comp = []
            while stack:
                cx, cy = stack.pop()
                comp.append((cx, cy))
                for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (-1, -1), (1, -1), (-1, 1)):
                    nx, ny = cx + dx, cy + dy
                    if 0 <= nx < w and 0 <= ny < h and out[ny, nx, 3] > 0 and not vis[ny, nx]:
                        vis[ny, nx] = True
                        stack.append((nx, ny))
            if len(comp) < min_size:
                for cx, cy in comp:
                    out[cy, cx] = (0, 0, 0, 0)
    return out


def add_closed_keyline_preserve_pinches(interior: np.ndarray, raw_cov: np.ndarray) -> np.ndarray:
    ih, iw, _ = interior.shape
    oh, ow = ih + 2, iw + 2
    out = np.zeros((oh, ow, 4), dtype=np.uint8)
    out[1 : ih + 1, 1 : iw + 1] = interior

    occ = out[:, :, 3] > 0
    outline = np.zeros((oh, ow), dtype=bool)
    for y in range(oh):
        for x in range(ow):
            if occ[y, x]:
                continue
            n_up = y > 0 and occ[y - 1, x]
            n_dn = y + 1 < oh and occ[y + 1, x]
            n_lt = x > 0 and occ[y, x - 1]
            n_rt = x + 1 < ow and occ[y, x + 1]
            if not (n_up or n_dn or n_lt or n_rt):
                continue
            is_pinch = (n_up and n_dn) or (n_lt and n_rt)
            if is_pinch and raw_cov[y, x] < 0.28:
                continue
            outline[y, x] = True

    out[outline, :3] = INK
    out[outline, 3] = 255
    return out


def quantize_palette(grid: np.ndarray, max_colors: int = 15) -> np.ndarray:
    out = grid.copy()
    opaque = out[:, :, 3] > 0
    rgb = out[:, :, :3]
    is_ink = opaque & (rgb.max(axis=2) < 38)
    out[is_ink, :3] = INK

    body_mask = opaque & (~is_ink)
    pts = out[body_mask, :3].astype(np.float32)
    k = max(4, max_colors - 1)
    if len(pts) <= k:
        return out

    sat, val = rgb_to_hsv_stats(pts.astype(np.uint8))
    weights = 1.0 + 2.4 * sat * val

    centers = [pts[int(np.argmax(sat * val))]]
    for _ in range(1, k):
        c_arr = np.stack(centers, axis=0)
        d2 = ((pts[:, None, :] - c_arr[None, :, :]) ** 2).sum(axis=2).min(axis=1)
        idx = int(np.argmax(d2 * weights))
        centers.append(pts[idx])
    centers = np.stack(centers, axis=0)

    for _ in range(25):
        d2 = ((pts[:, None, :] - centers[None, :, :]) ** 2).sum(axis=2)
        labels = d2.argmin(axis=1)
        new_centers = centers.copy()
        for ci in range(k):
            m = labels == ci
            if m.any():
                w_ci = weights[m][:, None]
                new_centers[ci] = (pts[m] * w_ci).sum(axis=0) / w_ci.sum()
        if np.allclose(new_centers, centers, atol=0.25):
            break
        centers = new_centers

    d2 = ((pts[:, None, :] - centers[None, :, :]) ** 2).sum(axis=2)
    labels = d2.argmin(axis=1)
    pal = np.clip(np.round(centers), 0, 255).astype(np.uint8)
    for ci in range(k):
        if pal[ci].max() < 34:
            pal[ci] = INK
    out[body_mask, :3] = pal[labels]
    return out


def apply_targeted_micro_polish(idx: int, grid: np.ndarray, raw_cov: np.ndarray) -> np.ndarray:
    g = grid.copy()
    h, w, _ = g.shape

    if idx == 45:
        # Open the straight negative-space slot between the twin parallel executioner blades (raw_cov == 0 there!)
        for y in range(h // 2 - 2, h // 2 + 2):
            for x in range(w // 2, w):
                if g[y, x, 3] > 0 and np.array_equal(g[y, x, :3], INK) and raw_cov[y, x] < 0.35:
                    g[y, x] = (0, 0, 0, 0)

    if idx == 42:
        # Open all 3 chain-link center holes strictly inside the chain links where raw_cov < 0.42
        for y in range(h // 2 - 2, h // 2 + 2):
            for x in range(11, 24):
                if g[y, x, 3] > 0 and np.array_equal(g[y, x, :3], INK) and raw_cov[y, x] < 0.42:
                    if g[y - 1, x, 3] > 0 and g[y + 1, x, 3] > 0:
                        g[y, x] = (0, 0, 0, 0)

    if idx in (34, 36):
        # Keep knuckle-guard bow hole crisp transparent negative space
        for y in range(h // 2, h - 2):
            for x in range(2, 10):
                if g[y, x, 3] > 0 and np.array_equal(g[y, x, :3], INK) and raw_cov[y, x] < 0.35:
                    if g[y - 1, x, 3] > 0 and g[y + 1, x, 3] > 0:
                        g[y, x] = (0, 0, 0, 0)

    if idx == 35:
        # Keep clean transparent gaps between the 3 molten breacher spikes on the right
        for y in range(4, h - 4):
            for x in range(w - 5, w):
                if g[y, x, 3] > 0 and np.array_equal(g[y, x, :3], INK) and raw_cov[y, x] < 0.32:
                    if g[y - 1, x, 3] > 0 and g[y + 1, x, 3] > 0:
                        g[y, x] = (0, 0, 0, 0)

    if idx == 44:
        # Keep the 4 battle-notch indentations crisp on Sun-Anvil Greatsword blade edges
        for y in (2, h - 3):
            for x in range(18, w - 5):
                if g[y, x, 3] > 0 and np.array_equal(g[y, x, :3], INK) and raw_cov[y, x] < 0.38:
                    if g[y, x - 1, 3] > 0 and g[y, x + 1, 3] > 0:
                        g[y, x] = (0, 0, 0, 0)

    return g


def trim_pad_and_upscale(logical_grid: np.ndarray) -> tuple[Image.Image, np.ndarray]:
    ys, xs = np.where(logical_grid[:, :, 3] > 0)
    tight = logical_grid[ys.min() : ys.max() + 1, xs.min() : xs.max() + 1]
    ch, cw, _ = tight.shape
    padded = np.zeros((ch + 2, cw + 2, 4), dtype=np.uint8)
    padded[1 : ch + 1, 1 : cw + 1] = tight
    im_1x = Image.fromarray(padded, mode="RGBA")
    return im_1x.resize(((cw + 2) * 2, (ch + 2) * 2), Image.Resampling.NEAREST), padded


def make_qc_sheet(
    items: list[tuple[int, Image.Image, dict[str, list[int]] | None]],
    out_path: Path,
    draw_anchors: bool = False,
) -> None:
    row_h = 186
    col_w = 576
    cols = 2
    rows = math.ceil(len(items) / cols)
    sheet = Image.new("RGBA", (cols * col_w, rows * row_h), (28, 30, 42, 255))
    draw = ImageDraw.Draw(sheet)

    for i, (idx, im, anchors) in enumerate(items):
        r, c = divmod(i, cols)
        ox, oy = c * col_w, r * row_h
        draw.rectangle((ox + 2, oy + 2, ox + col_w - 3, oy + row_h - 3), outline=(64, 70, 92, 255))
        lw, lh = im.width // 2, im.height // 2
        colors = len({p[:3] for p in im.getdata() if p[3] > 0})
        a_txt = f" | grip={anchors['grip']} tip={anchors['tip']}" if anchors else ""
        draw.text((ox + 10, oy + 6), f"arm {idx:03d} | {lw}x{lh} ({im.width}x{im.height}px) | {colors}c{a_txt}", fill=(230, 236, 248, 255))

        # 1x on dark bg
        draw.rectangle((ox + 10, oy + 26, ox + 98, oy + 82), fill=(20, 22, 32, 255))
        sheet.alpha_composite(im, (ox + 14, oy + 26 + (56 - im.height) // 2))

        # 1x on light sky bg
        draw.rectangle((ox + 10, oy + 88, ox + 98, oy + 144), fill=(154, 196, 236, 255))
        sheet.alpha_composite(im, (ox + 14, oy + 88 + (56 - im.height) // 2))

        # Pure silhouette at 2x
        sil = Image.new("RGBA", im.size, (0, 0, 0, 0))
        sil.paste((14, 14, 22, 255), (0, 0), im.getchannel("A"))
        sil_2x = sil.resize((im.width * 2, im.height * 2), Image.Resampling.NEAREST)
        draw.rectangle((ox + 106, oy + 26, ox + 272, oy + 176), fill=(224, 228, 236, 255))
        sheet.alpha_composite(sil_2x, (ox + 106 + (166 - sil_2x.width) // 2, oy + 26 + (150 - sil_2x.height) // 2))

        scale_phys = 3
        im_big = im.resize((im.width * scale_phys, im.height * scale_phys), Image.Resampling.NEAREST)
        draw.rectangle((ox + 280, oy + 26, ox + col_w - 10, oy + 176), fill=(36, 40, 56, 255))
        bx = ox + 280 + (col_w - 290 - im_big.width) // 2
        by = oy + 26 + (150 - im_big.height) // 2
        sheet.alpha_composite(im_big, (bx, by))

        if draw_anchors and anchors:
            step = 2 * scale_phys
            gx, gy = anchors["grip"]
            tx, ty = anchors["tip"]
            draw.rectangle((bx + gx * step, by + gy * step, bx + (gx + 1) * step - 1, by + (gy + 1) * step - 1), outline=(64, 255, 110, 255), width=2)
            draw.rectangle((bx + tx * step, by + ty * step, bx + (tx + 1) * step - 1, by + (ty + 1) * step - 1), outline=(255, 72, 96, 255), width=2)

    out_path.parent.mkdir(parents=True, exist_ok=True)
    sheet.save(out_path)


def make_4x_showcase(items: list[tuple[int, Image.Image, dict[str, list[int]] | None]], out_path: Path) -> None:
    col_w = 340
    row_h = 190
    cols = 3
    rows = math.ceil(len(items) / cols)
    sheet = Image.new("RGBA", (cols * col_w, rows * row_h), (24, 26, 36, 255))
    draw = ImageDraw.Draw(sheet)

    for i, (idx, im, _) in enumerate(items):
        r, c = divmod(i, cols)
        ox, oy = c * col_w, r * row_h
        key, zh, en, _, _ = META[idx]
        lw, lh = im.width // 2, im.height // 2
        draw.rectangle((ox + 4, oy + 4, ox + col_w - 5, oy + row_h - 5), outline=(58, 64, 86, 255))
        draw.text((ox + 12, oy + 10), f"{idx:03d} {en} ({lw}x{lh} -> {im.width}x{im.height}px)", fill=(232, 238, 250, 255))
        im_4x = im.resize((im.width * 4, im.height * 4), Image.Resampling.NEAREST)
        bx = ox + (col_w - im_4x.width) // 2
        by = oy + 28 + (row_h - 36 - im_4x.height) // 2
        sheet.alpha_composite(im_4x, (bx, by))

    out_path.parent.mkdir(parents=True, exist_ok=True)
    sheet.save(out_path)


def main() -> None:
    final_dir = BASE / "final"
    final_dir.mkdir(parents=True, exist_ok=True)
    items = []
    manifest = []

    for pack, r, c, idx, target_lw, target_colors, cov_th, h_bonus in SPECS:
        clean = Image.open(BASE / "processed" / pack / "raw-sheet-clean.png").convert("RGBA")
        w, h = clean.size
        cw_raw, ch_raw = w // 2, h // 2
        cell = clean.crop((c * cw_raw, r * ch_raw, (c + 1) * cw_raw, (r + 1) * ch_raw))
        bbox = cell.getbbox()
        crop = cell.crop(bbox)

        peeled = strip_raw_outer_outline(crop, max_depth=18, dark_val=44)
        ys, xs = np.where(peeled[:, :, 3] >= 128)
        pw = int(xs.max() - xs.min() + 1)
        ph = int(ys.max() - ys.min() + 1)

        iw = target_lw - 4
        ih = max(5, round(iw * ph / pw)) + h_bonus
        interior = sample_interior_grid(peeled, iw, ih, cov_thresh=cov_th)
        interior = keep_connected_interior(interior, min_size=2)
        raw_cov = sample_raw_alpha(crop, iw + 2, ih + 2)
        outlined = add_closed_keyline_preserve_pinches(interior, raw_cov)
        outlined = apply_targeted_micro_polish(idx, outlined, raw_cov)
        outlined = quantize_palette(outlined, max_colors=target_colors)
        im_final, padded = trim_pad_and_upscale(outlined)

        out_file = final_dir / f"{idx:03d}.png"
        im_final.save(out_file)

        lw, lh = im_final.width // 2, im_final.height // 2
        anc = {
            "grip": [min(lw - 2, max(1, ANCHORS[idx]["grip"][0])), min(lh - 2, max(1, ANCHORS[idx]["grip"][1]))],
            "tip": [min(lw - 2, max(1, ANCHORS[idx]["tip"][0])), min(lh - 2, max(1, ANCHORS[idx]["tip"][1]))],
        }
        opaque_xs = np.where(padded[:, :, 3] > 0)[1]
        right_x = int(opaque_xs.max())
        if idx not in (36, 39, 43):
            anc["tip"][0] = right_x
        else:
            tip_ys = np.where(padded[:, right_x, 3] > 0)[0]
            anc["tip"] = [right_x, int(tip_ys.min())]

        items.append((idx, im_final, anc))
        colors = sorted({f"#{p[0]:02X}{p[1]:02X}{p[2]:02X}" for p in im_final.getdata() if p[3] > 0})
        key, zh, en, pack_id, slot = META[idx]
        raw_file = {
            "pack1": "raw/pack1_034_035_036_038.png",
            "pack2": "raw/pack2_037_039_040_043.png",
            "pack3": "raw/pack3_041_042_044_045.png",
        }[pack_id]
        prompt_file = raw_file.replace(".png", ".prompt.txt")
        manifest.append(
            {
                "index": idx,
                "key": key,
                "label": zh,
                "english_name": en,
                "status": "done",
                "file": f"final/{idx:03d}.png",
                "source": "Neon 的创意和提示词，父线程的内置 image_gen 生成原图；Neon 执行 generate2dsprite process 去底分帧与 2×2 逻辑像素校准及目视质检。",
                "raw_sheet": raw_file,
                "prompt_file": prompt_file,
                "pack": pack_id,
                "slot": slot,
                "logical_size": [lw, lh],
                "physical_size": [im_final.width, im_final.height],
                "color_count": len(colors),
                "grip": anc["grip"],
                "tip": anc["tip"],
            }
        )
        print(f"wrote {out_file.name}: logical={lw}x{lh} physical={im_final.width}x{im_final.height} colors={len(colors)} grip={anc['grip']} tip={anc['tip']}")

    manifest.sort(key=lambda item: item["index"])
    (BASE / "manifest.json").write_text(json.dumps(manifest, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    make_qc_sheet(items, BASE / "qc" / "qc_sheet_final.png", draw_anchors=False)
    make_qc_sheet(items, BASE / "qc" / "anchors_preview.png", draw_anchors=True)
    make_4x_showcase(items, BASE / "qc" / "showcase_4x.png")
    print("wrote manifest.json, qc/qc_sheet_final.png, qc/anchors_preview.png, qc/showcase_4x.png")


if __name__ == "__main__":
    main()
