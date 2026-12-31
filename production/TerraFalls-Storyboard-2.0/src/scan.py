"""Index only stills from the signed-off build. Bytes are copied unchanged."""
from pathlib import Path
import json, hashlib
HERE=Path(__file__).resolve().parent
ROOT=HERE.parents[2]
report=json.loads((ROOT/'production/evidence/v2.0.0/verified.json').read_text())
digest=report['mod_sha256']
paths={}
for suffix in 'abc':
    d=Path((ROOT/f'obj/asc-ship24{suffix}.log').read_text().splitlines()[0])
    jobs=json.loads((d/'jobs.json').read_text())
    assert jobs['sha256']==digest
    for k,j in jobs['runs'].items():
        assert j['passed'] and report['runs'][k]['passed']
        paths[k]=d.parent/j['job']
names={"a":"all","p":"combat","h":"outdoors","o":"oath","w":"wrath","l":"legions","s":"Sites","u":"World","f":"Orders","g":"Growth","i":"Trials","r":"Arms","v":"Veterans","e":"Events","c":"Convoy","b":"Champions","d":"Divine","y":"SurvivalWide","z":"Wide","n":"night","x":"Envoys","q":"Practice"}
result={}
for prefix,k in names.items():
    for no,p in enumerate(sorted(paths[k].glob('**/stills/*.png'))):
        folder=p.parent.parent
        blob=p.read_bytes()
        assert blob.startswith(b'\x89PNG')
        key=prefix+str(no)
        width,height=[int.from_bytes(blob[i:i+4],'big')for i in (16,20)]
        mod=folder/'save/Mods/Warhammer40kMod.tmod'
        if mod.is_file():assert hashlib.sha256(mod.read_bytes()).hexdigest()==digest
        log=folder/'events.jsonl'
        tick=None
        if log.exists():
            for r in map(json.loads,log.open()):
                if r.get('name')=='still' and r.get('details',{}).get('name')==p.stem:tick=r['Tick']
                if r.get('kind')=='still' and r.get('payload',{}).get('name')==p.stem:tick=r['tick']
        result[key]=dict(file=p.name,group=k,w=width,h=height,tick=tick,path=p.relative_to(ROOT).as_posix(),sha=hashlib.sha256(blob).hexdigest())
(HERE/'inventory.json').write_text(json.dumps(result,ensure_ascii=False,indent=2))
print(len(result),'indexed,',sum(1 for a in result.values() if a['tick'] is not None),'with timing')
