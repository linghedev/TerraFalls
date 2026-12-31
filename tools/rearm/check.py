"""Repack the approved model paintings in an empty temporary directory.
No generation, user directory, tModLoader install, or writes to live mod sources.
"""
from pathlib import Path
import filecmp
import shutil
import subprocess
import sys
import tempfile

from PIL import Image

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
MOD = ROOT / "Warhammer40kMod"


def verify():
    scratch = ROOT / "obj"
    scratch.mkdir(exist_ok=True)
    with tempfile.TemporaryDirectory(dir=scratch, prefix="rearm-proof-") as folder:
        work = Path(folder)
        package = work / "tools/rearm"
        package.mkdir(parents=True)
        for script in ("review", "pack", "suits", "monsters"):
            shutil.copyfile(HERE / f"{script}.py", package / f"{script}.py")
        # Copy the accepted inputs so a future change to a packing script cannot
        # overwrite the original generations. Nothing from the live mod is copied.
        shutil.copytree(ROOT / "art_studies/rearm", work / "art_studies/rearm")
        result = work / MOD.name
        for sub in ("Content/Items/Weapons", "Content/Projectiles", "Common/Ascension"):
            (result / sub).mkdir(parents=True, exist_ok=True)
        for name in ("pack", "suits", "monsters"):
            subprocess.run([sys.executable, "-B", package / f"{name}.py"], check=True, cwd=work)
        files = sorted(p.relative_to(result) for p in result.rglob("*") if p.is_file())
        counts = {key: sum(str(f).startswith(key + "/") for f in files) for key in (
            "Assets/Arsenal/Items", "Content/Items/Weapons", "Content/Projectiles",
            "Assets/Arsenal/Pieces", "Assets/Apparitions")}
        if list(counts.values()) != [97, 13, 2, 102, 6] or len(files) != 222:
            raise ValueError(f"Incomplete artwork output: {counts}, {len(files)} files")
        if not {Path("Common/Ascension/ArmoryAnchors.cs"), Path("Assets/Arsenal/Regalia.png")} <= set(files):
            raise ValueError("Missing armor layers or grip coordinates")
        drift = []
        for rel in files:
            a, b = MOD / rel, result / rel
            if not a.is_file():
                drift.append(rel)
            elif rel.suffix == ".png":
                # Compressor versions can produce different PNG bytes for identical pixels.
                with Image.open(a) as left, Image.open(b) as right:
                    if left.size != right.size or left.convert("RGBA").tobytes() != right.convert("RGBA").tobytes():
                        drift.append(rel)
            elif not filecmp.cmp(a, b, shallow=False):
                drift.append(rel)
        if drift:
            raise ValueError("Artwork differs from accepted batches: " + ", ".join(map(str, drift)))
        print(f"PASS  {len(files) - 1} game textures and the complete grip table reproduced in isolation.")


if __name__ == "__main__":
    verify()
