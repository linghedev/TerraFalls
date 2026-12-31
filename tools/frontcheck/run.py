#!/usr/bin/env python3
"""
Three Fronts (1.2.0: Chapter A Vigil & Chapter C Brood) isolated live QA runner.

Strictly operates inside obj/frontcheck-*.
- Takes a prebuilt Warhammer40kMod.tmod via --tmod (never compiles the main project).
- Compiles only the isolated FrontCheck probe mod into obj/frontcheck-*/artifacts/.
- Reuses an existing 1.1.0 temporary fixture under obj/wrathcheck-*/fixture read-only
  (verifying before/after SHA-256 so source fixtures are never touched), or creates a
  fresh isolated fixture inside obj/frontcheck-*/fixture.
- Never installs into user Mods, never modifies user or legacy saves, never records
  video/audio, never controls OS desktop, and never terminates processes other than
  its own verified child handles.
"""
from __future__ import annotations

import argparse
import json
import math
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

PROBE_DIR = Path(__file__).resolve().parent / "FrontCheck"
PROBE_MOD = "FrontCheck"
WORLD_NAME = "WrathField"
WORLD_SEED = "1.1.1.42761"

REQUIRED_FIXTURE_FILES = (
    f"Worlds/{WORLD_NAME}.wld",
    f"Worlds/{WORLD_NAME}.twld",
    "Players/Vanguard.plr",
    "Players/Vanguard.tplr",
    "Players/VanguardB.plr",
    "Players/VanguardB.tplr",
)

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
        return {
            "role": role,
            "exists": False,
            "error_count": 1,
            "errors": [f"Missing log {log_path}"],
            "warning_count": 0,
            "warnings": [],
            "benign_warnings": 0,
        }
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


def tail_lines(path: Path, count: int) -> list[str]:
    if not path.is_file():
        return []
    lines = path.read_text(encoding="utf-8", errors="replace").splitlines()
    return lines[-count:]


def collect_diagnostics(run_dir: Path, log_path: Path, verdict: dict) -> dict:
    last_state_path = run_dir / "last_state.json"
    last_state = None
    if last_state_path.is_file():
        try:
            last_state = json.loads(last_state_path.read_text(encoding="utf-8"))
        except Exception:
            last_state = {"raw": last_state_path.read_text(encoding="utf-8", errors="replace")[:500]}
    failed_checks = [c for c in verdict.get("checks", []) if c.get("status") != "pass"]
    return {
        "failed_checks": failed_checks,
        "last_state": last_state,
        "events_tail": tail_lines(run_dir / "events.jsonl", 25),
        "log_tail": tail_lines(log_path, 35),
    }


def print_failure_diagnostics(label: str, diag: dict) -> None:
    print(f"[frontcheck] --- DIAGNOSTICS ({label}) ---", file=sys.stderr, flush=True)
    for c in diag.get("failed_checks", []):
        print(f"  FAIL {c.get('id')}: {c.get('detail')}", file=sys.stderr, flush=True)
    ls = diag.get("last_state")
    if isinstance(ls, dict):
        print(f"  last_state: stage={ls.get('stage')} tick={ls.get('tick')} detail={json.dumps(ls.get('detail'), ensure_ascii=False)}",
              file=sys.stderr, flush=True)
    ev = diag.get("events_tail", [])
    if ev:
        print("  events.jsonl (last 5):", file=sys.stderr, flush=True)
        for line in ev[-5:]:
            print("    " + line, file=sys.stderr, flush=True)


def copy_target_tmod(tmod_arg: str, job: Path, expected_sha256: str | None) -> tuple[Path, dict]:
    src = Path(tmod_arg).expanduser().resolve()
    if not src.is_file() or src.name != f"{MOD}.tmod":
        raise SystemExit(f"Expected existing {MOD}.tmod file via --tmod: {src}")
    src_sha = sha(src)
    if expected_sha256 and src_sha.lower() != expected_sha256.strip().lower():
        raise SystemExit(f"Target SHA-256 mismatch: expected {expected_sha256}, got {src_sha}")

    dst = job / "artifacts" / f"{MOD}.tmod"
    dst.parent.mkdir(parents=True, exist_ok=True)
    shutil.copyfile(src, dst)
    dst_sha = sha(dst)
    if dst_sha != src_sha:
        raise SystemExit(f"Verbatim copy SHA-256 mismatch: src={src_sha}, dst={dst_sha}")

    return dst, {
        "source_path": str(src),
        "copied_path": str(dst),
        "sha256": dst_sha,
        "bytes": dst.stat().st_size,
    }


def build_probe_tmod(runtime: Runtime, job: Path, mod_tmod: Path) -> Path:
    build_save = job / "build_probe" / "save"
    mods = build_save / "Mods"
    mods.mkdir(parents=True, exist_ok=True)
    shutil.copyfile(mod_tmod, mods / f"{MOD}.tmod")
    (mods / "enabled.json").write_text(json.dumps([MOD]), encoding="utf-8")
    print(f"[frontcheck] Building isolated probe {PROBE_MOD}", flush=True)
    pkg = runtime.build(PROBE_DIR, build_save)
    target = job / "artifacts" / f"{PROBE_MOD}.tmod"
    target.parent.mkdir(parents=True, exist_ok=True)
    shutil.copyfile(pkg, target)
    return target


def snapshot_fixture_files(fixture_dir: Path) -> dict[str, dict]:
    out = {}
    for rel in REQUIRED_FIXTURE_FILES:
        p = fixture_dir / rel
        if not p.is_file():
            raise SystemExit(f"Incomplete fixture ({rel} missing): {fixture_dir}")
        out[rel] = {"path": str(p.resolve()), "sha256": sha(p), "bytes": p.stat().st_size}
    return out


def is_valid_fixture_dir(p: Path) -> bool:
    if not p.is_dir() or p.is_symlink():
        return False
    return all((p / rel).is_file() for rel in REQUIRED_FIXTURE_FILES)


def validate_fixture_path(raw: str) -> Path:
    p = Path(raw).expanduser().resolve()
    obj_root = (ROOT / "obj").resolve()
    if obj_root not in p.parents:
        raise SystemExit(f"--fixture must be inside {obj_root}/(wrathcheck-*|frontcheck-*)")
    rel_top = p.relative_to(obj_root).parts[0]
    if not (rel_top.startswith("wrathcheck-") or rel_top.startswith("frontcheck-")):
        raise SystemExit(f"--fixture must be inside obj/wrathcheck-* or obj/frontcheck-*, got: {p}")
    if not is_valid_fixture_dir(p):
        raise SystemExit(f"Incomplete fixture under {p}; expected {REQUIRED_FIXTURE_FILES}")
    return p


def discover_existing_fixture() -> Path | None:
    obj_root = (ROOT / "obj").resolve()
    if not obj_root.is_dir():
        return None
    candidates: list[Path] = []
    for pattern in ("wrathcheck-*/fixture", "frontcheck-*/fixture"):
        for cand in obj_root.glob(pattern):
            if is_valid_fixture_dir(cand):
                candidates.append(cand.resolve())
    if not candidates:
        return None
    candidates.sort(key=lambda p: p.stat().st_mtime, reverse=True)
    return candidates[0]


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
    print(f"[frontcheck] Generating isolated world {WORLD_NAME} (port {port})", flush=True)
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
        "FRONTCHECK_JOB_DIR": str(job),
        "FRONTCHECK_RUN_DIR": str(prep_run),
        "FRONTCHECK_KEY": ticket,
        "FRONTCHECK_MODE": "prep_players",
        "FRONTCHECK_LANG": lang,
    }
    prep_log = prep_run / "client.log"
    print("[frontcheck] Creating isolated local characters Vanguard & VanguardB", flush=True)
    with prep_log.open("w", encoding="utf-8") as out:
        proc = subprocess.Popen(runtime.args(prep_save), cwd=runtime.home, env=env,
                                stdout=out, stderr=subprocess.STDOUT)
        try:
            rc = proc.wait(timeout=150)
        except subprocess.TimeoutExpired:
            safe_stop_child(proc, prep_save)
            raise SystemExit(f"Player fixture creation timed out after 150s. See {prep_run}")

    prep_verdict = prep_run / "result.json"
    if rc != 0 or not prep_verdict.is_file() or not json.loads(prep_verdict.read_text()).get("passed"):
        raise SystemExit(f"Player fixture creation failed. See {prep_run}")

    for name in ("Vanguard", "VanguardB"):
        for ext in (".plr", ".tplr"):
            src = prep_save / "Players" / (name + ext)
            if not src.is_file():
                raise SystemExit(f"Missing generated player file: {src}")
            shutil.copy2(src, fixture / "Players" / src.name)

    return fixture, {
        "reused": False,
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
    print(f"[frontcheck] Running cold-start check (mod-only, no test probe, lang={lang})", flush=True)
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
    no_probe = all(tok not in text for tok in (PROBE_MOD, "WrathCheck", "FieldTest"))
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
    print(f"[frontcheck] cold => {'PASS' if passed else 'FAIL'} (stable={stable_sec}s, errors={log_audit['error_count']})", flush=True)
    return result


def run_single_suite(
    runtime: Runtime,
    job: Path,
    mod_tmod: Path,
    probe_tmod: Path,
    fixture: Path,
    ticket: str,
    lang: str,
    timeout_s: int,
    *,
    reload_save: bool = False,
    scenario: str | None = None,
) -> dict:
    if scenario not in (None, "combat_a", "combat_c", "outdoors", "sustained") or (reload_save and scenario):
        raise ValueError("Invalid frontcheck mode")
    suite = scenario or ("single_reload" if reload_save else "single")
    run_dir = job / suite
    save = run_dir / "save"
    for d in ("Mods", "Players", "Worlds"):
        (save / d).mkdir(parents=True, exist_ok=True)
    shutil.copyfile(mod_tmod, save / "Mods" / f"{MOD}.tmod")
    shutil.copyfile(probe_tmod, save / "Mods" / f"{PROBE_MOD}.tmod")
    (save / "Mods" / "enabled.json").write_text(json.dumps([MOD, PROBE_MOD]), encoding="utf-8")
    (save / "config.json").write_text(json.dumps(make_config(lang), indent=2), encoding="utf-8")
    for ext in (".plr", ".tplr"):
        shutil.copy2(fixture / "Players" / ("Vanguard" + ext), save / "Players" / ("Vanguard" + ext))
    for ext in (".wld", ".twld"):
        shutil.copy2(fixture / "Worlds" / (WORLD_NAME + ext), save / "Worlds" / (WORLD_NAME + ext))

    env = runtime.env | {
        "SteamAppId": "1281930",
        "FRONTCHECK_JOB_DIR": str(job),
        "FRONTCHECK_RUN_DIR": str(run_dir),
        "FRONTCHECK_KEY": ticket,
        "FRONTCHECK_MODE": suite,
        "FRONTCHECK_LANG": lang,
    }
    log_file = run_dir / "client.log"
    print(f"[frontcheck] Running {suite} A/C suite (lang={lang}, timeout={timeout_s}s)", flush=True)

    timed_out = False
    returncode = -1
    with log_file.open("w", encoding="utf-8") as out:
        proc = subprocess.Popen(
            runtime.args(save), cwd=runtime.home, env=env,
            stdout=out, stderr=subprocess.STDOUT,
        )
        try:
            returncode = proc.wait(timeout=timeout_s)
        except subprocess.TimeoutExpired:
            timed_out = True
            safe_stop_child(proc, save)
            returncode = proc.returncode if proc.returncode is not None else -1

    log_audit = audit_log(log_file, "single_client")
    verdict_path = run_dir / "result.json"
    if verdict_path.is_file():
        verdict = json.loads(verdict_path.read_text(encoding="utf-8"))
    else:
        verdict = {
            "passed": False,
            "reason": f"Singleplayer process timed out after {timeout_s}s" if timed_out else "Missing result.json",
            "checks": [],
            "stills": [],
        }
    verdict.setdefault("checks", [])
    if timed_out:
        verdict["passed"] = False
        verdict["checks"].append({
            "id": "single_process_timeout",
            "status": "fail",
            "detail": f"Timed out after {timeout_s}s",
        })

    passed = (not timed_out) and returncode == 0 and bool(verdict.get("passed")) and log_audit["error_count"] == 0
    stills = [str((run_dir / s).resolve()) for s in verdict.get("stills", [])]
    diag = None if passed else collect_diagnostics(run_dir, log_file, verdict)
    if diag is not None:
        print_failure_diagnostics(suite, diag)

    out_doc = {
        "suite": suite,
        "passed": passed,
        "timed_out": timed_out,
        "returncode": returncode,
        "language": lang,
        "verdict": verdict,
        "stills": stills,
        "log_audit": log_audit,
        "diagnostics": diag,
    }
    print(
        f"[frontcheck] {suite} => {'PASS' if passed else 'FAIL'} "
        f"(summary={verdict.get('summary')}, stills={len(stills)}, errors={log_audit['error_count']})",
        flush=True,
    )
    return out_doc


def evaluate_duo_cross_peer(
    host_v: dict,
    p1_v: dict,
    p2_v: dict,
    expected_p1_lang: str,
    expected_p2_lang: str,
) -> dict:
    """Machine-readable cross-peer assertions across Host, P1, and P2 for Chapter C + Chapter A."""
    checks = []

    def extra(v: dict) -> dict:
        return v.get("extra") if isinstance(v.get("extra"), dict) else {}

    he, e1, e2 = extra(host_v), extra(p1_v), extra(p2_v)

    def parse_center(e: dict, key: str) -> tuple[float, float] | None:
        c = e.get(key)
        if isinstance(c, list) and len(c) == 2:
            return (float(c[0]), float(c[1]))
        return None

    def check_center(check_id: str, key: str) -> None:
        c_h, c_1, c_2 = parse_center(he, key), parse_center(e1, key), parse_center(e2, key)
        ok = False
        detail = f"Host={c_h}, P1={c_1}, P2={c_2}"
        if c_h and c_1 and c_2 and (c_h != (0.0, 0.0)):
            d12 = math.hypot(c_1[0] - c_2[0], c_1[1] - c_2[1])
            dh1 = math.hypot(c_h[0] - c_1[0], c_h[1] - c_1[1])
            dh2 = math.hypot(c_h[0] - c_2[0], c_h[1] - c_2[1])
            ok = max(d12, dh1, dh2) <= 4.0
            detail += f" (d12={d12:.1f}, dh1={dh1:.1f}, dh2={dh2:.1f})"
        checks.append({"id": check_id, "status": "pass" if ok else "fail", "detail": detail})

    # 1. Bilingual language verification (P1 & P2 actual culture match expected)
    p1_lang_actual = e1.get("lang")
    p2_lang_actual = e2.get("lang")
    lang_ok = (p1_lang_actual == expected_p1_lang) and (p2_lang_actual == expected_p2_lang)
    checks.append({
        "id": "duo_cross_languages",
        "status": "pass" if lang_ok else "fail",
        "detail": f"P1={p1_lang_actual} (expected {expected_p1_lang}), P2={p2_lang_actual} (expected {expected_p2_lang})",
    })

    # 2. Chapter C story, center, exact 360 authoritative Descent
    c_stories = {"Host": he.get("cStory"), "P1": e1.get("cStory"), "P2": e2.get("cStory")}
    checks.append({
        "id": "duo_cross_c_same_story",
        "status": "pass" if all(v == "Brood" for v in c_stories.values()) else "fail",
        "detail": f"cStories={c_stories}",
    })
    check_center("duo_cross_c_same_center", "cCenter")

    c_descents = {"Host": he.get("cAuthDescent"), "P1": e1.get("cAuthDescent"), "P2": e2.get("cAuthDescent")}
    c_local = {"Host": he.get("cLocalDescentFrames"), "P1": e1.get("cLocalDescentFrames"), "P2": e2.get("cLocalDescentFrames")}
    checks.append({
        "id": "duo_cross_c_descent_360",
        "status": "pass" if (all(v == 360 for v in c_descents.values()) and c_local["Host"] == 360) else "fail",
        "detail": f"authDescent={c_descents}, diagLocalFrames={c_local}",
    })

    # 3. Chapter A story, center, exact 360 authoritative Descent, GazeTarget & Breach sync
    a_stories = {"Host": he.get("aStory"), "P1": e1.get("aStory"), "P2": e2.get("aStory")}
    checks.append({
        "id": "duo_cross_a_same_story",
        "status": "pass" if all(v == "Vigil" for v in a_stories.values()) else "fail",
        "detail": f"aStories={a_stories}",
    })
    check_center("duo_cross_a_same_center", "aCenter")

    a_descents = {"Host": he.get("aAuthDescent"), "P1": e1.get("aAuthDescent"), "P2": e2.get("aAuthDescent")}
    a_local = {"Host": he.get("aLocalDescentFrames"), "P1": e1.get("aLocalDescentFrames"), "P2": e2.get("aLocalDescentFrames")}
    checks.append({
        "id": "duo_cross_a_descent_360",
        "status": "pass" if (all(v == 360 for v in a_descents.values()) and a_local["Host"] == 360) else "fail",
        "detail": f"authDescent={a_descents}, diagLocalFrames={a_local}",
    })

    def parse_int_set(e: dict, key: str) -> set[int]:
        raw = e.get(key)
        if not isinstance(raw, list):
            return set()
        out = set()
        for item in raw:
            try:
                out.add(int(item))
            except Exception:
                pass
        return out

    gt_h = parse_int_set(he, "aGazeTargets")
    gt_1 = parse_int_set(e1, "aGazeTargets")
    gt_2 = parse_int_set(e2, "aGazeTargets")
    shared_gt = gt_h & gt_1 & gt_2
    checks.append({
        "id": "duo_cross_a_gaze_target_sync",
        "status": "pass" if bool(shared_gt) else "fail",
        "detail": f"Host={sorted(gt_h)}, P1={sorted(gt_1)}, P2={sorted(gt_2)}, shared={sorted(shared_gt)}",
    })

    breaches = {"Host": he.get("aBreachMax", 0), "P1": e1.get("aBreachMax", 0), "P2": e2.get("aBreachMax", 0)}
    checks.append({
        "id": "duo_cross_a_breach_sync",
        "status": "pass" if all(isinstance(v, (int, float)) and v > 0 for v in breaches.values()) else "fail",
        "detail": f"aBreachMax={breaches}",
    })

    # 4. Victories progression (0x02 after C, 0x03 after A) & single-drop trophy accounting
    def parse_hex_byte(raw: object) -> int:
        try:
            return int(str(raw), 16)
        except Exception:
            return -1

    c_vics = {"Host": parse_hex_byte(he.get("cVictories")), "P1": parse_hex_byte(e1.get("cVictories")), "P2": parse_hex_byte(e2.get("cVictories"))}
    f_vics = {"Host": parse_hex_byte(he.get("victories")), "P1": parse_hex_byte(e1.get("victories")), "P2": parse_hex_byte(e2.get("victories"))}
    vic_ok = all(v == 2 for v in c_vics.values()) and all(v == 3 for v in f_vics.values())
    checks.append({
        "id": "duo_cross_victories_sync",
        "status": "pass" if vic_ok else "fail",
        "detail": f"afterC={c_vics}, final={f_vics} (expected afterC=2, final=3)",
    })

    c_trophies = {"Host": he.get("cTrophyTotalNew"), "P1": e1.get("cTrophyTotalNew"), "P2": e2.get("cTrophyTotalNew")}
    a_trophies_ground = {"Host": he.get("aTrophyGroundDelta"), "P1": e1.get("aTrophyGroundDelta"), "P2": e2.get("aTrophyGroundDelta")}
    a_trophies_total = {"Host": he.get("aTrophyTotalNew"), "P1": e1.get("aTrophyTotalNew"), "P2": e2.get("aTrophyTotalNew")}
    a_spawn = {label: e.get("aTrophySpawnedOnce") for label, e in (("Host", he), ("P1", e1), ("P2", e2))}
    trophies_ok = (
        all(v == 1 for v in c_trophies.values())
        and all(v is True for v in a_spawn.values())
        and all(v == 1 for v in a_trophies_total.values())
    )
    checks.append({
        "id": "duo_cross_trophies_single_drop",
        "status": "pass" if trophies_ok else "fail",
        "detail": f"cBroodMortarNew={c_trophies}, aVigilPrismSpawn={a_spawn}, aVigilPrismGround={a_trophies_ground}, aVigilPrismNew={a_trophies_total}",
    })

    all_ok = all(c["status"] == "pass" for c in checks)
    return {"passed": all_ok, "checks": checks}


def evaluate_atlasduo_cross_peer(host_v, p1_v, p2_v, lang, p2_lang):
    peers = [v.get("extra") or {} for v in (host_v, p1_v, p2_v)]
    host, one, two = peers
    checks = []
    def require(name, value, detail):
        checks.append({"id": name, "status": "pass" if value else "fail", "detail": str(detail)})
    require("atlas_languages", one.get("lang")==lang and two.get("lang")==p2_lang, [one.get("lang"), two.get("lang")])
    for key, expected in (("siteCount",5), ("postCount",34), ("expSite",2),
                          ("sawLateJoinRouteBit", True), ("sawCompleteRouteBit", True), ("expSawActive",True),
                          ("expSawAbortIdle",True), ("expWonBitAfterAbort",False)):
        values=[e.get(key) for e in peers]
        require(key, all(v==expected for v in values), values)
    for key in ("expSerial", "expFaction"):
        values=[e.get(key) for e in peers]
        require(key, len(set(values))==1 and isinstance(values[0],int) and values[0]>0, values)
    for key in ("p1JoinedAlone","lateJoinOrderValid"):
        require(key, host.get(key) is True, host.get(key))
    require("breaker",all(e.get('expMaxObjective',0)>=4 for e in peers),[e.get('expMaxObjective') for e in peers])
    for key in ("siteCoords","post3Coord","post18Coord","expPostCoord"):
        sets=[e.get(key) for e in peers]
        try:
            coords=[p if key=="siteCoords" else [p] for p in sets]
            same=all(len(c)==(5 if key=="siteCoords" else 1) for c in coords)
            same &= all(min(x,y)>0 and len(point)==2 and (x-point[0])**2+(y-point[1])**2<=4
                       for c in coords for (x,y),point in zip(coords[0],c))
        except (TypeError, ValueError, IndexError):
            same=False
        require(key,same,sets)
    for origin,e,claims in (
        ("server", host,dict(p1RankF3=3,p1RankF18=0,p1Count=1,p2RankF18=3,p2RankF3=0,p2Count=1)),
        ("p1",one,dict(p1RankF3=3,p1RankF18=0,p1Count=1,p2RankF18=0,sealRewardsFound=4)),
        ("p2",two,dict(p2RankF18=3,p2RankF3=0,p2Count=1,p1RankF3=0,sealRewardsFound=4))):
        actual={k:e.get(k) for k in claims}
        require(origin+"_ledger", actual==claims, actual)
    return {"passed": all(c["status"]=="pass" for c in checks), "checks": checks}


def evaluate_domain_cross_peer(host_v, p1_v, p2_v, lang, p2_lang):
    host, one, two = peers = [v.get("extra") or {} for v in (host_v,p1_v,p2_v)]
    checks = []
    def require(name, value, observed):
        checks.append({"id": name, "status": "pass" if value else "fail", "detail": str(observed)})
    def agree(key, pred):
        values = [peer.get(key) for peer in peers]
        require(key, all(v==values[0] for v in values) and pred(values[0]), values)
    for key, value in dict(domain="Velvet",channel=17,gateBit=4,winBit=11,siteCount=5,postCount=34,
                           maxBossCount=1,maxSealsBroken=3,wonBeforeVictory=False,wonAfter=True,
                           endedByVictory=True,busyAfter=False,leftoversAfter=0).items():
        agree(key, lambda v: v==value)
    for name in ("encounterSerial","bossIndex","bossMaxHp"):
        agree(name, lambda v: isinstance(v,int) and v>=(0 if name=="bossIndex" else 1))
    for s in ("sawPhase1","sawPhase2","sawPhase3","sawPhase4","sawTransitions","sawWon",
              "sawCleanIdleAfter","sawResonator","sawStagger","sawAcousticSight","sawLanceArrived",
              "sawBeaconActive","sawShackle","sawGrandStrike","countdownTicked"):
        agree(s,lambda v:v is True)
    coords=[e.get('arenaCenter') for e in peers]
    try:
        same=all(len(p)==2 and min(p)>0 and sum((v-w)**2 for v,w in zip(coords[0],p))<=16 for p in coords)
    except (TypeError,ValueError):
        same=False
    require("arena_center",same,coords)
    for n,e in zip(("server","p1","p2"),peers):
        require(n+"_hp",0<e.get("bossMinHp",0)<e.get("bossMaxHp",0),[e.get("bossMinHp"),e.get("bossMaxHp")])
        require(n+"_status",e.get("statusCount",0)>=3,e.get("statusCount"))
    for key in ("p1JoinedAlone","lateJoinOrderValid","p2LateJoinedMidFight","p2PresentInCombat"):
        require(key,host.get(key) is True,host.get(key))
    require("correct_join_phase",host.get("lateJoinPhase")==two.get("lateJoinPhase")=="Phase1",
            [host.get("lateJoinPhase"),two.get("lateJoinPhase")])
    for e,fields in ((one,("gateRejectedBeforeUnlock","sawIntro","sawP2MidFight")),
                     (two,("lateJoinMidFightOk","dupStartBlocked","nonHostWithdrawBlocked","resonatorCountered"))):
        for key in fields:
            require(key,e.get(key) is True,e.get(key))
    for who,e,culture in (("p1",one,lang),("p2",two,p2_lang)):
        assert_keys=dict(lang=culture,alcoveProtected=True,focusUsed=True,relicBeforeVictory=False,relicAfterVictory=True)
        received={k:e.get(k) for k in assert_keys}
        require(who+"_controls_and_loot",received==assert_keys,received)
        require(who+"_boss_input",e.get('bossStrikesSent',0)>0,e.get("bossStrikesSent"))
    return {"passed": all(c["status"]=="pass" for c in checks), "checks": checks}


def evaluate_relief_cross_peer(host_v, p1_v, p2_v, lang, p2_lang):
    host, one, two = peers = [v.get("extra") or {} for v in (host_v,p1_v,p2_v)]
    checks = []
    def require(name, ok, seen):
        checks.append({"id":name, "status":"pass" if ok else "fail", "detail":str(seen)})
    for key, expect in dict(domain="Velvet",channel=17,gateBit=4,winBit=11,siteCount=5,postCount=34,
                            maxBossCount=1,sawPhase1=True,sawWon=False,wonBit11Ever=False,
                            relicEver=False,velvetLootEver=False).items():
        vals=[e.get(key) for e in peers]
        require(key,all(v==expect for v in vals),vals)
    for key in ("encounterSerial","bossIndex"):
        vals=[e.get(key) for e in peers]
        require(key,all(isinstance(v,int) and v==vals[0] and v>=(0 if key=="bossIndex" else 1) for v in vals),vals)
    coords=[e.get("arenaCenter") for e in peers]
    try:
        same=all(len(p)==2 and min(p)>0 and sum((a-b)**2 for a,b in zip(coords[0],p))<=16 for p in coords)
    except (TypeError, ValueError):
        same=False
    require("arena_center",same,coords)
    def matches(label,data,**expected):
        fields={k:data.get(k) for k in expected}
        require(label,fields==expected,fields)
    matches("join",host,p1JoinedAlone=True,lateJoinFlagWritten=True,lateJoinTooEarly=False,lateJoinOrderValid=True,
            lateJoinPhase="Phase1",p2LateJoinedMidFight=True,p2InArenaWithHost=True)
    matches("hold_until_disconnect",host,observedRefusalWhileHostPresent=True,p1DisconnectedMidFight=True,
            fightAliveAfterP1Disconnect=True,sawIntro=True)
    matches("departure",one,lang=lang,sawIntro=True,gateRejectedBeforeUnlock=True,startSent=True,sawP2MidFight=True,
            sawP2RefusalSignal=True,disconnectedMidFightCleanly=True,phaseAtDisconnect="Phase1",busyAtDisconnect=True,
            wonAtDisconnect=False,bossCountAtDisconnect=1)
    matches("handover",two,lang=p2_lang,lateJoinPhase="Phase1",lateJoinMidFightOk=True,inArenaWithHost=True,
            withdrawAttemptedWithHost=True,withdrawRefusedWithHost=True,hostGoneObserved=True,
            fightAliveAfterHostGone=True,withdrawSentAfterHostGone=True)
    for who,e in (("server",host),("p2",two)):
        matches(who+"_cleanup",e,sawLost=True,sawCleanIdleAfter=True,phaseAfter="Idle",wonAfter=False,
                busyAfter=False,velvetNpcsAfter=0,velvetProjsAfter=0,leftoversAfter=0,relicOnGroundAfter=0)
        away=e.get("awayTicksAtLost")
        require(who+"_not_abandoned",isinstance(away,int) and 0<=away<60,away)
    for who,e in zip(("server","p1","p2"),peers):
        require(who+"_live",e.get("ticks",0)>0 and e.get("maxVelvetNpcsDuringFight",0)>=1
                and e.get("statusCount",0)>=2, [e.get(k) for k in ("ticks","maxVelvetNpcsDuringFight","statusCount")])
    return {"passed":all(c["status"]=="pass" for c in checks),"checks":checks}


def run_duo_suite(
    runtime: Runtime,
    job: Path,
    mod_tmod: Path,
    probe_tmod: Path,
    fixture: Path,
    ticket: str,
    lang: str,
    p2_lang: str,
    timeout_s: int,
    kind: str="duo",
) -> dict:
    if kind not in {"duo","atlasduo","domainduo","reliefduo"}: raise ValueError(kind)
    duo_root = job / kind
    port = str(free_port())
    roles = {
        "Host": {"mode": kind + "_host", "lang": lang, "player": None},
        "P1": {"mode": kind + "_p1", "lang": lang, "player": "Vanguard"},
        "P2": {"mode": kind + "_p2", "lang": p2_lang, "player": "VanguardB"},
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
            "FRONTCHECK_JOB_DIR": str(job),
            "FRONTCHECK_RUN_DIR": str(duo_root / role),
            "FRONTCHECK_KEY": ticket,
            "FRONTCHECK_MODE": roles[role]["mode"],
            "FRONTCHECK_LANG": roles[role]["lang"],
        }

    host_save = duo_root / "Host" / "save"
    host_log = duo_root / "Host" / "server.log"
    world_path = host_save / "Worlds" / f"{WORLD_NAME}.wld"
    host_args = runtime.args(
        host_save, "-server", "-nosteam", "-noupnp",
        "-ip", "127.0.0.1", "-port", port, "-maxplayers", "2",
        "-world", str(world_path),
    )

    print(
        f"[frontcheck] Running local 2-player {kind} suite (127.0.0.1:{port}, P1={lang}, P2={p2_lang}, timeout={timeout_s}s)",
        flush=True,
    )
    server_ready = threading.Event()
    p1_proc = p2_proc = None
    timed_out = False
    host_crashed_early = False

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
                if kind in {"atlasduo","domainduo","reliefduo"}:
                    ready = duo_root / "Host" / "late_join_ready.flag"
                    deadline = time.monotonic() + min(130,timeout_s//2)
                    while not ready.is_file() and time.monotonic() < deadline:
                        if p1_proc.poll() is not None or host_proc.poll() is not None:
                            break
                        time.sleep(.2)
                    if not ready.is_file():
                        raise SystemExit(f"Initial expedition never became ready for late join. See {duo_root}")
                else:
                    time.sleep(2.5)
                p2_proc = subprocess.Popen(p2_args, cwd=runtime.home, env=make_env("P2"), stdout=p2out, stderr=subprocess.STDOUT)

                deadline = time.monotonic() + timeout_s
                while time.monotonic() < deadline:
                    if p1_proc.poll() is not None and p2_proc.poll() is not None:
                        break
                    if host_proc.poll() is not None:
                        host_crashed_early = True
                        break
                    time.sleep(0.5)
                else:
                    timed_out = True

            # Wait briefly for host to finalize result.json after both clients disconnect
            host_res_path = duo_root / "Host" / "result.json"
            wait_end = time.monotonic() + 10
            while time.monotonic() < wait_end and not host_res_path.is_file() and host_proc.poll() is None:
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
        if vp.is_file():
            return json.loads(vp.read_text(encoding="utf-8"))
        reason = f"Timed out after {timeout_s}s" if timed_out else ("Host exited early" if host_crashed_early else "Missing result.json")
        return {"passed": False, "reason": reason, "checks": [], "stills": []}

    host_v = load_verdict("Host")
    p1_v = load_verdict("P1")
    p2_v = load_verdict("P2")
    evaluate = {"atlasduo":evaluate_atlasduo_cross_peer, "domainduo":evaluate_domain_cross_peer, "reliefduo":evaluate_relief_cross_peer, "duo":evaluate_duo_cross_peer}[kind]
    cross_peer = evaluate(host_v, p1_v, p2_v, lang, p2_lang)

    logs = {
        "Host": audit_log(duo_root / "Host" / "server.log", "duo_host_server"),
        "P1": audit_log(duo_root / "P1" / "client.log", "duo_p1_client"),
        "P2": audit_log(duo_root / "P2" / "client.log", "duo_p2_client"),
    }
    total_errors = sum(x["error_count"] for x in logs.values())
    passed = (
        not timed_out
        and not host_crashed_early
        and bool(host_v.get("passed"))
        and bool(p1_v.get("passed"))
        and bool(p2_v.get("passed"))
        and bool(cross_peer.get("passed"))
        and total_errors == 0
    )

    diagnostics = None
    if not passed:
        diagnostics = {
            "Host": collect_diagnostics(duo_root / "Host", duo_root / "Host" / "server.log", host_v),
            "P1": collect_diagnostics(duo_root / "P1", duo_root / "P1" / "client.log", p1_v),
            "P2": collect_diagnostics(duo_root / "P2", duo_root / "P2" / "client.log", p2_v),
        }
        for role_name, diag in diagnostics.items():
            print_failure_diagnostics(f"duo/{role_name}", diag)
        for c in cross_peer.get("checks", []):
            if c.get("status") != "pass":
                print(f"  FAIL cross_peer/{c.get('id')}: {c.get('detail')}", file=sys.stderr, flush=True)

    stills = {
        "P1": [str((duo_root / "P1" / s).resolve()) for s in p1_v.get("stills", [])],
        "P2": [str((duo_root / "P2" / s).resolve()) for s in p2_v.get("stills", [])],
    }

    result = {
        "suite": kind,
        "passed": passed,
        "timed_out": timed_out,
        "host_crashed_early": host_crashed_early,
        "port": int(port),
        "p1_lang": lang,
        "p2_lang": p2_lang,
        "verdicts": {"Host": host_v, "P1": p1_v, "P2": p2_v},
        "cross_peer": cross_peer,
        "stills": stills,
        "log_audits": logs,
        "diagnostics": diagnostics,
    }
    (duo_root / "result.json").write_text(json.dumps(result, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")
    print(
        f"[frontcheck] {kind} => {'PASS' if passed else 'FAIL'} "
        f"(Host={host_v.get('passed')}, P1={p1_v.get('passed')}, P2={p2_v.get('passed')}, cross={cross_peer.get('passed')}, errors={total_errors})",
        flush=True,
    )
    return result


def main() -> None:
    parser = argparse.ArgumentParser(
        description="Isolated Three Fronts (1.2.0 A/C) live QA harness (obj/frontcheck-*)"
    )
    parser.add_argument(
        "--tmod",
        required=True,
        help="Path to prebuilt Warhammer40kMod.tmod (never compiles main mod source)",
    )
    parser.add_argument(
        "--expected-sha256",
        help="Optional expected SHA-256 hex digest for --tmod",
    )
    parser.add_argument(
        "--suite",
        choices=("all", "fixture", "cold", "single", "duo", "atlasduo", "domainduo", "reliefduo", "combat", "combat_a", "combat_c", "outdoors", "sustained"),
        default="all",
        help="all = single + reload + duo. combat keeps real damage. outdoors tests the quick start on natural terrain.",
    )
    parser.add_argument(
        "--with-cold",
        action="store_true",
        help="Include mod-only cold boot check when --suite all is selected",
    )
    parser.add_argument(
        "--fixture",
        help="Reuse an existing isolated fixture under obj/wrathcheck-*/fixture or obj/frontcheck-*/fixture (read-only)",
    )
    parser.add_argument(
        "--fresh-fixture",
        action="store_true",
        help="Generate a brand-new isolated fixture in obj/frontcheck-*/fixture instead of reusing an existing one",
    )
    parser.add_argument("--lang", choices=("zh-Hans", "en-US"), default="zh-Hans")
    parser.add_argument("--p2-lang", choices=("zh-Hans", "en-US"), default="en-US")
    parser.add_argument("--timeout-single", type=int, default=420, help="Singleplayer timeout in seconds (default: 420)")
    parser.add_argument("--timeout-duo", type=int, default=420, help="Multiplayer duo timeout in seconds (default: 420)")
    args = parser.parse_args()

    if args.fixture and args.fresh_fixture:
        raise SystemExit("Pass either --fixture or --fresh-fixture, not both.")

    job = workspace("frontcheck")
    print(f"[frontcheck] Isolated workspace: {job}", flush=True)
    runtime = Runtime(job)
    ticket = secrets.token_hex(20)
    (job / "ticket").write_text(ticket, encoding="ascii")

    mod_tmod, tmod_info = copy_target_tmod(args.tmod, job, args.expected_sha256)
    print(
        f"[frontcheck] Target .tmod verbatim copy verified:\n"
        f"  source: {tmod_info['source_path']}\n"
        f"  sha256: {tmod_info['sha256']} ({tmod_info['bytes']} bytes)",
        flush=True,
    )
    probe_tmod = build_probe_tmod(runtime, job, mod_tmod)
    build_probe_audit = audit_log(job / f"build-{PROBE_MOD}.log", "build_probe")

    external_fixture_before = None
    if args.fixture:
        fixture = validate_fixture_path(args.fixture)
        external_fixture_before = snapshot_fixture_files(fixture)
        fixture_info = {"reused": True, "auto_discovered": False, "fixture_dir": str(fixture)}
        print(f"[frontcheck] Reusing isolated fixture read-only: {fixture}", flush=True)
    elif not args.fresh_fixture and (discovered := discover_existing_fixture()) is not None:
        fixture = discovered
        external_fixture_before = snapshot_fixture_files(fixture)
        fixture_info = {"reused": True, "auto_discovered": True, "fixture_dir": str(fixture)}
        print(f"[frontcheck] Auto-reusing existing isolated fixture read-only: {fixture}", flush=True)
    else:
        fixture, fixture_info = prepare_fixture(runtime, job, mod_tmod, probe_tmod, ticket, args.lang)

    suites: dict[str, dict] = {}
    if args.suite == "cold" or (args.suite == "all" and args.with_cold):
        suites["cold"] = run_cold_suite(runtime, job, mod_tmod, fixture, args.lang)
    if args.suite in ("all", "single"):
        suites["single"] = run_single_suite(runtime, job, mod_tmod, probe_tmod, fixture, ticket, args.lang, args.timeout_single)
        if suites["single"]["passed"]:
            suites["single_reload"] = run_single_suite(
                runtime, job, mod_tmod, probe_tmod, job / "single" / "save", ticket,
                args.lang, args.timeout_single, reload_save=True,
            )
    if args.suite in ("outdoors", "sustained"):
        suites[args.suite] = run_single_suite(runtime, job, mod_tmod, probe_tmod, fixture, ticket,
                                              args.lang, args.timeout_single, scenario=args.suite)
    if args.suite in ("combat", "combat_a", "combat_c"):
        for encounter in ("combat_a", "combat_c"):
            if args.suite in ("combat", encounter):
                suites[encounter] = run_single_suite(
                    runtime, job, mod_tmod, probe_tmod, fixture, ticket, args.lang,
                    args.timeout_single, scenario=encounter,
                )
    if args.suite in ("atlasduo","domainduo","reliefduo"):
        suites[args.suite] = run_duo_suite(runtime, job, mod_tmod, probe_tmod, fixture, ticket, args.lang, args.p2_lang, args.timeout_duo, kind=args.suite)
    if args.suite in ("all", "duo"):
        suites["duo"] = run_duo_suite(runtime, job, mod_tmod, probe_tmod, fixture, ticket, args.lang, args.p2_lang, args.timeout_duo)

    fixture_untouched = True
    if external_fixture_before is not None:
        external_fixture_after = snapshot_fixture_files(fixture)
        fixture_untouched = all(
            external_fixture_before[k]["sha256"] == external_fixture_after[k]["sha256"]
            for k in external_fixture_before
        )
        fixture_info["source_untouched"] = fixture_untouched

    all_passed = (
        build_probe_audit["error_count"] == 0
        and fixture_untouched
        and (all(s.get("passed") for s in suites.values()) if suites else True)
    )
    summary = {
        "timestamp_utc": datetime.now(timezone.utc).isoformat(),
        "job_dir": str(job),
        "target_tmod": tmod_info,
        "probe_sha256": sha(probe_tmod),
        "build_probe_log": build_probe_audit,
        "suite_requested": args.suite,
        "language": args.lang,
        "p2_language": args.p2_lang,
        "fixture": fixture_info,
        "passed": all_passed,
        "suites": suites,
    }
    summary_path = job / "summary.json"
    summary_path.write_text(json.dumps(summary, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")
    print(f"[frontcheck] Summary written: {summary_path}", flush=True)
    print(f"[frontcheck] OVERALL: {'PASS' if all_passed else 'FAIL'}", flush=True)
    if not all_passed:
        raise SystemExit(1)


if __name__ == "__main__":
    main()
