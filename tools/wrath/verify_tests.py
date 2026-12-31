#!/usr/bin/env python3
"""Verify that every supplied live run passed against the distributed Terra Falls binary.

Read-only. Pass the printed obj directories, not player saves. Stdout is a portable
JSON report without user directories, local ports, character saves or test tickets.
"""
from __future__ import annotations
import argparse
import hashlib
import json
import math
from pathlib import Path
from statistics import median
from zipfile import ZipFile

ROOT = Path(__file__).resolve().parents[2]
NAME = "Warhammer40kMod.tmod"


def require(ok: bool, why: str) -> None:
    if not ok:
        raise SystemExit(why)


def local_path(job: Path, filename: str) -> Path:
    p = (job / filename).resolve()
    require((ROOT / "obj") in p.parents and p.is_file(), f"Expected isolated {filename} in {job}")
    return p


def load(job: Path, filename: str = "summary.json"):
    return json.loads(local_path(job, filename).read_text(encoding="utf-8"))


def events(job: Path, kind: str) -> list:
    with local_path(job, "events.jsonl").open(encoding="utf-8") as stream:
        return [row["payload"] for row in map(json.loads, stream) if row["kind"] == kind]


def sha(data: bytes) -> str:
    return hashlib.sha256(data).hexdigest()


def mechanics(node):
    """Compare IDs, quantities, stations, ingredient groups and drop rules across locales."""
    if isinstance(node, list):
        return [mechanics(value) for value in node]
    if isinstance(node, dict):
        return {k: mechanics(value) for k, value in node.items() if k not in ("name", "texture")}
    return node


def check_campaign(job: Path, digest: str, lang: str, old_sha: str) -> None:
    previous = ROOT / "production/evidence/v1.0.0"
    original = json.loads((previous / f"catalog-{lang}.json").read_text(encoding="utf-8"))
    provenance = json.loads((previous / f"package-{lang}.json").read_text(encoding="utf-8"))
    require(provenance["build"] == old_sha and original["version"] == "1.0.0"
            and original["language"] == lang, "Invalid reference catalog")
    require(load(job, "run.json")["build"] == digest and load(job, "result.json")["passed"],
            f"Stale or failed rehearsal in {lang}")
    current = load(job, "catalog.json")
    require(current["language"] == lang and current["version"] == "1.1.0",
            f"Unexpected language or version in {lang} rehearsal")
    for section, count in (("recipes", 49), ("actors", 26), ("items", 60)):
        require(len(current[section]) == count and mechanics(current[section]) == mechanics(original[section]),
                f"{lang} {section} changed since 1.0.0")
    rounds = events(job, "check")
    require(len(rounds) == 6 and rounds[0]["shards"] == 0 and rounds[0]["heat"] == 34
            and all(r["charged"] == 1 and r["heat"] == 34 and r["distinct"] == r["shards"] == 2
                    and r["parentHits"] == 0 for r in rounds[1:4])
            and rounds[4]["children"] == 2 and rounds[5]["basics"] == 1 and rounds[5]["heat"] == 14,
            f"Missing or inconsistent six-round drill in {lang}")


def inspect_tests(args: argparse.Namespace) -> dict:
    dist = args.dist
    package = (dist / NAME).read_bytes()
    digest = sha(package)
    hashes = {line.split()[1]: line.split()[0] for line in
              (dist / "SHA256SUMS").read_text(encoding="utf-8").splitlines() if line.strip()}
    play, = dist.glob("TerraFalls-*-Play.zip")
    source, = dist.glob("TerraFalls-*-Source.zip")
    for path in (play, source, dist / NAME):
        require(sha(path.read_bytes()) == hashes.get(path.name), f"SHA-256 mismatch in {path.name}")
    with ZipFile(play) as archive:
        copies = [path for path in archive.namelist() if path.lower().endswith(".tmod")]
        require(len(copies) == 1 and archive.read(copies[0]) == package, "Player ZIP has a different binary")

    report = {"sha256": digest, "checks": {}}

    def record(label: str, verdict: dict) -> None:
        checks = verdict.get("checks", [])
        failed = [c["id"] for c in checks if c.get("status") != "pass"]
        require(verdict.get("passed") and checks and not failed, f"{label} failed or incomplete: {failed}")
        report["checks"][label] = [c["id"] for c in checks]

    def verify(job: Path, lab: str) -> dict:
        doc = load(job)
        actual = doc.get("target_sha256") or doc.get("artifacts", {}).get("mod_tmod_sha256")
        require(actual == digest, f"{lab} used a different build")
        require(doc.get("passed"), f"{lab} did not pass")
        return doc

    combat = verify(args.combat, "combat")["suites"]
    cold = combat["cold"]
    require(cold["passed"] and cold["entered_world"] and cold["mod_loaded"] and cold["no_probe_loaded"]
            and cold["alive_before_stop"] and cold["stable_seconds"] >= 10, "Standalone startup failed")
    report["standalone_seconds"] = cold["stable_seconds"]
    day = combat["single"]
    night = verify(args.night, "night")["suites"]["single"]
    require(day["language"] == "zh-Hans" and not day["night"] and not day["reduce_flashes"], "Expected normal Chinese run")
    require(night["language"] == "en-US" and night["night"] and night["reduce_flashes"], "Expected English reduced-flash night run")
    for label, mode, job in (("day", day, args.combat), ("night", night, args.night)):
        catalog = load(job, "single/catalog.json")
        require(catalog["version"] == "1.1.0" and catalog["language"] == mode["language"],
                f"Wrong version or language in {label} catalog")
        require(catalog["counts"] == {"items": 60, "npcs": 26, "buffs": 5, "mounts": 2,
                                      "projectiles": 30, "recipes": 49, "keybinds": 4},
                f"Unexpected registrations in {label}")
        report["registrations"] = catalog["counts"]
        record(label, mode["verdict"])
        require({"visual_options", "legions_keybind_and_ui", "legions_rank_preview_isolated",
                 "legions_test_cast_isolated", "backpack_dash", "backpack_dive", "support_orbital_multistage"}
                <= set(report["checks"][label]), f"Incomplete {label} coverage")
    require(set(report["checks"]["day"]) == set(report["checks"]["night"]), "Inconsistent day/night coverage")
    duo = combat["duo"]
    require({duo["p1_lang"], duo["p2_lang"]} == {"zh-Hans", "en-US"}, "Expected bilingual co-op")
    for side in ("Host", "P1", "P2"):
        record("duo/" + side, duo["verdicts"][side])
        for suffix in ("armor_dash_pkt80", "legions_net_pkt83", "walkers_sync", "support_sync"):
            require(any(i.endswith(suffix) for i in report["checks"]["duo/" + side]),
                    f"Missing multiplayer coverage for {side}: {suffix}")

    doctrine = verify(args.doctrines, "doctrines")
    require(not doctrine["findings"] and not doctrine["total_key_not_found_exceptions"], "Open doctrine findings")
    for side in ("main_zh", "switch_beta", "reload_alpha", "codex_en", "night_zh"):
        record("doctrines/" + side, doctrine["sessions"][side]["verdict"])
    require({"sweep_all_24_legions", "pre_trial_real_cast", "trial_other_starter_autosave",
             "trial_real_cooldown_advances", "blink_no_lava_entry_all3"}
            <= set(report["checks"]["doctrines/main_zh"]), "Missing combat or trial checks")
    require("reload_cooldown_persisted" in report["checks"]["doctrines/reload_alpha"],
            "Missing after-restart cooldown check")
    report["art_draw_intervals_ms"] = {}
    report["safe_blinks"] = 0
    report["armor_volleys"] = {}
    report["casts"] = {}
    for phase, option in (("main_zh", "art_day_standard"), ("night_zh", "art_night_reduced")):
        require({option, "sweep_all_24_legions", "sweep24_trial_zero_xp_pollution", "terminator_armor_damage_boost"}
                <= set(report["checks"]["doctrines/" + phase]), f"Missing visual mode or trial checks for {phase}")
        armor, = [c for c in doctrine["sessions"][phase]["verdict"]["checks"]
                  if c["id"] == "terminator_armor_damage_boost"]
        require("projectiles [" in armor["detail"], "Armor test needs the three raw projectile values")
        report["armor_volleys"][phase] = armor["detail"]
        sweep = load(args.doctrines, phase + "/sweep24.json")
        require(len(sweep) == len({r["key"] for r in sweep}) == 24
                and {r["id"] for r in sweep} == set(range(24)), "Incomplete or duplicate legion data")
        for row in sweep:
            require(row["passed"] and row["castOk"] and row["enemyHits"] > 0 and row["totalDamage"] > 0
                    and row["actualCooldownOnCast"] == row["expectedCooldown"]
                    and row["cooldownTickedDown"] and row["recastBlocked"], f"Failed cast for {row['key']}")
        arts = [r["key"] for r in sweep]
        require(report.setdefault("verified_arts", arts) == arts, "Inconsistent day and night roster")
        report["casts"][phase] = {row["key"]: {
            "hits": row["enemyHits"], "damage": row["totalDamage"], "cooldown_ticks": row["actualCooldownOnCast"],
            "recast_blocked": row["recastBlocked"],
        } for row in sweep}
        frames = events(args.doctrines / phase, "art_frames")
        require([row["key"] for row in frames] == report["verified_arts"], "Missing Legion timing windows")
        intervals = sorted(ms for row in frames for ms in row["intervalsMs"])
        require(all(row["intervalsMs"] for row in frames) and all(math.isfinite(ms) and ms > 0 for ms in intervals),
                "Invalid draw interval")
        report["art_draw_intervals_ms"][phase] = {
            "samples": len(intervals), "median": round(median(intervals), 3),
            "p95": round(intervals[math.ceil(len(intervals) * .95) - 1], 3),
            "over_33_ms": sum(ms > 33.33 for ms in intervals),
        }
        blinks = events(args.doctrines / phase, "blink_probe")
        expected = {(legion, scenario) for legion in ("RavenGuard", "NightLords", "Carcharodons")
                    for scenario in ("flat_y5", "flat_y18", "wall", "lava", "lava_left")}
        require(len(blinks) == 15 and {(e["legion"], e["scenario"]) for e in blinks} == expected
                and all(e["ok"] for e in blinks),
                "Incomplete blink sweep or unsafe movement")
        report["safe_blinks"] += len(blinks)

    keys = verify(args.keys, "keys")
    for mode in ("clean_tristate", "mixed_json"):
        case = keys["cases"][mode]
        require(case["passed"] and not case["log_audit"]["error_count"], f"Key checks failed in {mode}")
        record("keys/" + mode, case["verdict"])

    mastery = verify(args.mastery, "mastery")
    require(not mastery["total_log_errors"], "Multiplayer log errors")
    for side, result in mastery["verdicts"].items():
        record("mastery/" + side, result)
    require({"host_a", "p1_phase1_2", "p2_phase1", "p1_phase3", "host_b", "p1_phase4", "p2_phase4"}
            <= set(mastery["verdicts"]), "Missing multiplayer save/rejoin phases")
    require(len(mastery["python_checks"]) >= 3 and all(c["status"] == "pass" for c in mastery["python_checks"]),
            "Character file verification failed")
    report["checks"]["mastery/character_files"] = [c["id"] for c in mastery["python_checks"]]

    legacy = verify(args.legacy, "legacy")
    original = legacy["legacy_sources"]
    require(original["untouched"] and original["before"] == original["after"] and len(original["before"]) == 4,
            "Original character or world files changed")
    phases = {
        "legacy_fort": {"legacy_campaign_9_of_9", "legacy_natural_unlock_24_of_24", "natural_mastery_growth_earned"},
        "reload_fort": {"reload_campaign_9_of_9_preserved", "reload_mastery_growth_preserved"},
        "fresh_world": {"fresh_world_character_state_carried", "mastery_rank2_reached_naturally",
                        "mastery_rank3_reached_naturally", "mastery_rank3_cooldown_talons_and_hit"},
        "reload_fresh_rank3": {"reload_rank3_mastery_persisted", "reload_rank3_cooldown_and_maxcd_persisted"},
    }
    for name, expected in phases.items():
        record("legacy/" + name, legacy["sessions"][name]["verdict"])
        require(expected <= set(report["checks"]["legacy/" + name]), "Incomplete old-save check: " + name)

    old_sha = sha((ROOT / "dist/v1.0.0" / NAME).read_bytes())
    check_campaign(args.chinese, digest, "zh-Hans", old_sha)
    check_campaign(args.stress, digest, "en-US", old_sha)
    report["campaign"] = {"reference_sha256": old_sha, "languages": ["zh-Hans", "en-US"],
                          "unchanged_recipes": 49, "unchanged_npc_loot_tables": 26, "unchanged_item_ids": 60,
                          "drill_rounds_per_language": 6}
    run = load(args.stress, "run.json")
    result = load(args.stress, "result.json")
    require(run["build"] == digest and run["stress"] and result["passed"], "Stress test failed or stale")
    report["stress"] = {"ticks": result["ticks"], "result": result["reason"]}
    bench, = events(args.stress, "benchmark")
    require(bench["shells"] >= 5 and bench["rockets"] >= 6, "Knight weapons did not fire")
    report["stress"].update(shells=bench["shells"], rockets=bench["rockets"],
                            peak_npcs=bench["battle"]["peakNpcs"], peak_projectiles=bench["battle"]["peakShots"])
    for scenario, minimum in (("calm", 300), ("battle", 1800)):
        require(bench[scenario]["updateMs"]["count"] >= minimum, f"Incomplete stress sample: {scenario}")
        report["stress"][scenario] = {
            field: {key: bench[scenario][field][key] for key in ("count", "median", "p95")}
            for field in ("updateMs", "drawIntervalMs")
        }
    report["assertions"] = sum(len(checks) for checks in report["checks"].values())
    for suite, minimum in (("day", 34), ("night", 34), ("duo", 19), ("doctrines", 109),
                           ("mastery", 29), ("keys", 24), ("legacy", 25)):
        actual = sum(len(ids) for label, ids in report["checks"].items() if label.split("/")[0] == suite)
        require(actual >= minimum, f"Incomplete checks for {suite} ({actual}/{minimum})")
    report["passed"] = True
    return report


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--dist", type=Path, default=ROOT / "dist" / "v1.1.0")
    for key in ("combat", "night", "doctrines", "keys", "mastery", "legacy", "chinese", "stress"):
        parser.add_argument("--" + key, type=Path, required=True)
    print(json.dumps(inspect_tests(parser.parse_args()), ensure_ascii=False, indent=2))
