#!/usr/bin/env python3
"""Build a standalone tmod in a fresh directory under obj/. No installation or watcher."""
from __future__ import annotations
import argparse
import contextlib
import hashlib
import json
import os
from pathlib import Path
import re
import shutil
import subprocess
import sys
import tempfile

ROOT = Path(__file__).resolve().parents[1]
MOD = "Warhammer40kMod"


def steam_dir() -> Path:
    relative = "steamapps/common/tModLoader"
    defaults = [
        Path.home() / "Library/Application Support/Steam" / relative,
        Path.home() / ".local/share/Steam" / relative,
        Path.home() / ".steam/steam" / relative,
        Path(os.environ.get("ProgramFiles(x86)", "C:/Program Files (x86)")) / "Steam" / relative,
    ]
    if os.environ.get("TML_DIR"):
        defaults = [Path(os.environ["TML_DIR"]).expanduser()]
    for path in defaults:
        if (path / "tModLoader.dll").is_file():
            return path.resolve()
    raise SystemExit("Set TML_DIR to the directory containing tModLoader.dll.")


def workspace(prefix: str) -> Path:
    parent = ROOT / "obj"
    parent.mkdir(exist_ok=True)
    if parent.is_symlink() or parent.resolve().parent != ROOT:
        raise SystemExit("Use a regular obj directory directly under this checkout.")
    return Path(tempfile.mkdtemp(prefix=prefix + "-", dir=parent))


class Runtime:
    def __init__(self, job: Path):
        self.job = job
        self.home = steam_dir()
        name = "dotnet.exe" if os.name == "nt" else "dotnet"
        runtime = self.home / "dotnet" / name
        self.exe = str(runtime) if runtime.is_file() else shutil.which(name)
        if not self.exe:
            raise SystemExit("The bundled .NET runtime and the dotnet command were not found.")
        self.env = os.environ.copy()
        if sys.platform == "darwin":
            native = self.home / "Libraries/Native/OSX"
            shim = self.job / "native"
            shim.mkdir(exist_ok=True)
            for alias, library in {"FNA3D":"FNA3D.0", "FAudio":"FAudio.0", "SDL2":"SDL2-2.0.0"}.items():
                source = native / ("lib"+library+".dylib")
                target = shim / ("lib"+alias+".dylib")
                if source.exists() and not target.is_symlink():
                    target.symlink_to(source)
            self.env["DYLD_FALLBACK_LIBRARY_PATH"] = os.pathsep.join([str(shim), str(native), "/usr/local/lib", "/usr/lib"])
            self.env["VK_ICD_FILENAMES"] = str(native / "MoltenVK_icd.json")

    def args(self, save: Path, *args: str) -> list[str]:
        if save.is_symlink() or self.job.resolve() not in save.resolve().parents:
            raise ValueError("tML saves must be isolated inside the current job.")
        return [self.exe, "tModLoader.dll", "-tmlsavedirectory", str(save), *args]

    def build(self, source: Path, save: Path, *, portable: bool = False) -> Path:
        # tML can normalize localization on startup. A copy leaves working files untouched.
        name = source.name
        if not re.fullmatch("[A-Za-z0-9_]+", name) or not (source/"build.txt").is_file():
            raise ValueError("Expected a mod source directory")
        target = save / "ModSources" / name
        target.parent.mkdir(parents=True, exist_ok=True)
        shutil.copytree(source, target, ignore=shutil.ignore_patterns(
            "obj", "bin", ".*", "*.user", "*.suo", "*.tmod", "*.zip", "*.pyc", "__pycache__"))
        # tML records its -build directory in Info and the portable PDB. Give the
        # compiler a private, short alias when exporting. No files are rewritten
        # after compilation, and all sources and saves stay under the job directory.
        with contextlib.ExitStack() as stack:
            build_target = target
            if portable:
                if os.name != "posix":
                    raise SystemExit("--portable requires a POSIX host with /tmp.")
                folder = Path(stack.enter_context(tempfile.TemporaryDirectory(prefix="terra-build-", dir="/tmp")))
                build_target = folder / name
                build_target.symlink_to(target.resolve(), target_is_directory=True)
            args = self.args(save, "-server", "-build", str(build_target)+os.sep)
            result = subprocess.run(args, cwd=self.home, env=self.env, text=True,
                                    stdout=subprocess.PIPE, stderr=subprocess.STDOUT)
        (self.job / ("build-"+name+".log")).write_text(result.stdout, encoding="utf-8")
        print(result.stdout, end="", flush=True)
        package = save / "Mods" / (name+".tmod")
        if result.returncode or not package.is_file() or not package.stat().st_size:
            raise SystemExit("Build failed for " + name)
        return package


def sha(path: Path) -> str:
    return hashlib.sha256(path.read_bytes()).hexdigest()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--portable", action="store_true",
                        help="Omit local source paths in distribution builds on macOS/Linux")
    args = parser.parse_args()
    job = workspace("release")
    source = ROOT / MOD
    runtime = Runtime(job)
    package = runtime.build(source, job/"save", portable=args.portable)
    lines = (source/"build.txt").read_text(encoding="utf-8")
    version = re.search(r"(?m)^version\s*=\s*([\d.]+)", lines).group(1)
    result = {"name": MOD, "version": version, "path": str(package.relative_to(job)),
              "sha256": sha(package), "bytes": package.stat().st_size}
    (job/"result.json").write_text(json.dumps(result, indent=2)+"\n", encoding="utf-8")
    print(result["sha256"], package)


if __name__ == "__main__":
    main()
