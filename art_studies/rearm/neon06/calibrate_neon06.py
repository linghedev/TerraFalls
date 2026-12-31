#!/usr/bin/env python3
"""
Deterministic pixel-art grid calibration, multi-accent palette quantization,
outline polish, anchor verification, and QC review sheet builder for neon06 (070..081).
Strictly derived from Nano Banana generated raw sprite sheets processed by generate2dsprite.py.
"""
import json
import math
from collections import deque
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw

ROOT = Path("/Users/linghe/project/terraria/art_studies/rearm/neon06")
PROC = ROOT / "processed"
FINAL = ROOT / "final"
REVIEW = ROOT / "review"
FINAL.mkdir(parents=True, exist_ok=True)
REVIEW.mkdir(parents=True, exist_ok=True)

INK = (18, 16, 28)  # #12101C deep indigo keyline (matches CohortArt.Ink & PlasmaGun)

ITEMS = [
    {
        "index": 70,
        "key": "SealWeapon70",
        "name_zh": "铁颅伺服仪",
        "name_en": "Servo-Cranium Relay",
        "src": PROC / "pack_horizontal_a" / "horiz-1.png",
        "pack": "pack_horizontal_a",
        "grid_pos": [0, 0],
        "vis_size": (28, 16),  # canvas 30x18 logical = 60x36 px
        "colors": 14,
        "keep_all_components": False,
        "accents": [(255, 196, 62)],
        "accent_thresh": 145,
        "accent_min_frac": 0.14,
        "close_outer_ink": True,
        "orient": "horizontal",
        "grip": [6, 8],
        "tip": [26, 8],
    },
    {
        "index": 71,
        "key": "SealWeapon71",
        "name_zh": "黄铜三足哨炮",
        "name_en": "Tripod Autocannon Beacon",
        "src": PROC / "pack_units_b" / "unit-1.png",
        "pack": "pack_units_b",
        "grid_pos": [0, 0],
        "vis_size": (24, 22),  # canvas 26x24 logical = 52x48 px
        "colors": 15,
        "keep_all_components": False,
        "accents": [(235, 48, 48)],
        "accent_thresh": 140,
        "accent_min_frac": 0.10,
        "close_outer_ink": True,
        "orient": "compact_right",
        "grip": [4, 9],
        "tip": [24, 8],
    },
    {
        "index": 72,
        "key": "SealWeapon72",
        "name_zh": "甲壳撕裂诱囊",
        "name_en": "Ripper Swarm Pheromone",
        "src": PROC / "pack_units_b" / "unit-4.png",
        "pack": "pack_units_b",
        "grid_pos": [1, 1],
        "vis_size": (14, 24),  # canvas 16x26 logical = 32x52 px
        "colors": 14,
        "keep_all_components": True,
        "accents": [(198, 248, 88)],
        "accent_thresh": 150,
        "accent_min_frac": 0.18,
        "close_outer_ink": False,  # keep open glowing pheromone node crisp
        "orient": "upright",
        "grip": [8, 22],
        "tip": [8, 4],
    },
    {
        "index": 73,
        "key": "SealWeapon73",
        "name_zh": "苍蓝护盾浮机",
        "name_en": "Aegis Disc Controller",
        "src": PROC / "pack_horizontal_a" / "horiz-2.png",
        "pack": "pack_horizontal_a",
        "grid_pos": [0, 1],
        "vis_size": (26, 17),  # canvas 28x19 logical = 56x38 px
        "colors": 14,
        "keep_all_components": False,
        "accents": [(78, 238, 255)],
        "accent_thresh": 150,
        "accent_min_frac": 0.16,
        "close_outer_ink": True,
        "orient": "horizontal",
        "grip": [9, 14],
        "tip": [26, 9],
    },
    {
        "index": 74,
        "key": "SealWeapon74",
        "name_zh": "圣焰铜炉塔",
        "name_en": "Sanctified Brazier Standard",
        "src": PROC / "pack_spires_c" / "spire-1.png",
        "pack": "pack_spires_c",
        "grid_pos": [0, 0],
        "vis_size": (15, 25),  # canvas 17x27 logical = 34x54 px
        "colors": 15,
        "keep_all_components": False,
        "accents": [(255, 130, 42)],
        "accent_thresh": 140,
        "accent_min_frac": 0.18,
        "close_outer_ink": False,  # preserve clean fiery silhouette at top
        "orient": "upright",
        "grip": [8, 20],
        "tip": [8, 4],
    },
    {
        "index": 75,
        "key": "SealWeapon75",
        "name_zh": "翠金甲虫构装",
        "name_en": "Crypt Scarab Matrix",
        "src": PROC / "pack_units_b" / "unit-2.png",
        "pack": "pack_units_b",
        "grid_pos": [0, 1],
        "vis_size": (26, 16),  # canvas 28x18 logical = 56x36 px
        "colors": 14,
        "keep_all_components": True,
        "accents": [(72, 255, 136)],
        "accent_thresh": 150,
        "accent_min_frac": 0.14,
        "close_outer_ink": False,
        "orient": "horizontal",
        "grip": [4, 8],
        "tip": [25, 9],
    },
    {
        "index": 76,
        "key": "SealWeapon76",
        "name_zh": "废铁旋翼调度器",
        "name_en": "Scrap Rotor Squawkbox",
        "src": PROC / "pack_horizontal_a" / "horiz-3.png",
        "pack": "pack_horizontal_a",
        "grid_pos": [1, 0],
        "vis_size": (28, 18),  # canvas 30x20 logical = 60x40 px
        "colors": 15,
        "keep_all_components": False,
        "accents": [(255, 140, 38), (242, 206, 68)],
        "accent_thresh": 125,
        "accent_min_frac": 0.15,
        "close_outer_ink": True,
        "orient": "horizontal",
        "grip": [8, 10],
        "tip": [28, 12],
    },
    {
        "index": 77,
        "key": "SealWeapon77",
        "name_zh": "苍穹截击浮翼",
        "name_en": "Markerlight Wing Array",
        "src": PROC / "pack_horizontal_a" / "horiz-4.png",
        "pack": "pack_horizontal_a",
        "grid_pos": [1, 1],
        "vis_size": (29, 16),  # canvas 31x18 logical = 62x36 px
        "colors": 15,
        "keep_all_components": False,
        "accents": [(245, 56, 72)],
        "accent_thresh": 135,
        "accent_min_frac": 0.08,
        "close_outer_ink": True,
        "orient": "horizontal",
        "grip": [6, 9],
        "tip": [29, 10],
    },
    {
        "index": 78,
        "key": "SealWeapon78",
        "name_zh": "弧光特斯拉塔",
        "name_en": "Voltaic Conduit Spire",
        "src": PROC / "pack_spires_c" / "spire-2.png",
        "pack": "pack_spires_c",
        "grid_pos": [0, 1],
        "vis_size": (16, 25),  # canvas 18x27 logical = 36x54 px
        "colors": 15,
        "keep_all_components": False,
        "accents": [(84, 244, 255)],
        "accent_thresh": 155,
        "accent_min_frac": 0.16,
        "close_outer_ink": False,
        "orient": "upright",
        "grip": [9, 22],
        "tip": [9, 3],
    },
    {
        "index": 79,
        "key": "SealWeapon79",
        "name_zh": "亚空间折镜灵仆",
        "name_en": "Refracted Tether Grimoire",
        "src": PROC / "pack_spires_c" / "spire-3.png",
        "pack": "pack_spires_c",
        "grid_pos": [1, 0],
        "vis_size": (20, 26),  # canvas 22x28 logical = 44x56 px
        "colors": 15,
        "keep_all_components": True,
        "accents": [(104, 242, 255)],
        "accent_thresh": 145,
        "accent_min_frac": 0.12,
        "close_outer_ink": True,
        "orient": "upright",
        "grip": [11, 22],
        "tip": [11, 11],
    },
    {
        "index": 80,
        "key": "SealWeapon80",
        "name_zh": "攻城自动机兵",
        "name_en": "Automaton Siege-Strider",
        "src": PROC / "pack_units_b" / "unit-3.png",
        "pack": "pack_units_b",
        "grid_pos": [1, 0],
        "vis_size": (24, 25),  # canvas 26x27 logical = 52x54 px
        "colors": 15,
        "keep_all_components": False,
        "accents": [(242, 54, 42)],
        "accent_thresh": 140,
        "accent_min_frac": 0.08,
        "close_outer_ink": True,
        "orient": "compact_right",
        "grip": [11, 13],
        "tip": [24, 14],
    },
    {
        "index": 81,
        "key": "SealWeapon81",
        "name_zh": "金辉轨道中继碑",
        "name_en": "Sovereign Relay Monolith",
        "src": PROC / "pack_spires_c" / "spire-4.png",
        "pack": "pack_spires_c",
        "grid_pos": [1, 1],
        "vis_size": (14, 28),  # canvas 16x30 logical = 32x60 px
        "colors": 14,
        "keep_all_components": True,
        "accents": [(255, 248, 196)],
        "accent_thresh": 95,
        "accent_min_frac": 0.22,
        "close_outer_ink": True,
        "orient": "upright",
        "grip": [8, 22],
        "tip": [8, 4],
    },
]


def is_magenta_spill(rgb):
    r, g, b = int(rgb[0]), int(rgb[1]), int(rgb[2])
    return (r > 135 and b > 135 and g < min(r, b) - 45)


def connected_components(mask):
    h, w = mask.shape
    visited = np.zeros((h, w), dtype=bool)
    comps = []
    for y in range(h):
        for x in range(w):
            if mask[y, x] and not visited[y, x]:
                q = deque([(y, x)])
                visited[y, x] = True
                pts = []
                while q:
                    cy, cx = q.popleft()
                    pts.append((cy, cx))
                    for dy, dx in ((-1, 0), (1, 0), (0, -1), (0, 1)):
                        ny, nx = cy + dy, cx + dx
                        if 0 <= ny < h and 0 <= nx < w and mask[ny, nx] and not visited[ny, nx]:
                            visited[ny, nx] = True
                            q.append((ny, nx))
                comps.append(pts)
    comps.sort(key=len, reverse=True)
    return comps


def color_dist(c1, c2):
    dr = int(c1[0]) - int(c2[0])
    dg = int(c1[1]) - int(c2[1])
    db = int(c1[2]) - int(c2[2])
    return math.sqrt(2 * dr * dr + 4 * dg * dg + 3 * db * db)


def calibrate_sprite(item):
    im = Image.open(item["src"]).convert("RGBA")
    arr = np.array(im)

    # 1. Strip any residual magenta chroma spill and binarize alpha
    alpha = arr[:, :, 3] >= 128
    h, w = alpha.shape
    for y in range(h):
        for x in range(w):
            if alpha[y, x] and is_magenta_spill(arr[y, x, :3]):
                alpha[y, x] = False

    # 2. Component filtering
    comps = connected_components(alpha)
    if comps:
        clean_mask = np.zeros_like(alpha)
        if item["keep_all_components"]:
            thresh = max(80, int(len(comps[0]) * 0.012))
            for c in comps:
                if len(c) >= thresh:
                    for py, px in c:
                        clean_mask[py, px] = True
        else:
            for py, px in comps[0]:
                clean_mask[py, px] = True
        alpha = clean_mask

    # 3. Tight crop
    ys, xs = np.where(alpha)
    y0, y1 = int(ys.min()), int(ys.max()) + 1
    x0, x1 = int(xs.min()), int(xs.max()) + 1
    crop_rgba = arr[y0:y1, x0:x1].copy()
    crop_mask = alpha[y0:y1, x0:x1]
    crop_rgba[~crop_mask] = [0, 0, 0, 0]
    ch, cw = crop_mask.shape

    # 4. Smart pixel-art resampling to exact logical visible grid (vw, vh)
    vw, vh = item["vis_size"]
    accents = [np.array(a, dtype=np.float32) for a in item["accents"]]
    acc_thresh = item["accent_thresh"]
    acc_min_frac = item["accent_min_frac"]

    grid_rgb = np.zeros((vh, vw, 3), dtype=np.uint8)
    grid_a = np.zeros((vh, vw), dtype=bool)
    grid_is_accent = np.zeros((vh, vw), dtype=bool)
    grid_dark_frac = np.zeros((vh, vw), dtype=np.float32)

    for gy in range(vh):
        sy0 = int(round(gy * ch / vh))
        sy1 = max(sy0 + 1, int(round((gy + 1) * ch / vh)))
        for gx in range(vw):
            sx0 = int(round(gx * cw / vw))
            sx1 = max(sx0 + 1, int(round((gx + 1) * cw / vw)))

            blk_mask = crop_mask[sy0:sy1, sx0:sx1]
            cov = float(blk_mask.mean())
            # Slightly gentler coverage threshold on exact perimeter tips so finials (e.g. 079 top spire) survive
            cov_min = 0.24 if (gy == 0 or gy == vh - 1 or gx == 0 or gx == vw - 1) else 0.36
            if cov < cov_min:
                continue

            grid_a[gy, gx] = True
            pixels = crop_rgba[sy0:sy1, sx0:sx1, :3][blk_mask]
            lums = 0.299 * pixels[:, 0] + 0.587 * pixels[:, 1] + 0.114 * pixels[:, 2]
            dark_frac = float((lums < 56).mean())
            grid_dark_frac[gy, gx] = dark_frac

            # Check vibrant accent presence across target accent list
            matched_accent = False
            for acc in accents:
                dists = np.sqrt(
                    2.0 * (pixels[:, 0].astype(np.float32) - acc[0]) ** 2
                    + 4.0 * (pixels[:, 1].astype(np.float32) - acc[1]) ** 2
                    + 3.0 * (pixels[:, 2].astype(np.float32) - acc[2]) ** 2
                )
                hits = pixels[dists < acc_thresh]
                if len(hits) >= max(2, int(len(pixels) * acc_min_frac)):
                    # Pick most saturated/brightest matching accent pixel
                    hit_scores = (
                        0.299 * hits[:, 0] + 0.587 * hits[:, 1] + 0.114 * hits[:, 2]
                        + 0.4 * (hits.max(axis=1).astype(np.float32) - hits.min(axis=1).astype(np.float32))
                    )
                    grid_rgb[gy, gx] = hits[int(np.argmax(hit_scores))]
                    grid_is_accent[gy, gx] = True
                    matched_accent = True
                    break
            if matched_accent:
                continue

            if dark_frac >= 0.50:
                grid_rgb[gy, gx] = INK
                continue

            non_dark = pixels[lums >= 56]
            src_pts = non_dark if len(non_dark) > 0 else pixels
            med = np.median(src_pts, axis=0)
            d2 = np.sum((src_pts.astype(np.float32) - med) ** 2, axis=1)
            grid_rgb[gy, gx] = src_pts[int(np.argmin(d2))]

    # 5. Enforce clean dark indigo outer keyline on perimeter pixels that had dark source ink
    for gy in range(vh):
        for gx in range(vw):
            if not grid_a[gy, gx] or grid_is_accent[gy, gx]:
                continue
            on_edge = False
            for dy, dx in ((-1, 0), (1, 0), (0, -1), (0, 1)):
                ny, nx = gy + dy, gx + dx
                if ny < 0 or ny >= vh or nx < 0 or nx >= vw or not grid_a[ny, nx]:
                    on_edge = True
                    break
            if on_edge:
                thr = 0.22 if item["close_outer_ink"] else 0.30
                if grid_dark_frac[gy, gx] >= thr:
                    grid_rgb[gy, gx] = INK

    # 6. Targeted per-item craft refinement (strictly enhancing model features preserved from raw art)
    idx = item["index"]
    if idx == 70:
        # Brighten amber optic highlight dot slightly so it reads sharply against pale bone cranium
        for gy in range(vh):
            for gx in range(vw):
                if grid_is_accent[gy, gx] and gx >= vw // 2:
                    r, g, b = grid_rgb[gy, gx]
                    grid_rgb[gy, gx] = (min(255, int(r) + 12), min(220, int(g) + 8), max(30, int(b) - 10))
    elif idx == 77:
        # Add crisp tiny cyan ion thruster pinpoint inside the two dark exhaust vents at left tail (matching CohortArt)
        # Find dark exhaust rows near left tail (gx == 1 or 2)
        for gy in (vh // 2 - 2, vh // 2 + 1):
            if 0 <= gy < vh and grid_a[gy, 1]:
                grid_rgb[gy, 1] = (86, 238, 255)
                grid_is_accent[gy, 1] = True
    elif idx == 81:
        # Ensure crisp obsidian dark-slate contrast flanking the center gold conduit on the monolith pillar
        cx = vw // 2
        for gy in range(11, vh - 6):
            for dx in (-2, 2):
                gx = cx + dx
                if 0 <= gx < vw and grid_a[gy, gx] and not grid_is_accent[gy, gx]:
                    r, g, b = [int(v) for v in grid_rgb[gy, gx]]
                    # If mid-pillar obsidian facet got washed pale gold, darken back to obsidian slate
                    if r > 150 and g > 130 and b < 110 and gx in (cx - 2, cx + 2):
                        pass  # keep genuine golden halo / buttresses untouched!

    # 7. Quantize interior colors cleanly while locking INK and glowing accents
    target_colors = item["colors"]
    ink_mask = grid_a & np.all(grid_rgb == np.array(INK, dtype=np.uint8), axis=2)
    interior_mask = grid_a & ~ink_mask
    accent_mask = interior_mask & grid_is_accent
    body_mask = interior_mask & ~accent_mask

    def quantize_masked(mask, k):
        pts = grid_rgb[mask]
        if len(pts) == 0 or k <= 0:
            return
        uniq = np.unique(pts, axis=0)
        if len(uniq) <= k:
            return
        strip = Image.fromarray(pts.reshape(1, len(pts), 3), mode="RGB")
        q = strip.quantize(colors=k, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE).convert("RGB")
        grid_rgb[mask] = np.array(q).reshape(len(pts), 3)

    if accent_mask.any():
        k_acc = min(3, len(np.unique(grid_rgb[accent_mask], axis=0)))
        quantize_masked(accent_mask, k_acc)
        quantize_masked(body_mask, max(8, target_colors - 1 - k_acc))
    else:
        quantize_masked(body_mask, max(10, target_colors - 1))

    # Snap near-ink dark pixels to exact INK
    for gy in range(vh):
        for gx in range(vw):
            if grid_a[gy, gx] and not accent_mask[gy, gx]:
                if color_dist(grid_rgb[gy, gx], INK) < 40:
                    grid_rgb[gy, gx] = INK

    # 8. Embed into padded logical canvas (+1 logical cell transparent margin on all 4 sides)
    cw_log = vw + 2
    ch_log = vh + 2
    logical = np.zeros((ch_log, cw_log, 4), dtype=np.uint8)
    logical[1:1 + vh, 1:1 + vw, :3] = grid_rgb
    logical[1:1 + vh, 1:1 + vw, 3] = np.where(grid_a, 255, 0)

    # 9. Exact 2x2 nearest-neighbor upscale
    phys = np.repeat(np.repeat(logical, 2, axis=0), 2, axis=1)
    out_im = Image.fromarray(phys, mode="RGBA")
    out_path = FINAL / f"{item['index']:03d}.png"
    out_im.save(out_path)

    vis_colors = len(set(tuple(p) for p in logical[:, :, :3][logical[:, :, 3] == 255]))
    return {
        "index": item["index"],
        "key": item["key"],
        "name_zh": item["name_zh"],
        "name_en": item["name_en"],
        "logical_size": [cw_log, ch_log],
        "physical_size": [cw_log * 2, ch_log * 2],
        "colors": vis_colors,
        "grip": item["grip"],
        "tip": item["tip"],
        "path": str(out_path),
    }


def build_review_sheets(results):
    # 1. Main 1x / 4x / Silhouette QC Sheet
    cols, rows = 4, 3
    cell_w, cell_h = 300, 260
    sheet = Image.new("RGBA", (cols * cell_w, rows * cell_h), (24, 26, 36, 255))
    draw = ImageDraw.Draw(sheet)

    # 2. Anchor Verification Sheet (4x logical zoom with green=grip, red=tip crosshairs)
    ac_w, ac_h = 260, 240
    anchor_sheet = Image.new("RGBA", (cols * ac_w, rows * ac_h), (26, 30, 42, 255))
    adraw = ImageDraw.Draw(anchor_sheet)

    # 3. Pure silhouette comparison board
    sil_board = Image.new("RGBA", (4 * 160, 3 * 160), (225, 228, 236, 255))
    sdraw = ImageDraw.Draw(sil_board)

    for idx, (item, res) in enumerate(zip(ITEMS, results)):
        r, c = idx // cols, idx % cols
        ox, oy = c * cell_w, r * cell_h
        draw.rectangle([ox + 2, oy + 2, ox + cell_w - 3, oy + cell_h - 3], outline=(58, 64, 84, 255))
        lw, lh = res["logical_size"]
        draw.text(
            (ox + 10, oy + 8),
            f"{item['index']:03d} {item['name_en']} ({lw}x{lh}g, {res['colors']}c)",
            fill=(230, 236, 248, 255),
        )

        spr = Image.open(res["path"]).convert("RGBA")
        pw, ph = spr.size

        # Zoomed preview (2x or 3x physical = 4x or 6x logical)
        zoom_scale = 3 if max(pw, ph) * 3 <= 186 else 2
        spr_zoom = spr.resize((pw * zoom_scale, ph * zoom_scale), Image.Resampling.NEAREST)
        zx, zy, zw, zh = ox + 12, oy + 30, 186, 186
        draw.rectangle([zx, zy, zx + zw, zy + zh], fill=(38, 42, 58, 255), outline=(72, 78, 102, 255))
        sheet.alpha_composite(spr_zoom, (zx + (zw - spr_zoom.width) // 2, zy + (zh - spr_zoom.height) // 2))
        draw.text((zx + 4, zy + zh + 4), f"Zoom ({zoom_scale * 2}x logical)", fill=(165, 175, 200, 255))

        # 1x actual game size
        bx, by1 = ox + 208, oy + 30
        draw.rectangle([bx, by1, bx + 80, by1 + 78], fill=(20, 24, 40, 255), outline=(72, 78, 102, 255))
        sheet.alpha_composite(spr, (bx + (80 - pw) // 2, by1 + (78 - ph) // 2))
        draw.text((bx + 2, by1 + 80), "1x game", fill=(165, 175, 200, 255))

        # Silhouette on light bg
        by2 = oy + 128
        draw.rectangle([bx, by2, bx + 80, by2 + 88], fill=(210, 214, 224, 255), outline=(72, 78, 102, 255))
        arr = np.array(spr)
        sil = np.zeros_like(arr)
        sil[:, :, :3] = 18
        sil[:, :, 3] = arr[:, :, 3]
        sil_im = Image.fromarray(sil, mode="RGBA")
        sheet.alpha_composite(sil_im, (bx + (80 - pw) // 2, by2 + (88 - ph) // 2))
        draw.text((bx + 2, by2 + 90), "Silhouette", fill=(165, 175, 200, 255))

        # Silhouette board
        sox, soy = c * 160, r * 160
        sil2 = sil_im.resize((pw * 2, ph * 2), Image.Resampling.NEAREST)
        sil_board.alpha_composite(sil2, (sox + (160 - sil2.width) // 2, soy + (140 - sil2.height) // 2 + 12))
        sdraw.text((sox + 8, soy + 6), f"{item['index']:03d}", fill=(40, 44, 58, 255))

        # Anchor sheet (exact 6px per logical cell = 3x physical)
        aox, aoy = c * ac_w, r * ac_h
        adraw.rectangle([aox + 2, aoy + 2, aox + ac_w - 3, aoy + ac_h - 3], outline=(58, 64, 84, 255))
        adraw.text(
            (aox + 8, aoy + 6),
            f"{item['index']:03d} G={item['grip']} T={item['tip']}",
            fill=(230, 236, 248, 255),
        )
        ascale = 6  # pixels per logical cell
        spr_a = spr.resize((lw * ascale, lh * ascale), Image.Resampling.NEAREST)
        ax0 = aox + (ac_w - spr_a.width) // 2
        ay0 = aoy + 26 + (ac_h - 32 - spr_a.height) // 2
        adraw.rectangle([ax0 - 1, ay0 - 1, ax0 + spr_a.width, ay0 + spr_a.height], outline=(76, 86, 114, 255))
        anchor_sheet.alpha_composite(spr_a, (ax0, ay0))

        # Draw grip (bright green) and tip (bright red) crosshairs centered on logical cell
        gx, gy = item["grip"]
        tx, ty = item["tip"]
        for (px, py, col) in [(gx, gy, (60, 255, 110, 255)), (tx, ty, (255, 70, 90, 255))]:
            cx = ax0 + px * ascale + ascale // 2
            cy = ay0 + py * ascale + ascale // 2
            adraw.line([cx - 8, cy, cx + 8, cy], fill=col, width=2)
            adraw.line([cx, cy - 8, cx, cy + 8], fill=col, width=2)
            adraw.rectangle([ax0 + px * ascale, ay0 + py * ascale, ax0 + (px + 1) * ascale - 1, ay0 + (py + 1) * ascale - 1], outline=col)

    sheet.save(REVIEW / "neon06_review_1x_4x_sil.png")
    sil_board.save(REVIEW / "neon06_silhouettes.png")
    anchor_sheet.save(REVIEW / "neon06_anchors.png")


def write_manifest(results):
    # Strictly follows BRIEF.md:
    # "manifest.json（对象数组，每件 index、grip:[x,y]、tip:[x,y]，单位为逻辑格，含边缘透明格，左上原点）"
    manifest = [
        {
            "index": res["index"],
            "grip": res["grip"],
            "tip": res["tip"],
        }
        for res in results
    ]
    with open(ROOT / "manifest.json", "w", encoding="utf-8") as f:
        json.dump(manifest, f, indent=2)
        f.write("\n")


if __name__ == "__main__":
    results = []
    for item in ITEMS:
        res = calibrate_sprite(item)
        results.append(res)
        print(f"{res['index']:03d}: logical={res['logical_size']} phys={res['physical_size']} colors={res['colors']} grip={res['grip']} tip={res['tip']}")
    build_review_sheets(results)
    write_manifest(results)
    print("Done! Wrote final PNGs, review sheets, and manifest.json.")
