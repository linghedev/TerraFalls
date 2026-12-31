import sys,json,subprocess,os,shutil
from pathlib import Path
os.chdir(Path(__file__).resolve().parent)
os.environ['PATH']=str(Path('../../obj/lastplank/bin').resolve())+os.pathsep+os.environ['PATH']
take=sys.argv[1]
job=Path(Path(take+'.path').read_text().strip())
assert json.loads((job/'result.json').read_text())['passed']
report=[json.loads(r) for r in (job/'events.jsonl').read_text().splitlines()]
f=(job/'frames.txt').read_text().splitlines()
assert f[0]=='1920 1080' and list(map(int,f[1:]))==list(range(330,1410))
assert (job/'shot.rgba').stat().st_size==1920*1080*4*1080
poses=[((r['ticks']-330)//60,len(r['payload']['mobs'])) for r in report if r['kind']=='pose']
print('time and population',poses,flush=True)
print('bolts',sum(r['kind']=='shot' and r['payload']['kind']=='BoltProjectile' for r in report),'hits',sum(r['kind']=='hit' for r in report),flush=True)
assert max(n for t,n in poses)>=60
movement=[r['payload'] for r in report if r['kind']=='blocking']
if movement:
    # The foundry has two occupied decks. All twelve workers must run beyond the camera.
    exits=[r['payload'] for r in report if r['kind']=='leftGate']
    assert len({r['whoAmI'] for r in exits if abs(r['x'])>1056})==12, 'Incomplete evacuation'
    assert all(r['lower']==0 for r in movement if r['T']>=960), 'Workers still in the lower decks'
    for start,end in [(450,552),(570,685)]:
        beat=[r for r in movement if start<=r['Frame']<=end]
        assert max(r['x'] for r in beat)-min(r['x'] for r in beat)>85 and min(r['y'] for r in beat)<-60, 'Missing dodge'
    assert any(r['kind']=='shot' and r['payload']['kind']=='BoltProjectile' and 390<=r['ticks']-330<=435 for r in report), 'Late opening volley'
    from collections import Counter
    hits=Counter(r['payload']['kind'] for r in report if r['kind']=='hit' and r['payload']['dealt']>0)
    print('weapon hits',hits,flush=True)
    assert all(hits[k] for k in ('BoltProjectile','PlasmaBoltProjectile','ChainswordSlash','GreatCleave')), 'Missing weapon contact'
    alarm=[r['ticks']-330 for r in report if r['kind']=='alarm']
    strike=next(r['ticks']-330 for r in report if r['kind']=='fracture' and r['payload']['r'])
    assert sum(t<strike for t in alarm)>=30 and strike<=360
    print('alarm, damage and last worker out',min(alarm),strike, max(r['ticks']-330 for r in report if r['kind']=='leftGate'))
shutil.copyfile(job/'save/Mods/Warhammer40kMod.tmod','Warhammer40kMod.tmod')
shutil.copyfile(job/'events.jsonl','events.jsonl')
subprocess.run([sys.executable,'audio.py',take],check=True)
def ff(*args):subprocess.run(['ffmpeg','-nostdin','-v','error','-y',*args],check=True)
out='TerraFalls-Deluge.mp4'
ff('-f','rawvideo','-pixel_format','rgba','-video_size','1920x1080','-framerate','60','-i',str(job/'shot.rgba'),'-i',str(job/'mix.wav'),'-loop','1','-framerate','60','-t','3','-i','type.png',
   '-filter_complex','[0:v]fade=in:st=0:d=2.15[city];[2:v]format=rgba,fade=in:st=0.12:d=0.52:alpha=1,fade=out:st=2.1:d=0.68:alpha=1[title];[city][title]overlay=0:0:eof_action=pass:format=rgb,scale=out_color_matrix=bt709,format=yuv420p[film]',
   '-map','[film]','-map','1:a','-colorspace','bt709','-color_trc','bt709','-color_primaries','bt709','-c:v','libx264','-preset','veryfast','-crf','16','-c:a','aac','-b:a','256k','-metadata','title=泰拉沦陷 · 亚空间入侵 | 实机试拍','-movflags','+faststart',out)
print('master ready',flush=True)
ff('-i',out,'-vf','fps=30,scale=768:432:flags=area','-c:v','libx264','-preset','veryfast','-crf','23','-c:a','aac','-b:a','144k','-movflags','+faststart','Review.mp4')
ff('-ss','1.93','-i','Review.mp4','-frames:v','1','cover.png')

