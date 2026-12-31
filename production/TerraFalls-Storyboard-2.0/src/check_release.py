"""Independent preflight. Verify time spans, artwork, shot URLs, exports and the portable ZIP."""
import csv,hashlib,json,xml.etree.ElementTree as ET,io,re,zipfile,sys
from pathlib import Path
from collections import Counter
base=Path(__file__).resolve().parent.parent
def decode(p): return json.loads((base/p).read_text())
def rows(p):
    with (base/p).open(newline='',encoding='utf-8-sig') as fp:
        it=csv.reader(fp);header=next(it); out=list(it)
        assert all(len(r)==len(header) for r in out)
        return out
m=decode('data/Storyboard.json')
viewer=(base/'index.html').read_text()
assert json.loads(viewer.split('<script type="application/json" id="project">')[1].split('</script>')[0])==m
assert '%%' not in viewer and not any(x in viewer for x in ('<video','<audio','/Users/','file://','<iframe','<object','src="http','fetch('))
source=decode('src/inventory.json')
shots={}
groups=[]
allarts=set()
for k,n,d in zip('MLWBT',[135,90,72,93,50],[180,150,120,180,90]):
    film=m['movies'][k]
    assert len(film['shots'])==n and film['duration']==d
    assert film['shots'][0]['start']==0 and film['shots'][-1]['end']==d*60
    assert film['chapters'][0]['start']==0 and film['chapters'][-1]['end']==d*60
    assert all(a['end']==b['start']for seq in ('chapters','shots')for a,b in zip(film[seq],film[seq][1:]))
    assert all(a['end']<=b['start']for a,b in zip(film['cc'],film['cc'][1:]))
    for j,s in enumerate(film['shots']):
        assert s['id']==f'{k}{j+1:03}' and s['start']<s['end']
        shots[s['id']]=s
        chapter=film['chapters'][s['ch']]
        assert chapter['start']<=s['start'] and s['end']<=chapter['end']
        assert chapter['from']<=j<=chapter['to']
        if s['cc']>=0:
            q=film['cc'][s['cc']]
            assert q['start']<=s['start']<q['end'] and q['end']-q['start']>=72
        if s['mode']=='C':
            assert k=='M'
            if groups and groups[-1][1]==s['start']:groups[-1][1]=s['end']
            else:groups.append([s['start'],s['end']])
            allarts.add('plates/'+s['art']+'.svg')
        if s['layout']:allarts.add('blocking/'+s['id']+'.svg')
        if s['ref']:allarts.add(m['refs'][s['ref']]['src'])
        assert s['id'] in (base/f'docs/{k}-Shots.md').read_text()
assert [[a/60,b/60]for a,b in groups]==[[0,3],[5,15],[29,30],[64,65],[126,127],[160,180]]
for i in allarts:
    p=base/i
    assert p.exists()
    if p.suffix=='.svg':
        doc=ET.parse(p).getroot()
        assert doc.attrib['viewBox']=='0 0 400 225'
        assert not any(tag in p.read_text()for tag in ('<animate','<script','<image'))
    else:assert hashlib.sha256(p.read_bytes()).hexdigest()==source[p.stem]['sha']
assert len(allarts)==423
assert sum(q['end']-q['start']for q in shots.values())==43200
assert sum(s['end']-s['start'] for s in shots.values()if s['mode']=='C')==2160
assert Counter(s['mode']for s in shots.values())=={'C':27,'P':133,'R':280}
assert [x for x in shots if shots[x]['tag']] == [f'L{i:03}' for i in [*range(7,55),*range(69,89)]]
assert all(len(a['shots'])==2 for a in m['fac'])
assert len(m['fac'])==len({a['label']for a in m['fac']})==34
assert len(m['arms'])==110 and sum(bool(a['recipes']) for a in m['arms'])==108
assert len([s for s in shots.values()if 'beats'in s])==48
assert len(set(x[0]for x in m['tour']))==24
assert len(m['groups'])==9
for path,n in [('Shotlist.csv',440),('data/Keyframes.csv',221),('data/Chapters.csv',43),('data/Titles.csv',139),('data/Factions.csv',34),('data/Pickups.csv',133),('data/Stills.csv',253),('data/Arms.csv',110),('data/Cinema.csv',27)]:
    assert len(rows(path))==n,path
assert list(shots)==[r[1]for r in rows('Shotlist.csv')]
release_files={base/'index.html',base/'README.md',base/'Shotlist.csv'}
for p in [base/'README.md',*(base/'docs').glob('*.md')]:
    for link in re.findall(r'\]\(([^)]+)\)',p.read_text()):
        file=(p.parent/link).resolve()
        assert file.is_file() and base in file.parents,(p,file)
        assert file.parts[len(base.parts)] not in ['src','work']
release_files.update(base/x for x in allarts)
release_files.update(x for x in (base/'docs').glob('*.md'))
release_files.update(x for x in (base/'data').glob('*.*')if x.suffix in ('.csv','.json'))
assert all(f.suffix in {'.md','.html','.json','.png','.svg','.csv'} for f in release_files)
assert len(release_files)==423+7+9+3,len(release_files)
print('PASS',len(shots),'shots in 5 timelines,',len(allarts),'reference images, 221 key beats, 139 cards, 43 chapters')
if '--zip' in sys.argv:
    name='TerraFalls-Storyboard-2.0-R01'
    target=base/(name+'.zip')
    with zipfile.ZipFile(target,'w',compression=zipfile.ZIP_DEFLATED,compresslevel=6)as z:
        for f in sorted(release_files):
            z.write(f,name+'/'+f.relative_to(base).as_posix())
    with zipfile.ZipFile(target,'r')as z:
        assert z.testzip() is None and len(z.namelist())==len(release_files)
        assert all(z.read(name+'/'+f.relative_to(base).as_posix())==f.read_bytes() for f in release_files)
    print('PASS ZIP',len(release_files),round(target.stat().st_size/1e6,1),'MB')
