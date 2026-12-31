#!/usr/bin/env python3
"""Read-only pixel, atlas, sound and localization checks for Terra Falls."""
from __future__ import annotations
import json
import re
import sys
import wave
from collections import Counter
from pathlib import Path

try:
    from PIL import Image
except ImportError:
    raise SystemExit("This optional asset check needs Pillow. Neither building nor playing requires it.")

ROOT = Path(__file__).resolve().parents[1]
SOURCE = ROOT / "Warhammer40kMod"


def require(ok: bool, message):
    if not ok:
        raise SystemExit(str(message))


def locale(language: str) -> dict:
    """Read the flat/dotted keys and quoted, bare and multiline strings tML writes."""
    path = SOURCE / "Localization" / f"{language}_Mods.Warhammer40kMod.hjson"
    text = path.read_text(encoding="utf-8-sig")
    out = {}

    def insert(key, value):
        require(key not in out, "Duplicate " + key)
        out[key] = value

    def flatten(group, prefix):
        for key, value in group.items():
            if isinstance(value, dict):
                flatten(value, prefix + key + ".")
            else:
                insert(prefix + key, value)

    # Before a localization reload tML also accepts standard JSON.
    if text.lstrip().startswith("{"):
        flatten(json.loads(text), "")
        return out

    stack = []
    lines = iter(row.strip() for row in text.splitlines())
    for line in lines:
        if not line or line.startswith(("//", "#")):
            continue
        if line == "}":
            stack.pop()
            continue
        key, sep, raw = line.partition(":")
        require(sep and re.fullmatch(r"[\w.]+", key), "Unexpected HJSON in " + str(path) + " (" + line + ")")
        value = raw.strip()
        if value == "{":
            stack.append(key)
            continue
        if not value:
            require(next(lines) == "'''", "Expected a block after " + key)
            block = []
            while (row := next(lines)) != "'''":
                block.append(row)
            value = "\n".join(block)
        elif value.startswith('"'):
            value = json.loads(value)
        insert(".".join(stack + [key]), value)
    require(not stack, "Unclosed group in " + language)
    return out


def translations():
    zh, en = locale("zh-Hans"), locale("en-US")
    require(zh.keys() == en.keys(), "Translation gap " + str(zh.keys() ^ en.keys()))
    for key, text in zh.items():
        for s in (text, en[key]):
            require("Mods.Warhammer40kMod." not in s, "Unresolved translation " + key)
            if key.endswith(".DisplayName"):
                require(s.strip(), "Empty display name " + key)
        slots = lambda s: Counter(re.findall(r"\{\d+(?:[^}]*)\}", s))
        require(slots(text) == slots(en[key]), "Translation arguments differ at " + key)
    for trophy in ("VigilPrism", "BroodMortar", "OathGlaive"):
        require(f"Items.{trophy}.DisplayName" in en, "Missing chapter trophy " + trophy)
    for group, count in (("Items", 291), ("NPCs", 57), ("Projectiles", 231), ("Buffs", 68), ("Keybinds", 10)):
        names = [k for k in zh if k.startswith(group + ".") and k.endswith(".DisplayName")]
        require(len(names) == count, (group, len(names), count))
        for k in names:
            if group == "Items":
                require(k.removesuffix("DisplayName")+"Tooltip" in en, "No tooltip for " + k)
            elif group=="NPCs":
                require("Bestiary." + k.split(".")[1] in en, "No bestiary entry for " + k)
    for i in range(34):
        require(f"Items.SealHelm{i:02d}.SetBonus" in zh, f"Missing set bonus {i:02d}")
        for slot in ("Helm", "Body", "Legs"):
            require(f"Items.Seal{slot}{i:02d}.DisplayName" in zh, f"Missing {slot} {i:02d}")
    for i in range(94):
        require(f"Items.SealWeapon{i:02d}.Tooltip" in zh, f"Missing weapon {i:02d}")
    expected = {f"Manual.{side}{i}" for side in ("A","B") for i in range(21)}
    require(not expected.difference(zh), expected.difference(zh))
    print(f"PASS  {len(en)} matched English and Chinese keys, 291 items, 57 NPCs, 231 projectiles, 68 buffs, 10 key bindings.")


def rows(path):
    if path.parent.name == "Apparitions":
        return 8
    if path.as_posix() == "Assets/Arsenal/Regalia.png":
        return 34
    if path.stem in ("ChainswordSawProjectile", "HeavySaw"):
        return 4
    if path.stem == "DropPod":
        return 5
    if path.stem == "ChaosSpaceMarine":
        return 20
    if path.stem.endswith("_Head_Boss") or path.stem in ("ReanimationOrb","BlightBud","MirrorShard"):
        return 1
    if path.parent.name in ("Bosses", "Legions", "Walkers"):
        return 10
    if "NPCs" in path.parts:
        return 4
    return 1


def images(folder):
    atlases = frames = total = 0
    # Keep checking the original collection separately so a new asset cannot
    # conceal a missing legacy texture by leaving the aggregate count unchanged.
    additional = {f"Assets/Arsenal/Items/W{i:03}.png" for i in (*range(94),107,108,109)}
    additional |= {f"Assets/Arsenal/Pieces/A{i:02}_{j}.png" for i in range(34) for j in range(3)}
    additional.add("Assets/Arsenal/Regalia.png")
    sizes = {"VelvetCantor":(160,160), "Broodheart":(208,192), "Refraction":(176,160)}
    additional |= {f"Assets/Apparitions/{name}{suffix}.png" for name in sizes for suffix in ("","_Light")}
    found=set()
    for path in sorted(folder.rglob("*.png")):
        if "bin" in path.parts or "obj" in path.relative_to(folder).parts:
            continue
        with Image.open(path) as raw:
            im = raw.convert("RGBA")
        total += 1
        rel = path.relative_to(folder).as_posix()
        if rel.startswith(("Assets/Arsenal/", "Assets/Apparitions/")):
            found.add(rel)
        w, h = im.size
        r = rows(path.relative_to(folder))
        require(w%2 == 0 and h%(r*2) == 0, "Uneven grid " + str(path))
        for suffix, size in (("Helmet_Head", (40,1120)), ("Greaves_Legs", (40,1120)),
                             ("Breastplate_Body", (360,224)), ("icon_small",(30,30)), ("icon",(80,80))):
            if path.stem.endswith(suffix):
                require(im.size == size, (path, im.size, size))
        px = im.load()
        for y in range(0,h,2):
            for x in range(0,w,2):
                c = px[x,y]
                if c[3] not in (0,255) or not (c==px[x,y+1]==px[x+1,y]==px[x+1,y+1]):
                    raise SystemExit(f"{path.name} mixed pixel at ({x},{y})")
        silhouette = im.getchannel("A")
        mask = path.parent.name == "Apparitions" and path.stem.endswith("_Light")
        if path.parent.name == "Apparitions":
            name = path.stem.removesuffix("_Light")
            require(name in sizes, "Unknown boss texture " + rel)
            tw,th=sizes[name]
            require(im.size == (tw,th*r), ("Unexpected frame size",rel,im.size))
            if mask:
                with Image.open(path.with_name(name+".png")) as body:
                    alpha = body.convert("RGBA").getchannel("A")
                require(all(not p or q for p,q in zip(silhouette.getdata(),alpha.getdata())),
                        ("Light outside sprite", rel))
            else:
                require(len({im.crop((0,i*th,w,(i+1)*th)).tobytes() for i in range(r)})==r,
                        ("Duplicate boss pose",rel))
        elif rel == "Assets/Arsenal/Regalia.png":
            require(im.size == (480,1904), ("Wrong armor atlas size",im.size))
            for y in range(34):
                for x in range(10):
                    require(silhouette.crop((48*x,56*y,48*(x+1),56*(y+1))).getbbox(),
                            ("Empty armor part",y,x))
        for i in range(r):
            # The cantor's mask extinguishes when the body falls.
            if mask and name=="VelvetCantor" and i==7:
                require(not silhouette.crop((0,i*h//r,w,(i+1)*h//r)).getbbox(),"Cantor slit should be dark")
                continue
            require(silhouette.getbbox() and silhouette.crop((0,i*h//r,w,(i+1)*h//r)).getbbox(),
                    (path, "Empty", i))
        if r>1:
            atlases += 1
            frames += r
    require(found==additional, ("Missing or unexpected equipment or boss art",sorted(additional^found)))
    require(total-len(found)==132, ("Expected 132 other PNGs",total-len(found)))
    print(f"PASS  {total} binary-alpha PNGs on the 2px grid. {frames} frames on {atlases} vertical sheets.")


def audio(folder):
    sounds = list((folder / "Assets/Sounds").glob("*.wav"))
    songs = list((folder / "Assets/Music").glob("*.ogg"))
    require(len(sounds)==35 and len(songs)==4, ("Missing audio",len(sounds),len(songs)))
    for sound in sounds:
        with wave.open(str(sound),"rb") as f:
            require(f.getnframes()>0 and f.getsampwidth()==2, "Invalid PCM " + str(sound))
    for song in songs:
        magic = song.read_bytes()[:80]
        require(magic.startswith(b"OggS") and b"vorbis" in magic, "Invalid Ogg " + str(song))
    print(f"PASS  {len(sounds)} PCM effects and {len(songs)} Vorbis tracks.")


if __name__ == "__main__":
    require(len(sys.argv) <= 2, "Usage: python3 tools/check_content.py [asset-directory]")
    source = Path(sys.argv[1]) if len(sys.argv)>1 else SOURCE
    translations()
    images(source)
    audio(source)
