"""Verify Three Fronts 1.2.0 player guides, archive links, packaging safety, and wrath reuse."""
from __future__ import annotations

import json
from pathlib import Path, PurePosixPath
import re
import tempfile
import unittest

import release


class ThreeFrontsDeliveryTests(unittest.TestCase):
    def test_reuses_wrath_release_without_mutating_it(self):
        self.assertIs(release.inspect_tmod, release.wrath.inspect_tmod)
        self.assertIs(release.verify_and_extract_zip, release.wrath.verify_and_extract_zip)
        self.assertIs(release.verify_isolated_rebuild, release.wrath.verify_isolated_rebuild)
        self.assertIs(release.verify_rehearsal_contract, release.wrath.verify_rehearsal_contract)
        self.assertEqual(release.wrath.ASSETS_DIR, release.ROOT / "tools" / "wrath" / "release_assets")
        self.assertEqual(release.ASSETS_DIR, release.ROOT / "tools" / "threefronts" / "release_assets")

    def test_oaths_table_matches_source_and_localization(self):
        oath_src = (release.ROOT / release.MOD / "Common/Oaths/OathData.cs").read_text(encoding="utf-8")
        oath_rows = re.findall(
            r'new\(LegionId\.(\w+),\s*"(\w+)",\s*OathGoalKind\.(\w+),\s*(\d+)',
            oath_src,
        )
        oath_loc = json.loads((release.ROOT / "production/ThreeFronts/Oaths.json").read_text(encoding="utf-8"))
        legion_loc = json.loads((release.ROOT / "production/EmperorsWrath/legions.json").read_text(encoding="utf-8"))

        self.assertEqual(len(oath_rows), 24)
        self.assertEqual(len({r[0] for r in oath_rows}), 24)

        for lang in ("zh", "en"):
            with self.subTest(language=lang):
                guide = (release.ROOT / f"docs/ThreeFronts-{lang}.md").read_text(encoding="utf-8")
                rows = re.findall(
                    r"^\| \*\*(.+?)\*\* \| ([^|]+) \| (\d+) \| ([^|]+) \| ([^|]+) \|$",
                    guide,
                    re.M,
                )
                self.assertEqual(len(rows), 24)
                found = {name: (int(target), trait.strip()) for name, _obj, target, trait, _eff in rows}
                for legion, key, _kind, target in oath_rows:
                    self.assertEqual(legion, key)
                    name = legion_loc[f"Doctrines.Legions.{key}.Name"][lang]
                    trait = oath_loc[f"Oaths.Trait.{key}"][lang]
                    self.assertEqual(found.get(name), (int(target), trait), f"{lang}:{key}")

    def test_core_120_facts_in_bilingual_guides(self):
        # Verify OathGlaive recipe and drill commands match C# source.
        rewards_src = (release.ROOT / release.MOD / "Common/Chapters/ChapterRewards.cs").read_text(encoding="utf-8")
        self.assertIn(".AddIngredient<PowerSword>()", rewards_src)
        self.assertIn(".AddIngredient<CeramiteBar>(8)", rewards_src)
        self.assertIn(".AddIngredient<WarpEssence>(4)", rewards_src)

        cmd_src = (release.ROOT / release.MOD / "Common/Commands/WarhammerCommand.cs").read_text(encoding="utf-8")
        for token in ('case "a":', 'case "b":', 'case "c":', 'case "ride":', 'case "stop":'):
            self.assertIn(token, cmd_src)

        for lang in ("zh", "en"):
            guide = (release.ROOT / f"docs/ThreeFronts-{lang}.md").read_text(encoding="utf-8")
            for required in (
                "ShiftingEye",
                "BroodFang",
                "VigilPrism",
                "BroodMortar",
                "OathGlaive",
                "PowerSword",
                "CeramiteBar",
                "WarpEssence",
                "/wh40k a",
                "/wh40k b",
                "/wh40k c",
                "/wh40k ride",
                "/wh40k stop",
            ):
                with self.subTest(lang=lang, required=required):
                    self.assertIn(required, guide)

    def test_play_and_source_archive_local_links(self):
        docs = release.ROOT / "docs"
        docs_files = release.collect_docs(docs, docs / "ThreeFronts-zh.md", docs / "ThreeFronts-en.md")
        expected_docs = {
            "docs/ThreeFronts-zh.md",
            "docs/ThreeFronts-en.md",
            "docs/EmperorsWrath-zh.md",
            "docs/EmperorsWrath-en.md",
            "docs/Play.md",
            "docs/Play-en.md",
            "docs/Crafting-zh-Hans.md",
            "docs/Crafting-en-US.md",
            "docs/Ascension-zh.md",
            "docs/Ascension-en.md",
            "docs/Battles-zh.md",
            "docs/Battles-en.md",
            "docs/Collection-zh.md",
            "docs/Collection-en.md",
        }
        self.assertEqual(set(docs_files), expected_docs)

        play_markdown = dict(docs_files)
        play_markdown["INSTALL.md"] = release.render_template(
            "play_install.md", version="1.2.0", tml_version="2026.10.3.1", tmod_sha256="0" * 64
        ).encode("utf-8")
        for name, content in play_markdown.items():
            for link in re.findall(r"\]\(([^)#]+)", content.decode("utf-8")):
                if link.startswith(("http://", "https://")):
                    continue
                resolved = str(PurePosixPath(name).parent / link)
                with self.subTest(archive="Play.zip", file=name, link=link):
                    self.assertIn(resolved, play_markdown)

        source_markdown = dict(docs_files)
        source_markdown["README.md"] = release.render_template(
            "source_readme.md", version="1.2.0", tml_version="2026.10.3.1"
        ).encode("utf-8")
        for name, content in source_markdown.items():
            for link in re.findall(r"\]\(([^)#]+)", content.decode("utf-8")):
                if link.startswith(("http://", "https://")):
                    continue
                resolved = str(PurePosixPath(name).parent / link)
                with self.subTest(archive="Source.zip", file=name, link=link):
                    self.assertIn(resolved, source_markdown)

    def test_privacy_audit_on_docs_and_templates(self):
        docs = release.ROOT / "docs"
        docs_files = release.collect_docs(docs, docs / "ThreeFronts-zh.md", docs / "ThreeFronts-en.md")
        with tempfile.TemporaryDirectory(prefix="threefronts-privacy-") as tmp:
            root = Path(tmp)
            for rel, raw in docs_files.items():
                dest = root / rel
                dest.parent.mkdir(parents=True, exist_ok=True)
                dest.write_bytes(raw)
            (root / "INSTALL.md").write_text(
                release.render_template("play_install.md", version="1.2.0", tml_version="2026.10.3.1", tmod_sha256="0" * 64),
                encoding="utf-8",
            )
            (root / "README.txt").write_text(
                release.render_template("play_readme.txt", version="1.2.0", tml_version="2026.10.3.1", tmod_sha256="0" * 64),
                encoding="utf-8",
            )
            (root / "README.md").write_text(
                release.render_template("source_readme.md", version="1.2.0", tml_version="2026.10.3.1"),
                encoding="utf-8",
            )
            scanned = release.scan_privacy_tree(root, "ThreeFronts docs & templates")
            self.assertEqual(scanned, len(docs_files) + 3)

    def test_output_safety_guards(self):
        # Protects prior dist releases, rollback archives, and global tModLoader dirs.
        for bad in (
            release.ROOT / "dist",
            release.ROOT / "dist" / "v1.0.0",
            release.ROOT / "dist" / "v1.1.0",
            release.ROOT / "dist" / "rollback",
            Path("/tmp/Steam/steamapps/common/tModLoader/Mods"),
            Path("/tmp/Terraria/tModLoader/Mods"),
        ):
            with self.subTest(path=str(bad)), self.assertRaises(release.ReleaseError):
                release.guard_output_dir(bad, "1.2.0")

        # Allows dist/v1.2.0 and temporary paths under obj/.
        release.guard_output_dir(release.ROOT / "dist" / "v1.2.0", "1.2.0")
        release.guard_output_dir(release.ROOT / "obj" / "threefronts-smoke", "1.2.0")

    def test_source_collection_manifest_integrity(self):
        docs = release.ROOT / "docs"
        docs_files = release.collect_docs(docs, docs / "ThreeFronts-zh.md", docs / "ThreeFronts-en.md")
        src_files, _skipped = release.collect_source_files(
            release.ROOT / release.MOD,
            release.ROOT / "tModLoader.targets",
            release.ROOT / "tools" / "build_local.py",
            docs_files,
            "1.2.0",
            "2026.10.3.1",
        )
        self.assertIn("README.md", src_files)
        self.assertIn("ThreeFronts-zh.md", src_files["README.md"].decode("utf-8"))
        self.assertIn("docs/ThreeFronts-zh.md", src_files)
        self.assertIn("docs/ThreeFronts-en.md", src_files)
        self.assertIn("tools/build_local.py", src_files)
        self.assertIn("tModLoader.targets", src_files)
        expected_sums = release.format_sha256sums({k: v for k, v in src_files.items() if k != "SHA256SUMS"})
        self.assertEqual(src_files["SHA256SUMS"], expected_sums)


if __name__ == "__main__":
    unittest.main()
