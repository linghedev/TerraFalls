#!/usr/bin/env python3
"""Self-contained tests for tools/wrath/merge_localization.py (copies only; originals untouched)."""
from __future__ import annotations

import hashlib
import json
from pathlib import Path
import shutil
import sys
import tempfile
import unittest

sys.path.insert(0, str(Path(__file__).resolve().parent))
import merge_localization as ml


def sha256(path: Path) -> str:
    return hashlib.sha256(path.read_bytes()).hexdigest()


class MergeLocalizationTests(unittest.TestCase):
    def test_real_copies_add_replace_multiline_empty_and_idempotent(self):
        orig_zh_hash = sha256(ml.DEFAULT_ZH)
        orig_en_hash = sha256(ml.DEFAULT_EN)

        with tempfile.TemporaryDirectory() as tmp:
            tmp_dir = Path(tmp)
            copy_zh = tmp_dir / ml.DEFAULT_ZH.name
            copy_en = tmp_dir / ml.DEFAULT_EN.name
            shutil.copy2(ml.DEFAULT_ZH, copy_zh)
            shutil.copy2(ml.DEFAULT_EN, copy_en)

            # Inject comments into the copies to verify preservation alongside real tML content.
            zh_with_comments = "// Header comment zh\n# Second comment zh\n" + copy_zh.read_text(encoding="utf-8")
            en_with_comments = "// Header comment en\n# Second comment en\n" + copy_en.read_text(encoding="utf-8")
            copy_zh.write_text(zh_with_comments, encoding="utf-8")
            copy_en.write_text(en_with_comments, encoding="utf-8")

            mod_a = tmp_dir / "a_sample.json"
            mod_b = tmp_dir / "b_sample.json"
            mod_a.write_text(
                json.dumps(
                    {
                        # Replace existing multiline tooltip with new multiline tooltip
                        "Items.Bolter.Tooltip": {
                            "zh": "重制爆弹枪提示第1行\n第2行：命中后内爆",
                            "en": "Reworked bolter line 1\nLine 2: mass-reactive detonation",
                        },
                        # Replace existing single-line key with multiline + placeholder
                        "DebugPanel.Given": {
                            "zh": "装备已发放。\n提示：请检查背包空位。",
                            "en": "Kit issued.\nTip: check free inventory slots.",
                        },
                        # Replace existing multiline key with single-line
                        "Items.ThunderHammer.Tooltip": {
                            "zh": "重锤震击地面电浪",
                            "en": "Slams an electric shockwave across the ground",
                        },
                        # Add empty string key (explicitly allowed for non-DisplayName)
                        "DebugPanel.EmptyHint": {"zh": "", "en": ""},
                        # Add dotted sibling under UI.*
                        "UI.WrathBanner": {"zh": "[帝皇之怒] 就绪", "en": "[Emperor's Wrath] Ready"},
                        # Add dotted leaf under Projectiles.*
                        "Projectiles.WrathWave.DisplayName": {"zh": "帝怒震波", "en": "Wrath Wave"},
                    },
                    ensure_ascii=False,
                    indent=2,
                ),
                encoding="utf-8",
            )
            mod_b.write_text(
                json.dumps(
                    {
                        # Add brand-new nested Item with empty Tooltip
                        "Items.WrathRelic.DisplayName": {"zh": "帝怒圣物", "en": "Wrath Relic"},
                        "Items.WrathRelic.Tooltip": {"zh": "", "en": ""},
                        # Add brand-new top-level nested section with placeholders and quoting edge cases
                        "Legions.Ultramarines.Title": {"zh": "{0} · 极限战士", "en": "{0} · Ultramarines"},
                        "Legions.Ultramarines.Tag": {"zh": "true", "en": "true"},
                        "Legions.Ultramarines.Escaped": {"zh": "{{双花括号}} {0}", "en": "{{DoubleBraces}} {0}"},
                    },
                    ensure_ascii=False,
                    indent=2,
                ),
                encoding="utf-8",
            )

            out_dir = tmp_dir / "merged_out"
            report1 = ml.run_merge(
                zh_path=copy_zh,
                en_path=copy_en,
                module_files=[mod_a, mod_b],
                output_dir=out_dir,
                verify_idempotent=True,
            )
            self.assertEqual(report1["zh"]["replaced"], 3)
            self.assertEqual(report1["zh"]["added"], 8)
            self.assertEqual(report1["en"]["replaced"], 3)
            self.assertEqual(report1["en"]["added"], 8)

            out_zh = out_dir / ml.DEFAULT_ZH.name
            out_en = out_dir / ml.DEFAULT_EN.name
            pass1_zh = out_zh.read_text(encoding="utf-8")
            pass1_en = out_en.read_text(encoding="utf-8")

            # Verify comments preserved verbatim
            self.assertIn("// Header comment zh", pass1_zh)
            self.assertIn("# Second comment zh", pass1_zh)
            self.assertIn("// Header comment en", pass1_en)
            self.assertIn("# Second comment en", pass1_en)

            # Verify empty strings serialized explicitly as ""
            self.assertIn('EmptyHint: ""', pass1_zh)
            self.assertIn('Tooltip: ""', pass1_zh)

            # Verify multiline serialized with '''
            self.assertIn("'''", pass1_zh)

            # Verify parsed values exact match
            parsed_zh = ml.parse_hjson(pass1_zh, "pass1_zh").entries
            parsed_en = ml.parse_hjson(pass1_en, "pass1_en").entries
            self.assertEqual(parsed_zh["DebugPanel.EmptyHint"].value, "")
            self.assertEqual(parsed_en["Items.WrathRelic.Tooltip"].value, "")
            self.assertEqual(parsed_zh["Items.Bolter.Tooltip"].value, "重制爆弹枪提示第1行\n第2行：命中后内爆")
            self.assertEqual(parsed_zh["Legions.Ultramarines.Title"].value, "{0} · 极限战士")
            self.assertEqual(parsed_zh["UI.PlasmaHeat"].value, "等离子热量")
            self.assertEqual(parsed_zh["UI.WrathBanner"].value, "[帝皇之怒] 就绪")

            # Run a third pass in-place on the COPIES in out_dir and verify byte-for-byte idempotency
            report2 = ml.run_merge(
                zh_path=out_zh,
                en_path=out_en,
                module_files=[mod_a, mod_b],
                in_place=True,
                verify_idempotent=True,
            )
            self.assertEqual(report2["zh"]["added"], 0)
            self.assertEqual(report2["zh"]["replaced"], 0)
            self.assertEqual(out_zh.read_text(encoding="utf-8"), pass1_zh)
            self.assertEqual(out_en.read_text(encoding="utf-8"), pass1_en)

        # Ensure real repo HJSON files were never modified
        self.assertEqual(sha256(ml.DEFAULT_ZH), orig_zh_hash)
        self.assertEqual(sha256(ml.DEFAULT_EN), orig_en_hash)

    def test_block_comments_and_empty_blocks_preserved(self):
        sample = (
            "/*\n"
            " * Multi-line header comment\n"
            " */\n"
            "Section: {\n"
            "\t// inline section comment\n"
            "\tKeep: 原文\n"
            "\tEmptySub: {}\n"
            "}\n"
        )
        merged, stats = ml.merge_hjson_text(
            sample,
            {"Section.EmptySub.Child": "新值", "Section.Added": "附加"},
            "sample",
        )
        self.assertEqual(stats["added"], 2)
        self.assertIn("Multi-line header comment", merged)
        self.assertIn("// inline section comment", merged)
        doc = ml.parse_hjson(merged, "merged")
        self.assertEqual(doc.entries["Section.Keep"].value, "原文")
        self.assertEqual(doc.entries["Section.EmptySub.Child"].value, "新值")
        self.assertEqual(doc.entries["Section.Added"].value, "附加")
        # Idempotent
        merged2, stats2 = ml.merge_hjson_text(
            merged,
            {"Section.EmptySub.Child": "新值", "Section.Added": "附加"},
            "sample2",
        )
        self.assertEqual(merged2, merged)
        self.assertEqual(stats2["added"], 0)
        self.assertEqual(stats2["replaced"], 0)

    def test_validation_rejections(self):
        with tempfile.TemporaryDirectory() as tmp:
            tmp_dir = Path(tmp)
            base_zh = tmp_dir / "zh.hjson"
            base_en = tmp_dir / "en.hjson"
            base_zh.write_text("DebugPanel: {\n\tKit: 装备包\n}\n", encoding="utf-8")
            base_en.write_text("DebugPanel: {\n\tKit: Get kit\n}\n", encoding="utf-8")

            def check_bad(payload: dict, expected_substr: str):
                p = tmp_dir / "bad.json"
                p.write_text(json.dumps(payload, ensure_ascii=False), encoding="utf-8")
                with self.assertRaises(ml.LocalizationError) as ctx:
                    ml.run_merge(base_zh, base_en, [p])
                self.assertIn(expected_substr, str(ctx.exception))

            # 1. Root prefix forbidden
            check_bad({"Mods.Warhammer40kMod.DebugPanel.Kit": {"zh": "a", "en": "b"}}, "relative")
            # 2. Placeholder mismatch
            check_bad({"DebugPanel.Msg": {"zh": "剩余 {0} 秒", "en": "{0}s of {1}"}}, "placeholder mismatch")
            # 3. Unbalanced brace
            check_bad({"DebugPanel.BadBrace": {"zh": "错误 {0", "en": "Bad {0"}}, "Unbalanced brace")
            # 4. Empty DisplayName forbidden
            check_bad({"Items.Test.DisplayName": {"zh": "   ", "en": "Test"}}, "empty DisplayName")
            # 5. Missing Tooltip for Item DisplayName
            check_bad({"Items.Test.DisplayName": {"zh": "测试", "en": "Test"}}, "Missing Tooltip")
            # 6. Leaf vs branch collision
            check_bad({"DebugPanel.Kit.Sub": {"zh": "子项", "en": "Sub"}}, "collision")
            # 7. Unresolved key prefix inside value
            check_bad({"DebugPanel.Leak": {"zh": "Mods.Warhammer40kMod.X", "en": "ok"}}, "unresolved key prefix")
            # 8. Missing en field
            check_bad({"DebugPanel.Half": {"zh": "只有中文"}}, "exactly keys")

            # 9. Conflicting keys across two module JSON files
            p1 = tmp_dir / "m1.json"
            p2 = tmp_dir / "m2.json"
            p1.write_text(json.dumps({"DebugPanel.Dup": {"zh": "一", "en": "One"}}), encoding="utf-8")
            p2.write_text(json.dumps({"DebugPanel.Dup": {"zh": "二", "en": "Two"}}), encoding="utf-8")
            with self.assertRaises(ml.LocalizationError) as ctx:
                ml.run_merge(base_zh, base_en, [p1, p2])
            self.assertIn("Conflicting", str(ctx.exception))

            # 10. Refuse --output-dir pointing at original directory
            with self.assertRaises(ml.LocalizationError) as ctx:
                ml.run_merge(base_zh, base_en, [p1], output_dir=tmp_dir)
            self.assertIn("must not point at original", str(ctx.exception))

    def test_production_access_json_if_present(self):
        access_json = ml.DEFAULT_MODULES_DIR / "access.json"
        if not access_json.is_file():
            self.skipTest("access.json not yet created")
        with tempfile.TemporaryDirectory() as tmp:
            out_dir = Path(tmp) / "out"
            report = ml.run_merge(
                zh_path=ml.DEFAULT_ZH,
                en_path=ml.DEFAULT_EN,
                module_files=[access_json],
                output_dir=out_dir,
                verify_idempotent=True,
            )
            self.assertGreater(report["module_keys"], 0)
            self.assertTrue(report["idempotent"])


if __name__ == "__main__":
    unittest.main(verbosity=2)
