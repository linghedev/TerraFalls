"""Offline distribution checks. No user directories or active game clients required."""
from __future__ import annotations

import copy
from html.parser import HTMLParser
import json
from pathlib import Path
import re
import shutil
from tempfile import TemporaryDirectory
import unittest

import library
import matrix
import release
from report import verify_duo_coverage, verify_loadouts, verify_discharge
import gallery


DOCS = library.ROOT / "docs"


class BookHTML(HTMLParser):
    def __init__(self):
        super().__init__()
        self.references = []
        self.registry_count = 0

    def handle_starttag(self, tag, attrs):
        props = dict(attrs)
        if tag == "script" and props.get("id") == "registry":
            self.registry_count += 1
        for target in ("href", "src", "action", "srcset"):
            if target in props and not props[target].startswith(("#", "data:")):
                self.references.append((tag, target, props[target]))


class AtlasReleaseTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.html = (DOCS / "Fieldbook.html").read_text(encoding="utf-8")
        cls.registry = json.loads(cls.html.split('id="registry" type="application/json">')[1].split("</script>")[0])
        cls.zh, cls.en = cls.registry["zh"], cls.registry["en"]
        cls.digest = cls.registry["sha256"]

    def test_offline_and_escaped(self):
        reader = BookHTML()
        reader.feed(self.html)
        self.assertEqual(reader.registry_count, 1)
        self.assertEqual(reader.references, [])
        self.assertNotRegex(self.html, r"\b(?:fetch|eval|WebSocket|XMLHttpRequest)\s*\(")
        test = library.fieldbook({"label": "</script><em>&"}, {}, self.digest)
        self.assertNotIn("</script><em>", test)
        self.assertIn(r"\u003c/script\u003e\u003cem\u003e\u0026", test)

    def test_counterfire_on_the_lethal_update_requires_three_relays(self):
        event = {"Tick": 101, "details": dict(CounterFireTick=180, RelayCyclesCleared=1,
                                             ChargedRelayCount=3, AnnihilationTicks=0, dying=True, life=1)}
        self.assertTrue(verify_discharge([event])["dying"])
        for wrong in ([], [event, event]):
            with self.assertRaises(ValueError):
                verify_discharge(wrong)
        for key, value in (("CounterFireTick", 0), ("RelayCyclesCleared", 0),
                           ("ChargedRelayCount", 2), ("AnnihilationTicks", 30)):
            with self.subTest(key=key), self.assertRaises(ValueError):
                verify_discharge([{"Tick": 101, "details":dict(event["details"], **{key:value})}])

    def test_index_and_controls(self):
        self.assertRegex(self.digest, r"^[0-9a-f]{64}$")
        library.verify_fieldbook(DOCS, self.digest)
        for data in (self.zh, self.en):
            self.assertEqual(len({r["key"] for r in data["recipes"]}), 251)
            self.assertEqual([w["key"] for w in data["arms"][:94]], [f"SealWeapon{i:02}" for i in range(94)])
            self.assertTrue(all(arm["controls"].strip() and arm["route"].strip() for arm in data["arms"]))
            self.assertTrue(any(i["key"] == "Wood" and len(i["members"]) > 6
                                for r in data["recipes"] for i in r["needs"]))

    def loadout_samples(self):
        envoys, trials, suits, weapons = {}, [], [], []
        sites = ["黑钟城区", "圣焰大教堂", "机械工厂", "地下虫巢", "折叠王陵"]
        for f in self.zh["factions"]:
            i, label = f["i"], f["label"]
            site, envoy = f["post"].split(" · ", 1)
            prefix = f"envoys_f{i:02}_"
            envoys[prefix + "spawn_pos"] = f"site={sites.index(site)}"
            envoys[prefix + "accept"] = f"npc='{envoy} · {label}'"
            for k in ("objective", "gates", "turnin", "dialogue_loc"):
                envoys[prefix + k] = "ok"
            trials.append(dict(faction=i, factionName=label, homeSite=sites.index(site), rankBefore=2, rankAfter=3,
                               stageSeenMask=7, maxStageReached=3, practiceRun=False, tainted=False, timedOut=False,
                               victory=True, rewardsOk=True, cleanupOk=True, weaponDelta=1, helmDelta=1, bodyDelta=1, legsDelta=1))
            suits.append({"faction":i, "name":label, "pass":True, "suitDetected":i, "itemDefSum":f["armor"],
                          **dict(zip(("helm", "body", "legs"), f["gear"]))})
        for w in self.zh["arms"]:
            i = w["i"]
            row = {"index":i, "name":w["label"], "baseDamage":w["damage"], "mana":w["mana"], "pass":True,
                   "differences":{"dualDistinct":True}, "lmb":{"used":True, "proved":True, "hits":1},
                   "rmb":{"used":True, "proved":True, "hits":0}}
            if i >= 94:
                row.update(gearIndex=i, name=w["key"], displayName=w["label"])
            weapons.append(row)
        return envoys, trials, suits, weapons[:94], weapons[94:]

    def test_cross_run_rewards_cannot_be_swapped_or_duplicated(self):
        envoys, trials, suits, weapons, veterans = self.loadout_samples()
        verified = verify_loadouts(self.zh, envoys, trials[::-1], suits, weapons, veterans)
        self.assertEqual(len(verified["factions"]), 34)
        self.assertEqual(len(verified["weapons"]), 110)
        for section, field, value in ((trials, "weaponDelta", 2), (trials, "stageSeenMask", 5),
                                      (trials, "practiceRun", True), (suits, "helm", suits[1]["helm"]),
                                      (suits, "faction", 1), (veterans, "name", veterans[1]["name"]),
                                      (weapons, "index", 1), (weapons, "mana", -1)):
            with self.subTest(field=field), self.assertRaises(ValueError):
                old = section[0][field]
                try:
                    section[0][field] = value
                    verify_loadouts(self.zh, envoys, trials, suits, weapons, veterans)
                finally:
                    section[0][field] = old

    def test_live_evidence_requires_both_actions_and_matching_envoy(self):
        for kind in ("envoy", "right", "left", "distinct"):
            envoys, trials, suits, weapons, veterans = self.loadout_samples()
            if kind == "envoy":
                envoys["envoys_f01_accept"] = envoys["envoys_f00_accept"]
            elif kind == "right":
                veterans[-1]["rmb"]["proved"] = False
            elif kind == "left":
                weapons[-1]["lmb"]["used"] = False
            else:
                weapons[13]["differences"]["dualDistinct"] = False
            with self.subTest(kind=kind), self.assertRaises(ValueError):
                verify_loadouts(self.zh, envoys, trials, suits, weapons, veterans)

    def test_post_command_ids_match_one_based_atlas_numbers(self):
        for lang in ("zh", "en"):
            manual = (DOCS / f"Collection-{lang}.md").read_text(encoding="utf-8")
            for faction in self.registry[lang]["factions"]:
                i = faction["i"]
                heading = f"| `/tf post {i}` | **{i+1:02} · {faction['label']}**"
                self.assertIn(heading, manual)
        self.assertIn("pad2(f.i + 1)", self.html)
        self.assertIn("cmd: '/tf post ' + fz.i", self.html)

    def test_mixed_build_rejected(self):
        other = ("b" if self.digest[0] == "a" else "a") + self.digest[1:]
        with self.assertRaisesRegex(ValueError, "different build"):
            library.verify_fieldbook(DOCS, other)

    def test_reference_files_cannot_drift(self):
        with TemporaryDirectory() as work:
            folder = Path(work)
            for file in ["Fieldbook.html", "Collection-en.md", "Collection-zh.md",
                         "Crafting-en-US.md", "Crafting-zh-Hans.md"]:
                shutil.copyfile(DOCS / file, folder / file)
            (folder / "Collection-zh.md").write_text("old")
            with self.assertRaisesRegex(ValueError, "Stale guide"):
                library.verify_fieldbook(folder, self.digest)
            (folder / "Fieldbook.html").write_text(self.html + "<script></script>", encoding="utf-8")
            with self.assertRaisesRegex(ValueError, "markup"):
                library.verify_fieldbook(folder, self.digest)

    def test_missing_link_fails_validation(self):
        bad = copy.deepcopy(self.en)
        bad["factions"][0]["seal"] = bad["arms"][1]["label"]
        with self.assertRaisesRegex(ValueError, "signature link"):
            library.validate_pair(self.zh, bad)

    def test_prerequisite_counts_and_order(self):
        bad = copy.deepcopy(self.en)
        bad["recipes"][0]["needs"][0]["stack"] += 1
        with self.assertRaisesRegex(ValueError, "mismatch"):
            library.validate_pair(self.zh, bad)
        bad = copy.deepcopy(self.zh)
        bad["arms"].reverse()
        with self.assertRaisesRegex(ValueError, "order"):
            library.validate_pair(bad, self.en)

    def test_early_forge_does_not_require_itself(self):
        bad = copy.deepcopy(self.en)
        forge = next(r for r in bad['recipes'] if r['key'] == 'ImperialForgeItem')
        forge['stations'] = ['ImperialForge']
        with self.assertRaisesRegex(ValueError, "Blocked crafting chain: .*ImperialForgeItem"):
            library.validate_registry(bad, 'en-US')

    def test_an_alternate_recipe_can_break_a_cycle(self):
        recipes = copy.deepcopy(self.zh['recipes'])
        bars = [r for r in recipes if r['key'] == 'CeramiteBar']
        bars[0]['needs'][0]['key'] = 'CeramiteBar'
        library.validate_crafting(self.zh['arms'], recipes)
        bars[1]['needs'][0]['key'] = 'CeramiteBar'
        with self.assertRaisesRegex(ValueError, "Blocked crafting chain: .*CeramiteBar"):
            library.validate_crafting(self.zh['arms'], recipes)

    def test_world_variants_and_reward_only_weapons(self):
        for key in ('DemoniteBar', 'ShadowScale', 'IronBar'):
            bad = copy.deepcopy(self.en['recipes'])
            part = next(i for r in bad for i in r['needs'] if i['key'] == key)
            part['members'] = part['members'][:1]
            with self.assertRaisesRegex(ValueError, "world alternative"):
                library.validate_crafting(self.en['arms'], bad)
        bad = copy.deepcopy(self.en['recipes'])
        next(r for r in bad if r['key'] == 'SealHelm33')['key'] = 'VigilPrism'
        with self.assertRaisesRegex(ValueError, "chapter weapon"):
            library.validate_crafting(self.en['arms'], bad)

    def test_bundle_has_readers_in_both_languages_and_all_links(self):
        files = release.base.collect_docs(DOCS, DOCS / "ThreeFronts-zh.md", DOCS / "ThreeFronts-en.md")
        self.assertIn("docs/Fieldbook.html", files)
        for name in ("Collection", "Battles", "Ascension"):
            for lang in ("zh", "en"):
                self.assertIn(f"docs/{name}-{lang}.md", files)
        for name, raw in files.items():
            if not name.endswith(".md"):
                continue
            for url in re.findall(r"\]\(([^)#\s]+)", raw.decode()):
                if url.startswith(("http://", "https://")):
                    continue
                with self.subTest(file=name, link=url):
                    self.assertIn(str(Path(name).parent / url), files)

    def test_frame_metadata_matches_the_game_run(self):
        with TemporaryDirectory() as tmp:
            root = Path(tmp)
            for case in ("Divine", "all", "wrath"):
                with self.subTest(case=case):
                    job = root / case
                    folder = job if case == "Divine" else job / "single"
                    mods = folder / "save/Mods"
                    mods.mkdir(parents=True)
                    mod = mods / "Warhammer40kMod.tmod"
                    mod.write_bytes(b"tested package")
                    digest = matrix.sha(mod)
                    frame = "stills/example.png"
                    if case == "Divine":
                        event = dict(Tick=181, name="still", details=dict(name="example", w=1280, h=720))
                    else:
                        event = dict(tick=181, mode="single", kind="still",
                                     payload=dict(name="example", width=1280, height=720, path=frame))
                        (folder / "result.json").write_text(json.dumps(dict(stills=[frame])))
                    log = folder / "events.jsonl"
                    log.write_text(json.dumps(event) + "\n")
                    self.assertEqual(gallery.capture(job, case, "example", digest),
                                     (folder / frame, 181, 1280, 720))
                    with self.assertRaisesRegex(ValueError, "Wrong mod"):
                        gallery.capture(job, case, "example", "0"*64)
                    log.write_text(log.read_text() * 2)
                    with self.assertRaisesRegex(ValueError, "ambiguous"):
                        gallery.capture(job, case, "example", digest)

    def test_peer_local_checks_do_not_replace_cross_peer_evidence(self):
        counts = {"Host": 8, "P1": 6, "P2": 8, "cross": 21}
        cases = {role: [str(i) for i in range(n)] for role, n in counts.items()}
        verify_duo_coverage("atlasduo", cases)
        cases["Host"].append("bonus")
        cases["cross"].pop()
        with self.assertRaisesRegex(ValueError, "cross checks"):
            verify_duo_coverage("atlasduo", cases)
        cases["cross"].append("0")
        with self.assertRaisesRegex(ValueError, "duplicate"):
            verify_duo_coverage("atlasduo", cases)
        cases["cross"][-1] = "20"
        cases["P2"].pop()
        with self.assertRaisesRegex(ValueError, "P2 checks"):
            verify_duo_coverage("atlasduo", cases)

    def test_case_names_and_dependencies(self):
        all_cases = (*matrix.DEFAULT, *matrix.COMPAT, *matrix.EXTRA)
        self.assertEqual(len(all_cases), len(set(all_cases)))
        self.assertEqual(set(matrix.DEFAULT), set(matrix.COMMON) | (set(matrix.VARIANTS) - set(matrix.EXTRA)) | set(matrix.FRONT))
        self.assertEqual(set(matrix.EXTRA), {"Survival", "SurvivalWide"})
        self.assertEqual(matrix.VARIANTS["SurvivalWide"], ("Survival", 1, "--width 1920 --height 1080"))
        for first, after in [("World", "Reload"), ("Upgrade", "Revisit")]:
            self.assertLess(matrix.DEFAULT.index(first), matrix.DEFAULT.index(after))
        self.assertTrue({"Clash", "Collision", "Loadout", "FrameDefault", "FrameReduced"}.issubset(all_cases))

    def test_only_private_fixtures(self):
        with self.assertRaises(ValueError):
            matrix.private(DOCS, "atlasfield-")
        with TemporaryDirectory(dir=matrix.OBJ, prefix="atlasfield-") as tmp:
            folder = Path(tmp)
            save = folder / "save"
            (save / "Worlds").mkdir(parents=True)
            meta = dict(size=1, version=self.digest, code=0, log={"error_count": 0})
            (folder / "result.json").write_text(json.dumps(meta))
            for ext in ("wld", "twld"):
                (save / "Worlds" / ("WrathField." + ext)).write_text("stub")
            self.assertEqual(matrix.validate_field(save, self.digest, 1), save)
            for invalid in [(self.digest, 2), ("wrong", 1)]:
                with self.assertRaises(ValueError):
                    matrix.validate_field(save, *invalid)
            target = save / "Worlds/WrathField.twld"
            target.unlink()
            target.symlink_to(save / "Worlds/WrathField.wld")
            with self.assertRaisesRegex(ValueError, "Unsafe"):
                matrix.validate_field(save, self.digest, 1)


if __name__ == "__main__":
    unittest.main()
