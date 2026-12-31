"""Audit release matrices and export path-free, build-specific test evidence."""
from __future__ import annotations

import argparse
from collections import Counter
import json
from pathlib import Path
import re
import sys

from matrix import ROOT, OBJ, FRONT, VARIANTS, DEFAULT, COMPAT, EXTRA, sha, read, private
from frontcheck import run as frontutil
sys.path.insert(0, str(ROOT / "tools/threefronts"))
import evidence as chapters

VERSION = "2.0.0"
MOD = "Warhammer40kMod.tmod"
REPORT = ROOT / "production/evidence" / ("v" + VERSION)
DOMAINS = ("brass", "orchard", "refraction", "velvet")


def require(condition, message):
    if not condition:
        raise ValueError(message)


def events(job):
    for line in (job / "events.jsonl").read_text(encoding="utf-8").splitlines():
        yield json.loads(line)


def verify_atlas(name, job, digest, probe, *, expected_version=VERSION):
    params = read(job / "parameters.json")
    result, audit = read(job / "result.json"), read(job / "audit.json")
    mode, size, flags = VARIANTS.get(name, (name, 1, ""))
    lang = "en-US" if "en-US" in flags else "zh-Hans"
    require(params[MOD] == digest == sha(job / "save/Mods" / MOD), f"{name} binary mismatch")
    require(params["AtlasCheck.tmod"] == probe == sha(job / "save/Mods/AtlasCheck.tmod"), f"{name} probe mismatch")
    require(params["mode"] == result["Mode"] == mode and params["lang"] == lang, f"{name} mode or language")
    require(int(params["offset"]) == 0 and int(params["limit"]) >= 94, f"{name} is a partial run")
    require(params["reduced"] == str("--reduced" in flags)
            and params["no_stills"] == str("--no-stills" in flags), f"{name} configuration")
    require(result["pass"] is True and not result["failed"] and audit["exists"] and audit["error_count"] == 0,
            f"{name} failed or logged errors")
    checks = result["checks"]
    require(checks and all(c["pass"] is True for c in checks), f"{name} missing or failed assertions")
    ids = [c["name"] for c in checks]
    require(all(re.fullmatch(r"[a-zA-Z0-9_.:-]+", s) for s in ids), f"{name} check identifiers")
    details = {c["name"]: c["detail"] for c in checks}
    live = list(events(job))
    require(not any(e["name"] == "fail" for e in live), f"{name} failure event")
    load = next(e["details"] for e in live if e["name"] == "load")
    require(load["version"] == expected_version and load["lang"] == lang, f"{name} client identity")
    world = next(e["details"] for e in live if e["name"] == "world")
    if size in (1, 2, 3):
        dims = {1: (4200,1200), 2: (6400,1800), 3: (8400,2400)}
        require((world["maxTilesX"], world["maxTilesY"]) == dims[size], f"{name} unexpected field size")
    stills = [e["details"] for e in live if e["name"] == "still"]
    sizes = sorted({(s["w"],s["h"]) for s in stills})
    frames = read(job / "frame-times.json")
    require(frames["run"]["mode"] == mode and frames["run"]["ticks"] == result["Tick"]
            and frames["run"]["nonMonotonicSamples"] == 0, f"{name} frame clock")
    recorded = {"passed": True, "mode":mode, "language":lang, "check_count":len(ids), "checks":ids,
                "ticks":result["Tick"], "elapsed_seconds":round(result["wall"],2),
                "log_errors":audit["error_count"], "log_warnings":audit["warning_count"],
                "visuals_reduced":"--reduced" in flags, "stills":len(stills), "capture_sizes":sizes,
                "world_tiles":[world["maxTilesX"],world["maxTilesY"]], "probe_sha256":probe}
    if mode in ("World", "Retrofit"):
        require(all(f"post-{i}" in ids for i in range(34)) and all(f"site-{i}" in ids for i in range(5))
                and "return-trip" in ids, f"{name} did not visit every destination")
        if mode == "Retrofit":
            require("old-pristine" in ids and "duplicate-noop" in ids, "Missing retrofit assertions")
    if mode == "UI":
        require("map-open" in ids and "map-revealed" in ids and len(stills)>=18, "Unverified map")
    if mode in ("World","UI"):
        data=read(job / "library.json")
        require((len(data["arms"]),len(data["factions"]),len(data["recipes"])) == (110,34,259),
                "Incomplete live registry")
        recorded["registry_sha256"] = sha(job / "library.json")
    if mode in ("Upgrade", "Revisit"):
        recorded["preserved"] = next(e["details"] for e in live if e["name"]=="upgrade_signature")
    if mode=="HudAim":
        presses = [e["details"] for e in live if e["name"]=="meter_press"]
        factory = [e["details"] for e in live if e["name"]=="factory_press"]
        require(len(presses)==6 and len(factory)==4 and sum(s.startswith("aim-position-") for s in ids)==10
                and all(p["x"]>0 and p["y"]>0 for p in presses + factory),
                "Missing UI input coordinates")
        require([p["claimed"] for p in presses]==[True, True, False, False, False, True]
                and [p["busy"] for p in presses]==[False,False,False,True,True,False]
                and all(k in ids for k in ("atlas-retained","explicit-codex-allowed","battle-no-modal",
                                            "battle-training-passthrough","peace-codex-restored")),
                "Unconfirmed HUD hit tests")
        require([p["busy"] for p in factory]==[True,False,True,False]
                and [p["claimed"] for p in factory]==[False,True,False,True]
                and len({(p["x"],p["y"]) for p in factory}) == 1
                and all(f"{op}-{step}" in ids for op in ("invest", "refit")
                        for step in ("fixture","expedition","passthrough","preserved","withdrawn",
                                     "restored","intentional-cost")),
                "Unconfirmed drydock or assembly input and costs")
        recorded["meter_presses"]=presses
        recorded["factory_presses"]=factory
    if mode == "Clash":
        require({"clash-ready", "idle-sword-can-be-hit", "firing-cannot-auto-parry",
                 "swing-reflects", "explicit-focus", "focused-gun-reflects", "single-disk-impact",
                 "clash-withdrawal"}.issubset(ids), "Incomplete Brass counter coverage")
        recorded["counter_impact"] = details["single-disk-impact"]
    if mode == "Collision":
        require(all("convoy_col_"+suffix in ids for suffix in
                    ("custom_true","custom_false","vanilla_fallthrough","can_damage_false",
                     "owner_gating","cooldown_local","cooldown_static_global","stage3_cleanup",
                     "assisted_start_blocked","assisted_mid_op_abort","assisted_finish_latch")),
                "Incomplete convoy hit and reward checks")
    if mode == "Arms":
        require("passed=34/34" in details["arms_wearable_sets"]
                and "passed=94/94" in details["arms_weapons_dual"]
                and "summonOrders=15/15" in details["arms_weapons_dual"], "Incomplete armor/weapon check")
    if mode == "Veterans":
        require("passed=16/16" in details["veterans_dual_modes_all"], "Missing campaign loadouts")
    if mode == "Trials":
        require(all(f"trial_f{i:02}_rewards" in ids for i in range(34)), "Incomplete trial coverage")
    if mode == "Convoy":
        require("Rescued=3" in details["watch_rescue_victory"] and "convoy_reset_replay" in ids,
                "Missing full rescue or convoy replay")
    if mode == "Events":
        require(len([k for k in ids if k.endswith("_won")]) == 7, "Missing portent or mechanical front")
    if mode == "Champions":
        require(len([k for k in ids if k.endswith("_reward")]) == 5, "Missing champion or Broodheart drop")
    if mode in ("Loadout", "Survival"):
        fights = [e["details"] for e in live if e["name"].endswith("_summary") and "combatSec" in e["details"]]
        require([v["bossKey"] for v in fights] == list(DOMAINS), "Missing live fights")
        recorded["panel_interruptions"] = sum(e["name"] == "loadout_close_panel" for e in live)
        recorded["input_retries"] = sum(e["name"] == "loadout_release_retry" for e in live)
        discharges = [e for e in live if e["name"] == "loadout_refraction_discharge"]
        if discharges:
            recorded["relay_discharge"] = verify_discharge(discharges)
            recorded["item_waits"] = [dict(tick=e["Tick"], **e["details"])
                                      for e in live if e["name"] == "loadout_item_wait"]
            recorded["retry_ticks"] = [e["Tick"] for e in live if e["name"] == "loadout_release_retry"]
        if name == "SurvivalWide":
            require(int(params["width"]) == 1920 and int(params["height"]) == 1080
                    and sizes and all(w > 1280 and h > 720 for w,h in sizes),
                    "No wide backbuffer in the input comparison")
        for key in DOMAINS:
            require("loadout_" + key + "_real_combat" in ids, "No weapon damage check for " + key)
        for v in fights:
            require(v["wonNow"] and v["hasRelic"] and not v["timedOut"] and v["committedShots"]["total"]>0,
                    f"Invalid loadout observation for {v['bossKey']}")
            require(not any(p["phase"] in ("T2","T3","T4") and p["hpStart"]!=p["hpEnd"]
                            for p in v["phases"]), f"{v['bossKey']} lost HP during a transition")
        recorded["ranged_runs"] = fights
        if mode == "Survival":
            batches = [e["details"] for e in live if e["name"] == "survival_complete"]
            require(len(batches)==1 and batches[0]["allSurvived"] and batches[0]["fightsRecorded"]==4
                    and not batches[0]["abortedOnDeath"] and "survival_all_survived" in ids,
                    "Incomplete normal damage run")
            summaries = [e["details"] for e in live if e["name"].startswith("survival_")
                         and e["name"].endswith("_summary") and "minHp" in e["details"]]
            require([s["bossKey"] for s in summaries] == list(DOMAINS), "Missing health history")
            require(not any(e["name"]=="survival_death" for e in live), "Death reported during run")
            for s in summaries:
                require(s["survived"] and s["wonNow"] and s["hasRelic"] and not s["timedOut"]
                        and 0 < s["minHp"] <= s["maxHpObserved"] and s["endHp"]>0 and s["death"] is None,
                        "Invalid survival observation")
            require(sum(s["totalIncomingDamage"] for s in summaries) == batches[0]["totalIncomingDamage"]
                    and batches[0]["totalHurtCount"]==sum(s["hurtCount"] for s in summaries)
                    and batches[0]["totalIncomingDamage"]>0, "No measured damage or inconsistent totals")
            recorded["survival"] = summaries
    if mode == "Divine":
        require(all(k+"_all_phases" in ids and k+"_won" in ids for k in DOMAINS), "Incomplete domain sequence")
        if name.startswith("Frame"):
            require(not stills and not frames["run"]["stillsEnabled"]
                    and frames["fights"]["recorded"]>=4, "Invalid interval capture")
            recorded["timing"]={k:frames["draw"][k] for k in ("rawAll","steadyState")}
            recorded["fights"]=[{k:f[k] for k in ("key","durationTicks","drawSteady")}
                                for f in frames["fights"]["episodes"]]
    return recorded


def verify_duo_coverage(name, cases):
    # The 43 Atlas checks include 22 peer-local checks. A packed result on
    # one client cannot stand in for a missing assertion on a different peer.
    minimum = {"atlasduo": (8, 6, 8, 21), "domainduo": (6, 6, 6, 54), "reliefduo": (5, 4, 8, 26)}
    for peer, count in zip(("Host", "P1", "P2", "cross"), minimum[name]):
        ids = cases[peer]
        require(len(ids) == len(set(ids)) and len(ids) >= count, f"{name}: missing or duplicate {peer} checks")


def verify_duo(name, job, digest):
    data = read(job / "summary.json")
    require(chapters.identify(data) == digest and data["passed"] and data["suite_requested"] == name,
            f"{name} was not verified against this file")
    group = data["suites"][name]
    require(group["passed"] and not group["timed_out"] and not group["host_crashed_early"], f"{name} incomplete")
    require((group["p1_lang"],group["p2_lang"]) == ("zh-Hans","en-US"), "Unexpected client locales")
    require(data["fixture"].get("source_untouched",True) and data["build_probe_log"]["error_count"]==0,
            "Fixture was modified or the build failed")
    cases, results = {}, []
    for peer in ("Host","P1","P2"):
        require(group["log_audits"][peer]["error_count"]==0, f"{peer} log errors")
        folder = job / name / peer
        mods = folder / "save/Mods"
        require(sha(mods / MOD) == digest and sha(mods / "FrontCheck.tmod") == data["probe_sha256"],
                f"{name}.{peer}: unexpected client or server build")
        result = read(folder / "result.json")
        require(result == group["verdicts"][peer], f"{name}.{peer}: stale verdict")
        results.append(result)
        cases[peer]=chapters.check_ids(result,name+"."+peer)
    compare = {"atlasduo":frontutil.evaluate_atlasduo_cross_peer,
               "domainduo":frontutil.evaluate_domain_cross_peer,
               "reliefduo":frontutil.evaluate_relief_cross_peer}[name]
    cross = compare(*results, group["p1_lang"], group["p2_lang"])
    require(cross == group["cross_peer"], f"{name}: cross-peer comparison differs from raw results")
    cases["cross"]=chapters.check_ids(cross,name+".cross")
    verify_duo_coverage(name, cases)
    return {"passed":True,"check_count":sum(map(len,cases.values())),"checks":cases,"probe_sha256":data["probe_sha256"]}


def verify_catalog(folder, lang, digest):
    """Cross-check the in-game chapter catalog, independently of the probe's verdict."""
    require(sha(folder / "save/Mods" / MOD) == digest, "Chapter catalog from another build")
    catalog = read(folder / "catalog.json")
    require(catalog["version"] == VERSION and catalog["language"] == lang, "Wrong chapter catalog")
    names = {}
    for key in ("items", "npcs", "buffs", "projectiles", "keybinds"):
        rows = catalog[key]
        field = "name" if key == "keybinds" else "Name"
        identifiers = {row[field] for row in rows}
        require(len(identifiers) == len(rows) == catalog["counts"][key] and all(identifiers),
                f"Missing or duplicated {key}")
        require(all(row["display"].strip() and not row["display"].startswith("Mods.") for row in rows),
                f"Missing {lang} display name in {key}")
        names[key] = sorted(identifiers)
    names["mounts"] = sorted(catalog["mounts"])
    require(len(set(names["mounts"])) == len(names["mounts"]) == catalog["counts"]["mounts"],
            "Incomplete mount list")
    return names, catalog["counts"]


def verify_discharge(records):
    require(len(records) == 1, "Expected one observed first counterfire")
    first = records[0]
    record = first["details"]
    require(0 < record["CounterFireTick"] <= 180 and record["RelayCyclesCleared"] == 1
            and record["ChargedRelayCount"] == 3 and record["AnnihilationTicks"] == 0,
            "Missing complete relay discharge")
    return dict(tick=first["Tick"], **record)


def verify_loadouts(library, envoys, trials, suits, arms, veterans):
    """Match five independent live runs. No weapon or faction can replace a missing row."""
    def by_index(rows, field, first, count, category):
        mapped = {row[field]: row for row in rows}
        require(len(rows) == count and set(mapped) == set(range(first, first + count)),
                f"Missing or repeated {category} identifiers")
        return mapped

    catalog = by_index(library["arms"], "i", 0, 110, "weapon catalog")
    factions = by_index(library["factions"], "i", 0, 34, "faction catalog")
    equipment = by_index(suits, "faction", 0, 34, "equipped sets")
    battles = by_index(trials, "faction", 0, 34, "trial results")
    actions = by_index(arms, "index", 0, 94, "expansion weapons")
    actions.update(by_index(veterans, "gearIndex", 94, 16, "campaign weapons"))
    sites = ("黑钟城区", "圣焰大教堂", "机械工厂", "地下虫巢", "折叠王陵")
    cleared = []
    for i in range(34):
        f, suit, battle = factions[i], equipment[i], battles[i]
        name = f["label"]
        prefix = f"envoys_f{i:02}_"
        site, sep, envoy = f["post"].partition(" · ")
        require(sep and envoy and site in sites and sites.index(site) == battle["homeSite"] and
                envoys.get(prefix + "spawn_pos", "").endswith(f"site={battle['homeSite']}") and
                f"npc='{envoy} · {name}'" in envoys.get(prefix + "accept", "") and
                all(prefix + check in envoys for check in ("objective", "gates", "turnin", "dialogue_loc")),
                f"Envoy, mission or site mismatch for faction {i}")
        require(battle["factionName"] == name and battle["rankBefore"] == 2 and battle["rankAfter"] == 3
                and battle["stageSeenMask"] == 7 and battle["maxStageReached"] == 3
                and not (battle["practiceRun"] or battle["tainted"] or battle["timedOut"])
                and all(battle[k] is True for k in ("victory", "rewardsOk", "cleanupOk"))
                and all(battle[k] == 1 for k in ("weaponDelta", "helmDelta", "bodyDelta", "legsDelta")),
                f"Trial result or first-clear drops mismatch for faction {i}")
        require(suit["name"] == name and suit["suitDetected"] == i and suit["pass"] is True
                and f["gear"] == [suit[k] for k in ("helm", "body", "legs")]
                and f["armor"] == suit["itemDefSum"] and f["seal"] == catalog[i]["label"]
                and catalog[i]["key"] == f"SealWeapon{i:02}", f"Equipment mismatch for faction {i}")
        cleared.append({"faction":i, "name":name, "envoy":envoy, "site":site, "stages":3,
                        "gear":f["gear"], "signature":catalog[i]["key"]})
    modes = []
    for i in range(110):
        w, action = catalog[i], actions[i]
        require((i < 94 or w["key"] == action["name"]) and action.get("displayName", action["name"]) == w["label"]
                and w["damage"] == action["baseDamage"] and w["mana"] == action["mana"],
                f"Equipped weapon does not match catalog at {i}")
        require(action["pass"] is True and action["differences"]["dualDistinct"] is True and
                all(action[b][k] is True for b in ("lmb", "rmb") for k in ("used", "proved")),
                f"Missing dual-action evidence for {w['key']}")
        modes.append({"key":w["key"], "name":w["label"], "distinct":True,
                      "hits":[action[b]["hits"] for b in ("lmb", "rmb")]})
    return {"factions":cleared, "weapons":modes,
            "scope":"Independent fixtures. Trial prerequisites and damage assisted. Hits are observed left/right counts, not a damage requirement for support actions."}


def verify(name, job, digest, probe):
    if name in FRONT[:3]:
        return verify_duo(name, job, digest)
    if name in FRONT or name in COMPAT:
        return chapters.verify_suite("front" if name=="all" else name,job,digest)
    return verify_atlas(name,job,digest,probe)


def export(mod, manifests, out, draft=False):
    digest=sha(mod)
    info=chapters.release.inspect_tmod(mod,expected_name="Warhammer40kMod",expected_version=VERSION,shareable=True)
    runs, fields, cases = {}, {}, {}
    failures = Counter()
    for location in manifests:
        folder=private(location,"atlas-matrix-")
        matrix=read(folder / "jobs.json")
        require(matrix["sha256"]==digest,"Different tested release candidate")
        if not draft:
            require(matrix.get("fixtures_unchanged") is True,"Test fixtures not confirmed intact")
        for size,field in matrix["fields"].items():
            if int(size)<0:continue
            data=read(private(OBJ/field,"atlasfield-")/"result.json")
            require(data["log"]["error_count"]==data["code"]==0 and data["size"]==(int(size) or 1),"Bad field")
            expected = digest if int(size) else sha(ROOT / "dist/v1.2.0" / MOD)
            require(data["version"]==expected,"Unexpected world generator version")
            fields[size]={k:data[k] for k in ("version","size","seed")}
        for name,rec in matrix["runs"].items():
            if name=="Build":continue
            require(name in DEFAULT or name in COMPAT or name in EXTRA, "Unknown scenario")
            if not rec["passed"]:
                # An unsuccessful check is never accepted as evidence. A later complete
                # run on the same binary is needed to supersede it.
                failures[name] += 1
                cases.pop(name,None)
                runs.pop(name,None)
                continue
            job=private(OBJ/rec["job"], ("atlascheck-","frontcheck-",*[v[0]+"-" for v in COMPAT.values()]))
            if name=="Revisit":
                require(rec["saved_state_matched"] is True,"Reopened world changed")
            cases[name]=verify(name,job,digest,matrix["probe_sha256"])
            runs[name]=job
    catalogs = {}
    for name, lang in (("wrath", "zh-Hans"), ("night", "en-US")):
        if name in runs:
            folder = runs[name] / "single"
            catalogs[lang] = verify_catalog(folder, lang, digest)
            cases[name]["registry_counts"] = catalogs[lang][1]
            cases[name]["registry_sha256"] = sha(folder / "catalog.json")
    if len(catalogs) == 2:
        require(catalogs["zh-Hans"] == catalogs["en-US"], "Different game content in Chinese and English catalogs")
    if not draft:
        require(not (set(DEFAULT)-cases.keys()), "Missing runs: "+str(sorted(set(DEFAULT)-cases.keys())))
        require(not (failures.keys()-cases.keys()), "Unresolved scenarios: "+str(sorted(failures.keys()-cases.keys())))
        require(set(fields)=={"0","1","2","3"},"World matrix incomplete")
        require(cases["Upgrade"]["preserved"]==cases["Revisit"]["preserved"], "Upgrade mismatch")
        for name in ("Loadout", "Survival", "SurvivalWide"):
            if name in cases:
                require("relay_discharge" in cases[name], f"Re-run {name} with the three-relay observer")
        if "SurvivalWide" in cases:
            require("Survival" in cases and cases["Survival"]["probe_sha256"] == cases["SurvivalWide"]["probe_sha256"],
                    "Use the same companion for both survival windows")
    report={"version":VERSION,"tModLoader":info.tml_version,"mod_sha256":digest,"bytes":mod.stat().st_size,
            "platform":"macOS","draft":draft,"world_generators":fields,
            "scope":["Isolated local saves and loopback multiplayer on one computer.",
                     "Scripted positions, progression flags, controlled damage and resource assistance in mechanism tests.",
                     "Loadout uses in-game weapon hits with movement, health and mana assistance.",
                     "Survival (when present) uses scripted movement and pre-equipped gear with in-combat damage and death enabled.",
                     "Stage durations use 60 game updates per second. Frame intervals use a wall clock.",
                     "Failed attempts are not counted toward assertions. Repeating a group replaces its previous result.",
                     "No certification of natural solo progression, other systems, long-running servers or interoperability."],
            "failed_attempts_by_group":dict(failures),
            "runs":cases,"checked_groups":len(cases),"assertions":sum(c["check_count"] for c in cases.values())}
    if {"World", "Trials", "Envoys", "Arms", "Veterans"} <= runs.keys():
        def rows(run, event):
            return [e["details"] for e in events(runs[run]) if e["name"] == event]
        report["linked_loadouts"] = verify_loadouts(
            read(runs["World"] / "library.json"),
            {check["name"]:check["detail"] for check in read(runs["Envoys"] / "result.json")["checks"]},
            rows("Trials", "trial_result"), rows("Arms", "arms_armor_set"),
            rows("Arms", "arms_weapon_dual"), rows("Veterans", "veterans_weapon_result"))
    body=json.dumps(report,ensure_ascii=False,indent=2,allow_nan=False)+"\n"
    require(not re.search(r"(/Users/|[A-Z]:\\|/private/|/home/|\.plr\b|[.]twld\b|127[.]0[.]0[.]1)",body),
            "Private detail found")
    out.mkdir(parents=True,exist_ok=True)
    (out/("draft.json" if draft else "verified.json")).write_text(body,encoding="utf-8")
    print(f"Audited {len(cases)} groups, {report['assertions']} assertions for {digest[:12]}")
    return runs


if __name__=="__main__":
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument("mod",type=Path)
    p.add_argument("results",type=Path,nargs="+")
    p.add_argument("--draft",action="store_true")
    args=p.parse_args()
    export(args.mod,args.results,OBJ if args.draft else REPORT,args.draft)
