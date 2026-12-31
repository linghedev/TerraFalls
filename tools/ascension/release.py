#!/usr/bin/env python3
"""Package a verified Four Domains binary using the shared local ZIP and rebuild checks."""
from pathlib import Path
from importlib.util import module_from_spec, spec_from_file_location
import hashlib
import sys

from library import VERSION, verify_fieldbook

ROOT=Path(__file__).resolve().parents[2]
spec=spec_from_file_location("four_domains_distribution", ROOT/"tools/threefronts/release.py")
base=module_from_spec(spec)
sys.modules[spec.name]=base
spec.loader.exec_module(base)
base.ASSETS_DIR=Path(__file__).resolve().parent/"release_assets"
base.BASELINE_DOCS+=tuple(f"{name}-{lang}.md" for name in ("Ascension","Battles","Collection") for lang in ("zh","en"))
base.BASELINE_DOCS+=("Fieldbook.html",)
base.wrath.TEXT_SCAN_EXTS.add(".html")
parse_shared=base.parse_args

def options(argv):
    if "--help" in argv or "-h" in argv:
        print(f"Terra Falls {VERSION} · Four Domains\n"
              "python3 -B tools/ascension/release.py /path/to/Warhammer40kMod.tmod [--out DIR] [--keep-work]\n"
              "Pass a tested portable build with a matching source snapshot. Rebuilds in isolation.")
        raise SystemExit(0)
    args=parse_shared(argv)
    if args.no_rebuild:
        base.fail("Four Domains releases require a source rebuild")
    if not VERSION.startswith("2.0.") or base.read_build_version(args.source_dir.resolve()) != VERSION:
        base.fail("Unexpected Four Domains build version")
    snapshot=args.tmod.resolve().parents[1]/"ModSources"/base.MOD
    if not snapshot.is_dir() or ROOT/"obj" not in snapshot.parents:
        base.fail("Use the verified portable build inside this project's obj directory")
    digest=hashlib.sha256(args.tmod.read_bytes()).hexdigest()
    try:
        verify_fieldbook(args.docs_dir.resolve(), digest)
    except (ValueError, OSError, KeyError, TypeError) as error:
        base.fail(f"Refresh the bilingual fieldbook and guides from the tested registry: {error}")
    return args

base.parse_args=options
if __name__=="__main__":
    try:
        raise SystemExit(base.main())
    except base.ReleaseError as error:
        print(f"[FAIL] {error}",file=sys.stderr)
        raise SystemExit(1)
