#!/usr/bin/env python3
"""Check campaign reachability and generate a handbook from a tModLoader registry dump."""
from __future__ import annotations
from collections import defaultdict
from pathlib import Path
import json
import sys

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from build_local import ROOT, workspace

# The quest edges are scripted in Assault, Inbound and Signals, outside tML's recipe DB.
# Only these three free-roaming opponents are necessary as starting loot sources.
ROAMING = ("ChaosSpaceMarine", "NecronWarrior", "TyranidHormagaunt")
FRONTS = {
    "HiveLure": ("HiveSynapse", 5, ["TyranidHormagaunt", "Termagant", "TyranidWarrior"]),
    "TombKey": ("DynastySigil", 5, ["NecronWarrior", "Scarab", "FlayedOne"]),
    "WarpBeacon": ("RiftSeal", 8, ["Nurgling", "KhorneBloodletter", "NurglePlaguebearer", "SlaaneshDaemonette",
                                      "TzeentchPinkHorror", "ChaosSpaceMarine", "Berserker", "PlagueMarine",
                                      "RubricMarine", "NoiseMarine"]),
}
SUMMONS = {"RoyalCrown":"NecronOverlord", "BroodFang":"HiveTyrant", "BloodSigil":"Bloodthirster",
           "PlagueCenser":"GreatUncleanOne", "ShiftingEye":"LordOfChange", "SirenPearl":"KeeperOfSecrets"}
CHAPTERS = {"ShiftingEye":"VigilPrism", "BroodFang":"BroodMortar"}

def expanded(data):
    return tuple(int(i) for i in data["version"].split("."))[:2] >= (1, 2)

def groups(data):
    for zh, en, content in GROUPS:
        if expanded(data) and "StormLance" in content:
            content += " OathGlaive"
        yield zh, en, content

GROUPS = [
    ("起步与弹药", "Workshop and ammunition", "FieldManual ImperialForgeItem CeramiteBar BoltRound"),
    ("武器与过载核心", "Weapons and overcharge", "Lasgun Chainsword Eviscerator Bolter PlasmaGun OverchargeCore PowerSword GaussFlayer Meltagun Chainaxe ThunderHammer SonicBlaster WarpStaff StormLance"),
    ("防具与饰品", "Armor and accessories", "ScoutHelmet ScoutBreastplate ScoutGreaves AstartesHelmet AstartesBreastplate AstartesGreaves TerminatorHelmet TerminatorBreastplate TerminatorGreaves VictoryStandard"),
    ("守城与召唤", "Defenses and summons", " ".join([*FRONTS, *SUMMONS])),
    ("火力支援与机甲", "Support and walkers", "DropFlare AirstrikePod OrbitalTargeter DreadnoughtCore KnightCore")
]


def check(ok, message):
    if not ok:
        raise ValueError(message)


def validate(data):
    actors = {i["key"]: i for i in data["actors"]}
    ids = {i["key"] for i in data["items"]}
    recipes = data["recipes"]
    grouped = [key for _, _, group in groups(data) for key in group.split()]
    check(len(actors) == 26 and len(ids) == (63 if expanded(data) else 60) and len(recipes) == (50 if expanded(data) else 49), "Incomplete catalog")
    check(set(SUMMONS.values()) == {k for k, n in actors.items() if n["boss"]}, "Boss list changed")
    check(len(grouped) == len(set(grouped)) == (43 if expanded(data) else 42) and set(grouped) == {r["key"] for r in recipes}, "Recipe coverage")
    def loot(key):
        return {d["key"] for d in actors[key]["drops"] if d["chance"]>0 and not d["conditional"] and d["min"]>0}
    obtained = set().union(*(loot(n) for n in ROAMING))
    def known(key):
        return key.startswith("Terraria.") or key in obtained
    def possible(r):
        # All three power armor pieces plus a starter legion permit a field oath.
        if r["key"] == "OathGlaive" and not {"AstartesHelmet","AstartesBreastplate","AstartesGreaves"} <= obtained:
            return False
        return known(r["station"]) and all(any(known(x["key"]) for x in entry["choices"]) for entry in r["ingredients"])
    while True:
        old = len(obtained)
        obtained.update(r["key"] for r in recipes if possible(r))
        if "DropFlare" in obtained:
            obtained.add("SupplyCrate")
        for token, (reward, _, foes) in FRONTS.items():
            if token in obtained:
                obtained.update((reward, "CeramiteBar"))
                for mob in foes:
                    obtained.update(loot(mob))
        for token, boss in SUMMONS.items():
            if token in obtained:
                obtained.update(loot(boss))
        if expanded(data):
            obtained.update(reward for token, reward in CHAPTERS.items() if token in obtained)
        if len(obtained)==old:
            break
    check(ids <= obtained, "Unreachable items " + str(sorted(ids - obtained)))
    check(all(possible(r) for r in recipes), "Unreachable alternate recipe")
    for item in data["items"]:
        check((ROOT / (item["texture"]+".png")).is_file(), "Missing image "+item["key"])
    print("PASS", data["language"], len(ids), "reachable items,", len(recipes), "usable recipes, 3 defenses and 6 summons")


def handbook(data):
    zh = data["language"] == "zh-Hans"
    def l(a, b):
        return a if zh else b
    by_id = {i["key"]:i for i in data["items"]}
    names = {k:i["name"] for k,i in by_id.items()}
    names["Terraria.WorkBench"] = l("工作台", "Work Bench")
    actors = {i["key"]:i for i in data["actors"]}
    out = ["# "+l("泰拉沦陷 · 锻造与战利品", "Terra Falls · Crafting and loot")+" · "+data["version"], "",
           l(f"下表来自 tModLoader 实际加载的 {len(data['recipes'])} 条配方。同一件物品出现多行时，任选一行即可。铁锭可换成铅锭，魔矿锭可换成猩红矿锭。", 
             f"These {len(data['recipes'])} recipes come from the loaded game. For an item with multiple rows, use any one row. Lead can replace iron. Crimtane can replace Demonite."), "",
           l("新角色自带战地手册。旧角色先在工作台补做，或输入 `/wh40k guide`。站在已放置的铸造台旁即可制作其余装备。",
             "New players receive a Field Manual. Older characters can craft one at a work bench or use `/wh40k guide`. Place the Imperial Forge and stand beside it to craft equipment."), ""]
    def ing(x):
        choices = x["choices"]
        label = l("任意木材", "Any Wood") if len(choices)>5 else l("／"," / ").join(i["name"] for i in choices)
        return label+" ×"+str(x["count"])
    def prize(d):
        size = str(d["min"]) if d["min"]==d["max"] else f'{d["min"]}–{d["max"]}'
        odds = " ("+format(100*d["chance"],".3g")+"%)" if d["chance"]<1 else ""
        return d["name"]+" ×"+size+odds
    join = l("、", ", ").join
    if expanded(data):
        out.extend(["## "+l("章节奖励和军团资格","Chapter trophies and Legion requirements"),"",
            l("地表右键万变之眼或虫巢獠牙进入对应战役。正式胜利时，队伍在集结点获得一把武器。",
              "Alt-use either token on the surface. Each chapter victory drops one weapon at the rally point for the party."),
            *[f"- {names[token]} → {names[reward]}" for token, reward in CHAPTERS.items()],
            l("- 完成任意一项军团战场誓约后，才能按下表配方制作誓约战刃。",
              "- Complete one Legion field oath to craft the Oath Glaive using the recipe below."),""])
    for c,e,ids in groups(data):
        out.extend(["## "+l(c,e),"",l("| 成品 | 数量 | 材料 | 制作站 |", "| Result | Yield | Materials | Station |"),
                    "| --- | ---: | --- | --- |"])
        for k in ids.split():
            for r in data["recipes"]:
                if r["key"]!=k:
                    continue
                materials = " + ".join(ing(i) for i in r["ingredients"])
                out.append(f'| {names[k]} | {r["count"]} | {materials} | {names[r["station"]]} |')
        out.append("")
    out.extend(["## "+l("防守结算与空投","Defense rewards and supplies"),"",
                l("胜利时，信标附近符合条件的队员各领一份。三个信物都可重复使用。", 
                  "Each eligible defender near the beacon receives a share. All three tokens are reusable."),""])
    for token,(reward,count,_) in FRONTS.items():
        out.append(f'- {names[token]} → {names[reward]} ×{count} + {names["CeramiteBar"]} ×4')
    out.extend([f'- {names["DropFlare"]} → {names["SupplyCrate"]} → '+join(prize(d) for d in by_id["SupplyCrate"]["crate"]), "",
                "## "+l("首领信物与战利品","Boss summons and trophies"),"",
                l("首领战利品由队伍共享。一次击杀结算一组。需要更多材料时可重复挑战。", 
                  "Boss loot drops once per kill for the party to share. Reuse the summon for additional materials."),"",
                l("| 召唤物 | 首领 | 掉落 |", "| Summon | Boss | Drops |"),"| --- | --- | --- |"])
    for item,key in SUMMONS.items():
        n = actors[key]
        out.append(f'| {names[item]} | {n["name"]} | '+join(prize(d) for d in n["drops"])+" |")
    out.extend(["", "## "+l("常规敌人与材料","Regular enemies and materials"), "",
                l("未附概率的物品必定掉落。表中列出普通击杀的基础概率。首领召来的援军和单人训练目标没有这份掉落。",
                  "Drops without percentages are guaranteed. Rates refer to regular kills. Boss reinforcements and practice targets have no loot."), "",
                l("| 敌人 | 掉落 |", "| Enemy | Drops |"), "| --- | --- |"])
    regular = [n for n in actors.values() if not n["boss"] and n["drops"]]
    check(len(regular)==17, "Enemy loot table incomplete")
    for n in regular:
        out.append('| '+n["name"]+' | '+join(prize(d) for d in n["drops"])+' |')
    return "\n".join(out)+"\n"


def structure(obj):
    if isinstance(obj,dict):
        return {k:structure(v) for k,v in obj.items() if k not in ("name","language")}
    if isinstance(obj,list):
        return [structure(v) for v in obj]
    return obj


if __name__ == "__main__":
    if len(sys.argv) < 2:
        raise SystemExit("Usage: python3 tools/rehearsal/guide.py <run-folder-or-catalog.json> [...]")
    first = None
    dest = workspace("handbook")
    for part in sys.argv[1:]:
        p = Path(part)
        catalog = json.loads((p/"catalog.json" if p.is_dir() else p).read_text(encoding="utf-8"))
        validate(catalog)
        check(first is None or first == structure(catalog), "Mismatch between registries")
        first = structure(catalog)
        check(catalog["language"] in ("zh-Hans","en-US"), "Unsupported locale")
        (dest/("Crafting-"+catalog["language"]+".md")).write_text(handbook(catalog),encoding="utf-8")
    print(dest)
