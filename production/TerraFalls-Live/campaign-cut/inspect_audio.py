from pathlib import Path
import numpy as np, soundfile as sf
from scipy import signal as ss
def edges(s,detail=0):
 x,r=sf.read(next(Path('sound').glob('music-'+s+'*.wav')))
 x=x.mean(axis=1)
 hop=240
 # NFFT 48ms, 5ms hops
 f,t,p=ss.stft(x.astype(np.float32),fs=r,nperseg=2048,noverlap=2048-hop)
 p=np.abs(p);logp=np.log(1.+500.*p)
 a=np.mean(np.maximum(0,logp[:,3:]-logp[:,:-3]),0)
 sub=np.sqrt((p[:6]**2).sum(0))
 levels=np.sqrt(np.sum(p**2,0))
 pk,_=ss.find_peaks(a,distance=24,prominence=.002)
 for start in np.arange(0,len(x)/r,4):
  pp=pk[(t[pk]>=start)&(t[pk]<start+4)]
  if not len(pp):continue
  print('%4d '%start,' '.join('%.3f%s%d'%(t[k+1],('*' if sub[k+4]>.05 else '/'),int(100*a[k])) for k in pp if a[k]>=max(np.max(a[pp])*.16,.003)))
edges('96s')
edges('36s')
