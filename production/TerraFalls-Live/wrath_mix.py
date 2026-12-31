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
# Existing original project recordings only. Align transient cues to the live hit log.
lay("Anvil",0,1.13,23,48,fi=.008,fo=.32)
lay("Rush",.03,.46,pan=-.2)
lay("Plane",5.02,.24,pan=.3)
lay("Boost",6.78,.27,pan=-.35)
lay("Boost",15.46,.4,pan=-.2)
lay("Rush",15.88,.45,pan=.16)
lay("Ready",17.32,.13,pan=.2)
lay("Rush",18.92,.43,pan=-.13)
for t in [4.74,9.75,14.75,19.74,20.99,22.24,23.49]:
 lay("Servo",t,.35,pan=.1,speed=1.15)
for t in [11.0333,12.4667,13.8667]:
 lay("Foundry",t-.63,.48,12.17,12.99,pan=-.27,fi=.32,speed=1.12)
 lay("Ready",t-.42,.15,pan=-.31)
for t in [16.33,17.83,19.43]:
 lay("Foundry",t-.15,.44,9.05,10.91,pan=.16,speed=1.18)
last={}
for r in events:
 t=(r["ticks"]-150)/60
 e=r["payload"]
 if not 0<=t<24.98:continue
 name=e.get("kind","")
 if r["kind"]=="art":
  src=["Rush","Wave","Boost","Missile"][e["c"]-4]
  lay(src,t,.58,pan=-.16)
  lay("Lock",t-.12,.12)
 if r["kind"]=="shot":
  if name=="ChainswordSlash":
   strong=e["mode"]>=2
   lay("Cleave" if strong else "Saw",t+.045,.39 if strong else .16,pan=.05,speed=[1,1.16,.84,.94][int(e["mode"])])
  if name=="ChainswordSawProjectile":
   for i in range(5):lay("Saw",t+i*.15,.135,pan=.14,speed=.91+.064*i)
  if name=="BoltProjectile":lay("Bolt",t,.4,pan=-.22,speed=.88 if e["mode"]==2 else 1)
  if name=="PlasmaBoltProjectile":
   if e["mode"]==2:lay("Split",t,.23,pan=.11)
   else:lay("Overload",t,.26,pan=-.25)
  if name=="ThunderImpact":
   lay("Hammer",t,.66,speed=.86)
   lay("Overload",t+.045,.09)
   lay("Landing",t,.45)
  if name=="DoctrineShockwaveProj":lay("Landing",t,.65)
 if r["kind"]=="hit" and t-last.get(name,-1)>.081:
  last[name]=t
  f={"MassDetonation":("Burst",.31),"ChainswordSlash":("Chitin",.16),"ChainswordSawProjectile":("Chitin",.115),"PlasmaBoltProjectile":("Gauss",.41),"ThunderArc":("Split",.15),"DoctrineLanceProj":("Overload",.16),"DoctrineZoneProj":("Burst",.31),"DoctrineShockwaveProj":("Hammer",.68)}
  if name in f:lay(f[name][0],t,f[name][1],pan=.22,speed=.91+(r['ticks']%6)*.041)
mix[-9600:]*=np.linspace(1,0,9600)[:,None]
sf.write(job/'wrath.wav',.95*np.tanh(mix*1.38),hz,subtype='PCM_24')
