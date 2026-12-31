#!/usr/bin/env python3
"""
Isolated single-player 1.0.0 -> current forward-compatibility QA harness for Warhammer40kMod.

Strictly operates inside obj/legacycheck-*.
- Never modifies official source code, other tests, user saves/Mods, or original legacy assets.
- Copies the target Warhammer40kMod.tmod verbatim and verifies SHA-256.
- Copies 1.0.0 cleared save assets (Fort.wld/.twld, Ember.plr/.tplr) read-only into isolated saves
  and verifies original source hashes remain byte-for-byte unchanged.
- Runs 1 muted 1280x720 window at a time; never touches global processes, never records video/audio.
- Sessions:
  1. legacy_fort: Load 1.0.0 Ember + Fort -> verify 9/9 campaign progress, legacy equipment & suit
     recognition (zero UnloadedItem/Tile), natural 24/24 unlock (zero trial/debug), capture Codex
     + Manual + Combat stills, select non-starter BlackLegion, real combat cast & hit + mastery XP,
     normal WorldGen.SaveAndQuit.
  2. reload_fort: Cold OS process reload of saved Ember + Fort -> verify 9/9, equipment, chapter
     selection, 24/24 unlocks, mastery XP & rank, and cooldown persistence.
  3. fresh_world: Cold OS process loading saved Ember into a brand-new blank upgraded world -> verify
     world is 0/9 while Ember carries 24/24 unlocks, BlackLegion selection, mastery XP & equipment,
     then naturally waits out cooldowns and casts BlackLegion with Ember's Terminator armor against
     multiple positioned Mod enemies to genuinely reach Rank II (120+ XP) and Rank III (360+ XP),
     verifying cooldown scaling (720 * 0.92 * 1.00/0.92/0.84 -> 662/609/556), talon count upgrade
     (5 -> 7), and real combat damage/hits, followed by genuine WorldGen.SaveAndQuit.
  4. reload_fresh_rank3: Cold OS process reload of saved Rank III Ember + BlankField -> verify
     Rank III, persisted mastery XP (>= 360), Rank III cooldown formula (556), ticking remaining
     cooldown, intact Terminator equipment, and blank 0/9 world.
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
from datetime import datetime, timezone
from pathlib import Path

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from build_local import MOD, ROOT, Runtime, sha, workspace

PROBE_DIR = Path(__file__).resolve().parent / "LegacyCheck"
PROBE_MOD = "LegacyCheck"
DEFAULT_LEGACY_SAVE = ROOT / "obj" / "campaign" / "expeditions" / "archiverc" / "save"
LEGACY_WORLD = "Fort"
LEGACY_PLAYER = "Ember"
BLANK_WORLD = "BlankField"
BLANK_SEED = "1.1.1.40499"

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


def copy_target_tmod(tmod_arg: str, job: Path, expected_sha256: str | None) -> tuple[Path, dict]:
    src = Path(tmod_arg).expanduser().resolve()
    if not src.is_file() or src.name != f"{MOD}.tmod":
        raise SystemExit(f"Expected existing {MOD}.tmod file: {src}")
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
    print(f"[legacycheck] Building isolated probe {PROBE_MOD}", flush=True)
    pkg = runtime.build(PROBE_DIR, build_save)
    target = job / "artifacts" / f"{PROBE_MOD}.tmod"
    shutil.copyfile(pkg, target)
    return target


def snapshot_legacy_sources(legacy_save: Path) -> dict[str, dict]:
    files = {
        "Fort.wld": legacy_save / "Worlds" / f"{LEGACY_WORLD}.wld",
        "Fort.twld": legacy_save / "Worlds" / f"{LEGACY_WORLD}.twld",
        "Ember.plr": legacy_save / "Players" / f"{LEGACY_PLAYER}.plr",
        "Ember.tplr": legacy_save / "Players" / f"{LEGACY_PLAYER}.tplr",
    }
    out = {}
    for label, p in files.items():
        if not p.is_file():
            raise SystemExit(f"Missing required legacy save asset: {p}")
        out[label] = {"path": str(p.resolve()), "sha256": sha(p), "bytes": p.stat().st_size}
    return out


def generate_blank_world(runtime: Runtime, job: Path, mod_tmod: Path) -> tuple[Path, dict]:
    wg_dir = job / "blank_worldgen"
    wg_save = wg_dir / "save"
    (wg_save / "Mods").mkdir(parents=True, exist_ok=True)
    (wg_save / "Worlds").mkdir(parents=True, exist_ok=True)
    shutil.copyfile(mod_tmod, wg_save / "Mods" / f"{MOD}.tmod")
    (wg_save / "Mods" / "enabled.json").write_text(json.dumps([MOD]), encoding="utf-8")

    world = wg_save / "Worlds" / f"{BLANK_WORLD}.wld"
    port = str(free_port())
    args = runtime.args(
        wg_save, "-server", "-nosteam", "-noupnp",
        "-ip", "127.0.0.1", "-port", port, "-maxplayers", "2",
        "-world", str(world), "-autocreate", "1",
        "-worldname", BLANK_WORLD, "-seed", BLANK_SEED,
    )
    wg_log = wg_dir / "server.log"
    ready = threading.Event()
    print(f"[legacycheck] Generating isolated blank upgraded world {BLANK_WORLD} (127.0.0.1:{port})", flush=True)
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
                raise SystemExit(f"Blank world generation failed. See {wg_log}")
            assert server.stdin is not None
            server.stdin.write("exit\n")
            server.stdin.flush()
            server.wait(60)
        finally:
            safe_stop_child(server, wg_save)
            t.join(10)

    if server.returncode != 0 or not world.is_file() or not world.with_suffix(".twld").is_file():
        raise SystemExit(f"Blank world save incomplete. See {wg_log}")

    return wg_save / "Worlds", audit_log(wg_log, "blank_worldgen_server")


def run_client_session(
    runtime: Runtime,
    job: Path,
    mod_tmod: Path,
    probe_tmod: Path,
    ticket: str,
    mode: str,
    world_src_dir: Path,
    world_name: str,
    player_src_dir: Path,
    player_name: str,
    lang: str,
    timeout_s: int = 240,
) -> dict:
    run_dir = job / mode
    save = run_dir / "save"
    for d in ("Mods", "Players", "Worlds"):
        (save / d).mkdir(parents=True, exist_ok=True)

    shutil.copyfile(mod_tmod, save / "Mods" / f"{MOD}.tmod")
    shutil.copyfile(probe_tmod, save / "Mods" / f"{PROBE_MOD}.tmod")
    (save / "Mods" / "enabled.json").write_text(json.dumps([MOD, PROBE_MOD]), encoding="utf-8")
    (save / "config.json").write_text(json.dumps(make_config(lang), indent=2), encoding="utf-8")

    for ext in (".plr", ".tplr"):
        src = player_src_dir / (player_name + ext)
        if not src.is_file():
            raise SystemExit(f"Missing player file for {mode}: {src}")
        shutil.copyfile(src, save / "Players" / (player_name + ext))

    for ext in (".wld", ".twld"):
        src = world_src_dir / (world_name + ext)
        if not src.is_file():
            raise SystemExit(f"Missing world file for {mode}: {src}")
        shutil.copyfile(src, save / "Worlds" / (world_name + ext))

    env = runtime.env | {
        "SteamAppId": "1281930",
        "LEGACYCHECK_JOB_DIR": str(job),
        "LEGACYCHECK_RUN_DIR": str(run_dir),
        "LEGACYCHECK_KEY": ticket,
        "LEGACYCHECK_MODE": mode,
        "LEGACYCHECK_PLAYER": player_name,
        "LEGACYCHECK_WORLD": world_name,
        "LEGACYCHECK_LANG": lang,
    }
    log_file = run_dir / "client.log"
    print(f"[legacycheck] Running session '{mode}' (player={player_name}, world={world_name}, lang={lang})", flush=True)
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

    log_audit = audit_log(log_file, f"{mode}_client")
    verdict_path = run_dir / "result.json"
    verdict = (
        json.loads(verdict_path.read_text(encoding="utf-8"))
        if verdict_path.is_file()
        else {
            "passed": False,
            "reason": f"Session timed out after {timeout_s}s" if timed_out else "Missing result.json",
            "checks": [],
        }
    )
    verdict.setdefault("checks", [])
    if timed_out:
        verdict["passed"] = False
        verdict["checks"].append({
            "id": f"{mode}_process_timeout",
            "status": "fail",
            "detail": f"Timed out after {timeout_s}s",
        })
    passed = (not timed_out) and returncode == 0 and bool(verdict.get("passed")) and log_audit["error_count"] == 0
    stills = [str((run_dir / s).resolve()) for s in verdict.get("stills", [])]
    print(
        f"[legacycheck] {mode} => {'PASS' if passed else 'FAIL'} "
        f"(summary={verdict.get('summary')}, stills={len(stills)}, errors={log_audit['error_count']})",
        flush=True,
    )
    return {
        "mode": mode,
        "player": player_name,
        "world": world_name,
        "language": lang,
        "passed": passed,
        "returncode": returncode,
        "save_dir": str(save),
        "verdict": verdict,
        "log_audit": log_audit,
        "stills": stills,
    }


def main() -> None:
    parser = argparse.ArgumentParser(description="Isolated 1.0.0 -> current singleplayer legacy save compatibility QA")
    parser.add_argument("--tmod", required=True, help="Path to prebuilt Warhammer40kMod.tmod")
    parser.add_argument("--expected-sha256", help="Optional expected SHA-256 hex digest for --tmod")
    parser.add_argument("--legacy-save", default=str(DEFAULT_LEGACY_SAVE), help="Read-only 1.0.0 cleared save directory")
    parser.add_argument("--lang", choices=("zh-Hans", "en-US"), default="zh-Hans")
    parser.add_argument("--skip-fresh-world", action="store_true", help="Skip Session 3 (blank upgraded world carryover)")
    args = parser.parse_args()

    legacy_save = Path(args.legacy_save).expanduser().resolve()
    sources_before = snapshot_legacy_sources(legacy_save)

    job = workspace("legacycheck")
    print(f"[legacycheck] Isolated workspace: {job}", flush=True)
    runtime = Runtime(job)
    ticket = secrets.token_hex(20)
    (job / "ticket").write_text(ticket, encoding="ascii")

    mod_tmod, tmod_info = copy_target_tmod(args.tmod, job, args.expected_sha256)
    print(
        f"[legacycheck] Target .tmod verbatim copy verified:\n"
        f"  source: {tmod_info['source_path']}\n"
        f"  sha256: {tmod_info['sha256']} ({tmod_info['bytes']} bytes)",
        flush=True,
    )
    probe_tmod = build_probe_tmod(runtime, job, mod_tmod)

    sessions: dict[str, dict] = {}

    # Session 1: Load 1.0.0 Ember + Fort -> verify 9/9, equipment, 24/24 natural unlock, cast & hit, normal SaveAndQuit
    sessions["legacy_fort"] = run_client_session(
        runtime, job, mod_tmod, probe_tmod, ticket,
        mode="legacy_fort",
        world_src_dir=legacy_save / "Worlds",
        world_name=LEGACY_WORLD,
        player_src_dir=legacy_save / "Players",
        player_name=LEGACY_PLAYER,
        lang=args.lang,
        timeout_s=240,
    )

    saved_dir = job / "legacy_fort" / "save"
    saved_hashes = {
        "Fort.wld": sha(saved_dir / "Worlds" / f"{LEGACY_WORLD}.wld"),
        "Fort.twld": sha(saved_dir / "Worlds" / f"{LEGACY_WORLD}.twld"),
        "Ember.plr": sha(saved_dir / "Players" / f"{LEGACY_PLAYER}.plr"),
        "Ember.tplr": sha(saved_dir / "Players" / f"{LEGACY_PLAYER}.tplr"),
    }
    tplr_written = saved_hashes["Ember.tplr"] != sources_before["Ember.tplr"]["sha256"]
    sessions["legacy_fort"]["verdict"]["checks"].append({
        "id": "disk_tplr_updated_after_save",
        "status": "pass" if tplr_written else "fail",
        "detail": f"before={sources_before['Ember.tplr']['sha256'][:12]}, after={saved_hashes['Ember.tplr'][:12]}",
    })
    if not tplr_written:
        sessions["legacy_fort"]["verdict"]["passed"] = False
        sessions["legacy_fort"]["passed"] = False

    # Session 2: Cold OS process reload of saved Ember + saved Fort
    if sessions["legacy_fort"]["passed"]:
        sessions["reload_fort"] = run_client_session(
            runtime, job, mod_tmod, probe_tmod, ticket,
            mode="reload_fort",
            world_src_dir=saved_dir / "Worlds",
            world_name=LEGACY_WORLD,
            player_src_dir=saved_dir / "Players",
            player_name=LEGACY_PLAYER,
            lang=args.lang,
            timeout_s=240,
        )

    # Session 3: Saved Ember carrying unlocked state into a fresh blank upgraded world,
    # naturally ranking BlackLegion I -> II -> III via Terminator combat & saving genuinely.
    blank_wg_audit = None
    saved_fresh_hashes = None
    if sessions["legacy_fort"]["passed"] and not args.skip_fresh_world:
        blank_worlds_dir, blank_wg_audit = generate_blank_world(runtime, job, mod_tmod)
        sessions["fresh_world"] = run_client_session(
            runtime, job, mod_tmod, probe_tmod, ticket,
            mode="fresh_world",
            world_src_dir=blank_worlds_dir,
            world_name=BLANK_WORLD,
            player_src_dir=saved_dir / "Players",
            player_name=LEGACY_PLAYER,
            lang=args.lang,
            timeout_s=420,
        )

        fresh_saved_dir = job / "fresh_world" / "save"
        saved_fresh_hashes = {
            f"{BLANK_WORLD}.wld": sha(fresh_saved_dir / "Worlds" / f"{BLANK_WORLD}.wld"),
            f"{BLANK_WORLD}.twld": sha(fresh_saved_dir / "Worlds" / f"{BLANK_WORLD}.twld"),
            f"{LEGACY_PLAYER}.plr": sha(fresh_saved_dir / "Players" / f"{LEGACY_PLAYER}.plr"),
            f"{LEGACY_PLAYER}.tplr": sha(fresh_saved_dir / "Players" / f"{LEGACY_PLAYER}.tplr"),
        }
        fresh_tplr_written = saved_fresh_hashes[f"{LEGACY_PLAYER}.tplr"] != saved_hashes[f"{LEGACY_PLAYER}.tplr"]
        sessions["fresh_world"]["verdict"]["checks"].append({
            "id": "disk_fresh_tplr_updated_after_save",
            "status": "pass" if fresh_tplr_written else "fail",
            "detail": f"before={saved_hashes['Ember.tplr'][:12]}, after={saved_fresh_hashes['Ember.tplr'][:12]}",
        })
        if not fresh_tplr_written:
            sessions["fresh_world"]["verdict"]["passed"] = False
            sessions["fresh_world"]["passed"] = False

        # Session 4: Cold OS process reload of saved Rank III Ember + BlankField
        if sessions["fresh_world"]["passed"]:
            sessions["reload_fresh_rank3"] = run_client_session(
                runtime, job, mod_tmod, probe_tmod, ticket,
                mode="reload_fresh_rank3",
                world_src_dir=fresh_saved_dir / "Worlds",
                world_name=BLANK_WORLD,
                player_src_dir=fresh_saved_dir / "Players",
                player_name=LEGACY_PLAYER,
                lang=args.lang,
                timeout_s=240,
            )

    # Verify original 1.0.0 source files remained byte-for-byte untouched
    sources_after = snapshot_legacy_sources(legacy_save)
    sources_untouched = all(
        sources_before[k]["sha256"] == sources_after[k]["sha256"]
        for k in sources_before
    )
    sessions["legacy_fort"]["verdict"]["checks"].append({
        "id": "legacy_sources_untouched",
        "status": "pass" if sources_untouched else "fail",
        "detail": f"4/4 source files identical under {legacy_save}" if sources_untouched else "Source hash mismatch detected!",
    })
    if not sources_untouched:
        sessions["legacy_fort"]["verdict"]["passed"] = False
        sessions["legacy_fort"]["passed"] = False

    # The game reports the in-process assertions. Include the runner's subsequent
    # disk-write and source-integrity checks in the final per-session totals.
    for session in sessions.values():
        verdict = session["verdict"]
        verdict["probe_summary"] = verdict.get("summary")
        checks = verdict["checks"]
        passed_count = sum(check.get("status") == "pass" for check in checks)
        verdict["summary"] = {"passed": passed_count, "failed": len(checks) - passed_count}
        if passed_count != len(checks):
            session["passed"] = verdict["passed"] = False

    build_probe_audit = audit_log(job / f"build-{PROBE_MOD}.log", "build_probe")
    blank_wg_ok = blank_wg_audit is None or blank_wg_audit["error_count"] == 0
    all_passed = (
        bool(sessions)
        and all(s["passed"] and bool(s["verdict"].get("passed")) for s in sessions.values())
        and build_probe_audit["error_count"] == 0
        and blank_wg_ok
        and sources_untouched
    )

    summary = {
        "timestamp_utc": datetime.now(timezone.utc).isoformat(),
        "job_dir": str(job),
        "target_sha256": tmod_info["sha256"],
        "target_tmod": tmod_info,
        "probe_sha256": sha(probe_tmod),
        "language": args.lang,
        "legacy_sources": {
            "dir": str(legacy_save),
            "untouched": sources_untouched,
            "before": sources_before,
            "after": sources_after,
        },
        "saved_after_session1_sha256": saved_hashes,
        "saved_after_fresh_world_sha256": saved_fresh_hashes,
        "build_logs": {"build_probe": build_probe_audit},
        "blank_worldgen_log": blank_wg_audit,
        "passed": all_passed,
        "sessions": sessions,
    }
    summary_path = job / "summary.json"
    summary_path.write_text(json.dumps(summary, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")
    print(f"[legacycheck] Summary written: {summary_path}", flush=True)
    print(f"[legacycheck] OVERALL: {'PASS' if all_passed else 'FAIL'}", flush=True)
    if not all_passed:
        raise SystemExit(1)


if __name__ == "__main__":
    main()
