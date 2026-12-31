"""Master the isolated 25s arms reel and join it to the approved first act."""
from pathlib import Path
import subprocess,os,sys,json,shutil
from collections import Counter
base=Path(__file__).resolve().parent
os.chdir(base)
os.environ['PATH']=str((base/'../../obj/lastplank/bin').resolve())+os.pathsep+os.environ['PATH']
os.environ['LIVE_BASE']=str(base)
name=sys.argv[1]
assert name.startswith('wrath') and name.isalnum()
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
arts=[e['payload'] for e in events if e['kind']=='art']
assert len(arts)==4 and all(e['ok'] and e['id']==e['selected'] for e in arts)
for i,(start,stop) in enumerate([(0,300),(300,600),(600,900),(900,1200),(1200,1275),(1275,1350),(1350,1425),(1425,1500)]):
    hits=Counter(e['payload']['kind'] for e in events if e['kind']=='hit' and start<=e['ticks']-150<stop and e['payload']['dealt']>0)
    keys=['ChainswordSlash','MassDetonation','PlasmaBoltProjectile','ThunderImpact','DoctrineLanceProj','DoctrineZoneProj','DoctrineLanceProj','DoctrineShockwaveProj']
    print(start, hits,flush=True)
    assert hits[keys[i]],'Missing contact: '+keys[i]
assert any(e['kind']=='shot' and e['payload']['kind']=='PlasmaBoltProjectile' and e['payload']['mode']==2 for e in events)
shutil.copy(job/'events.jsonl',out)
shutil.copytree('FieldTest',out/'source',dirs_exist_ok=True)
subprocess.run([sys.executable,'wrath_mix.py',name],check=True)
os.chdir(out)
def ff(*args):
    subprocess.run(['ffmpeg','-nostdin','-y','-v','error','-xerror',*args],check=True)
film='TerraFalls-Act2.mp4'
combined='TerraFalls-Acts1-2.mp4'
first='../iron/TerraFalls-Deluge.mp4'
ff('-f','rawvideo','-pixel_format','rgba','-video_size','1920x1080','-framerate','60','-i',str(raw),'-i',str(job/'wrath.wav'),'-vf','scale=out_color_matrix=bt709,format=yuv420p','-colorspace','bt709','-color_trc','bt709','-color_primaries','bt709','-c:v','libx264','-preset','veryfast','-crf','16','-c:a','aac','-b:a','256k','-metadata','title=泰拉沦陷 · 第二幕 帝皇的武装','-movflags','+faststart',film)
print('Master ready',flush=True)
ff('-i',film,'-vf','fps=30,scale=832:468:flags=area','-c:v','libx264','-preset','veryfast','-crf','22','-c:a','aac','-b:a','160k','-movflags','+faststart','Review.mp4')
ff('-ss','24.70','-i','Review.mp4','-frames:v','1','cover.png')
template=(base/'player.py').read_text()
s=template[:template.index('import json')]+"""marks=[(0,'链锯剑'),(5,'爆弹枪'),(10,'等离子枪'),(15,'雷霆锤'),(20,'军团战技')]
"""+template[template.index('nav='):]
Path('player.py').write_text(s.replace('亚空间入侵实机试拍','帝皇的武装'))
subprocess.run([sys.executable,'player.py'],check=True)
Path('join.txt').write_text(f"file '{first}'\nduration 18\nfile '{film}'\nduration 25\n")
# Keep the original H.264 frames. Join decoded audio with sample-accurate boundaries.
ff('-f','concat','-safe','0','-i','join.txt','-i',first,'-i',str(job/'wrath.wav'),'-filter_complex','[1:a]atrim=end_sample=864000,asetpts=PTS-STARTPTS[a];[a][2:a]concat=n=2:v=0:a=1[mix]','-map','0:v:0','-bsf:v','setts=pts=PTS-STARTPTS:dts=DTS-STARTPTS','-map','[mix]','-c:v','copy','-c:a','aac','-b:a','256k','-metadata','title=泰拉沦陷 · 亚空间降临 / 帝皇的武装','-movflags','+faststart',combined)
for f,secs in [(film,25),(combined,43)]:
    probe=json.loads(subprocess.check_output(['ffprobe','-v','error','-show_streams','-of','json',f]))
    v,a=probe['streams']
    assert int(v['nb_frames'])==60*secs and v['r_frame_rate']=='60/1' and abs(float(a['duration'])-secs)<.001
    ff('-i',f,'-f','null','-')
    print(f,v['nb_frames'],a['duration'],flush=True)

