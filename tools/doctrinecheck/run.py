#!/usr/bin/env python3
"""
Isolated single-player live QA harness for Emperor's Wrath (1.1.0) 24 Legion Doctrines.

Strictly operates inside obj/doctrinecheck-*.
- Never modifies official source code, other scripts, or user saves/Mods.
- Never controls desktop/global input, never accesses public network, never records video/audio.
- Captures in-process PNG stills via FNA backbuffer inside the muted 1280x720 test window.
"""
from __future__ import annotations

import argparse
import hashlib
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

PROBE_DIR = Path(__file__).resolve().parent / "DoctrineCheck"
PROBE_MOD = "DoctrineCheck"
WORLD_NAME = "DoctrineField"
WORLD_SEED = "1.1.1.24001"
LEGIONS_JSON = ROOT / "production" / "EmperorsWrath" / "legions.json"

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


def hash_tree(root: Path) -> tuple[str, dict[str, str]]:
    h = hashlib.sha256()
    doctrine_hashes: dict[str, str] = {}
    ignore_dirs = {"obj", "bin", ".git", "__pycache__"}
    files = []
    for p in sorted(root.rglob("*")):
        if not p.is_file():
            continue
        rel = p.relative_to(root)
        if any(part in ignore_dirs or part.startswith(".") for part in rel.parts):
            continue
        if p.suffix in (".tmod", ".zip", ".pyc", ".user", ".suo"):
            continue
        files.append((rel.as_posix(), p))
    for rel_str, p in files:
        data = p.read_bytes()
        fh = hashlib.sha256(data).hexdigest()
        h.update(f"{rel_str}\0{fh}\n".encode("utf-8"))
        if "Doctrines/" in rel_str or rel_str.startswith("Localization/"):
            doctrine_hashes[rel_str] = fh
    return h.hexdigest(), doctrine_hashes


def format_hjson_value(val: str) -> str:
    # Always JSON-quote values to guarantee HJSON safety with colons, quotes, brackets, braces, etc.
    return json.dumps(val, ensure_ascii=False)


def render_nested_hjson(tree: dict, indent: int = 0) -> list[str]:
    lines: list[str] = []
    pad = "\t" * indent
    for k, v in tree.items():
        if isinstance(v, dict):
            lines.append(f"{pad}{k}: {{")
            lines.extend(render_nested_hjson(v, indent + 1))
            lines.append(f"{pad}}}")
        else:
            lines.append(f"{pad}{k}: {format_hjson_value(str(v))}")
    return lines


def insert_into_block(text: str, block_name: str, extra_lines: list[str]) -> str:
    if not extra_lines:
        return text
    pattern = re.compile(rf"(?ms)^({re.escape(block_name)}:\s*\{{.*?)(^\}})", re.MULTILINE)
    m = pattern.search(text)
    if not m:
        block = f"\n{block_name}: {{\n" + "\n".join(extra_lines) + "\n}\n"
        return text + block
    insert_pos = m.start(2)
    addition = "".join(line + "\n" for line in extra_lines)
    return text[:insert_pos] + addition + text[insert_pos:]


def merge_legions_json_into_hjson(hjson_path: Path, data: dict[str, dict[str, str]], lang_key: str) -> int:
    text = hjson_path.read_text(encoding="utf-8")
    if "\nDoctrines:" in text or text.startswith("Doctrines:"):
        return 0

    keybind_lines: list[str] = []
    proj_lines: list[str] = []
    doctrines_tree: dict = {}
    added = 0

    for flat_key, pair in data.items():
        val = pair[lang_key]
        if flat_key.startswith("Keybinds."):
            sub = flat_key[len("Keybinds."):]
            if sub not in text:
                keybind_lines.append(f"\t{sub}: {format_hjson_value(val)}")
                added += 1
        elif flat_key.startswith("Projectiles."):
            sub = flat_key[len("Projectiles."):]
            if sub not in text:
                proj_lines.append(f"\t{sub}: {format_hjson_value(val)}")
                added += 1
        elif flat_key.startswith("Doctrines."):
            parts = flat_key.split(".")
            cur = doctrines_tree
            for part in parts[1:-1]:
                cur = cur.setdefault(part, {})
            cur[parts[-1]] = val
            added += 1

    text = insert_into_block(text, "Keybinds", keybind_lines)
    text = insert_into_block(text, "Projectiles", proj_lines)
    if doctrines_tree:
        block_lines = render_nested_hjson({"Doctrines": doctrines_tree}, 0)
        text = text.rstrip() + "\n\n" + "\n".join(block_lines) + "\n"

    hjson_path.write_text(text, encoding="utf-8")
    return added


def prepare_snapshot(source_dir: Path, job: Path, merge_hjson: bool) -> tuple[Path, dict]:
    snap_dir = job / "snapshot" / MOD
    snap_dir.parent.mkdir(parents=True, exist_ok=True)
    shutil.copytree(
        source_dir,
        snap_dir,
        ignore=shutil.ignore_patterns("obj", "bin", ".*", "*.user", "*.suo", "*.tmod", "*.zip", "*.pyc", "__pycache__"),
    )
    orig_tree_sha, orig_doctrine_hashes = hash_tree(snap_dir)

    zh_path = snap_dir / "Localization" / "zh-Hans_Mods.Warhammer40kMod.hjson"
    en_path = snap_dir / "Localization" / "en-US_Mods.Warhammer40kMod.hjson"
    zh_had_doctrines = "Doctrines:" in zh_path.read_text(encoding="utf-8")
    en_had_doctrines = "Doctrines:" in en_path.read_text(encoding="utf-8")

    merged_zh = 0
    merged_en = 0
    legions_json_sha = sha(LEGIONS_JSON) if LEGIONS_JSON.is_file() else None
    if merge_hjson and LEGIONS_JSON.is_file() and (not zh_had_doctrines or not en_had_doctrines):
        legions_data = json.loads(LEGIONS_JSON.read_text(encoding="utf-8"))
        if not zh_had_doctrines:
            merged_zh = merge_legions_json_into_hjson(zh_path, legions_data, "zh")
        if not en_had_doctrines:
            merged_en = merge_legions_json_into_hjson(en_path, legions_data, "en")

    final_tree_sha, final_doctrine_hashes = hash_tree(snap_dir)
    info = {
        "source_dir": str(source_dir),
        "snapshot_dir": str(snap_dir),
        "source_tree_sha256": orig_tree_sha,
        "snapshot_tree_sha256": final_tree_sha,
        "legions_json_sha256": legions_json_sha,
        "working_tree_hjson_merged": {"zh": zh_had_doctrines, "en": en_had_doctrines},
        "snapshot_hjson_keys_merged": {"zh": merged_zh, "en": merged_en},
        "doctrine_file_hashes": orig_doctrine_hashes,
        "snapshot_localization_hashes": {
            k: v for k, v in final_doctrine_hashes.items() if k.startswith("Localization/")
        },
    }
    return snap_dir, info


def audit_log(log_path: Path, role: str) -> dict:
    if not log_path.is_file():
        return {
            "role": role,
            "exists": False,
            "error_count": 1,
            "errors": [f"Missing log {log_path}"],
            "key_not_found_count": 0,
            "key_not_found_lines": [],
            "silent_exception_count": 0,
            "warning_count": 0,
            "warnings": [],
            "benign_warnings": 0,
        }
    text = log_path.read_text(encoding="utf-8", errors="replace")
    errors = []
    warnings = []
    key_not_found = []
    silent_exc = 0
    benign = 0
    for line in text.splitlines():
        if "KeyNotFoundException" in line:
            key_not_found.append(line.strip())
        if "静默捕获异常" in line or "Silently Caught Exception" in line:
            silent_exc += 1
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
        "key_not_found_count": len(key_not_found),
        "key_not_found_lines": key_not_found[:20],
        "silent_exception_count": silent_exc,
        "warning_count": len(warnings),
        "warnings": warnings[:20],
        "benign_warnings": benign,
    }


def copy_tmod_artifact(tmod_path: Path, job: Path, expected_sha256: str | None = None) -> tuple[Path, dict]:
    src = tmod_path.expanduser().resolve()
    if not src.is_file():
        raise SystemExit(f"Expected existing .tmod file: {src}")
    if src.suffix.lower() != ".tmod":
        raise SystemExit(f"Expected .tmod file extension: {src}")

    input_sha = sha(src)
    if expected_sha256:
        norm_expected = expected_sha256.strip().lower()
        if input_sha.lower() != norm_expected:
            raise SystemExit(
                f"SHA-256 mismatch for {src}: expected {norm_expected}, got {input_sha}"
            )

    target = job / "artifacts" / f"{MOD}.tmod"
    target.parent.mkdir(parents=True, exist_ok=True)
    shutil.copyfile(src, target)
    copied_sha = sha(target)
    if copied_sha != input_sha:
        raise SystemExit(
            f"Verbatim copy SHA-256 mismatch: input={input_sha}, copied={copied_sha}"
        )

    info = {
        "input_tmod_path": str(src),
        "copied_tmod_path": str(target),
        "input_sha256": input_sha,
        "copied_sha256": copied_sha,
        "expected_sha256": expected_sha256.strip().lower() if expected_sha256 else None,
        "bytes": target.stat().st_size,
        "sha256_verified": copied_sha == input_sha,
    }
    return target, info


def build_mod_tmod(runtime: Runtime, job: Path, snap_dir: Path) -> Path:
    print(f"[doctrinecheck] Building {MOD} from isolated snapshot {snap_dir}", flush=True)
    build_save = job / "build_mod" / "save"
    pkg = runtime.build(snap_dir, build_save)
    target = job / "artifacts" / f"{MOD}.tmod"
    target.parent.mkdir(parents=True, exist_ok=True)
    shutil.copyfile(pkg, target)
    return target


def build_probe_tmod(runtime: Runtime, job: Path, mod_tmod: Path) -> Path:
    build_save = job / "build_probe" / "save"
    mods = build_save / "Mods"
    mods.mkdir(parents=True, exist_ok=True)
    shutil.copyfile(mod_tmod, mods / f"{MOD}.tmod")
    (mods / "enabled.json").write_text(json.dumps([MOD]), encoding="utf-8")
    print(f"[doctrinecheck] Building isolated probe {PROBE_MOD}", flush=True)
    pkg = runtime.build(PROBE_DIR, build_save)
    target = job / "artifacts" / f"{PROBE_MOD}.tmod"
    shutil.copyfile(pkg, target)
    return target


def prepare_fixture(runtime: Runtime, job: Path, mod_tmod: Path, probe_tmod: Path, ticket: str) -> tuple[Path, dict]:
    fixture = job / "fixture"
    (fixture / "Worlds").mkdir(parents=True, exist_ok=True)
    (fixture / "Players").mkdir(parents=True, exist_ok=True)

    # 1. Generate clean world with ONLY Warhammer40kMod enabled (no probe)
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
    print(f"[doctrinecheck] Generating isolated world {WORLD_NAME} (127.0.0.1:{port})", flush=True)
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
            safe_stop_child(server, wg_save)
            t.join(10)

    if server.returncode != 0 or not world.is_file() or not world.with_suffix(".twld").is_file():
        raise SystemExit(f"World save incomplete. See {wg_log}")

    shutil.copy2(world, fixture / "Worlds" / world.name)
    shutil.copy2(world.with_suffix(".twld"), fixture / "Worlds" / world.with_suffix(".twld").name)

    # 2. Create two clean isolated local characters (BrotherAlpha, BrotherBeta)
    prep_run = job / "prep_players"
    prep_save = prep_run / "save"
    (prep_save / "Mods").mkdir(parents=True, exist_ok=True)
    shutil.copyfile(mod_tmod, prep_save / "Mods" / f"{MOD}.tmod")
    shutil.copyfile(probe_tmod, prep_save / "Mods" / f"{PROBE_MOD}.tmod")
    (prep_save / "Mods" / "enabled.json").write_text(json.dumps([MOD, PROBE_MOD]), encoding="utf-8")
    (prep_save / "config.json").write_text(json.dumps(make_config("zh-Hans"), indent=2), encoding="utf-8")

    env = runtime.env | {
        "SteamAppId": "1281930",
        "DOCTRINE_JOB_DIR": str(job),
        "DOCTRINE_RUN_DIR": str(prep_run),
        "DOCTRINE_KEY": ticket,
        "DOCTRINE_MODE": "prep_players",
        "DOCTRINE_LANG": "zh-Hans",
    }
    prep_log = prep_run / "client.log"
    print("[doctrinecheck] Creating isolated local characters BrotherAlpha & BrotherBeta", flush=True)
    with prep_log.open("w", encoding="utf-8") as out:
        res = subprocess.run(runtime.args(prep_save), cwd=runtime.home, env=env,
                             stdout=out, stderr=subprocess.STDOUT, timeout=150)
    prep_verdict = prep_run / "result.json"
    if res.returncode != 0 or not prep_verdict.is_file() or not json.loads(prep_verdict.read_text()).get("passed"):
        raise SystemExit(f"Player fixture creation failed. See {prep_run}")

    for name in ("BrotherAlpha", "BrotherBeta"):
        for ext in (".plr", ".tplr"):
            src = prep_save / "Players" / (name + ext)
            if not src.is_file():
                raise SystemExit(f"Missing generated player file: {src}")
            shutil.copy2(src, fixture / "Players" / src.name)

    return fixture, {
        "fixture_dir": str(fixture),
        "world": f"{WORLD_NAME}.wld",
        "players": ["BrotherAlpha.plr", "BrotherBeta.plr"],
        "worldgen_log": audit_log(wg_log, "worldgen_server"),
        "prep_log": audit_log(prep_log, "prep_players_client"),
    }


def run_client_session(
    runtime: Runtime,
    job: Path,
    mod_tmod: Path,
    probe_tmod: Path,
    world_src_dir: Path,
    player_src_dir: Path,
    ticket: str,
    mode: str,
    player_name: str,
    lang: str,
    timeout_s: int = 300,
) -> dict:
    run_dir = job / mode
    save = run_dir / "save"
    for d in ("Mods", "Players", "Worlds"):
        (save / d).mkdir(parents=True, exist_ok=True)
    shutil.copyfile(mod_tmod, save / "Mods" / f"{MOD}.tmod")
    shutil.copyfile(probe_tmod, save / "Mods" / f"{PROBE_MOD}.tmod")
    (save / "Mods" / "enabled.json").write_text(json.dumps([MOD, PROBE_MOD]), encoding="utf-8")
    (save / "config.json").write_text(json.dumps(make_config(lang), indent=2), encoding="utf-8")
    if mode == "night_zh":
        configs = save / "ModConfigs"
        configs.mkdir(exist_ok=True)
        (configs / f"{MOD}_BattleOptions.json").write_text(
            json.dumps({"ReduceFlashes": True, "CameraImpulse": 0}), encoding="utf-8")

    # Verify fresh save directory has no pre-existing input profiles.json (reproduces P1-1 first-frame state)
    input_profiles = save / "input profiles.json"
    if input_profiles.exists():
        raise SystemExit(f"Unexpected pre-existing input profiles.json in isolated save: {input_profiles}")

    for ext in (".plr", ".tplr"):
        shutil.copy2(player_src_dir / (player_name + ext), save / "Players" / (player_name + ext))
    for ext in (".wld", ".twld"):
        shutil.copy2(world_src_dir / (WORLD_NAME + ext), save / "Worlds" / (WORLD_NAME + ext))

    env = runtime.env | {
        "SteamAppId": "1281930",
        "DOCTRINE_JOB_DIR": str(job),
        "DOCTRINE_RUN_DIR": str(run_dir),
        "DOCTRINE_KEY": ticket,
        "DOCTRINE_MODE": mode,
        "DOCTRINE_PLAYER": player_name,
        "DOCTRINE_LANG": lang,
    }
    log_file = run_dir / "client.log"
    print(f"[doctrinecheck] Running session '{mode}' (player={player_name}, lang={lang})", flush=True)
    with log_file.open("w", encoding="utf-8") as out:
        proc = subprocess.run(runtime.args(save), cwd=runtime.home, env=env,
                              stdout=out, stderr=subprocess.STDOUT, timeout=timeout_s)

    log_audit = audit_log(log_file, f"{mode}_client")
    verdict_path = run_dir / "result.json"
    verdict = json.loads(verdict_path.read_text(encoding="utf-8")) if verdict_path.is_file() else {"passed": False, "reason": "Missing result.json"}
    passed = (
        proc.returncode == 0
        and bool(verdict.get("passed"))
        and log_audit["error_count"] == 0
        and log_audit["key_not_found_count"] == 0
    )
    out_doc = {
        "mode": mode,
        "player": player_name,
        "language": lang,
        "fresh_input_profiles_before_launch": True,
        "passed": passed,
        "returncode": proc.returncode,
        "verdict": verdict,
        "log_audit": log_audit,
        "stills": [str((run_dir / s).resolve()) for s in verdict.get("stills", [])],
    }
    if (run_dir / "sweep24.json").is_file():
        out_doc["sweep24_path"] = str((run_dir / "sweep24.json").resolve())
    print(
        f"[doctrinecheck] {mode} => {'PASS' if passed else 'FAIL'} "
        f"(summary={verdict.get('summary')}, stills={len(out_doc['stills'])}, errors={log_audit['error_count']})",
        flush=True,
    )
    return out_doc


def main() -> None:
    parser = argparse.ArgumentParser(description="Isolated single-player live QA for 24 Legion Doctrines")
    parser.add_argument("--source", help="Path to Warhammer40kMod source directory (defaults to ./Warhammer40kMod)")
    parser.add_argument("--tmod", help="Path to a prebuilt Warhammer40kMod.tmod binary to copy verbatim and verify SHA-256")
    parser.add_argument("--expected-sha256", help="Optional expected SHA-256 hex digest when using --tmod")
    parser.add_argument("--with-night", action="store_true", help="Repeat the 24 casts at night with reduced flashes and no shake")
    parser.add_argument("--no-merge-hjson", action="store_true", help="Do not merge production/EmperorsWrath/legions.json into snapshot HJSON")
    args = parser.parse_args()

    if args.tmod and args.source:
        raise SystemExit("Cannot specify both --source and --tmod; choose one input mode.")

    job = workspace("doctrinecheck")
    print(f"[doctrinecheck] Isolated workspace: {job}", flush=True)
    runtime = Runtime(job)
    ticket = secrets.token_hex(20)
    (job / "ticket").write_text(ticket, encoding="ascii")

    snap_info: dict | None = None
    tmod_info: dict | None = None
    if args.tmod:
        mod_tmod, tmod_info = copy_tmod_artifact(Path(args.tmod), job, args.expected_sha256)
        print(
            f"[doctrinecheck] Using prebuilt .tmod verbatim: {tmod_info['input_tmod_path']}\n"
            f"[doctrinecheck] Verified SHA-256: {tmod_info['copied_sha256']} ({tmod_info['bytes']} bytes)",
            flush=True,
        )
    else:
        source_dir = Path(args.source or (ROOT / MOD)).expanduser().resolve()
        if not (source_dir / "build.txt").is_file():
            raise SystemExit(f"Expected mod source directory with build.txt: {source_dir}")
        snap_dir, snap_info = prepare_snapshot(source_dir, job, merge_hjson=not args.no_merge_hjson)
        print(
            f"[doctrinecheck] Source tree SHA-256: {snap_info['source_tree_sha256']}\n"
            f"[doctrinecheck] Working tree HJSON merged: {snap_info['working_tree_hjson_merged']} | "
            f"Snapshot merged keys: {snap_info['snapshot_hjson_keys_merged']}",
            flush=True,
        )
        mod_tmod = build_mod_tmod(runtime, job, snap_dir)

    probe_tmod = build_probe_tmod(runtime, job, mod_tmod)
    fixture, fixture_info = prepare_fixture(runtime, job, mod_tmod, probe_tmod, ticket)

    sessions: dict[str, dict] = {}
    # 1. Main comprehensive single-player test on BrotherAlpha (zh-Hans)
    sessions["main_zh"] = run_client_session(
        runtime, job, mod_tmod, probe_tmod,
        fixture / "Worlds", fixture / "Players",
        ticket, "main_zh", "BrotherAlpha", "zh-Hans", timeout_s=420,
    )
    # 2. Switch to clean second character BrotherBeta in the same world
    sessions["switch_beta"] = run_client_session(
        runtime, job, mod_tmod, probe_tmod,
        fixture / "Worlds", fixture / "Players",
        ticket, "switch_beta", "BrotherBeta", "zh-Hans", timeout_s=180,
    )
    # 3. Reload saved BrotherAlpha from main_zh save directory to inspect disk persistence
    alpha_saved_dir = job / "main_zh" / "save" / "Players"
    sessions["reload_alpha"] = run_client_session(
        runtime, job, mod_tmod, probe_tmod,
        fixture / "Worlds", alpha_saved_dir,
        ticket, "reload_alpha", "BrotherAlpha", "zh-Hans", timeout_s=180,
    )
    # 4. English Codex UI, keybind & localization verification on BrotherBeta
    sessions["codex_en"] = run_client_session(
        runtime, job, mod_tmod, probe_tmod,
        fixture / "Worlds", fixture / "Players",
        ticket, "codex_en", "BrotherBeta", "en-US", timeout_s=180,
    )
    if args.with_night:
        sessions["night_zh"] = run_client_session(
            runtime, job, mod_tmod, probe_tmod, fixture / "Worlds", fixture / "Players",
            ticket, "night_zh", "BrotherAlpha", "zh-Hans", timeout_s=420,
        )

    build_logs: dict[str, dict] = {
        "build_probe": audit_log(job / f"build-{PROBE_MOD}.log", "build_probe"),
    }
    if not args.tmod:
        build_logs["build_mod"] = audit_log(job / f"build-{MOD}.log", "build_mod")

    fixture_logs_ok = (
        fixture_info["worldgen_log"]["error_count"] == 0
        and fixture_info["prep_log"]["error_count"] == 0
        and fixture_info["worldgen_log"]["key_not_found_count"] == 0
        and fixture_info["prep_log"]["key_not_found_count"] == 0
    )
    all_passed = (
        all(s.get("passed") for s in sessions.values())
        and all(b["error_count"] == 0 for b in build_logs.values())
        and fixture_logs_ok
    )

    findings = []
    for name, s in sessions.items():
        for chk in s.get("verdict", {}).get("checks", []):
            if chk.get("status") in ("fail", "finding"):
                findings.append({"session": name, **chk})

    total_knf = (
        fixture_info["worldgen_log"]["key_not_found_count"]
        + fixture_info["prep_log"]["key_not_found_count"]
        + sum(s["log_audit"]["key_not_found_count"] for s in sessions.values())
    )

    summary = {
        "timestamp_utc": datetime.now(timezone.utc).isoformat(),
        "job_dir": str(job),
        "input_mode": "tmod" if args.tmod else "source",
        "tmod_input": tmod_info,
        "snapshot": snap_info,
        "artifacts": {
            "mod_tmod_sha256": sha(mod_tmod),
            "mod_tmod_bytes": mod_tmod.stat().st_size,
            "probe_tmod_sha256": sha(probe_tmod),
            "probe_tmod_bytes": probe_tmod.stat().st_size,
        },
        "fixture": fixture_info,
        "build_logs": build_logs,
        "total_key_not_found_exceptions": total_knf,
        "passed": all_passed,
        "findings": findings,
        "sessions": sessions,
    }
    summary_path = job / "summary.json"
    summary_path.write_text(json.dumps(summary, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")
    print(f"[doctrinecheck] Summary written: {summary_path}", flush=True)
    print(f"[doctrinecheck] Findings recorded: {len(findings)}", flush=True)
    print(f"[doctrinecheck] OVERALL HARNESS: {'PASS' if all_passed else 'FAIL'}", flush=True)
    if not all_passed:
        raise SystemExit(1)


if __name__ == "__main__":
    main()
