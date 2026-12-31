"""Test the bilingual ninth page and the audit boundary without starting the game."""
from __future__ import annotations

import json
from pathlib import Path
import re
import sys
import tempfile
import unittest

import evidence
from evidence import ROOT, VERSION

sys.path.append(str(ROOT / "tools" / "wrath"))
import merge_localization as localization


class FieldGuideTests(unittest.TestCase):
    def test_modules_already_match_shipped_strings(self):
        modules = ROOT / "production" / "ThreeFronts"
        files = localization.collect_module_files(modules, [])
        zh, en, _ = localization.load_module_updates(files)
        self.assertEqual(zh.keys(), en.keys())
        for culture, updates in (("zh-Hans", zh), ("en-US", en)):
            path = ROOT / "Warhammer40kMod" / "Localization" / f"{culture}_Mods.Warhammer40kMod.hjson"
            source = path.read_text("utf-8")
            with self.subTest(culture=culture):
                merged, stats = localization.merge_hjson_text(source, updates)
                self.assertEqual(merged, source, stats)

    def test_ninth_page_and_rebindable_action_text(self):
        root = ROOT / "Warhammer40kMod" / "Common"
        manual = (root / "UI" / "ManualSystem.cs").read_text("utf-8")
        cards = (root / "UI" / "ChapterPages.cs").read_text("utf-8")
        command = (root / "Commands" / "WarhammerCommand.cs").read_text("utf-8")
        self.assertIn("const int ChaptersPageIndex = 8;", manual)
        self.assertIn("OpenPage(ManualPage.ChaptersPageIndex)", command)
        entries = json.loads((ROOT / "production" / "ThreeFronts" / "Pages.json").read_text("utf-8"))
        required = {
            "FrontABody": ([], []),
            "FrontBBody": (["0", "1", "2"], ["ParryKeyLabel", "EvadeKeyLabel", "ArtKeyLabel"]),
            "FrontCBody": (["0", "1", "1"], ["fangName", "ExitBinding"]),
            "FrontBTrigger": (["0"], ["codexKey"]),
            "Heading8": ([], []), "Tip8": ([], []),
        }
        for key, (params, arguments) in required.items():
            full = "Manual." + key
            source = manual if key.endswith("8") else cards
            index = source.index('PagesText.Get("' + full + '"')
            call = source[index:source.index("),", index)]
            for arg in arguments:
                self.assertIn(arg, call)
            for text in entries[full].values():
                with self.subTest(key=full, text=text):
                    self.assertEqual(sorted(re.findall(r"\{(\d+)\}", text)), params)
                    self.assertIn(json.dumps(text, ensure_ascii=False), call)
                    if key.endswith("Body"):
                        self.assertEqual(len(text.splitlines()), 2)
                    self.assertNotRegex(text, r"\[(?:X|Z|G|K|V|O)\]")

    def test_old_guide_bundles_and_new_bilingual_pair(self):
        import release
        with tempfile.TemporaryDirectory() as raw:
            docs = Path(raw)
            for name in release.BASELINE_DOCS:
                (docs / name).write_text("Campaign", "utf-8")
            args = (docs, docs / "EmperorsWrath-zh.md", docs / "EmperorsWrath-en.md")
            self.assertEqual(len(release.wrath.collect_docs(*args)), 6)
            (docs / "ThreeFronts-zh.md").write_text("三线战役", "utf-8")
            with self.assertRaises(release.ReleaseError):
                release.wrath.collect_docs(*args)
            (docs / "ThreeFronts-en.md").write_text("Three Fronts", "utf-8")
            self.assertEqual(len(release.wrath.collect_docs(*args)), 8)
            (docs / "Ascension-zh.md").write_text("战区星图", "utf-8")
            for collector in (release.collect_docs, release.wrath.collect_docs):
                with self.assertRaises(release.ReleaseError):
                    collector(*args)
            for guide in ("Ascension", "Battles", "Collection"):
                for lang in ("zh", "en"):
                    (docs / f"{guide}-{lang}.md").write_text(guide, "utf-8")
            for collector in (release.collect_docs, release.wrath.collect_docs):
                self.assertEqual(len(collector(*args)), 14)

    def test_panels_share_a_cursor_safe_layer(self):
        root = ROOT / "Warhammer40kMod" / "Common"
        for file in ("UI/ManualSystem.cs", "Doctrines/DoctrineUI.cs", "UI/DebugPanel.cs"):
            with self.subTest(file=file):
                self.assertIn("FieldPage.OverlayIndex(layers)", (root / file).read_text("utf-8"))
        layers = (root / "UI/FieldButtons.cs").read_text("utf-8")
        self.assertIn("Vanilla: Cursor", layers)
        self.assertIn("Vanilla: Player Chat", layers)


class PublicEvidenceTests(unittest.TestCase):
    def test_reject_stale_or_failed_run(self):
        with tempfile.TemporaryDirectory() as raw:
            folder = Path(raw)
            report = {"target_sha256": "other", "passed": True}
            (folder / "summary.json").write_text(json.dumps(report), encoding="utf-8")
            with self.assertRaisesRegex(ValueError, "different package"):
                evidence.verify_suite("matrix", folder, "current")
            report.update(target_sha256="current", passed=False)
            (folder / "summary.json").write_text(json.dumps(report), encoding="utf-8")
            with self.assertRaisesRegex(ValueError, "failed"):
                evidence.verify_suite("matrix", folder, "current")

    def test_drop_private_details_but_reject_hidden_failures(self):
        check = {"id": "fully_loaded", "status": "pass", "detail": "/Users/private/example"}
        verdict = {"passed": True, "checks": [check], "summary": {"passed": 1, "failed": 0}}
        self.assertEqual(evidence.check_ids(verdict, "sample"), ["fully_loaded"])
        verdict["summary"]["passed"] = 2
        with self.assertRaisesRegex(ValueError, "Bad count"):
            evidence.check_ids(verdict, "sample")
        check["status"] = "fail"
        with self.assertRaisesRegex(ValueError, "failed check"):
            evidence.check_ids(verdict, "sample")

    def test_still_needs_native_resolution_and_probe_record(self):
        with tempfile.TemporaryDirectory() as raw:
            folder = Path(raw)
            case = folder / "single"
            (case / "stills").mkdir(parents=True)
            (case / "result.json").write_text('{"stills":[]}', encoding="utf-8")
            with self.assertRaisesRegex(ValueError, "not recorded"):
                evidence.capture({"front": folder}, "front", "unknown")
            (case / "result.json").write_text('{"stills":["stills/unknown.png"]}', encoding="utf-8")
            (case / "stills/unknown.png").write_bytes(b"invalid")
            with self.assertRaisesRegex(ValueError, "1280 x 720"):
                evidence.capture({"front": folder}, "front", "unknown")

    def test_combat_probe_keeps_game_damage_authoritative(self):
        harness = ROOT / "tools" / "frontcheck" / "FrontCheck"
        live = (harness / "CombatSuite.cs").read_text("utf-8")
        source = re.sub(r"//.*", "", live)
        # Damage, immunity and winning must be consequences of player inputs.
        for forbidden in ("ApplyDamageToNPC", "LegalStrikeNpc", ".StrikeNPC(", "NewProjectile(",
                          "Pilot.immune", ".life =", ".Victories =", "SpawnOnPlayer("):
            self.assertNotIn(forbidden, source.replace("==", "EQ"))
        self.assertIn("OnHitNPCWithProj", source)
        self.assertIn("OnHurt", source)
        single = (harness / "SingleSuite.cs").read_text("utf-8")
        self.assertRegex(single, r"if \(Guard.IsCombat\)\s*\{\s*TickCombat\(\);\s*return;\s*\}")
        self.assertLess(single.index("TickCombat();"), single.index("Pilot.immune = true;"))

    def test_oath_cards_require_verified_objective_counts(self):
        data = (ROOT / "Warhammer40kMod/Common/Oaths/OathData.cs").read_text("utf-8")
        pairs = re.findall(r'new\(LegionId\.(\w+),\s*"\w+",\s*OathGoalKind\.\w+,\s*(\d+)', data)
        matrix = [{"id": i, "legion": name, "target": int(value), "passed": True}
                  for i, (name, value) in enumerate(pairs)]
        cards = evidence.oath_cards(matrix)
        self.assertEqual(len(cards), 24)
        self.assertEqual(cards["SpaceWolves"]["target"], 14)
        for key, card in cards.items():
            for lang in ("zh", "en"):
                self.assertNotIn("{", card["objective"][lang])
                self.assertNotIn(card["trait"][lang], card["reward"][lang])
        matrix[0]["target"] += 1
        with self.assertRaisesRegex(ValueError, "Oath target"):
            evidence.oath_cards(matrix)
        with self.assertRaisesRegex(ValueError, "24 tested"):
            evidence.oath_cards(matrix[:-1])

    def test_outdoor_probe_does_not_shape_or_control_world(self):
        lab = ROOT / "tools/frontcheck/FrontCheck"
        src = re.sub(r"//.*", "", (lab / "OutdoorSuite.cs").read_text("utf-8"))
        for forbidden in ("FlattenArena(", "SetDaytime(", "Main.dayTime =", "Main.time =", "immune =",
                          "WorldGen.KillTile", "WorldGen.PlaceTile", "Pilot.armor[0] =", ".SetDefaults(",
                          "Pilot.statLife =", "ApplyDamageToNPC", ".StrikeNPC("):
            self.assertNotIn(forbidden, src)
        for command in ("a", "b", "c", "stop"):
            self.assertEqual(src.count(f'Chat("{command}")'), 2)
        for step in ("natural_a_skip", "natural_c_skip", "natural_topology", "quick_b_complete"):
            self.assertIn(step, src)
        single = (lab / "SingleSuite.cs").read_text("utf-8")
        self.assertLess(single.index("TickOutdoors();"), single.index("Pilot.immune = true;"))
        self.assertRegex(single, r'TickOutdoors\(\);\s*return;')

    def test_unique_gallery_frames(self):
        self.assertEqual(VERSION, "1.2.0")
        frames = [(s, k) for _, s, k, *_ in evidence.SHOTS]
        self.assertEqual(len(frames), len(set(frames)))
        self.assertEqual({g for g, *_ in evidence.SHOTS}, {"A", "B", "C", "UI"})
        for src, key in frames:
            self.assertIn(src, evidence.SOURCES)
            self.assertRegex(key, r"^[a-z0-9_]+$")
        template = Path(evidence.__file__).with_name("gallery.html").read_text("utf-8")
        self.assertNotRegex(template, r"(?i)https?://")
        self.assertEqual(template.count("@@PNGS@@"), 1)
        self.assertEqual(template.count("@@CAPTURES@@"), 1)


if __name__ == "__main__":
    unittest.main()
