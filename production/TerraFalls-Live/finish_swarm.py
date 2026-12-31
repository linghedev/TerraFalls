"""Master the isolated 25s hive reel and join it to the first two acts."""
from pathlib import Path
import subprocess,os,sys,json,shutil
from collections import Counter
base=Path(__file__).resolve().parent
os.chdir(base)
os.environ['PATH']=str((base/'../../obj/lastplank/bin').resolve())+os.pathsep+os.environ['PATH']
os.environ['LIVE_BASE']=str(base)
name=sys.argv[1]
assert name.startswith('swarm') and name.isalnum()
job=Path(Path(name+'.path').read_text())
out=base/'takes'/name
out.mkdir(exist_ok=True)
raw=job/'shot.rgba'
assert json.loads((job/'result.json').read_text())['passed']
stamps=(job/'frames.txt').read_text().splitlines()
assert stamps[0]=='1920 1080' and list(map(int,stamps[1:]))==list(range(150,1650))
assert raw.stat().st_size==1500*1920*1080*4
events=list(map(json.loads,(job/'events.jsonl').read_text().splitlines()))
assert events[-1]['payload']['gaps']==0
def rows(k):
    return [e['payload'] for e in events if e['kind']==k]
poses=rows('bio')
assert any(p['jet'] and p['y']<-60 for p in poses)
assert any(p['mt'] for p in poses)
boss=next(p['BossIndex'] for p in poses if p['phase']=='Duel')
salvo=[p for p in rows('shot') if p['kind']=='SupportRocket']
assert len(salvo)==6 and all(p['lockId']==boss for p in salvo)
assert len([p for p in rows('hit') if p['kind']=='SupportRocket' and p['whoAmI']==boss and p['dealt']>0])==6
hits=Counter(e['kind'] for e in rows('hit') if e['dealt']>0)
print(hits,flush=True)
assert hits['CannonShell'] and hits['MassDetonation']
shutil.copy(job/'events.jsonl',out)
shutil.copytree('FieldTest',out/'source',dirs_exist_ok=True)
subprocess.run([sys.executable,'swarm_mix.py',name],check=True)
os.chdir(out)
def ff(*args):
    subprocess.run(['ffmpeg','-nostdin','-y','-v','error','-xerror',*args],check=True)
film='TerraFalls-Act3.mp4'
combined='TerraFalls-Acts1-3.mp4'
first='../wrath3/TerraFalls-Acts1-2.mp4'
ff('-f','rawvideo','-pixel_format','rgba','-video_size','1920x1080','-framerate','60','-i',str(raw),'-i',str(job/'swarm.wav'),'-vf','scale=out_color_matrix=bt709,format=yuv420p','-colorspace','bt709','-color_trc','bt709','-color_primaries','bt709','-c:v','libx264','-preset','veryfast','-crf','16','-c:a','aac','-b:a','256k','-metadata','title=泰拉沦陷 · 第三幕 虫巢降临','-movflags','+faststart',film)
print('Master ready',flush=True)
ff('-i',film,'-vf','fps=30,scale=832:468:flags=area','-c:v','libx264','-preset','veryfast','-crf','22','-c:a','aac','-b:a','160k','-movflags','+faststart','Review.mp4')
ff('-ss','7.00','-i','Review.mp4','-frames:v','1','cover.png')
template=(base/'player.py').read_text()
s=template[:template.index('import json')]+"""marks=[(0,'舰群遮天'),(5,'暴君破土'),(10,'喷射反击'),(15,'骑士空降'),(20,'六联锁定')]
"""+template[template.index('nav='):]
Path('player.py').write_text(s.replace('亚空间入侵实机试拍','虫巢降临'))
subprocess.run([sys.executable,'player.py'],check=True)
Path('join.txt').write_text(f"file '{first}'\nduration 43\nfile '{film}'\nduration 25\n")
# Keep the original H.264 frames. Join decoded audio with sample-accurate boundaries.
ff('-f','concat','-safe','0','-i','join.txt','-i',first,'-i',str(job/'swarm.wav'),'-filter_complex','[1:a]atrim=end_sample=2064000,asetpts=PTS-STARTPTS[a];[a][2:a]concat=n=2:v=0:a=1[mix]','-map','0:v:0','-bsf:v','setts=pts=PTS-STARTPTS:dts=DTS-STARTPTS','-map','[mix]','-c:v','copy','-c:a','aac','-b:a','256k','-metadata','title=泰拉沦陷 · 亚空间降临 / 帝皇的武装 / 虫巢降临','-movflags','+faststart',combined)
for f,secs in [(film,25),(combined,68)]:
    probe=json.loads(subprocess.check_output(['ffprobe','-v','error','-show_streams','-of','json',f]))
    v,a=probe['streams']
    assert int(v['nb_frames'])==60*secs and v['r_frame_rate']=='60/1' and abs(float(a['duration'])-secs)<.001
    ff('-i',f,'-f','null','-')
    print(f,v['nb_frames'],a['duration'],flush=True)

