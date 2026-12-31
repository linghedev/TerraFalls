"""Copy byte-identical in-game frames from the verified local matrix into an offline viewer."""
from __future__ import annotations

import argparse
from base64 import b64encode
import json
from pathlib import Path
import re
import shutil
import struct
from tempfile import TemporaryDirectory
import zlib

from report import OBJ, REPORT, events, export, read, require, sha

ASSET = Path(__file__).with_name("release_assets") / "showcase.html"
GROUPS = (
    ("战区与据点", "World and posts"),
    ("武库与机甲", "Armory and engines"),
    ("战役", "Campaigns"),
    ("四重神域", "Four Domains"),
    ("三线战役", "Three Fronts"),
)
# These IDs are emitted by the tModLoader companion's post-draw callback.
# Descriptions explain the game mechanic. Frames remain untouched.
SHOTS = (
    (4, "all", "a_02_eye", "亚空间降临 · 夜袭", "The Warp Descends · Nightfall",
     "在地表开阔处右键使用万变之眼。巨眼在钟楼后方睁开。", "Right-click the Shifting Eye on open ground at the surface. The eye opens behind the clock tower."),
    (4, "all", "a_04_breach", "亚空间降临 · 引光破镜", "The Warp Descends · Break the mirror",
     "把凝视引向镜面，预警变红时横向闪避。趁破镜窗口反击。", "Line up the gaze with a mirror. Dodge sideways when the warning turns red, then counterattack."),
    (4, "wrath", "06b_dive_impact", "帝皇之怒 · 喷射俯冲", "Emperor’s Wrath · Jet dive",
     "穿齐动力甲，在空中按住下方向键并按跳跃，俯冲震击落点。", "Equip a full power armor set. Hold Down and press Jump in the air to slam into the ground."),
    (4, "wrath", "18_support_orbital_strike", "帝皇之怒 · 轨道打击", "Emperor’s Wrath · Orbital strike",
     "标记敌群的行进路线，预留重火力抵达前的引导时间。", "Mark the path of the advancing wave. Allow time for the orbital strike to land."),
    (4, "all", "c_05_descent_breach", "虫巢降临 · 巨兽破土", "Hivefall · Breach",
     "虫巢巨舰压低时保护火炮。暴君破土后按 V 借调骑士。", "Protect the guns as the mothership descends. Press V to borrow a Knight once the tyrant emerges."),
    (0, "World", "tab-0", "战区星图", "War Atlas",
     "按 U 或输入 /tf 查看下一步目标。", "Press U or type /tf to check your next objective."),
    (0, "World", "landmark-0", "黑钟城区", "Blackbell Ward",
     "在街区寻找线索，按顺序敲响三座钟。", "Follow the street clues and ring the three bells in order."),
    (0, "World", "landmark-1", "圣焰大教堂", "Cathedral",
     "从火盆取火，点亮三座香炉。", "Carry a flame from the brazier to three censers."),
    (0, "Orders", "first-envoy", "第一道命令", "First orders",
     "在工厂向铸机贤者接取校准委托。", "Accept the calibration mission from the envoy at the factory."),
    (0, "World", "landmark-3", "地下虫巢", "Underhive",
     "探索时要在孵化之前清除四簇虫卵。", "Clear the four clusters before they hatch."),
    (0, "World", "landmark-4", "折叠王陵", "Folded Sepulchre",
     "首次委托只需在入口校准。进入遗迹后再用折叠门对齐棱镜。",
     "Calibrate at the entrance for your first mission. Inside, use the gates to line up the prisms."),
    (0, "Trials", "trial_f31_stage1", "墓穴复苏封锁试炼", "Tomb revival trial",
     "击倒守卫后，五秒内打碎留下的绿色复苏核心。", "After a guard falls, break its green reanimation core within five seconds."),
    (1, "Arms", "arms_w28_insignia_volcano_rmb", "神机烈阳重炮", "God-Engine Sunfury Carbine",
     "右键预瞄后发射火山光束，贯穿敌人并保留地形。", "Right-click to sight a piercing Volcano Lance that leaves terrain intact."),
    (1, "Growth", "growth_colossus_gantry_stage1_legs", "装配线", "Assembly line",
     "机腿已经装好。向船坞投入下一批材料，装配反应炉和装甲躯干。", "The legs are ready. Supply the next batch for the reactor and armored torso."),
    (1, "Growth", "growth_colossus_weapon_siege_fire", "泰坦攻城", "Siege strike",
     "驾驶时用右键发动攻城打击，注意能源和热量。", "Right-click while piloting to launch a siege strike. Watch energy and heat."),
    (2, "Convoy", "watch_rescue_shelter", "居民疏散", "Evacuation",
     "护送居民到避难所，或选择另一条路线防守街垒。", "Escort civilians to shelter. The alternative route is a barricade defense."),
    (2, "Convoy", "convoy_stage2_hive_advance", "钢铁补给线", "Iron Lifeline",
     "第三站的三座孢囊塔都已击碎。掩护车队离开巢室，清除余下虫群。", "All three spore towers at the final stop are down. Cover the convoy as it leaves the chamber and clear the remaining swarm."),
    (2, "Champions", "champions_scourge_blood_stage3", "熔桥血战 · 第三阶段", "Blood on the Bridge · Phase three",
     "过压时打击亮起的青色阀门，利用敌人的易伤时间集中火力。", "Strike the glowing cyan valve during overpressure and focus fire while the boss is vulnerable."),
    (2, "Champions", "champions_broodheart_telegraph", "巢心深潜", "Broodheart",
     "注意孵化区和攻击预警，给自己留下退路。", "Keep a path out of the hatchery and watch the attack tells."),
    (3, "Divine", "divine_14_brass_p3_sky", "黄铜熔炉 · 天穹巨剑", "Brass crucible · Sky blade",
     "离开红色落点，近战挥击或用集中招架反弹震波。", "Leave the red impact zone. Swing or use Focus Parry to return the wave."),
    (3, "Divine", "divine_14_brass_p4_broadside", "黄铜熔炉 · 炮阵齐射", "Brass crucible · Broadside",
     "旗阵充能过半后按 J 齐射，趁铁卫护甲破裂追击。", "At half charge, press J for a broadside. Attack during the armor breach."),
    (3, "Divine", "divine_15_orchard_p4_allies", "腐朽花园 · 援军", "Rot orchard · Reinforcements",
     "借医疗兵的光束净化腐蚀，击破心囊为喷火兵创造机会。", "Cleanse in the medic's beam and burst a heart pod to support the flamers."),
    (3, "Divine", "divine_16_refraction_p4_counterfire", "折光星盘 · 折返", "Shattered astrolabe · Counterfire",
     "利用中继节点创造反击窗口，集中攻击真身。", "Use the relays to open a counterfire window, then focus on the true form."),
    (3, "Wide", "divine_17_velvet_p4_grandstrike", "紫庭终曲 · 终击", "Violet cathedral · Grand strike",
     "进入信标光圈充能，击碎枷锁。静音时也可以跟随亮弧行动。", "Charge each beacon inside its ring and break the shackles. Follow the bright arcs even with sound off."),
)


def validate_png(data, width, height):
    require(data.startswith(b"\x89PNG\r\n\x1a\n"), "Unknown frame format")
    pos = 8
    has_pixels = False
    while pos + 12 <= len(data):
        size, kind = struct.unpack_from(">I4s", data, pos)
        end = pos + 8 + size
        require(end + 4 <= len(data), "Truncated frame")
        checksum = struct.unpack_from(">I", data, end)[0]
        require(zlib.crc32(data[pos+4:end]) == checksum, "Image checksum mismatch")
        if pos == 8:
            require(kind == b"IHDR" and size == 13, "Invalid frame header")
            require(struct.unpack_from(">II", data, pos + 8) == (width, height), "Backbuffer size mismatch")
        has_pixels |= kind == b"IDAT" and size > 0
        if kind == b"IEND":
            require(has_pixels and size == 0 and end + 4 == len(data), "Unexpected frame payload")
            return
        pos = end + 4
    raise ValueError("Missing end of frame")


def capture(job, case, label, digest):
    """Resolve the two event formats emitted by AtlasCheck and the chapter probes."""
    if case in ("all", "wrath"):
        job = job / "single"
        rel = "stills/" + label + ".png"
        require(rel in read(job / "result.json")["stills"], f"Unlisted chapter capture: {label}")
        seen = [(e["tick"], e["payload"]["width"], e["payload"]["height"])
                for e in events(job) if e["kind"] == "still" and e["mode"] == "single"
                and e["payload"]["name"] == label and e["payload"]["path"] == rel]
    else:
        seen = [(e["Tick"], e["details"]["w"], e["details"]["h"])
                for e in events(job) if e["name"] == "still" and e["details"]["name"] == label]
    require(len(seen) == 1, f"Missing or ambiguous still {case}: {label}")
    require(sha(job / "save/Mods/Warhammer40kMod.tmod") == digest, f"Wrong mod for frame {label}")
    tick, width, height = seen[0]
    require(tick > 0 and min(width, height) > 0, f"Invalid frame timing or dimensions: {label}")
    return job / "stills" / (label + ".png"), tick, width, height


def render(work, jobs, audit):
    photos = work / "stills"
    photos.mkdir()
    meta = {k:audit[k] for k in ("version", "tModLoader", "mod_sha256")}
    shots = []
    for group, case, label, zh, en, tip, note in SHOTS:
        require(re.fullmatch(r"[a-zA-Z0-9_-]+", label), "Unsafe still ID")
        if case == "wrath" and case not in jobs:  # Optional legacy matrix
            continue
        src, tick, width, height = capture(jobs[case], case, label, audit["mod_sha256"])
        target = photos / src.name
        require(src.is_file() and not src.is_symlink() and not target.exists(), f"Bad still {label}")
        validate_png(src.read_bytes(), width, height)
        shutil.copyfile(src, target)
        require(sha(src) == sha(target), "Frame copy mismatch")
        shots.append(dict(file=target.relative_to(work).as_posix(), title=dict(zh=zh, en=en),
                          note=dict(zh=tip, en=note), category=dict(zip(("zh", "en"), GROUPS[group])),
                          width=width, height=height, scenario=case, tick=tick,
                          sha256=sha(target), png=b64encode(target.read_bytes()).decode('ascii')))
    meta["shots"] = shots
    body = json.dumps(meta, ensure_ascii=False, separators=(",", ":")).replace("<", r"\u003c")
    template = ASSET.read_text(encoding="utf-8")
    require(template.count("__SHOWCASE_JSON__") == 1, "Expected a single frame manifest")
    (work / "Showcase.html").write_text(template.replace("__SHOWCASE_JSON__", body), encoding="utf-8")
    return [work / "Showcase.html", *sorted(photos.iterdir())]


def main():
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("mod", type=Path)
    p.add_argument("results", type=Path, nargs="+")
    p.add_argument("--check", action="store_true")
    args = p.parse_args()
    with TemporaryDirectory(dir=OBJ) as tmp:
        work = Path(tmp)
        jobs = export(args.mod, args.results, work)
        result = work / "verified.json"
        require(sha(result) == sha(REPORT / "verified.json"), "Regenerate the final report first")
        files = render(work, jobs, read(result))
        for item in files:
            to = REPORT / item.relative_to(work)
            if not args.check:
                to.parent.mkdir(exist_ok=True)
                if to.is_symlink() or to.parent.is_symlink():
                    raise ValueError("Unexpected evidence symlink")
                shutil.copyfile(item, to)
            require(sha(to) == sha(item), "Stale gallery entry " + to.name)
        print("Checked", len(files)-1, "unmodified captures")


if __name__ == "__main__":
    main()
