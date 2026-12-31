import glob,soundfile as sf,numpy as np,subprocess
from scipy.signal import resample_poly
from math import gcd
import sys,json,os
from pathlib import Path
root=os.environ.get('LIVE_BASE','.')+'/'
A=root+'../../Warhammer40kMod/'
job=Path(Path(sys.argv[1]+'.path').read_text())
events=[json.loads(line) for line in (job/'events.jsonl').read_text().splitlines()]

hz=48000
mix=np.zeros((18*hz,2))
def lay(src,time,vol,offset=0,end=30,pan=0,fi=.004,fo=.055,speed=1):
 path=glob.glob(root+'../TerraFalls-Act1/sound/*'+src+'*.wav')[0] if src in ['d39','2fb'] else root+'../TerraFalls-Trailer/Project/audio/'+src+'.wav' if src in ['Foley','Foundry','Fields'] else A+'Assets/Sounds/'+src+'.wav'
 a,r=sf.read(path,always_2d=True)
 a=a[int(offset*r):int(end*r)]
 r=int(speed*r);g=gcd(r,hz)
 if hz!=r:a=resample_poly(a,hz//g,r//g,axis=0)
 if time>=len(mix)/hz:return
 start=int(time*hz);a=a[:len(mix)-start]
 envelope=np.interp(np.arange(len(a)),[0,fi*hz,len(a)-fo*hz,len(a)-1],[0,1,1,0])
 mix[start:start+len(a)]+=vol*a*envelope[:,None]*np.array([min(1,1-pan),min(1,1+pan)])
# The title toll dies away into factory noise. The air raid starts on the lunar slit.
lay('2fb',0,1.76,3.14,7.78,fi=.35,fo=.48)
lay('Toll',.16,.39,speed=.72)
lay('Foundry',.19,.29,15.19,16.93,speed=.71)
lay('Foley',1.35,.25,18.53,19.96,pan=-.28)
lay('Plane',2.36,.27,pan=-.17,speed=.92)
lay('Foley',2.98,.26,8.4,9.98,pan=.2)
lay('d39',4.08,.83,11.39,17.8,fi=.31,fo=.13)
lay('d39',10.65,.68,17.7,25,fi=.05,fo=.22)
lay('2fb',5.76,.5,13.09,17.03,fo=.4)
lay('Foundry',6.61,.34,21.08,26.8,pan=-.3)
lay('2fb',10.75,.6,18.1,19.71,fo=.12)
for i in range(4):
 lay('Foundry',4.28+i*.26,.32,3.1,4.94,pan=(-1)**i*.59,speed=.88+i*.11)
for a,b,c,d in [('Rift',4.16,.38,0),('Alarm',4.34,.23,-.36),('Roar',4.73,.32,0),('Lock',5.42,.13,-.29),
                ('Warp',5.71,.27,-.35),('Strike',5.79,.47,-.32),('Toll',6.64,.52,-.27),('Landing',6.66,.42,-.15),('Rift',8.2,.24,.15),
                ('Boost',4.98,.24,.17),('Boost',6.98,.36,.18),('Boost',9.02,.25,.05),
                ('Boost',11.08,.4,.25),('Boost',13.54,.3,.15),('Boost',15.47,.32,.08),('Boost',17.28,.32,.08)]:
 lay(a,b,c,pan=d)
for row in events:
 t=(row['ticks']-330)/60
 typ=row['kind'];ev=row['payload']
 if t<0 or t>=17.98:continue
 if typ=='fracture' and ev['r']>0:lay('Foundry',t-.19,.29,9.05,10.96,pan=ev['x']/90,speed=1+.09*np.sin(t*10))
 if typ=='shot' and ev['kind']=='BoltProjectile':lay('Bolt',t,.42,pan=.17)
 if typ=='shot' and ev['kind']=='MassDetonation':lay('Burst',t,.21,pan=-.22)
 if typ=='shot' and ev['kind']=='PlasmaBoltProjectile':
  if ev['mode']==2:lay('Split',t,.14,pan=-.26)
  else:lay('Overload',t,.47,pan=.08)
 if typ=='shot' and ev['kind']=='ChainswordSlash':
  ender=ev['mode']>=2
  lay('Cleave' if ender else 'Saw',t+.04,.57 if ender else .45,pan=.04,speed=[1.02,1.14,.88,.97][int(ev['mode'])])
 if typ=='shot' and ev['kind']=='ChainswordSawProjectile' and t>10:
  for i in range(3):lay('Saw',t+i*.17,.34,pan=.06,speed=.95+i*.1,fo=.04)
 if typ=='shot' and ev['kind']=='GreatCleave':
  lay('Servo',t,.38,speed=.89)
  lay('Ready',t+.72,.37)
 if typ=='release':
  lay('Cleave',t+.06,.64,speed=.85)
  lay('Hammer',t+.15,.48,speed=.9)
mix[-10000:]*=np.linspace(1,0,10000)[:,None]
sf.write(job/'mix.wav',.943*np.tanh(mix*1.39),hz,subtype='PCM_24')

