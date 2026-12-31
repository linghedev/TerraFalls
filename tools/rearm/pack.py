"""Assemble accepted model-painted parts. All image inputs are from art_studies/rearm.
This script performs palette, pitch and anchor corrections, then packs the tML textures.
It does not create missing artwork. Run from the checkout with python3 tools/rearm/pack.py.
"""
from review import *
import math, shutil
from PIL import ImageFilter
import numpy as np
import cv2
cv2.setNumThreads(1)
A_ITEMS=DEST/'Items'
FOLDER=MOD/'Common/Ascension'
TEX=MOD/'Content/Items/Weapons'
VANILLA=['Chainsword','Eviscerator','PowerSword','Chainaxe','ThunderHammer','StormLance','Bolter','Lasgun','PlasmaGun','GaussFlayer','Meltagun','SonicBlaster','WarpStaff']
CANVAS=[(50,50),(68,68),(50,50),(54,54),(62,62),(68,68),(50,28),(52,22),(56,28),(60,30),(60,34),(58,36),(52,52)]
def tiny(pic):
    validate(pic)
    return pic.resize((pic.width//2,pic.height//2),Image.Resampling.NEAREST)
def pitch(pic):
    return pic.resize((pic.width*2,pic.height*2),Image.Resampling.NEAREST)
def save(pic,dest):
    q=pitch(pic)
    validate(q)
    q.save(dest,optimize=True)
def crop(pic):return pic.crop(pic.getbbox())
def lights(pic,armor=False):
    """Move selected metals out of the ambient floor while preserving ink and hot accents."""
    q=np.array(pic)
    a=q[:,:,3]>0;rgb=q[:,:,:3].astype(float)
    v=rgb.max(axis=-1)
    l=rgb.mean(axis=-1)
    peak=np.percentile(v[a],93)
    ink=(l<24)&(v<45)
    f=1+max(0,min(0.90,(211-peak)*.010))
    f=f+.17*(armor and peak<204)
    boost=np.minimum(1.0,np.maximum(0,(v-25)/43))
    value=255-(255-v)*np.exp(-(f-1+.048)*v/183.*boost)
    rgb=(rgb-l[:,:,None])*(1.125 if armor else 1.16)+l[:,:,None]
    rgb*=np.divide(value+1,v+1)[:,:,None]
    rgb[ink]=np.minimum(rgb[ink],(22,19,36))
    rgb[~a]=0;q[:,:,:3]=np.clip(np.rint(rgb),0,255)
    return Image.fromarray(q)
def sample(pic,wh,cutoff=.448,n=17,glint=.25,edge=True):
    """Coverage-aware area sampling, preserving bright inlays on steep contours."""
    rgb=np.asarray(pic).astype(np.float32)
    a=rgb[:,:,3:]/255.
    def shrink(z):return cv2.resize(z,wh,interpolation=cv2.INTER_AREA)
    m=shrink(a)
    color=shrink(a*rgb[:,:,:3])/np.maximum(.001,m[:,:,None])
    l=rgb[:,:,:3].max(-1)
    wei=a*(.10+(l/255)[:,:,None]**3)
    hi=shrink(wei*rgb[:,:,:3])/np.maximum(.0001,shrink(wei)[:,:,None])
    filled=m>=cutoff
    out=color*(1-glint)+hi*glint
    if edge:
        up=cv2.dilate(filled.astype(np.uint8),np.array([[0,1,0],[1,1,1],[0,1,0]],np.uint8)).astype(bool)
        contour=up&~filled&(m>.055)
        out[contour]=[20,17,33]
        filled|=contour
    # Separate plating and vents enough to read at slot size. Force the new 1-cell keyline
    # outside the coverage mask instead of dropping narrow colored cells at a taper.
    sn=cv2.GaussianBlur(out,(3,3),.8)
    out=out+(out-sn)*.56
    out=(out-100)*1.08+100
    if edge:
        inside=filled.copy()
        co=cv2.erode(inside.astype(np.uint8),cv2.getStructuringElement(cv2.MORPH_CROSS,(3,3))).astype(bool)
        ink=(inside&~co)&(m<.43)
        out[ink]=[20,17,33]
    pix=np.clip(np.rint(out),0,255).astype(np.uint8)
    # Median-cut over painted pixels only. Fixed palette, no error diffusion at sprite scale.
    p=pix[filled]
    p=np.asarray(Image.fromarray(p[None,:]).quantize(colors=n,method=Image.Quantize.MEDIANCUT,dither=Image.Dither.NONE).convert('RGB'))[0]
    pix[~filled]=0;pix[filled]=p
    if edge:
        pad=np.pad(filled,1)
        shell=(cv2.dilate(pad.astype(np.uint8),cv2.getStructuringElement(cv2.MORPH_CROSS,(3,3)))>0)&~pad
        pix=np.pad(pix,((1,1),(1,1),(0,0)))
        pix[shell]=[18,16,28]
        filled=pad|shell
    return Image.fromarray(np.dstack((pix,255*filled.astype(np.uint8))))
def withrim(q,n=1):
    o=Image.new('RGBA',(q.width+2*n,q.height+2*n));o.paste(q,(n,n));return o
def knife(i,p,d):
    # Increase only the footprint of the thin edge on the weakest long silhouettes.
    dims={1:(35,10),7:(34,18),11:(35,13)}
    if i==80:
        src=Image.open(folder(i)/"processed/pack_units_b/unit-3.png").convert('RGBA')
        # The keyline on the 4-legged unit hid the chassis when almost black pixels merged.
        return sample(crop(src),(p.width-2,p.height-2),.51,16,.44)
    if i not in dims:return p
    orig=Image.open(folder(i)/d['source_frame']).convert('RGBA')
    q=withrim(sample(crop(orig),(dims[i][0]-2,dims[i][1]-2),cutoff=.37,n=17,glint=.29))
    for key in ['grip','tip']:
        x,y=d[key]
        d[key]=[round((x+.5)*q.width/p.width-.5),round((y+.5)*q.height/p.height-.5)]
    return q
def weapon(i):
    d=metadata(i)
    src=Image.open(master(i)).convert('RGBA')
    q=tiny(src)
    q=knife(i,q,d)
    q=lights(q)
    for k in ['grip','tip']:
        x,y=d[k]
        assert 0<=x<q.width and 0<=y<q.height,(i,q.size,k,x,y)
        # Origin is the center of the chosen logical pixel.
        if not q.getpixel((x,y))[3]:
            yy,xx=np.where(np.asarray(q)[:,:,3]>0)
            k0=((xx-x)**2+(yy-y)**2).argmin()
            d[k]=[int(xx[k0]),int(yy[k0])]
    return q,d
def classic_model(i):
    d=metadata(i)
    src=folder(i)/'processed'/d['source_pack']/('weapon-'+str(d['source_slot']+1)+'.png')
    return crop(Image.open(src).convert('RGBA'))
def pack_handheld(src,i):
    # Resample the model once after rotation. A second rotation of a small horizontal icon
    # would erase teeth, reactor strips, grips and contact shadows on a native player frame.
    name=VANILLA[i-94]+'.png'
    ww,hh=CANVAS[i-94]
    w,h=ww//2,hh//2
    q=classic_model(i)
    if i<100 or i==106:
        q=crop(q.rotate(45,resample=Image.Resampling.NEAREST,expand=True))
    q=lights(sample(q,(w-2,h-2),.48,18,{94:.50,95:.55,96:.62,97:.39,98:.71,99:.70,100:.42,101:.41,102:.39}.get(i,.60)))
    m=np.array(q)
    def ink(x,y,c):
        if 0<=x<w and 0<=y<h and m[y,x,3]:
            m[y,x,:3]=c
    shadow=(31,23,47)
    if i in (94,95):
        # Preserve the alternating metal teeth from the generated design at 1-cell pitch.
        for x in range(13 if i==94 else 16,w-2):
            y=(27 if i==94 else 37)-x
            ink(x,y-1,(36,31,52))
            ink(x,y,[(149,145,157),(231,236,234),shadow][x%3])
            if x%3==1:ink(x,y+1,(133,136,156))
            if i==94:ink(x,y-5,(139,179,223))
        x,y=(10,14) if i==94 else (15,17)
        ink(x,y,(248,192,86));ink(x-1,y+1,(124,79,51))
        ink(x+1,y,(46,38,55));ink(x+1,y+1,shadow)
    if i==100:
        # Restore barrel, feed slot and heat sink separations lost below the sampling grid.
        for x in (14,16,18,20):
            ink(x,6,shadow);ink(x,5,(208,136,55))
        for x in range(9,13):ink(x,4,shadow)
        for x in range(8,19):ink(x,2,(244,188,76))
        for x in range(13,21):ink(x,7,(44,32,47))
        for x in (22,23):ink(x,5,(29,30,42))
        ink(6,5,(251,199,86));ink(9,3,(145,188,229));ink(8,4,(55,62,94))
        for y in (9,10):ink(11,y,(67,63,78))
    if i==101:
        for x in range(5,20):ink(x,4,(77,83,63))
        for x in (11,13,15,17):ink(x,3,(55,55,50))
        for x in range(20,25):ink(x,3,shadow)
        ink(24,3,(246,65,55));ink(7,3,(251,198,99))
        for x in (5,6):ink(x,3,(52,55,42))
    if i==102:
        for x in (13,15,17,19):
            ink(x,2,(219,253,255));ink(x,3,(114,242,255));ink(x,4,(48,211,255))
            for y in range(2,6):ink(x-1,y,(26,39,76))
    save(Image.fromarray(m),TEX/name)
def chainstrip(q,idx):
    # The guard and the motor stay registered, only the metal teeth travel.
    n='HeavySaw' if idx==95 else 'ChainswordSawProjectile'
    w,h=(40,13) if idx==95 else (32,10)
    item=lights(sample(classic_model(idx),(w-2,h-2),.47,17,.45,True))
    mat=np.array(item)
    x0,x1=round(.46*w),w-2
    y=max(y for y in range(h) if np.mean(mat[y,x0:x1,3]>0)>.40)
    strip=[]
    for j in range(4):
        frame=mat.copy()
        for x in range(x0,x1):
            tooth=(x+j)%4
            frame[y-2,x]=[36,27,44,255]
            frame[y-1,x]=[*[(128,135,157),(239,247,248),(155,166,186),(32,26,43)][tooth],255]
            frame[y,x]=[*((130,130,156) if tooth==1 else (23,18,33)),255]
        strip.append(frame)
    a=Image.fromarray(np.vstack(strip))
    save(a,MOD/'Content/Projectiles'/(n+'.png'))
    return a
def weapons():
    A_ITEMS.mkdir(exist_ok=True,parents=True)
    anchors=[]
    processed=[]
    for i in range(110):
        q,d=weapon(i)
        if 94<=i<=106:
            pack_handheld(q,i)
            if i in [94,95]:chainstrip(q,i)
        else:save(q,A_ITEMS/f'W{i:03}.png')
        gx,gy=d['grip'];tx,ty=d['tip']
        anchors.append(f'        new({gx*2+1}, {gy*2+1}, {tx*2+1}, {ty*2+1}), // {i:03}')
        processed.append((i,pitch(q)))
    (FOLDER/'ArmoryAnchors.cs').write_text("""// Packing metadata from tools/rearm/pack.py. The anchors are pixel centres in the native 2x sheet.
namespace Warhammer40kMod.Common.Ascension;

internal static partial class ArmorySprites
{
    internal readonly record struct Mount(float GripX, float GripY, float TipX, float TipY);
    internal static readonly Mount[] Anchors =
    [
"""+'\n'.join(anchors)+'\n    ];\n}\n')
    contact(processed,WORK/'arms-lit.png',156,100,10,2)
    print('Packed',len(anchors),'weapons')
if __name__=='__main__':
    weapons()

