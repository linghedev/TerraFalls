"""Check frame continuity, sound sync, ground clearance and screen credits."""
from collections import defaultdict
import json,subprocess as sp,sys,re
from finish import *
from sequence import shots,onscreen
def frames(path):
    data=sp.check_output(['ffprobe','-v','error','-select_streams','v:0','-show_entries','packet=pts','-of','csv=p=0',path])
    pts=sorted(int(line) for line in data.splitlines() if line.strip())
    assert pts[0]==0 and len({b-a for a,b in zip(pts,pts[1:])})==1 and pts[-1]>0
    return len(pts)
def sample(path):
    p=sp.run(['ffmpeg','-hide_banner','-nostats','-xerror','-threads','5','-i',path,'-map','0:v','-map','0:a','-af','ebur128=peak=true','-f','null','-'],
                 stdout=sp.DEVNULL,stderr=sp.PIPE,text=True,check=True)
    tail=p.stderr.split('Summary:')[-1]
    return {k:float(re.search(k+r':\s+(-?[0-9.]+)',tail).group(1))for k in ['I','LRA','Peak']}
def log(n):
    return [json.loads(row) for row in Path('work',n+'.jsonl').read_text().splitlines()]
report={'captures':{},'clearance':{},'films':{}}
table=defaultdict(list)
for key in ['Home','Passage','Suit','Gate','Brood','Pantheon','Siege']:
    data=log(key)
    end=data[-1]['payload']
    assert data[-1]['kind']=='end' and end['gaps']==0
    assert frames('work/'+key+'.mp4')==end['captured']==end['previous']-149
    report['captures'][key]=end
    for r in data:
        if r['kind']!='clearance':continue
        p=r['payload']
        assert 0<=p['Frame']<end['captured']
        assert not p['embedded'] and p['floor']>=0 and p['margin']>=0,p
        table[p['boss']].append(p)
assert set(table)=={'HiveTyrant','BrassAvatar','OrchardColossus','RefractionAvatar','VelvetCantorNpc','NecronOverlord'}
for k,ps in table.items():
    report['clearance'][k]=dict(n=len(ps),minimumHitboxGap=min(p['floor']for p in ps),minimumArtGap=min(p['margin']for p in ps),embedded=sum(p['embedded'] for p in ps))
print('Clearance samples',sum(len(ps) for ps in table.values()),flush=True)
assert len([r for r in log('Gate')if r['kind']=='gate' and r['payload']['escaped']==12])==1
assert any(r['kind']=='shatter'and r['payload']['coreHit']==2123 for r in log('Siege'))
assert any(r['kind']=='relay'and r['payload']['RelayCyclesCleared']>0 for r in log('Siege'))
assert [p['id'] for s,t,e,k,p in onscreen() if e=='art'and p['ok']]==['WhiteScars','Salamanders','Ultramarines','BloodAngels']
assert {'OrchardHeartPod','VelvetResonatorNpc'}=={k for s,t,e,k,p in onscreen()if e=='fall'}
assert all(s.src!='F' or s.outpt<=2580 or s.inpt>=9180 for s in shots)
assert all(a.last==b.first and a.span>0 for a,b in zip(shots,shots[1:]))
assert shots[0].first==0 and shots[-1].last==5760
def audio_id(p):
    return sp.check_output(['ffmpeg','-v','error','-i',p,'-map','0:a:0','-c','copy','-f','hash','-']).decode().strip()
def quantify(path,width,rate,sec):
    check(path,width,rate,sec)
    assert frames(path)==sec*rate
    audio=sample(path)
    if sec==96:assert -15.5<audio['I']<-12.5 and audio['Peak']<-.4, audio
    print('Decoded',path,audio,flush=True)
    report['films'][path]=dict(width=width,fps=rate,seconds=sec,frames=sec*rate,loudness=audio)
if __name__=='__main__':
    opts=set(sys.argv[1:])
    if 'trailer' not in opts:
        p='TerraFalls-Original-Fixed.mp4'
        assert audio_id(p)==audio_id('../finale/TerraFalls.mp4')
        quantify(p,1920,60,173)
    if 'archive' not in opts:
        for path,w,r in [(master,1920,60),(share,1280,30),('Review.mp4',768,30)]:quantify(path,w,r,96)
    Path('work/verified'+('' if not opts else '-'+sys.argv[1])+'.json').write_text(json.dumps(report,indent=2)+'\n')

