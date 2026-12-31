"""Pixel scenery for the illustrated arsenal beats. All game actors come from the 2.0.0 render pass."""
from studio import *
import random
def stripes(d,x,y,w,colors,h=1):
    for i,c in enumerate(colors):box(d,x,y+i*h,w,h,c)
def gradient(dy,colors,w=960,h=540):
    z=np.arange(h,dtype='f')/h
    return np.repeat(np.stack([np.interp(z,dy,aa) for aa in zip(*map(col,colors))],axis=1).astype('uint8')[:,None,:],w,axis=1)
def arch(d,x,y,w,h,c,g,r):
    # Pointed factory windows, cast tracery and tall gothic mullions.
    path(d,[(x-w,y+h),(x-w,y+w*1.2),(x-w*.79,y+w*.66),(x,y),(x+w*.79,y+w*.66),(x+w,y+w*1.2),(x+w,y+h)],c)
    if w<5:return
    for k in (-1,1):
        line(d,x+k*(w-1),y+h,x+k*(w-1),y+w*1.17,g,1)
        line(d,x,y+2,x+k*(w-1),y+w*1.17,g,1)
    line(d,x,y+w*.81,x,y+h,g,1)
    for j in range(y+int(w*1.87),y+h,round(1.05*w)):line(d,x-w,j,x+w,j,g)
    if r:ring(d,x,y+w*.89,w*.45,g)
def skyline(d,rng,z,c1,c2,lit,extra=0):
    x=-72
    while x<1010:
        bw=int(rng.uniform(14,46));h=int(rng.uniform(33,109))+extra
        if rng.random()<.24:h+=67
        y=z-h
        box(d,x,y,bw,h+7,c1)
        if rng.random()<.80:
            r=bw//5
            path(d,[(x-1,y),(x+r,y-7),(x+bw*.5,y-rng.uniform(.55,2.5)*bw),(x+bw-r,y-7),(x+bw+1,y)],c1)
            if rng.random()>.52:
                line(d,x+bw*.5,y,x+bw*.5,y-2.8*bw,c1,1)
                box(d,x+bw//2-1,y-2.8*bw,3,2,lit)
        else:
            for j in range(x,x+bw,5):box(d,j,y-4,3,4,c1)
        box(d,x-2,y+5,bw+4,3,c1)
        box(d,x,y+8,bw,1,c2)
        box(d,x+3,y+2,1,h-2,c2)
        for j in range(x+6,x+bw-3,6):
            for yy in range(y+13,z-5,11):
                if rng.random()<.7:box(d,j,yy,2,rng.randint(3,7),lit if rng.random()>.69 else c2)
        x+=bw+rng.randint(-2,6)
    box(d,0,z,960,600,c1)
def pinned(d,x,y,r,mat='986445'):
    ring(d,x,y,r+1,'090b13',-1);ring(d,x,y,r,mat,-1);box(d,x-1,y-r+1,2,1,'ffc570');box(d,x-1,y+1,2,1,'462d30')
def chain(d,x,start,stop,k=4,clr='17131c',light='694636'):
    start,stop,step=int(start),int(stop),int(k*2.8)
    for y in range(start,stop,step):
        cv2.ellipse(d,(int(x),y),(k,int(k*1.39)),0,0,360,col(clr),max(1,int(k*.67)),cv2.LINE_8)
        line(d,x-k,y-k//2,x-k,y,light,1)
        line(d,x,y+k*.8,x,y+k*1.96,clr,max(1,k-1))
def rack(d,y,w=960,x=0,lit='ac6841'):
    stripes(d,x,y,w,['090810',lit,'664234','281d23','1c161f','0a0b13','36252a','110d17'])
    for i in range(x+4,x+w,58):
        box(d,i,y+4,21,1,'503230');box(d,i+23,y+4,4,1,lit)
        box(d,i+29,y+1,4,6,'1b161c');pinned(d,i+31,y+3,1)
def iron(d,x,a,b,w):
    for i,c in enumerate(['080a12','2c2431','62505b','201e27','0b0e19']):
        box(d,x-w+i,a,2*(w-i)+1,b-a,c)
    for y in range(a+14,b-17,49):
        stripes(d,x-w-1,y,2*w+3,['775044','413038','0f111d','1e1720','543335','24181b'])
        if w>6:
            pinned(d,x,y+2,2);box(d,x-1,y+12,2,15,'372328')
def cog(d,cx,cy,r,c,phase=0,n=18,st=2):
    a=phase+np.arange(n*4)*pi2/(n*4)
    a+=np.tile(np.array([0.,.19,.04,-.16])*pi2/(n*4),n)
    z=np.tile(np.array([.89,1.,1.,.89])*r,n)
    pathPts=np.stack([cx+z*np.cos(a),cy+z*np.sin(a)],1)
    cv2.polylines(d,[np.rint(pathPts).astype('i')],True,col(c),st)
    ring(d,cx,cy,.81*r,c,max(1,st))
    ring(d,cx,cy,.73*r,c,1)
    for u0 in a[::8]:
        x,y=cos(u0),sin(u0)
        line(d,cx+.75*r*x,cy+.75*r*y,cx+.89*r*x,cy+.89*r*y,c,max(1,st-1))
def stamp(d,t,rx,ry,k,c,j=0):
    # Recessed brass astrolabe, etched concentric markings behind the display.
    ring(d,rx,ry,round(k*.906),c,2);ring(d,rx,ry,round(k*.924),c,1)
    for i in range(72):
        a=i*pi/36+t*.11
        b=(.94+.049*(i%6==0)+.016*(i%3==0))*k
        line(d,rx+.93*k*cos(a),ry+.93*k*sin(a),rx+b*cos(a),ry+b*sin(a),c,2+j)
    for i in range(12):
        a=i*pi/6-t*.10
        x,y=rx+.859*k*cos(a),ry+.859*k*sin(a)
        ring(d,x,y,3,c,-1)
@lru_cache(None)
def theatre(mode):
    rng=random.Random(187)
    if mode=='legions':
        colors=['0f1424','293553','79503a','301e2a','090910']
    elif mode=='beasts':
        colors=['120c28','422055','963849','f38745','280f21']
    elif mode=='engine':
        colors=['070d1b','28283a','702732','ea6c34','180d15']
    else:colors=['0b0a16','472129','9b3924','46202a','090a14']
    d=gradient([0,.28,.53,.68,1.0],colors)
    if mode in ('beasts','engine'):
        # Pixel cloud bands and eclipse beyond the industrial skyline.
        gen=np.random.default_rng(41)
        v=np.zeros((540,960),np.float32)
        for k in (1,2,4,9):
            v+=cv2.resize(gen.normal(0,1,(k*13,k*5+8)).astype('f'),(960,540),interpolation=cv2.INTER_CUBIC)/(1+k*.50)
        v=np.floor(np.clip(v+.78,0,2.8)*3)/22
        d=np.uint8(np.clip(d*(1-v[:,:,None]),0,255))
        glow(d,480,187,560,510,'ff562b',.86)
        glow(d,480,120,220,216,'ffc071',1)
        for y in range(163):
            if y>65 and y%13>10:continue
            rad=sqrt(max(0,1-((y-81)/82)**2))*83
            box(d,480-rad,31+y,rad*2+1,1,mix('ffe59b','eb4d24',y/162))
        for j in range(210):
            x,y=rng.randrange(960),rng.randrange(270)
            if (480-x)**2+(110-y)**2>9000:box(d,x,y,1+rng.randrange(2),1,'d68d69' if j%3 else '8a6d78')
        skyline(d,rng,334,'472035','732b39','f28443',-1)
        skyline(d,rng,391,'27152b','562238','ffb256',4)
        skyline(d,rng,444,'100e1e','2e1c29','c45432',2)
        for x in [26,926,77,879]:
            w=19;y=rng.randrange(90,180)
            box(d,x-w,y,2*w,480,'0f0e1a')
            path(d,[(x-w,y),(x,y-120),(x+w,y)],'0f0e1a')
            for dx in (-14,0,14):box(d,x+dx-1,y-56,2,62,'0f0e1a')
            for j in range(3):arch(d,x,y+8+j*59,11,51,'d1522c','491c22',True)
        for i in (0,1):
            line(d,480,199,480+(-1 if i else 1)*500,0,'ed6e3e',1)
        if mode=='engine':
            for a in [0,1]:
                x=a*960;s=1-2*a
                for j in range(4):
                    x0=x+s*j*84;box(d,x0-7,0,14,45-j*7,'0a0d1d')
                    line(d,x0,43-j*7,x0+83*s,1,'120f19',3)
                    line(d,x0-3*s,1,x0+84*s,37-j*7,'140f1b',3)
                    chain(d,x+s*(31+j*78),0,rng.randrange(65,195),3,'150f1a','864233')
                for x1 in [20,117,827,928]:
                    iron(d,x1,0,480,9)
                for y in [105,204,328]:
                    rack(d,y,182,0,'925341');rack(d,y,182,778,'925341')
            for x in (0,186,776):iron(d,x,-2,487,8)
            stripes(d,0,0,960,['151421','332429','8a5335','1a1520','110e18','36323b'])
            for i in range(31):box(d,6+i*32,3,10,2,'fbbe6d')
            # Both sides of the dock fold inward towards a single vanishing point.
            for x in range(-900,2000,132):
                line(d,480+(x-480)*.16,386,x,540,'332233',1)
            for y in [387,394,404,420,450,505]:box(d,0,y,960,1,'503135')
        box(d,0,464,960,76,'0c0914')
        if mode=='beasts':
            glow(d,480,425,880,140,'c32515',.94)
    else:
        # Three decks of a vaulted armoury.
        cols=11 if mode!='grand' else 13
        for i in range(cols):
            x=round((i+.5)*960/cols);a=abs(x-480)/480
            arch(d,x,11+int(a*44),round(412/cols),504-int(a*44),'371d30' if mode!='legions' else '223351','160f1d',True)
            for j in range(4):
                box(d,x-25+16*j,97,1,393,'170f1e')
        for x in range(0,1010,round(960/cols)):iron(d,x,0,540,6)
        for x in (18,37,189,244,716,771,923,942):chain(d,x,-10,551,3,'0b0912','57342c')
        # Gold beam and subdued pools of light.
        for x in [62,287,480,710,894]:
            glow(d,x,244,280,520,'5f3425' if mode!='legions' else '273664',.48)
        cv2.multiply(d,(.86,.86,.86,0),d)
        if mode=='arms':
            for y in (70,136,202,328,394,460,526):
                for x in [8,931]:iron(d,x,y-29,y+20,5)
                rack(d,y)
        if mode=='grand':
            for y in (32,66,471,505):rack(d,y,960,0,'623630')
    return d
def bg(mode,t):
    v=theatre(mode).copy()
    if mode=='engine':
        cog(v,480,210,189,'97422a',t*.15,24,3)
        cog(v,480,210,172,'ffa54b',-t*.1,18,1)
        for x in (129,831):cog(v,x,335,128,'783728',-t*.088,18,3)
        glow(v,480,380,348,245,'ff6927',.62)
    elif mode=='beasts':
        for z in (-1,1):
            cog(v,480+290*z,176,109,'923342',z*t*.098,16,2)
        glow(v,480,228,390,221,'ed5255',.58)
    elif mode=='arms':
        for x in (94,866):cog(v,x,273,116,'5f3731',t*.225,20,4)
        glow(v,480,255,570,296,'b33913',.43)
    elif mode=='legions':
        glow(v,480,246,583,318,'1052a3',.60)
        for x in (176,784):cog(v,x,286,133,'393752',t*.225,20,4)
    else:
        glow(v,480,252,415,240,'b33024',.81)
        cog(v,480,259,164,'753128',t*.14,20,3)
        cog(v,480,259,150,'a94427',-t*.092,24,1)
    result=cv2.resize(v,(W,H),interpolation=cv2.INTER_NEAREST)
    shade(result,edge(),.68 if mode in ('beasts','engine') else .43)
    return result

