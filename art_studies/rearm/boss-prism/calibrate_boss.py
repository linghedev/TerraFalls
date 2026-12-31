#!/usr/bin/env python3
"""Calibrate RefractionAvatar (折光终相) clean & final 176x160 (logical 88x80, 2x2) pixel sprites.

Reads the deterministic outputs of generate2dsprite.py process (raw-sheet-clean.png for sheet 1 & 2),
produces:
  - clean/00.png..07.png : defringed 512x512 transparent full-res frames
  - final/00.png..07.png : strict 176x160 (88x80 logical x 2x2 nearest) RGBA binary-alpha sprites
                           with chest prism core anchored at (88, 80), 18-27 shared colors,
                           crisp continuous dark outlines, and zero edge touches.
  - checks/*             : 1x/2x previews, silhouettes, anchor overlay, campaign comparison, GIF.
"""

from __future__ import annotations

import json
from collections import deque
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw

ROOT = Path("/Users/linghe/project/terraria/art_studies/rearm/boss-prism")
SHEET1_CLEAN = ROOT / "processed" / "sheet1" / "raw-sheet-clean.png"
SHEET2_CLEAN = ROOT / "processed" / "sheet2" / "raw-sheet-clean.png"
CAMPAIGN_REF = Path("/Users/linghe/project/terraria/art_studies/rearm/boss-ref/campaign.png")

CLEAN_DIR = ROOT / "clean"
FINAL_DIR = ROOT / "final"
CHECKS_DIR = ROOT / "checks"

LOGICAL_W, LOGICAL_H = 88, 80
PHYS_W, PHYS_H = LOGICAL_W * 2, LOGICAL_H * 2  # 176 x 160
ANCHOR_LX, ANCHOR_LY = 44, 40  # physical (88, 80)

# Curated 22-color master palette matching RefractionPalette + generated sheets (18-27 target)
PALETTE_SPEC = [
    # Outline & deep ink (group 0: ink)
    ("ink_outline",   (12, 11, 27),    "ink"),      # #0C0B1B - primary continuous dark outline & slit pupil
    ("ink_void",      (25, 22, 52),    "ink"),      # #191634 - deep crevice / dark under-shadow
    # Dark indigo-blue plate armor (group 1: armor)
    ("armor_shadow",  (34, 39, 86),    "armor"),    # #222756
    ("armor_mid",     (51, 63, 120),   "armor"),    # #333F78
    ("armor_lit",     (76, 94, 156),   "armor"),    # #4C5E9C
    ("armor_spec",    (112, 134, 190), "armor"),    # #7086BE
    # Ice-blue crystal wings, tail & chest prism (group 2: crystal)
    ("crys_deep",     (29, 58, 122),   "crystal"),  # #1D3A7A
    ("crys_dark",     (45, 92, 168),   "crystal"),  # #2D5CA8
    ("crys_mid",      (68, 132, 206),  "crystal"),  # #4484CE
    ("crys_sky",      (108, 178, 234), "crystal"),  # #6CB2EA
    ("crys_ice",      (154, 220, 248), "crystal"),  # #9ADCF8
    ("crys_bright",   (202, 244, 255), "crystal"),  # #CAF4FF
    ("crys_white",    (242, 252, 255), "crystal"),  # #F2FCFF
    # Burnished black-gold armor trim, crown, beak, shoulder mounts & claws (group 3: gold)
    ("gold_umber",    (80, 48, 30),    "gold"),     # #50301E
    ("gold_dark",     (128, 78, 38),   "gold"),     # #804E26
    ("gold_bronze",   (178, 120, 52),  "gold"),     # #B27834
    ("gold_mid",      (220, 168, 68),  "gold"),     # #DCA844
    ("gold_bright",   (248, 214, 114), "gold"),     # #F8D672
    ("gold_hot",      (255, 242, 188), "gold"),     # #FFF2BC
    # Cool metallic joint transitions (group 4: metal)
    ("metal_dark",    (88, 78, 108),   "metal"),    # #584E6C
    ("metal_mid",     (146, 132, 148), "metal"),    # #928494
]

PALETTE_RGB = np.array([c[1] for c in PALETTE_SPEC], dtype=np.float32)
PALETTE_GROUPS = [c[2] for c in PALETTE_SPEC]
INK_IDX = 0
VOID_IDX = 1
CRYS_MID_IDX = 8
CRYS_ICE_IDX = 10
CRYS_BRIGHT_IDX = 11
CRYS_WHITE_IDX = 12

FRAME_META = [
    {"id": "00", "sheet": 1, "cell": (0, 0), "cn": "休息振翼", "en": "Hover Idle",           "role": "Idle / Reposition default hover"},
    {"id": "01", "sheet": 1, "cell": (0, 1), "cn": "翼略展开", "en": "Wingbeat Spread",      "role": "Idle / Reposition hover beat"},
    {"id": "02", "sheet": 1, "cell": (1, 0), "cn": "缩翼蓄力", "en": "Folded Wing Charge",   "role": "StepWindup energy gather"},
    {"id": "03", "sheet": 1, "cell": (1, 1), "cn": "完全开翼", "en": "Full Wing Spread",     "role": "StepTransition / Peak threat"},
    {"id": "04", "sheet": 2, "cell": (0, 0), "cn": "棱镜施法", "en": "Prism Cast",           "role": "StepAct Move 1/3 Volley & Ring"},
    {"id": "05", "sheet": 2, "cell": (0, 1), "cn": "破防蜷缩", "en": "Breach Recoil",        "role": "BreachTick vulnerable stagger"},
    {"id": "06", "sheet": 2, "cell": (1, 0), "cn": "跃迁突袭", "en": "Blink Dash Lunge",     "role": "StepAct Move 0/2 Blink & Z-Fold Dash"},
    {"id": "07", "sheet": 2, "cell": (1, 1), "cn": "崩溃低头", "en": "Collapse Bow",         "role": "StepDying defeat collapse"},
]

# Uniform scale from 512x512 raw cell to 88x80 logical canvas (leaves room for non-destructive outer ink closure)
# 488 * 0.150 = 73.2 logical + outer ink = ~75-76 logical (~150-152px physical)
UNIFORM_SCALE = 0.150


def keep_largest_component(mask: np.ndarray) -> np.ndarray:
    h, w = mask.shape
    visited = np.zeros((h, w), dtype=bool)
    best_pixels: list[tuple[int, int]] = []
    ys, xs = np.where(mask)
    for sy, sx in zip(ys.tolist(), xs.tolist()):
        if visited[sy, sx]:
            continue
        q = deque([(sy, sx)])
        visited[sy, sx] = True
        comp = [(sy, sx)]
        while q:
            y, x = q.popleft()
            for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                ny, nx = y + dy, x + dx
                if 0 <= ny < h and 0 <= nx < w and mask[ny, nx] and not visited[ny, nx]:
                    visited[ny, nx] = True
                    q.append((ny, nx))
                    comp.append((ny, nx))
        if len(comp) > len(best_pixels):
            best_pixels = comp
    out = np.zeros((h, w), dtype=bool)
    if best_pixels:
        by, bx = zip(*best_pixels)
        out[list(by), list(bx)] = True
    return out


def distance_to_bg(mask: np.ndarray, max_dist: int = 5) -> np.ndarray:
    """Compute Chebyshev/Manhattan distance of foreground pixels from transparent background up to max_dist."""
    h, w = mask.shape
    dist = np.full((h, w), max_dist + 1, dtype=np.int16)
    dist[~mask] = 0
    for d in range(1, max_dist + 1):
        prev = dist == (d - 1)
        nbr = np.zeros((h, w), dtype=bool)
        nbr[1:, :] |= prev[:-1, :]
        nbr[:-1, :] |= prev[1:, :]
        nbr[:, 1:] |= prev[:, :-1]
        nbr[:, :-1] |= prev[:, 1:]
        update = mask & (dist > d) & nbr
        dist[update] = d
    return dist


def defringe_cell(cell_rgba: Image.Image) -> Image.Image:
    """Remove JPEG magenta fringe around outer silhouette and keep largest connected component."""
    arr = np.array(cell_rgba.convert("RGBA"), dtype=np.int32)
    r, g, b, a = arr[:, :, 0], arr[:, :, 1], arr[:, :, 2], arr[:, :, 3]
    mask = a > 127

    # Identify obvious magenta-contaminated border pixels
    # Magenta has high R & B relative to G
    d_bg = distance_to_bg(mask, max_dist=5)
    magenta_ness = np.minimum(r, b) - g
    # Strip strongly pink semi-fringe pixels right on the outer edge (dist <= 2)
    pink_strip = (d_bg <= 2) & (magenta_ness > 70) & (r > 120) & (b > 120)
    mask = mask & (~pink_strip)
    mask = keep_largest_component(mask)

    # Recompute distance from clean background
    d_bg = distance_to_bg(mask, max_dist=5)
    # Any outer outline pixels (dist <= 4) that picked up purple/magenta tint from JPEG against #FF00FF
    # get neutralized cleanly into obsidian-indigo ink (#0C0B1B) or dark indigo (#191634)
    out = arr.copy()
    out[~mask] = [0, 0, 0, 0]
    out[mask, 3] = 255

    lum = 0.299 * r + 0.587 * g + 0.114 * b
    purple_bleed = mask & (d_bg <= 4) & (magenta_ness > 18) & (lum < 105)
    out[purple_bleed, 0] = 12
    out[purple_bleed, 1] = 11
    out[purple_bleed, 2] = 27

    # Slightly lighter magenta halo on light crystal wing edges (dist <= 2): pull R down toward B/G
    light_bleed = mask & (d_bg <= 2) & (r > g + 25) & (b > g + 25) & (lum >= 105)
    out[light_bleed, 0] = np.clip((g[light_bleed] * 0.7 + b[light_bleed] * 0.3), 0, 255).astype(np.int32)

    return Image.fromarray(out.astype(np.uint8), "RGBA")


def locate_chest_prism(cell_rgba: Image.Image, frame_idx: int) -> tuple[float, float, tuple[int, int, int, int]]:
    """Find the exact center of the diamond ice-blue chest prism crystal in the 512x512 clean cell."""
    arr = np.array(cell_rgba, dtype=np.int32)
    mask = arr[:, :, 3] > 0
    ys, xs = np.where(mask)
    x0, y0, x1, y1 = int(xs.min()), int(ys.min()), int(xs.max()) + 1, int(ys.max()) + 1

    rgb = arr[:, :, :3]
    mx = (x0 + x1) // 2
    # Search window tightly centered on torso (excludes wings & visor eye)
    if frame_idx == 6:  # Dash lunge leans right
        rx0, rx1 = 230, 360
        ry0, ry1 = 235, 345
    else:
        rx0, rx1 = mx - 60, mx + 65
        ry0, ry1 = 205, 315

    sub_rgb = rgb[ry0:ry1, rx0:rx1]
    sub_a = mask[ry0:ry1, rx0:rx1]
    # Bright ice-cyan/white prism interior
    prism_bright = sub_a & (sub_rgb[:, :, 2] > 210) & (sub_rgb[:, :, 1] > 195) & (sub_rgb[:, :, 0] > 125)
    # Keep largest connected component inside search window (the chest diamond itself)
    prism_bright = keep_largest_component(prism_bright)
    pys, pxs = np.where(prism_bright)
    if len(pxs) > 0:
        # Use bounding-box midpoint of the diamond crystal (symmetric even around the dark slit)
        cx = rx0 + 0.5 * (float(pxs.min()) + float(pxs.max()))
        cy = ry0 + 0.5 * (float(pys.min()) + float(pys.max()))
    else:
        cx, cy = 0.5 * (x0 + x1), 0.5 * (y0 + y1)
    return cx, cy, (x0, y0, x1, y1)


def classify_rgb_group(rgb: np.ndarray) -> np.ndarray:
    """Classify Nx3 RGB array into material groups: 0=ink, 1=armor, 2=crystal, 3=gold."""
    r = rgb[:, 0]
    g = rgb[:, 1]
    b = rgb[:, 2]
    lum = 0.299 * r + 0.587 * g + 0.114 * b

    grp = np.ones(len(rgb), dtype=np.int32)  # default armor (1)
    # Gold: warm hue where R clearly exceeds B
    is_gold = (r - b >= 18) & (r >= 62)
    # Crystal: blue/cyan where B >= R + 12 and brighter/saturated cyan-blue, OR bright near-white cool gleam
    is_crystal = ((b - r >= 18) & (g >= 72) & (b >= 120)) | ((lum >= 195) & (b >= r - 8))
    # Ink: very dark
    is_ink = lum < 44

    grp[is_crystal] = 2
    grp[is_gold] = 3
    grp[is_ink] = 0
    return grp


def nearest_palette_idx(rgb_3: np.ndarray, allowed_groups: set[str] | None = None) -> int:
    """Perceptual redmean-weighted distance to master palette."""
    if allowed_groups is not None:
        idxs = [i for i, g in enumerate(PALETTE_GROUPS) if g in allowed_groups]
    else:
        idxs = list(range(len(PALETTE_SPEC)))
    cand = PALETTE_RGB[idxs]
    rmean = 0.5 * (cand[:, 0] + rgb_3[0])
    dr = cand[:, 0] - rgb_3[0]
    dg = cand[:, 1] - rgb_3[1]
    db = cand[:, 2] - rgb_3[2]
    dist = (2.0 + rmean / 256.0) * dr * dr + 4.0 * dg * dg + (2.0 + (255.0 - rmean) / 256.0) * db * db
    return idxs[int(np.argmin(dist))]


def downsample_to_logical(cell_rgba: Image.Image, cx: float, cy: float, scale: float, frame_idx: int) -> tuple[np.ndarray, np.ndarray]:
    """Material-aware anchor-locked downsampling from 512x512 clean cell to 88x80 logical grid."""
    arr = np.array(cell_rgba, dtype=np.float32)
    h, w, _ = arr.shape
    alpha_src = arr[:, :, 3] > 127
    rgb_src = arr[:, :, :3]

    # Footprint width in source pixels per logical pixel
    step = 1.0 / scale  # ~6.41 src px per logical px
    half = step * 0.5

    out_mask = np.zeros((LOGICAL_H, LOGICAL_W), dtype=bool)
    out_idx = np.full((LOGICAL_H, LOGICAL_W), -1, dtype=np.int16)

    for ly in range(LOGICAL_H):
        sy_c = cy + (ly + 0.5 - ANCHOR_LY) * step
        sy0 = max(0, int(np.floor(sy_c - half)))
        sy1 = min(h, int(np.ceil(sy_c + half)))
        if sy0 >= sy1:
            continue
        for lx in range(LOGICAL_W):
            sx_c = cx + (lx + 0.5 - ANCHOR_LX) * step
            sx0 = max(0, int(np.floor(sx_c - half)))
            sx1 = min(w, int(np.ceil(sx_c + half)))
            if sx0 >= sx1:
                continue

            patch_a = alpha_src[sy0:sy1, sx0:sx1]
            cov = float(patch_a.mean())
            if cov < 0.44:
                continue

            out_mask[ly, lx] = True
            fg_rgb = rgb_src[sy0:sy1, sx0:sx1][patch_a]
            grps = classify_rgb_group(fg_rgb)
            n = len(fg_rgb)

            frac_ink = float((grps == 0).sum()) / n
            lum_fg = 0.299 * fg_rgb[:, 0] + 0.587 * fg_rgb[:, 1] + 0.114 * fg_rgb[:, 2]
            frac_white = float((lum_fg >= 220).sum()) / n

            # Protect crisp dark outline seams & slit pupil
            ink_thresh = 0.32 if cov < 0.92 else 0.40
            if frac_ink >= ink_thresh:
                mean_ink = fg_rgb[grps == 0].mean(axis=0)
                out_idx[ly, lx] = nearest_palette_idx(mean_ink, {"ink"})
                continue

            # Protect crisp white/brightest crystal highlights (wings, chest prism, visor eye)
            if frac_white >= 0.30:
                mean_hi = fg_rgb[lum_fg >= 200].mean(axis=0)
                out_idx[ly, lx] = nearest_palette_idx(mean_hi, {"crystal", "gold"})
                continue

            # Otherwise pick winning non-ink material group so gold and blue don't average into mud
            counts = [(int((grps == g).sum()), g) for g in (1, 2, 3)]
            counts.sort(reverse=True)
            best_cnt, best_g = counts[0]
            if best_cnt == 0:
                mean_rgb = fg_rgb.mean(axis=0)
                out_idx[ly, lx] = nearest_palette_idx(mean_rgb)
            else:
                sel_rgb = fg_rgb[grps == best_g].mean(axis=0)
                if best_g == 3:
                    out_idx[ly, lx] = nearest_palette_idx(sel_rgb, {"gold", "metal"})
                elif best_g == 2:
                    out_idx[ly, lx] = nearest_palette_idx(sel_rgb, {"crystal"})
                else:
                    out_idx[ly, lx] = nearest_palette_idx(sel_rgb, {"armor", "ink", "metal", "crystal"})

    # Keep only main connected component (eliminates stray 1px detached specks)
    out_mask = keep_largest_component(out_mask)
    out_idx[~out_mask] = -1

    # Non-destructive continuous dark outline closure:
    # Wherever an exposed silhouette pixel is bright/midtone (not already dark ink),
    # wrap a crisp 1-logical-pixel #0C0B1B outline into its adjacent transparent 4-neighbor
    # (staying strictly inside [1..LOGICAL_W-2] x [1..LOGICAL_H-2] so zero edge touch ever occurs).
    # This preserves bright golden claws, crown spikes, and pure-white crystal wingtips without pinching them!
    add_ink: list[tuple[int, int]] = []
    ys, xs = np.where(out_mask)
    for y, x in zip(ys.tolist(), xs.tolist()):
        if out_idx[y, x] in (INK_IDX, VOID_IDX):
            continue
        for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            ny, nx = y + dy, x + dx
            if 1 <= ny <= LOGICAL_H - 2 and 1 <= nx <= LOGICAL_W - 2 and not out_mask[ny, nx]:
                add_ink.append((ny, nx))
    for ny, nx in add_ink:
        out_mask[ny, nx] = True
        out_idx[ny, nx] = INK_IDX

    # Secondary safety check: any remaining non-ink boundary pixel that sits at x=1/86 or y=1/78
    # (couldn't grow outward without touching canvas border) becomes dark ink cleanly
    d_bg = distance_to_bg(out_mask, max_dist=2)
    exposed_non_ink = out_mask & (d_bg == 1) & (out_idx != INK_IDX) & (out_idx != VOID_IDX)
    out_idx[exposed_non_ink] = INK_IDX

    # Prune redundant thick 2px outer ink bumps (keeps outline crisp 1-logical-px like campaign.png)
    # Only prune an INK_IDX pixel if it has NO non-ink 8-neighbor (pure outer spur)
    ink_ys, ink_xs = np.where(out_mask & (out_idx == INK_IDX))
    prune: list[tuple[int, int]] = []
    for y, x in zip(ink_ys.tolist(), ink_xs.tolist()):
        has_body = False
        for dy in (-1, 0, 1):
            for dx in (-1, 0, 1):
                if dy == 0 and dx == 0:
                    continue
                ny, nx = y + dy, x + dx
                if 0 <= ny < LOGICAL_H and 0 <= nx < LOGICAL_W and out_mask[ny, nx] and out_idx[ny, nx] not in (INK_IDX, VOID_IDX):
                    has_body = True
                    break
            if has_body:
                break
        if not has_body and d_bg[y, x] == 1:
            # Keep if it bridges a thin tip (has >=2 ink 4-neighbors), prune isolated 1px outer nubs
            n4 = sum(
                1 for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1))
                if 0 <= y + dy < LOGICAL_H and 0 <= x + dx < LOGICAL_W and out_mask[y + dy, x + dx]
            )
            if n4 <= 1:
                prune.append((y, x))
    for y, x in prune:
        out_mask[y, x] = False
        out_idx[y, x] = -1

    # Verify & sharpen the iconic chest prism vertical slit pupil right around (ANCHOR_LX, ANCHOR_LY)
    # In some frames downsampling at ~0.62x can blur a 1-logical-pixel dark slit inside the bright diamond;
    # check the 3x5 window around (44, 40) and ensure the vertical dark slit reads crisply!
    win_y0, win_y1 = ANCHOR_LY - 3, ANCHOR_LY + 4
    win_x0, win_x1 = ANCHOR_LX - 3, ANCHOR_LX + 4
    sub = out_idx[win_y0:win_y1, win_x0:win_x1]
    # Find bright crystal pixels of the chest prism
    bright_set = {CRYS_ICE_IDX, CRYS_BRIGHT_IDX, CRYS_WHITE_IDX, CRYS_MID_IDX, 9}
    has_slit = bool(np.any(sub[2:5, 2:5] == INK_IDX))
    if not has_slit:
        # Place crisp 1x2 or 1x3 vertical dark slit right at the center of the chest prism
        if frame_idx == 7:  # Collapse bow: dimmed/narrowed prism slit
            out_idx[ANCHOR_LY - 1 : ANCHOR_LY + 1, ANCHOR_LX] = INK_IDX
        else:
            out_idx[ANCHOR_LY - 1 : ANCHOR_LY + 2, ANCHOR_LX] = INK_IDX

    return out_mask, out_idx


def render_logical(mask: np.ndarray, idx_grid: np.ndarray) -> Image.Image:
    rgba = np.zeros((LOGICAL_H, LOGICAL_W, 4), dtype=np.uint8)
    ys, xs = np.where(mask)
    cols = PALETTE_RGB[idx_grid[ys, xs]].astype(np.uint8)
    rgba[ys, xs, :3] = cols
    rgba[ys, xs, 3] = 255
    return Image.fromarray(rgba, "RGBA")


def save_gif(frames: list[Image.Image], out_path: Path, duration: int = 240) -> None:
    key = (255, 0, 254)
    w, h = frames[0].size
    stacked = Image.new("RGB", (w, h * len(frames)), key)
    for i, fr in enumerate(frames):
        r, g, b, a = fr.split()
        hard = a.point(lambda v: 255 if v >= 128 else 0)
        stacked.paste(Image.merge("RGB", (r, g, b)), (0, i * h), hard)
    pal = stacked.convert("P", palette=Image.Palette.ADAPTIVE, colors=64, dither=Image.Dither.NONE)
    palette = list(pal.getpalette() or [])
    while len(palette) < 256 * 3:
        palette.append(0)
    key_i = min(
        range(64),
        key=lambda i: (palette[i * 3] - key[0]) ** 2 + (palette[i * 3 + 1] - key[1]) ** 2 + (palette[i * 3 + 2] - key[2]) ** 2,
    )
    if key_i != 0:
        arr = np.array(pal)
        lut = np.arange(256, dtype=np.uint8)
        lut[0], lut[key_i] = key_i, 0
        pal = Image.fromarray(lut[arr], mode="P")
        for c in range(3):
            palette[c], palette[key_i * 3 + c] = palette[key_i * 3 + c], palette[c]
        pal.putpalette(palette)
    gif_frames = [pal.crop((0, i * h, w, (i + 1) * h)) for i in range(len(frames))]
    gif_frames[0].save(
        out_path,
        format="GIF",
        save_all=True,
        append_images=gif_frames[1:],
        duration=duration,
        loop=0,
        disposal=2,
        transparency=0,
        background=0,
    )


def main() -> None:
    CLEAN_DIR.mkdir(parents=True, exist_ok=True)
    FINAL_DIR.mkdir(parents=True, exist_ok=True)
    CHECKS_DIR.mkdir(parents=True, exist_ok=True)

    s1 = Image.open(SHEET1_CLEAN).convert("RGBA")
    s2 = Image.open(SHEET2_CLEAN).convert("RGBA")

    final_frames: list[Image.Image] = []
    frame_reports: list[dict[str, object]] = []
    all_used_colors: set[tuple[int, int, int]] = set()

    for idx, meta in enumerate(FRAME_META):
        src_sheet = s1 if meta["sheet"] == 1 else s2
        r, c = meta["cell"]
        raw_cell = src_sheet.crop((c * 512, r * 512, (c + 1) * 512, (r + 1) * 512))
        clean_cell = defringe_cell(raw_cell)
        clean_path = CLEAN_DIR / f"{meta['id']}.png"
        clean_cell.save(clean_path)

        cx, cy, raw_bbox = locate_chest_prism(clean_cell, idx)
        mask, idx_grid = downsample_to_logical(clean_cell, cx, cy, UNIFORM_SCALE, idx)
        logical_img = render_logical(mask, idx_grid)
        phys_img = logical_img.resize((PHYS_W, PHYS_H), Image.Resampling.NEAREST)
        final_path = FINAL_DIR / f"{meta['id']}.png"
        phys_img.save(final_path)
        final_frames.append(phys_img)

        # Stats
        ys, xs = np.where(mask)
        lx0, ly0, lx1, ly1 = int(xs.min()), int(ys.min()), int(xs.max()) + 1, int(ys.max()) + 1
        vis_cols = {tuple(PALETTE_RGB[int(i)].astype(int).tolist()) for i in np.unique(idx_grid[mask])}
        all_used_colors.update(vis_cols)
        rep = {
            "id": meta["id"],
            "cn": meta["cn"],
            "en": meta["en"],
            "role": meta["role"],
            "source_sheet": f"raw/sheet{meta['sheet']}_raw.png",
            "source_grid_cell": [r, c],
            "raw_chest_prism_center": [round(cx, 1), round(cy, 1)],
            "raw_bbox": list(raw_bbox),
            "logical_bbox": [lx0, ly0, lx1, ly1],
            "logical_visible_size": [lx1 - lx0, ly1 - ly0],
            "physical_bbox": [lx0 * 2, ly0 * 2, lx1 * 2, ly1 * 2],
            "physical_visible_size": [(lx1 - lx0) * 2, (ly1 - ly0) * 2],
            "physical_margins_lrtb": [lx0 * 2, (LOGICAL_W - lx1) * 2, ly0 * 2, (LOGICAL_H - ly1) * 2],
            "anchor_physical": [ANCHOR_LX * 2, ANCHOR_LY * 2],
            "anchor_logical": [ANCHOR_LX, ANCHOR_LY],
            "colors": len(vis_cols),
        }
        frame_reports.append(rep)
        print(
            f"Frame {meta['id']} ({meta['cn']}): vis={rep['physical_visible_size'][0]}x{rep['physical_visible_size'][1]} "
            f"margins(L,R,T,B)={rep['physical_margins_lrtb']} colors={rep['colors']} raw_chest=({cx:.1f},{cy:.1f})"
        )

    print(f"Total unique colors across all 8 frames: {len(all_used_colors)}")

    # Save combined 8x1 vertical atlas (for optional Terraria inspection) in checks/
    atlas_v = Image.new("RGBA", (PHYS_W, PHYS_H * 8), (0, 0, 0, 0))
    for i, fr in enumerate(final_frames):
        atlas_v.paste(fr, (0, i * PHYS_H))
    atlas_v.save(CHECKS_DIR / "atlas_1x8_transparent.png")

    # 1. 1x Preview Sheet (4x2 on dark Refraction sky & campaign dark slate)
    pad = 12
    gw = 4 * PHYS_W + 5 * pad
    gh = 2 * PHYS_H + 3 * pad
    prev_1x = Image.new("RGBA", (gw, gh), (22, 20, 38, 255))
    draw1 = ImageDraw.Draw(prev_1x)
    for i, fr in enumerate(final_frames):
        row, col = divmod(i, 4)
        px = pad + col * (PHYS_W + pad)
        py = pad + row * (PHYS_H + pad)
        draw1.rectangle((px - 1, py - 1, px + PHYS_W, py + PHYS_H), outline=(55, 52, 86, 255))
        prev_1x.paste(fr, (px, py), fr)
    prev_1x.save(CHECKS_DIR / "preview_1x_grid.png")

    # 2. 2x Zoomed Inspection Grid with labels
    z = 2
    fw, fh = PHYS_W * z, PHYS_H * z
    zpad = 16
    hdr = 26
    prev_2x = Image.new("RGBA", (4 * fw + 5 * zpad, 2 * (fh + hdr) + 3 * zpad), (20, 18, 34, 255))
    draw2 = ImageDraw.Draw(prev_2x)
    for i, (fr, meta) in enumerate(zip(final_frames, FRAME_META)):
        row, col = divmod(i, 4)
        px = zpad + col * (fw + zpad)
        py = zpad + row * (fh + hdr + zpad)
        draw2.text((px + 4, py + 4), f"{meta['id']} {meta['en']} ({frame_reports[i]['physical_visible_size'][0]}x{frame_reports[i]['physical_visible_size'][1]})", fill=(220, 235, 255, 255))
        draw2.rectangle((px - 1, py + hdr - 1, px + fw, py + hdr + fh), outline=(65, 65, 100, 255))
        prev_2x.paste(fr.resize((fw, fh), Image.Resampling.NEAREST), (px, py + hdr), fr.resize((fw, fh), Image.Resampling.NEAREST))
    prev_2x.save(CHECKS_DIR / "preview_2x_grid.png")

    # 3. Pure White Silhouettes (4x2 at 1x)
    sil = Image.new("RGBA", (gw, gh), (18, 16, 30, 255))
    for i, fr in enumerate(final_frames):
        row, col = divmod(i, 4)
        px = pad + col * (PHYS_W + pad)
        py = pad + row * (PHYS_H + pad)
        a = fr.getchannel("A")
        white = Image.new("RGBA", fr.size, (240, 245, 255, 255))
        white.putalpha(a)
        sil.paste(white, (px, py), white)
    sil.save(CHECKS_DIR / "preview_silhouettes.png")

    # 4. Anchor & Margin Check Overlay (2x zoomed with (88,80) green crosshair and bbox)
    anc = Image.new("RGBA", (4 * fw + 5 * zpad, 2 * (fh + hdr) + 3 * zpad), (18, 18, 32, 255))
    drawA = ImageDraw.Draw(anc)
    for i, (fr, meta) in enumerate(zip(final_frames, FRAME_META)):
        row, col = divmod(i, 4)
        px = zpad + col * (fw + zpad)
        py = zpad + row * (fh + hdr + zpad)
        drawA.text((px + 4, py + 4), f"{meta['id']} anchor=(88,80) L/R/T/B={frame_reports[i]['physical_margins_lrtb']}", fill=(180, 255, 200, 255))
        drawA.rectangle((px, py + hdr, px + fw - 1, py + hdr + fh - 1), outline=(90, 90, 120, 255))
        up = fr.resize((fw, fh), Image.Resampling.NEAREST)
        anc.paste(up, (px, py + hdr), up)
        bx0, by0, bx1, by1 = [v * z for v in frame_reports[i]["physical_bbox"]]
        drawA.rectangle((px + bx0, py + hdr + by0, px + bx1 - 1, py + hdr + by1 - 1), outline=(255, 190, 60, 200))
        ax, ay = px + ANCHOR_LX * 2 * z, py + hdr + ANCHOR_LY * 2 * z
        drawA.line((px, ay, px + fw - 1, ay), fill=(60, 255, 120, 140), width=1)
        drawA.line((ax, py + hdr, ax, py + hdr + fh - 1), fill=(60, 255, 120, 140), width=1)
        drawA.ellipse((ax - 5, ay - 5, ax + 5, ay + 5), outline=(60, 255, 120, 255), width=2)
    anc.save(CHECKS_DIR / "preview_anchors.png")

    # 5. Side-by-side pitch-matched comparison with campaign.png
    # campaign.png displays ~75-logical-px bosses at ~4px per logical pixel (width 916 for 3 bosses);
    # displaying our 88x80 logical bosses at 2x our 2x2 physical sprite (= 4px per logical px) matches pitch 1:1!
    if CAMPAIGN_REF.exists():
        camp = Image.open(CAMPAIGN_REF).convert("RGBA")
        bg_col = camp.getpixel((4, 4))
        sample_ids = [0, 3, 6]
        up_w, up_h = PHYS_W * 2, PHYS_H * 2
        comp_w = max(camp.width, len(sample_ids) * up_w + (len(sample_ids) + 1) * 16)
        comp_h = camp.height + up_h + 44
        comp = Image.new("RGBA", (comp_w, comp_h), bg_col)
        comp.paste(camp, ((comp_w - camp.width) // 2, 0), camp)
        start_x = (comp_w - (len(sample_ids) * up_w + (len(sample_ids) - 1) * 16)) // 2
        for j, fid in enumerate(sample_ids):
            up = final_frames[fid].resize((up_w, up_h), Image.Resampling.NEAREST)
            comp.paste(up, (start_x + j * (up_w + 16), camp.height + 24), up)
        comp.save(CHECKS_DIR / "preview_vs_campaign.png")

    # 6. Animated GIF (1x and 2x)
    save_gif(final_frames, CHECKS_DIR / "preview_1x_loop.gif", duration=260)
    save_gif([f.resize((PHYS_W * 2, PHYS_H * 2), Image.Resampling.NEAREST) for f in final_frames], CHECKS_DIR / "preview_2x_loop.gif", duration=260)

    # Save calibration summary json
    manifest = {
        "boss": "RefractionAvatar (折光终相)",
        "canvas_physical": [PHYS_W, PHYS_H],
        "canvas_logical": [LOGICAL_W, LOGICAL_H],
        "pixel_pitch": 2,
        "alpha_mode": "binary_0_255",
        "anchor_physical": [ANCHOR_LX * 2, ANCHOR_LY * 2],
        "anchor_logical": [ANCHOR_LX, ANCHOR_LY],
        "uniform_scale_from_512": UNIFORM_SCALE,
        "total_palette_colors": len(all_used_colors),
        "palette_hex": [f"#{r:02X}{g:02X}{b:02X}" for _, (r, g, b), _ in PALETTE_SPEC],
        "frames": frame_reports,
    }
    (ROOT / "manifest.json").write_text(json.dumps(manifest, indent=2, ensure_ascii=False), encoding="utf-8")
    print("Done! Wrote clean/, final/, checks/, and manifest.json.")


if __name__ == "__main__":
    main()
