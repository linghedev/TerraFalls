"""Exercise a release candidate with isolated tML jobs. No client shares a save or runs in parallel."""
from __future__ import annotations

import argparse
import hashlib
import json
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile
import time

from world import ROOT, generate
from run import REQUIRED_FIXTURE_FILES, validate_fixture_path

HERE = ROOT / "tools/ascension"
OBJ = ROOT / "obj"
SIZES = {1: "Blackbell-171", 2: "Furnace-442", 3: "Belltower-900"}
# Ordinals in the manifest are independent of turn-local command IDs or paths.
COMMON = ("Orders", "Practice", "Sites", "Envoys", "Trials", "Arms", "Veterans",
          "Growth", "Events", "Convoy", "Champions", "Divine", "Loadout")
VARIANTS = {
    "AtlasEN": ("UI", 1, "--lang en-US --width 1920 --height 1080 --scale 1.25"),
    "CompactZH": ("UI", 1, "--width 800 --height 600 --reduced"),
    "CompactEN": ("UI", 1, "--lang en-US --width 800 --height 600 --reduced"),
    "World": ("World", 1, ""),
    "Reload": ("Reload", None, ""),
    "Medium": ("World", 2, ""),
    "Large": ("World", 3, ""),
    "Retrofit": ("Retrofit", 0, ""),
    "Upgrade": ("Upgrade", 0, ""),
    "Revisit": ("Revisit", None, ""),
    "EarlyWorld": ("Retrofit", -1, ""),
    "FrameDefault": ("Divine", 1, "--no-stills"),
    "FrameReduced": ("Divine", 1, "--no-stills --reduced"),
    "Wide": ("Divine", 1, "--width 1920 --height 1080 --lang en-US"),
    "SurvivalWide": ("Survival", 1, "--width 1920 --height 1080"),
    "Collision": ("Collision", 1, ""),
    "Clash": ("Clash", 1, ""),
    "HudAim": ("HudAim", 1, ""),
}
EXTRA = ("Survival", "SurvivalWide")
FRONT = ("atlasduo", "domainduo", "reliefduo", "all", "combat", "outdoors", "sustained")
COMPAT = {
    "wrath": ("wrathcheck", "--suite all --p2-lang en-US --fixture"),
    "night": ("wrathcheck", "--suite single --lang en-US --night --reduced --fixture"),
    "oath": ("oathcheck", "--suite all --p2-lang en-US --fixture"),
    "oath_en": ("oathcheck", "--suite single --lang en-US --fixture"),
    "matrix": ("oathmatrix", "--timeout 600 --fixture"),
    "legacy": ("legacycheck", ""),
    "keys": ("keycheck", ""),
    "legions": ("doctrinecheck", "--with-night"),
    "mastery": ("masterycheck", "--fixture"),
}
DEFAULT = ("AtlasEN", "CompactZH", "CompactEN", "World", "Reload", "Medium", "Large", "Retrofit", "EarlyWorld",
           "Upgrade", "Revisit", *COMMON, "Collision", "Clash", "HudAim", "FrameDefault", "FrameReduced", "Wide", *FRONT)


def sha(path):
    return hashlib.sha256(Path(path).read_bytes()).hexdigest()


def read(path):
    return json.loads(Path(path).read_text(encoding="utf-8"))


def private(path, prefix):
    path = Path(path).resolve(strict=True)
    if not path.relative_to(OBJ.resolve()).parts[0].startswith(prefix):
        raise ValueError(f"Expected {prefix} workspace inside obj")
    return path


def validate_field(field, digest, size):
    field = private(field, "atlasfield-")
    meta = read(field.parent / "result.json")
    if (field.name != "save" or meta["version"] != digest or meta["size"] != size
            or meta["code"] or meta["log"]["error_count"]):
        raise ValueError("Expected a clean world from this build and size")
    for ext in (".wld", ".twld"):
        f = field / "Worlds" / ("WrathField" + ext)
        if not f.is_file() or f.is_symlink():
            raise ValueError(f"Unsafe or missing field file {f.name}")
    return field


def new_mp_fixture(source, field):
    out = Path(tempfile.mkdtemp(prefix="frontcheck-atlas-", dir=OBJ)) / "fixture"
    for rel in REQUIRED_FIXTURE_FILES:
        destination = out / rel
        destination.parent.mkdir(parents=True, exist_ok=True)
        root = field if rel.startswith("Worlds/") else source
        if (root / rel).is_symlink():
            raise ValueError("No links in fixtures")
        shutil.copy2(root / rel, destination)
    return validate_fixture_path(str(out))


def run():
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("mod", type=Path)
    p.add_argument("--source", required=True, help="FrontCheck/WrathCheck fixture in obj/")
    p.add_argument("--probe", type=Path, help="Existing AtlasCheck.tmod in an atlascheck-* workspace")
    p.add_argument("--field", action="append", default=[], type=Path, help="Reuse an atlasfield-*/save")
    p.add_argument("--legacy", type=Path, default=ROOT / "dist/v1.2.0/Warhammer40kMod.tmod")
    p.add_argument("--old-field", type=Path)
    p.add_argument("--cases", nargs="+", choices=(*DEFAULT, *COMPAT, *EXTRA), default=DEFAULT)
    opt = p.parse_args()
    mod = opt.mod.resolve(strict=True)
    if mod.name != "Warhammer40kMod.tmod":
        p.error("Expected Warhammer40kMod.tmod")
    digest = sha(mod)
    fixture = validate_fixture_path(opt.source)
    if len(set(opt.cases)) != len(opt.cases):
        p.error("Specify each case once")
    depends = {"Reload": "World", "Revisit": "Upgrade"}
    for second, first in depends.items():
        if second in opt.cases and (first not in opt.cases or opt.cases.index(first) > opt.cases.index(second)):
            p.error(f"Run {first} before {second}")
    manifest = {"sha256": digest, "fields": {}, "runs": {}}
    out = Path(tempfile.mkdtemp(prefix="atlas-matrix-", dir=OBJ))
    print(out, flush=True)

    def checkpoint():
        temp = out / "jobs.tmp"
        temp.write_text(json.dumps(manifest, indent=2) + "\n")
        temp.replace(out / "jobs.json")

    def execute(name, script, args):
        log = out / (name + ".log")
        start = time.monotonic()
        cmd = [sys.executable, "-B", str(script), *map(str, args)]
        print(f"Start {name}", flush=True)
        with log.open("w") as f:
            result = subprocess.run(cmd, stdout=f, stderr=subprocess.STDOUT, cwd=ROOT)
        lines = log.read_text(errors="replace").splitlines()
        first = lines[0].split("] Isolated workspace: ")[-1] if lines else ""
        job = Path(first)
        prefix = COMPAT[name][0] + "-" if name in COMPAT else "frontcheck-" if name in FRONT else "atlascheck-"
        valid = job.is_dir() and job.parent == OBJ and job.name.startswith(prefix) and not job.is_symlink()
        ok = valid and result.returncode == 0
        elapsed = round(time.monotonic() - start, 1)
        manifest["runs"][name] = dict(job=job.name if valid else None, passed=ok, seconds=elapsed)
        checkpoint()
        print(f"{'PASS' if ok else 'FAIL'} {name} {elapsed}s {job.name if valid else log}", flush=True)
        if not ok:
            print("\n".join(lines[-6:])[-740:], flush=True)
        return job if ok else None

    if opt.probe:
        probe = private(opt.probe, "atlascheck-")
        if probe.name != "AtlasCheck.tmod":
            p.error("Invalid probe")
    else:
        built = execute("Build", HERE / "run.py", ["Build", mod])
        if not built:
            return 1
        probe = built / "save/Mods/AtlasCheck.tmod"
    manifest["probe_sha256"] = sha(probe)
    fields = {}
    for f in opt.field:
        f = private(f, "atlasfield-")
        size = read(f.parent / "result.json")["size"]
        fields[size] = validate_field(f, digest, size)
    needed = {VARIANTS.get(c, (c, 1, ""))[1] for c in opt.cases if c not in COMPAT and c not in FRONT[3:]}
    for size in SIZES:
        if size in needed and size not in fields:
            fields[size] = validate_field(generate(mod, size, SIZES[size]), digest, size)
    if 0 in needed:
        old = opt.old_field or generate(opt.legacy, 1, "Vigil-120")
        fields[0] = validate_field(old, sha(opt.legacy), 1)
    fields[-1] = fixture
    manifest["fields"] = {str(k): f.parent.name for k, f in fields.items()}
    checkpoint()
    before = {f: sha(f) for d in fields.values() for f in d.glob("*/*")
              if f.suffix in (".plr", ".tplr", ".wld", ".twld")}
    multiplayer = None
    for name in opt.cases:
        if sha(mod) != digest or sha(probe) != manifest["probe_sha256"]:
            raise ValueError("Test target changed during the run")
        if name in COMPAT:
            suite, extra = COMPAT[name]
            args = ["--tmod", mod, *extra.split()]
            if args[-1] == "--fixture":
                args.append(fixture)
            execute(name, ROOT / "tools" / suite / "run.py", args)
        elif name in FRONT:
            if name in ("atlasduo", "domainduo", "reliefduo"):
                multiplayer = multiplayer or new_mp_fixture(fixture, fields[1])
                source = multiplayer
            else:
                source = fixture
            args = ["--suite", name, "--tmod", mod, "--expected-sha256", digest, "--fixture", source,
                    "--lang", "zh-Hans", "--p2-lang", "en-US", "--timeout-single", "1400", "--timeout-duo", "1200"]
            if name == "all":
                args.append("--with-cold")
            execute(name, ROOT / "tools/frontcheck/run.py", args)
        else:
            mode, size, switches = VARIANTS.get(name, (name, 1, ""))
            source = fixture
            if name in depends:
                previous = manifest["runs"][depends[name]]
                if not previous["passed"]:
                    manifest["runs"][name] = dict(job=None, passed=False, seconds=0)
                    checkpoint()
                    continue
                field = source = OBJ / previous["job"] / "save"
            else:
                field = fields[size]
            job = execute(name, HERE / "run.py", [mode, mod, "--probe", probe, "--source", source, "--field", field,
                                                   "--timeout", "3400", *switches.split()])
            if job and name == "Revisit":
                def signature(run):
                    events = (run / "events.jsonl").read_text().splitlines()
                    return [e["details"] for e in map(json.loads,events) if e["name"]=="upgrade_signature"]
                one, two = signature(source.parent), signature(job)
                matched = len(one)==1 and one==two
                manifest["runs"][name].update(passed=matched, saved_state_matched=matched)
                print("Reopened world matches upgraded copy:", matched, flush=True)
                checkpoint()
    manifest["fixtures_unchanged"] = all(sha(f) == data for f, data in before.items())
    manifest["passed"] = manifest["fixtures_unchanged"] and all(v["passed"] for v in manifest["runs"].values())
    checkpoint()
    return 0 if manifest["passed"] else 1


if __name__ == "__main__":
    raise SystemExit(run())
