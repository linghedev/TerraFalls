"""Build a portable gallery and a path-free audit from fresh, matching 1.2.0 runs.

Usage: python3 -B tools/threefronts/evidence.py --tmod dist/v1.2.0/Warhammer40kMod.tmod
    --out production/evidence/v1.2.0 front=obj/frontcheck-... ...  (see --help)
"""
from __future__ import annotations

import argparse
import base64
from hashlib import sha256
import json
from pathlib import Path
import re
import struct
import sys

import release

ROOT = release.ROOT
VERSION = "1.2.0"
SOURCES = {
    "outdoors": "frontcheck", "sustained": "frontcheck", "shipped": "rehearsal",
    "front": "frontcheck", "front_en": "frontcheck", "duo": "frontcheck", "combat": "frontcheck",
    "oath": "oathcheck", "oath_en": "oathcheck", "matrix": "oathmatrix",
    "keys": "keycheck", "wrath": "wrathcheck", "night": "wrathcheck",
    "legions": "doctrinecheck", "legacy": "legacycheck", "mastery": "masterycheck",
    "play": "rehearsal", "play_en": "rehearsal",
}
# Enforce the actual scope rather than accepting any successful short run.
EXPECTED = {
    "front": ("cold", "single", "single_reload", "duo"), "combat": ("combat_a", "combat_c"),
    "front_en": ("single", "single_reload"), "duo": ("duo",),
    "outdoors": ("outdoors",), "sustained": ("sustained",),
    "oath": ("single", "single_reload", "duo"), "oath_en": ("single", "single_reload"),
    "wrath": ("cold", "single", "duo"), "night": ("single",),
    "legacy": ("legacy_fort", "reload_fort", "fresh_world", "reload_fresh_rank3"),
    "legions": ("main_zh", "switch_beta", "reload_alpha", "codex_en", "night_zh"),
    "keys": ("clean_tristate", "mixed_json"),
    "mastery": ("host_a", "p1_phase1_2", "p2_phase1", "p1_phase3", "host_b", "p1_phase4", "p2_phase4"),
}


def require(condition, message):
    if not condition:
        raise ValueError(message)


def read(path):
    return json.loads(path.read_text(encoding="utf-8"))


def sha(path):
    return sha256(path.read_bytes()).hexdigest()


def identify(run):
    """Several generations of harnesses record the binary hash in different fields."""
    return (run.get("target_sha256") or (run.get("target_tmod") or {}).get("sha256")
            or run.get("tmod_input", {}).get("copied_sha256") or run.get("build"))


def check_ids(group, name):
    require(group.get("passed") is True, f"{name} is not a passing run")
    checks = group["checks"]
    require(checks and all(x["status"] == "pass" for x in checks), f"Missing or failed check in {name}")
    ids = [x["id"] for x in checks]
    require(all(re.fullmatch(r"[A-Za-z0-9_.:-]+", k) for k in ids), f"Invalid check identifier in {name}")
    if "summary" in group:
        require(group["summary"]["failed"] == 0 and group["summary"]["passed"] == len(ids),
                f"Bad count in {name}")
    return ids


def verify_suite(name, folder, digest):
    data = read(folder / "summary.json")
    require(identify(data) == digest, f"{name} was run on a different package")
    require(data.get("passed") is True, f"{name} failed")
    require(not data.get("findings"), f"Outstanding findings in {name}")
    require(data.get("fixture", {}).get("source_untouched", True), f"Fixture changed in {name}")
    if name in ("front", "front_en", "duo", "combat", "outdoors", "sustained", "oath", "oath_en", "wrath", "night"):
        expected_lang = "en-US" if name in ("front_en", "oath_en", "night") else "zh-Hans"
        require(data["language"] == expected_lang, f"Wrong language for {name}")
    cases, notes = {}, {}
    if name == "matrix":
        m = data["matrix"]
        require(m["full_24_coverage"] and m["passed"], "Incomplete Oath matrix")
        v = m["verdict"]
        cases["matrix"] = check_ids(v, name)
        for k in ("legionJudgments", "legionTraits"):
            rows = v[k]
            require(len(rows) == len({r["id"] for r in rows}) == 24 and all(r["passed"] for r in rows), k)
            notes[k] = [{a: r[a] for a in ("id", "legion", "scope", "target", "passed") if a in r} for r in rows]
    elif name == "mastery":
        require(data["total_log_errors"] == 0, "Mastery log errors")
        for key in EXPECTED[name]:
            cases[key] = check_ids(data["verdicts"][key], name + "." + key)
        cases["independent"] = check_ids({"checks": data["python_checks"], "passed": True}, name)
    else:
        groups = data.get("suites") or data.get("sessions") or data["cases"]
        for key in EXPECTED[name]:
            part = groups[key]
            require(part["passed"] is True, f"{name}.{key} failed")
            require(not part.get("log_audit", {}).get("error_count"), f"Logged error in {name}.{key}")
            if key == "cold":
                require(part["mod_loaded"] and part["no_probe_loaded"], "Cold start loaded a probe")
                notes["probe_free_seconds_after_entry"] = round(part["stable_seconds"], 2)
            elif key == "duo":
                require(part["p1_lang"] == "zh-Hans" and part["p2_lang"] == "en-US", name + " languages")
                for peer in ("Host", "P1", "P2"):
                    cases["duo." + peer] = check_ids(part["verdicts"][peer], name + "." + peer)
                if SOURCES[name] == "frontcheck":
                    cases["duo.cross"] = check_ids(part["cross_peer"], name + ".cross")
            else:
                if name == "night":
                    require(part["night"] and part["reduce_flashes"], "Expected night with reduced effects")
                cases[key] = check_ids(part["verdict"], name + "." + key)
                if name == "outdoors":
                    surface = part["verdict"]["extra"]
                    require(surface["changed"] == 0 and surface["topologyCells"] == 97 * 49
                            and surface["victories"] == 0 and abs(surface["offsetTiles"]) <= 48
                            and 1 <= surface["candidates"] <= 25, "Unexpected natural-surface state")
                    require(set(cases[key]) == {
                        "natural_new_character", "quick_b_complete", "quick_b_repeat",
                        "natural_a_omen", "natural_a_skip", "natural_a_stop",
                        "natural_c_omen", "natural_c_skip", "natural_c_stop",
                        "natural_topology", "natural_return",
                    }, "Missing quick-start checks")
                    notes["natural_ground"] = {field: int(surface[field]) for field in (
                        "offsetTiles", "candidates", "surfaceY", "leftPostOffsetPixels",
                        "rightPostOffsetPixels", "topologyCells", "changed", "victories"
                    )}
                if name in ("combat", "sustained"):
                    live = part["verdict"]["extra"]
                    require(live["phase"] == "Won" and live["finalLife"] > 0 and live["newRewards"] == 1 and
                            live["bossHits"] > 0 and live["bossProjectileDamage"] > 0 and
                            live["quota"] == live["credited"] == (15 if key == "combat_c" else 10),
                            f"Incomplete input-driven fight: {key}")
                    require(live["defenseTicks"] > 0 and live["duelTicks"] > 0 and
                            live["sources"].get("FieldRay", 0) > 0 and live["fired"].get("FieldRay", 0) > 0 and
                            live["minimumLife"] > 0 and 0 <= live["potions"] <= 5,
                            f"Invalid combat telemetry: {key}")
                    if key in ("combat_a", "sustained"):
                        require(live["mirrorBroken"] is True, "Mirror counter never triggered")
                    else:
                        require(live["knightPiloted"] is True and live["sources"].get("CannonShell", 0) > 0,
                                "Knight did not deal cannon damage")
                    notes[key] = {k: live[k] for k in (
                        "defenseTicks", "duelTicks", "quota", "credited", "incoming", "minimumLife",
                        "finalLife", "potions", "bossHits", "bossProjectileDamage", "mirrorBroken",
                        "knightPiloted", "newRewards", "retaps"
                    )}
                    if name == "sustained":
                        require("continuous_fire" in cases[key] and live["retaps"] == 0 and
                                live["holdTicks"] == live["duelTicks"] and live["duelShots"] > 40 and
                                live["duelShots"] * 20 >= live["holdTicks"] and 0 < live["longestGap"] <= 34,
                                "Interrupted hold-to-fire test")
                        notes[key].update({k: live[k] for k in ("holdTicks", "duelShots", "longestGap")})
                    for meter in ("sources", "fired"):
                        values = live[meter]
                        require(all(re.fullmatch(r"[A-Za-z0-9_]+", k) and type(v) is int and v > 0
                                    for k, v in values.items()), f"Bad projectile counter in {key}")
                        notes[key][meter] = values
    return {"passed": True, "check_count": sum(map(len, cases.values())), "checks": cases, **notes}


def oath_cards(matrix):
    """Join shipped skill names and translated traits to real trial targets."""
    labels = read(ROOT / "production/ThreeFronts/Oaths.json")
    data = (ROOT / release.MOD / "Common/Oaths/OathData.cs").read_text("utf-8")
    goals = re.findall(r'new\(LegionId\.(\w+),\s*"(\w+)",\s*OathGoalKind\.\w+,\s*(\d+)', data)
    require(len(goals) == len(matrix) == 24, "Expected 24 tested Oath targets")
    cards = {}
    for i, (name, key, target) in enumerate(goals):
        checked = matrix[i]
        require(name == key == checked["legion"] and i == checked["id"] and
                int(target) == checked["target"] and checked["passed"] is True,
                f"Untested or changed Oath target: {key}")
        trait = labels["Oaths.Trait." + key]
        goal, bonus = {}, {}
        marker = "({0}/{1})"
        for lang in ("zh", "en"):
            objective = labels["Oaths.Objective." + key][lang]
            reward = labels["Oaths.Reward." + key][lang]
            require(objective.endswith(marker) and reward.startswith(trait[lang]),
                    f"Oath description changed: {lang} {key}")
            goal[lang] = objective.removesuffix(marker).strip()
            bonus[lang] = reward[len(trait[lang]):].lstrip(":： ")
            require(goal[lang] and bonus[lang] and "{" not in goal[lang] + bonus[lang],
                    f"Incomplete {lang} oath for {key}")
        cards[key] = dict(trait=trait, objective=goal, reward=bonus, target=int(target))
    require(len(cards) == 24, "Duplicate Oath key")
    return cards


def build_codex(runs, matrix, tmod, out):
    sys.path.insert(0, str(ROOT / "tools/wrath"))
    import field_guide
    book = field_guide.load_data(runs["legions"], tmod)
    cards = oath_cards(matrix["legionJudgments"])
    for row in book["rows"]:
        row["oath"] = cards[row["key"]]
    book["version"] = VERSION
    target = out / "Legions.html"
    field_guide.render(book, target)
    return {"sha256": sha(target), "capture_count": 52, "oaths": len(cards)}


def verify_drills(path, stress):
    """Retain round outcomes and frame measurements without local logs or save metadata."""
    events = [json.loads(line) for line in (path / "events.jsonl").read_text("utf-8").splitlines() if line]
    rounds = [e for e in events if e["kind"] == "check"]
    require([r["round"] for r in rounds] == list(range(6)), "Missing plasma-gun rounds")
    fields = ("heat", "basics", "charged", "shards", "parentHits", "children", "distinct")
    outcomes = [{k: int(r["payload"][k]) for k in fields} for r in rounds]
    require(outcomes[0]["heat"] == 34 and outcomes[5]["heat"] == 14 and
            all(r["distinct"] == 2 and r["parentHits"] == 0 for r in outcomes[1:4]) and
            outcomes[4]["children"] == 2, "Unexpected shot, split or heat data")
    require(any(e["kind"] == "cleanup" and e["payload"]["otherNpc"] and e["payload"]["otherShot"]
                for e in events), "The clean-up test is missing")
    report = {"shot_rounds": outcomes}
    benchmarks = [e["payload"] for e in events if e["kind"] == "benchmark"]
    require(len(benchmarks) == int(stress), "Unexpected number of stress-test samples")
    if not stress:
        return report

    summary = benchmarks[0]
    require(any(e["kind"] == "heal" and e["payload"]["after"] > e["payload"]["life"] and
                e["payload"]["potionDelay"] > 0 for e in events), "Missing in-mech quick heal")
    require(summary["shells"] > 0 and summary["rockets"] > 0, "Missing cannon or rocket fire")
    report["shells"] = int(summary["shells"])
    report["rockets"] = int(summary["rockets"])
    for mode, ticks in (("calm", 300), ("battle", 1800)):
        part = summary[mode]
        require(part["updateMs"]["count"] == ticks and part["drawIntervalMs"]["count"] > 0,
                f"Missing {mode} update or draw samples")
        bucket = {"peak_npcs": int(part["peakNpcs"]), "peak_projectiles": int(part["peakShots"])}
        for metric in ("updateMs", "drawIntervalMs"):
            values = part[metric]
            bucket[metric] = {k: values[k] for k in ("count", "median", "p95", "p99", "max", "over25", "over50")}
            require(all(type(v) in (float, int) and v >= 0 for v in bucket[metric].values()),
                    f"Invalid measurement in {mode}.{metric}")
        report[mode] = bucket
    return report


def verify_play(runs, digest):
    sys.path.insert(0, str(ROOT / "tools" / "rehearsal"))
    import guide
    catalogs = {}
    for name, lang in (("play", "zh-Hans"), ("play_en", "en-US")):
        path = runs[name]
        info = read(path / "run.json")
        require(identify(info) == digest and sha(path / "save/Mods/Warhammer40kMod.tmod") == digest,
                "Rehearsal binary mismatch")
        require(read(path / "result.json")["passed"] and info["stress"] == (name == "play"),
                "Rehearsal playthrough missing")
        catalog = read(path / "catalog.json")
        require(catalog["language"] == lang and catalog["version"] == VERSION, "Catalog version/language mismatch")
        guide.validate(catalog)
        require((ROOT / "docs" / f"Crafting-{lang}.md").read_text("utf-8") == guide.handbook(catalog),
                f"Stale {lang} guide")
        catalogs[lang] = catalog
    require(guide.structure(catalogs["zh-Hans"]) == guide.structure(catalogs["en-US"]), "Registries disagree")
    return catalogs


# The names below identify the original screenshots captured by the probes.
# Keep the PNG streams unchanged: no resampling, cropping, montage or painted overlays.
SHOTS = [
    ("A", "outdoors", "natural_a_windows", "窗里的灯还亮着", "在新世界出生地开始演练。月亮升起，装备投影读取角色身上实际穿戴的三件动力甲。"),
    ("A", "outdoors", "natural_a_eye", "树梢之后", "注意巨眼与钟楼的位置。新世界保留原有树木和坡地，建筑只在战斗期间显现。"),
    ("A", "front", "a_02_eye", "天幕睁眼", "眼睛先跟随玩家，再转向左侧钟楼。白天也能触发这段夜景，世界时钟照常走。"),
    ("A", "front", "a_03_belltower", "钟楼断裂", "钟楼挨击，拱桥断裂，混沌军团随后进入街道。战斗结束时场景会复原。"),
    ("A", "combat", "combat_a_defense", "实战 · 混沌围攻", "在街道上左右穿插，清理两侧的入侵者。单人需要击败 10 名指定敌人。"),
    ("A", "front", "a_04_breach", "引光破镜", "把注视引到幻镜上，等双线锁定后躲开。反射会清空首领弹幕，并让它在 2.5 秒内多受 75% 伤害。"),
    ("A", "combat", "combat_a_reflection", "实战 · 魔君露出破绽", "反射从碎镜处射回魔君。看到首领血条上方出现破镜提示，就能用高斯剥离枪持续追击。"),
    ("A", "front", "a_05_won", "夜色消退", "正式胜利后回集结点，全队可拾取一把守望棱镜。"),
    ("A", "oath", "09_trophy_vigil_prism", "战利品 · 守望棱镜", "右键布置镜面，左键把光束射向镜面。可用两面镜交叉射击。"),
    ("B", "outdoors", "natural_b_donning", "第一次穿甲", "单人用新角色输入 /wh40k b，三个空护甲栏会直接穿上动力甲。再次输入不会叠出第二套。"),
    ("B", "wrath", "03_armor_astartes_donning", "动力甲就位", "穿齐全套动力甲，启用喷射、精确格挡与军团能力。"),
    ("B", "wrath", "06b_dive_impact", "喷射俯冲", "空中按住下再按跳跃，向地面俯冲。落点的敌人会受到冲击。"),
    ("B", "wrath", "08b_arsenal_ripper", "高热终结斩", "链锯剑右键持续锯切。热量达到 60 后，松开右键接左键。"),
    ("B", "wrath", "09b_arsenal_kraken", "克拉肯穿甲弹", "爆弹枪右键点射。带足弹药，第三发穿甲弹可以贯穿敌群。"),
    ("B", "wrath", "11b_arsenal_impact", "战锤落地", "雷霆战锤左键蓄力，右键发起跃击。"),
    ("B", "oath", "03_counterplay_parry_arc", "精确格挡", "伤害命中前按 X。阿斯塔特套装有 14 帧判定，终结者套装有 16 帧。"),
    ("B", "oath", "05_counterplay_riposte_slash", "近身反击", "格挡成功后，在短暂窗口内接近战命中，获得一次必定暴击的反击。"),
    ("B", "oath", "01_counterplay_evade", "八向闪避", "方向键加 Z 进行短距离位移。贴墙时如果无法起步，闪避不会进入冷却。"),
    ("B", "oath", "08_codex_k_menu_oath", "军团誓约", "按 K 查看当前军团的目标和特长。完成一支军团的誓约后，可以在帝国铸造台锻造誓约战刃。"),
    ("B", "oath", "11_trophy_oath_glaive_throw", "誓约战刃 · 投掷", "右键掷出回旋战刃，飞行中再次按右键可以急召。"),
    ("B", "oath", "12_trophy_oath_glaive_sever", "誓约战刃 · 金色月弧", "有效投掷后持刃接回，在 2.5 秒内按左键打出金色月弧。"),
    ("B", "wrath", "12_walker_dreadnought", "无畏机甲", "切换到重型作战方式，机甲面板会显示剩余部署时间和特殊火力。"),
    ("B", "wrath", "15_support_airstrike", "空中支援", "标记目标区域，从上空压制正在推进的敌人。"),
    ("B", "night", "17_support_orbital_charge", "夜间预警 · 减闪模式", "标记地面后再次确认。英文夜间场景关闭镜头震动，打击前仍能看到两侧的警戒线。"),
    ("B", "wrath", "18_support_orbital_strike", "轨道打击", "引导完成后，重火力命中标记区。"),
    ("C", "outdoors", "natural_c_fleet", "树冠上的舰影", "演练与 A 在同一处出生地开始。上空是母舰，地面展开临时的帝国阵地。"),
    ("C", "front", "c_01_mothership", "生物舰过境", "巨舰遮蔽天空。孢子开始污染地表，两翼炮阵随后展开。"),
    ("C", "front", "c_02_turrets", "两翼炮阵", "守住炮台。靠近受损阵地可以维修，防线失守会结束围攻。"),
    ("C", "front", "c_03_burrow", "脚下异动", "观察地表的钻地预警，在虫群冒出前离开落点。"),
    ("C", "front", "c_04_erupt_surface", "虫群涌出", "在两翼之间清理敌人，尽快压低侵蚀。"),
    ("C", "outdoors", "natural_c_siege", "自然地表 · 虫潮来袭", "脚下的预警意味着虫群即将钻出。这场演练的两座炮台相差一格高度，能适应缓坡。"),
    ("C", "combat", "combat_c_defense", "实战 · 守住炮阵", "在两翼之间分配火力，靠近受损炮台维修。单人需要击败 15 名指定敌人。"),
    ("C", "front", "c_05_descent_breach", "巨兽破土", "从破土到决战，每人可以按 V 调用一次帝国骑士。再次按下即可离机。"),
    ("C", "front", "c_06_mech_tyrant", "迎击暴君", "驾驶骑士与暴君正面交锋。左键开炮，右键齐射。"),
    ("C", "combat", "combat_c_duel", "实战 · 骑士主炮", "用主炮追踪暴君，等它靠近时齐射。右下角可以查看剩余的登机时间。"),
    ("C", "duo", "duo_p2_c_03_duel", "双人联机 · 两台骑士", "英文客户端视角。两名玩家各自使用一次借调机会。队友无需携带虫巢獠牙。"),
    ("C", "front", "c_07_won", "防线守住了", "击败暴君后骑士撤回。每场正式胜利全队共享一把孢囊迫击炮。"),
    ("C", "oath", "10_trophy_brood_mortar", "战利品 · 孢囊迫击炮", "左键埋下最多五枚孢囊，熟化后右键依次引爆。至少同时引爆三枚可以强化最后一爆。"),
    ("C", "outdoors", "natural_return", "撤收阵地", "单人输入 /wh40k stop 结束演练。背景与敌人撤走，角色已经领取的装备仍然保留。"),
    ("UI", "outdoors", "natural_o_controls", "调试面板 · 单人", "按字母 O 或输入 /wh40k 打开调试面板。切换到「三章」就能直接开始演练。"),
    ("UI", "front", "abc_field_manual", "战地手册 · 三章", "输入 /wh40k fronts 直接查看 A、C 的世界胜利和角色的军团誓约。"),
    ("UI", "front_en", "abc_field_manual", "Field manual · Fronts", "英文客户端同一页。切换语言后，物品名、目标和操作提示跟随语言设置。"),
]


def capture(runs, source, key):
    if source == "combat":
        match = re.fullmatch(r"(combat_[ac])_[a-z0-9_]+", key)
        require(match, f"Invalid combat capture key: {key}")
        subdir = match[1]
    else:
        subdir = {"duo": "duo/P2", "outdoors": "outdoors"}.get(source, "single")
    folder = runs[source] / subdir
    path = folder / "stills" / (key + ".png")
    require(str(path.relative_to(folder)) in read(folder / "result.json")["stills"],
            f"Still not recorded by this run: {key}")
    blob = path.read_bytes()
    require(blob.startswith(b"\x89PNG\r\n\x1a\n") and struct.unpack(">II", blob[16:24]) == (1280, 720),
            f"Expected a native 1280 x 720 screenshot: {key}")
    return blob


HIGHLIGHTS = {
    "natural_a_eye": "outdoors",
    "combat_a_reflection": "combat",
    "18_support_orbital_strike": "wrath",
    "c_05_descent_breach": "front",
    "duo_p2_c_03_duel": "duo",
    "abc_field_manual": "front"
}


def build_gallery(runs, out, digest):
    entries, images = [], []
    for group, source, key, title, tip in SHOTS:
        blob = capture(runs, source, key)
        if HIGHLIGHTS.get(key) == source:
            (out / "stills").mkdir(exist_ok=True)
            (out / "stills" / (key + ".png")).write_bytes(blob)
        entries.append(dict(group=group, source=source, key=key, title=title, tip=tip,
                            sha256=sha256(blob).hexdigest()))
        images.append("data:image/png;base64," + base64.b64encode(blob).decode("ascii"))
    require(len({e["sha256"] for e in entries}) == len(entries), "Repeated image in the field gallery")
    require(all(sum(e["key"] == key and e["source"] == role for e in entries) == 1
                for key, role in HIGHLIGHTS.items()), "Missing highlight")
    template = Path(__file__).with_name("gallery.html").read_text(encoding="utf-8")
    page = (template.replace("@@VERSION@@", VERSION).replace("@@FINGERPRINT@@", digest[:12])
            .replace("@@CAPTURES@@", json.dumps(entries, ensure_ascii=False).replace("<", r"\u003c"))
            .replace("@@PNGS@@", json.dumps(images)))
    require("@@" not in page, "Unresolved gallery template placeholder")
    (out / "ThreeFronts.html").write_text(page, encoding="utf-8")
    return entries


def export(runs, tmod, out):
    require(set(runs) == set(SOURCES), f"Expected these runs: {', '.join(SOURCES)}")
    require(len(set(runs.values())) == len(runs), "Each run must have its own independent folder")
    for role, path in runs.items():
        require(path.parent == (ROOT / "obj").resolve() and path.name.startswith(SOURCES[role] + "-"),
                f"Unexpected run path for {role}")
    info = release.inspect_tmod(tmod, expected_version=VERSION, shareable=True)
    reports = {name: verify_suite(name, runs[name], info.sha256)
               for name, kind in SOURCES.items() if kind != "rehearsal"}
    catalogs = verify_play(runs, info.sha256)
    fresh = {lang: verify_drills(runs[role], role == "play")
             for lang, role in (("zh-Hans", "play"), ("en-US", "play_en"))}
    packaged = runs["shipped"]
    pkginfo = read(packaged / "run.json")
    require(identify(pkginfo) == info.sha256 == sha(packaged / "save/Mods/Warhammer40kMod.tmod") and
            pkginfo["stress"] and read(packaged / "result.json")["passed"], "Missing packaged-file test")
    require(read(packaged / "catalog.json") == catalogs["en-US"], "Packaged item catalog changed")
    package_report = verify_drills(packaged, True)
    out = out.resolve()
    require(out == ROOT / "production" / "evidence" / ("v" + VERSION) or ROOT / "obj" in out.parents,
            "Write to production/evidence/v1.2.0 or to a staging folder under obj")
    out.mkdir(parents=True, exist_ok=True)
    index = build_gallery(runs, out, info.sha256)
    codex = build_codex(runs, reports["matrix"], tmod, out)
    for lang, registry in catalogs.items():
        (out / f"catalog-{lang}.json").write_text(json.dumps(registry, ensure_ascii=False, indent=2) + "\n", "utf-8")
    report = {
        "version": VERSION, "tModLoader": info.tml_version, "mod_sha256": info.sha256,
        "bytes": info.size, "platform": "macOS",
        "scope": [
            "Isolated worlds and players. Co-op used a local dedicated server plus Chinese and English clients.",
            "The combat run uses late-game equipment, a flat arena, scripted inputs and in-game potions. No forced immunity or direct strikes.",
            "The outdoors run invokes the actual command handlers on generated terrain. No flattening or forced camera. Only one test world.",
            "Other regression probes include assisted damage and immunity for timing and coverage.",
            "The Oath matrix combines live game hooks with controlled state. It is not 24 full campaign runs.",
            "Checks overlap between locales and repeat runs. Counts describe assertions within each run.",
            "No WAN latency, other mods, Windows or Linux, human balance or frame-rate certification."
        ],
        "runs": reports,
        "legion_guide": codex,
        "packaged_recheck": {"language": "en-US", "passed": True, **package_report},
        "fresh_worlds": {lang: {"items": len(data["items"]), "recipes": len(data["recipes"]),
                                 "stress": lang == "zh-Hans", "passed": True, **fresh[lang]}
                         for lang, data in catalogs.items()},
        "gallery": {"sha256": sha(out / "ThreeFronts.html"), "width": 1280, "height": 720,
                    "capture_count": len(index), "highlights": HIGHLIGHTS, "entries": index}
    }
    public = json.dumps(report, indent=2, ensure_ascii=False) + "\n"
    require(not re.search(r"/Users/|/home/|[a-zA-Z]:\\\\|127\.0\.0\.1|ticket", public), "Local data in public report")
    (out / "verified.json").write_text(public, encoding="utf-8")
    print(info.sha256, {k: v["check_count"] for k, v in reports.items()}, len(index), "original PNG captures")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--tmod", type=Path, required=True)
    parser.add_argument("--out", type=Path, required=True)
    parser.add_argument("runs", nargs="+", metavar="role=folder",
                        help="One obj/ run folder for each of " + ", ".join(SOURCES))
    args = parser.parse_args()
    paths = {}
    for pair in args.runs:
        role, sep, value = pair.partition("=")
        if not sep or role not in SOURCES or not value or role in paths:
            parser.error("Expected one unique role=folder argument for every required role")
        paths[role] = Path(value).resolve(strict=True)
    export(paths, args.tmod.resolve(strict=True), args.out)
