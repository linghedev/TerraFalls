#!/usr/bin/env python3
"""Build and verify a six-round drill in a new local world. Captures stills only."""
from __future__ import annotations
import argparse
import json
import os
from pathlib import Path
import re
import secrets
import shutil
import socket
import subprocess
import sys
import threading

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from build_local import ROOT, MOD, Runtime, sha, workspace

LAB = "FieldTest"


def new_world(runtime: Runtime, save: Path):
    world = save / "Worlds" / "Emberline.wld"
    world.parent.mkdir()
    with socket.socket(socket.AF_INET, socket.SOCK_STREAM) as address:
        address.bind(("127.0.0.1", 0))
        port = str(address.getsockname()[1])
    args = runtime.args(save, "-server", "-nosteam", "-noupnp", "-ip", "127.0.0.1", "-port", port,
                        "-maxplayers", "2", "-world", str(world), "-autocreate", "1",
                        "-worldname", "Emberline", "-seed", "1.1.1.42761")
    log = runtime.job / "standalone.log"
    ready = threading.Event()
    with log.open("w", encoding="utf-8") as output, subprocess.Popen(
            args, cwd=runtime.home, env=runtime.env, stdout=subprocess.PIPE,
            stderr=subprocess.STDOUT, text=True, errors="replace", stdin=subprocess.PIPE) as server:
        def watch():
            for line in server.stdout:
                output.write(line)
                if "Server started" in line or "服务器已启动" in line:
                    output.flush()
                    ready.set()
            ready.set()

        reader = threading.Thread(target=watch, daemon=True)
        reader.start()
        try:
            if not ready.wait(240) or server.poll() is not None:
                raise SystemExit("New test world failed. See " + str(log))
            server.stdin.write("exit\n")
            server.stdin.flush()
            server.wait(45)
        finally:
            if server.poll() is None:
                server.terminate()
                server.wait(20)
            reader.join(10)
    if server.returncode or not world.is_file() or not world.with_suffix(".twld").is_file():
        raise SystemExit("World save incomplete. See " + str(log))


def run():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--en", action="store_true")
    parser.add_argument("--stress", action="store_true")
    pkg = parser.add_mutually_exclusive_group()
    pkg.add_argument("--release", action="store_true")
    pkg.add_argument("--tmod", type=Path, help="Existing Warhammer40kMod.tmod under obj or dist, copied into a fresh save.")
    opts = parser.parse_args()
    job = workspace("rehearsal")
    print("Independent test run", job, flush=True)
    save = job / "save"
    runtime = Runtime(job)
    mods = save / "Mods"
    if opts.tmod:
        supplied = opts.tmod.resolve(strict=True)
        if (supplied.name != MOD + ".tmod" or
                not any(supplied.is_relative_to((ROOT / d).resolve()) for d in ("obj", "dist"))):
            raise SystemExit("Use a local test or release package under obj/ or dist/.")
        mods.mkdir(parents=True)
        package = mods / supplied.name
        shutil.copyfile(supplied, package)
        print("Testing isolated candidate", sha(package), flush=True)
    elif opts.release:
        config_text = (ROOT / MOD / "build.txt").read_text(encoding="utf-8")
        tag = re.search(r"(?m)^version\s*=\s*([0-9.]+)", config_text).group(1)
        folder = ROOT / "dist" / ("v" + tag)
        release = folder / (MOD + ".tmod")
        hashes = (folder / "SHA256SUMS").read_text(encoding="utf-8").splitlines()
        if (sha(release) + "  " + release.name) not in hashes:
            raise SystemExit("Mismatched release digest. Check " + str(folder))
        mods.mkdir(parents=True)
        package = mods / release.name
        shutil.copyfile(release, package)
        print("Testing local release", tag, sha(package), flush=True)
    else:
        package = runtime.build(ROOT / MOD, save)
    (mods/"enabled.json").write_text(json.dumps([MOD]), encoding="utf-8")
    print("Generating a local-only world with the standalone mod", flush=True)
    new_world(runtime, save)
    runtime.build(Path(__file__).resolve().parent / LAB, save)
    ticket = secrets.token_hex(20)
    (job/"ticket").write_text(ticket, encoding="ascii")
    (job/"run.json").write_text(json.dumps({"build": sha(package), "mode":"single", "seed":"1.1.1.42761",
        "stress":opts.stress, "test":sha(mods/(LAB+".tmod"))}, indent=2)+"\n", encoding="utf-8")
    (mods/"enabled.json").write_text(json.dumps([MOD, LAB]), encoding="utf-8")
    config = {"DisplayWidth":1280, "DisplayHeight":720, "Fullscreen":False, "WindowMaximized":False,
              "VolumeSound":0, "VolumeAmbient":0, "VolumeMusic":0, "MapEnabled":False,
              "AutoSave":False, "AutoPause":False, "ThrottleWhenInactive":False, "Language":"en-US" if opts.en else "zh-Hans",
              "LastLaunchedVersion":279, "LastLaunchedTModLoaderVersion":"2026.10.3.1"}
    (save/"config.json").write_text(json.dumps(config, indent=2), encoding="utf-8")
    env = runtime.env | {"SteamAppId":"1281930","TERRA_TEST_DIR":str(job),"TERRA_TEST_KEY":ticket,
                         "TERRA_TEST_STRESS":"1" if opts.stress else "0"}
    print("Running the shot checks in tModLoader", flush=True)
    with (job/"client.log").open("w") as out:
        game = subprocess.run(runtime.args(save), cwd=runtime.home, env=env, timeout=210,
                              stdout=out, stderr=subprocess.STDOUT)
    verdict = job / "result.json"
    if game.returncode or not verdict.exists() or not json.loads(verdict.read_text(encoding="utf-8")).get("passed"):
        raise SystemExit("Test did not pass. See " + str(job))
    print("PASS", verdict)


if __name__ == "__main__":
    run()
