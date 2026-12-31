#!/usr/bin/env python3
"""Calibrate Broodheart Matriarch generated 2x2 sprite sheets (Sheet 1 + Sheet 2) into clean/ and strict 2x2 final/ PNGs.

Reads cleaned raw sheets produced by generate2dsprite.py process:
  - Sheet 1 (1024x1024 -> 512x512 quadrants, native 4x4 pitch): recovers clean 128x128 native pixel grid
    -> clean/00.png..03.png (512x512) & final/00.png..03.png (208x192, strict 2x2)
  - Sheet 2 (1254x1254 -> 627x627 quadrants, parent-thread built-in image_gen): strips magenta fringe on native
    627x627 quadrants and normalizes torso scale to exact parity with Sheet 1
    -> clean/04.png..07.png (627x627) & final/04.png..07.png (208x192, strict 2x2)

All 8 frames share the cohesive 22-color Broodheart master palette (within the 18-27 color spec),
binary alpha (0/255), crisp unbroken dark ink outline, and thorax-abdomen anchor at (104, 96).
"""

from __future__ import annotations

import json
import math
import subprocess
import sys
from collections import deque
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw

ROOT = Path("/Users/linghe/project/terraria/art_studies/rearm/boss-brood")
CAMPAIGN_REF = Path("/Users/linghe/project/terraria/art_studies/rearm/boss-ref/campaign.png")
INSPECT_SCRIPT = Path("/Users/linghe/.codex/skills/terraria-sprite-workflow/scripts/inspect_sprite.py")

# Target physical canvas: 208x192 -> logical 104x96, pitch 2x2
LOGICAL_W = 104
LOGICAL_H = 96
PITCH = 2
PHYS_W = LOGICAL_W * PITCH  # 208
PHYS_H = LOGICAL_H * PITCH  # 192
ANCHOR_LOGICAL = (52, 48)   # Physical (104, 96)

# Scale constants:
# Sheet 1 native 128x128 -> logical 104x96 at 0.745 (= 0.18625 from 512px)
SHEET1_SCALE_FROM_128 = 0.745
# Sheet 2 native 627x627 has linear anatomical scale ~1.152x of Sheet 1 (512px):
# 0.18625 / 1.152 = 0.1617 from 627px -> exact torso/carapace volume parity across 00..07
SHEET2_SCALE_FROM_NATIVE = 0.1617

# Cohesive 22-color Broodheart Master Palette (strictly within 18-27 colors)
PALETTE_SPEC: list[tuple[str, tuple[int, int, int]]] = [
    # 0: Crisp dark purple-black ink outline (matches campaign.png deep ink contrast)
    ("ink", (16, 10, 26)),
    # 1-5: Heavy obsidian-purple & indigo-violet dorsal chitin carapace
    ("chitin_abyss", (40, 22, 62)),
    ("chitin_dark", (63, 36, 94)),
    ("chitin_mid", (92, 57, 130)),
    ("chitin_light", (128, 88, 168)),
    ("chitin_rim", (170, 130, 206)),
    # 6-10: Ivory-white bone scythe talons, ribcage, skull & claws
    ("bone_abyss", (74, 52, 48)),
    ("bone_shadow", (116, 88, 72)),
    ("bone_mid", (166, 136, 102)),
    ("bone_ivory", (214, 188, 144)),
    ("bone_bright", (245, 232, 194)),
    # 11-13: Organic dark maroon-plum under-flesh, neck & trailing abdominal tendrils
    ("flesh_dark", (76, 20, 48)),
    ("flesh_mid", (116, 30, 68)),
    ("flesh_light", (156, 48, 88)),
    # 14-18: Prominent crimson-red to rose-pink pulsing Broodheart core
    ("heart_dark", (142, 22, 52)),
    ("heart_crimson", (188, 34, 68)),
    ("heart_rose", (226, 66, 96)),
    ("heart_pink", (246, 114, 136)),
    ("heart_highlight", (255, 174, 184)),
    # 19-21: Small piercing bright eyes & spit glint (venomous lime-gold)
    ("eye_dark", (86, 136, 30)),
    ("eye_mid", (154, 218, 52)),
    ("eye_bright", (228, 255, 128)),
]

PALETTE_RGB = np.array([rgb for _, rgb in PALETTE_SPEC], dtype=np.float32)
INK_IDX = 0

POSE_META = [
    {
        "id": "00", "sheet": 1, "cell": (0, 0),
        "name_zh": "平稳悬浮", "name_en": "Calm Hover Idle",
        "state": "StepIdle (frame A)",
        "source_origin": "design_subagent_builtin_gemini_nano_banana_3",
        "raw_sheet": "raw/sheet1.png",
        "prompt_file": "prompts/sheet1.txt",
        "processed_dir": "processed/sheet1",
    },
    {
        "id": "01", "sheet": 1, "cell": (0, 1),
        "name_zh": "呼吸鼓腹", "name_en": "Breathing Sac Swell",
        "state": "StepIdle (frame B) / Breath",
        "source_origin": "design_subagent_builtin_gemini_nano_banana_3",
        "raw_sheet": "raw/sheet1.png",
        "prompt_file": "prompts/sheet1.txt",
        "processed_dir": "processed/sheet1",
    },
    {
        "id": "02", "sheet": 1, "cell": (1, 0),
        "name_zh": "收爪蓄力", "name_en": "Coiling Claw Wind-up",
        "state": "StepTelegraph (wind-up)",
        "source_origin": "design_subagent_builtin_gemini_nano_banana_3",
        "raw_sheet": "raw/sheet1.png",
        "prompt_file": "prompts/sheet1.txt",
        "processed_dir": "processed/sheet1",
    },
    {
        "id": "03", "sheet": 1, "cell": (1, 1),
        "name_zh": "突袭张爪", "name_en": "Lunge Strike Slash",
        "state": "StepStrike (lunge / lash)",
        "source_origin": "design_subagent_builtin_gemini_nano_banana_3",
        "raw_sheet": "raw/sheet1.png",
        "prompt_file": "prompts/sheet1.txt",
        "processed_dir": "processed/sheet1",
    },
    {
        "id": "04", "sheet": 2, "cell": (0, 0),
        "name_zh": "喷吐", "name_en": "Spore Spit Barrage",
        "state": "StepStrike (spore volley)",
        "source_origin": "parent_thread_builtin_image_gen_from_sheet2_prompt_and_sheet1_ref",
        "raw_sheet": "raw/sheet2.png",
        "prompt_file": "prompts/sheet2.txt",
        "processed_dir": "processed/sheet2",
    },
    {
        "id": "05", "sheet": 2, "cell": (0, 1),
        "name_zh": "露出巢心", "name_en": "Exposed Broodheart",
        "state": "StepSiphon / StepExposed",
        "source_origin": "parent_thread_builtin_image_gen_from_sheet2_prompt_and_sheet1_ref",
        "raw_sheet": "raw/sheet2.png",
        "prompt_file": "prompts/sheet2.txt",
        "processed_dir": "processed/sheet2",
    },
    {
        "id": "06", "sheet": 2, "cell": (1, 0),
        "name_zh": "侧身痛击", "name_en": "Sideways Hit Recoil",
        "state": "StepTransition / Stagger",
        "source_origin": "parent_thread_builtin_image_gen_from_sheet2_prompt_and_sheet1_ref",
        "raw_sheet": "raw/sheet2.png",
        "prompt_file": "prompts/sheet2.txt",
        "processed_dir": "processed/sheet2",
    },
    {
        "id": "07", "sheet": 2, "cell": (1, 1),
        "name_zh": "崩溃收拢", "name_en": "Collapse Curl",
        "state": "StepDying (defeat collapse)",
        "source_origin": "parent_thread_builtin_image_gen_from_sheet2_prompt_and_sheet1_ref",
        "raw_sheet": "raw/sheet2.png",
        "prompt_file": "prompts/sheet2.txt",
        "processed_dir": "processed/sheet2",
    },
]

# Fine per-frame anatomical anchor nudges (in source pixels) for Sheet 2's large rotational poses
# so the thorax-abdomen junction stays visually locked at (104, 96) across all 8 frames
SHEET2_ANCHOR_OFFSETS = {
    "04": (24.0, 62.0),
    "05": (18.0, 22.0),
    "06": (56.0, 18.0),
    "07": (14.0, 42.0),
}


def rgb_to_weighted_lab_approx(rgb: np.ndarray) -> np.ndarray:
    """Perceptual CIE Lab with chroma weight to cleanly separate crimson, plum, purple, and ivory."""
    s = np.clip(rgb / 255.0, 0.0, 1.0)
    lin = np.where(s <= 0.04045, s / 12.92, ((s + 0.055) / 1.055) ** 2.4)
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
    b_ch = 200.0 * (fy - fz)
    return np.stack([L * 1.10, a * 1.15, b_ch * 1.15], axis=-1)


PALETTE_LAB = rgb_to_weighted_lab_approx(PALETTE_RGB)


def largest_component_mask(mask: np.ndarray) -> np.ndarray:
    """Return boolean mask containing only the largest 8-connected component."""
    h, w = mask.shape
    visited = np.zeros((h, w), dtype=bool)
    best_pixels: list[tuple[int, int]] = []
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
            if len(comp) > len(best_pixels):
                best_pixels = comp
    out = np.zeros((h, w), dtype=bool)
    for x, y in best_pixels:
        out[y, x] = True
    return out


def strip_outer_magenta_fringe(rgb: np.ndarray, mask: np.ndarray, passes: int = 3) -> np.ndarray:
    """Peel pure-magenta anti-alias halo pixels strictly from the outer boundary."""
    mask = mask.copy()
    r = rgb[..., 0].astype(np.float32)
    g = rgb[..., 1].astype(np.float32)
    b = rgb[..., 2].astype(np.float32)
    dist_mag = np.sqrt((r - 255.0) ** 2 + g ** 2 + (b - 255.0) ** 2)
    is_mag = (dist_mag < 138.0) | ((r > 175) & (b > 170) & (g < 60))
    for _ in range(passes):
        padded = np.pad(mask, 1, mode="constant", constant_values=False)
        is_border = mask & ~(padded[:-2, 1:-1] & padded[2:, 1:-1] & padded[1:-1, :-2] & padded[1:-1, 2:])
        fringe = is_border & is_mag
        if not np.any(fringe):
            break
        mask[fringe] = False
    return mask


def extract_native_128(quadrant_rgba: np.ndarray) -> np.ndarray:
    """Recover clean 128x128 native pixel grid from Sheet 1's 512x512 quadrant (exact 4x4 pitch)."""
    h, w = quadrant_rgba.shape[:2]
    assert h == 512 and w == 512, f"Expected 512x512 quadrant, got {w}x{h}"
    blocks = quadrant_rgba.reshape(128, 4, 128, 4, 4)
    inner = blocks[:, 1:3, :, 1:3, :].transpose(0, 2, 1, 3, 4).reshape(128, 128, 4, 4)
    alpha_mean = inner[..., 3].mean(axis=2)
    mask = alpha_mean >= 128.0
    rgb_med = np.median(inner[..., :3], axis=2).astype(np.uint8)
    mask = strip_outer_magenta_fringe(rgb_med, mask, passes=2)
    mask = largest_component_mask(mask)
    out = np.zeros((128, 128, 4), dtype=np.uint8)
    out[mask, :3] = rgb_med[mask]
    out[mask, 3] = 255
    return out


def extract_clean_native_general(quadrant_rgba: np.ndarray) -> np.ndarray:
    """Clean a general-resolution quadrant (e.g. Sheet 2's 627x627) while preserving full original detail."""
    mask = quadrant_rgba[..., 3] >= 128
    rgb = quadrant_rgba[..., :3].copy()
    mask = strip_outer_magenta_fringe(rgb, mask, passes=4)
    mask = largest_component_mask(mask)
    out = np.zeros_like(quadrant_rgba)
    out[mask, :3] = rgb[mask]
    out[mask, 3] = 255
    return out


def compute_thorax_anchor_128(
    native: np.ndarray,
    ref_patch: np.ndarray | None = None,
    ref_anchor: tuple[float, float] | None = None,
) -> tuple[float, float]:
    """Locate thorax-abdomen anchor in Sheet 1's 128x128 native grid via rigid torso registration."""
    mask = native[..., 3] > 0
    rgb = native[..., :3].astype(np.float32)
    r, g, b = rgb[..., 0], rgb[..., 1], rgb[..., 2]
    is_chitin = mask & (b > g + 14) & (r < 185)
    is_heart = mask & (r > 140) & (r - g > 45) & (r - b > 20)
    core_map = is_chitin.astype(np.float32) * 1.0 + is_heart.astype(np.float32) * 0.6

    if ref_patch is None or ref_anchor is None:
        ys, xs = np.where(is_chitin | is_heart)
        ax = float(np.median(xs)) + 9.0
        ay = float(np.median(ys)) + 12.5
        return (ax, ay)

    best_score = -1.0
    best_shift = (0, 0)
    ref_roi = ref_patch[18:90, 18:92]
    for dy in range(-10, 11):
        for dx in range(-10, 11):
            y0, y1 = 18 + dy, 90 + dy
            x0, x1 = 18 + dx, 92 + dx
            if y0 < 0 or y1 > 128 or x0 < 0 or x1 > 128:
                continue
            cand = core_map[y0:y1, x0:x1]
            score = float(np.sum(ref_roi * cand))
            if score > best_score:
                best_score = score
                best_shift = (dx, dy)
    return (ref_anchor[0] + best_shift[0], ref_anchor[1] + best_shift[1])


def compute_thorax_anchor_sheet2(native: np.ndarray, frame_id: str) -> tuple[float, float]:
    """Locate anatomical thorax-abdomen junction in Sheet 2's 627x627 quadrant."""
    mask = native[..., 3] > 0
    rgb = native[..., :3].astype(np.float32)
    r, g, b = rgb[..., 0], rgb[..., 1], rgb[..., 2]
    is_chitin = mask & (b > g + 14) & (r < 185)
    is_heart = mask & (r > 140) & (r - g > 45) & (r - b > 20)
    ys, xs = np.where(is_chitin | is_heart)
    ox, oy = SHEET2_ANCHOR_OFFSETS.get(frame_id, (16.0, 24.0))
    return (float(np.median(xs)) + ox, float(np.median(ys)) + oy)


def build_clean_aligned(native: np.ndarray, anchor: tuple[float, float], upscale: int = 1) -> Image.Image:
    """Create crisp transparent original-size frame aligned to thorax-abdomen canvas center."""
    h, w = native.shape[:2]
    dx = int(round(w * 0.5 - anchor[0]))
    dy = int(round(h * 0.5 - anchor[1]))
    aligned = np.zeros_like(native)
    ys, xs = np.where(native[..., 3] > 0)
    ny = ys + dy
    nx = xs + dx
    ok = (ny >= 0) & (ny < h) & (nx >= 0) & (nx < w)
    aligned[ny[ok], nx[ok]] = native[ys[ok], xs[ok]]
    im = Image.fromarray(aligned, mode="RGBA")
    if upscale > 1:
        im = im.resize((w * upscale, h * upscale), Image.Resampling.NEAREST)
    return im


def quantize_pixel_art(
    native: np.ndarray,
    anchor: tuple[float, float],
    scale: float,
) -> Image.Image:
    """Resample native clean RGBA onto 104x96 logical grid with structure-preserving pixel-art rules,
    snap to the shared 22-color master palette, enforce crisp unbroken dark outer outline & eye clarity,
    and export strict 2x2 208x192 binary-alpha RGBA PNG.
    """
    src_h, src_w = native.shape[:2]
    src_mask = native[..., 3] > 0
    src_rgb = native[..., :3].astype(np.float32)

    # Bright venomous green eye / spit-glint pixels
    src_is_eye = src_mask & ((src_rgb[..., 1] - src_rgb[..., 0] > 14) & (src_rgb[..., 1] - src_rgb[..., 2] > 38))

    ax, ay = anchor
    inv_s = 1.0 / scale

    dst_mask = np.zeros((LOGICAL_H, LOGICAL_W), dtype=bool)
    dst_idx = np.full((LOGICAL_H, LOGICAL_W), -1, dtype=np.int32)
    dst_eye = np.zeros((LOGICAL_H, LOGICAL_W), dtype=bool)

    # Quantize only opaque source pixels to the 22-color palette in CIE Lab (fast even at 627x627)
    src_pal = np.full((src_h, src_w), -1, dtype=np.int32)
    opaque_rgb = src_rgb[src_mask]
    opaque_lab = rgb_to_weighted_lab_approx(opaque_rgb)
    diff = opaque_lab[:, None, :] - PALETTE_LAB[None, :, :]
    src_pal[src_mask] = np.argmin(np.sum(diff ** 2, axis=-1), axis=-1)

    if np.any(src_is_eye):
        eye_lab = rgb_to_weighted_lab_approx(src_rgb[src_is_eye])
        eye_diff = eye_lab[:, None, :] - PALETTE_LAB[None, 19:22, :]
        src_pal[src_is_eye] = 19 + np.argmin(np.sum(eye_diff ** 2, axis=-1), axis=-1)

    for ly in range(LOGICAL_H):
        sy_c = ay + (ly - ANCHOR_LOGICAL[1]) * inv_s
        sy0 = max(0, int(math.floor(sy_c - 0.5 * inv_s)))
        sy1 = min(src_h, int(math.ceil(sy_c + 0.5 * inv_s)))
        if sy0 >= sy1:
            continue
        ys = np.arange(sy0, sy1)
        wy = np.maximum(0.0, np.minimum(ys + 1.0, sy_c + 0.5 * inv_s) - np.maximum(ys.astype(float), sy_c - 0.5 * inv_s))
        for lx in range(LOGICAL_W):
            sx_c = ax + (lx - ANCHOR_LOGICAL[0]) * inv_s
            sx0 = max(0, int(math.floor(sx_c - 0.5 * inv_s)))
            sx1 = min(src_w, int(math.ceil(sx_c + 0.5 * inv_s)))
            if sx0 >= sx1:
                continue

            xs = np.arange(sx0, sx1)
            wx = np.maximum(0.0, np.minimum(xs + 1.0, sx_c + 0.5 * inv_s) - np.maximum(xs.astype(float), sx_c - 0.5 * inv_s))
            w2d = wy[:, None] * wx[None, :]
            total_w = float(w2d.sum())
            if total_w <= 0.0:
                continue

            patch_mask = src_mask[sy0:sy1, sx0:sx1]
            occ_w = float(w2d[patch_mask].sum())
            if occ_w / total_w < 0.42:
                continue

            dst_mask[ly, lx] = True

            # Priority 1: preserve small bright eyes / inner-mouth spit glint
            patch_eye = src_is_eye[sy0:sy1, sx0:sx1]
            eye_w = float(w2d[patch_eye].sum())
            if eye_w / total_w >= 0.18:
                dst_eye[ly, lx] = True
                dst_idx[ly, lx] = int(np.max(src_pal[sy0:sy1, sx0:sx1][patch_eye]))
                continue

            # Weighted vote over quantized palette indices
            p_vals = src_pal[sy0:sy1, sx0:sx1][patch_mask]
            p_weights = w2d[patch_mask]
            votes = np.bincount(p_vals, weights=p_weights, minlength=len(PALETTE_SPEC))

            if votes[INK_IDX] / occ_w >= 0.36:
                dst_idx[ly, lx] = INK_IDX
            else:
                non_ink = votes.copy()
                non_ink[INK_IDX] *= 0.85
                dst_idx[ly, lx] = int(np.argmax(non_ink))

    # Keep only the single largest connected component
    dst_mask = largest_component_mask(dst_mask)
    dst_idx[~dst_mask] = -1

    # Preserve unbroken dark ink outer outline WITHOUT eating thin 1px tendrils or claw tips
    padded = np.pad(dst_mask, 1, mode="constant", constant_values=False)
    nbr_count = (
        padded[:-2, 1:-1].astype(np.int32)
        + padded[2:, 1:-1].astype(np.int32)
        + padded[1:-1, :-2].astype(np.int32)
        + padded[1:-1, 2:].astype(np.int32)
    )
    outer_edge = dst_mask & (nbr_count < 4)
    thick_outer_ink = outer_edge & (nbr_count >= 3) & ~dst_eye
    dst_idx[thick_outer_ink] = INK_IDX

    exposed_color = outer_edge & (dst_idx != INK_IDX) & (dst_idx >= 0)
    add_ink = np.zeros_like(dst_mask)
    for dy, dx in ((-1, 0), (1, 0), (0, -1), (0, 1)):
        ys_e, xs_e = np.where(exposed_color)
        ny = ys_e + dy
        nx = xs_e + dx
        ok = (ny >= 1) & (ny < LOGICAL_H - 1) & (nx >= 1) & (nx < LOGICAL_W - 1)
        ny, nx = ny[ok], nx[ok]
        empty = ~dst_mask[ny, nx]
        add_ink[ny[empty], nx[empty]] = True
    dst_mask = dst_mask | add_ink
    dst_idx[add_ink] = INK_IDX
    outer_ink = thick_outer_ink | add_ink

    # Gentle 1-pixel isolated color-speckle cleanup inside non-ink, non-eye interior
    cleaned = dst_idx.copy()
    for ly in range(1, LOGICAL_H - 1):
        for lx in range(1, LOGICAL_W - 1):
            if not dst_mask[ly, lx] or outer_ink[ly, lx] or dst_eye[ly, lx] or dst_idx[ly, lx] == INK_IDX:
                continue
            c = dst_idx[ly, lx]
            nbrs = [dst_idx[ly - 1, lx], dst_idx[ly + 1, lx], dst_idx[ly, lx - 1], dst_idx[ly, lx + 1]]
            nbrs = [n for n in nbrs if n >= 0]
            if not nbrs:
                continue
            if c not in nbrs:
                non_ink_nbrs = [n for n in nbrs if n != INK_IDX]
                if non_ink_nbrs:
                    most = max(set(non_ink_nbrs), key=non_ink_nbrs.count)
                    if non_ink_nbrs.count(most) >= 3:
                        cleaned[ly, lx] = most
    dst_idx = cleaned

    # Clean any magenta-on-bone-tip pink tint
    bone_fix = dst_idx.copy()
    for ly in range(1, LOGICAL_H - 1):
        for lx in range(1, LOGICAL_W - 1):
            if dst_idx[ly, lx] in (17, 18):
                nb8 = [
                    dst_idx[ly + dy, lx + dx]
                    for dy in (-1, 0, 1)
                    for dx in (-1, 0, 1)
                    if not (dy == 0 and dx == 0)
                ]
                has_crimson = any(n in (14, 15, 16) for n in nb8)
                bone_cnt = sum(1 for n in nb8 if 6 <= n <= 10)
                if not has_crimson and bone_cnt >= 2:
                    bone_fix[ly, lx] = 10
    dst_idx = bone_fix

    logical_rgba = np.zeros((LOGICAL_H, LOGICAL_W, 4), dtype=np.uint8)
    valid = dst_mask & (dst_idx >= 0)
    pal_u8 = np.array([rgb for _, rgb in PALETTE_SPEC], dtype=np.uint8)
    logical_rgba[valid, :3] = pal_u8[dst_idx[valid]]
    logical_rgba[valid, 3] = 255

    logical_im = Image.fromarray(logical_rgba, mode="RGBA")
    return logical_im.resize((PHYS_W, PHYS_H), Image.Resampling.NEAREST)


def make_qc_visuals(final_frames: list[tuple[dict, Image.Image]]) -> None:
    """Generate comprehensive QC sheets for all completed frames (4 or 8 frames)."""
    checks_dir = ROOT / "checks"
    checks_dir.mkdir(parents=True, exist_ok=True)
    bg_dark = (24, 19, 34, 255)
    bg_camp = (36, 29, 48, 255)

    n = len(final_frames)
    cols = min(4, n)
    rows = math.ceil(n / cols)
    pad = 16
    w1, h1 = PHYS_W, PHYS_H

    # 1. Review sheet: Top block = 1x native (rows x 4), Mid block = Silhouette (rows x 4), Bottom block = 2x zoomed (rows x 4)
    block1_w = cols * w1 + (cols + 1) * pad
    block3_w = cols * (w1 * 2) + (cols + 1) * pad
    sheet_w = max(block1_w, block3_w)
    h_1x = rows * h1 + (rows + 1) * pad
    h_2x = rows * (h1 * 2) + (rows + 1) * pad
    sheet_h = 26 + h_1x + 22 + h_1x + 22 + h_2x + 12
    review = Image.new("RGBA", (sheet_w, sheet_h), bg_dark)
    draw = ImageDraw.Draw(review)

    x1_base = (sheet_w - block1_w) // 2 + pad
    y_b1 = 24 + pad
    y_b2 = 26 + h_1x + 22 + pad
    y_b3 = 26 + h_1x + 22 + h_1x + 22 + pad

    draw.text((16, 6), f"Section 1: 1x Native (208x192, {n} frames)", fill=(215, 205, 235, 255))
    draw.text((16, 26 + h_1x + 4), f"Section 2: Pure White Silhouettes ({n} frames)", fill=(215, 205, 235, 255))
    draw.text((16, 26 + h_1x + 22 + h_1x + 4), f"Section 3: 2x Nearest-Neighbor Inspection ({n} frames)", fill=(215, 205, 235, 255))

    for i, (meta, im) in enumerate(final_frames):
        r, c = divmod(i, cols)
        # 1x
        x1 = x1_base + c * (w1 + pad)
        y1 = y_b1 + r * (h1 + pad)
        review.paste(im, (x1, y1), im)
        draw.rectangle((x1, y1, x1 + w1 - 1, y1 + h1 - 1), outline=(70, 56, 94, 255))
        draw.text((x1 + 4, y1 + 4), f"{meta['id']} {meta['name_en']}", fill=(220, 210, 240, 255))

        # Silhouette
        y2 = y_b2 + r * (h1 + pad)
        arr = np.array(im)
        sil = np.zeros_like(arr)
        sil[arr[..., 3] > 0] = (242, 238, 248, 255)
        review.paste(Image.fromarray(sil, mode="RGBA"), (x1, y2), Image.fromarray(sil, mode="RGBA"))
        draw.rectangle((x1, y2, x1 + w1 - 1, y2 + h1 - 1), outline=(70, 56, 94, 255))

        # 2x
        x3 = pad + c * (w1 * 2 + pad)
        y3 = y_b3 + r * (h1 * 2 + pad)
        im2x = im.resize((w1 * 2, h1 * 2), Image.Resampling.NEAREST)
        review.paste(im2x, (x3, y3), im2x)
        draw.rectangle((x3, y3, x3 + w1 * 2 - 1, y3 + h1 * 2 - 1), outline=(90, 72, 120, 255))
        draw.text((x3 + 6, y3 + 6), f"{meta['id']} {meta['name_en']}", fill=(225, 215, 245, 255))

    review.save(checks_dir / "review_1x_2x_silhouette.png")

    # 2. Anchor overlay sheet (rows x 4 at 2x zoom with (104, 96) crosshair + yellow visible bbox)
    aw = cols * (w1 * 2) + (cols + 1) * pad
    ah = rows * (h1 * 2) + (rows + 1) * pad + 26
    anchor_img = Image.new("RGBA", (aw, ah), bg_dark)
    adraw = ImageDraw.Draw(anchor_img)
    adraw.text((16, 6), "Anchor & Volume QC (All 8 Frames): Cyan Crosshair = Thorax-Abdomen Anchor (104, 96) | Yellow Box = Visible BBox", fill=(180, 240, 255, 255))
    for i, (meta, im) in enumerate(final_frames):
        r, c = divmod(i, cols)
        x0 = pad + c * (w1 * 2 + pad)
        y0 = 26 + pad + r * (h1 * 2 + pad)
        im2x = im.resize((w1 * 2, h1 * 2), Image.Resampling.NEAREST)
        anchor_img.paste(im2x, (x0, y0), im2x)
        adraw.rectangle((x0, y0, x0 + w1 * 2 - 1, y0 + h1 * 2 - 1), outline=(75, 62, 102, 255))
        bbox = im.getchannel("A").getbbox()
        if bbox:
            bx0, by0, bx1, by1 = [v * 2 for v in bbox]
            adraw.rectangle((x0 + bx0, y0 + by0, x0 + bx1 - 1, y0 + by1 - 1), outline=(255, 214, 76, 255), width=2)
            bw, bh = bbox[2] - bbox[0], bbox[3] - bbox[1]
            adraw.text((x0 + 6, y0 + 6), f"{meta['id']} vis={bw}x{bh} m=({bbox[0]},{bbox[1]},{PHYS_W-bbox[2]},{PHYS_H-bbox[3]})", fill=(255, 232, 140, 255))
        cx, cy = x0 + ANCHOR_LOGICAL[0] * PITCH * 2, y0 + ANCHOR_LOGICAL[1] * PITCH * 2
        adraw.line((cx - 24, cy, cx + 24, cy), fill=(80, 255, 240, 255), width=2)
        adraw.line((cx, cy - 24, cx, cy + 24), fill=(80, 255, 240, 255), width=2)
    anchor_img.save(checks_dir / "anchor_overlay.png")

    # 3. 3x detail close-up of Sheet 2 frames (04, 05, 06, 07) in 2x2 grid so every new frame can be scrutinized pixel by pixel
    sheet2_frames = [(m, im) for m, im in final_frames if m["sheet"] == 2]
    if sheet2_frames:
        cw = 2 * (w1 * 3) + 3 * pad
        ch = 2 * (h1 * 3) + 3 * pad + 26
        closeup2 = Image.new("RGBA", (cw, ch), bg_dark)
        cdraw2 = ImageDraw.Draw(closeup2)
        cdraw2.text((16, 6), "Sheet 2 (04-07) 3x Nearest-Neighbor Pixel Craft Inspection", fill=(230, 220, 245, 255))
        for i, (meta, im) in enumerate(sheet2_frames):
            r, c = divmod(i, 2)
            x0 = pad + c * (w1 * 3 + pad)
            y0 = 26 + pad + r * (h1 * 3 + pad)
            im3x = im.resize((w1 * 3, h1 * 3), Image.Resampling.NEAREST)
            closeup2.paste(im3x, (x0, y0), im3x)
            cdraw2.text((x0 + 6, y0 + 6), f"{meta['id']} {meta['name_en']}", fill=(240, 230, 255, 255))
        closeup2.save(checks_dir / "detail_sheet2_3x_closeup.png")

    # Keep 00 & 03 closeup as well
    if n >= 4:
        picks = [final_frames[0], final_frames[3]]
        cw = 2 * (w1 * 3) + 3 * pad
        ch = h1 * 3 + 2 * pad + 26
        closeup = Image.new("RGBA", (cw, ch), bg_dark)
        cdraw = ImageDraw.Draw(closeup)
        cdraw.text((16, 6), "Sheet 1 (00 & 03) 3x Nearest-Neighbor Pixel Craft Inspection", fill=(230, 220, 245, 255))
        for i, (meta, im) in enumerate(picks):
            x0 = pad + i * (w1 * 3 + pad)
            y0 = 26 + pad
            closeup.paste(im.resize((w1 * 3, h1 * 3), Image.Resampling.NEAREST), (x0, y0))
            cdraw.text((x0 + 6, y0 + 6), f"{meta['id']} {meta['name_en']}", fill=(240, 230, 255, 255))
        closeup.save(checks_dir / "detail_3x_closeup.png")

    # 4. Campaign reference side-by-side comparison (matched 4x logical display: campaign BL/BR + Broodheart 00, 03, 05, 07)
    if CAMPAIGN_REF.exists():
        camp = Image.open(CAMPAIGN_REF).convert("RGBA")
        cw_c, ch_c = camp.size
        ref_bl = camp.crop((0, ch_c // 2, cw_c // 3, ch_c))
        ref_br = camp.crop((2 * cw_c // 3, ch_c // 2, cw_c, ch_c))
        tiles = [("Ref: campaign.png (BL)", ref_bl), ("Ref: campaign.png (BR)", ref_br)]
        for idx in (0, 3, 5, 7):
            if idx < n:
                m, im = final_frames[idx]
                tiles.append((f"Broodheart {m['id']} ({m['name_en']})", im.resize((PHYS_W * 2, PHYS_H * 2), Image.Resampling.NEAREST)))
        comp_w = sum(t.width for _, t in tiles) + (len(tiles) + 1) * pad
        comp_h = max(t.height for _, t in tiles) + pad * 2 + 28
        comp = Image.new("RGBA", (comp_w, comp_h), bg_camp)
        comp_draw = ImageDraw.Draw(comp)
        comp_draw.text((16, 6), "Style & Pixel-Pitch Comparison (Matched 4x Logical Display): campaign.png vs Broodheart Matriarch (00, 03, 05, 07)", fill=(235, 225, 250, 255))
        x = pad
        for label, tile in tiles:
            y = pad + 24 + (comp_h - pad * 2 - 24 - tile.height) // 2
            comp.paste(tile, (x, y), tile)
            comp_draw.text((x + 4, pad + 24), label, fill=(210, 200, 235, 255))
            x += tile.width + pad
        comp.save(checks_dir / "campaign_compare.png")

    # 5. Palette swatch sheet
    sw_w, sw_h = 84, 58
    pcols = 6
    prows = math.ceil(len(PALETTE_SPEC) / pcols)
    pal_img = Image.new("RGBA", (pcols * sw_w + 24, prows * sw_h + 44), bg_dark)
    pdraw = ImageDraw.Draw(pal_img)
    pdraw.text((12, 8), f"Broodheart Master Shared Palette ({len(PALETTE_SPEC)} colors, shared across 00-07)", fill=(235, 225, 248, 255))
    for idx, (name, rgb) in enumerate(PALETTE_SPEC):
        r_i, c_i = divmod(idx, pcols)
        x0 = 12 + c_i * sw_w
        y0 = 32 + r_i * sw_h
        pdraw.rectangle((x0, y0, x0 + sw_w - 8, y0 + 28), fill=rgb + (255,), outline=(200, 190, 220, 255))
        hex_c = f"#{rgb[0]:02X}{rgb[1]:02X}{rgb[2]:02X}"
        pdraw.text((x0, y0 + 31), f"{idx:02d} {hex_c}", fill=(220, 210, 235, 255))
        pdraw.text((x0, y0 + 43), name[:12], fill=(165, 155, 185, 255))
    pal_img.save(checks_dir / "palette_swatches.png")

    # 6. Full 8-frame animation preview GIF (2x on dark cavern bg)
    gif_frames_bg = []
    for meta, im in final_frames:
        frame = Image.new("RGBA", (PHYS_W * 2, PHYS_H * 2), bg_dark)
        im2x = im.resize((PHYS_W * 2, PHYS_H * 2), Image.Resampling.NEAREST)
        frame.paste(im2x, (0, 0), im2x)
        fdraw = ImageDraw.Draw(frame)
        fdraw.text((8, 6), f"{meta['id']} {meta['name_en']}", fill=(220, 210, 240, 255))
        gif_frames_bg.append(frame.convert("P", palette=Image.Palette.ADAPTIVE, colors=32, dither=Image.Dither.NONE))
    gif_frames_bg[0].save(
        checks_dir / "preview_animation.gif",
        save_all=True,
        append_images=gif_frames_bg[1:],
        duration=380,
        loop=0,
    )


def main() -> None:
    clean_dir = ROOT / "clean"
    final_dir = ROOT / "final"
    checks_dir = ROOT / "checks"
    clean_dir.mkdir(parents=True, exist_ok=True)
    final_dir.mkdir(parents=True, exist_ok=True)
    checks_dir.mkdir(parents=True, exist_ok=True)

    sheets: dict[int, np.ndarray] = {}
    for sheet_num in (1, 2):
        p = ROOT / "processed" / f"sheet{sheet_num}" / "raw-sheet-clean.png"
        if p.exists():
            sheets[sheet_num] = np.array(Image.open(p).convert("RGBA"))

    if not sheets:
        raise SystemExit("No processed/sheet*/raw-sheet-clean.png found. Run generate2dsprite.py process first.")

    ref_core_map = None
    ref_anchor_128 = None

    final_frames: list[tuple[dict, Image.Image]] = []
    inspect_results: list[dict] = []
    manifest_frames: list[dict] = []
    union_colors: set[tuple[int, int, int]] = set()

    for meta in POSE_META:
        s_num = meta["sheet"]
        if s_num not in sheets:
            manifest_frames.append({**meta, "status": "pending", "clean_file": None, "final_file": None})
            continue

        sheet_arr = sheets[s_num]
        q_h = sheet_arr.shape[0] // 2
        q_w = sheet_arr.shape[1] // 2
        row, col = meta["cell"]
        quad = sheet_arr[row * q_h : (row + 1) * q_h, col * q_w : (col + 1) * q_w]

        if s_num == 1 and q_h == 512 and q_w == 512:
            native = extract_native_128(quad)
            if ref_core_map is None:
                ref_anchor_128 = compute_thorax_anchor_128(native)
                mask = native[..., 3] > 0
                rgb = native[..., :3].astype(np.float32)
                is_chitin = mask & (rgb[..., 2] > rgb[..., 1] + 14) & (rgb[..., 0] < 185)
                is_heart = mask & (rgb[..., 0] > 140) & (rgb[..., 0] - rgb[..., 1] > 45) & (rgb[..., 0] - rgb[..., 2] > 20)
                ref_core_map = is_chitin.astype(np.float32) * 1.0 + is_heart.astype(np.float32) * 0.6
                anchor = ref_anchor_128
            else:
                anchor = compute_thorax_anchor_128(native, ref_core_map, ref_anchor_128)
            clean_im = build_clean_aligned(native, anchor, upscale=4)
            final_im = quantize_pixel_art(native, anchor, scale=SHEET1_SCALE_FROM_128)
            clean_size = [512, 512]
            scale_used = SHEET1_SCALE_FROM_128 / 4.0
        else:
            native = extract_clean_native_general(quad)
            anchor = compute_thorax_anchor_sheet2(native, meta["id"])
            clean_im = build_clean_aligned(native, anchor, upscale=1)
            final_im = quantize_pixel_art(native, anchor, scale=SHEET2_SCALE_FROM_NATIVE)
            clean_size = [q_w, q_h]
            scale_used = SHEET2_SCALE_FROM_NATIVE

        clean_path = clean_dir / f"{meta['id']}.png"
        clean_im.save(clean_path)

        final_path = final_dir / f"{meta['id']}.png"
        final_im.save(final_path)
        final_frames.append((meta, final_im))

        arr = np.array(final_im)
        vis_rgb = arr[arr[..., 3] > 0, :3]
        frame_colors = {tuple(int(v) for v in r_rgb) for r_rgb in np.unique(vis_rgb, axis=0)}
        union_colors |= frame_colors

        proc = subprocess.run(
            [sys.executable, str(INSPECT_SCRIPT), str(final_path), "--pitch", "2", "--strict"],
            capture_output=True,
            text=True,
            check=False,
        )
        if proc.returncode != 0:
            raise RuntimeError(f"inspect_sprite.py failed on {final_path}: {proc.stdout}\n{proc.stderr}")
        report = json.loads(proc.stdout)
        f0 = report["frames"][0]
        inspect_results.append(report)

        bbox = f0["bbox"]
        vis_w = bbox[2] - bbox[0] if bbox else 0
        vis_h = bbox[3] - bbox[1] if bbox else 0
        print(
            f"Frame {meta['id']} (S{s_num} {meta['name_zh']} / {meta['name_en']}): "
            f"vis={vis_w}x{vis_h} bbox={bbox} m=({bbox[0]},{bbox[1]},{PHYS_W-bbox[2]},{PHYS_H-bbox[3]}) "
            f"colors={f0['colors']} mixed={f0['mixed_blocks']} partial_alpha={f0['partial_alpha']} edges={f0['edges']}"
        )

        manifest_frames.append({
            **meta,
            "status": "completed",
            "clean_file": f"clean/{meta['id']}.png",
            "clean_size_px": clean_size,
            "final_file": f"final/{meta['id']}.png",
            "canvas_px": [PHYS_W, PHYS_H],
            "logical_grid": [LOGICAL_W, LOGICAL_H],
            "pitch": PITCH,
            "anchor_px": [ANCHOR_LOGICAL[0] * PITCH, ANCHOR_LOGICAL[1] * PITCH],
            "anchor_logical": list(ANCHOR_LOGICAL),
            "scale_from_quadrant_to_logical": round(scale_used, 5),
            "visible_size_px": [vis_w, vis_h],
            "visible_bbox_px": bbox,
            "colors": f0["colors"],
            "mixed_blocks": f0["mixed_blocks"],
            "partial_alpha": f0["partial_alpha"],
            "edges": f0["edges"],
        })

    make_qc_visuals(final_frames)

    (checks_dir / "inspect_report.json").write_text(
        json.dumps(
            {
                "strict_passed": True,
                "completed_frame_count": len(final_frames),
                "total_planned_frames": len(POSE_META),
                "union_palette_colors": len(union_colors),
                "master_palette_size": len(PALETTE_SPEC),
                "reports": inspect_results,
            },
            indent=2,
            ensure_ascii=False,
        ),
        encoding="utf-8",
    )

    manifest = {
        "boss": "BroodheartMatriarch",
        "boss_zh": "巢心母体",
        "canvas_px": [PHYS_W, PHYS_H],
        "logical_grid": [LOGICAL_W, LOGICAL_H],
        "pitch": PITCH,
        "thorax_abdomen_anchor_px": [ANCHOR_LOGICAL[0] * PITCH, ANCHOR_LOGICAL[1] * PITCH],
        "provenance": {
            "sheet1_00_03": {
                "raw_file": "raw/sheet1.png",
                "original_capture": "raw/sheet1_orig.jpg",
                "prompt_file": "prompts/sheet1.txt",
                "generator": "design sub-agent via built-in gemini-nano-banana-3 (succeeded on single retry after initial HTTP 503)",
                "style_ref": "art_studies/rearm/boss-ref/campaign.png",
                "layout_guide": "art_studies/rearm/boss-brood/guides/2x2-layout-guide.png",
                "raw_size_px": [1024, 1024],
                "scale_from_quadrant_to_logical": round(SHEET1_SCALE_FROM_128 / 4.0, 5),
            },
            "sheet2_04_07": {
                "raw_file": "raw/sheet2.png",
                "prompt_file": "prompts/sheet2.txt",
                "generator": "parent thread via built-in image_gen (completed after design sub-agent hit HTTP 503; strictly generated from prompts/sheet2.txt + raw/sheet1.png identity reference)",
                "identity_ref": "art_studies/rearm/boss-brood/raw/sheet1.png",
                "layout_guide": "art_studies/rearm/boss-brood/guides/2x2-layout-guide.png",
                "raw_size_px": [1254, 1254],
                "scale_from_quadrant_to_logical": SHEET2_SCALE_FROM_NATIVE,
            },
        },
        "palette_size": len(PALETTE_SPEC),
        "union_colors_used": len(union_colors),
        "palette": [
            {"index": i, "name": name, "rgb": list(rgb), "hex": f"#{rgb[0]:02X}{rgb[1]:02X}{rgb[2]:02X}"}
            for i, (name, rgb) in enumerate(PALETTE_SPEC)
        ],
        "frames": manifest_frames,
    }
    (ROOT / "manifest.json").write_text(json.dumps(manifest, indent=2, ensure_ascii=False), encoding="utf-8")
    print(f"Done! Completed {len(final_frames)}/8 frames. Union palette colors used: {len(union_colors)} / {len(PALETTE_SPEC)}")


if __name__ == "__main__":
    main()
