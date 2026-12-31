#!/usr/bin/env python3
"""Clean high-res split sprites (clean/18..25.png) and produce 48x56 2x2 Terraria sprites (final/18..25.png)."""
from __future__ import annotations

import json
import subprocess
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage

ROOT = Path("/Users/linghe/project/terraria/art_studies/rearm/armor03")
PROC_DIR = ROOT / "processed"
CLEAN_DIR = ROOT / "clean"
FINAL_DIR = ROOT / "final"
QC_DIR = ROOT / "qc"
INSPECT_SCRIPT = Path("/Users/linghe/.codex/skills/terraria-sprite-workflow/scripts/inspect_sprite.py")

# Curated disciplined 12-14 color palettes per suit.
# Index 0 = closed dark indigo-black outline.
# `visor_indices` are excluded from generic armor quantization so silver/cream never maps onto neon visor swatches.
SUITS = [
    {
        "id": 18, "proc": "suit-1.png", "key": "BlackTemplars", "cn": "黑色圣堂",
        "part_names": ["黑色圣堂 · 十字巨盔", "黑色圣堂 · 誓言战袍甲", "黑色圣堂 · 链誓护腿"],
        "bulk": "standard", "scale_h": 24.0, "occ_thresh": 0.43,
        "visor_idx": 11, "visor_indices": [11],
        "visor_fn": lambda pts: (pts[:, 0] > 175) & (pts[:, 1] > 130) & ((pts[:, 0] - pts[:, 2]) > 75),
        "palette": [
            (20, 21, 36),     # 0 outline indigo-black
            (38, 41, 56),     # 1 dark charcoal shade
            (62, 66, 84),     # 2 charcoal mid
            (96, 102, 124),   # 3 steel highlight
            (142, 148, 168),  # 4 bright edge glint
            (138, 128, 112),  # 5 tabard shadow
            (188, 178, 158),  # 6 tabard mid
            (228, 222, 206),  # 7 bone-white light
            (246, 244, 234),  # 8 crisp white highlight
            (148, 106, 44),   # 9 dark gold shade
            (218, 172, 74),   # 10 warm gold mid
            (255, 224, 118),  # 11 bright gold visor/trim
            (84, 72, 64),     # 12 dark chain/leather
        ],
    },
    {
        "id": 19, "proc": "suit-2.png", "key": "GreyKnights", "cn": "灰骑士",
        "part_names": ["灰骑士 · 灵盾兜帽盔", "灰骑士 · 圣银重甲", "灰骑士 · 驱魔重靴"],
        "bulk": "heavy", "scale_h": 24.2, "occ_thresh": 0.43,
        "visor_idx": 10, "visor_indices": [9, 10, 11],
        # Chromatic cyan only — excludes neutral silver highlights!
        "visor_fn": lambda pts: (pts[:, 2] > 165) & (pts[:, 1] > 145) & ((pts[:, 2] - pts[:, 0]) > 42) & ((pts[:, 1] - pts[:, 0]) > 22),
        "palette": [
            (20, 24, 38),     # 0 outline
            (54, 64, 84),     # 1 deep steel shadow
            (96, 110, 134),   # 2 steel shade
            (146, 162, 186),  # 3 silver-steel mid
            (194, 208, 226),  # 4 bright silver light
            (234, 242, 252),  # 5 specular silver glint
            (136, 94, 34),    # 6 antique gold shadow
            (198, 148, 52),   # 7 antique gold mid
            (240, 200, 92),   # 8 bright gold highlight
            (58, 166, 214),   # 9 cyan glow mid
            (132, 236, 255),  # 10 icy cyan bright
            (220, 252, 255),  # 11 cyan core
        ],
    },
    {
        "id": 20, "proc": "suit-3.png", "key": "Deathwatch", "cn": "死亡守望",
        "part_names": ["死亡守望 · 测距战术盔", "死亡守望 · 银肩胸甲", "死亡守望 · 猎异护腿"],
        "bulk": "standard", "scale_h": 24.2, "occ_thresh": 0.39,
        "visor_idx": 10, "visor_indices": [9, 10, 11],
        "visor_fn": lambda pts: (pts[:, 0] > 145) & ((pts[:, 0] - pts[:, 1]) > 75) & ((pts[:, 0] - pts[:, 2]) > 75),
        "palette": [
            (18, 20, 34),     # 0 outline
            (36, 40, 56),     # 1 gunmetal dark
            (58, 64, 82),     # 2 gunmetal mid
            (92, 100, 120),   # 3 gunmetal light
            (126, 138, 158),  # 4 silver arm shadow
            (180, 192, 210),  # 5 silver arm mid
            (230, 238, 248),  # 6 bright silver highlight
            (74, 52, 42),     # 7 pouch shadow
            (118, 86, 62),    # 8 pouch mid
            (172, 34, 38),    # 9 crimson dark
            (248, 66, 58),    # 10 glowing red optic
            (255, 174, 138),  # 11 optic hot core
        ],
    },
    {
        "id": 21, "proc": "suit-4.png", "key": "BlackLegion", "cn": "黑色军团",
        "part_names": ["黑色军团 · 獠牙战帅盔", "黑色军团 · 八芒星重甲", "黑色军团 · 裂爪重靴"],
        "bulk": "heavy", "scale_h": 24.6, "occ_thresh": 0.42,
        "visor_idx": 10, "visor_indices": [9, 10, 11],
        "visor_fn": lambda pts: (pts[:, 2] > 135) & (pts[:, 0] > 110) & ((pts[:, 2] - pts[:, 1]) > 42),
        "palette": [
            (18, 16, 30),     # 0 outline
            (34, 32, 48),     # 1 obsidian shadow
            (56, 54, 74),     # 2 obsidian mid
            (88, 86, 110),    # 3 obsidian glint
            (124, 86, 36),    # 4 bronze-gold shadow
            (184, 138, 54),   # 5 burnished gold mid
            (232, 188, 90),   # 6 bright gold highlight
            (176, 158, 128),  # 7 tusk bone shade
            (234, 220, 192),  # 8 tusk bone light
            (132, 72, 200),   # 9 violet glow dark
            (198, 126, 255),  # 10 amethyst bright
            (240, 208, 255),  # 11 violet core
        ],
    },
    {
        "id": 22, "proc": "suit-5.png", "key": "BloodRavens", "cn": "鲜血鸦",
        "part_names": ["鲜血鸦 · 智库圣物盔", "鲜血鸦 · 秘典胸甲", "鲜血鸦 · 铭记护腿"],
        "bulk": "standard", "scale_h": 23.6, "occ_thresh": 0.42,
        "visor_idx": 11, "visor_indices": [11, 12],
        # High-saturation amber-yellow only — excludes parchment cream (which has B > 125)!
        "visor_fn": lambda pts: (pts[:, 0] > 195) & (pts[:, 1] > 135) & (pts[:, 2] < 105) & ((pts[:, 0] - pts[:, 2]) > 125),
        "palette": [
            (24, 16, 28),     # 0 outline
            (80, 22, 32),     # 1 deep oxblood shadow
            (134, 32, 40),    # 2 crimson mid
            (178, 50, 54),    # 3 crimson light
            (214, 86, 76),    # 4 crimson highlight
            (136, 114, 86),   # 5 parchment/bronze shadow
            (188, 168, 134),  # 6 parchment mid
            (226, 212, 178),  # 7 warm parchment cream light
            (246, 238, 212),  # 8 parchment cream highlight
            (72, 68, 78),     # 9 steel vent dark
            (128, 128, 142),  # 10 steel vent light
            (255, 198, 68),   # 11 amber eye/clasp
            (255, 242, 166),  # 12 amber core
        ],
    },
    {
        "id": 23, "proc": "suit-6.png", "key": "Carcharodons", "cn": "鲨人战团",
        "part_names": ["鲨人战团 · 鲨鳍猎盔", "鲨人战团 · 放逐胸甲", "鲨人战团 · 深渊护腿"],
        "bulk": "standard", "scale_h": 25.0, "occ_thresh": 0.42,
        "visor_idx": 10, "visor_indices": [9, 10, 11],
        "visor_fn": lambda pts: (pts[:, 1] > 155) & (pts[:, 2] > 155) & ((pts[:, 2] - pts[:, 0]) > 45),
        "palette": [
            (18, 22, 34),     # 0 outline
            (54, 62, 74),     # 1 slate shadow
            (86, 98, 112),    # 2 shark-grey mid
            (124, 138, 152),  # 3 shark-grey light
            (166, 178, 190),  # 4 pale steel glint
            (204, 210, 214),  # 5 pale bone-white mid
            (238, 242, 246),  # 6 bone-white highlight
            (86, 62, 44),     # 7 leather pouch dark
            (132, 94, 64),    # 8 leather pouch mid
            (46, 168, 178),   # 9 seafoam-teal dark
            (110, 238, 236),  # 10 seafoam-teal bright
            (210, 254, 252),  # 11 teal core
        ],
    },
    {
        "id": 24, "proc": "suit-7.png", "key": "ImperialGuard", "cn": "帝国卫队",
        "part_names": ["帝国卫队 · 战术护目盔", "帝国卫队 · 指挥防弹甲", "帝国卫队 · 行军战靴"],
        "bulk": "slim", "scale_h": 23.6, "occ_thresh": 0.40,
        "visor_idx": 12, "visor_indices": [11, 12, 13],
        "visor_fn": lambda pts: (pts[:, 0] > 165) & ((pts[:, 0] - pts[:, 2]) > 95) & ((pts[:, 0] - pts[:, 1]) > 50),
        "palette": [
            (20, 22, 28),     # 0 outline
            (48, 62, 42),     # 1 olive dark shadow
            (78, 100, 62),    # 2 olive drab mid
            (116, 140, 88),   # 3 olive drab light
            (156, 176, 118),  # 4 olive rim glint
            (122, 108, 78),   # 5 khaki fatigue shadow
            (168, 150, 110),  # 6 khaki fatigue mid
            (208, 190, 146),  # 7 khaki fatigue light
            (76, 54, 38),     # 8 leather/boot dark
            (118, 86, 56),    # 9 leather/boot mid
            (68, 74, 84),     # 10 respirator steel
            (204, 48, 36),    # 11 goggles deep red
            (255, 96, 52),    # 12 goggles bright orange-red
            (255, 202, 112),  # 13 goggles glint
        ],
    },
    {
        "id": 25, "proc": "suit-8.png", "key": "Custodes", "cn": "帝皇禁军",
        "part_names": ["帝皇禁军 · 金锥羽冠盔", "帝皇禁军 · 黄金重甲", "帝皇禁军 · 禁卫重靴"],
        "bulk": "heavy", "scale_h": 25.0, "occ_thresh": 0.42,
        "visor_idx": 10, "visor_indices": [9, 10, 11],
        "visor_fn": lambda pts: (pts[:, 2] > 155) & (pts[:, 1] > 145) & ((pts[:, 2] - pts[:, 0]) > 45),
        "palette": [
            (28, 18, 22),     # 0 outline warm dark obsidian
            (118, 74, 24),    # 1 deep antique gold shadow
            (178, 122, 34),   # 2 rich gold shade
            (226, 176, 56),   # 3 radiant imperial gold mid
            (252, 218, 108),  # 4 bright gold light
            (255, 244, 186),  # 5 gold specular glint
            (112, 22, 30),    # 6 royal crimson shadow
            (174, 34, 40),    # 7 royal crimson mid
            (224, 62, 58),    # 8 crimson highlight
            (52, 168, 212),   # 9 azure-cyan mid
            (132, 238, 255),  # 10 bright cyan visor/gem
            (220, 252, 255),  # 11 cyan core
        ],
    },
]


def despill_magenta_border(arr: np.ndarray, remove_interior_magenta: bool = True) -> np.ndarray:
    """Remove JPEG magenta fringe along silhouette border, clean enclosed magenta pockets, binarize alpha."""
    out = arr.copy()
    alpha = out[:, :, 3]
    mask = alpha >= 140
    r = out[:, :, 0].astype(np.int16)
    g = out[:, :, 1].astype(np.int16)
    b = out[:, :, 2].astype(np.int16)
    magenta_excess = np.minimum(r, b) - g

    if remove_interior_magenta:
        enclosed = mask & (r > 125) & (b > 120) & (g < 85) & (magenta_excess > 55)
        if np.any(enclosed):
            enclosed_ring = ndimage.binary_dilation(enclosed, iterations=1) & mask & (magenta_excess > 30)
            mask = mask & (~enclosed) & (~enclosed_ring)

    outer1 = mask & (~ndimage.binary_erosion(mask, iterations=1))
    kill = outer1 & (magenta_excess > 35) & ((r + b) > 150)
    mask = mask & (~kill)

    border2 = mask & (~ndimage.binary_erosion(mask, iterations=2))
    tint = border2 & (magenta_excess > 10)
    out[tint, 0] = np.clip(out[tint, 0].astype(np.int16) * 0.35 + 10, 14, 42).astype(np.uint8)
    out[tint, 1] = np.clip(out[tint, 1].astype(np.int16) * 0.65 + 10, 14, 40).astype(np.uint8)
    out[tint, 2] = np.clip(out[tint, 2].astype(np.int16) * 0.45 + 16, 22, 54).astype(np.uint8)

    out[~mask] = 0
    out[mask, 3] = 255
    return out


def inpaint_region(arr: np.ndarray, replace_mask: np.ndarray, valid_mask: np.ndarray) -> np.ndarray:
    """Iteratively interpolate replace_mask pixels from valid_mask neighbors."""
    out = arr.copy()
    if not np.any(replace_mask):
        return out
    known = valid_mask & (~replace_mask) & (out[:, :, 3] > 0)
    todo = replace_mask.copy()
    work = out[:, :, :3].astype(np.float32)
    kernel = np.array([[1, 2, 1], [2, 0, 2], [1, 2, 1]], dtype=np.float32)
    for _ in range(60):
        if not np.any(todo):
            break
        wsum = ndimage.convolve(known.astype(np.float32), kernel, mode="constant", cval=0.0)
        fillable = todo & (wsum > 0)
        if not np.any(fillable):
            break
        for c in range(3):
            csum = ndimage.convolve(work[:, :, c] * known.astype(np.float32), kernel, mode="constant", cval=0.0)
            work[fillable, c] = csum[fillable] / wsum[fillable]
        known[fillable] = True
        todo[fillable] = False
    out[replace_mask, :3] = np.clip(np.round(work[replace_mask]), 0, 255).astype(np.uint8)
    return out


def clean_suit_18(arr: np.ndarray) -> np.ndarray:
    """Surgically remove crosses on both white shoulder fields of suit 18 while keeping curved dark rims intact."""
    out = arr.copy()
    r, g, b = out[:, :, 0].astype(int), out[:, :, 1].astype(int), out[:, :, 2].astype(int)
    lum = (r + g + b) / 3.0
    yy, xx = np.mgrid[0:out.shape[0], 0:out.shape[1]]

    # Left pauldron: white interior field bounded accurately by the curved dark rim
    # Rim points along left edge: (132, 108), (118, 118), (109, 132), (104, 148)
    left_curve_x = np.where(
        yy < 120,
        118.0 + (120.0 - yy) * 1.15,
        np.where(yy < 134, 109.0 + (134.0 - yy) * 0.65, 105.0 + (148.0 - yy) * 0.28),
    )
    in_left = (xx >= left_curve_x) & (xx <= 146) & (yy >= 109) & (yy <= 150) & (out[:, :, 3] > 0)
    white_left = in_left & (lum > 165)
    cross_left = in_left & (xx <= 141) & (yy <= 149) & (lum < 165)
    cross_left = ndimage.binary_dilation(cross_left, iterations=2) & in_left & (xx <= 143) & (yy <= 150) & (lum < 200)
    out = inpaint_region(out, cross_left, white_left)

    # Right pauldron white panel
    right_curve_x = 266.0 + np.maximum(0.0, (yy - 112.0)) * 0.42
    in_right = (xx >= 254) & (xx <= right_curve_x) & (yy >= 112) & (yy <= 150) & (out[:, :, 3] > 0)
    white_right = in_right & (lum > 165)
    cross_right = in_right & (xx >= 262) & (yy >= 118) & (yy <= 146) & (lum < 165)
    cross_right = ndimage.binary_dilation(cross_right, iterations=2) & in_right & (xx >= 260) & (yy >= 116) & (yy <= 147) & (lum < 200)
    out = inpaint_region(out, cross_right, white_right)
    return out


def clean_suit_22(arr: np.ndarray) -> np.ndarray:
    """Replace winged eagle emblem on suit 22 chest with clean crimson cuirass & original amber diamond clasp."""
    out = arr.copy()
    r, g, b = out[:, :, 0].astype(int), out[:, :, 1].astype(int), out[:, :, 2].astype(int)
    yy, xx = np.mgrid[0:out.shape[0], 0:out.shape[1]]
    chest_box = (xx >= 174) & (xx <= 242) & (yy >= 124) & (yy <= 168)
    is_crimson = chest_box & (r > 82) & ((r - g) > 52) & (g < 74) & (out[:, :, 3] > 0)
    is_gold = (xx >= 176) & (xx <= 240) & (yy >= 131) & (yy <= 163) & (
        ((g > 60) & (r > 92)) | ((r > 76) & (g > 46) & ((r - g) < 58))
    )
    eagle_mask = ndimage.binary_dilation(is_gold, iterations=3) & (xx >= 176) & (xx <= 240) & (yy >= 131) & (yy <= 163)
    out = inpaint_region(out, eagle_mask, is_crimson)

    # Original geometric amber-gold diamond reliquary clasp
    cx, cy = 216, 147
    dist = np.abs(xx - cx) + np.abs(yy - cy)
    out[(dist == 7) | (dist == 8), :3] = [44, 16, 22]
    out[(dist >= 4) & (dist <= 6), :3] = [196, 152, 74]
    out[dist <= 3, :3] = [255, 198, 88]
    out[(xx == cx - 1) & (yy == cy - 1), :3] = [255, 240, 178]
    return out


def nearest_palette_color(rgb: np.ndarray, pal: np.ndarray) -> np.ndarray:
    diff = pal.astype(np.float32) - rgb.astype(np.float32)
    w = np.array([2.2, 4.0, 1.8], dtype=np.float32)
    d2 = np.sum(w * diff * diff, axis=1)
    return pal[int(np.argmin(d2))]


def apply_suit_refinements(sid: int, logical: np.ndarray, pal: np.ndarray) -> np.ndarray:
    """Micro pixel-art craft polish on the 24x28 logical grid to guarantee crisp 1x readability."""
    out = logical.copy()
    outline = np.array([*pal[0], 255], dtype=np.uint8)
    LH, LW, _ = out.shape

    if sid == 18:
        # Clean horizontal warm gold visor slit & dark jaw/collar break on flat-topped bucket greathelm
        # Find visor gold pixels in helmet rows 4..8
        out[6, 11, :3] = pal[10]   # gold vertical cross-bar
        out[6, 12, :3] = pal[11]   # bright gold eye slit
        out[6, 13, :3] = pal[11]   # bright gold eye slit right
        out[7, 12, :3] = pal[10]   # vertical gold bar down faceplate
        out[8, 12, :3] = pal[10]
        # Clean dark collar separation between helm and white tabard
        out[9, 10:15, :3] = pal[0]
        # Crisp white shoulder pad field on near shoulder
        out[10, 7:9, :3] = pal[8]
        out[11, 7:9, :3] = pal[7]
        out[12, 7:9, :3] = pal[6]
        # Crisp belt separation at logical row 16
        out[16, 10:15, :3] = pal[12]

    elif sid == 19:
        # Razor-thin icy cyan eye slit under silver brow + tiny cyan chest crystal
        out[6, 11:14, :3] = pal[4]   # silver helmet brow ridge
        out[7, 11:14, :3] = pal[10]  # glowing razor-thin cyan eye slit
        out[7, 12, :3] = pal[11]     # bright cyan center
        out[8, 11:14, :3] = pal[3]   # faceted steel faceplate
        out[9, 10:14, :3] = pal[0]   # dark chin/collar separation under cowl
        out[12, 12, :3] = pal[10]    # tiny icy cyan chest gem
        out[12, 13, :3] = pal[3]     # clean silver chest next to gem
        out[13, 12, :3] = pal[3]     # keep chest crystal compact (1 logical px)
        out[16, 10:15, :3] = pal[7]  # antique gold belt trim
        out[16, 12, :3] = pal[8]

    elif sid == 20:
        # Razor-thin crimson red optic visor under matte gunmetal brow + tiny red chest beacon
        out[6, 11:14, :3] = pal[2]   # gunmetal helmet brow
        out[7, 12:14, :3] = pal[10]  # razor-thin glowing crimson visor slit
        out[7, 13, :3] = pal[11]     # bright optic glint
        out[8, 11:14, :3] = pal[1]   # dark respirator chin
        out[9, 10:14, :3] = pal[0]   # dark neck line
        out[12, 14, :3] = pal[10]    # tiny red chest indicator
        for y in (22, 23, 24):
            if out[y, 9, 3] > 0 and out[y, 10, 3] == 0:
                out[y, 10, :3] = pal[1]
                out[y, 10, 3] = 255
            if out[y, 14, 3] > 0 and out[y, 15, 3] == 0:
                out[y, 15, :3] = pal[0]
                out[y, 15, 3] = 255
                out[y, 14, :3] = pal[2]
        out[25, 9, :3] = pal[5]      # silver ankle cuff
        out[25, 14, :3] = pal[5]

    elif sid == 21:
        # Razor-thin glowing amethyst-violet eye slit under dark brow + twin ivory side tusks + violet chest core
        out[6, 11:15, :3] = pal[2]   # heavy obsidian brow ridge
        out[7, 12:14, :3] = pal[10]  # fierce razor-thin violet eye slit
        out[8, 11, :3] = pal[8]      # left ivory cheek tusk
        out[8, 12:14, :3] = pal[1]   # dark jaw center
        out[8, 14, :3] = pal[8]      # right ivory cheek tusk
        out[9, 11:14, :3] = pal[0]   # dark chin/collar break
        out[12, 13, :3] = pal[10]    # glowing violet chest core
        out[12, 12, :3] = pal[6]     # gold chest rib left
        out[12, 14, :3] = pal[6]     # gold chest rib right
        out[16, 10:15, :3] = pal[5]  # burnished gold belt

    elif sid == 22:
        # Deep crimson helmet with crisp warm amber eye slit + warm parchment pauldrons + amber chest diamond
        out[6, 11:14, :3] = pal[3]   # crimson helmet brow
        out[7, 11, :3] = pal[11]     # amber left eye
        out[7, 12, :3] = pal[1]      # crimson nose bridge
        out[7, 13, :3] = pal[11]     # amber right eye
        out[8, 11:14, :3] = pal[2]   # crimson respirator
        out[9, 10:14, :3] = pal[0]   # crisp dark neck/collar separation
        out[12, 12, :3] = pal[11]    # small original amber diamond chest clasp
        out[16, 10:15, :3] = pal[5]  # dark bronze belt
        out[16, 12, :3] = pal[3]     # crimson belt buckle

    elif sid == 23:
        # Swept dorsal shark fin + razor-thin seafoam-teal eyes + pale bone mouthplate + flat boots
        out[6, 11:14, :3] = pal[3]   # slate helmet brow
        out[7, 11, :3] = pal[10]     # seafoam-teal eye left
        out[7, 12, :3] = pal[10]     # seafoam-teal eye right
        out[8, 11:13, :3] = pal[6]   # pale bone jagged mouthplate
        out[9, 10:14, :3] = pal[0]   # dark collar separation
        if out[25, 13:17, 3].any() and not out[26, 13:17, 3].any():
            for gx in (13, 14, 15, 16):
                if out[25, gx, 3] > 0:
                    out[26, gx] = outline
            out[25, 14:16, :3] = pal[2]
        out[16, 10:14, :3] = pal[7]  # dark leather pouch belt

    elif sid == 24:
        # Slim human trooper: crisp olive flared brim + glowing red-orange goggles + dark rebreather + khaki trousers
        out[6, 10:15, :3] = pal[3]   # clean flared olive helmet brim
        out[6, 14, :3] = pal[2]      # brim front lip (keeps goggles strictly under brim)
        out[7, 11:14, :3] = pal[12]  # glowing red-orange tactical goggles
        out[7, 12, :3] = pal[13]     # goggle glint
        out[8, 11:14, :3] = pal[10]  # dark grey respirator mask
        out[9, 10:14, :3] = pal[0]   # dark neck/collar line
        out[16, 10:15, :3] = pal[8]  # leather ammo belt
        out[16, 12, :3] = pal[9]     # belt pouch highlight

    elif sid == 25:
        # Regal gold conical helmet + rich visible sweeping crimson plume + razor-thin cyan eye slit & chest gem
        out[2, 10:13, :3] = pal[7]   # crimson plume crest
        out[2, 11, :3] = pal[8]      # crimson plume highlight
        out[3, 9:11, :3] = pal[6]    # plume tail shadow
        out[3, 11, :3] = pal[7]      # plume base
        out[5, 12, :3] = pal[4]      # gold helmet cone point
        out[6, 11:14, :3] = pal[4]   # gold helmet brow
        out[7, 11, :3] = pal[10]     # cyan eye left
        out[7, 12, :3] = pal[11]     # cyan eye bright
        out[7, 13, :3] = pal[10]     # cyan eye right
        out[8, 11:14, :3] = pal[3]   # golden sculpted chin/faceplate
        out[9, 10:14, :3] = pal[0]   # crisp dark neck/collar separation
        out[12, 12, :3] = pal[10]    # cyan chest gem
        out[12, 13, :3] = pal[3]     # gold armor beside chest gem
        out[16, 10:15, :3] = pal[1]  # gold waist band shadow
        out[16, 12, :3] = pal[10]    # tiny cyan belt jewel
        if out[22, 7, 3] > 0:
            out[22, 7] = [0, 0, 0, 0]
        if out[23, 7, 3] > 0:
            out[23, 7] = [0, 0, 0, 0]

    return out


def build_final_sprite(clean_im: Image.Image, suit: dict) -> tuple[Image.Image, dict]:
    """Convert high-res clean transparent sprite to crisp 48x56 (24x28 logical, 2x2 pitch) Terraria pixel art."""
    arr = np.array(clean_im)
    a = arr[:, :, 3]
    ys, xs = np.where(a > 0)
    x0, y0, x1, y1 = int(xs.min()), int(ys.min()), int(xs.max()) + 1, int(ys.max()) + 1
    src_w, src_h = x1 - x0, y1 - y0

    LW, LH = 24, 28
    FOOT_BOTTOM_LOGICAL = 26  # physical rows 52..53 -> bottom edge 54, bottom_y = 53

    target_h = suit["scale_h"]
    scale = target_h / float(src_h)
    max_w = 20.0 if suit["bulk"] == "heavy" else (16.5 if suit["bulk"] == "standard" else 13.0)
    if src_w * scale > max_w:
        scale = max_w / float(src_w)

    dst_w = src_w * scale
    dst_h = src_h * scale
    ox = (LW - dst_w) * 0.5
    oy = (FOOT_BOTTOM_LOGICAL + 1.0) - dst_h

    pal = np.array(suit["palette"], dtype=np.uint8)
    outline_col = pal[0]
    visor_indices = set(suit["visor_indices"])
    armor_pal_indices = [i for i in range(1, len(pal)) if i not in visor_indices]
    armor_pal = pal[armor_pal_indices]
    visor_col = pal[suit["visor_idx"]]
    visor_fn = suit["visor_fn"]

    occ = np.zeros((LH, LW), dtype=np.float32)
    cell_rgb = np.zeros((LH, LW, 3), dtype=np.uint8)
    visor_score = np.zeros((LH, LW), dtype=np.float32)
    dark_frac = np.zeros((LH, LW), dtype=np.float32)

    for gy in range(LH):
        sy0 = y0 + (gy - oy) / scale
        sy1 = y0 + (gy + 1.0 - oy) / scale
        iy0 = max(0, int(np.floor(sy0)))
        iy1 = min(arr.shape[0], int(np.ceil(sy1)))
        if iy1 <= iy0:
            continue
        for gx in range(LW):
            sx0 = x0 + (gx - ox) / scale
            sx1 = x0 + (gx + 1.0 - ox) / scale
            ix0 = max(0, int(np.floor(sx0)))
            ix1 = min(arr.shape[1], int(np.ceil(sx1)))
            if ix1 <= ix0:
                continue
            patch = arr[iy0:iy1, ix0:ix1]
            pmask = patch[:, :, 3] > 0
            frac = float(pmask.mean())
            occ[gy, gx] = frac
            if frac < 0.05:
                continue
            pts = patch[pmask][:, :3].astype(np.float32)
            v_hits = visor_fn(pts)
            if np.any(v_hits):
                visor_score[gy, gx] = float(v_hits.sum()) / float(len(pts))

            lum = pts.mean(axis=1)
            is_dark = lum < 44.0
            dark_frac[gy, gx] = float(is_dark.mean())

            if np.sum(~is_dark) >= max(3, int(0.36 * len(pts))):
                rep = np.median(pts[~is_dark], axis=0)
            else:
                rep = np.median(pts, axis=0)
            cell_rgb[gy, gx] = np.clip(np.round(rep), 0, 255).astype(np.uint8)

    mask = occ >= suit["occ_thresh"]
    thin_cand = (occ >= 0.24) & (np.arange(LH)[:, None] < 10)
    for _ in range(3):
        adj = ndimage.binary_dilation(mask, structure=np.ones((3, 3)))
        added = thin_cand & adj & (~mask)
        if not np.any(added):
            break
        mask = mask | added

    lbl, nlbl = ndimage.label(mask, structure=np.ones((3, 3)))
    if nlbl > 1:
        sizes = ndimage.sum(mask, lbl, range(1, nlbl + 1))
        mask = lbl == (int(np.argmax(sizes)) + 1)

    # Align bottom foot row to FOOT_BOTTOM_LOGICAL (row 26)
    my, _ = np.where(mask)
    cur_bottom = int(my.max())
    if cur_bottom != FOOT_BOTTOM_LOGICAL:
        shift = FOOT_BOTTOM_LOGICAL - cur_bottom
        mask = np.roll(mask, shift, axis=0)
        cell_rgb = np.roll(cell_rgb, shift, axis=0)
        visor_score = np.roll(visor_score, shift, axis=0)
        dark_frac = np.roll(dark_frac, shift, axis=0)
        if shift > 0:
            mask[:shift, :] = False
        else:
            mask[LH + shift:, :] = False

    eroded4 = ndimage.binary_erosion(mask, structure=np.array([[0, 1, 0], [1, 1, 1], [0, 1, 0]]))
    outer_ring = mask & (~eroded4)

    logical = np.zeros((LH, LW, 4), dtype=np.uint8)
    for gy in range(LH):
        for gx in range(LW):
            if not mask[gy, gx]:
                continue
            if outer_ring[gy, gx]:
                logical[gy, gx, :3] = outline_col
                logical[gy, gx, 3] = 255
            else:
                if 5 <= gy <= 9 and visor_score[gy, gx] >= 0.12:
                    col = visor_col
                elif 11 <= gy <= 14 and visor_score[gy, gx] >= 0.22:
                    col = visor_col
                elif dark_frac[gy, gx] >= 0.72:
                    col = outline_col
                else:
                    col = nearest_palette_color(cell_rgb[gy, gx], armor_pal)
                logical[gy, gx, :3] = col
                logical[gy, gx, 3] = 255

    # Apply targeted micro pixel-art refinements per suit
    logical = apply_suit_refinements(suit["id"], logical, pal)

    # Upscale 2x nearest-neighbor -> 48x56 physical
    final_im = Image.fromarray(logical, "RGBA").resize((48, 56), Image.NEAREST)

    final_mask = logical[:, :, 3] > 0
    my, mx = np.where(final_mask)
    top_l, bot_l = int(my.min()), int(my.max())
    left_l, right_l = int(mx.min()), int(mx.max())
    h_l = bot_l - top_l + 1
    w_l = right_l - left_l + 1
    meta = {
        "logical_bbox": [left_l, top_l, right_l + 1, bot_l + 1],
        "physical_bbox": [left_l * 2, top_l * 2, (right_l + 1) * 2, (bot_l + 1) * 2],
        "physical_width": w_l * 2,
        "physical_height": h_l * 2,
        "bottom_y": bot_l * 2 + 1,
        "landmarks_physical": {
            "neck_y": 18,
            "waist_y": 32,
            "ankle_y": 48,
            "foot_bottom_y": 54,
        },
        "landmarks_logical": {
            "neck_y": 9,
            "waist_y": 16,
            "ankle_y": 24,
            "foot_bottom_row": 26,
        },
    }
    return final_im, meta


def render_qc_sheets(finals: list[Image.Image]) -> None:
    pad = 8
    w1 = 4 * (48 + pad) + pad
    h1 = 2 * (56 + pad) + pad
    s1 = Image.new("RGBA", (w1, h1), (32, 36, 48, 255))
    d1 = ImageDraw.Draw(s1)
    for i, im in enumerate(finals):
        r, c = divmod(i, 4)
        x = pad + c * (48 + pad)
        y = pad + r * (56 + pad)
        d1.line([(x, y + 54), (x + 47, y + 54)], fill=(70, 82, 108, 255))
        s1.alpha_composite(im, (x, y))
    s1.save(QC_DIR / "final-1x.png")

    scale = 4
    cw, ch = 48 * scale, 56 * scale
    gp = 16
    s4 = Image.new("RGBA", (4 * (cw + gp) + gp, 2 * (ch + gp + 18) + gp), (28, 30, 42, 255))
    d4 = ImageDraw.Draw(s4)
    for i, im in enumerate(finals):
        r, c = divmod(i, 4)
        x = gp + c * (cw + gp)
        y = gp + r * (ch + gp + 18) + 18
        d4.rectangle([x, y, x + cw - 1, y + ch - 1], fill=(42, 46, 62, 255), outline=(64, 70, 92, 255))
        d4.line([(x, y + 54 * scale), (x + cw - 1, y + 54 * scale)], fill=(96, 180, 120, 180))
        d4.line([(x, y + 32 * scale), (x + cw - 1, y + 32 * scale)], fill=(200, 160, 70, 120))
        d4.line([(x, y + 18 * scale), (x + cw - 1, y + 18 * scale)], fill=(120, 170, 230, 100))
        s4.alpha_composite(im.resize((cw, ch), Image.NEAREST), (x, y))
        d4.text((x + 2, y - 15), f"{SUITS[i]['id']} {SUITS[i]['key']} ({SUITS[i]['bulk']})", fill=(224, 230, 244, 255))
    s4.save(QC_DIR / "final-4x.png")

    sil = Image.new("RGBA", (4 * (cw + gp) + gp, 2 * (ch + gp + 18) + gp), (235, 238, 244, 255))
    ds = ImageDraw.Draw(sil)
    for i, im in enumerate(finals):
        r, c = divmod(i, 4)
        x = gp + c * (cw + gp)
        y = gp + r * (ch + gp + 18) + 18
        arr = np.array(im)
        m = arr[:, :, 3] > 0
        sarr = np.zeros_like(arr)
        sarr[m] = [24, 28, 42, 255]
        sim = Image.fromarray(sarr, "RGBA").resize((cw, ch), Image.NEAREST)
        ds.line([(x, y + 54 * scale), (x + cw - 1, y + 54 * scale)], fill=(180, 60, 60, 255))
        sil.alpha_composite(sim, (x, y))
        ds.text((x + 2, y - 15), f"{SUITS[i]['id']} {SUITS[i]['key']}", fill=(30, 34, 48, 255))
    sil.save(QC_DIR / "silhouette-4x.png")


def main() -> None:
    CLEAN_DIR.mkdir(parents=True, exist_ok=True)
    FINAL_DIR.mkdir(parents=True, exist_ok=True)
    QC_DIR.mkdir(parents=True, exist_ok=True)

    clean_ims = []
    final_ims = []
    manifest_suits = []

    for idx, s in enumerate(SUITS):
        src = Image.open(PROC_DIR / s["proc"]).convert("RGBA")
        arr = np.array(src)
        arr = despill_magenta_border(arr, remove_interior_magenta=(s["id"] != 21))
        if s["id"] == 18:
            arr = clean_suit_18(arr)
        elif s["id"] == 22:
            arr = clean_suit_22(arr)
        cim = Image.fromarray(arr, "RGBA")
        clean_path = CLEAN_DIR / f"{s['id']:02d}.png"
        cim.save(clean_path)
        clean_ims.append(cim)

        fim, meta = build_final_sprite(cim, s)
        final_path = FINAL_DIR / f"{s['id']:02d}.png"
        fim.save(final_path)
        final_ims.append(fim)

        # Strict inspect_sprite.py verification
        res = subprocess.run(
            ["python3", str(INSPECT_SCRIPT), str(final_path), "--pitch", "2", "--strict"],
            capture_output=True, text=True, check=True,
        )
        inspect_data = json.loads(res.stdout)
        fr = inspect_data["frames"][0]
        row, col = divmod(idx, 4)

        manifest_suits.append({
            "suit_id": s["id"],
            "suit_code": f"{s['id']:02d}",
            "key": s["key"],
            "label_zh": s["cn"],
            "atlas_suit_key": f"Regalia{s['id']:02d}",
            "atlas_part_indices": [s["id"] * 3 + 0, s["id"] * 3 + 1, s["id"] * 3 + 2],
            "atlas_part_labels": s["part_names"],
            "bulk_class": s["bulk"],
            "raw_grid_cell": {"row": row + 1, "col": col + 1},
            "processed_frame": f"processed/{s['proc']}",
            "clean_png": f"clean/{s['id']:02d}.png",
            "final_png": f"final/{s['id']:02d}.png",
            "palette_hex": [f"#{r:02X}{g:02X}{b:02X}" for (r, g, b) in s["palette"]],
            "metrics": {
                "canvas": [48, 56],
                "pitch": 2,
                "physical_bbox": fr["bbox"],
                "physical_width": meta["physical_width"],
                "physical_height": meta["physical_height"],
                "bottom_y": fr["bottom_y"],
                "colors": fr["colors"],
                "partial_alpha": fr["partial_alpha"],
                "mixed_blocks": fr["mixed_blocks"],
                "solid_blocks": fr["solid_blocks"],
                "uniform_solid_blocks": fr["uniform_solid_blocks"],
                "edges": fr["edges"],
                "strict_pass": (len(inspect_data["off_grid"]) == 0),
            },
            "landmarks_physical": meta["landmarks_physical"],
            "landmarks_logical": meta["landmarks_logical"],
        })
        print(
            f"Suit {s['id']:02d} ({s['key']:13s}): {meta['physical_width']:2d}x{meta['physical_height']:2d} "
            f"bottom_y={fr['bottom_y']} colors={fr['colors']:2d} mixed={fr['mixed_blocks']} partial={fr['partial_alpha']} edges={fr['edges']}"
        )

    sheet = Image.new("RGBA", (4 * 384, 2 * 384), (26, 28, 38, 255))
    draw = ImageDraw.Draw(sheet)
    for i, im in enumerate(clean_ims):
        r, c = divmod(i, 4)
        sheet.alpha_composite(im, (c * 384, r * 384))
        draw.text((c * 384 + 12, r * 384 + 10), f"{SUITS[i]['id']} {SUITS[i]['key']}", fill=(220, 225, 240, 255))
    sheet.save(QC_DIR / "clean-4x2.png")

    render_qc_sheets(final_ims)

    manifest = {
        "batch": "armor03",
        "suit_range": [18, 25],
        "grid_layout": {"cols": 4, "rows": 2},
        "pose": "eye-level side-right standing empty-handed idle, feet aligned flat to y=54 (bottom_y=53)",
        "generation": {
            "method": "built-in image-generator (Nano Banana)",
            "raw_origin": "raw/raw-sheet-origin.jpg",
            "raw_png": "raw/raw-sheet.png",
            "layout_guide": "guides/4x2-layout-guide.png",
            "prompt_sheet": "prompts/sheet-18-25.txt",
            "prompt_per_suit": "prompts/per-suit-prompts.md",
            "style_reference": "art_studies/armor/D/pixels/power-idle.png",
            "color_reference": "production/TerraFalls-Armada/check/suits.png",
            "specs_reference": "Warhammer40kMod/Common/Ascension/Regalia/RegaliaSpecs.cs",
        },
        "generate2dsprite_process": {
            "script": "/Users/linghe/.codex/skills/generate2dsprite/scripts/generate2dsprite.py",
            "params": {
                "target": "asset",
                "mode": "single",
                "rows": 2,
                "cols": 4,
                "cell_size": 384,
                "label_prefix": "suit",
                "fit_scale": 0.9,
                "align": "bottom",
                "shared_scale": True,
                "component_mode": "largest",
                "threshold": 95,
                "edge_threshold": 150,
                "trim_border": 0,
                "edge_clean_depth": 3,
                "component_padding": 0,
                "min_component_area": 1,
                "edge_touch_margin": 0,
                "reject_edge_touch": True,
            },
            "meta_file": "processed/pipeline-meta.json",
            "transparent_sheet": "processed/sheet-transparent.png",
        },
        "refinement_script": "refine.py",
        "qc_sheets": {
            "clean_4x2": "qc/clean-4x2.png",
            "final_1x": "qc/final-1x.png",
            "final_4x": "qc/final-4x.png",
            "silhouette_4x": "qc/silhouette-4x.png",
        },
        "suits": manifest_suits,
    }
    (ROOT / "manifest.json").write_text(json.dumps(manifest, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")
    print("Wrote manifest.json and passed --strict inspection on all 8 suits!")


if __name__ == "__main__":
    main()
