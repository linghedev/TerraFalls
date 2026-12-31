#!/usr/bin/env python3
"""
Emperor's Wrath (1.1.0 / B) isolated live QA runner.

Strictly operates inside obj/wrathcheck-*. Never installs into user Mods,
never modifies user saves, never records video/audio, never controls OS desktop,
and never terminates processes other than its own verified child handles.
"""
from __future__ import annotations

import argparse
import json
import os
import re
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

PROBE_DIR = Path(__file__).resolve().parent / "WrathCheck"
PROBE_MOD = "WrathCheck"
WORLD_NAME = "WrathField"
WORLD_SEED = "1.1.1.42761"

# Known harmless macOS FNA depth format startup warning (logged at WARN, never ERROR)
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


def safe_stop_child(proc: subprocess.Popen, expected_save: Path, timeout: float = 12.0) -> None:
    """Terminate ONLY our own child process after verifying its -tmlsavedirectory flag."""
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
        return {"role": role, "exists": False, "errors": [f"Missing log {log_path}"], "warnings": [], "benign_warnings": 0}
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


def hash_source_tree(src_dir: Path) -> str:
    import hashlib
    h = hashlib.sha256()
    skip_dirs = {"obj", "bin", ".vs", ".vscode", ".git", "__pycache__"}
    for path in sorted(src_dir.rglob("*")):
        rel = path.relative_to(src_dir)
        if any(part in skip_dirs or part.startswith(".") for part in rel.parts):
            continue
        if path.is_file():
            h.update(rel.as_posix().encode("utf-8"))
            h.update(b"\0")
            h.update(path.read_bytes())
            h.update(b"\0")
    return h.hexdigest()


def copy_source_snapshot(src_dir: Path, dst_dir: Path) -> None:
    skip_dirs = {"obj", "bin", ".vs", ".vscode", ".git", "__pycache__"}
    def _ignore(cur: str, names: list[str]) -> set[str]:
        return {n for n in names if n in skip_dirs or n.startswith(".") or n.endswith((".user", ".tmod", ".log"))}
    shutil.copytree(src_dir, dst_dir, ignore=_ignore)


def maybe_merge_localization_to_copy(snapshot_dir: Path, job: Path) -> dict:
    """If production/EmperorsWrath/*.json has unmerged keys, merge ONLY into our isolated copy."""
    merger = ROOT / "tools" / "wrath" / "merge_localization.py"
    if not merger.is_file():
        return {"checked": False, "merged_to_copy": False, "reason": "merge_localization.py not found"}
    dry = subprocess.run(
        [sys.executable, "-B", str(merger)],
        cwd=ROOT,
        capture_output=True,
        text=True,
        timeout=60,
    )
    out_line = (dry.stdout + "\n" + dry.stderr).strip()
    if dry.returncode != 0:
        raise SystemExit(f"merge_localization.py dry-run failed:\n{out_line}")
    # Check if there are pending additions (+) or updates (~)
    needs_merge = not ("zh: +0 ~0" in out_line and "en: +0 ~0" in out_line)
    if not needs_merge:
        return {"checked": True, "merged_to_copy": False, "dry_run": out_line.splitlines()[-1] if out_line else ""}

    loc_out = job / "loc_merged"
    merge_res = subprocess.run(
        [sys.executable, "-B", str(merger), "--output-dir", str(loc_out)],
        cwd=ROOT,
        capture_output=True,
        text=True,
        timeout=60,
    )
    if merge_res.returncode != 0:
        raise SystemExit(f"merge_localization.py --output-dir failed:\n{merge_res.stdout}\n{merge_res.stderr}")
    copied = []
    for fname in ("zh-Hans_Mods.Warhammer40kMod.hjson", "en-US_Mods.Warhammer40kMod.hjson"):
        src_h = loc_out / fname
        if not src_h.is_file():
            raise SystemExit(f"Expected merged localization file missing: {src_h}")
        shutil.copyfile(src_h, snapshot_dir / "Localization" / fname)
        copied.append(fname)
    print(f"[wrathcheck] Applied unmerged localization to isolated source copy only: {copied}", flush=True)
    return {
        "checked": True,
        "merged_to_copy": True,
        "files": copied,
        "output": (merge_res.stdout or "").strip().splitlines()[-1] if merge_res.stdout else "",
    }


def ensure_tmod(runtime: Runtime, job: Path, tmod_arg: str | None, source_arg: str | None, merge_loc: bool = True) -> tuple[Path, str, dict]:
    if tmod_arg and source_arg:
        raise SystemExit("Pass either --tmod or --source, not both.")
    if tmod_arg:
        src = Path(tmod_arg).expanduser().resolve()
        if not src.is_file() or src.name != f"{MOD}.tmod":
            raise SystemExit(f"Expected {MOD}.tmod file: {src}")
        target = job / "artifacts" / f"{MOD}.tmod"
        target.parent.mkdir(parents=True, exist_ok=True)
        shutil.copyfile(src, target)
        return target, f"tmod:{src}", {"mode": "prebuilt_tmod"}
    src_dir = Path(source_arg or (ROOT / MOD)).expanduser().resolve()
    if not (src_dir / "build.txt").is_file():
        raise SystemExit(f"Expected mod source directory with build.txt: {src_dir}")
    # Snapshot source into job/source_snapshot so concurrent edits never race the build
    snapshot = job / "source_snapshot" / MOD
    copy_source_snapshot(src_dir, snapshot)
    loc_info = {"checked": False, "merged_to_copy": False}
    if merge_loc and src_dir == (ROOT / MOD).resolve():
        loc_info = maybe_merge_localization_to_copy(snapshot, job)
    source_tree_sha = hash_source_tree(snapshot)
    print(f"[wrathcheck] Building {MOD} in isolation from snapshot of {src_dir} (tree={source_tree_sha[:12]})", flush=True)
    build_save = job / "build_mod" / "save"
    pkg = runtime.build(snapshot, build_save)
    target = job / "artifacts" / f"{MOD}.tmod"
    target.parent.mkdir(parents=True, exist_ok=True)
    shutil.copyfile(pkg, target)
    return target, f"source:{src_dir}", {
        "mode": "source_snapshot",
        "snapshot_dir": str(snapshot),
        "source_tree_sha256": source_tree_sha,
        "localization": loc_info,
    }


def build_probe_tmod(runtime: Runtime, job: Path, mod_tmod: Path) -> Path:
    build_save = job / "build_probe" / "save"
    mods = build_save / "Mods"
    mods.mkdir(parents=True, exist_ok=True)
    shutil.copyfile(mod_tmod, mods / f"{MOD}.tmod")
    (mods / "enabled.json").write_text(json.dumps([MOD]), encoding="utf-8")
    print(f"[wrathcheck] Building isolated probe {PROBE_MOD}", flush=True)
    pkg = runtime.build(PROBE_DIR, build_save)
    target = job / "artifacts" / f"{PROBE_MOD}.tmod"
    shutil.copyfile(pkg, target)
    return target


def prepare_fixture(runtime: Runtime, job: Path, mod_tmod: Path, probe_tmod: Path, ticket: str, lang: str) -> tuple[Path, dict]:
    fixture = job / "fixture"
    (fixture / "Worlds").mkdir(parents=True, exist_ok=True)
    (fixture / "Players").mkdir(parents=True, exist_ok=True)

    # 1. Generate clean world with ONLY Warhammer40kMod enabled (no probe mod!)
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
    print(f"[wrathcheck] Generating isolated world {WORLD_NAME} (port {port})", flush=True)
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

    # 2. Create clean isolated local characters Vanguard & VanguardB via menu bootstrap
    prep_run = job / "prep_players"
    prep_save = prep_run / "save"
    (prep_save / "Mods").mkdir(parents=True, exist_ok=True)
    shutil.copyfile(mod_tmod, prep_save / "Mods" / f"{MOD}.tmod")
    shutil.copyfile(probe_tmod, prep_save / "Mods" / f"{PROBE_MOD}.tmod")
    (prep_save / "Mods" / "enabled.json").write_text(json.dumps([MOD, PROBE_MOD]), encoding="utf-8")
    (prep_save / "config.json").write_text(json.dumps(make_config(lang), indent=2), encoding="utf-8")

    env = runtime.env | {
        "SteamAppId": "1281930",
        "WRATH_JOB_DIR": str(job),
        "WRATH_RUN_DIR": str(prep_run),
        "WRATH_KEY": ticket,
        "WRATH_MODE": "prep_players",
        "WRATH_LANG": lang,
    }
    prep_log = prep_run / "client.log"
    print("[wrathcheck] Creating isolated local characters Vanguard & VanguardB", flush=True)
    with prep_log.open("w", encoding="utf-8") as out:
        res = subprocess.run(runtime.args(prep_save), cwd=runtime.home, env=env,
                             stdout=out, stderr=subprocess.STDOUT, timeout=150)
    prep_verdict = prep_run / "result.json"
    if res.returncode != 0 or not prep_verdict.is_file() or not json.loads(prep_verdict.read_text()).get("passed"):
        raise SystemExit(f"Player fixture creation failed. See {prep_run}")

    for name in ("Vanguard", "VanguardB"):
        for ext in (".plr", ".tplr"):
            src = prep_save / "Players" / (name + ext)
            if not src.is_file():
                raise SystemExit(f"Missing generated player file: {src}")
            shutil.copy2(src, fixture / "Players" / src.name)

    return fixture, {
        "fixture_dir": str(fixture),
        "world": f"{WORLD_NAME}.wld",
        "players": ["Vanguard.plr", "VanguardB.plr"],
        "worldgen_log": audit_log(wg_log, "worldgen_server"),
        "prep_log": audit_log(prep_log, "prep_players_client"),
    }


def run_cold_suite(runtime: Runtime, job: Path, mod_tmod: Path, fixture: Path, lang: str) -> dict:
    cold_dir = job / "cold"
    save = cold_dir / "save"
    for d in ("Mods", "Players", "Worlds"):
        (save / d).mkdir(parents=True, exist_ok=True)
    shutil.copyfile(mod_tmod, save / "Mods" / f"{MOD}.tmod")
    (save / "Mods" / "enabled.json").write_text(json.dumps([MOD]), encoding="utf-8")
    (save / "config.json").write_text(json.dumps(make_config(lang), indent=2), encoding="utf-8")
    for ext in (".plr", ".tplr"):
        shutil.copy2(fixture / "Players" / ("Vanguard" + ext), save / "Players" / ("Vanguard" + ext))
    for ext in (".wld", ".twld"):
        shutil.copy2(fixture / "Worlds" / (WORLD_NAME + ext), save / "Worlds" / (WORLD_NAME + ext))

    log_file = cold_dir / "client.log"
    print(f"[wrathcheck] Running cold-start check (mod-only, no test probe, lang={lang})", flush=True)
    start = time.monotonic()
    entered_at = None
    with log_file.open("w", encoding="utf-8") as out, subprocess.Popen(
        runtime.args(save, "-skipselect"),
        cwd=runtime.home,
        env=runtime.env | {"SteamAppId": "1281930"},
        stdout=out,
        stderr=subprocess.STDOUT,
    ) as proc:
        try:
            while time.monotonic() - start < 150 and proc.poll() is None:
                text = log_file.read_text(encoding="utf-8", errors="replace")
                if "] [Terraria]: Entering world with player: Vanguard" in text:
                    if entered_at is None:
                        entered_at = time.monotonic()
                    if time.monotonic() - entered_at >= 10.0:
                        break
                if "/ERROR]" in text or "/FATAL]" in text:
                    break
                time.sleep(0.5)
            stable_sec = round(time.monotonic() - entered_at, 2) if entered_at else 0.0
            alive_on_stop = proc.poll() is None
        finally:
            safe_stop_child(proc, save)

    text = log_file.read_text(encoding="utf-8", errors="replace")
    log_audit = audit_log(log_file, "cold_client")
    mod_loaded = bool(re.search(r"Warhammer40kMod v[0-9.]+", text) or f"Selected {MOD}" in text)
    no_probe = all(tok not in text for tok in (PROBE_MOD, "FieldTest", "TryOnProbe"))
    entered = entered_at is not None and stable_sec >= 10.0
    passed = alive_on_stop and entered and mod_loaded and no_probe and log_audit["error_count"] == 0
    result = {
        "suite": "cold",
        "passed": passed,
        "language": lang,
        "entered_world": entered,
        "stable_seconds": stable_sec,
        "mod_loaded": mod_loaded,
        "no_probe_loaded": no_probe,
        "alive_before_stop": alive_on_stop,
        "log_audit": log_audit,
    }
    (cold_dir / "result.json").write_text(json.dumps(result, indent=2) + "\n", encoding="utf-8")
    print(f"[wrathcheck] cold => {'PASS' if passed else 'FAIL'} (stable={stable_sec}s, errors={log_audit['error_count']})", flush=True)
    return result


def run_single_suite(runtime: Runtime, job: Path, mod_tmod: Path, probe_tmod: Path, fixture: Path, ticket: str, lang: str, night: bool = False, reduced: bool = False) -> dict:
    run_dir = job / "single"
    save = run_dir / "save"
    for d in ("Mods", "Players", "Worlds"):
        (save / d).mkdir(parents=True, exist_ok=True)
    shutil.copyfile(mod_tmod, save / "Mods" / f"{MOD}.tmod")
    shutil.copyfile(probe_tmod, save / "Mods" / f"{PROBE_MOD}.tmod")
    (save / "Mods" / "enabled.json").write_text(json.dumps([MOD, PROBE_MOD]), encoding="utf-8")
    (save / "config.json").write_text(json.dumps(make_config(lang), indent=2), encoding="utf-8")
    if reduced:
        configs = save / "ModConfigs"
        configs.mkdir(exist_ok=True)
        (configs / f"{MOD}_BattleOptions.json").write_text(
            json.dumps({"ReduceFlashes": True, "CameraImpulse": 0}), encoding="utf-8")
    for ext in (".plr", ".tplr"):
        shutil.copy2(fixture / "Players" / ("Vanguard" + ext), save / "Players" / ("Vanguard" + ext))
    for ext in (".wld", ".twld"):
        shutil.copy2(fixture / "Worlds" / (WORLD_NAME + ext), save / "Worlds" / (WORLD_NAME + ext))

    env = runtime.env | {
        "SteamAppId": "1281930",
        "WRATH_JOB_DIR": str(job),
        "WRATH_RUN_DIR": str(run_dir),
        "WRATH_KEY": ticket,
        "WRATH_MODE": "single",
        "WRATH_NIGHT": "1" if night else "0",
        "WRATH_REDUCED": "1" if reduced else "0",
        "WRATH_LANG": lang,
    }
    log_file = run_dir / "client.log"
    print(f"[wrathcheck] Running singleplayer B regression (lang={lang})", flush=True)
    with log_file.open("w", encoding="utf-8") as out:
        proc = subprocess.run(runtime.args(save), cwd=runtime.home, env=env,
                              stdout=out, stderr=subprocess.STDOUT, timeout=340)

    log_audit = audit_log(log_file, "single_client")
    verdict_path = run_dir / "result.json"
    verdict = json.loads(verdict_path.read_text(encoding="utf-8")) if verdict_path.is_file() else {"passed": False, "reason": "Missing result.json"}
    passed = proc.returncode == 0 and bool(verdict.get("passed")) and log_audit["error_count"] == 0
    out_doc = {
        "suite": "single",
        "night": night,
        "reduce_flashes": reduced,
        "passed": passed,
        "returncode": proc.returncode,
        "language": lang,
        "verdict": verdict,
        "catalog": str(run_dir / "catalog.json") if (run_dir / "catalog.json").is_file() else None,
        "log_audit": log_audit,
    }
    print(f"[wrathcheck] single => {'PASS' if passed else 'FAIL'} (checks={verdict.get('summary')}, stills={len(verdict.get('stills', []))}, errors={log_audit['error_count']})", flush=True)
    return out_doc


def run_duo_suite(runtime: Runtime, job: Path, mod_tmod: Path, probe_tmod: Path, fixture: Path, ticket: str, lang: str, p2_lang: str) -> dict:
    duo_root = job / "duo"
    port = str(free_port())
    roles = {
        "Host": {"mode": "duo_host", "lang": lang, "player": None},
        "P1": {"mode": "duo_p1", "lang": lang, "player": "Vanguard"},
        "P2": {"mode": "duo_p2", "lang": p2_lang, "player": "VanguardB"},
    }
    for role, cfg in roles.items():
        rdir = duo_root / role
        save = rdir / "save"
        for d in ("Mods", "Players", "Worlds"):
            (save / d).mkdir(parents=True, exist_ok=True)
        shutil.copyfile(mod_tmod, save / "Mods" / f"{MOD}.tmod")
        shutil.copyfile(probe_tmod, save / "Mods" / f"{PROBE_MOD}.tmod")
        (save / "Mods" / "enabled.json").write_text(json.dumps([MOD, PROBE_MOD]), encoding="utf-8")
        (save / "config.json").write_text(json.dumps(make_config(cfg["lang"]), indent=2), encoding="utf-8")
        if role == "Host":
            for ext in (".wld", ".twld"):
                shutil.copy2(fixture / "Worlds" / (WORLD_NAME + ext), save / "Worlds" / (WORLD_NAME + ext))
        else:
            pname = cfg["player"]
            for ext in (".plr", ".tplr"):
                shutil.copy2(fixture / "Players" / (pname + ext), save / "Players" / (pname + ext))

    def make_env(role: str) -> dict:
        return runtime.env | {
            "SteamAppId": "1281930",
            "WRATH_JOB_DIR": str(job),
            "WRATH_RUN_DIR": str(duo_root / role),
            "WRATH_KEY": ticket,
            "WRATH_MODE": roles[role]["mode"],
            "WRATH_LANG": roles[role]["lang"],
        }

    host_save = duo_root / "Host" / "save"
    host_log = duo_root / "Host" / "server.log"
    world_path = host_save / "Worlds" / f"{WORLD_NAME}.wld"
    host_args = runtime.args(
        host_save, "-server", "-nosteam", "-noupnp",
        "-ip", "127.0.0.1", "-port", port, "-maxplayers", "2",
        "-world", str(world_path),
    )

    print(f"[wrathcheck] Running local 2-player multiplayer suite (127.0.0.1:{port}, P1={lang}, P2={p2_lang})", flush=True)
    server_ready = threading.Event()
    p1_proc = p2_proc = None
    with host_log.open("w", encoding="utf-8") as hout, subprocess.Popen(
        host_args, cwd=runtime.home, env=make_env("Host"),
        stdout=subprocess.PIPE, stderr=subprocess.STDOUT,
        stdin=subprocess.PIPE, text=True, errors="replace"
    ) as host_proc:
        def watch_host():
            assert host_proc.stdout is not None
            for line in host_proc.stdout:
                hout.write(line)
                if "Server started" in line or "服务器已启动" in line:
                    hout.flush()
                    server_ready.set()
            server_ready.set()

        t_host = threading.Thread(target=watch_host, daemon=True)
        t_host.start()
        try:
            if not server_ready.wait(180) or host_proc.poll() is not None:
                raise SystemExit(f"Duo dedicated server failed to start. See {host_log}")

            p1_save = duo_root / "P1" / "save"
            p2_save = duo_root / "P2" / "save"
            p1_log = duo_root / "P1" / "client.log"
            p2_log = duo_root / "P2" / "client.log"
            p1_args = runtime.args(p1_save, "-join", "127.0.0.1", "-port", port, "-player", str(p1_save / "Players" / "Vanguard.plr"))
            p2_args = runtime.args(p2_save, "-join", "127.0.0.1", "-port", port, "-player", str(p2_save / "Players" / "VanguardB.plr"))

            with p1_log.open("w", encoding="utf-8") as p1out, p2_log.open("w", encoding="utf-8") as p2out:
                p1_proc = subprocess.Popen(p1_args, cwd=runtime.home, env=make_env("P1"), stdout=p1out, stderr=subprocess.STDOUT)
                time.sleep(2.5)
                p2_proc = subprocess.Popen(p2_args, cwd=runtime.home, env=make_env("P2"), stdout=p2out, stderr=subprocess.STDOUT)

                deadline = time.monotonic() + 340
                while time.monotonic() < deadline:
                    if p1_proc.poll() is not None and p2_proc.poll() is not None:
                        break
                    time.sleep(0.5)

            # Wait briefly for host to finalize result.json after both clients disconnect
            host_res_path = duo_root / "Host" / "result.json"
            wait_end = time.monotonic() + 8
            while time.monotonic() < wait_end and not host_res_path.is_file():
                time.sleep(0.3)

            if host_proc.poll() is None and host_proc.stdin is not None:
                try:
                    host_proc.stdin.write("exit\n")
                    host_proc.stdin.flush()
                    host_proc.wait(30)
                except Exception:
                    pass
        finally:
            if p1_proc is not None:
                safe_stop_child(p1_proc, duo_root / "P1" / "save")
            if p2_proc is not None:
                safe_stop_child(p2_proc, duo_root / "P2" / "save")
            safe_stop_child(host_proc, host_save)
            t_host.join(10)

    def load_verdict(role: str) -> dict:
        vp = duo_root / role / "result.json"
        return json.loads(vp.read_text(encoding="utf-8")) if vp.is_file() else {"passed": False, "reason": "Missing result.json"}

    host_v = load_verdict("Host")
    p1_v = load_verdict("P1")
    p2_v = load_verdict("P2")
    logs = {
        "Host": audit_log(duo_root / "Host" / "server.log", "duo_host_server"),
        "P1": audit_log(duo_root / "P1" / "client.log", "duo_p1_client"),
        "P2": audit_log(duo_root / "P2" / "client.log", "duo_p2_client"),
    }
    total_errors = sum(x["error_count"] for x in logs.values())
    passed = bool(host_v.get("passed")) and bool(p1_v.get("passed")) and bool(p2_v.get("passed")) and total_errors == 0
    result = {
        "suite": "duo",
        "passed": passed,
        "port": int(port),
        "p1_lang": lang,
        "p2_lang": p2_lang,
        "verdicts": {"Host": host_v, "P1": p1_v, "P2": p2_v},
        "log_audits": logs,
    }
    (duo_root / "result.json").write_text(json.dumps(result, indent=2) + "\n", encoding="utf-8")
    print(f"[wrathcheck] duo => {'PASS' if passed else 'FAIL'} (Host={host_v.get('passed')}, P1={p1_v.get('passed')}, P2={p2_v.get('passed')}, errors={total_errors})", flush=True)
    return result


def validate_fixture_path(raw: str) -> Path:
    p = Path(raw).expanduser().resolve()
    obj_root = (ROOT / "obj").resolve()
    if obj_root not in p.parents:
        raise SystemExit(f"--fixture must be inside {obj_root}/wrathcheck-*")
    rel_top = p.relative_to(obj_root).parts[0]
    if not rel_top.startswith("wrathcheck-"):
        raise SystemExit(f"--fixture must be inside obj/wrathcheck-*, got: {p}")
    for req in (f"Worlds/{WORLD_NAME}.wld", f"Worlds/{WORLD_NAME}.twld", "Players/Vanguard.plr", "Players/VanguardB.plr"):
        if not (p / req).is_file():
            raise SystemExit(f"Incomplete fixture ({req} missing): {p}")
    return p


def main() -> None:
    parser = argparse.ArgumentParser(description="Isolated Emperor's Wrath live QA harness (obj/wrathcheck-*)")
    parser.add_argument("--tmod", help="Path to prebuilt Warhammer40kMod.tmod (e.g. dist/v1.1.0/Warhammer40kMod.tmod)")
    parser.add_argument("--source", help="Path to Warhammer40kMod source dir (e.g. obj/emperor-baseline/Warhammer40kMod or Warhammer40kMod)")
    parser.add_argument("--suite", choices=("all", "fixture", "cold", "single", "duo"), default="all")
    parser.add_argument("--lang", choices=("zh-Hans", "en-US"), default="zh-Hans")
    parser.add_argument("--p2-lang", choices=("zh-Hans", "en-US"), default="zh-Hans")
    parser.add_argument("--fixture", help="Reuse an existing isolated fixture under obj/wrathcheck-*/fixture")
    parser.add_argument("--night", action="store_true", help="Set the isolated single-player arena to midnight")
    parser.add_argument("--reduced", action="store_true", help="Check reduced flashes and zero camera shake in single-player")
    parser.add_argument("--no-merge-loc", action="store_true", help="Do not auto-merge pending localization into isolated source copy")
    args = parser.parse_args()

    job = workspace("wrathcheck")
    print(f"[wrathcheck] Isolated workspace: {job}", flush=True)
    runtime = Runtime(job)
    ticket = secrets.token_hex(20)
    (job / "ticket").write_text(ticket, encoding="ascii")

    mod_tmod, mod_origin, build_info = ensure_tmod(runtime, job, args.tmod, args.source, merge_loc=not args.no_merge_loc)
    mod_sha = sha(mod_tmod)
    probe_tmod = build_probe_tmod(runtime, job, mod_tmod)

    if args.fixture:
        fixture = validate_fixture_path(args.fixture)
        fixture_info = {"reused": True, "fixture_dir": str(fixture)}
    else:
        fixture, fixture_info = prepare_fixture(runtime, job, mod_tmod, probe_tmod, ticket, args.lang)

    suites: dict[str, dict] = {}
    if args.suite in ("all", "cold"):
        suites["cold"] = run_cold_suite(runtime, job, mod_tmod, fixture, args.lang)
    if args.suite in ("all", "single"):
        suites["single"] = run_single_suite(runtime, job, mod_tmod, probe_tmod, fixture, ticket, args.lang, args.night, args.reduced)
    if args.suite in ("all", "duo"):
        suites["duo"] = run_duo_suite(runtime, job, mod_tmod, probe_tmod, fixture, ticket, args.lang, args.p2_lang)

    all_passed = all(s.get("passed") for s in suites.values()) if suites else True
    summary = {
        "timestamp_utc": datetime.now(timezone.utc).isoformat(),
        "job_dir": str(job),
        "target_origin": mod_origin,
        "target_sha256": mod_sha,
        "probe_sha256": sha(probe_tmod),
        "build_info": build_info,
        "suite_requested": args.suite,
        "language": args.lang,
        "p2_language": args.p2_lang,
        "fixture": fixture_info,
        "passed": all_passed,
        "suites": suites,
    }
    summary_path = job / "summary.json"
    summary_path.write_text(json.dumps(summary, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")
    print(f"[wrathcheck] Summary written: {summary_path}", flush=True)
    print(f"[wrathcheck] OVERALL: {'PASS' if all_passed else 'FAIL'}", flush=True)
    if not all_passed:
        raise SystemExit(1)


if __name__ == "__main__":
    main()
