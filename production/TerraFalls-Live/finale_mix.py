import glob,soundfile as sf,numpy as np,subprocess
from scipy.signal import resample_poly
from math import gcd
import sys,json,os
from pathlib import Path
root=os.environ.get('LIVE_BASE','.')+'/'
A=root+'../../Warhammer40kMod/'

hz=48000
mix=np.zeros((105*hz,2))
def lay(src,time,vol,offset=0,end=30,pan=0,fi=.004,fo=.055,speed=1):
 path=glob.glob(root+'../TerraFalls-Act1/sound/*'+src+'*.wav')[0] if src in ['d39','2fb'] else root+'../TerraFalls-Trailer/Project/audio/'+src+'.wav' if src in ['Foley','Foundry','Fields','Anvil'] else A+'Assets/Sounds/'+src+'.wav'
 a,r=sf.read(path,always_2d=True)
 a=a[int(offset*r):int(end*r)]
 r=int(speed*r);g=gcd(r,hz)
 if hz!=r:a=resample_poly(a,hz//g,r//g,axis=0)
 if time>=len(mix)/hz:return
 start=int(time*hz);a=a[:len(mix)-start]
 envelope=np.interp(np.arange(len(a)),[0,fi*hz,len(a)-fo*hz,len(a)-1],[0,1,1,0])
 mix[start:start+len(a)]+=vol*a*envelope[:,None]*np.array([min(1,1-pan),min(1,1+pan)])
from film_encode import log,job
names=sys.argv[1:]
assert len(names)==3
music,rate=sf.read(glob.glob("finale/sound/*.wav")[0])
assert music.shape==mix.shape and rate==hz
mix+=music*.90
# First frame of each shot and every impact refer to the game's 60 Hz clock.
def filmfx(s,t,vol=.45,pan=0,speed=1):
 src,start,sync,end={"collapse":("Foundry",21.08,21.645,25.1),"blast":("Foundry",9.05,9.252,10.95),"cannon":("Foundry",6.08,6.23,7.32),"latch":("Foley",8.4,8.755,9.83),"steps":("Foundry",3.1,3.38,4.94),"strike":("Foley",18.53,18.749,19.98),"earth":("Foley",2.65,3.14,3.99),"arc":("Foundry",12.17,12.327,13.43),"jet":("Foundry",15.19,15.34,16.93),"armor":("Foley",20.84,21.227,24.92)}[s]
 lay(src,t-(sync-start)/speed,vol,start,end,pan,speed=speed)
for s,t,v in [('collapse',1.47,.54),('strike',3.02,.61),('armor',5.34,.36),('blast',8.26,.64),('earth',12.36,.56),('collapse',15.12,.52),('arc',24.67,.34),('blast',26.4,.33),('armor',30.19,.34),('arc',33.20,.41),('strike',33.30,.55),('latch',37.61,.41),('strike',39.46,.40),('blast',46.40,.38),('armor',50.37,.51),('arc',52.68,.41),('steps',55.42,.47),('blast',56.06,.54),('jet',60.91,.57),('blast',61.58,.42),('jet',63.6,.31),('strike',65.82,.53),('blast',69.7,.35),('latch',80.77,.49),('armor',81.14,.38),('blast',85.1,.68),('jet',86.4,.42),('steps',90.76,.43),('blast',90.81,.52),('collapse',93.96,.47),('steps',94.92,.60),('collapse',99.67,.47),('blast',101.91,.71),('strike',103.27,.72)]:
 filmfx(s,t,v)
for s,t,v,rate in [('Roar',1.71,.35,.74),('Shield',4.04,.27,.89),('Wave',5.33,.26,.71),('Rift',12.05,.25,.69),('Roar',15.12,.40,.64),('Spit',17.35,.20,.66),('Warp',24.05,.38,.72),('Shield',33.25,.4,.73),('Rift',37.15,.30,.69),('Wave',39.77,.25,.78),('Servo',55.25,.34,.81),('Landing',56.06,.49,.8),('Plane',60.37,.26,.88),('Warp',65.82,.28,.65),('Overload',81.53,.22,.56),('Toll',83.62,.16,.53),('Plane',85,.24,.9),('Missile',89.88,.37,.63),('Landing',94.94,.59,.71),('Toll',103.14,.27,.57)]:
 lay(s,t,v,speed=rate)
last={}
for name,off in zip(names,[0,50,85]):
 for row in log(name):
  evt=row["kind"];p=row["payload"];t=(row['ticks']-150)/60+off
  if t<.01 or 80.3<t<85:continue
  k=p.get("kind","") if type(p)==dict else ""
  def once(tag,span=.16):
   if t<last.get(tag,-10)+span:return False
   last[tag]=t;return True
  pan=max(-.52,min(.52,p.get('x',0)*.001)) if type(p)==dict else 0
  if evt=='shot':
   if k=='BoltProjectile' and once('bolt',.102):lay("Bolt",t,.22 if t<85 else .085,pan=pan,speed=.91+.035*(row['ticks']%6))
   if k=='CannonShell' and once('heavy',.16):filmfx("cannon",t,.39,pan,1.18)
   if k=='PlasmaBoltProjectile' and once('plasma',.17):lay('Gauss',t,.22 if p['mode']!=2 else .41,pan=pan,speed=.85)
   if k in ['ThunderImpact','BrassSkySwordProj']:lay('Hammer',t,.55,pan=pan,speed=.8)
   if k in ['BrassGunlineSalvoProj','ColossusPlasmaShell'] and once("guns",.18):filmfx('cannon',t,.48,pan,.89)
   if k=='ColossusSiegeBeam':filmfx('blast',t,.67);lay('Overload',t,.13)
   if k=='SupportRocket' and once('rockets',.075):lay("Missile",t,.2,pan=pan)
   if k=='Inbound' and p['mode']==13:filmfx("blast",t+2,.62)
   if k in ['RefractionSkyLanceProj','VelvetPulseWaveProj','VelvetOrganPipeProj','ReaperSweep'] and once("arc",.41):lay('Wave',t,.18,pan=pan,speed=.85)
   if k in ['OrchardHazardProj','BrassSlagProj','RefractionMirrorSlashProj'] and once("swing",.35):lay("Rush",t,.145,pan=pan)
   if k=='OrchardAllyFlameProj' and once("flame",.53):lay("Foley",t,.47,15.36,16.58,pan=pan)
  if evt=='hit' and k in ['MassDetonation','SupportPulse','ThunderHammerSwing','PlasmaBoltProjectile','ColossusShockwave'] and once('impact',.153):
   lay('Burst',t,.18 if t<85 else .083,pan=pan,speed=.76+.06*(row['ticks']%7))
  if evt=='fall' and k in ('VelvetResonatorNpc','OrchardHeartPod'):
   filmfx('strike' if 'Velvet' in k else 'blast',t,.59)
   lay('Chitin',t,.34)
  if evt in ['block','evade'] and p['ok']:lay('Shield' if evt=='block' else 'Boost',t,.39)
mix[:300]*=np.linspace(0,1,300)[:,None]
mix[-12500:]*=np.linspace(1,0,12500)[:,None]
mix=.91*np.tanh(mix*1.34)
for name,start,end in zip(names,[0,50,85],[50,85,105]):
 sf.write(job(name)/'mix.wav',mix[start*hz:end*hz],hz,subtype="PCM_24")
sf.write('finale/mix.wav',mix,hz,subtype="PCM_24")
