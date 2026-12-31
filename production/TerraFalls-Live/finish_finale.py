from film_encode import *
from collections import Counter
names=sys.argv[1:4]
lengths=[50,35,20]
out=base/'finale'
intro=base/'takes/swarm2/TerraFalls-Acts1-3.mp4'
def check(f,sec):
    v,a=json.loads(subprocess.check_output(['ffprobe','-v','error','-show_streams','-of','json',f]))['streams']
    print(f.name,v['nb_frames'],v['duration'],a['duration'],flush=True)
    assert v['width']==1920 and v['height']==1080 and v['r_frame_rate']=='60/1' and abs(float(a['duration'])-sec)<.001 and abs(float(v['duration'])-sec)<.001
    pts=sorted(map(int,subprocess.check_output(['ffprobe','-v','error','-select_streams','v','-show_entries','packet=pts','-of','csv=p=0',f]).splitlines()))
    assert len(pts)==sec*60 and pts[0]==0 and len(set(b-a for a,b in zip(pts,pts[1:])))==1
def rows(i,k):
    return [r['payload'] for r in log(names[i]) if r['kind']==k]
assert sum(p['IsBattle'] for p in rows(0,'reveal'))==4
assert any(p['breach']>0 for p in rows(0,'scene'))
assert sum(p['kind']=='VelvetResonatorNpc' for p in rows(0,'fall'))>=2
assert any(p['kind']=='OrchardHeartPod' for p in rows(0,'fall'))
assert any(p['RelayCyclesCleared']>0 for p in rows(1,'relay'))
assert any(p['ok'] for p in rows(1,'block')) and any(p['ok'] for p in rows(1,'evade'))
for idx,expected in enumerate([['BrassGunlineSalvoProj','ThunderImpact','OrchardAllyFlameProj','VelvetSunderProj'],['CannonShell','ReaperSweep','Inbound','RefractionSkyLanceProj'],['ColossusSiegeBeam','ColossusPlasmaShell','SupportRocket','Inbound']]):
    tally=Counter(p['kind'] for p in rows(idx,'shot'))
    assert all(tally[key] for key in expected),(idx,tally)
    assert not log(names[idx])[-1]['payload']['gaps']
if '--reuse-mix' not in sys.argv: subprocess.run([sys.executable,'finale_mix.py',*names],check=True)
def package(title):
    return ['-c:v','copy','-c:a','aac','-b:a','256k','-metadata','title=泰拉沦陷 · '+title,'-movflags','+faststart']
films=[]
for act,(name,duration,title) in enumerate(zip(names,lengths,['混沌四神','诸神之战','泰拉沦陷']),4):
    d=job(name)
    film=out/f'TerraFalls-Act{act}.mp4'
    ff('-i',str(d/'silent.mp4'),'-i',str(d/'mix.wav'),*package(title),str(film))
    check(film,duration)
    films.append(film)
for first,total,dest in [(False,105,'TerraFalls-Acts4-6'),(True,173,'TerraFalls')]:
    parts=([(intro,68)] if first else [])+list(zip(films,lengths))
    playlist=out/(dest+'.txt')
    playlist.write_text(''.join(f"file '{f}'\nduration {dur}\n" for f,dur in parts))
    music=['-i',str(out/'mix.wav')]
    mapping=['-map','1:a']
    if first:
        music+=['-i',str(intro),'-filter_complex','[2:a]atrim=end_sample=3264000,asetpts=PTS-STARTPTS[a];[a][1:a]concat=n=2:v=0:a=1[mix]']
        mapping=['-map','[mix]']
    f=out/(dest+'.mp4')
    ff('-f','concat','-safe','0','-i',str(playlist),*music,'-map','0:v:0','-bsf:v','setts=pts=PTS-STARTPTS:dts=DTS-STARTPTS',*mapping,*package('完整宣传片' if first else '第四至六幕'),str(f))
    check(f,total)
os.chdir(out)
ff('-i','TerraFalls-Acts4-6.mp4','-vf','fps=30,scale=704:396:flags=area','-c:v','libx264','-preset','veryfast','-crf','26','-maxrate','1180k','-bufsize','2200k','-c:a','aac','-b:a','112k','-movflags','+faststart','Review.mp4')
ff('-ss','97.20','-i','Review.mp4','-frames:v','1','cover.png')
template=(base/'player.py').read_text()
s=template[:template.index('import json')]+"""marks=[(0,'恐虐'),(12,'纳垢'),(24,'奸奇'),(37,'色孽'),(50,'诸神之战'),(85,'泰拉沦陷')]
"""+template[template.index('nav='):]
Path('player.py').write_text(s.replace('亚空间入侵实机试拍','第四至六幕').replace('00:{int(t):02d}','{int(t)//60:02d}:{int(t)%60:02d}'))
subprocess.run([sys.executable,'player.py'],check=True)
for f in ['TerraFalls.mp4','TerraFalls-Acts4-6.mp4','Review.mp4']:
    ff('-i',f,'-f','null','-')
    print('Decoded',f,flush=True)
