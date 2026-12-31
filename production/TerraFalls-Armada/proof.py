"""For --proof output. Check actual tModLoader frame crops rather than only source PNGs."""
from studio import *
from collections import Counter
from hashlib import sha256
def proofboard(group,indices,cols,ww,hh,dst,zoom=2,middle=True,background='272538'):
    d=np.empty((math.ceil(len(indices)/cols)*hh,cols*ww,3),np.uint8)
    d[:]=col(background)
    for n,i in enumerate(indices):
        info=next(row for row in atlas if row['group']==group and row['index']==i)
        a=sprites[group+str(i)][0]
        y,x=divmod(n,cols)
        dx=0 if middle else (info['left']+(info['w']-info['size'])/2)
        dy=0 if middle else (info['top']+(info['h']-info['size'])/2)
        tx=x*ww+ww//2+zoom*dx;ty=y*hh+hh//2+zoom*dy
        if not middle:
            line(d,x*ww,hh*y+hh//2+21*zoom,x*ww+ww,hh*y+hh//2+21*zoom,'746758',1)
        layer(d,a,tx,ty,k=zoom)
        cv2.putText(d,str(i),(x*ww+2,hh*y+15),cv2.FONT_HERSHEY_SIMPLEX,.39,(186,167,159),1,cv2.LINE_AA)
    snap(d,dst)
def validate():
    # All three cards use the active mod's NPC.PreDraw. Compare with the release PNGs
    # after removing only transparent padding, detecting filters or any old proxy.
    targets={'VelvetCantorNpc':'VelvetCantor','BroodheartMatriarch':'Broodheart','RefractionAvatar':'Refraction'}
    poses=np.full((6*194,4*212,3),col('221d2d'),np.uint8)
    for k,(actor,tex)in enumerate(targets.items()):
        stack=cv2.imread(str(MOD/'Assets/Apparitions'/(tex+'.png')),-1)
        art=sprites[actor]
        assert len(art)==8 and len(set(sha256(a.tobytes()).digest() for a in art))==8
        for n,(a,q) in enumerate(zip(art,np.vsplit(stack,8))):
            x,y,w,h=cv2.boundingRect(q[...,3])
            ref=q[y:y+h,x:x+w]
            assert a.shape==ref.shape and np.array_equal(a,ref),(actor,n,ref.shape,a.shape)
            layer(poses,a,(n%4)*212+106,k*388+(n//4)*194+97)
        print(actor,len(art),'runtime poses match PNG crops')
    snap(poses,CHECK/'boss-qa.png')
    print('companion',dict(Counter(row['group'] for row in atlas)))
    job=Path((WORK/'capture.path').read_text())
    assert not (job/'unseen.log').exists()
    for group,n in (('drop',212),('hold',194),('pose',80),('render',54),('arm',110),('part',102),('suit',34)):
        indices=[row for row in atlas if row['group']==group]
        assert len(indices)==n
        for e in indices:
            assert min(e['w'],e['h'])>6 and min(e['left'],e['top'],e['size']-e['w']-e['left'],e['size']-e['h']-e['top'])>0,e
        if group in ['drop','arm','suit','part']:
            hashes={sha256(sprites[group+str(e['index'])][0].tobytes()).digest() for e in indices}
            print(group,n,'unique',len(hashes));assert len(hashes)==n
    proofboard('render',list(range(34))+[34,35,38,39,45,46],8,162,120,CHECK/'player-qa.png')
    proofboard('pose',[0,10,12,14,18,22,26,30,32,34,41,51,53,55,59,63,67,71,73,75],10,134,186,CHECK/'pose-qa.png',3,False)
    proofboard('hold',sum([[2*i,2*i+1] for i in [0,1,2,15,18,30,34,39,45,46,48,57,63,67,72,78,84,91,107,108,109]],[]),6,201,115,CHECK/'held-qa.png',2)
if __name__=='__main__':validate()
