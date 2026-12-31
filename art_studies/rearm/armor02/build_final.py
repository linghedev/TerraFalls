#!/usr/bin/env python3
"""Structure-preserving 24x28 logical -> 48x56 physical (2x2 pitch) Terraria sprite
quantizer directly driven by clean/09.png..clean/17.png, plus manifest.json export."""

from __future__ import annotations

import json
import subprocess
from collections import deque
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw

BASE = Path("/Users/linghe/project/terraria/art_studies/rearm/armor02")
CLEAN_DIR = BASE / "clean"
FINAL_DIR = BASE / "final"
PREVIEW_DIR = BASE / "preview"
INSPECT_SCRIPT = Path("/Users/linghe/.codex/skills/terraria-sprite-workflow/scripts/inspect_sprite.py")

LOG_W, LOG_H = 24, 28
PX_PER_CELL_Y = 13.75
PX_PER_CELL_X = 12.0
CLEAN_BOTTOM_Y = 359.0

SUITS = {
    9: {
        "key": "EmperorsChildren", "name_zh": "帝皇之子", "title_en": "Violet Duelist Plate",
        "grid_rc": [0, 0],
        "regalia_colors": {"primary": "#8C2C9A", "trim": "#EABE4C", "accent": "#FF70D6"},
        "silhouette": "Sweeping curved aristocratic helmet plume, scalloped fluted wing-ridge pauldrons, ornate fluted purple-gold chest, compact tucked back sash",
        "outline": (22, 14, 36), "n_colors": 11,
        "visor_fn": lambda r, g, b: (r > 195 and b > 140 and g < 155) or (r > 235 and g > 140 and b > 200),
        "visor_core": (255, 138, 224), "visor_dim": (214, 62, 168), "visor_y": (7, 9),
    },
    10: {
        "key": "IronWarriors", "name_zh": "钢铁勇士", "title_en": "Siege Hazard Heavy Plate",
        "grid_rc": [0, 1],
        "regalia_colors": {"primary": "#626872", "trim": "#E4B424", "accent": "#FF9C38"},
        "silhouette": "Boxy iron-grate siege greathelm, massive hazard-striped fortress pauldrons, heavy hazard belt and reactor backpack, thick trench sabatons",
        "outline": (18, 20, 28), "n_colors": 10,
        "visor_fn": lambda r, g, b: (r > 205 and 60 < g < 190 and b < 90),
        "visor_core": (255, 168, 52), "visor_dim": (224, 92, 24), "visor_y": (7, 9),
    },
    11: {
        "key": "NightLords", "name_zh": "午夜领主", "title_en": "Midnight Terror Plate",
        "grid_rc": [0, 2],
        "regalia_colors": {"primary": "#1E2C66", "trim": "#AC2430", "accent": "#70B2FF"},
        "silhouette": "Swept-back crimson bat-ear wing fins on terror helm, sharp barbed crimson-edged pauldrons, spiked midnight torso, clawed greaves and short dark cape",
        "outline": (14, 16, 32), "n_colors": 11,
        "visor_fn": lambda r, g, b: (b > 200 and g > 170 and r > 105),
        "visor_core": (142, 224, 255), "visor_dim": (74, 152, 242), "visor_y": (7, 9),
    },
    12: {
        "key": "WorldEaters", "name_zh": "吞世者", "title_en": "Crimson Twin-Crest Plate",
        "grid_rc": [1, 0],
        "regalia_colors": {"primary": "#9E181E", "trim": "#C89236", "accent": "#FF4434"},
        "silhouette": "Twin tall flared vertical brass crest-ears on snarling helm, spiked brass-rimmed berserker pauldrons, crossed diagonal brass chest chains",
        "outline": (26, 12, 20), "n_colors": 11,
        "visor_fn": lambda r, g, b: (r > 225 and g > 165 and b < 130),
        "visor_core": (255, 218, 84), "visor_dim": (244, 118, 38), "visor_y": (7, 9),
    },
    13: {
        "key": "DeathGuard", "name_zh": "死亡守卫", "title_en": "Corroded Plague Heavy Plate",
        "grid_rc": [1, 1],
        "regalia_colors": {"primary": "#667C44", "trim": "#A68842", "accent": "#8EE856"},
        "silhouette": "Single central forehead bone horn and respirator snout helm, bulbous corroded dome pauldrons, barrel-chested ribbed heavy plate with chemical tank",
        "outline": (20, 22, 16), "n_colors": 10,
        "visor_fn": lambda r, g, b: (g > 180 and 100 < r < 225 and b < 95),
        "visor_core": (172, 250, 78), "visor_dim": (104, 198, 44), "visor_y": (7, 9),
    },
    14: {
        "key": "ThousandSons", "name_zh": "千子", "title_en": "Cerulean Pharaoh Plate",
        "grid_rc": [1, 2],
        "regalia_colors": {"primary": "#1A7898", "trim": "#E4BA48", "accent": "#5EF4FF"},
        "silhouette": "Tall flat-topped striped blue-and-gold pharaonic crown helm, layered beveled gold-edged pauldrons, arcane chest jewel and crisp waist tabard",
        "outline": (14, 20, 36), "n_colors": 11,
        "visor_fn": lambda r, g, b: (b > 205 and g > 195 and r > 100),
        "visor_core": (128, 250, 255), "visor_dim": (58, 194, 228), "visor_y": (7, 9),
    },
    15: {
        "key": "SonsOfHorus", "name_zh": "荷鲁斯之子", "title_en": "Sea-Green Warlord Heavy Plate",
        "grid_rc": [2, 0],
        "regalia_colors": {"primary": "#348072", "trim": "#E4B84A", "accent": "#78F6D0"},
        "silhouette": "Angular warlord helm with sweeping gold-ringed black topknot, wide layered spiked cataphract pauldrons, faceted heavy chest and armored tassets",
        "outline": (14, 24, 26), "n_colors": 11,
        "visor_fn": lambda r, g, b: (g > 205 and b > 170 and r > 105),
        "visor_core": (148, 252, 220), "visor_dim": (74, 204, 168), "visor_y": (7, 9),
    },
    16: {
        "key": "WordBearers", "name_zh": "怀言者", "title_en": "Burgundy Horned Covenant Plate",
        "grid_rc": [2, 1],
        "regalia_colors": {"primary": "#7E1828", "trim": "#545662", "accent": "#F24A80"},
        "silhouette": "Curved twin cold-iron brow horns on zealot helm, pointed iron-edged pauldrons with cream oath-ribbon, burgundy reliquary cuirass and short parchment tabard",
        "outline": (24, 12, 22), "n_colors": 11,
        "visor_fn": lambda r, g, b: (r > 210 and g < 115 and b < 115 and r - g > 115),
        "visor_core": (255, 102, 92), "visor_dim": (208, 44, 52), "visor_y": (7, 9),
    },
    17: {
        "key": "AlphaLegion", "name_zh": "阿尔法军团", "title_en": "Teal Serpent-Scale Plate",
        "grid_rc": [2, 2],
        "regalia_colors": {"primary": "#1C7E88", "trim": "#B2CAD4", "accent": "#60F8D6"},
        "silhouette": "Sleek serrated dorsal serpent-fin crest helm, overlapping hexagonal-scale silver-trimmed pauldrons, streamlined tactical teal chest and utility belt",
        "outline": (12, 22, 32), "n_colors": 10,
        "visor_fn": lambda r, g, b: (g > 210 and b > 190 and r > 115),
        "visor_core": (138, 254, 228), "visor_dim": (64, 206, 184), "visor_y": (7, 9),
    },
}


def kmeans_palette(pixels: np.ndarray, k: int, seed: int = 42) -> np.ndarray:
    if len(pixels) <= k:
        return pixels.astype(np.uint8)
    rng = np.random.default_rng(seed)
    weights = np.array([0.299, 0.587, 0.114], dtype=np.float32)
    pts = pixels.astype(np.float32)
    centers = [pts[rng.integers(0, len(pts))]]
    for _ in range(1, k):
        dists = np.min([np.sum(((pts - c) ** 2) * weights, axis=1) for c in centers], axis=0)
        probs = dists / (dists.sum() + 1e-9)
        centers.append(pts[rng.choice(len(pts), p=probs)])
    centers = np.array(centers, dtype=np.float32)
    for _ in range(30):
        diff = pts[:, None, :] - centers[None, :, :]
        d2 = np.sum((diff ** 2) * weights, axis=2)
        labels = np.argmin(d2, axis=1)
        new_centers = centers.copy()
        for ci in range(k):
            mask = labels == ci
            if np.any(mask):
                new_centers[ci] = pts[mask].mean(axis=0)
        if np.allclose(new_centers, centers, atol=0.4):
            break
        centers = new_centers
    return np.clip(np.round(centers), 0, 255).astype(np.uint8)


def largest_component(mask: np.ndarray) -> np.ndarray:
    h, w = mask.shape
    visited = np.zeros((h, w), dtype=bool)
    best: list[tuple[int, int]] = []
    for y in range(h):
        for x in range(w):
            if mask[y, x] and not visited[y, x]:
                q = deque([(y, x)])
                visited[y, x] = True
                comp = [(y, x)]
                while q:
                    cy, cx = q.popleft()
                    for dy in (-1, 0, 1):
                        for dx in (-1, 0, 1):
                            if dy == 0 and dx == 0:
                                continue
                            ny, nx = cy + dy, cx + dx
                            if 0 <= ny < h and 0 <= nx < w and mask[ny, nx] and not visited[ny, nx]:
                                visited[ny, nx] = True
                                q.append((ny, nx))
                                comp.append((ny, nx))
                if len(comp) > len(best):
                    best = comp
    out = np.zeros_like(mask)
    for y, x in best:
        out[y, x] = True
    return out


def quantize_suit(suit_id: int) -> tuple[Image.Image, dict]:
    meta = SUITS[suit_id]
    clean_img = Image.open(CLEAN_DIR / f"{suit_id:02d}.png").convert("RGBA")
    arr = np.array(clean_img, dtype=np.uint8)
    ch, cw, _ = arr.shape

    fg_y, fg_x = np.where(arr[:, :, 3] > 0)
    body_mask = (fg_y >= 130) & (fg_y <= 355)
    body_cx = float(np.median(fg_x[body_mask]))

    x_origin = body_cx - (LOG_W / 2.0) * PX_PER_CELL_X
    y_origin = CLEAN_BOTTOM_Y - 26.0 * PX_PER_CELL_Y

    cov = np.zeros((LOG_H, LOG_W), dtype=np.float32)
    non_dark_cov = np.zeros((LOG_H, LOG_W), dtype=np.float32)
    dark_frac = np.zeros((LOG_H, LOG_W), dtype=np.float32)
    visor_hits = np.zeros((LOG_H, LOG_W), dtype=np.int32)
    cell_rgb = np.zeros((LOG_H, LOG_W, 3), dtype=np.float32)

    visor_fn = meta["visor_fn"]
    vy0, vy1 = meta["visor_y"]

    for ly in range(LOG_H):
        sy0 = max(0, int(round(y_origin + ly * PX_PER_CELL_Y)))
        sy1 = min(ch, int(round(y_origin + (ly + 1) * PX_PER_CELL_Y)))
        if sy1 <= sy0:
            continue
        for lx in range(LOG_W):
            sx0 = max(0, int(round(x_origin + lx * PX_PER_CELL_X)))
            sx1 = min(cw, int(round(x_origin + (lx + 1) * PX_PER_CELL_X)))
            if sx1 <= sx0:
                continue
            patch = arr[sy0:sy1, sx0:sx1]
            alpha = patch[:, :, 3] > 0
            total = patch.shape[0] * patch.shape[1]
            c = float(np.sum(alpha)) / max(1, total)
            cov[ly, lx] = c
            if c > 0:
                vis = patch[alpha][:, :3]
                luma = 0.299 * vis[:, 0] + 0.587 * vis[:, 1] + 0.114 * vis[:, 2]
                non_dark = vis[luma >= 42]
                non_dark_cov[ly, lx] = float(len(non_dark)) / max(1, total)
                dark_frac[ly, lx] = float(np.mean(luma < 48))
                if len(non_dark) >= max(2, int(len(vis) * 0.20)):
                    nd_luma = 0.299 * non_dark[:, 0] + 0.587 * non_dark[:, 1] + 0.114 * non_dark[:, 2]
                    sat = non_dark.max(axis=1).astype(np.float32) - non_dark.min(axis=1).astype(np.float32)
                    vivid = non_dark[(sat > 70) & (nd_luma > 75)]
                    if len(vivid) >= max(4, int(len(non_dark) * 0.32)):
                        cell_rgb[ly, lx] = np.median(vivid, axis=0)
                    else:
                        cell_rgb[ly, lx] = np.median(non_dark, axis=0)
                else:
                    cell_rgb[ly, lx] = np.median(vis, axis=0)

                if vy0 <= ly <= vy1 and 12 <= lx <= 15:
                    hits = 0
                    for px in vis:
                        if visor_fn(int(px[0]), int(px[1]), int(px[2])):
                            hits += 1
                    visor_hits[ly, lx] = hits

    # Build INTERIOR armor body mask (ly in 3..25, lx in 2..21)
    interior = np.zeros((LOG_H, LOG_W), dtype=bool)
    for ly in range(3, 26):
        for lx in range(2, 22):
            if ly <= 6:
                if cov[ly, lx] >= 0.28 and (non_dark_cov[ly, lx] >= 0.12 or cov[ly, lx] >= 0.52):
                    interior[ly, lx] = True
            elif ly >= 21:
                # Tighter leg-gap threshold in the center gap columns so both staggered boots separate cleanly
                if 10 <= lx <= 13:
                    if non_dark_cov[ly, lx] >= 0.42 or cov[ly, lx] >= 0.62:
                        interior[ly, lx] = True
                else:
                    if non_dark_cov[ly, lx] >= 0.28 or cov[ly, lx] >= 0.50:
                        interior[ly, lx] = True
            else:
                if non_dark_cov[ly, lx] >= 0.24 or cov[ly, lx] >= 0.46:
                    interior[ly, lx] = True

    interior = largest_component(interior)

    # Wrap CLOSED 4-connected 1-cell dark indigo-black outline AROUND interior
    padded = np.pad(interior, 1, mode="constant", constant_values=False)
    adj4 = (
        padded[:-2, 1:-1]
        | padded[2:, 1:-1]
        | padded[1:-1, :-2]
        | padded[1:-1, 2:]
    )
    outer_outline = adj4 & (~interior)

    # Preserve crisp transparent V-notch between twin horns / bat-ears (ly <= 5) when raw cell is completely empty
    for ly in range(2, 6):
        for lx in range(8, 17):
            if outer_outline[ly, lx] and cov[ly, lx] < 0.05:
                # If sandwiched horizontally between two crests (both left and right have interior), keep V-notch crisp
                if lx > 0 and lx < LOG_W - 1 and interior[ly, lx - 1] and interior[ly, lx + 1]:
                    outer_outline[ly, lx] = False

    # Preserve crisp transparent daylight gap between the two staggered boots (ly = 23..26)
    # Find the cleanest low-coverage center gap column between left and right legs at ly=24..25
    gap_scores = [(float(cov[23:26, gx].mean()), gx) for gx in (10, 11, 12, 13)]
    best_gap_cov, best_gap_x = min(gap_scores)
    if best_gap_cov < 0.25:
        for ly in range(23, 27):
            if cov[ly, best_gap_x] < 0.28:
                # Ensure left and right legs still have solid pixels on both sides
                has_left = bool(np.any(interior[ly if ly < 26 else 25, :best_gap_x]))
                has_right = bool(np.any(interior[ly if ly < 26 else 25, best_gap_x + 1:]))
                if has_left and has_right:
                    interior[ly, best_gap_x] = False
                    outer_outline[ly, best_gap_x] = False
                    # Ensure the newly exposed inner leg edges carry crisp outline where needed
                    # (Wait: if we don't overwrite the colored leg plate, the boot already has solid color next to transparent gap;
                    # let's check visually—a 1-cell open gap between the two boots is super readable!)

    # Re-close outer outline on top/bottom/outer edges (without refilling best_gap_x at ly>=23)
    # Keep bottom boot soles closed on ly=26 under every interior pixel on ly=25
    for lx in range(1, LOG_W - 1):
        if interior[25, lx]:
            outer_outline[26, lx] = True

    # Selective internal dark dividing seams (neck collar seam ly=10, waist belt seam ly=17, deep arm crevices)
    internal_seam = np.zeros((LOG_H, LOG_W), dtype=bool)
    for ly in range(4, 25):
        for lx in range(3, 21):
            if not interior[ly, lx]:
                continue
            if dark_frac[ly, lx] >= 0.68:
                internal_seam[ly, lx] = True
            elif ly in (10, 17) and 9 <= lx <= 16 and dark_frac[ly, lx] >= 0.44:
                internal_seam[ly, lx] = True

    # Quantize non-seam interior armor colors into a clean Terraria palette
    paint_mask = interior & (~internal_seam)
    paint_rgbs = cell_rgb[paint_mask]
    palette = kmeans_palette(paint_rgbs, meta["n_colors"], seed=200 + suit_id)
    weights = np.array([0.299, 0.587, 0.114], dtype=np.float32)

    logical = np.zeros((LOG_H, LOG_W, 4), dtype=np.uint8)
    outline_rgb = np.array(meta["outline"], dtype=np.uint8)

    for ly in range(LOG_H):
        for lx in range(LOG_W):
            if outer_outline[ly, lx] or internal_seam[ly, lx]:
                logical[ly, lx, :3] = outline_rgb
                logical[ly, lx, 3] = 255
            elif interior[ly, lx]:
                rgb = cell_rgb[ly, lx]
                d2 = np.sum(((palette.astype(np.float32) - rgb) ** 2) * weights, axis=1)
                logical[ly, lx, :3] = palette[int(np.argmin(d2))]
                logical[ly, lx, 3] = 255

    # Crisp 2-logical-pixel right-facing glowing eye visor slit locked to measured eye row
    visor_cells = []
    sub_hits = visor_hits[vy0 : vy1 + 1, 12:16]
    if sub_hits.max() > 0:
        ry, rx = np.unravel_index(int(np.argmax(sub_hits)), sub_hits.shape)
        best_vy = vy0 + int(ry)
        best_vx = 12 + int(rx)
    else:
        best_vy, best_vx = 8, 13

    # Shift right-facing 2-cell visor to the front face of the helmet (prefer [13, 14] if both inside interior, else [12, 13])
    if interior[best_vy, 13] and interior[best_vy, 14]:
        v_pair = [(13, best_vy), (14, best_vy)]
    elif interior[best_vy, 12] and interior[best_vy, 13]:
        v_pair = [(12, best_vy), (13, best_vy)]
    else:
        v_pair = [(best_vx, best_vy)]

    for i, (vx, vy) in enumerate(v_pair):
        col = meta["visor_core"] if i == len(v_pair) - 1 else meta["visor_dim"]
        logical[vy, vx, :3] = col
        logical[vy, vx, 3] = 255
        visor_cells.append((vx, vy))

    # Upscale 2x nearest-neighbor to 48x56 physical pixels
    log_img = Image.fromarray(logical, mode="RGBA")
    final_img = log_img.resize((LOG_W * 2, LOG_H * 2), Image.Resampling.NEAREST)
    out_path = FINAL_DIR / f"{suit_id:02d}.png"
    final_img.save(out_path)

    bbox = final_img.getchannel("A").getbbox()
    vis_w = bbox[2] - bbox[0] if bbox else 0
    vis_h = bbox[3] - bbox[1] if bbox else 0

    # Landmarks in both final physical pixels (48x56) and clean pixels (384x384)
    def log_to_clean_y(ly: float) -> int:
        return int(round(y_origin + ly * PX_PER_CELL_Y))

    return final_img, {
        "suit_id": suit_id,
        "suit_code": f"{suit_id:02d}",
        "key": meta["key"],
        "name_zh": meta["name_zh"],
        "title_en": meta["title_en"],
        "grid_row_col": meta["grid_rc"],
        "regalia_colors": meta["regalia_colors"],
        "silhouette": meta["silhouette"],
        "files": {
            "clean": f"clean/{suit_id:02d}.png",
            "final": f"final/{suit_id:02d}.png",
        },
        "final_bbox": list(bbox) if bbox else None,
        "visible_size_px": [vis_w, vis_h],
        "aspect_w_over_h": round(vis_w / vis_h, 3) if vis_h else 0.0,
        "bottom_y": bbox[3] - 1 if bbox else None,
        "landmarks_final_px": {
            "visor_y": best_vy * 2,
            "neck_y": 20,
            "waist_y": 34,
            "ankle_y": 48,
            "feet_bottom_y": 54,
        },
        "landmarks_clean_px": {
            "visor_y": log_to_clean_y(best_vy + 0.5),
            "neck_y": log_to_clean_y(10.0),
            "waist_y": log_to_clean_y(17.0),
            "ankle_y": log_to_clean_y(24.0),
            "feet_bottom_y": 360,
        },
        "visor_logical_cells": visor_cells,
        "boot_gap_logical_x": best_gap_x,
    }


def make_review_sheet(finals: list[tuple[int, Image.Image]]) -> None:
    n = len(finals)
    col_w = 208
    W = n * col_w + 24
    H = 90 + 90 + 250 + 250 + 140
    canvas = Image.new("RGBA", (W, H), (18, 20, 30, 255))
    draw = ImageDraw.Draw(canvas)

    def draw_band(y0: int, bh: int, bg_rgb: tuple[int, int, int], scale: int, silhouette: bool = False, ground: bool = False):
        draw.rectangle((0, y0, W, y0 + bh), fill=bg_rgb + (255,))
        for i, (sid, im) in enumerate(finals):
            cx = 12 + i * col_w + col_w // 2
            sw, sh = im.width * scale, im.height * scale
            x0 = cx - sw // 2
            sy0 = y0 + (bh - sh) // 2
            if ground:
                gy = sy0 + 54 * scale
                draw.rectangle((cx - col_w // 2 + 4, gy, cx + col_w // 2 - 4, gy + 4 * scale), fill=(42, 168, 66, 255))
                draw.rectangle((cx - col_w // 2 + 4, gy + 4 * scale, cx + col_w // 2 - 4, y0 + bh - 2), fill=(97, 69, 49, 255))
            spr = im.resize((sw, sh), Image.Resampling.NEAREST)
            if silhouette:
                sarr = np.array(spr)
                mask = sarr[:, :, 3] > 0
                sarr[mask, :3] = [16, 16, 24]
                spr = Image.fromarray(sarr, mode="RGBA")
            canvas.alpha_composite(spr, (x0, sy0))

    draw_band(0, 90, (35, 38, 58), 1, False, False)
    draw_band(90, 90, (105, 136, 200), 1, False, True)
    draw_band(180, 250, (35, 38, 58), 4, False, False)
    draw_band(430, 250, (105, 136, 200), 4, False, True)
    draw_band(680, 140, (184, 180, 208), 2, True, False)

    canvas.save(PREVIEW_DIR / "review-1x-4x.png")


def main() -> None:
    FINAL_DIR.mkdir(parents=True, exist_ok=True)
    PREVIEW_DIR.mkdir(parents=True, exist_ok=True)
    finals = []
    suit_entries = []
    for sid in range(9, 18):
        im, info = quantize_suit(sid)
        finals.append((sid, im))
        res = subprocess.run(
            ["python3", str(INSPECT_SCRIPT), str(FINAL_DIR / f"{sid:02d}.png"), "--pitch", "2", "--strict"],
            capture_output=True, text=True
        )
        rep = json.loads(res.stdout)
        fr = rep["frames"][0]
        info["inspect_strict"] = {
            "passed": res.returncode == 0,
            "colors": fr["colors"],
            "partial_alpha": fr["partial_alpha"],
            "mixed_blocks": fr["mixed_blocks"],
            "occupied_blocks": fr["occupied_blocks"],
            "uniform_solid_blocks": fr["uniform_solid_blocks"],
            "edges": fr["edges"],
        }
        suit_entries.append(info)
        print(
            f"final/{sid:02d}.png ({info['key']:16s}): rc={res.returncode} "
            f"size={info['visible_size_px'][0]}x{info['visible_size_px'][1]} (w/h={info['aspect_w_over_h']:.2f}) "
            f"bbox={fr['bbox']} bottom_y={fr['bottom_y']} colors={fr['colors']} "
            f"mixed={fr['mixed_blocks']} partial_a={fr['partial_alpha']} edges={fr['edges']} "
            f"visor={info['visor_logical_cells']} gap_x={info['boot_gap_logical_x']}"
        )
    make_review_sheet(finals)

    manifest = {
        "batch": "armor02",
        "suits_range": "09-17",
        "grid": {"cols": 3, "rows": 3},
        "generator": {
            "model": "built-in Nano Banana (image-generator)",
            "raw_original": "raw/raw-sheet-original.jpg",
            "raw_sheet_png": "raw/raw-sheet.png",
            "prompt_file": "prompt.txt",
            "layout_guide": "references/3x3-layout-guide.png",
            "style_reference": "../../armor/D/pixels/power-idle.png",
        },
        "generate2dsprite_process": {
            "output_dir": "processed",
            "pipeline_meta": "processed/pipeline-meta.json",
            "command": (
                "python3 /Users/linghe/.codex/skills/generate2dsprite/scripts/generate2dsprite.py process "
                "--input art_studies/rearm/armor02/raw/raw-sheet.png "
                "--output-dir art_studies/rearm/armor02/processed "
                "--target asset --mode single --rows 3 --cols 3 --cell-size 384 --label-prefix suit "
                "--fit-scale 0.88 --align bottom --shared-scale --component-mode largest "
                "--threshold 90 --edge-threshold 135 --trim-border 0 --edge-clean-depth 3 "
                "--component-padding 0 --min-component-area 1 --edge-touch-margin 0 --reject-edge-touch "
                "--prompt-file art_studies/rearm/armor02/prompt.txt"
            ),
            "edge_touch_frames": [],
        },
        "clean_spec": {
            "script": "extract_clean.py",
            "canvas_px": [384, 384],
            "feet_bottom_y": 360,
            "alpha": "binary (0 or 255)",
            "magenta_fringe_px": 0,
        },
        "final_spec": {
            "script": "build_final.py",
            "canvas_px": [48, 56],
            "logical_grid": [24, 28],
            "pitch": 2,
            "feet_bottom_y": 54,
            "last_visible_row": 53,
            "px_per_cell_x": PX_PER_CELL_X,
            "px_per_cell_y": PX_PER_CELL_Y,
            "strict_inspect_all_passed": all(s["inspect_strict"]["passed"] for s in suit_entries),
        },
        "preview": {
            "clean_3x3": "preview/clean-sheet-3x3.png",
            "review_1x_4x": "preview/review-1x-4x.png",
        },
        "suits": suit_entries,
    }
    (BASE / "manifest.json").write_text(json.dumps(manifest, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")
    print("Wrote manifest.json")


if __name__ == "__main__":
    main()
