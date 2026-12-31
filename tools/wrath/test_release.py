"""Keep the packaged player manual and local combat data in step."""
from __future__ import annotations

import json
from pathlib import Path, PurePosixPath
import re
import unittest

import release


class DeliveryTests(unittest.TestCase):
    def test_codex_table(self):
        src = (release.ROOT / release.MOD / "Common/Doctrines/LegionData.cs").read_text(encoding="utf-8")
        keys = re.findall(r'new\(LegionId\.(\w+),\s*"(\w+)".*?UnlockRule\.(\w+),.*?cooldownTicks:\s*(\d+)', src, re.S)
        loc = json.loads((release.ROOT / 'production/EmperorsWrath/legions.json').read_text(encoding="utf-8"))
        self.assertEqual(len(keys), 24)
        self.assertEqual(len({row[0] for row in keys}), 24)
        self.assertEqual(sum(row[2] == "Starter" for row in keys), 6)
        for lang in ("zh", "en"):
            with self.subTest(language=lang):
                guide = (release.ROOT / f"docs/EmperorsWrath-{lang}.md").read_text(encoding="utf-8")
                rows = re.findall(r'^\| \*\*(.+?)\*\* \| ([^|]+) \| ([0-9.]+)\s*(?:s|秒) \| .*? \| .*? \| (.+?) \|$', guide, re.M)
                self.assertEqual(len(rows), 24)
                found = {name: (art, round(60 * float(cd)), ("初始可用" if lang == "zh" else "Starter") in gate)
                         for name, art, cd, gate in rows}
                for member, key, unlock, ticks in keys:
                    self.assertEqual(member, key)
                    prefix = f"Doctrines.Legions.{key}."
                    name = loc[prefix + "Name"][lang]
                    self.assertEqual(found.get(name), (loc[prefix + "Art"][lang], int(ticks), unlock == 'Starter'), name)

    def test_play_archive_local_links(self):
        docs = release.ROOT / "docs"
        files = release.collect_docs(docs, docs / "EmperorsWrath-zh.md", docs / "EmperorsWrath-en.md")
        files["INSTALL.md"] = (release.ASSETS_DIR / "play_install.md").read_bytes()
        for name, content in files.items():
            for link in re.findall(r'\]\(([^)#]+)', content.decode("utf-8")):
                with self.subTest(file=name, link=link):
                    self.assertIn(str(PurePosixPath(name).parent / link), files)

    def test_windows_and_extraction_names(self):
        seen = {}
        release.validate_portable_path("docs/Play.md", seen)
        for name in ("docs/play.md", "docs/NUL.txt", "../Save", "docs/a\\b", "/Mods", "tools/..", "docs/file."):
            with self.subTest(name=name), self.assertRaises(release.ReleaseError):
                release.validate_portable_path(name, seen)


if __name__ == '__main__':
    unittest.main()
