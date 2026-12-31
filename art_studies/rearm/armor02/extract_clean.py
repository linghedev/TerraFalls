#!/usr/bin/env python3
"""Extract crisp binary-alpha 384x384 high-res transparent sprites (clean/09.png..17.png)
from raw/raw-sheet.png without Lanczos blur or magenta JPEG fringe."""

from collections import deque
from pathlib import Path
import numpy as np
from PIL import Image

BASE = Path("/Users/linghe/project/terraria/art_studies/rearm/armor02")
RAW_PATH = BASE / "raw" / "raw-sheet.png"
CLEAN_DIR = BASE / "clean"
PREVIEW_DIR = BASE / "preview"


def is_magenta_bg(r: int, g: int, b: int) -> bool:
    return (
        r > 160
        and b > 160
        and g < 115
        and abs(r - b) < 80
        and (r + b - 2 * g) > 200
    )


def is_outer_magenta_fringe(r: int, g: int, b: int) -> bool:
    # Mid-to-bright purplish-magenta JPEG fringe pixels sitting outside the dark outline
    chroma = (r + b) / 2.0 - g
    return chroma > 48 and abs(r - b) < 65 and g < 95 and (r > 105 or b > 105)


def clean_cell(cell: Image.Image) -> Image.Image:
    arr = np.array(cell.convert("RGBA"), dtype=np.uint8)
    h, w, _ = arr.shape
    bg = np.zeros((h, w), dtype=bool)
    q: deque[tuple[int, int]] = deque()

    # 1. Border flood fill for outer magenta background
    for x in range(w):
        for y in (0, h - 1):
            r, g, b = int(arr[y, x, 0]), int(arr[y, x, 1]), int(arr[y, x, 2])
            if is_magenta_bg(r, g, b) and not bg[y, x]:
                bg[y, x] = True
                q.append((y, x))
    for y in range(h):
        for x in (0, w - 1):
            r, g, b = int(arr[y, x, 0]), int(arr[y, x, 1]), int(arr[y, x, 2])
            if is_magenta_bg(r, g, b) and not bg[y, x]:
                bg[y, x] = True
                q.append((y, x))

    while q:
        cy, cx = q.popleft()
        for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            ny, nx = cy + dy, cx + dx
            if 0 <= ny < h and 0 <= nx < w and not bg[ny, nx]:
                r, g, b = int(arr[ny, nx, 0]), int(arr[ny, nx, 1]), int(arr[ny, nx, 2])
                if is_magenta_bg(r, g, b):
                    bg[ny, nx] = True
                    q.append((ny, nx))

    # 2. Interior pure-magenta gaps (e.g. between arm and torso, backpack gap)
    strong_mag = (
        (arr[:, :, 0] > 185)
        & (arr[:, :, 1] < 85)
        & (arr[:, :, 2] > 185)
        & (~bg)
    )
    visited = np.zeros((h, w), dtype=bool)
    for y in range(h):
        for x in range(w):
            if strong_mag[y, x] and not visited[y, x]:
                pq = deque([(y, x)])
                visited[y, x] = True
                pts = [(y, x)]
                while pq:
                    cy, cx = pq.popleft()
                    for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                        ny, nx = cy + dy, cx + dx
                        if 0 <= ny < h and 0 <= nx < w and not visited[ny, nx] and not bg[ny, nx]:
                            r, g, b = int(arr[ny, nx, 0]), int(arr[ny, nx, 1]), int(arr[ny, nx, 2])
                            if is_magenta_bg(r, g, b):
                                visited[ny, nx] = True
                                pq.append((ny, nx))
                                pts.append((ny, nx))
                min_y = min(p[0] for p in pts)
                # Remove enclosed gaps: >=15px anywhere, or >=1px below helmet region (armpit/hip gaps)
                if len(pts) >= 15 or min_y >= 130:
                    for py, px in pts:
                        bg[py, px] = True

    # 3. Peel 2 passes of outer magenta JPEG fringe adjacent to bg
    for _ in range(2):
        padded = np.pad(bg, 1, mode="constant", constant_values=True)
        adj = (
            padded[:-2, 1:-1]
            | padded[2:, 1:-1]
            | padded[1:-1, :-2]
            | padded[1:-1, 2:]
        )
        peel = np.zeros((h, w), dtype=bool)
        ys, xs = np.where((~bg) & adj)
        for y, x in zip(ys, xs):
            r, g, b = int(arr[y, x, 0]), int(arr[y, x, 1]), int(arr[y, x, 2])
            if is_outer_magenta_fringe(r, g, b):
                peel[y, x] = True
        bg |= peel

    # 4. Keep only the largest connected foreground component (eliminates stray 1px JPEG specks)
    fg = ~bg
    comp_id = np.zeros((h, w), dtype=np.int32)
    cid = 0
    best_cid = 0
    best_area = 0
    for y in range(h):
        for x in range(w):
            if fg[y, x] and comp_id[y, x] == 0:
                cid += 1
                cq = deque([(y, x)])
                comp_id[y, x] = cid
                area = 0
                while cq:
                    cy, cx = cq.popleft()
                    area += 1
                    for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                        ny, nx = cy + dy, cx + dx
                        if 0 <= ny < h and 0 <= nx < w and fg[ny, nx] and comp_id[ny, nx] == 0:
                            comp_id[ny, nx] = cid
                            cq.append((ny, nx))
                if area > best_area:
                    best_area = area
                    best_cid = cid
    fg = comp_id == best_cid
    bg = ~fg

    # 5. Despill subtle magenta tint on surviving 1px dark outline pixels bordering bg
    padded = np.pad(bg, 1, mode="constant", constant_values=True)
    border = fg & (
        padded[:-2, 1:-1]
        | padded[2:, 1:-1]
        | padded[1:-1, :-2]
        | padded[1:-1, 2:]
        | padded[:-2, :-2]
        | padded[:-2, 2:]
        | padded[2:, :-2]
        | padded[2:, 2:]
    )
    ys, xs = np.where(border)
    for y, x in zip(ys, xs):
        r, g, b = int(arr[y, x, 0]), int(arr[y, x, 1]), int(arr[y, x, 2])
        # If edge pixel is dark-outline range with magenta cast, neutralize to crisp indigo-black
        if r < 115 and b < 120 and g < 60 and (r - g > 20 and b - g > 20):
            arr[y, x, 0] = min(r, 26)
            arr[y, x, 1] = min(g, 20)
            arr[y, x, 2] = min(b, 38)

    # Apply strict binary alpha
    arr[bg] = [0, 0, 0, 0]
    arr[fg, 3] = 255
    return Image.fromarray(arr, mode="RGBA")


def main() -> None:
    CLEAN_DIR.mkdir(parents=True, exist_ok=True)
    PREVIEW_DIR.mkdir(parents=True, exist_ok=True)
    raw = Image.open(RAW_PATH).convert("RGBA")
    W, H = raw.size
    cw, ch = W // 3, H // 3

    sheet = Image.new("RGBA", (384 * 3, 384 * 3), (0, 0, 0, 0))
    for idx in range(9):
        suit_id = idx + 9
        row, col = divmod(idx, 3)
        cell = raw.crop((col * cw, row * ch, (col + 1) * cw, (row + 1) * ch))
        cleaned = clean_cell(cell)
        bbox = cleaned.getbbox()
        cropped = cleaned.crop(bbox)
        w, h = cropped.size
        canvas = Image.new("RGBA", (384, 384), (0, 0, 0, 0))
        paste_x = (384 - w) // 2
        paste_y = 360 - h  # bottom aligned at y=360 (last pixel row 359)
        canvas.paste(cropped, (paste_x, paste_y))
        out_path = CLEAN_DIR / f"{suit_id:02d}.png"
        canvas.save(out_path)
        sheet.paste(canvas, (col * 384, row * 384), canvas)

        arr = np.array(canvas)
        alpha = arr[:, :, 3]
        vis = arr[alpha > 0]
        partial = int(np.sum((alpha > 0) & (alpha < 255)))
        mag = int(np.sum((vis[:, 0] > 180) & (vis[:, 1] < 90) & (vis[:, 2] > 180)))
        print(f"clean/{suit_id:02d}.png: cropped={w}x{h}, paste=({paste_x},{paste_y}), partial_alpha={partial}, magenta_px={mag}")

    # Save dark-background preview of clean 3x3 sheet
    bg_preview = Image.new("RGBA", sheet.size, (32, 34, 48, 255))
    bg_preview.alpha_composite(sheet)
    bg_preview.save(PREVIEW_DIR / "clean-sheet-3x3.png")


if __name__ == "__main__":
    main()
