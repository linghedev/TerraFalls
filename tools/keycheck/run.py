#!/usr/bin/env python3
"""
Isolated live QA harness for Warhammer40kMod keybinding states.

Strictly operates inside obj/keycheck-*.
- Never modifies official source code, other scripts, or user saves/Mods.
- Never installs globally, never controls OS/desktop input, never records audio/video.
- Supports --tmod <path> (prebuilt Warhammer40kMod.tmod) or --source <dir>.
- Verifies:
  1. clean_tristate: brand-new save (no input profiles.json) -> default G/K/V/O ->
     rebind (keyboard F/H/B/P, mouse Mouse3, gamepad RightShoulder; old defaults blocked) ->
     explicit clear (localized 未绑定/Unbound; defaults & old keys blocked; gamepad still works) ->
     Reset to Default (G/K/V/O restored, single-toggle) -> no input profiles.json mutation.
  2. mixed_json: pre-seeded input profiles.json with explicit [], custom ["J"], ["None"],
     and omitted key (untouched fallback).
"""
from __future__ import annotations

import argparse
import json
import os
import secrets
import shutil
import socket
import subprocess
import sys
import threading
import time
from datetime import datetime, timezone
from pathlib import Path

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from build_local import MOD, ROOT, Runtime, sha, workspace

PROBE_DIR = Path(__file__).resolve().parent / "KeyCheck"
PROBE_MOD = "KeyCheck"
WORLD_NAME = "KeyField"
WORLD_SEED = "1.1.1.40401"

BENIGN_WARN_PATTERNS = (
    "D32S8",
    "DepthFormat",
)

ERROR_PATTERNS = (
    "/ERROR]",
    "/FATAL]",
    "Unhandled Exception",
    "System.NullReferenceException",
    "System.InvalidOperationException",
    "System.Collections.Generic.KeyNotFoundException",
    "KeyNotFoundException",
    "System.IO.EndOfStreamException",
    "MissingResourceException",
    "tModLoader.Exceptions",
)


def free_port() -> int:
    with socket.socket(socket.AF_INET, socket.SOCK_STREAM) as s:
        s.bind(("127.0.0.1", 0))
        return int(s.getsockname()[1])


def make_config(lang: str) -> dict:
    return {
        "DisplayWidth": 1280,
        "DisplayHeight": 720,
        "Fullscreen": False,
        "WindowMaximized": False,
        "WindowBorderless": False,
        "VolumeSound": 0,
        "VolumeAmbient": 0,
        "VolumeMusic": 0,
        "MapEnabled": False,
        "AutoSave": False,
        "AutoPause": False,
        "ThrottleWhenInactive": False,
        "CloudSavingDefault": False,
        "Language": lang,
        "LastLaunchedVersion": 279,
        "LastLaunchedTModLoaderVersion": "2026.10.3.1",
    }


def make_mixed_input_profiles() -> dict:
    return {
        "Selected Profile": "Custom",
        "Custom": {
            "Last Launched Version": 279,
            "Mouse And Keyboard": {
                "MouseLeft": ["Mouse1"],
                "MouseRight": ["Mouse2"],
                "Inventory": ["Escape"],
                "Warhammer40kMod/LegionArt": [],
                "Warhammer40kMod/LegionCodex": ["J"],
                "Warhammer40kMod/Eject": ["None"],
                "Warhammer40kMod/PowerParry": ["U"],
                "Warhammer40kMod/VectorEvade": [],
                # Warhammer40kMod/DebugPanel intentionally omitted -> should fallback to O
            },
        },
    }


def safe_stop_child(proc: subprocess.Popen, expected_save: Path, timeout: float = 12.0) -> None:
    if proc.poll() is not None:
        return
    try:
        cmd = subprocess.check_output(["ps", "-p", str(proc.pid), "-o", "command="], text=True)
    except Exception:
        return
    marker = f"-tmlsavedirectory {expected_save}"
    if marker not in cmd:
        print(f"[WARN] Refusing to stop PID {proc.pid}: command mismatch", file=sys.stderr)
        return
    proc.terminate()
    try:
        proc.wait(timeout=timeout)
    except subprocess.TimeoutExpired:
        proc.kill()
        proc.wait(timeout=10)


def audit_log(log_path: Path, role: str) -> dict:
    if not log_path.is_file():
        return {"role": role, "exists": False, "error_count": 1, "errors": [f"Missing log {log_path}"], "warnings": [], "benign_warnings": 0}
    text = log_path.read_text(encoding="utf-8", errors="replace")
    errors = []
    warnings = []
    benign = 0
    for line in text.splitlines():
        if any(pat in line for pat in ERROR_PATTERNS):
            errors.append(line.strip())
        elif "/WARN]" in line:
            if any(b in line for b in BENIGN_WARN_PATTERNS):
                benign += 1
            else:
                warnings.append(line.strip())
    return {
        "role": role,
        "exists": True,
        "log": str(log_path),
        "error_count": len(errors),
        "errors": errors[:30],
        "warning_count": len(warnings),
        "warnings": warnings[:20],
        "benign_warnings": benign,
    }


def ensure_tmod(runtime: Runtime, job: Path, tmod_arg: str | None, source_arg: str | None) -> tuple[Path, str]:
    if tmod_arg and source_arg:
        raise SystemExit("Pass either --tmod or --source, not both.")
    if tmod_arg:
        src = Path(tmod_arg).expanduser().resolve()
        if not src.is_file() or src.name != f"{MOD}.tmod":
            raise SystemExit(f"Expected {MOD}.tmod file: {src}")
        target = job / "artifacts" / f"{MOD}.tmod"
        target.parent.mkdir(parents=True, exist_ok=True)
        shutil.copyfile(src, target)
        return target, f"tmod:{src}"
    src_dir = Path(source_arg or (ROOT / MOD)).expanduser().resolve()
    if not (src_dir / "build.txt").is_file():
        raise SystemExit(f"Expected mod source directory with build.txt: {src_dir}")
    print(f"[keycheck] Building {MOD} in isolation from {src_dir}", flush=True)
    pkg = runtime.build(src_dir, job / "build_mod" / "save")
    target = job / "artifacts" / f"{MOD}.tmod"
    target.parent.mkdir(parents=True, exist_ok=True)
    shutil.copyfile(pkg, target)
    return target, f"source:{src_dir}"


def build_probe_tmod(runtime: Runtime, job: Path, mod_tmod: Path) -> Path:
    build_save = job / "build_probe" / "save"
    mods = build_save / "Mods"
    mods.mkdir(parents=True, exist_ok=True)
    shutil.copyfile(mod_tmod, mods / f"{MOD}.tmod")
    (mods / "enabled.json").write_text(json.dumps([MOD]), encoding="utf-8")
    print(f"[keycheck] Building isolated probe {PROBE_MOD}", flush=True)
    pkg = runtime.build(PROBE_DIR, build_save)
    target = job / "artifacts" / f"{PROBE_MOD}.tmod"
    shutil.copyfile(pkg, target)
    return target


def prepare_fixture(runtime: Runtime, job: Path, mod_tmod: Path, probe_tmod: Path, ticket: str, lang: str) -> Path:
    fixture = job / "fixture"
    (fixture / "Worlds").mkdir(parents=True, exist_ok=True)
    (fixture / "Players").mkdir(parents=True, exist_ok=True)

    wg_save = job / "worldgen" / "save"
    (wg_save / "Mods").mkdir(parents=True, exist_ok=True)
    (wg_save / "Worlds").mkdir(parents=True, exist_ok=True)
    shutil.copyfile(mod_tmod, wg_save / "Mods" / f"{MOD}.tmod")
    (wg_save / "Mods" / "enabled.json").write_text(json.dumps([MOD]), encoding="utf-8")
    world = wg_save / "Worlds" / f"{WORLD_NAME}.wld"
    port = str(free_port())
    args = runtime.args(
        wg_save, "-server", "-nosteam", "-noupnp",
        "-ip", "127.0.0.1", "-port", port, "-maxplayers", "2",
        "-world", str(world), "-autocreate", "1",
        "-worldname", WORLD_NAME, "-seed", WORLD_SEED,
    )
    wg_log = job / "worldgen" / "server.log"
    ready = threading.Event()
    print(f"[keycheck] Generating isolated world {WORLD_NAME} (port {port})", flush=True)
    with wg_log.open("w", encoding="utf-8") as out, subprocess.Popen(
        args, cwd=runtime.home, env=runtime.env,
        stdout=subprocess.PIPE, stderr=subprocess.STDOUT,
        stdin=subprocess.PIPE, text=True, errors="replace"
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
            safe_stop_child(server, wg_save)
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
    (prep_save / "config.json").write_text(json.dumps(make_config(lang), indent=2), encoding="utf-8")

    env = runtime.env | {
        "SteamAppId": "1281930",
        "KEYCHECK_JOB_DIR": str(job),
        "KEYCHECK_RUN_DIR": str(prep_run),
        "KEYCHECK_KEY": ticket,
        "KEYCHECK_MODE": "prep_players",
        "KEYCHECK_LANG": lang,
    }
    prep_log = prep_run / "client.log"
    print("[keycheck] Creating isolated local player KeyTester", flush=True)
    with prep_log.open("w", encoding="utf-8") as out:
        res = subprocess.run(runtime.args(prep_save), cwd=runtime.home, env=env,
                             stdout=out, stderr=subprocess.STDOUT, timeout=150)
    prep_verdict = prep_run / "result.json"
    if res.returncode != 0 or not prep_verdict.is_file() or not json.loads(prep_verdict.read_text()).get("passed"):
        raise SystemExit(f"Player fixture creation failed. See {prep_run}")

    for ext in (".plr", ".tplr"):
        src = prep_save / "Players" / ("KeyTester" + ext)
        if not src.is_file():
            raise SystemExit(f"Missing generated player file: {src}")
        shutil.copy2(src, fixture / "Players" / src.name)

    return fixture


def validate_fixture_path(raw: str) -> Path:
    p = Path(raw).expanduser().resolve()
    obj_root = (ROOT / "obj").resolve()
    if obj_root not in p.parents:
        raise SystemExit(f"--fixture must be inside {obj_root}/keycheck-*")
    rel_top = p.relative_to(obj_root).parts[0]
    if not rel_top.startswith("keycheck-"):
        raise SystemExit(f"--fixture must be inside obj/keycheck-*, got: {p}")
    for req in (f"Worlds/{WORLD_NAME}.wld", f"Worlds/{WORLD_NAME}.twld", "Players/KeyTester.plr"):
        if not (p / req).is_file():
            raise SystemExit(f"Incomplete fixture ({req} missing): {p}")
    return p


def run_case(runtime: Runtime, job: Path, mod_tmod: Path, probe_tmod: Path, fixture: Path,
             ticket: str, lang: str, mode: str, preseed_profiles: dict | None = None) -> dict:
    run_dir = job / mode
    save = run_dir / "save"
    for d in ("Mods", "Players", "Worlds"):
        (save / d).mkdir(parents=True, exist_ok=True)
    shutil.copyfile(mod_tmod, save / "Mods" / f"{MOD}.tmod")
    shutil.copyfile(probe_tmod, save / "Mods" / f"{PROBE_MOD}.tmod")
    (save / "Mods" / "enabled.json").write_text(json.dumps([MOD, PROBE_MOD]), encoding="utf-8")
    (save / "config.json").write_text(json.dumps(make_config(lang), indent=2), encoding="utf-8")
    if preseed_profiles is not None:
        (save / "input profiles.json").write_text(json.dumps(preseed_profiles, indent=2), encoding="utf-8")
    for ext in (".plr", ".tplr"):
        shutil.copy2(fixture / "Players" / ("KeyTester" + ext), save / "Players" / ("KeyTester" + ext))
    for ext in (".wld", ".twld"):
        shutil.copy2(fixture / "Worlds" / (WORLD_NAME + ext), save / "Worlds" / (WORLD_NAME + ext))

    env = runtime.env | {
        "SteamAppId": "1281930",
        "KEYCHECK_JOB_DIR": str(job),
        "KEYCHECK_RUN_DIR": str(run_dir),
        "KEYCHECK_KEY": ticket,
        "KEYCHECK_MODE": mode,
        "KEYCHECK_LANG": lang,
    }
    log_file = run_dir / "client.log"
    print(f"[keycheck] Running case {mode} (lang={lang})", flush=True)
    with log_file.open("w", encoding="utf-8") as out:
        proc = subprocess.run(runtime.args(save), cwd=runtime.home, env=env,
                              stdout=out, stderr=subprocess.STDOUT, timeout=240)

    log_audit = audit_log(log_file, mode)
    verdict_path = run_dir / "result.json"
    verdict = json.loads(verdict_path.read_text(encoding="utf-8")) if verdict_path.is_file() else {"passed": False, "reason": "Missing result.json"}
    passed = proc.returncode == 0 and bool(verdict.get("passed")) and log_audit["error_count"] == 0
    print(f"[keycheck] {mode} => {'PASS' if passed else 'FAIL'} (checks={verdict.get('summary')}, stills={len(verdict.get('stills', []))}, errors={log_audit['error_count']})", flush=True)
    return {
        "mode": mode,
        "passed": passed,
        "returncode": proc.returncode,
        "verdict": verdict,
        "log_audit": log_audit,
    }


def main() -> None:
    parser = argparse.ArgumentParser(description="Isolated Warhammer40kMod keybind QA runner (obj/keycheck-*)")
    parser.add_argument("--tmod", help="Path to prebuilt Warhammer40kMod.tmod")
    parser.add_argument("--source", help="Path to Warhammer40kMod source directory")
    parser.add_argument("--lang", choices=("zh-Hans", "en-US"), default="zh-Hans")
    parser.add_argument("--fixture", help="Reuse an existing isolated fixture under obj/keycheck-*/fixture")
    args = parser.parse_args()

    job = workspace("keycheck")
    print(f"[keycheck] Isolated workspace: {job}", flush=True)
    runtime = Runtime(job)
    ticket = secrets.token_hex(20)
    (job / "ticket").write_text(ticket, encoding="ascii")

    mod_tmod, mod_origin = ensure_tmod(runtime, job, args.tmod, args.source)
    probe_tmod = build_probe_tmod(runtime, job, mod_tmod)

    if args.fixture:
        fixture = validate_fixture_path(args.fixture)
    else:
        fixture = prepare_fixture(runtime, job, mod_tmod, probe_tmod, ticket, args.lang)

    cases = {
        "clean_tristate": run_case(runtime, job, mod_tmod, probe_tmod, fixture, ticket, args.lang, "clean_tristate"),
        "mixed_json": run_case(runtime, job, mod_tmod, probe_tmod, fixture, ticket, args.lang, "mixed_json", preseed_profiles=make_mixed_input_profiles()),
    }
    all_passed = all(c["passed"] for c in cases.values())
    summary = {
        "timestamp_utc": datetime.now(timezone.utc).isoformat(),
        "job_dir": str(job),
        "target_origin": mod_origin,
        "target_sha256": sha(mod_tmod),
        "probe_sha256": sha(probe_tmod),
        "language": args.lang,
        "fixture_dir": str(fixture),
        "passed": all_passed,
        "cases": cases,
    }
    (job / "summary.json").write_text(json.dumps(summary, indent=2) + "\n", encoding="utf-8")
    print(json.dumps({"passed": all_passed, "job_dir": str(job), "summary": str(job / "summary.json")}, indent=2))
    if not all_passed:
        raise SystemExit(1)


if __name__ == "__main__":
    main()
