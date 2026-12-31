import glob,soundfile as sf,numpy as np,subprocess
from scipy.signal import resample_poly
from math import gcd
from film import shots,A
hz=48000
mix=np.zeros((25*hz,2))
def lay(src,time,vol,offset=0,end=30,pan=0,fi=.004,fo=.055,speed=1):
 path=glob.glob('sound/*'+src+'*.wav')[0] if src in ['d39','2fb'] else A+'Assets/Sounds/'+src+'.wav'
 a,r=sf.read(path,always_2d=True)
 a=a[int(offset*r):int(end*r)]
 r=int(speed*r);g=gcd(r,hz)
 if hz!=r:a=resample_poly(a,hz//g,r//g,axis=0)
 start=int(time*hz);a=a[:len(mix)-start]
 envelope=np.interp(np.arange(len(a)),[0,fi*hz,len(a)-fo*hz,len(a)-1],[0,1,1,0])
 mix[start:start+len(a)]+=vol*a*envelope[:,None]*np.array([min(1,1-pan),min(1,1+pan)])
lay('d39',0,.72,.379,3.19,fo=.055)
lay('d39',7.81,.85,7.72,17.81,fi=.5,fo=.08)
lay('d39',17.94,.74,17.705,25,fi=.04,fo=.16)
lay('2fb',0,.41,0,2.78,fo=.08)
lay('2fb',3,2.24,3.16,7.04,fi=.13,fo=.22)
lay('2fb',6.51,1.53,6.62,10.5,fi=.1,fo=.5)
lay('2fb',10.34,.39,10.43,12.55,fi=.13,fo=.23)
lay('2fb',13.08,.62,13.09,17,fo=.39)
lay('2fb',18.17,.78,18.1,19.71,fo=.13)
lay('2fb',19.91,.31,19.74,24.99,fo=.09)
for a,b,c,d in [('Gauss',.06,.44,-.23),('Burst',.99,.51,.25),('Cleave',1.87,.38,0),('Strike',2.18,.52,0),('Servo',5.66,.12,.12),('Step',7.72,.06,.13),('Rift',8.18,.21,0),('Roar',10.35,.19,0),('Lock',11.98,.14,-.25),('Warp',13.06,.34,-.35),('Strike',13.12,.45,-.32),('Toll',14.33,.58,-.22),('Landing',14.34,.45,-.18),('Rift',15.16,.28,-.44),('Burst',16.28,.31,.42),('Servo',18.22,.38,.18),('Boost',18.94,.42,.12),('Burst',19.4,.38,.37),('Boost',21.95,.22,.23),('Strike',24.57,.56,-.32)]:
 lay(a,b,c,pan=d,fo=.11 if b<2 or b>3 else .27)
for j,b in enumerate(shots):
 lay('Bolt',b,.44,pan=.26,speed=[1,.94,1.05][j%3])
 lay('Burst',b+.14,.29 if j%4==3 else .15,pan=-.35)
mix[round(2.79*hz):3*hz]=0
mix[-4800:]*=np.linspace(1,0,4800)[:,None]
mix=.956*np.tanh(mix*1.36)
sf.write('work/mix.wav',mix,hz,subtype='PCM_24')
subprocess.run(['../../obj/lastplank/bin/ffmpeg','-v','error','-y','-i','work/picture.mp4','-i','work/mix.wav','-c:v','copy','-c:a','aac','-b:a','256k','-movflags','+faststart','-metadata','title=泰拉沦陷 · 亚空间降临 | 第一幕动画预演','TerraFalls-Act1-Preview.mp4'],check=True)

