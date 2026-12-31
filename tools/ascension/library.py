"""Derive the player reference from both localized tML runs on the same binary."""
from __future__ import annotations

import argparse
import json
import hashlib
from collections import Counter
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
ASSETS = Path(__file__).parent / 'release_assets'
VERSION = next(value.strip() for name, _, value in
               (line.partition('=') for line in (ROOT/'Warhammer40kMod/build.txt').read_text(encoding='utf-8').splitlines())
               if name.strip() == 'version')
CATEGORIES = ((0, '势力专武', 'Signature weapons'), (34, '近战', 'Melee'),
              (46, '远程', 'Ranged'), (58, '灵能', 'Psychic'), (70, '召唤', 'Summoning'),
              (82, '重型', 'Heavy'), (94, '经典战役武器', 'Campaign weapons'))


def load_job(job: Path, lang: str):
    def read(name):
        return json.loads((job / name).read_text(encoding="utf-8"))
    data=read("library.json")
    result=read("result.json")
    if not result["pass"] or read('audit.json')['error_count'] or data['lang']!=lang:
        raise ValueError(f'Need passing AtlasCheck results for {lang}')
    actual=hashlib.sha256((job/'save/Mods/Warhammer40kMod.tmod').read_bytes()).hexdigest()
    if actual != read("parameters.json")['Warhammer40kMod.tmod']:
        raise ValueError("Tested mod file has changed")
    return data,actual


def clean(value):
    return str(value).strip().replace("|",r"\|").replace("\r","").replace("\n","<br>")


def table(header, rows):
    def row(seq):
        return '| ' + ' | '.join(clean(x) for x in seq) + ' |'
    return [row(header), row('---' for _ in header), *(row(r) for r in rows), '']


def reference(data, zh):
    lg = 'zh' if zh else 'en'
    def t(z,e):
        return z if zh else e
    target=t('Crafting-zh-Hans','Crafting-en-US')
    arms=data['arms']
    factions=data['factions']
    recipes=data['recipes']
    rosters={a['key']:a['i'] for a in arms}
    lines=[t(f'# 泰拉沦陷 {VERSION} · 势力与武库',f'# Terra Falls {VERSION} · Factions and Arsenal'),'',
           t('[星图入门](Ascension-zh.md) · [合成表](Crafting-zh-Hans.md) · [English](Collection-en.md)',
             '[War Atlas](Ascension-en.md) · [Recipes](Crafting-en-US.md) · [中文](Collection-zh.md)'),'',
           t('## 34 支势力', '## 34 factions'),'',
           t('按 **U**，在「势力」选择目标，前往据点接取任务。星图序号从 1 开始，传送编号从 0 开始。直接用第一列指令即可。完成任务后回到同一位联络人处汇报，达成世界进度要求再开启试炼。',
             'Press **U**, choose Factions, travel to the post and take a mission. Atlas rows start at 1 and post commands start at 0. Use the command in the first column. Return to the same envoy to report back. Trials also require a world milestone.'),'',
           t('等级 I 需要击败任一战役首领或进入困难模式。等级 II 需要击败三位不同的战役首领或一位机械首领。等级 III 需要击败全部六位战役首领或世纪之花。',
             'Tier I needs a campaign commander victory or Hardmode. Tier II needs three different commanders or a mechanical boss. Tier III needs all six commanders or Plantera.'),'']
    lines+=table(t(['据点','势力与联络人','任务','试炼','专武'],['Jump','Faction and envoy','Mission','Trial','Weapon']),
        ((f"`/tf post {f['i']}`",f"**{f['i']+1:02} · {f['label']}**<br>{f['post']}", f['mission'],
          'I'*f['tier']+' · '+f['trial'],f['seal']) for f in factions))
    lines+=[t('## 34 套圣印战甲','## 34 seal sets'),'',
            t('防御为三件白板装备相加。完整套装还提供下列效果。','Defense is the sum of the three unmodified pieces. The final column shows the full set effect.'),'']
    lines+=table(t(['势力','头盔 · 胸甲 · 护腿','防御','套装效果'],['Faction','Head · Body · Legs','Defense','Set effect']),
                 ((f['label'],'<br>'.join(f['gear']),f['armor'],f['set']) for f in factions))
    lines+=[t('## 110 件武器','## 110 weapons'),'',
            t('武器编号从 1 开始，与武库一致。表中伤害为基础值。完整条件、可替换材料与多条路线见[配方表](Crafting-zh-Hans.md)。',
              'Weapon numbers start at 1, matching the Arsenal. Damage is the base value. See [recipes](Crafting-en-US.md) for requirements, substitutions and alternate paths.'),'']
    for index,(start,z,e) in enumerate(CATEGORIES):
        end=CATEGORIES[index+1][0] if index+1<len(CATEGORIES) else len(arms)
        lines+=['### '+t(z,e),'']
        def details(a):
            route=factions[a['i']]['label']+t(' · 试炼',' trial') if a['i']<34 else a['route']
            return [a['i']+1,a['label'],a['damage'],a['controls'],route]
        lines+=table(t(['序号','武器','伤害','用法','获取'],['No.','Weapon','Damage','Controls','Source']),
                     (details(a) for a in arms[start:end]))
    out={'Collection-'+lg:'\n'.join(lines)}
    lines=[t(f'# 泰拉沦陷 {VERSION} · 配方与战利品',f'# Terra Falls {VERSION} · Crafting and loot'),'',
           t('[星图入门](Ascension-zh.md) · [势力和武器](Collection-zh.md) · [战区战利品](Battles-zh.md) · [English](Crafting-en-US.md)',
             '[War Atlas](Ascension-en.md) · [Factions and weapons](Collection-en.md) · [Battle loot](Battles-en.md) · [中文](Crafting-zh-Hans.md)'),'',
           t('共 259 条配方，取自本版实机加载的配方表。同一成品出现多行时，任选一条配方。斜线分隔的材料可以互换。装备的奖励和首次获取条件见下方说明。',
             'These 259 recipes come from the loaded game. Choose one row for items with alternate recipes. A slash separates interchangeable ingredients. See below for first-time rewards and conditions.'),'',
           t('正式通关「亚空间降临」和「虫巢降临」分别掉落守望棱镜和虫巢孢囊迫击炮，每场全队共享一件。誓约战刃需要完成一项军团誓约。势力试炼首次获胜可领取三件套与一件专武，之后在同一世界可单独补造。',
             'The two formal chapters award the Vigil Prism and Brood Mortar respectively, one weapon per party. The Oath Glaive requires an oath victory. The first clear of each faction trial gives three armor pieces and a weapon. Reforge individual pieces in the same world.'),'']
    def cat(r):
        k=r['key']
        if k.startswith(('SealHelm','SealLegs','SealBody')) or rosters.get(k,999)<34: return 3
        if 34<=rosters.get(k,999)<94:return 2
        if k in rosters:return 1
        return 0
    stations={'Workbench':t('工作台','Work Bench'),'Anvil':t('铁砧或铅砧','Iron or Lead Anvil'),'ImperialForge':t('帝国铸造台','Imperial Forge')}
    def cost(r):
        def part(i):
            name=' / '.join(i['members']) if 0 < len(i['members']) <= 6 else i['group'] or i['label']
            return f"{name} ×{i['stack']}"
        return [r['label'],r['stack'],' + '.join(part(i) for i in r['needs']),
                ' + '.join(stations[s] for s in r['stations']) or t('徒手','By hand'),' · '.join(r['when']) or '—']
    for category,titles in enumerate([('生产、护甲、弹药与信物','Production, armor, ammunition and signals'),
            ('经典武器','Campaign weapons'),('锻造武库','Forge weapons'),('试炼装备补造','Trial equipment refits')]):
        group=[r for r in recipes if cat(r)==category]
        if category==0: group.sort(key=lambda r:('Workbench' not in r['stations'],r['key']!='ImperialForgeItem'))
        if category==1 or category==2:group.sort(key=lambda r:rosters[r['key']])
        if category==3:group.sort(key=lambda r:(r['key'][-2:],r['key']))
        lines+=['## '+t(*titles)+' · '+str(len(group)),'']
        lines+=table(t(['成品','数量','材料','制作站','条件'],['Output','Qty','Ingredients','Station','Conditions']),map(cost,group))
    lines+=[(ASSETS/('loot-'+lg+'.md')).read_text(encoding="utf-8")]
    out[target]='\n'.join(lines)
    return out


def fieldbook(zh, en, digest):
    template=(ASSETS/'fieldbook.html').read_text(encoding="utf-8")
    marker="__REGISTRY_JSON__"
    if template.count(marker)!=1:
        raise ValueError("Expected one data block in the fieldbook")
    # JSON is data, never markup. Also match the embedded build to the files at packaging time.
    registry=json.dumps(dict(zh=zh,en=en,sha256=digest),ensure_ascii=False,separators=(",",":"))
    registry=registry.replace('&',r'\u0026').replace('<',r'\u003c').replace('>',r'\u003e')
    return template.replace("__BUILD_VERSION__", VERSION).replace(marker,registry)


def validate_crafting(arms, recipes):
    """Check recipe dependencies, assuming drops, vanilla supplies and unlocks are available."""
    outputs = {r['key'] for r in recipes}
    reward_only = {'VigilPrism', 'BroodMortar'}
    armor = {f'Seal{slot}{i:02}' for i in range(34) for slot in ('Helm', 'Body', 'Legs')}
    if (len(outputs) != 251 or {w['key'] for w in arms} - outputs != reward_only
            or not (armor | {'FieldManual', 'ImperialForgeItem', 'CeramiteBar'}) <= outputs):
        raise ValueError("Missing craftable gear or unexpected chapter weapon recipe")
    paths = []
    for r in recipes:
        needs = {p['key'] for p in r['needs']} & outputs
        if 'ImperialForge' in r['stations']:
            needs.add('ImperialForgeItem')
        for p in r['needs']:
            if p['key'] in ('DemoniteBar', 'ShadowScale', 'IronBar') and len(set(p['members'])) < 2:
                raise ValueError(f"Missing world alternative for {p['key']} in {r['key']}")
        paths.append((r['key'], needs))
    # A second recipe can break a cycle. Unlock an item when any of its routes works.
    reachable = set()
    while reachable != outputs:
        added = {key for key, needs in paths if needs <= reachable} - reachable
        if not added:
            raise ValueError("Blocked crafting chain: " + ", ".join(sorted(outputs - reachable)))
        reachable.update(added)


def validate_registry(doc, lang):
    """Check the relationships that the offline reader uses for navigation."""
    arms, factions, recipes = (doc[name] for name in ('arms', 'factions', 'recipes'))
    if doc['lang'] != lang or (len(arms), len(factions), len(recipes)) != (110, 34, 259):
        raise ValueError("Unexpected registry language or counts")
    for entries in (arms, factions):
        if [row["i"] for row in entries] != list(range(len(entries))):
            raise ValueError("Out-of-order registry indices")
    if len({w['key'] for w in arms}) != len(arms) or len({f['label'] for f in factions}) != len(factions):
        raise ValueError("Duplicate weapon or faction")
    for faction, arm in zip(factions, arms):
        if (faction['seal'] != arm['label'] or len(faction['gear']) != 3
                or not all(faction[k] for k in ('post', 'mission', 'trial', 'set'))):
            raise ValueError("Incomplete faction or broken signature link")
    if any(not (w['label'] and w['controls'] and w['route']) for w in arms):
        raise ValueError("Weapon without controls or acquisition route")
    for recipe in recipes:
        if recipe['disabled'] or recipe['stack'] < 1 or not recipe['needs']:
            raise ValueError("Inactive or empty recipe")
        for part in recipe['needs']:
            if part['stack'] < 1 or (part['group'] and not part['members']):
                raise ValueError("Broken ingredient or alternative group")
    validate_crafting(arms, recipes)


def validate_pair(zh, en):
    validate_registry(zh, "zh-Hans")
    validate_registry(en, "en-US")

    def ids(data):
        return ([(w['key'], w['damage'], w['mana']) for w in data['arms']],
                [(f['tier'], f['armor']) for f in data['factions']],
                Counter((r['key'], r['stack'],
                         tuple((i['key'], i['stack'], len(i['members'])) for i in r['needs']),
                         tuple(r['stations']), len(r['when'])) for r in data['recipes']))
    if ids(zh) != ids(en):
        raise ValueError("Recipe, equipment or tier mismatch between locales")


def verify_fieldbook(docs, digest):
    """All delivered reference files must describe the same set of registrations."""
    book = (docs / "Fieldbook.html").read_text(encoding="utf-8")
    marker = '<script id="registry" type="application/json">'
    if book.count(marker) != 1:
        raise ValueError("Expected one registry in the offline fieldbook")
    registry = json.loads(book.split(marker, 1)[1].split("</script>", 1)[0])
    if registry["sha256"] != digest:
        raise ValueError("The fieldbook describes a different build")
    zh, en = registry['zh'], registry['en']
    validate_pair(zh, en)
    if book != fieldbook(zh, en, digest):
        raise ValueError("Stale fieldbook template or unexpected markup")
    for name, text in {**reference(zh, True), **reference(en, False)}.items():
        if (docs / (name + '.md')).read_text(encoding='utf-8') != text:
            raise ValueError("Stale guide " + name)
    return registry


def main():
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument("zh",type=Path)
    p.add_argument("en",type=Path)
    p.add_argument("--check",action="store_true")
    args=p.parse_args()
    zh,a=load_job(args.zh,'zh-Hans')
    en,b=load_job(args.en,'en-US')
    if a!=b:raise ValueError("Localized exports are from different binaries")
    validate_pair(zh, en)
    for name,body in {**reference(zh,True),**reference(en,False)}.items():
        path=ROOT/'docs'/(name+'.md')
        if 'Mods.Warhammer40kMod.' in body or '{0}' in body:raise ValueError("Localization error in "+name)
        if args.check:
            if path.read_text(encoding='utf-8')!=body:raise ValueError("Stale guide "+name)
        else:path.write_text(body,encoding='utf-8')
        print(name,len(body))
    book=fieldbook(zh,en,a)
    out=ROOT/'docs/Fieldbook.html'
    if 'Mods.Warhammer40kMod.' in book or '__REGISTRY_JSON__' in book:
        raise ValueError("Unresolved fieldbook content")
    if args.check:
        if out.read_text(encoding="utf-8")!=book:raise ValueError("Stale Fieldbook.html")
    else:out.write_text(book,encoding="utf-8")
    print('Fieldbook',len(book))
    print('Verified bilingual registry',a)

if __name__=='__main__':main()
