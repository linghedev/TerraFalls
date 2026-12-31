"""Shared film and in-engine render data, no remote inputs."""
from pathlib import Path
from collections import defaultdict
from functools import lru_cache
import sys, os, math, subprocess as sp, json, shutil
import numpy as np
import cv2
BASE=Path(__file__).resolve().parent
ROOT=BASE.parents[1]
LIB=BASE/'art'
MOD=ROOT/'Warhammer40kMod'
LIVE=BASE.parent/'TerraFalls-Live'
ROLL=LIVE/'campaign-cut'
VIDEO=BASE.parent/'TerraFalls-Covers/video'
WORK=BASE/'work'
CHECK=BASE/'check'
OUT=BASE/'export'
for d in [WORK,CHECK,OUT]:d.mkdir(exist_ok=True)
FF=Path(os.getenv('TERRA_FFMPEG',ROOT/'obj/lastplank/bin/ffmpeg'))
if not FF.exists():FF=Path(shutil.which("ffmpeg"))
FFP=Path(os.getenv('TERRA_FFPROBE',ROOT/'obj/lastplank/bin/ffprobe'))
if not FFP.exists():FFP=Path.home()/'.agents/skills/video-talkcraft/runtime/node_modules/@remotion/compositor-darwin-arm64/ffprobe'
if not FFP.exists():FFP=Path(shutil.which('ffprobe'))
def probe(path,*args):
    o=sp.check_output([FFP,'-v','error',*(args or ['-show_streams','-show_format']),'-of','json',path],
              env=os.environ|{'DYLD_LIBRARY_PATH':str(FFP.parent)})
    return json.loads(o)
def ff(*args,**kwargs):
    sp.run([FF,'-v','error','-xerror','-nostdin','-y',*args],check=True,**kwargs)
cv2.setNumThreads(2)
W,H=1920,1080
# Keep this edition's proof and verification scripts ahead of the original cut.
sys.path.insert(1,str(ROLL))
atlas=[json.loads(l) for l in (LIB/'atlas.jsonl').read_text().splitlines()]
packed=np.memmap(LIB/'frames.rgba',dtype=np.uint8,mode='r')
sprites=defaultdict(list)
roster=[]
names={}
for item in atlas:
    x,y,w,h=item['left'],item['top'],item['w'],item['h']
    group=item['group']
    ix=item['index']
    name=item['key'] if group=='npc' else group+str(ix)
    if group=='npc' and ix==0:roster.append(name)
    names[name]=item['label']
    pos=item['pos']
    premul=packed[pos:pos+w*h*4].reshape(h,w,4)
    alpha=premul[...,3:]
    rgba=np.empty_like(premul)
    rgba[:,:,:3]=np.clip(premul[:,:,2::-1]*(255./np.maximum(alpha,1).astype(np.float32)),0,255)
    rgba[:,:,3:]=alpha
    sprites[name].append(rgba)
assert [len([q for q in atlas if q['group']==k])for k in ('arm','part','suit')]==[110,102,34]
assert len(set(q['key']for q in atlas if q['group']=='arm'))==110
def filesprites(path,key,n):
    stack=cv2.imread(str(path),-1)
    for tile in np.vsplit(stack,n):
        x,y,w,h=cv2.boundingRect(tile[:,:,3])
        sprites[key].append(tile[y:y+h,x:x+w])
for mech in ['ImperialKnight','Dreadnought']:
    filesprites(MOD/'Assets/Walkers'/(mech+'.png'),mech,10)
for item in ['Leviathan','ThunderWing','Citadel','DropPod','Standard','Clock']:
    filesprites(MOD/'Assets/Field'/(item+'.png'),item,1)
def snap(arr,dest):
    h,w=arr.shape[:2]
    ff('-f','rawvideo','-pixel_format','bgr24','-video_size',f'{w}x{h}','-i','pipe:0',
          '-frames:v','1','-update','1',dest,input=arr.tobytes())
def preview():
    print('Probe',probe(VIDEO/'TerraFalls-Rally-1080p-Cover.mp4')['format']['duration'])
    for typ,keys,cols,w,h in [('npc',roster+['Dreadnought','ImperialKnight','walker4','Leviathan','ThunderWing','Citadel','DropPod'],8,136,110),
                          ('arm',['arm'+str(i)for i in range(110)],11,96,66),
                          ('suits',['suit'+str(i)for i in range(34)]+['walker'+str(i)for i in range(5)],8,127,112)]:
        board=np.full((math.ceil(len(keys)/cols)*h,w*cols,3),(37,26,23),np.uint8)
        for j,key in enumerate(keys):
            a=sprites[key][0];hh,ww=a.shape[:2]
            k=min((w-4)/ww,(h-16)/hh,2)
            ww,hh=max(1,round(k*ww)),max(1,round(k*hh))
            a=cv2.resize(a,(ww,hh),interpolation=cv2.INTER_NEAREST if k>=1 else cv2.INTER_AREA)
            x=j%cols*w+(w-ww)//2;y=j//cols*h+(h-14-hh)//2
            view=board[y:y+hh,x:x+ww]
            al=a[:,:,3:]/255.;view[:]=view*(1-al)+a[:,:,:3]*al
            cv2.putText(board,str(j),(j%cols*w+4,j//cols*h+h-4),cv2.FONT_HERSHEY_SIMPLEX,.32,(170,175,207),1,cv2.LINE_AA)
        snap(board,CHECK/(typ+'.png'))
if __name__=="__main__":preview()

