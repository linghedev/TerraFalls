"""Short, frame-synchronous combat proof of the three original enemies."""
from movie import *
blocks={
    'mother':(MATRIARCH,[
        ('Heart',65,162,96,(1.86,1.02,.586,.493,.504,.520)),
        ('Heart',238,346,96,(1.,1.08,.5,.53,.50,.575)),
        ('Heart',361,478,96,(1.10,1.02,.51,.59,.5,.53))]),
    'chorus':(CHOIR,[
        ('Pantheon',2424,2550,102,(2.96,1.07,.623,.471,.472,.540)),
        ('Pantheon',2550,2649,78,(1.10,1.03,.48,.59,.49,.58)),
        ('Pantheon',2806,2986,108,(1.18,1.03,.54,.50,.49,.53))]),
    'prism':(ORRERY,[
        ('Siege',1007,1112,96,(2.81,1.15,.54,.48,.53,.542)),
        ('Pantheon',1853,2033,96,(1.15,1.02,.56,.56,.51,.55)),
        ('Siege',1385,1569,96,(1.025,1.09,.5,.56,.47,.58))])}
def encounter_frames(cut):
    r=renderlib()
    for c in cut.clips:
        if c.name=='beasts':
            for f,d in enumerate(wall(c,cut.tag)):
                if f>c.length-19:
                    decay=1-smooth(f,c.length-19,c.length-1)
                    cv2.multiply(d,(decay,)*3+(0,),d)
                yield d
            continue
        spec,seq=blocks[c.name]
        plate=Plate(.04,3.44,*spec)
        t=0
        for src,i,o,n,lens in seq:
            path=material(src)
            s=Shot(c.name,t,t+n,src,i,o,lens)
            a,b,xx,yy,xx2,yy2=lens
            for j,img in enumerate(raw(path,linear(i,o,n))):
                pct=smooth(j/max(1,n-1),.11,.88) if not t else smooth(j/max(1,n-1))
                p=mx(a,b,pct)
                z=1/p
                x=np.clip(mx(xx,xx2,pct)-.5*z,0,1-z)*W
                y=np.clip(mx(yy,yy2,pct)-.5*z,0,1-z)*H
                d=cv2.warpAffine(img,np.float32([[z,0,x],[0,z,y]]),(W,H),flags=cv2.INTER_LINEAR|cv2.WARP_INVERSE_MAP,borderMode=cv2.BORDER_REPLICATE)
                cv2.LUT(d,r.lut,d)
                if j<11 and t>0:flash(d,.13*(1-smooth(j,0,11)),spec[-1])
                yield draw_plate(d,plate,(t+j)/60)
            t+=n
        assert t==c.length
if __name__=='__main__':
    cut=Cut('Encounters')
    export_subs(cut)
    print_negative(cut,encounter_frames(cut))

