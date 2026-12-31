#!/usr/bin/env python3
"""Local release packager and verifier for Terra Falls (Emperor's Wrath).

Packages an already-tested Warhammer40kMod.tmod as-is into dist/v<version> (or --out):
  - Warhammer40kMod.tmod
  - TerraFalls-<version>-Play.zip
  - TerraFalls-<version>-Source.zip
  - SHA256SUMS (compatible with tools/rehearsal/run.py --release)

Performs full local verification inside an isolated obj/ workspace before publishing:
  1. .tmod binary header, version, SHA-1 payload hash, entry table & raw-deflate integrity
  2. Cross-platform (Win/macOS/Linux) filename & ZIP CRC checks
  3. Real disk extraction of both ZIPs and byte-for-byte verification against SHA256SUMS
  4. Privacy / personal-path / secret / forbidden-artifact audit on all extracted files
  5. Isolated rebuild of extracted Source.zip via its bundled tools/build_local.py

Pure Python 3 standard library. Local handoff only: never installs, launches game, or uploads.
"""
from __future__ import annotations

import argparse
from dataclasses import dataclass
import getpass
import hashlib
import os
from pathlib import Path
import re
import shutil
import struct
import subprocess
import sys
import tempfile
import zipfile
import zlib

sys.dont_write_bytecode = True

ROOT = Path(__file__).resolve().parents[2]
ASSETS_DIR = Path(__file__).resolve().parent / "release_assets"
MOD = "Warhammer40kMod"
ZIP_TIMESTAMP = (2026, 1, 1, 0, 0, 0)

BASELINE_DOCS = (
    "Play.md",
    "Play-en.md",
    "Crafting-zh-Hans.md",
    "Crafting-en-US.md",
)

ALLOWED_MOD_EXTS = {
    ".cs",
    ".csproj",
    ".txt",
    ".hjson",
    ".json",
    ".png",
    ".wav",
    ".ogg",
    ".mp3",
    ".fx",
    ".xnb",
    ".rawimg",
}

SKIP_DIR_NAMES = {
    "obj",
    "bin",
    ".vs",
    ".vscode",
    ".git",
    "__pycache__",
}

FORBIDDEN_DIR_NAMES = {
    "obj",
    "bin",
    ".vs",
    ".vscode",
    ".git",
    "__pycache__",
    "logs",
    "backups",
    "terrafallsbackups",
    "recordings",
    "evidence",
    "art_studies",
    "asset_references",
    ".native-shims",
    "dist",
}

ALLOWED_SOURCE_TOP = {
    "README.md",
    "SHA256SUMS",
    "tModLoader.targets",
    "tools",
    "docs",
    MOD,
}

FORBIDDEN_EXTS = {
    ".wld",
    ".twld",
    ".plr",
    ".tplr",
    ".map",
    ".tmap",
    ".bak",
    ".bak2",
    ".log",
    ".jsonl",
    ".dll",
    ".pdb",
    ".exe",
    ".dylib",
    ".so",
    ".user",
    ".suo",
    ".pyc",
    ".pyo",
    ".mp4",
    ".mov",
    ".mkv",
    ".webm",
    ".avi",
    ".gif",
    ".psd",
    ".xcf",
    ".env",
    ".pem",
    ".key",
    ".p12",
}

TEXT_SCAN_EXTS = {
    ".cs",
    ".csproj",
    ".txt",
    ".hjson",
    ".json",
    ".md",
    ".py",
    ".targets",
    ".sh",
    ".command",
    ".xml",
    ".cfg",
    ".ini",
    ".yml",
    ".yaml",
    ".mjs",
    ".js",
}

WINDOWS_RESERVED_NAMES = {
    "CON", "PRN", "AUX", "NUL",
    *(f"COM{i}" for i in range(1, 10)),
    *(f"LPT{i}" for i in range(1, 10)),
}

ASCII_PATH_RE = re.compile(r"^[A-Za-z0-9._/-]+$")
VERSION_RE = re.compile(r"^\d+(?:\.\d+){1,3}$")


class ReleaseError(RuntimeError):
    """Raised on any packaging or verification failure."""


@dataclass(frozen=True)
class TmodInfo:
    path: Path
    size: int
    sha256: str
    tml_version: str
    mod_name: str
    mod_version: str
    file_count: int
    entries: tuple[str, ...]


def fail(msg: str) -> None:
    raise ReleaseError(msg)


def sha256_bytes(data: bytes) -> str:
    return hashlib.sha256(data).hexdigest()


def sha256_file(path: Path) -> str:
    h = hashlib.sha256()
    with path.open("rb") as f:
        for chunk in iter(lambda: f.read(1 << 20), b""):
            h.update(chunk)
    return h.hexdigest()


def read_7bit_string(buf: bytes, pos: int) -> tuple[str, int]:
    length = 0
    shift = 0
    while True:
        if pos >= len(buf):
            fail("Unexpected EOF while reading .tmod string length.")
        b = buf[pos]
        pos += 1
        length |= (b & 0x7F) << shift
        if not (b & 0x80):
            break
        shift += 7
        if shift > 35:
            fail("Invalid 7-bit string length in .tmod header.")
    end = pos + length
    if end > len(buf):
        fail("Unexpected EOF while reading .tmod string payload.")
    try:
        return buf[pos:end].decode("utf-8"), end
    except UnicodeDecodeError as exc:
        fail(f"Invalid UTF-8 string in .tmod header: {exc}")


def inspect_tmod(path: Path, expected_name: str = MOD, expected_version: str | None = None,
                 *, shareable: bool = False) -> TmodInfo:
    if not path.is_file() or path.is_symlink():
        fail(f"Expected a regular .tmod file: {path}")
    data = path.read_bytes()
    if len(data) < 300:
        fail(f".tmod file is too small ({len(data)} bytes): {path}")
    if data[:4] != b"TMOD":
        fail(f"Invalid .tmod magic {data[:4]!r} in {path}")

    pos = 4
    tml_version, pos = read_7bit_string(data, pos)
    if pos + 20 + 256 + 4 > len(data):
        fail(f"Truncated .tmod header in {path}")
    header_sha1 = data[pos : pos + 20]
    pos += 20
    pos += 256  # RSA signature block
    data_len = struct.unpack_from("<i", data, pos)[0]
    pos += 4
    payload_start = pos

    if data_len <= 0 or payload_start + data_len != len(data):
        fail(
            f".tmod payload length mismatch in {path}: "
            f"declared={data_len}, actual={len(data) - payload_start}"
        )
    actual_sha1 = hashlib.sha1(data[payload_start:]).digest()
    if actual_sha1 != header_sha1:
        fail(
            f".tmod SHA-1 integrity mismatch in {path}: "
            f"header={header_sha1.hex()}, actual={actual_sha1.hex()}"
        )

    mod_name, pos = read_7bit_string(data, pos)
    mod_version, pos = read_7bit_string(data, pos)
    if pos + 4 > len(data):
        fail(f"Truncated .tmod file table count in {path}")
    file_count = struct.unpack_from("<i", data, pos)[0]
    if file_count <= 0:
        fail(f"Invalid .tmod file count {file_count} in {path}")
    pos += 4

    table: list[tuple[str, int, int]] = []
    for _ in range(file_count):
        entry_name, pos = read_7bit_string(data, pos)
        if pos + 8 > len(data):
            fail(f"Truncated .tmod file table entry in {path}")
        uncomp_len, comp_len = struct.unpack_from("<ii", data, pos)
        pos += 8
        if uncomp_len < 0 or comp_len < 0 or comp_len > uncomp_len:
            fail(f"Corrupt entry lengths for {entry_name}: uncomp={uncomp_len}, comp={comp_len}")
        table.append((entry_name, uncomp_len, comp_len))

    total_comp = sum(c for _, _, c in table)
    if pos + total_comp != len(data):
        fail(f".tmod entry byte accounting mismatch: expected_end={pos + total_comp}, size={len(data)}")

    for entry_name, uncomp_len, comp_len in table:
        chunk = data[pos : pos + comp_len]
        pos += comp_len
        raw = chunk
        if comp_len < uncomp_len:
            try:
                raw = zlib.decompress(chunk, -15)
            except zlib.error as exc:
                fail(f"Failed to decompress .tmod entry {entry_name}: {exc}")
            if len(raw) != uncomp_len:
                fail(f"Decompressed size mismatch for {entry_name}: {len(raw)} != {uncomp_len}")

        if shareable and (entry_name == "Info" or entry_name.endswith((".pdb", ".dll", ".hjson", ".txt"))):
            # Portable PDBs store source paths as individually length-prefixed components.
            # A search for just the absolute path would miss a developer name in that table.
            local_root = str(Path.home())
            markers = [b"/Users/", b"/home/", b":\\Users\\", local_root.encode(),
                       local_root.encode("utf-16le"), str(ROOT.resolve()).encode()]
            if entry_name.endswith(".pdb"):
                markers += [b"\x05Users", b"\x04home"]
            if any(token in raw for token in markers):
                fail(f"Private build path found inside {entry_name}. Rebuild with tools/build_local.py --portable.")

    entry_names = tuple(name for name, _, _ in table)
    entry_set = set(entry_names)
    if mod_name != expected_name:
        fail(f".tmod internal name mismatch: got {mod_name!r}, expected {expected_name!r}")
    if not VERSION_RE.fullmatch(mod_version):
        fail(f"Invalid .tmod version string: {mod_version!r}")
    if expected_version is not None and mod_version != expected_version:
        fail(f".tmod version mismatch: header={mod_version!r}, expected={expected_version!r}")

    required_entries = {
        f"{expected_name}.dll",
        "Info",
        f"Localization/zh-Hans_Mods.{expected_name}.hjson",
        f"Localization/en-US_Mods.{expected_name}.hjson",
    }
    missing = sorted(required_entries - entry_set)
    if missing:
        fail(f".tmod is missing required entries: {missing}")

    return TmodInfo(
        path=path,
        size=len(data),
        sha256=sha256_bytes(data),
        tml_version=tml_version,
        mod_name=mod_name,
        mod_version=mod_version,
        file_count=file_count,
        entries=entry_names,
    )


def read_build_version(source_dir: Path) -> str:
    build_txt = source_dir / "build.txt"
    if not build_txt.is_file() or build_txt.is_symlink():
        fail(f"Missing build.txt in source directory: {build_txt}")
    text = build_txt.read_text(encoding="utf-8")
    match = re.search(r"(?m)^version\s*=\s*([0-9.]+)\s*$", text)
    if not match or not VERSION_RE.fullmatch(match.group(1)):
        fail(f"Could not parse valid version from {build_txt}")
    return match.group(1)


def validate_portable_path(arcname: str, seen_lower: dict[str, str]) -> None:
    if not arcname or arcname.startswith("/") or arcname.endswith("/"):
        fail(f"Invalid archive path: {arcname!r}")
    if "\\" in arcname or "//" in arcname:
        fail(f"Non-normalized archive path: {arcname!r}")
    if len(arcname) > 180:
        fail(f"Archive path too long ({len(arcname)} chars) for Windows compatibility: {arcname}")
    if not ASCII_PATH_RE.fullmatch(arcname):
        fail(f"Non-ASCII or unsafe characters in archive path: {arcname!r}")

    for part in arcname.split("/"):
        if part in ("", ".", ".."):
            fail(f"Illegal path segment {part!r} in {arcname!r}")
        if part.endswith(".") or part.endswith(" "):
            fail(f"Windows-incompatible trailing dot/space in {arcname!r}")
        stem = part.split(".", 1)[0].upper()
        if stem in WINDOWS_RESERVED_NAMES:
            fail(f"Windows reserved filename {part!r} in {arcname!r}")

    low = arcname.lower()
    if low in seen_lower:
        fail(f"Case-insensitive filename collision: {seen_lower[low]!r} vs {arcname!r}")
    seen_lower[low] = arcname


def build_privacy_patterns() -> list[tuple[str, re.Pattern[str]]]:
    patterns: list[tuple[str, re.Pattern[str]]] = [
        ("macOS user path", re.compile(r"(?i)(?:file://)?/Users/[^\s\"'<>|]+")),
        ("Linux home path", re.compile(r"(?i)(?:file://)?/home/[A-Za-z0-9._-]+/")),
        ("Windows user path", re.compile(r"(?i)(?:file:///)?[A-Z]:[/\\]Users[/\\][^\s\"'<>|]+")),
        ("macOS temp path", re.compile(r"/private/var/|/var/folders/")),
        ("local agent dir", re.compile(r"(?i)(?:^|[/\\~])\.(?:codex|claude|gemini|t3)(?:[/\\]|$)")),
        ("private key header", re.compile(r"-----BEGIN [A-Z0-9 ]*PRIVATE KEY-----")),
        ("hardcoded secret", re.compile(r"(?i)\b(?:API_KEY|SECRET_KEY|ACCESS_TOKEN|AUTH_TOKEN|PASSWORD)\s*[:=]\s*['\"]?[A-Za-z0-9_\-./+]{8,}")),
        ("token prefix", re.compile(r"\b(?:ghp_[A-Za-z0-9]{20,}|gho_[A-Za-z0-9]{20,}|sk-[A-Za-z0-9]{20,}|xox[baprs]-[A-Za-z0-9-]{10,})")),
        ("bearer auth", re.compile(r"\bBearer\s+[A-Za-z0-9._\-]{16,}")),
    ]
    checkout = str(ROOT.resolve())
    if len(checkout) > 3:
        patterns.append(("absolute checkout path", re.compile(re.escape(checkout))))
    home = str(Path.home().resolve())
    if len(home) > 3:
        patterns.append(("current home path", re.compile(re.escape(home))))
    try:
        user = getpass.getuser()
    except Exception:
        user = ""
    if user and len(user) >= 3:
        patterns.append(("OS username in path", re.compile(rf"(?i)[/\\]{re.escape(user)}[/\\]")))
    return patterns


def scan_privacy_tree(root: Path, label: str) -> int:
    patterns = build_privacy_patterns()
    scanned = 0
    hits: list[str] = []
    for path in sorted(root.rglob("*")):
        if path.is_symlink():
            fail(f"Symlink found in extracted {label}: {path.relative_to(root)}")
        if not path.is_file():
            continue
        if path.suffix.lower() not in TEXT_SCAN_EXTS and path.name != "SHA256SUMS":
            continue
        scanned += 1
        rel = path.relative_to(root).as_posix()
        try:
            text = path.read_text(encoding="utf-8")
        except UnicodeDecodeError as exc:
            fail(f"Non-UTF-8 text file in {label}: {rel} ({exc})")
        for lineno, line in enumerate(text.splitlines(), 1):
            for reason, rx in patterns:
                if rx.search(line):
                    hits.append(f"{rel}:{lineno} [{reason}]")
                    break
    if hits:
        sample = "\n  ".join(hits[:15])
        fail(f"Privacy/path audit failed for {label} ({len(hits)} hit(s)):\n  {sample}")
    return scanned


def render_template(name: str, **values: str) -> str:
    tpl_path = ASSETS_DIR / name
    if not tpl_path.is_file():
        fail(f"Missing release asset template: {tpl_path}")
    return tpl_path.read_text(encoding="utf-8").format(**values)


def format_sha256sums(entries: dict[str, bytes]) -> bytes:
    lines = [f"{sha256_bytes(entries[k])}  {k}" for k in sorted(entries)]
    return ("\n".join(lines) + "\n").encode("utf-8")


def write_deterministic_zip(zip_path: Path, prefix: str, files: dict[str, bytes]) -> None:
    seen_lower: dict[str, str] = {}
    with zipfile.ZipFile(zip_path, "w", compression=zipfile.ZIP_DEFLATED, compresslevel=6) as zf:
        for rel in sorted(files):
            arcname = f"{prefix}/{rel}"
            validate_portable_path(arcname, seen_lower)
            info = zipfile.ZipInfo(arcname, date_time=ZIP_TIMESTAMP)
            info.compress_type = zipfile.ZIP_DEFLATED
            info.create_system = 3
            info.external_attr = 0o100644 << 16
            zf.writestr(info, files[rel])


def linked_atlas_guides(docs_dir: Path) -> tuple[str, ...]:
    # Later campaign guides link to each other. If any member is present,
    # require the complete set in both languages, preserving older snapshots.
    guides = tuple(f"{guide}-{language}.md" for guide in ("Ascension", "Battles", "Collection")
                   for language in ("zh", "en"))
    return guides if any((docs_dir / name).exists() for name in guides) else ()


def collect_docs(docs_dir: Path, guide_zh: Path, guide_en: Path) -> dict[str, bytes]:
    if guide_zh == guide_en:
        fail(f"--guide-zh and --guide-en must be distinct files: {guide_zh}")
    collected: dict[str, bytes] = {}
    for label, path, target in (
        ("EmperorsWrath-zh", guide_zh, "docs/EmperorsWrath-zh.md"),
        ("EmperorsWrath-en", guide_en, "docs/EmperorsWrath-en.md"),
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

    # The campaign guides are shared with later releases. Include their linked
    # chapter guides as a pair when present, keeping legacy 1.1 snapshots valid.
    chapters = ("ThreeFronts-zh.md", "ThreeFronts-en.md")
    extras = chapters if any((docs_dir / name).exists() for name in chapters) else ()
    for name in BASELINE_DOCS + extras + linked_atlas_guides(docs_dir):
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
    if not source_dir.is_dir() or source_dir.is_symlink():
        fail(f"Invalid source directory: {source_dir}")
    if not targets_file.is_file() or targets_file.is_symlink():
        fail(f"Missing tModLoader.targets: {targets_file}")
    if not build_local_file.is_file() or build_local_file.is_symlink():
        fail(f"Missing tools/build_local.py: {build_local_file}")

    files: dict[str, bytes] = {}
    skipped: list[str] = []

    files["README.md"] = render_template(
        "source_readme.md", version=version, tml_version=tml_version
    ).encode("utf-8")
    files["tModLoader.targets"] = targets_file.read_bytes()
    files["tools/build_local.py"] = build_local_file.read_bytes()
    files.update(docs_files)

    for dirpath, dirnames, filenames in os.walk(source_dir, followlinks=False):
        current = Path(dirpath)
        kept_dirs: list[str] = []
        for d in sorted(dirnames):
            full_d = current / d
            if full_d.is_symlink():
                skipped.append(f"{MOD}/{(full_d.relative_to(source_dir)).as_posix()} (symlink)")
                continue
            if d in SKIP_DIR_NAMES or d.startswith(".") or d.lower() in FORBIDDEN_DIR_NAMES:
                skipped.append(f"{MOD}/{(full_d.relative_to(source_dir)).as_posix()}/")
                continue
            kept_dirs.append(d)
        dirnames[:] = kept_dirs

        for fn in sorted(filenames):
            full_f = current / fn
            rel = full_f.relative_to(source_dir).as_posix()
            if full_f.is_symlink():
                skipped.append(f"{MOD}/{rel} (symlink)")
                continue
            if fn.startswith(".") or fn in ("Thumbs.db", "desktop.ini"):
                skipped.append(f"{MOD}/{rel}")
                continue
            ext = full_f.suffix.lower()
            if ext in FORBIDDEN_EXTS or ext == ".tmod" or ext == ".zip":
                skipped.append(f"{MOD}/{rel}")
                continue
            if ext not in ALLOWED_MOD_EXTS:
                fail(f"Unexpected file extension in mod source ({MOD}/{rel}); review before packaging.")
            files[f"{MOD}/{rel}"] = full_f.read_bytes()

    required_mod_files = {
        f"{MOD}/build.txt",
        f"{MOD}/{MOD}.csproj",
        f"{MOD}/{MOD}.cs",
        f"{MOD}/Localization/zh-Hans_Mods.{MOD}.hjson",
        f"{MOD}/Localization/en-US_Mods.{MOD}.hjson",
    }
    missing = sorted(required_mod_files - set(files))
    if missing:
        fail(f"Source package is missing required mod files: {missing}")

    files["SHA256SUMS"] = format_sha256sums(files)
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
    # UTF-8 BOM + CRLF ensures clean Chinese/English rendering in Windows Notepad as well as macOS/Linux.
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


def verify_and_extract_zip(
    zip_path: Path,
    prefix: str,
    expected_files: dict[str, bytes],
    extract_dir: Path,
    forbid_tmod: bool,
    label: str,
) -> Path:
    seen_lower: dict[str, str] = {}
    with zipfile.ZipFile(zip_path, "r") as zf:
        bad = zf.testzip()
        if bad is not None:
            fail(f"Corrupt ZIP entry in {label}: {bad}")
        infos = zf.infolist()
        if len(infos) != len(expected_files):
            fail(f"{label} entry count mismatch: zip={len(infos)}, expected={len(expected_files)}")
        for info in infos:
            if info.is_dir():
                fail(f"Unexpected directory entry in {label}: {info.filename}")
            if (info.external_attr >> 16) & 0o170000 == 0o120000:
                fail(f"Symlink entry forbidden in {label}: {info.filename}")
            validate_portable_path(info.filename, seen_lower)
            if not info.filename.startswith(prefix + "/"):
                fail(f"Entry outside root folder {prefix}/ in {label}: {info.filename}")
            rel = info.filename[len(prefix) + 1 :]
            parts = rel.split("/")
            if forbid_tmod and parts[0] not in ALLOWED_SOURCE_TOP:
                fail(f"Unexpected top-level entry in {label}: {info.filename}")
            parts_lower = [p.lower() for p in parts]
            for d in parts_lower[:-1]:
                if d in FORBIDDEN_DIR_NAMES:
                    fail(f"Forbidden directory {d!r} in {label}: {info.filename}")
            ext = Path(rel).suffix.lower()
            if ext in FORBIDDEN_EXTS or (forbid_tmod and ext in (".tmod", ".zip")):
                fail(f"Forbidden file type in {label}: {info.filename}")

        extract_dir.mkdir(parents=True, exist_ok=True)
        zf.extractall(extract_dir)

    root = extract_dir / prefix
    if not root.is_dir():
        fail(f"Extracted root folder missing for {label}: {root}")

    extracted_paths = sorted(p.relative_to(root).as_posix() for p in root.rglob("*") if p.is_file())
    if extracted_paths != sorted(expected_files):
        fail(f"Extracted file list mismatch for {label}.")

    # Verify actual extracted bytes on disk match expected bytes identically.
    for rel, expected in expected_files.items():
        actual = (root / rel).read_bytes()
        if actual != expected:
            fail(f"Extracted byte mismatch for {label}/{rel}")

    # Verify internal SHA256SUMS against actual extracted files on disk.
    sums_lines = (root / "SHA256SUMS").read_text(encoding="utf-8").splitlines()
    parsed_sums: dict[str, str] = {}
    for line in sums_lines:
        parts = line.split("  ", 1)
        if len(parts) != 2 or not re.fullmatch(r"[0-9a-f]{64}", parts[0]):
            fail(f"Malformed internal SHA256SUMS line in {label}: {line!r}")
        parsed_sums[parts[1]] = parts[0]
    expected_sum_keys = sorted(k for k in expected_files if k != "SHA256SUMS")
    if sorted(parsed_sums) != expected_sum_keys:
        fail(f"Internal SHA256SUMS key mismatch in {label}")
    for rel, digest in parsed_sums.items():
        if sha256_file(root / rel) != digest:
            fail(f"Internal SHA256SUMS verification failed for {label}/{rel}")

    return root


def verify_isolated_rebuild(extracted_source_root: Path, expected_version: str) -> TmodInfo:
    resolved_root = extracted_source_root.resolve()
    cmd = [sys.executable, "-B", "tools/build_local.py"]
    if os.name == "posix":
        cmd.append("--portable")
    proc = subprocess.run(
        cmd,
        cwd=resolved_root,
        text=True,
        stdout=subprocess.PIPE,
        stderr=subprocess.STDOUT,
    )
    log_path = resolved_root.parent / "source-rebuild.log"
    log_path.write_text(proc.stdout, encoding="utf-8")
    if proc.returncode != 0:
        tail = "\n".join(proc.stdout.splitlines()[-25:])
        fail(f"Isolated source rebuild failed (exit {proc.returncode}). Log: {log_path}\n{tail}")

    built_candidates = sorted((resolved_root / "obj").glob(f"release-*/save/Mods/{MOD}.tmod"))
    if len(built_candidates) != 1:
        fail(f"Expected 1 rebuilt .tmod under {resolved_root / 'obj'}, found {len(built_candidates)}")
    return inspect_tmod(built_candidates[0], expected_name=MOD, expected_version=expected_version, shareable=os.name == "posix")


def verify_rehearsal_contract(out_dir: Path, expected_version: str, expected_tmod_bytes: bytes) -> None:
    tmod_path = out_dir / f"{MOD}.tmod"
    sums_path = out_dir / "SHA256SUMS"
    if not tmod_path.is_file() or not sums_path.is_file():
        fail(f"Missing release artifacts in {out_dir}")
    actual_tmod_bytes = tmod_path.read_bytes()
    if actual_tmod_bytes != expected_tmod_bytes:
        fail(f"Published {MOD}.tmod does not match input bytes.")

    hashes = sums_path.read_text(encoding="utf-8").splitlines()
    tmod_line = f"{sha256_file(tmod_path)}  {tmod_path.name}"
    if tmod_line not in hashes:
        fail(f"SHA256SUMS incompatible with tools/rehearsal/run.py --release (missing {tmod_line!r})")

    seen_files: set[str] = set()
    for line in hashes:
        parts = line.split("  ", 1)
        if len(parts) != 2 or not re.fullmatch(r"[0-9a-f]{64}", parts[0]):
            fail(f"Malformed SHA256SUMS line in {sums_path}: {line!r}")
        name = parts[1]
        target = out_dir / name
        if not target.is_file():
            fail(f"SHA256SUMS references missing file: {target}")
        if sha256_file(target) != parts[0]:
            fail(f"SHA256SUMS mismatch for {target}")
        seen_files.add(name)

    expected_names = {
        f"{MOD}.tmod",
        f"TerraFalls-{expected_version}-Play.zip",
        f"TerraFalls-{expected_version}-Source.zip",
    }
    if seen_files != expected_names:
        fail(f"SHA256SUMS file set mismatch: got={sorted(seen_files)}, expected={sorted(expected_names)}")


def ensure_safe_dir(path: Path, label: str, forbid_game_dirs: bool = False) -> Path:
    if path.is_symlink():
        fail(f"{label} must not be a symlink: {path}")
    for ancestor in path.parents:
        if ancestor.is_symlink():
            fail(f"{label} must not traverse a symlink ({ancestor}): {path}")
    if forbid_game_dirs:
        low = path.as_posix().lower()
        for banned in ("/terraria/tmodloader", "/steamapps/common/tmodloader"):
            if banned in low:
                fail(f"{label} must not point into a tModLoader/Terraria directory: {path}")
    return path


def parse_args(argv: list[str]) -> argparse.Namespace:
    p = argparse.ArgumentParser(
        description="Package an already-tested Terra Falls .tmod as-is into a verified local release."
    )
    p.add_argument("tmod", type=Path, help="Path to the already-tested Warhammer40kMod.tmod")
    p.add_argument("--version", help="Expected version (defaults to version in <source-dir>/build.txt)")
    p.add_argument("--out", type=Path, help="Output directory (defaults to dist/v<version>)")
    p.add_argument("--source-dir", type=Path, default=ROOT / MOD, help="Mod source directory (default: Warhammer40kMod)")
    p.add_argument("--docs-dir", type=Path, default=ROOT / "docs", help="Baseline docs directory (default: docs)")
    p.add_argument(
        "--guide-zh",
        type=Path,
        default=ROOT / "docs" / "EmperorsWrath-zh.md",
        help="Chinese Emperor's Wrath player guide (default: docs/EmperorsWrath-zh.md)",
    )
    p.add_argument(
        "--guide-en",
        type=Path,
        default=ROOT / "docs" / "EmperorsWrath-en.md",
        help="English Emperor's Wrath player guide (default: docs/EmperorsWrath-en.md)",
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
    ensure_safe_dir(out_dir, "Output directory", forbid_game_dirs=True)
    if out_dir.exists():
        if not args.force:
            fail(f"Output directory already exists (pass --force to replace): {out_dir}")
        if not out_dir.is_dir():
            fail(f"Output path exists and is not a directory: {out_dir}")
        # --force may replace our own four output files only. Never recursively
        # delete a user-selected folder (or a previous release of a different version).
        permitted = {"SHA256SUMS", f"{MOD}.tmod", f"TerraFalls-{version}-Play.zip", f"TerraFalls-{version}-Source.zip"}
        for item in out_dir.iterdir():
            if item.name not in permitted or item.is_symlink() or not item.is_file():
                fail(f"Output contains unrelated data: {item}. Choose a fresh output directory.")

    work_parent = args.work_dir if args.work_dir.is_absolute() else (Path.cwd() / args.work_dir)
    work_parent.mkdir(parents=True, exist_ok=True)
    ensure_safe_dir(work_parent, "Work directory")
    work = Path(tempfile.mkdtemp(prefix=f"wrath-release-{version}-", dir=work_parent.resolve()))

    try:
        # 1. Inspect and verify input .tmod binary header, version, SHA-1, and compressed entries.
        tmod_info = inspect_tmod(tmod_path, expected_name=MOD, expected_version=version, shareable=True)
        tmod_bytes = tmod_path.read_bytes()
        print(
            f"[OK] Input .tmod verified: {tmod_info.mod_name} v{tmod_info.mod_version} "
            f"(tML {tmod_info.tml_version}, {tmod_info.file_count} entries, {tmod_info.size} bytes, sha256={tmod_info.sha256[:12]}...)"
        )

        # 2. Gather docs and build Play/Source payloads in memory, then write into isolated stage/.
        docs_files = collect_docs(docs_dir, guide_zh, guide_en)
        play_prefix = f"TerraFalls-{version}-Play"
        source_prefix = f"TerraFalls-{version}-Source"
        play_files = build_play_files(tmod_bytes, tmod_info, docs_files, version)
        source_files, skipped = collect_source_files(
            source_dir, targets_file, build_local_file, docs_files, version, tmod_info.tml_version
        )

        # For local builds tML's real input copy sits alongside save/Mods. Guard
        # against edits landing after the tested build but before Source.zip.
        snapshot = tmod_path.parent.parent / "ModSources" / MOD
        if snapshot.is_dir() and ROOT / "obj" in snapshot.parents:
            snap_files, _ = collect_source_files(
                snapshot, targets_file, build_local_file, docs_files, version, tmod_info.tml_version)
            changed = sorted(name for name in source_files.keys() | snap_files.keys()
                             if source_files.get(name) != snap_files.get(name))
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

        # 3. Extract both ZIPs to fresh empty directories and verify every extracted byte.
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

        # Stage a complete verified copy on the destination filesystem first.
        # On a replacement keep the prior version until the new copy is checked.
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
