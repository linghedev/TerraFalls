"""Score, foley, game event sync and stereo mix. This pass never uses audio on the picture tracks."""
from functools import lru_cache
from pathlib import Path
import numpy as np
import soundfile as sf
from scipy.signal import resample_poly,butter,sosfilt
from scipy.ndimage import maximum_filter1d,uniform_filter1d
from sequence import shots,duration,frame
from events import events
from math import gcd
import json
R=48000;L=R*duration
def sample(t):return round(t*R)
def db(v):return 10.**(v/20.)
@lru_cache(None)
def read(k):
    if k in ('score','foley','night'):
        path=next(Path('sound').glob('music-'+dict(score='96',foley='36',night='29')[k]+'s-*.wav'))
    elif k in ('Fields','Foley','Foundry'):
        path=Path('../../TerraFalls-Trailer/Project/audio')/(k+'.wav')
    else:
        path=Path('../../../Warhammer40kMod/Assets/Sounds')/(k+'.wav')
    x,sr=sf.read(path,always_2d=True,dtype='float32')
    if R!=sr:
        g=gcd(R,sr);x=resample_poly(x,R//g,sr//g,axis=0)
    return x
# Source ranges and impact marks in seconds. Perspectives derived from separate recordings.
regions={
 'clock':('foley',.001,.03,.795),'tock':('foley',1.006,1.03,1.68),'bell':('foley',3.79,4.065,9.53),
 'boots':('foley',12.97,13.02,16.38),'bolt':('foley',17.46,17.58,18.64),
 'crash':('foley',23.58,23.96,26.98),'slab':('foley',28.68,29,32.15),
 'rain':('night',.02,.02,8.40),'shatter':('night',8.24,8.45,14.42),
 'beast':('night',14.39,14.59,17.51),'flock':('night',17.51,17.92,20.51),
 'battlefield':('night',20.57,20.7,28.95),
 'timber':('Foley',.12,.356,1.18),'earth':('Foley',2.65,3.14,3.99),
 'wood':('Foley',5.45,5.657,6.54),'ratchet':('Foley',8.4,8.755,9.98),
 'gear':('Foley',11.48,11.708,14.55),'sparks':('Foley',15.10,15.59,16.79),
 'steel':('Foley',18.53,18.749,19.98),'weight':('Foley',20.84,21.227,24.92),
 'salvo':('Foundry',.04,.226,2.20),'step':('Foundry',3.1,3.38,4.94),
 'gun':('Foundry',6.08,6.23,8.35),'burst':('Foundry',9.05,9.252,10.96),
 'arc':('Foundry',12.17,12.327,13.43),'jet':('Foundry',15.19,15.34,16.93),
 'swing':('Foundry',18.14,18.75,20.15),'fall':('Foundry',21.08,21.645,26.8),
 'far':('Fields',10.15,13.89,19.38),'flicker':('Fields',20.31,20.31,27.88)}
fx=np.zeros((L,2),np.float32); score=read("score").copy();assert len(score)==L
record=[]
def at(k,t,gain=-9,pan=0,rate=1,span=None,tail=.08,front=.003,low=None,reverse=False,room=0):
    key,start,mark,end=regions.get(k,(k,0,0,50))
    x=read(key)[sample(start):sample(end)]
    if reverse:
        x=x[::-1];mark=len(x)/R-(mark-start);start=0
    hop=round(100*rate)
    if hop!=100:x=resample_poly(x,100,hop,axis=0)
    off=(mark-start)/rate
    if span!=None:x=x[:sample(span+off)]
    where=sample(t-off)
    if low:x=sosfilt(butter(2,low,fs=R,output='sos'),x,axis=0).astype(np.float32)
    if where<0:x=x[-where:];where=0
    if where>=L:return
    x=x[:L-where]
    if not len(x):return
    mid=len(x)//2
    env=np.interp(np.arange(len(x)),[0,min(mid,sample(front)),max(mid,len(x)-sample(tail)),len(x)-1],[0.,1.,1.,0.]).astype('float32')
    y=x*(env*db(gain))[:,None]*np.array([1-max(0,pan),1+min(0,pan)],'float32')
    fx[where:where+len(y)]+=y
    if room:
        for j,(dt,frac) in enumerate(((.081,.20),(.158,.13),(.221,.092),(.31,.063))):
            pos=where+int(dt*R)
            if pos>=L:break
            fx[pos:pos+len(y)]+=y[:L-pos,::(-1 if j%2==0 else 1)]*(frac*room)
    record.append((round(t,4),k,gain,rate))
def up(t,k='fall',gain=-13,rate=1,pan=0,sec=1.1):
    # A reversed tail, ending just before the real attack, into a cut.
    key,a,m,b=regions[k]
    sound=read(key)[sample(m+.04):sample(min(b,m+sec*rate+.04))]
    sound=resample_poly(sound[::-1],100,round(100*rate),axis=0)
    n=len(sound)
    env=np.linspace(0,1,n,dtype=np.float32)**.65
    env[-700:]*=np.linspace(1.,0.,700)
    i=sample(t)
    fx[i-n:i]+=sound*env[:,None]*db(gain)*np.array([1-max(0,pan),1+min(0,pan)],'float32')
# A painter on a late shift. No underlying trailer music from the earlier footage.
at('rain',.01,1.9,.02,1,span=7.8,front=.37,tail=1.5)
at('flicker',.11,-1,-.35,1.1,span=3.9,front=.45,tail=1.2)
for j in range(6):at('clock' if j%2==0 else 'tock',.27+.957*j,4.3-j*.51,.06,.94 if j%2 else .96)
at('wood',1.986,-18,.08,1.27,room=.45)
at('gear',2.10,-19,-.23,1.1,span=1.73,tail=.38)
at('steel',2.91,-19,.29,.79,room=.65)
at('bell',3.46,-12,.04,.88,span=3.27,tail=.66)
at('Plane',3.45,-23,-.32,1.22,low=3400)
at('Plane',3.76,-23,.36,1.05,low=4300)
at('far',5.23,-8,.16,1.1,span=2)
up(5.697,'weight',-12,1.01,sec=.73)
# The invasion pushes across the stereo field. Drop the chaos behind the visor.
at('fall',5.70,-2.6,.0,.79,span=2.52,tail=.65)
at('Rift',5.68,-14,-.12,.73)
at('Alarm',6.52,-21,-.42,.75,room=.8)
at('boots',6.595,-14,.25,1.29,room=.55,span=1.43,tail=.32)
at('Alarm',7.37,-23,.53,.75)
at('shatter',7.738,-4,-.06,1.07,span=4.28,tail=1.12)
at('crash',7.737,-5,-.29,.99)
at('burst',8.32,-3.3,.23,1.13,room=.36)
at('steel',8.94,-9,-.34,.75,room=.74)
at('burst',8.996,-7,-.4,.96)
at('flock',9.53,-11,.16,.82,span=2.05,tail=.42)
at('beast',9.275,-8,-.11,.78,span=2.36,tail=.56)
at('Rift',10.04,-15,-.28,.91,span=1.56,tail=.43)
up(11.159,'swing',-14,.85)
at('Step',11.26,-20,-.17,1.07)
at('Step',11.54,-22,.18,.92)
at('Step',11.78,-22,.11,.96)
at('ratchet',11.968,-4,-.16,1.21)
at('wood',11.997,-12,-.08,1.13)
at('Servo',12.205,-11,.18,1.13)
at('steel',12.255,-10,.13,1.36,span=.48)
at('bolt',12.358,-5,-.06,.96,span=.71,room=.3)
at('steel',12.545,-12,.12,1.44,span=.25,low=5600)
at('sparks',12.71,-10,.18,1.2,span=.44,tail=.20)
up(13.862,'burst',-11,1.15,sec=.39)
# The four weapon swaps and four arts are anchored by the in-engine ticks.
at('slab',13.884,-5.1,.02,1.17,span=1.09,tail=.30)
at('jet',13.92,-5.4,.13,1.10)
at('fall',15.376,-8,.07,1.33,span=1.45,tail=.55)
at('swing',17.078,-7.4,-.03,1.24,span=.65)
at('gear',17.089,-10,-.08,1.39,span=1.23)
at('gun',18.697,-8.3,.17,1.30,span=.88,tail=.15)
at('arc',20.328,-8.9,-.18,.76,span=.95)
at('arc',21.461,-6.4,.14,1.19)
at('steel',22.91,-8,.12,.93,room=.63)
at('crash',24.97,-8.5,-.08,1.15,span=.9)
at('arc',25.79,-8,-.28,1.38)
at('burst',26.655,-8,.17,1.01)
at('gun',27.70,-12,-.12,1.20,span=.68)
at('Boost',28.889,-14,.07,.71)
at('weight',29.606,-7,.04,1.35,span=.81)
# Incoming cue: do not start another unrelated score at the cut.
up(30.05,'fall',-10,.71,sec=1.31)
at('beast',30.051,-8.1,-.08,.66,span=3.43,tail=.67)
at('step',30.09,-5,.11,.70)
at('flock',31.56,-18,.55,.91,span=2.32,tail=.41)
for i in range(7):
    at('Spit',31.15+i*.30,-23,-.41 if i%2 else .46,.82+i*.04)
at('earth',32.51,-14,-.16,.8)
at('crash',33.68,-3.6,.15,.96)
at('Roar',33.72,-16.1,.08,.65)
at('jet',35.534,-9.5,-.1,1.09)
at('Boost',35.63,-14,-.26,.82)
at('swing',36.816,-9.1,.25,1.35,span=.49)
at('burst',36.91,-10,.08,.93,span=.66)
at('Rush',37.33,-16,.2,.69)
up(38.016,'crash',-12,1.0,sec=.58)
at('slab',38.043,-5.2,-.09,.86)
at('Landing',38.047,-12,-.19,.77,room=.43)
at('Servo',40.117,-14,.18,.88)
at('Lock',41.55,-18,-.36,.91)
at('Lock',42.17,-17,.28,1.09)
at('bolt',42.78,-9,-.26,.75)
at('Missile',43.39,-10,.16,.65)
at('burst',43.98,-4,-.16,1.12)
at('crash',44.296,-6,.2,.91)
at('fall',44.77,-4,0,.72,span=2.89,tail=1.04)

# The aperture has the same scale as the preceding explosion.
at('bell',45.043,-11,0,.68,span=4.07,tail=.78)
at('Rift',45.287,-22,.2,.78,span=2.68)
at('Servo',46.445,-19,-.15,.72)
at('weight',47.046,-12,.08,1.12,span=1.29,tail=.65)
up(48.815,'swing',-5,.72,sec=.68)
at('slab',48.838,-5,-.13,1.10,span=1.13,tail=.36)
at('Roar',49.142,-14,.21,.73)
at('Servo',50.03,-11,-.11,.87)
at('swing',50.929,-10,.12,1.21)
at('crash',51.57,-9,-.08,1.15,span=1.22,tail=.53)
at('steel',52.768,-10,.1,1.05)
at('Rift',52.843,-17,-.11,1.15)
at('swing',53.36,-9,.21,1.36)
at('Spit',54.41,-14,-.24,.78)
at('arc',54.89,-12,.34,1.08)
at('burst',55.38,-8,-.18,.84)
at('sparks',56.135,-10,.18,1.11)
at('Sonic',56.744,-18,.23,.72)
at('Wave',57.331,-23,-.13,1.11)
at('Shield',58.435,-14,-.26,.79)
at('Toll',58.67,-18,.12,1.38)
up(60.529,'swing',-10,.82,sec=.53)
at('steel',60.552,-8.7,.08,.71,room=.72)
at('Shield',61.458,-18,.13,.81)
at('arc',62.899,-8.4,-.21,1.02)
at('arc',63.202,-11.5,.18,1.32)
at('Rush',63.85,-15.5,.33,1.18)
at('swing',64.5,-12,-.23,1.23)
at('Rush',65.7,-15,.15,.75)
at('steel',66.07,-10.3,.09,.94,room=.55)
# A signal is open. Hold at the sight, then cut to the last person still inside.
at('swing',67.237,-12,.04,1.12,span=.94)
at('Lock',68.028,-19,.17,.94)
at('Lock',68.373,-20,.02,1.02)
at('Lock',68.67,-21,-.14,1.13)
at('Overload',68.173,-20,.05,.63,span=.71,tail=.13)
at('far',69.045,-10,-.02,.74,span=2.39,tail=1.34,front=2.43)
at('flicker',69.11,1.3,-.53,1.02,span=4.98,front=.47,tail=1.23)
at('rain',68.971,-6.95,.08,.88,span=4.88,low=2300,front=.41,tail=1.16)
for j in range(11):
    at('Step',69.157+j*.221,-27.8+j*.26,-.53+.105*j,.91 if j%2 else 1.04,low=2600,room=.36)
at('gear',71.731,-17,.34,1.55,span=.536,low=3800,front=.042,tail=.09)
at('wood',72.251,-8,.25,.91,room=.37)
at('weight',72.266,-9,.27,1.18,span=.83,tail=.38,low=2400)
at('Blink',72.32,-24,.33,1.22)
at('clock',73.298,7,.16,.99,span=.31)
at('bolt',73.863,-8,-.02,.90,span=.68,room=.68)
at('steel',74.368,-15,.08,1.25,span=.37,low=5100,room=.36)
up(75.119,'crash',-7,1.08,sec=.557)
# Payment in full. Shatter the core, then preserve a single orange skyline.
at('slab',75.312,-4.4,.04,.82)
at('arc',75.305,-5.2,.01,.78)
at('burst',75.31,-7,-.35,.85)
at('Shield',75.69,-14,.29,.73)
at('Chitin',76.065,-12,-.16,.8)
at('steel',76.674,-9,-.16,1.22)
at('fall',76.99,-6.5,.07,1.09,span=2.05,tail=.49)
at('sparks',77.022,-5,.25,1.43)
at('battlefield',77.283,-14,.06,.91,span=8.78,front=.65,tail=1.2)
at('step',77.711,-6,-.28,1.12)
at('burst',78.201,-9,.22,1.04)
at('Plane',78.723,-18,-.09,.93)
at('salvo',79.601,-10,-.14,1.18,span=1.11)
at('burst',80.176,-9,.27,1.03)
at('gun',80.672,-12,-.25,1.24)
at('burst',81.576,-7,.22,.89)
at('steel',82.461,-9,.13,.86)
at('gun',82.607,-9,-.1,1.12)
at('crash',83.333,-8,.21,1.33)
at('Servo',83.851,-15,-.2,.71)
up(84.525,'weight',-11,.96,-.17,.78)
at('slab',84.523,-4.6,-.175,.88,span=1.53)
at('Landing',84.53,-10,-.23,.69)
at('battlefield',84.813,-13.3,.15,1.02,span=6.42,front=.63,tail=1.11)
at('burst',86.26,-2.5,.15,.95)
at('arc',86.31,-4.5,.02,.59)
at('crash',86.706,-7.4,.25,1.19)
at('fall',87.36,-7.3,-.18,1.24,span=2.04,tail=.6)
at('Plane',87.935,-16,.227,.79)
at('arc',89.209,-9,.062,.73)
at('burst',89.213,-4.25,.36,1.25)
at('weight',90.41,-8,.07,1.14,span=1.76,tail=.72)
at('shatter',90.659,-6,-.01,1.26,span=.785,tail=.21)
at('crash',90.776,-4.4,0,.81,span=1.3,tail=.32)
at('slab',91.46,-3.4,.025,.72,room=.61)
at('steel',91.549,-12,-.09,.67,room=.96)
at('bell',91.721,-14.5,.02,.66,span=4.17,tail=1.0)
at('flicker',91.679,2.1,-.14,1.03,span=4.18,front=.43,tail=1.05)
at('tock',94.61,4.1,-.01,.95,room=.64)

# Every trigger below follows the event timestamp through the speed changes.
from sequence import onscreen
effects={
 'BoltProjectile':('Bolt',.136,-13,1.06),
 'MassDetonation':('Burst',.236,-19.6,.91),
 'CannonShell':('gun',.22,-11.3,1.20),
 'PlasmaBoltProjectile':('Gauss',.168,-14,.87),
 'ThunderImpact':('Hammer',.20,-9.9,.82),
 'BrassGunlineSalvoProj':('gun',.19,-9.4,.87),
 'ColossusPlasmaShell':('gun',.33,-14,.85),
 'ColossusSiegeBeam':('Overload',.68,-14,.84),
 'VelvetTraceProj':('Sonic',.25,-19,.83),
 'VelvetPulseWaveProj':('Wave',.21,-19,1.1),
 'RefractionSkyLanceProj':('Las',.23,-17,.82),
 'RefractionMirrorSlashProj':('Rush',.32,-19,1.2),
 'SupportRocket':('Missile',.16,-16,1.02),
 'ReaperSweep':('Wave',.33,-15,.88),
 'GaussBeamProjectile':('Las',.25,-14,.76),
 'ThrusterDashWake':('Boost',.33,-16.5,.92),
 'OrchardAllyFlameProj':('sparks',.28,-10,1.21),
 'OrchardHazardProj':('Spit',.37,-19,.83),
 'BrassDeflectableProj':('Strike',.24,-14,.89),
 'ChainswordSawProjectile':('Saw',.45,-15,.8),
 'ChainswordSlash':('Cleave',.28,-14,.94),
 'DoctrineLanceProj':('Strike',.25,-15,1.23),
 'DoctrineShockwaveProj':('Hammer',.24,-12,.74),
 'DoctrineZoneProj':('Melta',.62,-16,.98),
 'WarpFlameProjectile':('Warp',.57,-24,.98),
 'ChaosBoltProjectile':('Las',.45,-24,1.16)}
last={}
def sync(t,e,k,p):
    if t<13.8 or (68.85<=t<75.285) or t>=91.14:return
    pan=max(-.38,min(.38,p.get('x',0)*.00105))
    if e=='shot' and k in effects:
        clip,interval,gain,speed=effects[k]
        if t<last.get(clip,-4)+interval:return
        last[clip]=t
        speed+=(frame(t)%7-3)*.018
        if k=='BoltProjectile' and t<20.1:gain+=3.7
        elif k=='PlasmaBoltProjectile' and t<23:gain+=3.4
        if k=='PlasmaBoltProjectile' and t>49:gain-=6.4
        if k=='GaussBeamProjectile':gain-=1.5
        if t>76:gain-=4 if clip not in ('gun','Overload') else .95
        if k=='CannonShell' and t<42:gain+=1.2
        at(clip,t,gain,pan,speed,span=.8 if clip=='gun' else .68,tail=.145)
    if e=='fall' and k in ('VelvetResonatorNpc','OrchardHeartPod'):
        if 'Velvet' in k:at('steel',t,-8.7,pan,1.22,room=.72)
        at('Chitin',t,-11.2,pan,.97)
    if e in ['block','evade'] and p['ok']:at('Shield' if e=='block' else 'Boost',t,-10,pan,1.05)
for s in shots:
    if s.caption=='Ignition':
        for r in map(json.loads,Path('work/Suit.jsonl').read_text().splitlines()):
            i=r['ticks']-150
            if s.inpt<=i<s.outpt and r['kind']=='shot':
                sync(s.stamp(i),'shot',r['payload']['kind'],r['payload'])
for s,t,e,k,p in onscreen():sync(t,e,k,p)
def sweep(x,marks):
    times,levels=zip(*marks)
    x*=np.interp(np.arange(L),np.array(times)*R,db(np.array(levels)))[:,None].astype('float32')
def filt(x,hz):return sosfilt(butter(2,hz,btype='high',fs=R,output='sos'),x,axis=0).astype('float32')
# Keep the frequency and dynamic range of the instruments intact. Effects recede under the main hook.
sweep(score,[(0,6.7),(4,5.4),(5.66,-.8),(10.84,-.8),(11.27,-2.1),(12.78,-1.5),(13.82,.6),(16.3,.1),(20.3,.4),(28.2,.6),
    (30.1,-1.45),(33.08,-.8),(40,.27),(41.9,.7),(44.9,-1.1),(45.67,.72),(48.59,.1),(48.85,-.75),(56.4,.05),
    (62.4,-.35),(68.73,-.4),(69.25,4.1),(72.5,4.2),(73.42,0),(75.16,-.6),(75.315,-1.14),(77.16,-.68),
    (80.2,-.5),(83.1,-.71),(89.84,-.67),(91.46,-.4),(93.4,1.38),(96,0)])
sweep(fx,[(0,-1),(5.15,-1.1),(5.7,-2),(9.3,-1.7),(11.5,.6),(13.85,-1.5),(17.1,0),(18.5,-.2),(24.6,-.37),(29.77,-.45),
    (33.01,-1.3),(37.22,.05),(42,-.9),(44.39,-1.95),(46.2,-.24),(48.85,-.92),(53,-1),(56.34,-.6),(64.85,0),(68.65,-2),
    (69.14,-3.1),(71.5,-2.5),(72.1,-1.5),(74,0),(75.312,-2.35),(78,-2.4),(84.36,-1.63),(85.25,-2.42),(90.82,-1.8),(91.4,-1.4),(92.1,.66)])
fx=filt(fx,32)
# Master gain before the safety limiter. Linked L/R trajectories preserve stereo imaging.
x=filt(score+np.tanh(fx*1.035),22)
x[:650]*=np.linspace(0,1,650)[:,None]
x[-19200:]*=np.linspace(1,0,19200)[:,None]
def finish(x,gain):
    x=x*db(gain)
    window=round(R*.013)
    peak=maximum_filter1d(np.abs(x).max(axis=-1),2*window+1,mode='nearest')
    peak=np.maximum(peak,maximum_filter1d(peak,2*R//24+1,origin=R//24)*.872)
    red=np.minimum(1.,.824/np.maximum(peak,1e-4))
    red=uniform_filter1d(red,size=window*2-1)
    x*=red[:,None]
    print('peak',np.abs(x).max(),'seconds at >1dB reduction',(red<.89125).sum()/R,'at >3dB',(red<.708).sum()/R,flush=True)
    return x
if __name__=='__main__':
    import sys
    gain=float(sys.argv[1]) if len(sys.argv)>1 else .95
    y=finish(x,gain)
    def rms(z):return round(10*np.log10(1.e-10+np.mean(z*z)),1)
    for t,u in zip([0,5.7,11.1,13.88,20.08,30,37,45.48,48.85,56.6,63,69,72.4,73.3,75.315,78.1,84.52,91.46],
                   [5.7,11.1,13.88,20.08,30,37,45.48,48.85,56.6,63,69,72.4,73.3,75.315,78.1,84.52,91.46,96]):
        print('%5.2f'%t,*[rms(data[sample(t):sample(u)]) for data in (score,fx,y)])
    print(len(record),'cues')
    Path('work/cues.json').write_text(json.dumps(sorted(record),indent=1))
    sf.write('work/mix.wav',y,R,subtype='PCM_24')

