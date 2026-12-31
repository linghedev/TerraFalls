#!/usr/bin/env python3
"""
Emperor's Wrath (1.1.0) isolated multiplayer mastery persistence & real disconnect/reconnect runner.

Strictly operates inside obj/masterycheck-*. Never installs into user Mods,
never modifies user saves, never records video/audio, never controls OS desktop,
uses loopback 127.0.0.1 with independent dynamic ports, and manages only its own verified children.
"""
from __future__ import annotations

import argparse
import hashlib
import json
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

PROBE_DIR = Path(__file__).resolve().parent / "MasteryCheck"
PROBE_MOD = "MasteryCheck"
WORLD_NAME = "WrathField"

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


def safe_kill_child(proc: subprocess.Popen, expected_save: Path) -> None:
    """Hard-kill (SIGKILL) ONLY our own verified child process to simulate an abrupt unsaved crash."""
    if proc.poll() is not None:
        return
    try:
        cmd = subprocess.check_output(["ps", "-p", str(proc.pid), "-o", "command="], text=True)
    except Exception:
        return
    marker = f"-tmlsavedirectory {expected_save}"
    if marker not in cmd:
        print(f"[WARN] Refusing to SIGKILL PID {proc.pid}: command mismatch", file=sys.stderr)
        return
    proc.kill()
    proc.wait(timeout=10)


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
        return {"role": role, "exists": False, "error_count": 1, "errors": [f"Missing log {log_path}"], "warning_count": 0, "warnings": [], "benign_warnings": 0}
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
    merger = ROOT / "tools" / "wrath" / "merge_localization.py"
    if not merger.is_file():
        return {"checked": False, "merged_to_copy": False, "reason": "merge_localization.py not found"}
    dry = subprocess.run([sys.executable, "-B", str(merger)], cwd=ROOT, capture_output=True, text=True, timeout=60)
    out_line = (dry.stdout + "\n" + dry.stderr).strip()
    if dry.returncode != 0:
        raise SystemExit(f"merge_localization.py dry-run failed:\n{out_line}")
    needs_merge = not ("zh: +0 ~0" in out_line and "en: +0 ~0" in out_line)
    if not needs_merge:
        return {"checked": True, "merged_to_copy": False, "dry_run": out_line.splitlines()[-1] if out_line else ""}
    loc_out = job / "loc_merged"
    merge_res = subprocess.run(
        [sys.executable, "-B", str(merger), "--output-dir", str(loc_out)],
        cwd=ROOT, capture_output=True, text=True, timeout=60,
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
    print(f"[masterycheck] Merged pending localization into isolated snapshot only: {copied}", flush=True)
    return {"checked": True, "merged_to_copy": True, "files": copied}


def ensure_tmod(runtime: Runtime, job: Path, tmod_arg: str | None, source_arg: str | None, merge_loc: bool) -> tuple[Path, str, dict]:
    if tmod_arg and source_arg:
        raise SystemExit("Pass either --tmod or --source, not both.")
    if tmod_arg:
        src = Path(tmod_arg).expanduser().resolve()
        if not src.is_file() or src.name != f"{MOD}.tmod":
            raise SystemExit(f"Expected {MOD}.tmod file: {src}")
        target = job / "artifacts" / f"{MOD}.tmod"
        target.parent.mkdir(parents=True, exist_ok=True)
        shutil.copyfile(src, target)
        return target, f"tmod:{src}", {"mode": "prebuilt_tmod", "prebuilt_path": str(src)}

    src_dir = Path(source_arg or (ROOT / MOD)).expanduser().resolve()
    if not (src_dir / "build.txt").is_file():
        raise SystemExit(f"Expected mod source directory with build.txt: {src_dir}")
    snapshot = job / "source_snapshot" / MOD
    copy_source_snapshot(src_dir, snapshot)
    loc_info = {"checked": False, "merged_to_copy": False}
    if merge_loc and src_dir == (ROOT / MOD).resolve():
        loc_info = maybe_merge_localization_to_copy(snapshot, job)
    tree_sha = hash_source_tree(snapshot)
    print(f"[masterycheck] Building {MOD} in isolation from snapshot (tree={tree_sha[:12]})", flush=True)
    build_save = job / "build_mod" / "save"
    pkg = runtime.build(snapshot, build_save)
    target = job / "artifacts" / f"{MOD}.tmod"
    target.parent.mkdir(parents=True, exist_ok=True)
    shutil.copyfile(pkg, target)
    return target, f"source:{src_dir}", {
        "mode": "source_snapshot",
        "snapshot_dir": str(snapshot),
        "source_tree_sha256": tree_sha,
        "localization": loc_info,
    }


def build_probe_tmod(runtime: Runtime, job: Path, mod_tmod: Path) -> Path:
    build_save = job / "build_probe" / "save"
    mods = build_save / "Mods"
    mods.mkdir(parents=True, exist_ok=True)
    shutil.copyfile(mod_tmod, mods / f"{MOD}.tmod")
    (mods / "enabled.json").write_text(json.dumps([MOD]), encoding="utf-8")
    print(f"[masterycheck] Building isolated probe {PROBE_MOD}", flush=True)
    pkg = runtime.build(PROBE_DIR, build_save)
    target = job / "artifacts" / f"{PROBE_MOD}.tmod"
    shutil.copyfile(pkg, target)
    return target


def validate_and_copy_fixture(raw: str | None, job: Path) -> tuple[Path, dict]:
    obj_root = (ROOT / "obj").resolve()
    reqs = (
        f"Worlds/{WORLD_NAME}.wld",
        f"Worlds/{WORLD_NAME}.twld",
        "Players/Vanguard.plr",
        "Players/Vanguard.tplr",
        "Players/VanguardB.plr",
        "Players/VanguardB.tplr",
    )
    if raw:
        src = Path(raw).expanduser().resolve()
    else:
        # The random suffix of a prior local run is never portable.
        options = sorted(obj_root.glob("wrathcheck-*/fixture"), key=lambda p: p.stat().st_mtime_ns, reverse=True)
        src = next((p.resolve() for p in options if not p.is_symlink() and obj_root in p.resolve().parents
                    and all((p / r).is_file() and not (p / r).is_symlink() for r in reqs)), None)
        if src is None:
            raise SystemExit("No isolated WrathField fixture. Run tools/wrathcheck/run.py --suite fixture first.")
    if obj_root not in src.parents:
        raise SystemExit(f"--fixture must reside inside {obj_root}: {src}")
    for req in reqs:
        source = src / req
        if not source.is_file() or source.is_symlink() or src not in source.resolve().parents:
            raise SystemExit(f"Incomplete fixture ({req} missing or outside the fixture): {src}")
    dst = job / "fixture_copy"
    for req in reqs:
        (dst / req).parent.mkdir(parents=True, exist_ok=True)
        shutil.copy2(src / req, dst / req)
    hashes = {req: sha(dst / req) for req in reqs}
    return dst, {"source_fixture": str(src), "copied_to": str(dst), "sha256": hashes}


def prepare_save_dir(save: Path, mod_tmod: Path, probe_tmod: Path, lang: str, world_src: Path | None = None, player_src: tuple[Path, str] | None = None) -> None:
    for d in ("Mods", "Players", "Worlds"):
        (save / d).mkdir(parents=True, exist_ok=True)
    shutil.copyfile(mod_tmod, save / "Mods" / f"{MOD}.tmod")
    shutil.copyfile(probe_tmod, save / "Mods" / f"{PROBE_MOD}.tmod")
    (save / "Mods" / "enabled.json").write_text(json.dumps([MOD, PROBE_MOD]), encoding="utf-8")
    (save / "config.json").write_text(json.dumps(make_config(lang), indent=2), encoding="utf-8")
    if world_src is not None:
        for ext in (".wld", ".twld"):
            shutil.copy2(world_src / "Worlds" / (WORLD_NAME + ext), save / "Worlds" / (WORLD_NAME + ext))
    if player_src is not None:
        fix_dir, pname = player_src
        for ext in (".plr", ".tplr"):
            shutil.copy2(fix_dir / "Players" / (pname + ext), save / "Players" / (pname + ext))


def wait_file(path: Path, timeout: float) -> bool:
    deadline = time.monotonic() + timeout
    while time.monotonic() < deadline:
        if path.is_file():
            return True
        time.sleep(0.2)
    return False


def hash_player_files(save: Path, pname: str) -> dict:
    return {
        f"{pname}.plr": sha(save / "Players" / f"{pname}.plr"),
        f"{pname}.tplr": sha(save / "Players" / f"{pname}.tplr"),
    }


def load_json_or_missing(path: Path) -> dict:
    if path.is_file():
        return json.loads(path.read_text(encoding="utf-8"))
    return {"passed": False, "reason": f"Missing {path.name}"}


def main() -> None:
    parser = argparse.ArgumentParser(description="Isolated multiplayer mastery & reconnect verifier (obj/masterycheck-*)")
    parser.add_argument("--tmod", help="Path to prebuilt Warhammer40kMod.tmod")
    parser.add_argument("--source", help="Path to Warhammer40kMod source dir (default: Warhammer40kMod)")
    parser.add_argument("--fixture", help="Isolated WrathField fixture under obj/ (default: newest complete wrathcheck fixture)")
    parser.add_argument("--lang", choices=("zh-Hans", "en-US"), default="zh-Hans")
    parser.add_argument("--no-merge-loc", action="store_true", help="Do not auto-merge pending localization into isolated copy")
    args = parser.parse_args()

    job = workspace("masterycheck")
    print(f"[masterycheck] Isolated workspace: {job}", flush=True)
    runtime = Runtime(job)
    ticket = secrets.token_hex(20)
    (job / "ticket").write_text(ticket, encoding="ascii")
    sync_dir = job / "sync"
    sync_dir.mkdir(parents=True, exist_ok=True)

    mod_tmod, mod_origin, build_info = ensure_tmod(runtime, job, args.tmod, args.source, merge_loc=not args.no_merge_loc)
    mod_sha = sha(mod_tmod)
    probe_tmod = build_probe_tmod(runtime, job, mod_tmod)
    probe_sha = sha(probe_tmod)
    fixture_copy, fixture_info = validate_and_copy_fixture(args.fixture, job)

    saves_root = job / "saves"
    runs_root = job / "runs"
    p1_save = saves_root / "P1"
    p2_save = saves_root / "P2"
    host_a_save = saves_root / "HostA"
    host_b_save = saves_root / "HostB"

    prepare_save_dir(p1_save, mod_tmod, probe_tmod, args.lang, player_src=(fixture_copy, "Vanguard"))
    prepare_save_dir(p2_save, mod_tmod, probe_tmod, args.lang, player_src=(fixture_copy, "VanguardB"))
    prepare_save_dir(host_a_save, mod_tmod, probe_tmod, args.lang, world_src=fixture_copy)
    prepare_save_dir(host_b_save, mod_tmod, probe_tmod, args.lang, world_src=fixture_copy)

    def make_env(role: str, run_dir: Path, port: int) -> dict:
        run_dir.mkdir(parents=True, exist_ok=True)
        return runtime.env | {
            "SteamAppId": "1281930",
            "MASTERY_JOB_DIR": str(job),
            "MASTERY_RUN_DIR": str(run_dir),
            "MASTERY_KEY": ticket,
            "MASTERY_ROLE": role,
            "MASTERY_PORT": str(port),
            "MASTERY_LANG": args.lang,
        }

    file_snapshots: dict[str, dict] = {
        "initial_100": {
            "P1": hash_player_files(p1_save, "Vanguard"),
            "P2": hash_player_files(p2_save, "VanguardB"),
        }
    }
    python_checks: list[dict] = []

    def add_py_check(cid: str, ok: bool, detail: str) -> None:
        python_checks.append({"id": cid, "status": "pass" if ok else "fail", "detail": detail})
        print(f"[masterycheck] py-check {cid} => {'PASS' if ok else 'FAIL'} ({detail})", flush=True)

    # ==================== HOST A (Phases 1, 2, 3) ====================
    port_a = free_port()
    host_a_run = runs_root / "host_a"
    host_a_run.mkdir(parents=True, exist_ok=True)
    host_a_log = host_a_run / "server.log"
    host_a_args = runtime.args(
        host_a_save, "-server", "-nosteam", "-noupnp",
        "-ip", "127.0.0.1", "-port", str(port_a), "-maxplayers", "4",
        "-world", str(host_a_save / "Worlds" / f"{WORLD_NAME}.wld"),
    )

    p1_p12_run = runs_root / "p1_phase1_2"
    p2_p1_run = runs_root / "p2_phase1"
    p1_p3_run = runs_root / "p1_phase3"
    for d in (p1_p12_run, p2_p1_run, p1_p3_run):
        d.mkdir(parents=True, exist_ok=True)

    print(f"[masterycheck] Starting HostA on 127.0.0.1:{port_a} (Phases 1-3)", flush=True)
    ready_a = threading.Event()
    p1_proc = p2_proc = p1_p3_proc = None
    with host_a_log.open("w", encoding="utf-8") as hout, subprocess.Popen(
        host_a_args, cwd=runtime.home, env=make_env("host_a", host_a_run, port_a),
        stdout=subprocess.PIPE, stderr=subprocess.STDOUT, stdin=subprocess.PIPE,
        text=True, errors="replace",
    ) as host_a_proc:
        def watch_a():
            assert host_a_proc.stdout is not None
            for line in host_a_proc.stdout:
                hout.write(line)
                if "Server started" in line or "服务器已启动" in line:
                    hout.flush()
                    ready_a.set()
            ready_a.set()

        t_a = threading.Thread(target=watch_a, daemon=True)
        t_a.start()
        try:
            if not ready_a.wait(180) or host_a_proc.poll() is not None:
                raise SystemExit(f"HostA failed to start. See {host_a_log}")

            # Phase 1 + Phase 2 (P1 in-process SaveAndQuit + rejoin1 + abrupt crash, P2 DarkAngels + SaveAndQuit)
            p1_args = runtime.args(p1_save, "-join", "127.0.0.1", "-port", str(port_a), "-player", str(p1_save / "Players" / "Vanguard.plr"))
            p2_args = runtime.args(p2_save, "-join", "127.0.0.1", "-port", str(port_a), "-player", str(p2_save / "Players" / "VanguardB.plr"))

            print("[masterycheck] Launching P1 (Phase 1+2) and P2 (Phase 1) against HostA", flush=True)
            with (p1_p12_run / "client.log").open("w", encoding="utf-8") as p1out, \
                 (p2_p1_run / "client.log").open("w", encoding="utf-8") as p2out:
                p1_proc = subprocess.Popen(p1_args, cwd=runtime.home, env=make_env("p1_phase1_2", p1_p12_run, port_a), stdout=p1out, stderr=subprocess.STDOUT)
                time.sleep(2.5)
                p2_proc = subprocess.Popen(p2_args, cwd=runtime.home, env=make_env("p2_phase1", p2_p1_run, port_a), stdout=p2out, stderr=subprocess.STDOUT)

                crash_marker = sync_dir / "p1_expected_after_crash.json"
                p1_result_marker = p1_p12_run / "result.json"
                p1_killed = False
                deadline = time.monotonic() + 240
                while time.monotonic() < deadline:
                    if not p1_killed and crash_marker.is_file() and p1_result_marker.is_file() and p1_proc.poll() is None:
                        time.sleep(0.25)
                        print("[masterycheck] Triggering verified SIGKILL on P1 (abrupt unsaved client disconnect)", flush=True)
                        safe_kill_child(p1_proc, p1_save)
                        p1_killed = True
                    if p1_proc.poll() is not None and p2_proc.poll() is not None:
                        break
                    time.sleep(0.3)

            if p1_proc.poll() is None:
                safe_stop_child(p1_proc, p1_save)
            if p2_proc.poll() is None:
                safe_stop_child(p2_proc, p2_save)

            # Wait for HostA to observe P1's abrupt disconnect and cache ServerSessionRecord
            abrupt_ack_ok = wait_file(sync_dir / "ack_p1_abrupt_disc.json", 25.0)
            file_snapshots["after_phase1_2_abrupt_crash"] = {
                "P1": hash_player_files(p1_save, "Vanguard"),
                "P2": hash_player_files(p2_save, "VanguardB"),
            }

            p1_disk_save1 = load_json_or_missing(sync_dir / "p1_disk_after_save1.json")
            sha_save1 = p1_disk_save1.get("tplrSha")
            sha_initial_p1 = file_snapshots["initial_100"]["P1"]["Vanguard.tplr"]
            sha_after_crash_p1 = file_snapshots["after_phase1_2_abrupt_crash"]["P1"]["Vanguard.tplr"]
            sha_initial_p2 = file_snapshots["initial_100"]["P2"]["VanguardB.tplr"]
            sha_after_p2 = file_snapshots["after_phase1_2_abrupt_crash"]["P2"]["VanguardB.tplr"]

            add_py_check(
                "tplr_changed_on_graceful_save1",
                bool(sha_save1) and sha_save1 != sha_initial_p1 and sha_after_p2 != sha_initial_p2,
                f"P1 init={sha_initial_p1[:12]} -> save1={str(sha_save1)[:12]}; P2 init={sha_initial_p2[:12]} -> save={sha_after_p2[:12]}",
            )
            add_py_check(
                "tplr_unchanged_on_abrupt_crash",
                abrupt_ack_ok and bool(sha_save1) and sha_after_crash_p1 == sha_save1,
                f"abruptAck={abrupt_ack_ok}, save1={str(sha_save1)[:12]}, afterCrash={sha_after_crash_p1[:12]}",
            )

            # Phase 3: Fresh OS process P1 reconnects to SAME HostA
            print("[masterycheck] Launching P1 (Phase 3: fresh OS reconnect to SAME HostA)", flush=True)
            with (p1_p3_run / "client.log").open("w", encoding="utf-8") as p3out:
                p1_p3_proc = subprocess.Popen(p1_args, cwd=runtime.home, env=make_env("p1_phase3", p1_p3_run, port_a), stdout=p3out, stderr=subprocess.STDOUT)
                deadline = time.monotonic() + 200
                while time.monotonic() < deadline and p1_p3_proc.poll() is None:
                    time.sleep(0.4)
            if p1_p3_proc.poll() is None:
                safe_stop_child(p1_p3_proc, p1_save)

            wait_file(host_a_run / "result.json", 15.0)
            file_snapshots["after_phase3_graceful_save"] = {
                "P1": hash_player_files(p1_save, "Vanguard"),
                "P2": hash_player_files(p2_save, "VanguardB"),
            }
            sha_after_p3 = file_snapshots["after_phase3_graceful_save"]["P1"]["Vanguard.tplr"]
            add_py_check(
                "tplr_updated_after_phase3_recovery_save",
                bool(sha_save1) and sha_after_p3 != sha_save1,
                f"save1={str(sha_save1)[:12]} -> phase3Save={sha_after_p3[:12]}",
            )

            if host_a_proc.poll() is None and host_a_proc.stdin is not None:
                try:
                    host_a_proc.stdin.write("exit\n")
                    host_a_proc.stdin.flush()
                    host_a_proc.wait(30)
                except Exception:
                    pass
        finally:
            if p1_proc is not None:
                safe_stop_child(p1_proc, p1_save)
            if p2_proc is not None:
                safe_stop_child(p2_proc, p2_save)
            if p1_p3_proc is not None:
                safe_stop_child(p1_p3_proc, p1_save)
            safe_stop_child(host_a_proc, host_a_save)
            t_a.join(10)

    # ==================== HOST B (Phase 4: Fresh Server, Empty RAM Cache) ====================
    port_b = free_port()
    host_b_run = runs_root / "host_b"
    p1_p4_run = runs_root / "p1_phase4"
    p2_p4_run = runs_root / "p2_phase4"
    for d in (host_b_run, p1_p4_run, p2_p4_run):
        d.mkdir(parents=True, exist_ok=True)
    host_b_log = host_b_run / "server.log"
    host_b_args = runtime.args(
        host_b_save, "-server", "-nosteam", "-noupnp",
        "-ip", "127.0.0.1", "-port", str(port_b), "-maxplayers", "4",
        "-world", str(host_b_save / "Worlds" / f"{WORLD_NAME}.wld"),
    )

    print(f"[masterycheck] Starting fresh HostB on 127.0.0.1:{port_b} (Phase 4: empty server cache)", flush=True)
    ready_b = threading.Event()
    p1_b_proc = p2_b_proc = None
    with host_b_log.open("w", encoding="utf-8") as hout, subprocess.Popen(
        host_b_args, cwd=runtime.home, env=make_env("host_b", host_b_run, port_b),
        stdout=subprocess.PIPE, stderr=subprocess.STDOUT, stdin=subprocess.PIPE,
        text=True, errors="replace",
    ) as host_b_proc:
        def watch_b():
            assert host_b_proc.stdout is not None
            for line in host_b_proc.stdout:
                hout.write(line)
                if "Server started" in line or "服务器已启动" in line:
                    hout.flush()
                    ready_b.set()
            ready_b.set()

        t_b = threading.Thread(target=watch_b, daemon=True)
        t_b.start()
        try:
            if not ready_b.wait(180) or host_b_proc.poll() is not None:
                raise SystemExit(f"HostB failed to start. See {host_b_log}")

            p1_b_args = runtime.args(p1_save, "-join", "127.0.0.1", "-port", str(port_b), "-player", str(p1_save / "Players" / "Vanguard.plr"))
            p2_b_args = runtime.args(p2_save, "-join", "127.0.0.1", "-port", str(port_b), "-player", str(p2_save / "Players" / "VanguardB.plr"))

            print("[masterycheck] Launching P1 & P2 (Phase 4) against fresh HostB", flush=True)
            with (p1_p4_run / "client.log").open("w", encoding="utf-8") as p1out, \
                 (p2_p4_run / "client.log").open("w", encoding="utf-8") as p2out:
                p1_b_proc = subprocess.Popen(p1_b_args, cwd=runtime.home, env=make_env("p1_phase4", p1_p4_run, port_b), stdout=p1out, stderr=subprocess.STDOUT)
                time.sleep(2.5)
                p2_b_proc = subprocess.Popen(p2_b_args, cwd=runtime.home, env=make_env("p2_phase4", p2_p4_run, port_b), stdout=p2out, stderr=subprocess.STDOUT)

                deadline = time.monotonic() + 240
                while time.monotonic() < deadline:
                    if p1_b_proc.poll() is not None and p2_b_proc.poll() is not None:
                        break
                    time.sleep(0.4)

            if p1_b_proc.poll() is None:
                safe_stop_child(p1_b_proc, p1_save)
            if p2_b_proc.poll() is None:
                safe_stop_child(p2_b_proc, p2_save)

            wait_file(host_b_run / "result.json", 15.0)
            file_snapshots["after_phase4_hostb_save"] = {
                "P1": hash_player_files(p1_save, "Vanguard"),
                "P2": hash_player_files(p2_save, "VanguardB"),
            }
            if host_b_proc.poll() is None and host_b_proc.stdin is not None:
                try:
                    host_b_proc.stdin.write("exit\n")
                    host_b_proc.stdin.flush()
                    host_b_proc.wait(30)
                except Exception:
                    pass
        finally:
            if p1_b_proc is not None:
                safe_stop_child(p1_b_proc, p1_save)
            if p2_b_proc is not None:
                safe_stop_child(p2_b_proc, p2_save)
            safe_stop_child(host_b_proc, host_b_save)
            t_b.join(10)

    # ==================== VERDICT & LOG AUDIT ====================
    verdicts = {
        "host_a": load_json_or_missing(host_a_run / "result.json"),
        "p1_phase1_2": load_json_or_missing(p1_p12_run / "result.json"),
        "p2_phase1": load_json_or_missing(p2_p1_run / "result.json"),
        "p1_phase3": load_json_or_missing(p1_p3_run / "result.json"),
        "host_b": load_json_or_missing(host_b_run / "result.json"),
        "p1_phase4": load_json_or_missing(p1_p4_run / "result.json"),
        "p2_phase4": load_json_or_missing(p2_p4_run / "result.json"),
    }
    log_audits = {
        "host_a": audit_log(host_a_log, "host_a_server"),
        "p1_phase1_2": audit_log(p1_p12_run / "client.log", "p1_phase1_2_client"),
        "p2_phase1": audit_log(p2_p1_run / "client.log", "p2_phase1_client"),
        "p1_phase3": audit_log(p1_p3_run / "client.log", "p1_phase3_client"),
        "host_b": audit_log(host_b_log, "host_b_server"),
        "p1_phase4": audit_log(p1_p4_run / "client.log", "p1_phase4_client"),
        "p2_phase4": audit_log(p2_p4_run / "client.log", "p2_phase4_client"),
    }
    total_log_errors = sum(a["error_count"] for a in log_audits.values())
    py_passed = all(c["status"] == "pass" for c in python_checks)
    all_verdicts_passed = all(bool(v.get("passed")) for v in verdicts.values())
    overall = all_verdicts_passed and py_passed and total_log_errors == 0

    summary = {
        "timestamp_utc": datetime.now(timezone.utc).isoformat(),
        "job_dir": str(job),
        "target_origin": mod_origin,
        "target_sha256": mod_sha,
        "probe_sha256": probe_sha,
        "build_info": build_info,
        "language": args.lang,
        "ports": {"host_a": port_a, "host_b": port_b},
        "fixture": fixture_info,
        "player_file_snapshots": file_snapshots,
        "python_checks": python_checks,
        "verdicts": verdicts,
        "log_audits": log_audits,
        "total_log_errors": total_log_errors,
        "passed": overall,
    }
    summary_path = job / "summary.json"
    summary_path.write_text(json.dumps(summary, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")
    print(f"[masterycheck] Summary written: {summary_path}", flush=True)
    for name, v in verdicts.items():
        print(f"  - {name}: {'PASS' if v.get('passed') else 'FAIL'} ({v.get('reason')})", flush=True)
    print(f"[masterycheck] Log errors: {total_log_errors} | OVERALL: {'PASS' if overall else 'FAIL'}", flush=True)
    if not overall:
        raise SystemExit(1)


if __name__ == "__main__":
    main()
