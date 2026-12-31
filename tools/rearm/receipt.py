"""Audit only the art-release scenarios. This report cannot replace the full campaign suite."""
from pathlib import Path
from collections import Counter
from hashlib import sha256
import argparse
import json
import sys
import re

ROOT=Path(__file__).resolve().parents[2]
sys.path.insert(0,str(ROOT/"tools/ascension"))
from library import VERSION, verify_fieldbook
from report import verify_atlas, events, require, read, private, OBJ, MOD, sha
from frontcheck.run import audit_log

GROUPS="AtlasEN World Reload CompactZH Arms Veterans Champions Divine Loadout Collision".split()
DIST=ROOT/"dist"/("v"+VERSION)
FILM=ROOT/"production/TerraFalls-Armada"


def filechecks(folder):
    checked={}
    for line in (folder/"SHA256SUMS").read_text().splitlines():
        want, name = line.split("  ",1)
        require(name==Path(name).name and name not in checked and not (folder/name).is_symlink(),name)
        h=sha256()
        with (folder/name).open('rb')as f:
            for piece in iter(lambda:f.read(1024*1024),b''):h.update(piece)
        require(want==h.hexdigest(),name)
        checked[name]=want
    return checked


def linked(zh,jobs):
    def records(group,event):
        return [e['details']for e in events(jobs[group])if e['name']==event]
    weapons=records('Arms','arms_weapon_dual')+records('Veterans','veterans_weapon_result')
    arms={r.get('gearIndex',r['index']):r for r in weapons}
    require(len(weapons)==110 and sorted(arms)==list(range(110)),'Every registered weapon must have one action result')
    for w in zh['arms']:
        i=w['i']
        r=arms[i]
        require(r.get('displayName',r['name'])==w['label'] and r['baseDamage']==w['damage']
                and r['mana']==w['mana'] and (i<94 or r['name']==w['key']),f'Identity check for {i}')
        require(r['pass'] and r['differences']['dualDistinct'] and
                all(r[m]['used'] and r[m]['proved'] for m in ('lmb','rmb')),f'Weapon actions {i}')
    suits=records('Arms','arms_armor_set')
    require(len(suits)==34 and sorted(r['faction']for r in suits)==list(range(34)),'Armor coverage')
    for r in suits:
        i=r['faction']
        f=zh['factions'][i]
        require(f['i']==i==r['suitDetected'] and r['name']==f['label'] and r['pass'] and
                [r[k]for k in ('helm','body','legs')]==f['gear'] and f['armor']==r['itemDefSum']
                and f['seal']==zh['arms'][i]['label'],f'Armor pieces {i}')
    return dict(weapons=len(arms),distinct_control_pairs=len(weapons),sets=len(suits),equipped_pieces=len(suits)*3)


def check(matrix,partial=False):
    path=private(matrix,'atlas-matrix-')
    data=read(path/'jobs.json')
    digest=sha(DIST/MOD)
    require(digest==data['sha256'],'Unrelated game binary')
    require(set(data['runs'])<=set(GROUPS),'Unexpected case in the visual test run')
    if not partial:
        require(data['fixtures_unchanged'] and data['passed'] and set(data['runs'])==set(GROUPS),'Incomplete suite')
    zh=verify_fieldbook(ROOT/'docs',digest)['zh']
    results={};jobs={};warn=Counter()
    for name,run in data['runs'].items():
        require(run['passed'],name)
        job=jobs[name]=private(OBJ/run['job'],'atlascheck-')
        r=verify_atlas(name,job,digest,data['probe_sha256'],expected_version=VERSION)
        log=audit_log(job/'client.log','client')
        require(log['error_count']==r['log_errors']==0 and log['warning_count']==r['log_warnings'],name+' log drift')
        for line in log['warnings']:
            # Categories only. No private paths, IPs, unfiltered log entries or save names.
            if 'blocking on asset loading' in line: label='synchronous asset load'
            elif '静默捕获异常' in line or 'Silently Caught Exception' in line: label='tML caught exception'
            else: label='other'
            warn[label]+=1
        if name=='Loadout':
            require('relay_discharge' in r,'Missing first relay observation')
        results[name]={k:r[k]for k in ('language','log_errors','log_warnings','stills','check_count','checks')}
    n=sum(q['check_count']for q in results.values())
    coverage=linked(zh,jobs) if {'Arms','Veterans'}<=jobs.keys()else {}
    print(len(results),'isolated cases,',n,'passing checks',coverage,dict(warn))
    if partial:return
    films=read(FILM/'check/verified.json')
    require(films['tmod_sha256']==digest and films['version']==VERSION,'Film identity')
    require(set(films['films'])=={'Encounters','Rally','Saga','Walls','RallyLogo','SagaLogo'},'Missing export')
    accepted=filechecks(FILM/'export')
    for name,v in films['films'].items():
        prefix=name.removesuffix('Logo')+'-Logo' if name.endswith('Logo') else name+'-Armada'
        for track,suffix in [('master','1080p.mp4'),('share','720p.mp4'),('subtitles','zh-Hans.srt')]:
            ref=v[track]
            require(accepted['TerraFalls-'+prefix+'-'+suffix]==ref.get('sha256',ref.get('digest')),name)
    info=dict(version=VERSION,release=filechecks(DIST),scenarios=results,passed_checks=n,
              scope='Isolated macOS single-player sessions with scripted input, controlled progression and combat assistance. No network, cross-mod or natural progression certification.',
              warnings=warn,registry=coverage,render_evidence=films,media=accepted)
    s=json.dumps(info,indent=2,ensure_ascii=False,allow_nan=False)+'\n'
    require(not re.search(r'(/Users/|[A-Z]:\\|/private/|/home/|\.plr\b|[.]twld\b|127[.]0[.]0[.]1)',s),'Unexpected local data')
    out=ROOT/'production/evidence'/('v'+VERSION)
    out.mkdir(exist_ok=True,parents=True)
    (out/'art-checks.json').write_text(s)


if __name__=='__main__':
    cli=argparse.ArgumentParser(description=__doc__)
    cli.add_argument('matrix',type=Path)
    cli.add_argument('--partial',action='store_true',help='Audit completed cases without writing a receipt')
    args=cli.parse_args()
    check(args.matrix,args.partial)
