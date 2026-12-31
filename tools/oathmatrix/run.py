#!/usr/bin/env python3
"""
Isolated singleplayer 24-Legion Oath Matrix QA runner (obj/oathmatrix-*).

Reuses common runtime/log/tmod helpers from tools/build_local.py and
tools/oathcheck/run.py without copying other runners or any large assets/saves.
Example:
  python3 -B tools/oathmatrix/run.py --tmod <Warhammer40kMod.tmod> --fixture obj/wrathcheck-hec51z4s/fixture
"""
from __future__ import annotations

import argparse
import importlib.util
import json
import secrets
import shutil
import subprocess
import sys
import threading
from datetime import datetime, timezone
from pathlib import Path

sys.dont_write_bytecode = True
TOOLS_DIR = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(TOOLS_DIR))
from build_local import MOD, ROOT, Runtime, sha, workspace


def _load_oathcheck_common():
    path = TOOLS_DIR / "oathcheck" / "run.py"
    spec = importlib.util.spec_from_file_location("oathcheck_common", path)
    if spec is None or spec.loader is None:
        raise SystemExit(f"Failed to load shared helpers from {path}")
    mod = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(mod)
    return mod


COMMON = _load_oathcheck_common()
WORLD_NAME = COMMON.WORLD_NAME
WORLD_SEED = COMMON.WORLD_SEED

PROBE_DIR = Path(__file__).resolve().parent / "OathMatrix"
PROBE_MOD = "OathMatrix"
ALLOWED_FIXTURE_PREFIXES = ("wrathcheck-", "oathcheck-", "frontcheck-", "oathmatrix-")
REQUIRED_SINGLE_FIXTURE_FILES = (
    f"Worlds/{WORLD_NAME}.wld",
    f"Worlds/{WORLD_NAME}.twld",
    "Players/Vanguard.plr",
    "Players/Vanguard.tplr",
)


def is_valid_single_fixture(p: Path) -> bool:
    if not p.is_dir() or p.is_symlink():
        return False
    return all((p / rel).is_file() for rel in REQUIRED_SINGLE_FIXTURE_FILES)


def snapshot_fixture(p: Path) -> dict[str, str]:
    return {rel: sha(p / rel) for rel in REQUIRED_SINGLE_FIXTURE_FILES}


def validate_fixture_path(raw: str) -> Path:
    p = Path(raw).expanduser().resolve()
    obj_root = (ROOT / "obj").resolve()
    if obj_root not in p.parents:
        raise SystemExit(f"--fixture must be inside {obj_root}/<allowed>-*")
    rel_top = p.relative_to(obj_root).parts[0]
    if not rel_top.startswith(ALLOWED_FIXTURE_PREFIXES):
        raise SystemExit(f"--fixture top dir must start with one of {ALLOWED_FIXTURE_PREFIXES}, got: {p}")
    if not is_valid_single_fixture(p):
        raise SystemExit(f"Incomplete singleplayer fixture under {p}; expected {REQUIRED_SINGLE_FIXTURE_FILES}")
    return p


def discover_fixture() -> Path | None:
    obj_root = (ROOT / "obj").resolve()
    if not obj_root.is_dir():
        return None
    candidates: list[Path] = []
    for prefix in ALLOWED_FIXTURE_PREFIXES:
        for cand in obj_root.glob(f"{prefix}*/fixture"):
            if is_valid_single_fixture(cand):
                candidates.append(cand.resolve())
    if not candidates:
        return None
    candidates.sort(key=lambda c: c.stat().st_mtime, reverse=True)
    return candidates[0]


def build_probe_tmod(runtime: Runtime, job: Path, mod_tmod: Path) -> Path:
    build_save = job / "build_probe" / "save"
    mods = build_save / "Mods"
    mods.mkdir(parents=True, exist_ok=True)
    shutil.copyfile(mod_tmod, mods / f"{MOD}.tmod")
    (mods / "enabled.json").write_text(json.dumps([MOD]), encoding="utf-8")
    print(f"[oathmatrix] Building isolated probe {PROBE_MOD}", flush=True)
    pkg = runtime.build(PROBE_DIR, build_save)
    target = job / "artifacts" / f"{PROBE_MOD}.tmod"
    target.parent.mkdir(parents=True, exist_ok=True)
    shutil.copyfile(pkg, target)
    return target


def prepare_fresh_fixture(runtime: Runtime, job: Path, mod_tmod: Path, probe_tmod: Path, ticket: str, lang: str) -> tuple[Path, dict]:
    fixture = job / "fixture"
    (fixture / "Worlds").mkdir(parents=True, exist_ok=True)
    (fixture / "Players").mkdir(parents=True, exist_ok=True)

    wg_save = job / "worldgen" / "save"
    (wg_save / "Mods").mkdir(parents=True, exist_ok=True)
    (wg_save / "Worlds").mkdir(parents=True, exist_ok=True)
    shutil.copyfile(mod_tmod, wg_save / "Mods" / f"{MOD}.tmod")
    (wg_save / "Mods" / "enabled.json").write_text(json.dumps([MOD]), encoding="utf-8")
    world = wg_save / "Worlds" / f"{WORLD_NAME}.wld"
    port = str(COMMON.free_port())
    args = runtime.args(
        wg_save, "-server", "-nosteam", "-noupnp",
        "-ip", "127.0.0.1", "-port", port, "-maxplayers", "1",
        "-world", str(world), "-autocreate", "1",
        "-worldname", WORLD_NAME, "-seed", WORLD_SEED,
    )
    wg_log = job / "worldgen" / "server.log"
    ready = threading.Event()
    print(f"[oathmatrix] Generating isolated world {WORLD_NAME} (port {port})", flush=True)
    with wg_log.open("w", encoding="utf-8") as out, subprocess.Popen(
        args, cwd=runtime.home, env=runtime.env,
        stdout=subprocess.PIPE, stderr=subprocess.STDOUT,
        stdin=subprocess.PIPE, text=True, errors="replace",
    ) as server:
        def watch():
            assert server.stdout is not None
            for line in server.stdout:
                out.write(line)
                if "Server started" in line or "服务器已启动" in line:
                    out.flush()
                    ready.set()
            ready.set()

        t = threading.Thread(target=watch, daemon=True)
        t.start()
        try:
            if not ready.wait(240) or server.poll() is not None:
                raise SystemExit(f"World generation failed. See {wg_log}")
            assert server.stdin is not None
            server.stdin.write("exit\n")
            server.stdin.flush()
            server.wait(60)
        finally:
            COMMON.safe_stop_child(server, wg_save)
            t.join(10)

    if server.returncode != 0 or not world.is_file() or not world.with_suffix(".twld").is_file():
        raise SystemExit(f"World save incomplete. See {wg_log}")

    shutil.copy2(world, fixture / "Worlds" / world.name)
    shutil.copy2(world.with_suffix(".twld"), fixture / "Worlds" / world.with_suffix(".twld").name)

    prep_run = job / "prep_players"
    prep_save = prep_run / "save"
    (prep_save / "Mods").mkdir(parents=True, exist_ok=True)
    shutil.copyfile(mod_tmod, prep_save / "Mods" / f"{MOD}.tmod")
    shutil.copyfile(probe_tmod, prep_save / "Mods" / f"{PROBE_MOD}.tmod")
    (prep_save / "Mods" / "enabled.json").write_text(json.dumps([MOD, PROBE_MOD]), encoding="utf-8")
    (prep_save / "config.json").write_text(json.dumps(COMMON.make_config(lang), indent=2), encoding="utf-8")
    env = runtime.env | {
        "SteamAppId": "1281930",
        "OATHMATRIX_JOB_DIR": str(job),
        "OATHMATRIX_RUN_DIR": str(prep_run),
        "OATHMATRIX_KEY": ticket,
        "OATHMATRIX_MODE": "prep_players",
        "OATHMATRIX_LANG": lang,
    }
    prep_log = prep_run / "client.log"
    print("[oathmatrix] Creating isolated local character Vanguard", flush=True)
    with prep_log.open("w", encoding="utf-8") as out:
        proc = subprocess.Popen(runtime.args(prep_save), cwd=runtime.home, env=env,
                                stdout=out, stderr=subprocess.STDOUT)
        try:
            rc = proc.wait(timeout=150)
        except subprocess.TimeoutExpired:
            COMMON.safe_stop_child(proc, prep_save)
            raise SystemExit(f"Player fixture creation timed out. See {prep_run}")

    prep_verdict = prep_run / "result.json"
    if rc != 0 or not prep_verdict.is_file() or not json.loads(prep_verdict.read_text(encoding="utf-8")).get("passed"):
        raise SystemExit(f"Player fixture creation failed. See {prep_run}")
    for ext in (".plr", ".tplr"):
        src = prep_save / "Players" / ("Vanguard" + ext)
        if not src.is_file():
            raise SystemExit(f"Missing generated player file: {src}")
        shutil.copy2(src, fixture / "Players" / src.name)

    return fixture, {
        "reused": False,
        "fixture_dir": str(fixture),
        "worldgen_log": COMMON.audit_log(wg_log, "worldgen_server"),
        "prep_log": COMMON.audit_log(prep_log, "prep_players_client"),
    }


def run_matrix_suite(
    runtime: Runtime,
    job: Path,
    mod_tmod: Path,
    probe_tmod: Path,
    fixture: Path,
    ticket: str,
    lang: str,
    timeout_s: int,
) -> dict:
    run_dir = job / "matrix"
    save = run_dir / "save"
    for d in ("Mods", "Players", "Worlds"):
        (save / d).mkdir(parents=True, exist_ok=True)
    shutil.copyfile(mod_tmod, save / "Mods" / f"{MOD}.tmod")
    shutil.copyfile(probe_tmod, save / "Mods" / f"{PROBE_MOD}.tmod")
    (save / "Mods" / "enabled.json").write_text(json.dumps([MOD, PROBE_MOD]), encoding="utf-8")
    (save / "config.json").write_text(json.dumps(COMMON.make_config(lang), indent=2), encoding="utf-8")
    for rel in REQUIRED_SINGLE_FIXTURE_FILES:
        shutil.copy2(fixture / rel, save / rel)

    env = runtime.env | {
        "SteamAppId": "1281930",
        "OATHMATRIX_JOB_DIR": str(job),
        "OATHMATRIX_RUN_DIR": str(run_dir),
        "OATHMATRIX_KEY": ticket,
        "OATHMATRIX_MODE": "matrix",
        "OATHMATRIX_LANG": lang,
    }
    log_file = run_dir / "client.log"
    print(f"[oathmatrix] Running singleplayer 24-legion oath matrix (lang={lang}, timeout={timeout_s}s)", flush=True)
    timed_out = False
    returncode = -1
    with log_file.open("w", encoding="utf-8") as out, subprocess.Popen(
        runtime.args(save), cwd=runtime.home, env=env,
        stdout=out, stderr=subprocess.STDOUT,
    ) as proc:
        try:
            returncode = proc.wait(timeout=timeout_s)
        except subprocess.TimeoutExpired:
            timed_out = True
            COMMON.safe_stop_child(proc, save)
            returncode = proc.returncode if proc.returncode is not None else -1

    log_audit = COMMON.audit_log(log_file, "matrix_client")
    verdict_path = run_dir / "result.json"
    verdict = (
        json.loads(verdict_path.read_text(encoding="utf-8"))
        if verdict_path.is_file()
        else {
            "passed": False,
            "reason": f"Timed out after {timeout_s}s before writing result.json" if timed_out else "Missing result.json",
        }
    )
    summary_counts = verdict.get("summary") or {}
    full_coverage = (
        summary_counts.get("legionJudgmentsCovered") == 24
        and summary_counts.get("legionJudgmentsPassed") == 24
        and summary_counts.get("legionTraitsCovered") == 24
        and summary_counts.get("legionTraitsPassed") == 24
    )
    passed = (
        (not timed_out)
        and returncode == 0
        and bool(verdict.get("passed"))
        and full_coverage
        and log_audit["error_count"] == 0
    )
    print(
        f"[oathmatrix] matrix => {'PASS' if passed else 'FAIL'} "
        f"(summary={summary_counts}, errors={log_audit['error_count']})",
        flush=True,
    )
    return {
        "suite": "matrix",
        "passed": passed,
        "timed_out": timed_out,
        "returncode": returncode,
        "language": lang,
        "full_24_coverage": full_coverage,
        "events": str(run_dir / "events.jsonl") if (run_dir / "events.jsonl").is_file() else None,
        "result_json": str(verdict_path) if verdict_path.is_file() else None,
        "verdict": verdict,
        "log_audit": log_audit,
    }


def main() -> None:
    parser = argparse.ArgumentParser(description="Isolated singleplayer 24-legion Oath Matrix QA runner (obj/oathmatrix-*)")
    parser.add_argument("--tmod", help="Path to prebuilt Warhammer40kMod.tmod")
    parser.add_argument("--source", help="Optional Warhammer40kMod source dir (isolated snapshot build via oathcheck helper)")
    parser.add_argument(
        "--fixture",
        default="auto",
        help="Isolated fixture path under obj/(wrathcheck|oathcheck|frontcheck|oathmatrix)-*, 'auto' to reuse newest valid fixture, or 'fresh'",
    )
    parser.add_argument("--lang", choices=("zh-Hans", "en-US"), default="zh-Hans")
    parser.add_argument("--timeout", type=int, default=240, help="Singleplayer timeout in seconds (default: 240)")
    parser.add_argument("--no-merge-loc", action="store_true", help="Skip ThreeFronts JSON localization merge when using --source")
    args = parser.parse_args()

    job = workspace("oathmatrix")
    print(f"[oathmatrix] Isolated workspace: {job}", flush=True)
    runtime = Runtime(job)
    ticket = secrets.token_hex(20)
    (job / "ticket").write_text(ticket, encoding="ascii")

    mod_tmod, mod_origin, build_info = COMMON.ensure_tmod(runtime, job, args.tmod, args.source, merge_loc=not args.no_merge_loc)
    mod_sha = sha(mod_tmod)
    probe_tmod = build_probe_tmod(runtime, job, mod_tmod)
    probe_build_audit = COMMON.audit_log(job / f"build-{PROBE_MOD}.log", "build_probe")

    if args.fixture == "fresh":
        fixture, fixture_info = prepare_fresh_fixture(runtime, job, mod_tmod, probe_tmod, ticket, args.lang)
    elif args.fixture == "auto":
        found = discover_fixture()
        if found is not None:
            fixture = found
            fixture_info = {"reused": True, "auto_discovered": True, "fixture_dir": str(fixture)}
            print(f"[oathmatrix] Reusing isolated fixture: {fixture}", flush=True)
        else:
            fixture, fixture_info = prepare_fresh_fixture(runtime, job, mod_tmod, probe_tmod, ticket, args.lang)
    else:
        fixture = validate_fixture_path(args.fixture)
        fixture_info = {"reused": True, "auto_discovered": False, "fixture_dir": str(fixture)}
        print(f"[oathmatrix] Reusing explicit isolated fixture: {fixture}", flush=True)

    fixture_before = snapshot_fixture(fixture)
    suite = run_matrix_suite(runtime, job, mod_tmod, probe_tmod, fixture, ticket, args.lang, args.timeout)
    fixture_after = snapshot_fixture(fixture)
    fixture_untouched = fixture_before == fixture_after
    fixture_info["sha256_before"] = fixture_before
    fixture_info["sha256_after"] = fixture_after
    fixture_info["untouched"] = fixture_untouched

    passed = bool(suite["passed"]) and fixture_untouched and probe_build_audit["error_count"] == 0
    summary = {
        "timestamp_utc": datetime.now(timezone.utc).isoformat(),
        "job_dir": str(job),
        "target_origin": mod_origin,
        "target_sha256": mod_sha,
        "probe_sha256": sha(probe_tmod),
        "build_info": build_info,
        "probe_build_audit": probe_build_audit,
        "language": args.lang,
        "fixture": fixture_info,
        "passed": passed,
        "matrix": suite,
    }
    summary_path = job / "summary.json"
    summary_path.write_text(json.dumps(summary, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")
    print(f"[oathmatrix] Summary written: {summary_path}", flush=True)
    print(f"[oathmatrix] OVERALL: {'PASS' if passed else 'FAIL'}", flush=True)
    if not passed:
        raise SystemExit(1)


if __name__ == "__main__":
    main()
