"""Small-motion kinetic type. All anchor coordinates refer to a 1920x1080 project."""
from plates import *
from sequence import shots,duration
import subprocess as sp,os,sys,time
cv2.setNumThreads(3)
work=Path("work")
def pix(v):return round(scale*v)
def alpha(dst,src,cx,cy,opacity=1):
    if opacity<.004:return
    h,w=src.shape[:2];x=pix(cx)-w//2;y=pix(cy)-h//2
    assert x>=0 and y>=0 and x+w<=W and y+h<=H,(x,y,x+w,y+h)
    buf=dst[y:y+h,x:x+w]
    a=(src[:,:,3:]*np.float32(opacity/255))
    color=src[:,:,:3]
    if opacity>=1 and a.min()==0 and not np.any((a>0)&(a<1)):
        cv2.copyTo(color,src[:,:,3],buf)
    else:
        buf[:]=buf.astype(np.float32)*(1-a)+color*a
@lru_cache(None)
def scaled(key):
    a=graphic(key)
    return resize(a,pix(a.shape[1]*2),interp=cv2.INTER_NEAREST if W>=1920 else cv2.INTER_AREA)
def join(dst,key,x,y,amount=1,offset=0):
    return alpha(dst,scaled(key),x+offset,y,amount)
@lru_cache(12)
def tint(shape,c,lower):
    h,w=shape[:2]
    a=np.arange(h,dtype=np.float32)/(h-1)
    if lower:a=1-a
    img=np.broadcast_to((a*a*(3-2*a))[:,None,None],(h,w,3)).copy()
    return img
def shade(dst,amount=.65,deep=.275):
    if amount<.003:return
    hh=round(deep*H)
    buf=dst[-hh:]
    a=tint(buf.shape,None,False)
    cv2.multiply(buf,1-amount*a,buf,dtype=cv2.CV_8U)
def lower(dst,t):
    for a,b,key,y,dep,level in [
        (2.05,5.24,'place',924,.30,.735),
        (7.72,10.97,'danger',907,.34,.90),
        (38.03,40.40,'knight',954,.29,.71),
        (45.20,48.27,'domains',882,.43,.85),
        (50.42,52.76,'salvo',932,.286,.74),
        (53.82,56.57,'pods',932,.286,.76),
        (57.14,59.65,'choir',932,.286,.77),
        (60.93,63.80,'mirror',932,.286,.8),
        (68.46,70.40,'cease',904,.289,.71),
        (72.22,74.12,'clear',904,.34,.76),
        (74.25,75.26,'fire',892,.32,.65),
        (91.68,95.8,'brand',791,.14,0),
        (91.97,95.8,'edition',886,.13,0)]:
        if a<t<b:
            slow=key in ('place','domains','brand','edition')
            visible=ramp(t,a,b,.29 if slow else .105,.42 if slow else .165)
            shade(dst,visible*level,dep)
            join(dst,key,960,y+(1-ease((t-a)/.29))*17,visible)
    for start,end,label,ids,times in [(16.99,24.98,'arsenal','kit',[17.08,18.68,20.08,22.68]),
                                (25.29,29.99,'legions','group',[25.3,26.48,27.48,28.48])]:
        if start<=t<=end:
            visible=ramp(t,start,end,.135,.17)
            shade(dst,.87*visible,.337)
            y=919+16*(1-ease((t-start)/.19))
            cx=max(i for i,q in enumerate(times) if q<=t or i==0)
            u=clip((t-times[cx])/.12)
            join(dst,label,725+(0 if label=='arsenal' else 15),y,visible)
            join(dst,'star',945,y,visible)
            join(dst,ids+str(cx),1174,y,visible*(.64+.36*ease(u)),offset=24*(1-ease(u)))
def afterglow(t):
    # A separate type space. Heat and cinders continue the motion of the falling ship.
    dt=t-91.46
    dark=(.77+.28*math.exp(-dt*2.2)+.082*math.sin(dt*3.2))
    buf=cv2.convertScaleAbs(field,alpha=dark)
    dots=[]
    for px,py,vel,r,phase,d in cinders:
        xx=(px+dt*d+18*math.sin(t*1.3+phase))%1920
        yy=(py-dt*vel+1080)%1080
        pulse=clip(.52+.5*math.sin(t*2.8+phase))*(1-.35*dt/5)
        if 305<xx<1615 and yy<950:pulse*=.25
        if pulse<.08:continue
        x=pix(xx);y=pix(yy);size=max(1,pix(r));hot=min(1,pulse*1.6)
        col=(int(44*hot),int(143*pulse),int(251*hot))
        cv2.rectangle(buf,(x,y),(x+size,y+size),col,-1)
        if size>2:
            cv2.line(buf,(x,y+size),(x,y+size*2),(11,col[1]//3,col[2]//3),max(1,size-1))
    logo=graphic('logo')
    start=.13*math.exp(-max(0,dt)*15)
    w=pix(1128*(1.02+start-.028*ease(dt/4.25)))
    logo=resize(logo,w,interp=cv2.INTER_AREA if w<984 else cv2.INTER_NEAREST)
    alpha(buf,logo,960,419-14*ease(dt/2.6),1)
    return buf
def prep(w):
    global W,H,scale,field,cinders,lut
    W=w;H=round(W*9/16);scale=W/1920.
    yy,xx=np.mgrid[-.83:.83:320j,-1.61:1.61:560j]
    heat=np.exp(-2.6*(xx*xx+(yy+.14)**2*1.4))
    glow=np.exp(-9*(yy-1.2)**2-xx*xx)
    field=resize(np.dstack((6+heat*11+glow*8,4+heat*10+glow*17,6+heat*28+glow*54)).astype(np.uint8),W,H,cv2.INTER_CUBIC)
    rng=np.random.default_rng(35)
    cinders=list(zip(*[rng.uniform(a,b,142) for a,b in [(0,1920),(0,1080),(24,193),(1,5),(0,6.28),(-36,58)]]))
    lut=np.round(np.interp(np.arange(256),[0,9,23,65,123,174,218,251,255],[1,8,23,69,130,180,226,253,255])).astype(np.uint8)
# Exposure and lens impulses, selected by hand. All are positive light from game events.
punches=[
(5.73,.18,1.04,.34,'#f483f7'),(7.73,.37,.7,.22,'#ffa7df'),(8.31,.16,.72,.22,'#ffc568'),(8.96,.22,.52,.2,'#ffa444'),
(12.03,.18,.24,.135,'#ffc973'),(12.50,.155,.14,.11,'#ff8e73'),(13.88,.33,.73,.28,'#ffcd80'),
(15.39,.145,.47,.21,'#ffbb6f'),(17.08,.13,.22,.13,'#ff8845'),(21.55,.21,.17,.154,'#71c7ff'),
(22.91,.18,.55,.21,'#b2eaff'),(24.98,.22,.55,.21,'#b2dbff'),(26.65,.12,.27,.12,'#ffbd6e'),
(29.59,.18,.51,.33,'#ffc581'),(30.08,.139,.74,.49,'#d3765c'),(33.68,.24,.75,.32,'#ffa8bb'),
(36.88,.17,.61,.18,'#ff9954'),(38.05,.265,.99,.31,'#ffcf83'),(40.0,.11,.24,.18,'#7ceefa'),(44.06,.19,.51,.29,'#ffa855'),
(48.83,.22,.61,.28,'#ff6444'),(51.5,.18,.47,.19,'#ff9858'),(52.80,.24,.35,.21,'#ffe394'),
(55.39,.19,.32,.21,'#f7ff9f'),(58.57,.128,.2,.23,'#ffe0ff'),(60.55,.16,.23,.20,'#fff2d5'),
(63.22,.19,.44,.22,'#ffcbfc'),(66.07,.11,.29,.18,'#ffecdf'),
(72.26,.075,.39,.16,'#fdc884'),(75.31,.30,1.08,.33,'#aaddff'),(76.96,.14,.18,.13,'#ffe3a8'),
(77.71,.19,.48,.21,'#ffce94'),(79.59,.117,.34,.15,'#f9f8ee'),(82.40,.17,.41,.21,'#ffdb90'),
(84.54,.21,1.24,.36,'#ffab5e'),(86.26,.26,.51,.264,'#bbeeef'),(89.24,.124,.45,.17,'#91ecff'),
(90.75,.14,.67,.45,'#ffc283')]
def hit(t):
    dx=dy=z=0;light=[0.,0.,0.]
    for pt,exp,shake,dur,col in punches:
        age=t-pt
        if -.009<age<dur:
            i=max(0,age)/dur
            s=(1-i)**2*shake
            z+=.042*s
            dx+=math.sin(211*age+2)*11*s
            dy+=math.cos(133*age+1)*9*s
            for j,c in enumerate(bgr(col)):light[j]+=exp*c*(1-i)**3
    return dx,dy,z,light
def composite(s,f,src):
    t=f/60
    dx,dy,z,light=hit(t)
    if t<91.466:
        za,zb,x0,y0,x1,y1=s.lens
        p=ease((f-s.first)/s.span)
        zm=za+p*(zb-za)+z
        x=x0+(x1-x0)*p+dx/1920.
        y=y0+(y1-y0)*p+dy/1080.
        # Crop symmetrically at the set edges. Fractional sampling stops staccato pixels on pans.
        x=clip((x-.5/zm)/(1-1/zm))*(1-1/zm) if zm>1 else 0
        y=clip((y-.5/zm)/(1-1/zm))*(1-1/zm) if zm>1 else 0
        if zm>1.0001:
            fx,fy=src.shape[1]/W/zm,src.shape[0]/H/zm
            m=np.float32([[fx,0,x*src.shape[1]+(fx-1)*.5],[0,fy,y*src.shape[0]+(fy-1)*.5]])
            buf=cv2.warpAffine(src,m,(W,H),flags=cv2.INTER_LINEAR|cv2.WARP_INVERSE_MAP,borderMode=cv2.BORDER_REPLICATE)
        else:buf=src.copy()
        cv2.LUT(buf,lut,buf)
        if any(light):cv2.add(buf,(*light,0.),buf)
        if 77.11<t<77.48:
            # Let the hot core burn through to fires in the city, without a full white flash.
            amt=ease((t-77.11)/.2)*ease((77.48-t)/.17)
            cv2.addWeighted(buf,1-.38*amt,buf,0,0,buf)
            cv2.add(buf,(18*amt,82*amt,153*amt,0.),buf)
        if 44.57<t<45.22:
            # One radial flare bridges the circular explosion and the portal.
            k=ease((t-44.57)/.36)*ease((45.22-t)/.31)
            cv2.addWeighted(buf,1-.73*k,buf,0,0,buf)
            cv2.add(buf,(122*k,194*k,254*k,0),buf)
    else:
        buf=afterglow(t)
    lower(buf,t)
    gain=ease((t+.05)/.37)*ease((96-t)/.46)
    if 68.65<t<69.11:gain*=1-.68*ease((t-68.65)/.35)*ease((69.11-t)/.12)
    if 75.1<t<75.315:gain*=1-.93*ease((t-75.1)/.16)
    if gain<1:cv2.convertScaleAbs(buf,alpha=gain,dst=buf)
    if 91.23<t<91.72:
        value=ease((t-91.23)/.23)*ease((91.72-t)/.26)
        cv2.addWeighted(buf,1-value,buf,0,0,buf)
        cv2.add(buf,(203*value,239*value,255*value,0.),buf)
    return buf

def decode(s,frames):
    if s.caption=='Terra Falls':
        for f in frames:yield f,None
        return
    i=s.index(frames[0]);n=s.index(frames[-1])-i+1
    cmd=['ffmpeg','-loglevel','error','-threads','4','-ss',f'{i/60:.7f}','-i',s.path,'-an','-sn','-frames:v',str(n),
         '-vf',f'scale={W}:{H}:in_color_matrix=bt709:flags=bicubic,format=bgr24','-f','rawvideo','-']
    src=sp.Popen(cmd,stdout=sp.PIPE,bufsize=1024**2*8)
    last=i-1
    for f in frames:
        while s.index(f)>last:
            data=src.stdout.read(W*H*3)
            if len(data)!=W*H*3:raise RuntimeError((s.caption,f,len(data),i,n))
            im=np.frombuffer(data,np.uint8).reshape(H,W,3)
            last+=1
        yield f,im
    assert src.wait()==0
def draw(dest,width=960,rate=30,inpt=0,outpt=96):
    prep(width)
    cmd=['ffmpeg','-nostdin','-v','error','-y','-f','rawvideo','-pix_fmt','bgr24','-s',f'{W}x{H}','-r',str(rate),'-i','-',
         '-vf','scale=out_color_matrix=bt709,format=yuv420p','-colorspace','bt709','-color_trc','bt709','-color_primaries','bt709',
         '-c:v','libx264','-preset','fast' if width>=1920 else 'veryfast','-threads','7','-crf','15' if width>=1920 else '18',
         '-g',str(2*rate),'-an','-movflags','+faststart',dest]
    pipe=sp.Popen(cmd,stdin=sp.PIPE)
    step=60//rate;start=time.time()
    try:
        for s in shots:
            frames=[f for f in range(max(s.first,frame(inpt)),min(s.last,frame(outpt))) if f%step==0]
            if not frames:continue
            print(f'{s.first/60:.1f} / {s.caption} / {time.time()-start:.1f}s',flush=True)
            for f,buf in decode(s,frames):
                img=composite(s,f,buf)
                assert img.shape==(H,W,3)
                pipe.stdin.write(img)
    finally:
        pipe.stdin.close()
        assert pipe.wait()==0
if __name__=='__main__':
    draw(sys.argv[1],int(sys.argv[2]),int(sys.argv[3]),*map(float,sys.argv[4:]))
