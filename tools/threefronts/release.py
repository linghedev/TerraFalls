#!/usr/bin/env python3
"""Local release packager and verifier for Terra Falls 1.2.0 (Three Fronts).

Packages an already-tested Warhammer40kMod.tmod as-is into dist/v<version> (or --out):
  - Warhammer40kMod.tmod
  - TerraFalls-<version>-Play.zip
  - TerraFalls-<version>-Source.zip
  - SHA256SUMS (compatible with tools/rehearsal/run.py --release)

Reuses tmod binary verification, portable path validation, deterministic ZIP creation,
real-disk extraction & manifest checks, privacy scanning, and isolated source rebuild
verification directly from tools/wrath/release.py without modifying it.

Pure Python 3 standard library. Local handoff only: never installs, launches game,
alters previous releases, or uploads.
"""
from __future__ import annotations

import argparse
import importlib.util
from pathlib import Path
import shutil
import sys
import tempfile

sys.dont_write_bytecode = True

ROOT = Path(__file__).resolve().parents[2]
ASSETS_DIR = Path(__file__).resolve().parent / "release_assets"
MOD = "Warhammer40kMod"

BASELINE_DOCS = (
    "EmperorsWrath-zh.md",
    "EmperorsWrath-en.md",
    "Play.md",
    "Play-en.md",
    "Crafting-zh-Hans.md",
    "Crafting-en-US.md",
)


def _load_wrath_release():
    wrath_path = ROOT / "tools" / "wrath" / "release.py"
    if not wrath_path.is_file():
        raise RuntimeError(f"Missing baseline release module: {wrath_path}")
    spec = importlib.util.spec_from_file_location("_terrafalls_wrath_release", wrath_path)
    if spec is None or spec.loader is None:
        raise RuntimeError(f"Unable to load baseline release module: {wrath_path}")
    module = importlib.util.module_from_spec(spec)
    sys.modules[spec.name] = module
    spec.loader.exec_module(module)
    return module


wrath = _load_wrath_release()

# Re-export shared primitives from tools/wrath/release.py for callers and unit tests.
ReleaseError = wrath.ReleaseError
TmodInfo = wrath.TmodInfo
VERSION_RE = wrath.VERSION_RE
fail = wrath.fail
sha256_bytes = wrath.sha256_bytes
sha256_file = wrath.sha256_file
inspect_tmod = wrath.inspect_tmod
read_build_version = wrath.read_build_version
validate_portable_path = wrath.validate_portable_path
scan_privacy_tree = wrath.scan_privacy_tree
format_sha256sums = wrath.format_sha256sums
write_deterministic_zip = wrath.write_deterministic_zip
verify_and_extract_zip = wrath.verify_and_extract_zip
verify_isolated_rebuild = wrath.verify_isolated_rebuild
verify_rehearsal_contract = wrath.verify_rehearsal_contract
ensure_safe_dir = wrath.ensure_safe_dir


def render_template(name: str, **values: str) -> str:
    tpl_path = ASSETS_DIR / name
    if not tpl_path.is_file():
        fail(f"Missing release asset template: {tpl_path}")
    return tpl_path.read_text(encoding="utf-8").format(**values)


def collect_docs(docs_dir: Path, guide_zh: Path, guide_en: Path) -> dict[str, bytes]:
    if guide_zh == guide_en:
        fail(f"--guide-zh and --guide-en must be distinct files: {guide_zh}")
    collected: dict[str, bytes] = {}
    for label, path, target in (
        ("ThreeFronts-zh", guide_zh, "docs/ThreeFronts-zh.md"),
        ("ThreeFronts-en", guide_en, "docs/ThreeFronts-en.md"),
    ):
        if not path.is_file() or path.is_symlink():
            fail(f"Missing required player guide ({label}): {path}")
        raw = path.read_bytes()
        if not raw.strip():
            fail(f"Player guide is empty ({label}): {path}")
        try:
            raw.decode("utf-8")
        except UnicodeDecodeError as exc:
            fail(f"Player guide is not valid UTF-8 ({path}): {exc}")
        collected[target] = raw

    for name in dict.fromkeys(BASELINE_DOCS + wrath.linked_atlas_guides(docs_dir)):
        p = docs_dir / name
        if not p.is_file() or p.is_symlink():
            fail(f"Missing baseline doc: {p}")
        raw = p.read_bytes()
        try:
            raw.decode("utf-8")
        except UnicodeDecodeError as exc:
            fail(f"Baseline doc is not valid UTF-8 ({p}): {exc}")
        collected[f"docs/{name}"] = raw
    return collected


def collect_source_files(
    source_dir: Path,
    targets_file: Path,
    build_local_file: Path,
    docs_files: dict[str, bytes],
    version: str,
    tml_version: str,
) -> tuple[dict[str, bytes], list[str]]:
    files, skipped = wrath.collect_source_files(
        source_dir, targets_file, build_local_file, docs_files, version, tml_version
    )
    files["README.md"] = render_template(
        "source_readme.md", version=version, tml_version=tml_version
    ).encode("utf-8")
    body = {k: v for k, v in files.items() if k != "SHA256SUMS"}
    files["SHA256SUMS"] = format_sha256sums(body)
    return files, skipped


def build_play_files(
    tmod_bytes: bytes,
    tmod_info: TmodInfo,
    docs_files: dict[str, bytes],
    version: str,
) -> dict[str, bytes]:
    readme_text = render_template(
        "play_readme.txt",
        version=version,
        tml_version=tmod_info.tml_version,
        tmod_sha256=tmod_info.sha256,
    )
    # UTF-8 BOM + CRLF for clean bilingual rendering in Windows Notepad as well as macOS/Linux.
    readme_bytes = ("\ufeff" + readme_text.replace("\r\n", "\n").replace("\n", "\r\n")).encode("utf-8")
    install_bytes = render_template(
        "play_install.md",
        version=version,
        tml_version=tmod_info.tml_version,
        tmod_sha256=tmod_info.sha256,
    ).encode("utf-8")

    files: dict[str, bytes] = {
        f"{MOD}.tmod": tmod_bytes,
        "README.txt": readme_bytes,
        "INSTALL.md": install_bytes,
        **docs_files,
    }
    files["SHA256SUMS"] = format_sha256sums(files)
    return files


def guard_output_dir(out_dir: Path, version: str) -> Path:
    ensure_safe_dir(out_dir, "Output directory", forbid_game_dirs=True)
    dist_root = (ROOT / "dist").resolve()
    resolved = out_dir.resolve()
    expected_dist = dist_root / f"v{version}"
    if dist_root == resolved or (dist_root in resolved.parents and resolved != expected_dist):
        fail(
            f"Refusing to write inside dist/ outside {expected_dist} "
            f"(protects prior releases and rollback archives): {out_dir}"
        )
    return out_dir


def parse_args(argv: list[str]) -> argparse.Namespace:
    p = argparse.ArgumentParser(
        description="Package an already-tested Terra Falls 1.2.0 .tmod as-is into a verified local release."
    )
    p.add_argument("tmod", type=Path, help="Path to the already-tested Warhammer40kMod.tmod")
    p.add_argument("--version", help="Expected version (defaults to version in <source-dir>/build.txt)")
    p.add_argument("--out", type=Path, help="Output directory (defaults to dist/v<version>)")
    p.add_argument("--source-dir", type=Path, default=ROOT / MOD, help="Mod source directory (default: Warhammer40kMod)")
    p.add_argument("--docs-dir", type=Path, default=ROOT / "docs", help="Baseline docs directory (default: docs)")
    p.add_argument(
        "--guide-zh",
        type=Path,
        default=ROOT / "docs" / "ThreeFronts-zh.md",
        help="Chinese Three Fronts player guide (default: docs/ThreeFronts-zh.md)",
    )
    p.add_argument(
        "--guide-en",
        type=Path,
        default=ROOT / "docs" / "ThreeFronts-en.md",
        help="English Three Fronts player guide (default: docs/ThreeFronts-en.md)",
    )
    p.add_argument(
        "--targets",
        type=Path,
        default=ROOT / "tModLoader.targets",
        help="Path to tModLoader.targets (default: ./tModLoader.targets)",
    )
    p.add_argument(
        "--work-dir",
        type=Path,
        default=ROOT / "obj",
        help="Parent directory for isolated staging/verification workspace (default: obj)",
    )
    p.add_argument("--force", action="store_true", help="Replace existing output directory if it already exists")
    p.add_argument("--no-rebuild", action="store_true", help="Skip isolated source rebuild check (not recommended for release)")
    p.add_argument("--keep-work", action="store_true", help="Keep temporary verification workspace under --work-dir")
    return p.parse_args(argv)


def main(argv: list[str] | None = None) -> int:
    args = parse_args(sys.argv[1:] if argv is None else argv)

    source_dir = args.source_dir.resolve()
    tmod_path = args.tmod.resolve()
    docs_dir = args.docs_dir.resolve()
    guide_zh = args.guide_zh.resolve()
    guide_en = args.guide_en.resolve()
    targets_file = args.targets.resolve()
    build_local_file = (ROOT / "tools" / "build_local.py").resolve()

    build_version = read_build_version(source_dir)
    version = args.version or build_version
    if not VERSION_RE.fullmatch(version):
        fail(f"Invalid --version value: {version!r}")
    if version != build_version:
        fail(f"Version mismatch: --version={version!r} vs {source_dir / 'build.txt'}={build_version!r}")

    out_dir = args.out if args.out is not None else (ROOT / "dist" / f"v{version}")
    if not out_dir.is_absolute():
        out_dir = (Path.cwd() / out_dir).resolve()
    guard_output_dir(out_dir, version)

    if out_dir.exists():
        if not args.force:
            fail(f"Output directory already exists (pass --force to replace): {out_dir}")
        if not out_dir.is_dir():
            fail(f"Output path exists and is not a directory: {out_dir}")
        permitted = {"SHA256SUMS", f"{MOD}.tmod", f"TerraFalls-{version}-Play.zip", f"TerraFalls-{version}-Source.zip"}
        for item in out_dir.iterdir():
            if item.name not in permitted or item.is_symlink() or not item.is_file():
                fail(f"Output contains unrelated data: {item}. Choose a fresh output directory.")

    work_parent = args.work_dir if args.work_dir.is_absolute() else (Path.cwd() / args.work_dir)
    work_parent.mkdir(parents=True, exist_ok=True)
    ensure_safe_dir(work_parent, "Work directory")
    work = Path(tempfile.mkdtemp(prefix=f"threefronts-release-{version}-", dir=work_parent.resolve()))

    try:
        # 1. Inspect and verify input .tmod binary header, version, SHA-1, entries, and portable paths.
        tmod_info = inspect_tmod(tmod_path, expected_name=MOD, expected_version=version, shareable=True)
        tmod_bytes = tmod_path.read_bytes()
        print(
            f"[OK] Input .tmod verified: {tmod_info.mod_name} v{tmod_info.mod_version} "
            f"(tML {tmod_info.tml_version}, {tmod_info.file_count} entries, {tmod_info.size} bytes, sha256={tmod_info.sha256[:12]}...)"
        )

        # 2. Gather docs and build Play/Source payloads in memory.
        docs_files = collect_docs(docs_dir, guide_zh, guide_en)
        play_prefix = f"TerraFalls-{version}-Play"
        source_prefix = f"TerraFalls-{version}-Source"
        play_files = build_play_files(tmod_bytes, tmod_info, docs_files, version)
        source_files, skipped = collect_source_files(
            source_dir, targets_file, build_local_file, docs_files, version, tmod_info.tml_version
        )

        # Guard against source edits landing after the tested local build under obj/.
        snapshot = tmod_path.parent.parent / "ModSources" / MOD
        if snapshot.is_dir() and ROOT / "obj" in snapshot.parents:
            snap_files, _ = collect_source_files(
                snapshot, targets_file, build_local_file, docs_files, version, tmod_info.tml_version
            )
            changed = sorted(
                name
                for name in source_files.keys() | snap_files.keys()
                if source_files.get(name) != snap_files.get(name)
            )
            if changed:
                fail(f"Source no longer matches the tested build. Rebuild and retest. Changed: {changed[:5]}")
            print("[OK] Mod sources match the tML build snapshot byte for byte.")

        stage = work / "stage"
        stage.mkdir()
        staged_tmod = stage / f"{MOD}.tmod"
        staged_play = stage / f"{play_prefix}.zip"
        staged_source = stage / f"{source_prefix}.zip"

        staged_tmod.write_bytes(tmod_bytes)
        write_deterministic_zip(staged_play, play_prefix, play_files)
        write_deterministic_zip(staged_source, source_prefix, source_files)

        top_files = {
            staged_tmod.name: staged_tmod.read_bytes(),
            staged_play.name: staged_play.read_bytes(),
            staged_source.name: staged_source.read_bytes(),
        }
        (stage / "SHA256SUMS").write_bytes(format_sha256sums(top_files))

        # 3. Extract both ZIPs to fresh empty directories and verify every extracted byte & privacy audit.
        extracted_play = verify_and_extract_zip(
            staged_play, play_prefix, play_files, work / "verify_play", forbid_tmod=False, label=staged_play.name
        )
        extracted_tmod_info = inspect_tmod(extracted_play / f"{MOD}.tmod", expected_name=MOD, expected_version=version)
        if extracted_tmod_info.sha256 != tmod_info.sha256:
            fail("Extracted Play.zip .tmod SHA-256 differs from input .tmod.")
        play_scanned = scan_privacy_tree(extracted_play, staged_play.name)
        print(
            f"[OK] {staged_play.name} verified: {len(play_files)} files extracted & byte-matched, "
            f"{play_scanned} text files clean."
        )

        extracted_source = verify_and_extract_zip(
            staged_source, source_prefix, source_files, work / "verify_source", forbid_tmod=True, label=staged_source.name
        )
        source_scanned = scan_privacy_tree(extracted_source, staged_source.name)
        print(
            f"[OK] {staged_source.name} verified: {len(source_files)} files extracted & byte-matched, "
            f"{source_scanned} text files clean (skipped {len(skipped)} non-source paths)."
        )

        # 4. Isolated source rebuild verification via bundled tools/build_local.py.
        if args.no_rebuild:
            print("[WARN] Isolated source rebuild verification skipped (--no-rebuild).")
        else:
            rebuilt = verify_isolated_rebuild(extracted_source, expected_version=version)
            print(
                f"[OK] Isolated source rebuild passed: {rebuilt.mod_name} v{rebuilt.mod_version} "
                f"(tML {rebuilt.tml_version}, {rebuilt.file_count} entries, {rebuilt.size} bytes)"
            )

        # 5. Verify staged top-level SHA256SUMS and rehearsal --release contract before publishing.
        verify_rehearsal_contract(stage, version, tmod_bytes)

        out_dir.parent.mkdir(parents=True, exist_ok=True)
        with tempfile.TemporaryDirectory(prefix=".terra-publish-", dir=out_dir.parent) as pub:
            ready = Path(pub) / "ready"
            previous = Path(pub) / "previous"
            shutil.copytree(stage, ready)
            verify_rehearsal_contract(ready, version, tmod_bytes)
            if out_dir.exists():
                if not args.force:
                    fail(f"Output was created during verification: {out_dir}")
                for item in out_dir.iterdir():
                    if item.is_symlink() or not item.is_file() or not (stage / item.name).is_file():
                        fail(f"Output changed during verification: {item}")
                out_dir.rename(previous)
            try:
                ready.rename(out_dir)
                verify_rehearsal_contract(out_dir, version, tmod_bytes)
            except BaseException:
                if not ready.exists() and out_dir.exists():
                    out_dir.rename(ready)
                if previous.exists():
                    previous.rename(out_dir)
                raise

        print(f"[PASS] Local release ready: {out_dir}")
        for line in (out_dir / "SHA256SUMS").read_text(encoding="utf-8").splitlines():
            print("  " + line)
        return 0
    finally:
        if args.keep_work:
            print(f"[INFO] Kept verification workspace: {work}")
        else:
            shutil.rmtree(work, ignore_errors=True)


if __name__ == "__main__":
    try:
        raise SystemExit(main())
    except ReleaseError as exc:
        print(f"[FAIL] {exc}", file=sys.stderr)
        raise SystemExit(1)
