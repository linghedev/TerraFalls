import os, json
import numpy as np
from PIL import Image, ImageDraw

BASE = '/Users/linghe/project/terraria/art_studies/rearm/armor01'

PALETTES = {
    0: { # DarkAngels: forest green, bone cream hood/tabard, leather brown belt, mint eye
        'outline': (13, 26, 24),
        'colors': [
            (13, 26, 24),    # 0 outline
            (22, 54, 38),    # 1 green deep shadow
            (32, 86, 54),    # 2 green mid
            (58, 128, 82),   # 3 green light
            (108, 166, 118), # 4 green rim
            (142, 124, 94),  # 5 cream shadow
            (204, 188, 148), # 6 cream mid
            (240, 230, 198), # 7 cream highlight
            (86, 52, 32),    # 8 leather belt dark
            (148, 96, 46),   # 9 leather/buckle
            (224, 184, 96),  # 10 buckle bright
            (52, 236, 152),  # 11 mint eye mid
            (172, 255, 214), # 12 mint eye bright
        ],
        'accent_indices': [11, 12],
        'scale': 15.8,
    },
    1: { # WhiteScars: storm white, crimson plume/sash/trim, arctic cyan eye
        'outline': (24, 24, 36),
        'colors': [
            (24, 24, 36),    # 0 outline
            (104, 112, 128), # 1 white deep shadow
            (156, 164, 178), # 2 white shadow
            (208, 216, 226), # 3 white mid
            (242, 246, 252), # 4 white highlight
            (116, 20, 28),   # 5 crimson shadow
            (188, 32, 40),   # 6 crimson mid
            (236, 68, 66),   # 7 crimson bright
            (56, 186, 236),  # 8 cyan eye mid
            (168, 244, 255), # 9 cyan eye bright
        ],
        'accent_indices': [8, 9],
        'scale': 15.9,
    },
    2: { # SpaceWolves: frost blue-grey, nordic gold, wolf fur brown, ice-cyan eye
        'outline': (22, 26, 36),
        'colors': [
            (22, 26, 36),    # 0 outline
            (54, 72, 94),    # 1 steel shadow
            (92, 122, 152),  # 2 steel mid
            (138, 170, 198), # 3 steel light
            (192, 214, 232), # 4 steel rim
            (62, 42, 34),    # 5 fur dark
            (102, 72, 54),   # 6 fur mid
            (142, 106, 78),  # 7 fur light
            (166, 112, 30),  # 8 gold shadow
            (228, 176, 56),  # 9 gold mid
            (255, 224, 116), # 10 gold bright
            (72, 204, 246),  # 11 ice eye mid
            (180, 244, 255), # 12 ice eye bright
        ],
        'accent_indices': [11, 12],
        'scale': 15.9,
    },
    3: { # ImperialFists: ochre gold yellow, gunmetal charcoal iron, amber visor
        'outline': (24, 20, 18),
        'colors': [
            (24, 20, 18),    # 0 outline
            (126, 82, 20),   # 1 yellow deep shadow
            (188, 132, 30),  # 2 yellow shadow
            (232, 174, 42),  # 3 yellow mid
            (252, 214, 92),  # 4 yellow light
            (52, 54, 66),    # 5 iron shadow
            (86, 90, 106),   # 6 iron mid
            (132, 138, 156), # 7 iron light
            (236, 92, 28),   # 8 visor glow orange
            (255, 218, 102), # 9 visor glow bright
        ],
        'accent_indices': [8, 9],
        'scale': 15.8,
    },
    4: { # BloodAngels: royal crimson, sunlit gold halo/wings/mask, fiery amber eye
        'outline': (32, 14, 22),
        'colors': [
            (32, 14, 22),    # 0 outline
            (108, 18, 28),   # 1 crimson deep shadow
            (168, 26, 36),   # 2 crimson mid
            (218, 50, 48),   # 3 crimson light
            (156, 98, 24),   # 4 gold shadow
            (224, 166, 46),  # 5 gold mid
            (252, 218, 98),  # 6 gold bright
            (255, 244, 180), # 7 gold rim/halo glint
            (255, 96, 36),   # 8 eye orange-red
            (255, 214, 96),  # 9 eye bright
        ],
        'accent_indices': [8, 9],
        'scale': 16.0,
    },
    5: { # IronHands: dark gunmetal charcoal, machined silver-steel, electric blue optic
        'outline': (16, 18, 26),
        'colors': [
            (16, 18, 26),    # 0 outline
            (38, 42, 54),    # 1 iron dark
            (62, 68, 84),    # 2 iron mid
            (96, 104, 124),  # 3 iron light
            (142, 152, 172), # 4 silver shadow
            (188, 198, 214), # 5 silver mid
            (232, 238, 248), # 6 silver bright
            (46, 164, 244),  # 7 optic blue mid
            (148, 232, 255), # 8 optic blue bright
        ],
        'accent_indices': [7, 8],
        'scale': 15.8,
    },
    6: { # Ultramarines: cobalt blue, antique gold + ivory crest/stripe, red cape, orange-red visor
        'outline': (16, 22, 42),
        'colors': [
            (16, 22, 42),    # 0 outline
            (24, 48, 114),   # 1 cobalt shadow
            (36, 82, 174),   # 2 cobalt mid
            (72, 128, 216),  # 3 cobalt light
            (126, 176, 242), # 4 cobalt rim
            (168, 114, 30),  # 5 gold shadow
            (232, 180, 58),  # 6 gold mid
            (255, 226, 122), # 7 gold bright
            (226, 232, 242), # 8 white stripe / crest ivory
            (114, 22, 34),   # 9 cape shadow
            (178, 36, 46),   # 10 cape mid
            (124, 72, 38),   # 11 leather belt
            (255, 86, 32),   # 12 glowing visor orange-red
            (255, 214, 98),  # 13 visor bright
        ],
        'accent_indices': [12, 13],
        'scale': 16.0,
    },
    7: { # Salamanders: emerald green, copper-gold, molten orange brazier/visor/furnace
        'outline': (14, 28, 22),
        'colors': [
            (14, 28, 22),    # 0 outline
            (24, 68, 42),    # 1 emerald deep shadow
            (38, 108, 62),   # 2 emerald mid
            (66, 146, 86),   # 3 emerald light
            (112, 178, 118), # 4 drake-scale highlight
            (138, 76, 24),   # 5 copper shadow
            (204, 126, 36),  # 6 copper mid
            (244, 176, 68),  # 7 copper light
            (224, 68, 20),   # 8 molten deep orange
            (255, 132, 32),  # 9 molten bright orange
            (255, 222, 92),  # 10 molten core yellow
        ],
        'accent_indices': [8, 9, 10],
        'scale': 16.0,
    },
    8: { # RavenGuard: matte stealth charcoal, pale silver-ash trim, leather pouches, spectral violet eye
        'outline': (15, 16, 24),
        'colors': [
            (15, 16, 24),    # 0 outline
            (34, 36, 50),    # 1 charcoal shadow
            (54, 58, 76),    # 2 charcoal mid
            (84, 88, 110),   # 3 charcoal light
            (126, 132, 152), # 4 silver shadow
            (178, 186, 204), # 5 silver mid
            (226, 232, 244), # 6 silver bright
            (102, 72, 52),   # 7 leather belt/pouches
            (156, 106, 248), # 8 violet eye mid
            (228, 208, 255), # 9 violet eye bright
        ],
        'accent_indices': [8, 9],
        'scale': 15.8,
    },
}

def rgb_dist2(a, b):
    d = a.astype(np.float32) - b.astype(np.float32)
    return 2.0*d[...,0]**2 + 4.0*d[...,1]**2 + 3.0*d[...,2]**2

def resample_to_grid(idx):
    im = Image.open(f'{BASE}/clean/{idx:02d}.png').convert('RGBA')
    arr = np.array(im)
    H, W, _ = arr.shape
    alpha = arr[:,:,3] > 127
    ys, xs = np.where(alpha)
    y_bot = ys.max() + 1

    foot_mask = alpha & (np.arange(H)[:,None] >= 340)
    _, fxs = np.where(foot_mask)
    torso_mask = alpha & (np.arange(H)[:,None] >= 140) & (np.arange(H)[:,None] <= 300)
    _, txs = np.where(torso_mask)
    cx_src = 0.5 * (fxs.mean() + txs.mean())

    cfg = PALETTES[idx]
    pal = np.array(cfg['colors'], dtype=np.uint8)
    accent_idxs = set(cfg['accent_indices'])
    step = cfg['scale']

    src_idx = np.full((H, W), -1, dtype=np.int16)
    opaque_rgb = arr[alpha, :3]
    dists = rgb_dist2(opaque_rgb[:, None, :], pal[None, :, :])
    src_idx[alpha] = np.argmin(dists, axis=1)

    interior = alpha.copy()
    for _ in range(4):
        nxt = interior.copy()
        nxt[1:,:] &= interior[:-1,:]
        nxt[:-1,:] &= interior[1:,:]
        nxt[:,1:] &= interior[:,:-1]
        nxt[:,:-1] &= interior[:,1:]
        interior = nxt

    GW, GH = 24, 28
    g = np.full((GH, GW), -1, dtype=np.int16)
    y_bot_int = y_bot - 4

    for ly in range(GH - 1):
        sy0 = y_bot_int - (26 - ly) * step
        sy1 = y_bot_int - (25 - ly) * step
        iy0 = max(0, int(np.floor(sy0)))
        iy1 = min(H, int(np.ceil(sy1)))
        if iy1 <= iy0:
            continue
        for lx in range(1, GW - 1):
            sx0 = cx_src + (lx - 12.0) * step
            sx1 = cx_src + (lx - 11.0) * step
            ix0 = max(0, int(np.floor(sx0)))
            ix1 = min(W, int(np.ceil(sx1)))
            if ix1 <= ix0:
                continue
            patch_int = interior[iy0:iy1, ix0:ix1]
            cov = float(patch_int.mean())
            thresh = 0.24 if ly <= 5 else 0.34
            if cov < thresh:
                continue
            pidx = src_idx[iy0:iy1, ix0:ix1][patch_int]
            acc_counts = {ai: int(np.sum(pidx == ai)) for ai in accent_idxs}
            total_acc = sum(acc_counts.values())
            if total_acc / len(pidx) >= 0.10:
                chosen = max(accent_idxs, key=lambda ai: (acc_counts[ai], ai))
            else:
                vals, cnts = np.unique(pidx, return_counts=True)
                non_out = [(v, c) for v, c in zip(vals, cnts) if v != 0]
                out_cnt = int(np.sum(pidx == 0))
                if non_out and out_cnt / len(pidx) < 0.62:
                    chosen = int(max(non_out, key=lambda vc: vc[1])[0])
                else:
                    chosen = int(vals[np.argmax(cnts)])
            g[ly, lx] = chosen

    return g

def add_closed_outline(g, preserve_gap_cells=None):
    GH, GW = g.shape
    occ = g >= 0
    out = g.copy()
    gap_set = set(preserve_gap_cells or [])
    for y in range(GH):
        for x in range(GW):
            if occ[y, x] or (y, x) in gap_set:
                continue
            for dy, dx in ((-1,0),(1,0),(0,-1),(0,1)):
                ny, nx = y+dy, x+dx
                if 0 <= ny < GH and 0 <= nx < GW and occ[ny, nx]:
                    out[y, x] = 0
                    break
    return out

def polish_suit(idx, g):
    if idx == 0: # DarkAngels: Hood + wing-fins + mint eye slit + bone-cream central tabard
        g[6, 12] = 0; g[6, 13] = 0; g[6, 14] = 0
        g[7, 12] = 1; g[7, 13] = 11; g[7, 14] = 12
        g[8, 12] = 1; g[8, 13] = 2; g[8, 14] = 1
        g[4, 7] = 7; g[4, 8] = 6; g[4, 14] = 7
        g[5, 8] = 7; g[5, 9] = 6; g[5, 10] = 7; g[5, 11] = 7; g[5, 12] = 7; g[5, 13] = 6; g[5, 14] = 6
        for y in range(18, 24):
            g[y, 13] = 7 if y < 23 else 6
            g[y, 14] = 6 if y < 23 else 5
        g[24, 12] = -1; g[25, 12] = -1
        g = add_closed_outline(g, preserve_gap_cells=[(25, 12), (26, 12)])
        g[25, 12] = -1; g[26, 12] = -1

    elif idx == 1: # WhiteScars: Storm white + swept red plume + cyan visor + red rear sash
        g[4, 7] = 6; g[4, 8] = 7; g[4, 9] = 6; g[4, 10] = 6
        g[5, 6] = 5; g[5, 7] = 6; g[5, 8] = 5
        g[6, 12] = 4; g[6, 13] = 4; g[6, 14] = 3
        g[7, 12] = 3; g[7, 13] = 8; g[7, 14] = 9; g[7, 15] = 8
        g[8, 12] = 6; g[8, 13] = 3; g[8, 14] = 3; g[8, 15] = 2
        g[17, 6] = 6; g[18, 5] = 6; g[19, 5] = 5
        # Trim 1px stray front boot toe nub so foot outline stays crisp
        g[25, 18] = -1
        g[23, 12] = -1; g[24, 12] = -1; g[25, 12] = -1
        g = add_closed_outline(g, preserve_gap_cells=[(23, 12), (24, 12), (25, 12), (26, 12)])
        g[24, 12] = -1; g[25, 12] = -1; g[26, 12] = -1

    elif idx == 2: # SpaceWolves: Sharp wolf snout + 2 pointed ears + icy-cyan eye + fur collar
        g[4, 10] = 3; g[4, 11] = -1; g[4, 12] = 3
        g[5, 10] = 2; g[5, 11] = 3; g[5, 12] = 3; g[5, 13] = 2
        # Extended crisp wolf snout pointing right to lx=17 (outline at lx=18)
        g[6, 10] = 2; g[6, 11] = 3; g[6, 12] = 11; g[6, 13] = 12; g[6, 14] = 3; g[6, 15] = 4; g[6, 16] = 4; g[6, 17] = 3
        g[7, 10] = 1; g[7, 11] = 2; g[7, 12] = 2; g[7, 13] = 3; g[7, 14] = 4; g[7, 15] = 3; g[7, 16] = 1; g[7, 17] = -1
        g[8, 11] = 5; g[8, 12] = 6; g[8, 13] = 6; g[8, 14] = 5; g[8, 15] = 5; g[8, 16] = -1; g[8, 17] = -1
        g[13, 13] = 9; g[13, 14] = 10; g[14, 13] = 10; g[14, 14] = 9
        g[23, 12] = -1; g[24, 12] = -1; g[25, 12] = -1
        g = add_closed_outline(g, preserve_gap_cells=[(8, 17), (23, 12), (24, 12), (25, 12), (26, 12)])
        g[24, 12] = -1; g[25, 12] = -1; g[26, 12] = -1

    elif idx == 3: # ImperialFists: Crenellated bastion helm + recessed glowing amber eye + boxy shoulders + boot gap
        g[4, 10] = 4; g[4, 11] = 0; g[4, 12] = 4; g[4, 13] = 0; g[4, 14] = 4
        g[5, 10] = 3; g[5, 11] = 4; g[5, 12] = 4; g[5, 13] = 3; g[5, 14] = 3
        g[6, 10] = 2; g[6, 11] = 0; g[6, 12] = 8; g[6, 13] = 9; g[6, 14] = 8
        g[7, 10] = 2; g[7, 11] = 3; g[7, 12] = 3; g[7, 13] = 2; g[7, 14] = 2
        g[8, 9] = 6; g[8, 10] = 7; g[8, 11] = 6; g[8, 12] = 6; g[8, 13] = 6; g[8, 14] = 5; g[8, 15] = 5
        g[23, 12] = -1; g[24, 12] = -1; g[25, 12] = -1
        g = add_closed_outline(g, preserve_gap_cells=[(23, 12), (24, 12), (25, 12), (26, 12)])
        g[24, 12] = -1; g[25, 12] = -1; g[26, 12] = -1

    elif idx == 4: # BloodAngels: Arched sunburst halo + high-contrast golden mask & glowing fiery eye + folded wing
        g[2, :] = -1
        g[3, 10] = 6; g[3, 11] = 7; g[3, 12] = 7; g[3, 13] = 6
        g[4, 9] = 6; g[4, 10] = 0; g[4, 11] = -1; g[4, 12] = 0; g[4, 13] = 6; g[4, 14] = 5
        g[5, 8] = 5; g[5, 9] = 0; g[5, 10] = 2; g[5, 11] = 3; g[5, 12] = 3; g[5, 13] = 2; g[5, 14] = 0
        # Crimson dome + crisp dark brow line + glowing fiery eye + sculpted golden lower mask
        g[6, 10] = 2; g[6, 11] = 2; g[6, 12] = 0; g[6, 13] = 0; g[6, 14] = 0
        g[7, 10] = 1; g[7, 11] = 0; g[7, 12] = 8; g[7, 13] = 9; g[7, 14] = 8
        g[8, 10] = 1; g[8, 11] = 4; g[8, 12] = 6; g[8, 13] = 6; g[8, 14] = 5
        g[23, 12] = -1; g[24, 12] = -1; g[25, 12] = -1
        g = add_closed_outline(g, preserve_gap_cells=[(4, 11), (23, 12), (24, 12), (25, 12), (26, 12)])
        g[24, 12] = -1; g[25, 12] = -1; g[26, 12] = -1

    elif idx == 5: # IronHands: Cylindrical riveted helm + electric blue bionic optic + silver piston legs
        g[6, 11] = 2; g[6, 12] = 3; g[6, 13] = 5; g[6, 14] = 4
        g[7, 11] = 1; g[7, 12] = 5; g[7, 13] = 7; g[7, 14] = 8; g[7, 15] = 7
        g[8, 11] = 1; g[8, 12] = 4; g[8, 13] = 0; g[8, 14] = 5; g[8, 15] = 4
        g[23, 12] = -1; g[24, 12] = -1; g[25, 12] = -1
        g = add_closed_outline(g, preserve_gap_cells=[(23, 12), (24, 12), (25, 12), (26, 12)])
        g[24, 12] = -1; g[25, 12] = -1; g[26, 12] = -1

    elif idx == 6: # Ultramarines: Strict 50px height (top outline at ly=2) + gold-ivory crest + glowing fiery visor + white stripe
        # Clear ly=1..2 before placing crest cleanly at ly=3..4 so top outline lands on ly=2 (phys_h = 50px!)
        g[0:3, :] = -1
        g[3, 10] = 7; g[3, 11] = 8; g[3, 12] = 7; g[3, 13] = 8; g[3, 14] = 7
        g[4, 9] = 6; g[4, 10] = 6; g[4, 11] = 6; g[4, 12] = 6; g[4, 13] = 6; g[4, 14] = 5
        g[5, 10] = 2; g[5, 11] = 3; g[5, 12] = 4; g[5, 13] = 3; g[5, 14] = 2
        g[6, 10] = 2; g[6, 11] = 3; g[6, 12] = 0; g[6, 13] = 0; g[6, 14] = 0
        g[7, 10] = 2; g[7, 11] = 0; g[7, 12] = 12; g[7, 13] = 13; g[7, 14] = 12
        g[8, 10] = 1; g[8, 11] = 2; g[8, 12] = 3; g[8, 13] = 2; g[8, 14] = 1
        g[11, 8] = 8; g[12, 8] = 8; g[13, 8] = 8
        g[23, 12] = -1; g[24, 12] = -1; g[25, 12] = -1
        g = add_closed_outline(g, preserve_gap_cells=[(23, 12), (24, 12), (25, 12), (26, 12)])
        g[24, 12] = -1; g[25, 12] = -1; g[26, 12] = -1

    elif idx == 7: # Salamanders: Glowing crown brazier + distinct glowing molten visor + copper jaw grille + furnace chest
        g[0:3, :] = -1
        g[3, 11] = 6; g[3, 12] = 7; g[3, 13] = 6
        g[4, 10] = 5; g[4, 11] = 9; g[4, 12] = 10; g[4, 13] = 9; g[4, 14] = 5
        # Dark green brow separates glowing crown brazier (ly=4) from glowing visor slit (ly=6)!
        g[5, 10] = 2; g[5, 11] = 3; g[5, 12] = 3; g[5, 13] = 2; g[5, 14] = 1
        g[6, 10] = 1; g[6, 11] = 0; g[6, 12] = 9; g[6, 13] = 10; g[6, 14] = 9
        # Dark slit border + hammered copper furnace jaw grille (ly=7..8)
        g[7, 10] = 1; g[7, 11] = 0; g[7, 12] = 0; g[7, 13] = 0; g[7, 14] = 0
        g[8, 10] = 1; g[8, 11] = 5; g[8, 12] = 6; g[8, 13] = 5; g[8, 14] = 6
        # Molten chest furnace grate (ly=13..15)
        g[13, 13] = 6; g[13, 14] = 7; g[13, 15] = 6
        g[14, 13] = 9; g[14, 14] = 10; g[14, 15] = 9
        g[15, 13] = 8; g[15, 14] = 9; g[15, 15] = 8
        g[23, 12] = -1; g[24, 12] = -1; g[25, 12] = -1
        g = add_closed_outline(g, preserve_gap_cells=[(23, 12), (24, 12), (25, 12), (26, 12)])
        g[24, 12] = -1; g[25, 12] = -1; g[26, 12] = -1

    elif idx == 8: # RavenGuard: Sharp hooking conical raven beak + spectral violet eye + silver feathered pauldrons
        g[5, 10] = 1; g[5, 11] = 2; g[5, 12] = 2; g[5, 13] = 2
        g[6, 10] = 2; g[6, 11] = 3; g[6, 12] = 3; g[6, 13] = 5; g[6, 14] = 5; g[6, 15] = 4
        # Spectral violet eye + silver beak ridge + sharp hooked tip at (8,17)
        g[7, 10] = 1; g[7, 11] = 0; g[7, 12] = 8; g[7, 13] = 9; g[7, 14] = 6; g[7, 15] = 6; g[7, 16] = 5; g[7, 17] = -1
        g[8, 10] = 1; g[8, 11] = 2; g[8, 12] = 2; g[8, 13] = 4; g[8, 14] = 5; g[8, 15] = 5; g[8, 16] = 5; g[8, 17] = 6
        # Carve air gap cleanly beneath the beak tip so the raven beak reads in silhouette too!
        g[9, 11] = 1; g[9, 12] = 2; g[9, 13] = 2; g[9, 14] = 1; g[9, 15] = -1; g[9, 16] = -1; g[9, 17] = -1
        g[10, 15] = -1; g[10, 16] = -1; g[10, 17] = -1
        g[23, 12] = -1; g[24, 12] = -1; g[25, 12] = -1
        g = add_closed_outline(g, preserve_gap_cells=[(10, 16), (10, 17), (23, 12), (24, 12), (25, 12), (26, 12)])
        g[24, 12] = -1; g[25, 12] = -1; g[26, 12] = -1

    return g

def render_all():
    metrics = {}
    for idx in range(9):
        g = resample_to_grid(idx)
        g = polish_suit(idx, g)
        pal = np.array(PALETTES[idx]['colors'], dtype=np.uint8)
        GH, GW = g.shape
        grid_rgba = np.zeros((GH, GW, 4), dtype=np.uint8)
        occ = g >= 0
        grid_rgba[occ, :3] = pal[g[occ]]
        grid_rgba[occ, 3] = 255
        phys = np.repeat(np.repeat(grid_rgba, 2, axis=0), 2, axis=1)
        Image.fromarray(phys, 'RGBA').save(f'{BASE}/final/{idx:02d}.png')

        ys, xs = np.where(occ)
        metrics[idx] = {
            'bbox': [int(xs.min()*2), int(ys.min()*2), int((xs.max()+1)*2), int((ys.max()+1)*2)],
            'phys_w': int((xs.max()-xs.min()+1)*2),
            'phys_h': int((ys.max()-ys.min()+1)*2),
            'bottom_y': int(ys.max()*2+1),
            'colors': int(len(np.unique(g[occ]))),
        }
        print(f'final/{idx:02d}.png: bbox={metrics[idx]["bbox"]} size={metrics[idx]["phys_w"]}x{metrics[idx]["phys_h"]} bottom_y={metrics[idx]["bottom_y"]} colors={metrics[idx]["colors"]}')

    # Final review sheets
    W, H = 48, 56
    cell_w, cell_h = W*4 + 24, H*4 + 32
    canvas = Image.new('RGBA', (cell_w*3, cell_h*3), (42, 46, 58, 255))
    draw = ImageDraw.Draw(canvas)
    for i in range(9):
        r, c = divmod(i, 3)
        ox, oy = c*cell_w + 12, r*cell_h + 16
        draw.rectangle([ox, oy, ox+W*4-1, oy+H*4-1], fill=(56, 62, 78, 255))
        draw.line([(ox, oy+54*4), (ox+W*4-1, oy+54*4)], fill=(90, 210, 120, 180), width=1)
        draw.line([(ox, oy+34*4), (ox+W*4-1, oy+34*4)], fill=(255, 200, 80, 110), width=1)
        draw.line([(ox, oy+20*4), (ox+W*4-1, oy+20*4)], fill=(100, 200, 255, 110), width=1)
        im = Image.open(f'{BASE}/final/{i:02d}.png').convert('RGBA')
        canvas.alpha_composite(im.resize((W*4, H*4), Image.NEAREST), (ox, oy))
        draw.text((ox+4, oy+2), f'{i:02d}', fill=(220, 226, 240, 255))
    canvas.save(f'{BASE}/checks/final-4x.png')

    # 1x lineup over both dark slate and Terraria daytime sky-grass band!
    strip1x = Image.new('RGBA', (9*(W+8)+16, H*2 + 40), (48, 54, 68, 255))
    d1 = ImageDraw.Draw(strip1x)
    # Row 1: dark slate
    d1.line([(0, 12+54), (strip1x.width, 12+54)], fill=(90, 210, 120, 180), width=1)
    # Row 2: daytime sky + Terraria grass floor
    y2 = H + 26
    d1.rectangle([0, y2, strip1x.width, y2+54], fill=(134, 178, 226, 255))
    d1.rectangle([0, y2+54, strip1x.width, y2+56], fill=(42, 188, 67, 255))
    d1.rectangle([0, y2+56, strip1x.width, strip1x.height], fill=(97, 69, 49, 255))
    for i in range(9):
        im = Image.open(f'{BASE}/final/{i:02d}.png').convert('RGBA')
        strip1x.alpha_composite(im, (8 + i*(W+8), 12))
        strip1x.alpha_composite(im, (8 + i*(W+8), y2))
    strip1x.save(f'{BASE}/checks/final-1x.png')

    # Silhouette 3x3 at 3x
    scw, sch = W*3 + 16, H*3 + 16
    sil = Image.new('RGBA', (scw*3, sch*3), (186, 182, 206, 255))
    for i in range(9):
        r, c = divmod(i, 3)
        im = Image.open(f'{BASE}/final/{i:02d}.png').convert('RGBA')
        arr = np.array(im)
        sarr = np.zeros_like(arr)
        sarr[arr[:,:,3] > 0] = [20, 22, 34, 255]
        sil.alpha_composite(Image.fromarray(sarr, 'RGBA').resize((W*3, H*3), Image.NEAREST), (c*scw+8, r*sch+8))
    sil.save(f'{BASE}/checks/final-silhouette.png')

render_all()
