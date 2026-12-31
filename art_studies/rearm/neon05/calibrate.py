#!/usr/bin/env python3
"""Deterministic pixel-grid calibration & visual QC board generator for neon05 (arm 058-069).

Takes the magenta-keyed outputs from `generate2dsprite.py process` (using un-blurred raw crops),
cleans residual interior magenta fringe, performs saliency-preserving grid sampling into
exact 2x2 uniform logical pixels with binary 0/255 alpha, enforces a clean deep-indigo (#12101C)
outline and curated 10-18 color palette per weapon, adds a 1-logical-cell (2px) transparent
safe border on all four sides, and renders 1x / 4x / pure-silhouette review sheets.
"""

from __future__ import annotations

from collections import deque
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw

BASE = Path("/Users/linghe/project/terraria/art_studies/rearm/neon05")
PROCESSED = BASE / "processed"
FINAL = BASE / "final"
REVIEW = BASE / "review"
PLASMA_REF = Path("/Users/linghe/project/terraria/art_studies/plasma-01/PlasmaGun.png")

INK_RGB = (18, 16, 28)  # CanticlesArt.Ink (#12101C)

# Source mapping from generate2dsprite.py process outputs:
# (index, name, zh_name, kind, src_type, src_path, grid_rc, vis_w, vis_h, max_colors, boost, cov_thresh)
SPECS = [
    (58, "Astrolabe of Omen", "占兆星盘", "compact", "sheet", PROCESSED / "pack-compact-a/raw-sheet-clean.png", (0, 0), 21, 24, 15, "cyan", 0.46),
    (59, "Ember-Censer of Ignis", "炽灰香炉", "compact", "sheet", PROCESSED / "pack-compact-a/raw-sheet-clean.png", (0, 1), 13, 24, 15, "amber", 0.42),
    (60, "Grav-Fork of Telekinesis", "念动音叉", "horizontal", "sheet", PROCESSED / "pack-horiz-a/raw-sheet-clean.png", (0, 0), 34, 11, 15, "cyan", 0.45),
    (61, "Vena-Chalice of Biomancy", "生灵圣杯", "compact", "sheet", PROCESSED / "pack-compact-a/raw-sheet-clean.png", (1, 0), 16, 24, 15, "green", 0.42),
    (62, "Choir-Bell of Telepathy", "灵歌钟铃", "compact", "sheet", PROCESSED / "pack-compact-a/raw-sheet-clean.png", (1, 1), 18, 24, 15, "violet_bottom", 0.42),
    (63, "Hex-Grimoire of the Rift", "裂隙咒典", "compact", "single", PROCESSED / "single-063/raw.png", None, 22, 24, 15, "violet", 0.42),
    (64, "Sandglass of Echoed Seconds", "回秒沙漏", "compact", "single", PROCESSED / "single-064/raw.png", None, 17, 24, 14, "teal", 0.44),
    (65, "Abjuration Crook of Null", "破法牧杖", "horizontal", "sheet", PROCESSED / "pack-horiz-a/raw-sheet-clean.png", (0, 1), 35, 11, 14, "ivory", 0.47),
    (66, "Fulmination Rod of Tempest", "唤雷电杆", "horizontal", "sheet", PROCESSED / "pack-horiz-a/raw-sheet-clean.png", (1, 0), 35, 10, 15, "blue", 0.45),
    (67, "Aether-Loom Spindle", "以太织梭", "horizontal", "sheet", PROCESSED / "pack-horiz-a/raw-sheet-clean.png", (1, 1), 35, 10, 15, "cyan_coral", 0.48),
    (68, "Sanguine Canticle Athame", "猩红圣咏仪刃", "horizontal", "single", PROCESSED / "single-068/raw.png", None, 34, 11, 15, "crimson", 0.44),
    (69, "Empyrean Choir-Reliquary", "苍穹圣咏匣", "compact", "single", PROCESSED / "single-069/raw.png", None, 16, 24, 15, "violet_cyan", 0.48),
]


def clean_magenta_thorough(img: Image.Image) -> Image.Image:
    """Remove solid magenta background AND interior magenta hole fringes cleanly."""
    arr = np.array(img.convert("RGBA"), dtype=np.int32)
    r, g, b, a = arr[:, :, 0], arr[:, :, 1], arr[:, :, 2], arr[:, :, 3]

    dist = np.sqrt((r - 255) ** 2 + g ** 2 + (b - 255) ** 2)
    is_mag = (a == 0) | (dist < 118) | ((r > 140) & (b > 140) & (g < np.minimum(r, b) - 62))
    arr[is_mag] = [0, 0, 0, 0]

    for _ in range(3):
        trans = arr[:, :, 3] == 0
        adj = np.zeros_like(trans)
        adj[1:, :] |= trans[:-1, :]
        adj[:-1, :] |= trans[1:, :]
        adj[:, 1:] |= trans[:, :-1]
        adj[:, :-1] |= trans[:, 1:]
        r, g, b, a = arr[:, :, 0], arr[:, :, 1], arr[:, :, 2], arr[:, :, 3]
        dist = np.sqrt((r - 255) ** 2 + g ** 2 + (b - 255) ** 2)
        fringe = (a > 0) & adj & ((dist < 190) | ((r > g + 35) & (b > g + 35)))
        lum = 0.299 * r + 0.587 * g + 0.114 * b
        dark_fringe = fringe & (lum < 80) & (dist > 130)
        erase_fringe = fringe & ~dark_fringe
        arr[dark_fringe] = [INK_RGB[0], INK_RGB[1], INK_RGB[2], 255]
        arr[erase_fringe] = [0, 0, 0, 0]

    return Image.fromarray(arr.astype(np.uint8), "RGBA")


def keep_largest_component(img: Image.Image) -> Image.Image:
    """Keep the main connected component (and any intentional pieces >= 1.5% area) to drop specks."""
    arr = np.array(img)
    alpha = arr[:, :, 3] > 0
    h, w = alpha.shape
    visited = np.zeros((h, w), dtype=bool)
    comps: list[list[tuple[int, int]]] = []
    for y in range(h):
        for x in range(w):
            if not alpha[y, x] or visited[y, x]:
                continue
            q = deque([(x, y)])
            visited[y, x] = True
            pts = []
            while q:
                cx, cy = q.popleft()
                pts.append((cx, cy))
                for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                    nx, ny = cx + dx, cy + dy
                    if 0 <= nx < w and 0 <= ny < h and alpha[ny, nx] and not visited[ny, nx]:
                        visited[ny, nx] = True
                        q.append((nx, ny))
            comps.append(pts)
    if not comps:
        return img
    comps.sort(key=len, reverse=True)
    largest = len(comps[0])
    out = np.zeros_like(arr)
    for comp in comps:
        if len(comp) >= max(20, int(largest * 0.015)):
            for x, y in comp:
                out[y, x] = arr[y, x]
    return Image.fromarray(out, "RGBA")


def is_accent_pixel(rgb: np.ndarray, boost: str) -> np.ndarray:
    """Identify restrained focal-core pixels so quantization never washes them out."""
    r, g, b = rgb[:, 0].astype(int), rgb[:, 1].astype(int), rgb[:, 2].astype(int)
    if boost == "cyan":
        return (b > 145) & (g > 155) & (b > r + 20)
    if boost == "amber":
        return (r > 175) & (g > 75) & (b < 110)
    if boost == "green":
        return (g > 115) & (g > r + 25) & (g > b + 20)
    if boost in ("violet", "violet_bottom"):
        return (b > 100) & (r > 75) & (g < np.minimum(r, b) - 12)
    if boost == "teal":
        return (g > 135) & (b > 125) & (g > r + 25)
    if boost == "ivory":
        return (r > 220) & (g > 220) & (b > 218)
    if boost == "blue":
        return (b > 155) & (g > 145) & (b > r + 10)
    if boost == "cyan_coral":
        return ((b > 145) & (g > 160) & (b > r + 10)) | ((r > 175) & (g > 70) & (g < 145) & (b > 65) & (b < 145))
    if boost == "crimson":
        return (r > 145) & (g < 70) & (b < 80)
    if boost == "violet_cyan":
        return ((b > 150) & (g > 160)) | ((b > 105) & (r > 75) & (g < b - 25))
    return np.zeros(len(rgb), dtype=bool)


def sample_logical_grid(cropped: Image.Image, lw: int, lh: int, boost: str, cov_thresh: float) -> np.ndarray:
    """Saliency-preserving downsampling into an exact (lh, lw, 4) RGBA logical grid."""
    arr = np.array(cropped, dtype=np.uint8)
    sh, sw, _ = arr.shape
    grid = np.zeros((lh, lw, 4), dtype=np.uint8)

    for gy in range(lh):
        y0 = int(round(gy * sh / lh))
        y1 = max(y0 + 1, int(round((gy + 1) * sh / lh)))
        for gx in range(lw):
            x0 = int(round(gx * sw / lw))
            x1 = max(x0 + 1, int(round((gx + 1) * sw / lw)))
            patch = arr[y0:y1, x0:x1].reshape(-1, 4)
            opaque = patch[patch[:, 3] > 127]
            cov = len(opaque) / max(1, len(patch))
            if cov < cov_thresh:
                continue

            rgb = opaque[:, :3]
            lum = 0.299 * rgb[:, 0] + 0.587 * rgb[:, 1] + 0.114 * rgb[:, 2]
            # Strict true-ink threshold so dark iron / oxblood / royal-plum midtones stay colorful!
            dark_mask = lum < 36
            dark_frac = dark_mask.mean()

            # Protect restrained focal core accents first
            acc_mask = is_accent_pixel(rgb, boost)
            # For 062 Choir-Bell, restrict violet clapper accent boost to the lower clapper zone
            if boost == "violet_bottom" and gy < int(lh * 0.72):
                acc_mask = np.zeros(len(rgb), dtype=bool)
            if acc_mask.mean() >= 0.24 and dark_frac < 0.62:
                sel = rgb[acc_mask]
                med = np.median(sel, axis=0)
                idx = np.argmin(np.sum((sel.astype(float) - med) ** 2, axis=1))
                col = sel[idx]
                grid[gy, gx] = [col[0], col[1], col[2], 255]
                continue

            if dark_frac >= 0.58:
                grid[gy, gx] = [INK_RGB[0], INK_RGB[1], INK_RGB[2], 255]
                continue

            # Dominant coherent non-ink color cluster (coarse 3D histogram mode)
            non_dark = rgb[~dark_mask] if (~dark_mask).any() else rgb
            bins = non_dark // 24
            keys = bins[:, 0] * 100 + bins[:, 1] * 10 + bins[:, 2]
            uniq, counts = np.unique(keys, return_counts=True)
            best_key = uniq[np.argmax(counts)]
            cluster = non_dark[keys == best_key]
            med = np.median(cluster, axis=0)
            idx = np.argmin(np.sum((cluster.astype(float) - med) ** 2, axis=1))
            col = cluster[idx]
            grid[gy, gx] = [col[0], col[1], col[2], 255]

    return grid


def refine_ink_and_quantize(grid: np.ndarray, max_colors: int, boost: str) -> np.ndarray:
    """Ensure crisp closed deep-indigo outline and quantize non-ink colors cleanly to max_colors."""
    lh, lw, _ = grid.shape
    out = grid.copy()

    # 1. Remove isolated 1-2 cell detached speckles
    alpha = out[:, :, 3] > 0
    visited = np.zeros((lh, lw), dtype=bool)
    comps = []
    for y in range(lh):
        for x in range(lw):
            if not alpha[y, x] or visited[y, x]:
                continue
            q = deque([(x, y)])
            visited[y, x] = True
            pts = []
            while q:
                cx, cy = q.popleft()
                pts.append((cx, cy))
                for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                    nx, ny = cx + dx, cy + dy
                    if 0 <= nx < lw and 0 <= ny < lh and alpha[ny, nx] and not visited[ny, nx]:
                        visited[ny, nx] = True
                        q.append((nx, ny))
            comps.append(pts)
    if comps:
        comps.sort(key=len, reverse=True)
        for comp in comps[1:]:
            if len(comp) <= 2:
                for x, y in comp:
                    out[y, x] = [0, 0, 0, 0]

    # 2. Snap only true near-black ink pixels (lum < 32) to exact INK_RGB
    opaque_mask = out[:, :, 3] > 0
    lum = 0.299 * out[:, :, 0] + 0.587 * out[:, :, 1] + 0.114 * out[:, :, 2]
    near_ink = opaque_mask & (lum < 32)
    out[near_ink] = [INK_RGB[0], INK_RGB[1], INK_RGB[2], 255]
    is_ink = opaque_mask & (
        (out[:, :, 0] == INK_RGB[0]) & (out[:, :, 1] == INK_RGB[1]) & (out[:, :, 2] == INK_RGB[2])
    )

    non_ink_mask = opaque_mask & ~is_ink
    non_ink_coords = np.argwhere(non_ink_mask)
    if len(non_ink_coords) > 0:
        pixels = out[non_ink_mask][:, :3]
        acc_flags = is_accent_pixel(pixels, boost)

        target_non_ink = max(8, max_colors - 1)
        acc_pixels = pixels[acc_flags]
        body_pixels = pixels[~acc_flags]

        palette_list = [np.array(INK_RGB, dtype=np.uint8)]

        def quantize_group(px: np.ndarray, k: int) -> list[np.ndarray]:
            if len(px) == 0 or k <= 0:
                return []
            uniq = np.unique(px, axis=0)
            if len(uniq) <= k:
                return [c for c in uniq]
            strip = Image.fromarray(px.reshape(1, -1, 3), "RGB")
            q = strip.quantize(colors=k, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE)
            pal = np.array(q.getpalette()[: k * 3], dtype=np.uint8).reshape(-1, 3)
            used = np.unique(np.array(q))
            return [pal[i] for i in used]

        if len(acc_pixels) >= 2:
            k_acc = min(3, max(2, len(np.unique(acc_pixels, axis=0))))
            k_body = max(7, target_non_ink - k_acc)
            palette_list.extend(quantize_group(body_pixels, k_body))
            palette_list.extend(quantize_group(acc_pixels, k_acc))
        else:
            palette_list.extend(quantize_group(pixels, target_non_ink))

        pal_arr = np.unique(np.array(palette_list, dtype=np.uint8), axis=0).astype(float)
        non_ink_pal = pal_arr[
            ~((pal_arr[:, 0] == INK_RGB[0]) & (pal_arr[:, 1] == INK_RGB[1]) & (pal_arr[:, 2] == INK_RGB[2]))
        ]
        weights = np.array([2.0, 4.0, 3.0])
        if len(non_ink_pal) > 0:
            for y, x in non_ink_coords:
                c = out[y, x, :3].astype(float)
                d = np.sum(((non_ink_pal - c) ** 2) * weights, axis=1)
                best = non_ink_pal[np.argmin(d)].astype(np.uint8)
                out[y, x] = [best[0], best[1], best[2], 255]

    # 3. Pad by 1 transparent safe cell on all 4 sides and enforce closed exterior #12101C outline
    padded = np.zeros((lh + 2, lw + 2, 4), dtype=np.uint8)
    padded[1:-1, 1:-1] = out

    ph, pw = padded.shape[:2]
    ext = np.zeros((ph, pw), dtype=bool)
    q = deque([(0, 0)])
    ext[0, 0] = True
    while q:
        cx, cy = q.popleft()
        for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            nx, ny = cx + dx, cy + dy
            if 0 <= nx < pw and 0 <= ny < ph and not ext[ny, nx] and padded[ny, nx, 3] == 0:
                ext[ny, nx] = True
                q.append((nx, ny))

    add_ink = np.zeros((ph, pw), dtype=bool)
    for y in range(1, ph - 1):
        for x in range(1, pw - 1):
            if padded[y, x, 3] == 0:
                continue
            if tuple(padded[y, x, :3]) == INK_RGB:
                continue
            for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                nx, ny = x + dx, y + dy
                if ext[ny, nx]:
                    # Keep outer 1-cell margin 100% transparent by inking boundary pixel if needed
                    if 1 <= nx < pw - 1 and 1 <= ny < ph - 1:
                        add_ink[ny, nx] = True
                    else:
                        padded[y, x] = [INK_RGB[0], INK_RGB[1], INK_RGB[2], 255]
    padded[add_ink] = [INK_RGB[0], INK_RGB[1], INK_RGB[2], 255]

    return padded


def process_one(spec) -> dict:
    idx, name, zh_name, kind, src_type, src_path, grid_rc, vis_w, vis_h, max_colors, boost, cov_thresh = spec
    im = Image.open(src_path).convert("RGBA")
    if src_type == "sheet":
        row, col = grid_rc
        cw, ch = im.width // 2, im.height // 2
        im = im.crop((col * cw, row * ch, (col + 1) * cw, (row + 1) * ch))

    cleaned = clean_magenta_thorough(im)
    cleaned = keep_largest_component(cleaned)
    bbox = cleaned.getbbox()
    assert bbox is not None, f"Empty sprite for {idx}"
    cropped = cleaned.crop(bbox)

    cw, ch = cropped.size
    if kind == "horizontal":
        nat_h = max(8, min(14, int(round(vis_w * ch / cw))))
        lw, lh = vis_w, max(vis_h, nat_h)
    else:
        nat_w = max(10, min(24, int(round(vis_h * cw / ch))))
        lw, lh = max(vis_w, nat_w), vis_h

    logical = sample_logical_grid(cropped, lw, lh, boost, cov_thresh)
    padded_logical = refine_ink_and_quantize(logical, max_colors, boost)

    plh, plw = padded_logical.shape[:2]
    logical_img = Image.fromarray(padded_logical, "RGBA")
    final_img = logical_img.resize((plw * 2, plh * 2), Image.Resampling.NEAREST)

    FINAL.mkdir(parents=True, exist_ok=True)
    out_path = FINAL / f"{idx:03d}.png"
    final_img.save(out_path)

    vis_px = padded_logical[padded_logical[:, :, 3] > 0][:, :3]
    colors = len(np.unique(vis_px, axis=0))
    return {
        "index": idx,
        "name": name,
        "zh_name": zh_name,
        "kind": kind,
        "logical_size": [plw, plh],
        "physical_size": [plw * 2, plh * 2],
        "colors": colors,
        "out_path": str(out_path),
        "final_img": final_img,
    }


def make_review_board(results: list[dict]) -> None:
    REVIEW.mkdir(parents=True, exist_ok=True)
    plasma = Image.open(PLASMA_REF).convert("RGBA")

    cols, rows = 4, 4
    cell_w, cell_h = 360, 260
    board = Image.new("RGBA", (cols * cell_w, rows * cell_h), (20, 22, 34, 255))
    draw = ImageDraw.Draw(board)

    items = results + [{
        "index": -1,
        "name": "REF PlasmaGun",
        "zh_name": "REF",
        "kind": "ref",
        "logical_size": [plasma.width // 2, plasma.height // 2],
        "physical_size": [plasma.width, plasma.height],
        "colors": len({p[:3] for p in plasma.getdata() if p[3]}),
        "final_img": plasma,
    }]

    for i, item in enumerate(items):
        r, c = divmod(i, cols)
        ox, oy = c * cell_w, r * cell_h
        draw.rectangle((ox + 6, oy + 6, ox + cell_w - 6, oy + cell_h - 6), fill=(30, 34, 50, 255), outline=(66, 74, 102, 255), width=2)
        title = f"{item['index']:03d} {item['name']}" if item["index"] >= 0 else item["name"]
        meta = f"{item['logical_size'][0]}x{item['logical_size'][1]}L ({item['physical_size'][0]}x{item['physical_size'][1]}px) | {item['colors']}c"
        draw.text((ox + 14, oy + 12), title, fill=(240, 244, 255, 255))
        draw.text((ox + 14, oy + 28), meta, fill=(160, 174, 204, 255))

        img = item["final_img"]
        z = 3 if img.width > 64 else 4
        zoomed = img.resize((img.width * z, img.height * z), Image.Resampling.NEAREST)
        zx = ox + 14 + max(0, (220 - zoomed.width) // 2)
        zy = oy + 52 + max(0, (190 - zoomed.height) // 2)
        board.alpha_composite(zoomed, (zx, zy))

        draw.rectangle((ox + 244, oy + 52, ox + cell_w - 14, oy + 142), fill=(18, 20, 30, 255), outline=(54, 60, 82, 255))
        draw.text((ox + 250, oy + 56), "1x", fill=(140, 152, 180, 255))
        ix = ox + 244 + max(0, ((cell_w - 14 - 244) - img.width) // 2)
        iy = oy + 72 + max(0, (66 - img.height) // 2)
        board.alpha_composite(img, (ix, iy))

        draw.rectangle((ox + 244, oy + 150, ox + cell_w - 14, oy + 244), fill=(14, 15, 24, 255), outline=(54, 60, 82, 255))
        draw.text((ox + 250, oy + 154), "Silh 1x", fill=(140, 152, 180, 255))
        s_arr = np.array(img)
        sil = np.zeros_like(s_arr)
        sil[s_arr[:, :, 3] > 0] = [235, 240, 252, 255]
        sil_img = Image.fromarray(sil, "RGBA")
        sx = ox + 244 + max(0, ((cell_w - 14 - 244) - sil_img.width) // 2)
        sy = oy + 170 + max(0, (68 - sil_img.height) // 2)
        board.alpha_composite(sil_img, (sx, sy))

    board.save(REVIEW / "qc-board.png")

    strip_w = 13 * 92 + 24
    strip_h = 3 * 92 + 40
    strip = Image.new("RGBA", (strip_w, strip_h), (22, 24, 36, 255))
    sdraw = ImageDraw.Draw(strip)
    sdraw.rectangle((0, 108, strip_w, 200), fill=(122, 152, 188, 255))
    sdraw.rectangle((0, 200, strip_w, strip_h), fill=(14, 14, 22, 255))
    for i, item in enumerate(items):
        cx = 12 + i * 92 + 46
        img = item["final_img"]
        lbl = f"{item['index']:03d}" if item["index"] >= 0 else "REF"
        sdraw.text((cx - 12, 8), lbl, fill=(220, 226, 245, 255))
        strip.alpha_composite(img, (cx - img.width // 2, 64 - img.height // 2))
        strip.alpha_composite(img, (cx - img.width // 2, 154 - img.height // 2))
        s_arr = np.array(img)
        sil = np.zeros_like(s_arr)
        sil[s_arr[:, :, 3] > 0] = [240, 244, 255, 255]
        sil_img = Image.fromarray(sil, "RGBA")
        strip.alpha_composite(sil_img, (cx - sil_img.width // 2, 252 - sil_img.height // 2))
    strip.save(REVIEW / "game-1x-silhouette.png")


def main() -> None:
    results = []
    for spec in SPECS:
        res = process_one(spec)
        results.append(res)
        print(f"{res['index']:03d} ({res['name']}): logical={res['logical_size']} phys={res['physical_size']} colors={res['colors']}")
    make_review_board(results)
    print("Review boards saved to", REVIEW)


if __name__ == "__main__":
    main()
