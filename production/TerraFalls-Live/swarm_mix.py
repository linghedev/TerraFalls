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
mix=np.zeros((25*hz,2))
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
# Existing original project score and game effects. Keep a short vacuum before breaching.
lay("Anvil",0,1.06,48,51.5,fo=.26)
lay("Anvil",5.23,1.01,50.55,60.82,fi=.22,fo=.36)
lay("d39",9.45,1.04,11.65,24.99,fi=4.3,fo=.26)
lay("Anvil",23.66,1.10,68.55,70.1,fi=.10,fo=.09)
lay("Plane",0,.39,speed=.65,pan=-.21)
lay("Roar",.46,.29,speed=.66,pan=.17)
lay("Rift",1.92,.35,speed=.65)
for i in range(13):
 lay("Spit",1.41+i*.295,.092+.01*(i%4),speed=.64+.09*(i%5),pan=(-1)**i*.49)
lay("Toll",3.86,.41,speed=.62)
lay("Chitin",4.85,.37,speed=.65)
lay("Foley",4.60,.63,2.65,3.99,speed=.85)
lay("Foundry",5.98,.58,21.08,24.5,speed=.75)
lay("Foundry",6.53,.55,9.05,10.96)
lay("Landing",5.72,.54,pan=.13,speed=.66)
lay("Rush",6.05,.28,pan=-.35)
lay("Hammer",6.73,.71,pan=.09,speed=.68)
lay("Roar",6.87,.66,pan=.19,speed=.79)
lay("Wave",7.78,.25,speed=.71)
lay("Chitin",8.67,.41,pan=.23)
lay("Roar",9.23,.25,pan=-.31)
for t in [10.13,12.28]: 
 lay("Rush",t,.29,pan=-.21)
 lay("Boost",t+.31,.57,pan=-.07)
lay("Missile",15.03,.52,speed=.67,pan=-.23)
lay("Servo",15.53,.4,pan=-.2)
lay("Landing",15.94,.74,speed=.79)
lay("Hammer",15.94,.45)
lay("Foley",15.76,.65,18.53,19.56,pan=-.22)
lay("Roar",20.66,.28,speed=.77)
lay("Servo",22.89,.35)
lay("Foley",22.43,.72,8.4,9.91,speed=.82,fi=.08)
lay("Foundry",23.56,.57,6.08,7.45)
lay("Foundry",23.96,.77,9.05,10.96)
lay("Foley",19.64,.52,20.84,24.92,speed=.94)
last={}
for r in events:
 t=(r["ticks"]-150)/60
 if not 0<=t<25:continue
 e=r["payload"]
 name=e.get("kind","")
 if r["kind"]=="scan":lay("Lock",t+.12,.048,speed=1.29+(t-20)*.12)
 if r["kind"]=="scan":lay("Foley",t+.03,.37,8.65,9.08,speed=.79+(t-20)*.09)
 if r["kind"]=="shot":
  if name=="BoltProjectile":lay("Bolt",t,.43,pan=-.12)
  if name=="CannonShell":
   lay("Gauss",t,.22,speed=.8,pan=-.27)
   lay("Hammer",t,.27,pan=-.18)
   lay("Foundry",t-.13,.52,6.08,6.68,pan=-.21,speed=1.09+(r["ticks"]%5)*.03)
  if name=="SupportRocket":lay("Missile",t,.27,pan=.36,speed=.91+.06*((r["ticks"]//4)%6))
  if name=="SupportPulse" and t>24:
   lay("Burst",t,.35,speed=.85,pan=-.21)
   if not last.get('salvo'):
    lay("Landing",t,.68,speed=.71)
    lay("Hammer",t+.2,.47)
    last['salvo']=True
 if r["kind"]=="hit" and t-last.get(name,-1)>.11:
  last[name]=t
  if name=="MassDetonation":lay("Burst",t,.23,pan=.2)
  if name=="CannonShell":lay("Chitin",t,.27,pan=.27)
mix[-4800:]*=np.linspace(1,0,4800)[:,None]
sf.write(job/'swarm.wav',.95*np.tanh(mix*1.34),hz,subtype='PCM_24')

