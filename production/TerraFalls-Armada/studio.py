"""Film graphics composed from the captured game sprites."""
from source import *
from math import sin,cos,pi,sqrt,exp,floor
from plates import textblock
import ctypes as ct
dll=WORK/'matte.dylib'
if not dll.exists() or dll.stat().st_mtime<(BASE/'matte.cpp').stat().st_mtime:
    sp.run(['/usr/bin/clang++','-O3','-std=c++17','-ffast-math','-dynamiclib','-fPIC',BASE/'matte.cpp','-o',dll],check=True)
engine=ct.CDLL(str(dll))
P,I=ct.c_void_p,ct.c_int
engine.layer.argtypes=[P,I,I,P]+[I]*11
engine.shade.argtypes=[P,I,I,P,I]
engine.glow.argtypes=[P]+[I]*9
for method in [engine.layer,engine.glow,engine.shade]:method.restype=None
pi2=2*pi
def sat(v):return min(max(0.,v),1.)
def u(t,a=0,b=1):return sat((t-a)/(b-a))
def smooth(t,a=0,b=1):
    x=u(t,a,b);return x*x*(3-2*x)
def out(t,a=0,b=1):return 1-(1-u(t,a,b))**3
def pop(t):
    x=sat(t)-1
    return 1+x*x*(2.1*x+1.1)
def ramp(t,start,end,front=.14,tail=.16):
    return smooth(t,start,start+front)*smooth(t,end,end-tail)
def mx(a,b,x):return a+(b-a)*x
@lru_cache(None)
def col(c):
    if type(c)!=str:return c
    s=c.replace('#','')
    return tuple(int(s[i:i+2],16) for i in (4,2,0))
def tone(c,k):return tuple(max(0,min(255,round(v*k)))for v in col(c))
def mix(a,b,k):return tuple(round(mx(v,w,k))for v,w in zip(col(a),col(b)))
def glow(d,x,y,rx,ry,c,a=1.):
    if a<=0 or rx<1 or ry<1:return
    b,g,r=col(c);h,w=d.shape[:2]
    engine.glow(d.ctypes.data,w,h,round(x),round(y),round(rx),round(ry),round(a*b),round(a*g),round(a*r))
def shade(d,m,a=1):
    if not a:return
    h,w=d.shape[:2];assert d.flags.c_contiguous and m.flags.c_contiguous and m.shape==(h,w)
    engine.shade(d.ctypes.data,w,h,m.ctypes.data,round(sat(a)*256))
def box(d,x,y,w,h,c):
    if w<.5 or h<.5:return
    xx,yy=round(x),round(y)
    cv2.rectangle(d,(xx,yy),(xx+round(w)-1,yy+round(h)-1),col(c),-1)
def line(d,x,y,xx,yy,c,k=1):
    cv2.line(d,(round(x),round(y)),(round(xx),round(yy)),col(c),max(1,round(k)),cv2.LINE_8)
def path(d,pts,c):cv2.fillPoly(d,[np.rint(pts).astype(np.int32)],col(c))
def ring(d,x,y,r,c,w=1):
    if r>0:cv2.circle(d,(round(x),round(y)),round(r),col(c),w)
def layer(d,a,cx,cy,w=None,h=None,k=1,op=1,shine=0,dim=0,flip=False,glint=-1,foot=False):
    if op<.002 or k<=0:return
    sh,sw=a.shape[:2]
    if w is None and h is None:w,h=sw,sh
    elif h is None:h=w*sh/sw
    elif w is None:w=h*sw/sh
    if w<.5 or h<.5:return
    w,h=round(w*k),round(h*k)
    x=round(cx-w*.5);y=round(cy-h*(1 if foot else .5))
    if x>=d.shape[1] or y>=d.shape[0] or x+w<=0 or y+h<=0:return
    if not a.flags.c_contiguous:a=np.ascontiguousarray(a)
    engine.layer(d.ctypes.data,d.shape[1],d.shape[0],a.ctypes.data,sw,sh,x,y,w,h,
           round(sat(op)*256),round(sat(shine)*256),round(sat(dim)*256),-1 if flip else 1,round(glint))
def spr(d,key,cx,cy,mw,mh,pose=0,shadow=0,**kw):
    li=sprites[key];a=li[int(pose)%len(li)]
    sh,sw=a.shape[:2]
    f=min(mw/sw,mh/sh)
    if shadow:
        layer(d,a,cx+shadow*.48,cy+shadow,w=sw*f,h=sh*f,dim=1,op=.72*kw.get('op',1),
            flip=kw.get('flip',False),foot=kw.get('foot',False),k=kw.get('k',1))
    layer(d,a,cx,cy,w=sw*f,h=sh*f,**kw)
def scale(d,width):
    return cv2.resize(d,(width,round(d.shape[0]*width/d.shape[1])),interpolation=cv2.INTER_AREA if width<d.shape[1] else cv2.INTER_NEAREST)
@lru_cache(None)
def typeplate(txt,sz,style='ivory',space=2,font='song',rim=1):
    return np.ascontiguousarray(textblock(txt,sz,style,space,font,rim))
def label(d,txt,x,y,sz,style='ivory',space=2,font='song',rim=1,k=2.,**kw):
    a=typeplate(txt,sz,style,space,font,rim)
    layer(d,a,x,y,k=k,**kw);return a.shape[1]*k
def rimline(d,x,y,length,sign,clr):
    # Serrated brass filigree
    for i,color in enumerate(['d9aa76','804334','471d24']):
        for j in range(3):
            n=int(length*(1-i*.226))
            l=j*3
            line(d,x+sign*(l+3),y+i*8+j*2,x+sign*(n-l),y+i*8+j*2,
                 mix(color,clr,.43 if i==0 else .25) if j!=0 else mix(color,'ffdfad',.38),2)
def four(d,x,y,r,c):
    ring(d,x,y,round(r*.29),c,-1)
    for s in (1,-1):
        path(d,[(x-r*.19,y),(x,y+r*s),(x+r*.19,y)],c)
        path(d,[(x,y-r*.18),(x+r*.78*s,y),(x,y+r*.18)],c)
    ring(d,x,y,max(1,int(r/11)),'fff5dd',-1)
def wings(d,x,y,span,s,accent,k=1):
    if k<=.005:return
    n=round(span*k);cx=x+s*18
    four(d,cx,y,15*k,accent)
    rimline(d,cx+s*18,y-8,n,s,accent)
    if k>.94:four(d,cx+s*(n+28),y-6,6,mix('fff2de',accent,.6))
def flare(d,x,y,r,c,amt):
    if amt<.012:return
    glow(d,x,y,r,r*.28,c,.54*amt)
    glow(d,x,y,r*.40,r*.52,c,.63*amt)
    glow(d,x,y,r*1.3,r*.061,c,.85*amt)
    four(d,x,y,16*amt,mix('ffeed7',c,.30))
@lru_cache(None)
def fxseed(seed,count):
    return np.random.default_rng(seed).random((count,7)).tolist()
def sparks(d,t,c='ff9c52',count=86,intensity=1.,speed=1,seed=6,bottom=False):
    colors=[tone(c,a)for a in (.28,.5,.74,1,1.3)]
    for x,y,k,r,s,phase,j in fxseed(seed,count):
        z=(.2+k)*speed
        yy=1100-((1-y)*1120+z*t*135)%1120
        if bottom and yy<450 and r<.76:continue
        xx=x*W+25*sin(t*z*1.46+phase*17)+t*z*34
        xx=(xx+10)%1940-10
        light=sat((.55+.45*sin(t*(2+k*2)+25*s))*intensity*(.45+j))
        if light<.12:continue
        n=(1+int(r*2.03))*2
        if k>.77 and j>.69:glow(d,xx,yy,n*6,n*6,c,light*.45)
        line(d,xx,yy,xx+n*r*.61,yy-n*.5-z*2,colors[int(light*4)],max(1,n//2))
def burst(d,t,x,y,c='ffbe69',count=46,v=740,seed=1,up=False,shallow=False):
    if t<0 or t>.95:return
    for a,b,e,g,h,z,r in fxseed(seed,count):
        u0=t-r*.071
        if u0<0 or u0>.31+z*.46:continue
        vx=cos(a*pi2)*(.11+.89*e)*v
        vy=sin(a*pi2)*(.21+.79*e)*v
        if up:vy=-abs(vy)-v*.065
        if shallow:vy*=.27
        px=x+vx*u0;py=y+vy*u0+.65*v*u0*u0
        length=.007+.038*h
        f=1-smooth(u0,.07,.31+z*.46)
        if g<.20:glow(d,px,py,26,20,c,.5*f)
        line(d,px,py,px-vx*length*f,py-(vy+1.3*v*u0)*length*f,tone(mix(c,'fff9cb',b*.8),f),1+int(g*4))
def push(d,k,dx=0,dy=0):
    if abs(k-1)<.0002 and abs(dx)<.4 and abs(dy)<.4:return d
    return cv2.warpAffine(d,np.float32([[k,0,(1-k)*960+dx],[0,k,(1-k)*540+dy]]),(1920,1080),
          flags=cv2.INTER_LINEAR,borderMode=cv2.BORDER_REPLICATE)
def flash(d,k,c='ffdaac'):
    if k>.003:cv2.addWeighted(d,1-sat(k)*.72,d,0,0,d); cv2.add(d,tuple(v*k for v in col(c))+(0,),d)
def whitelight(d,t,when,lead,post,c='f6bb7d',amount=.45):
    a=ramp(t,when-lead,when+post,lead,post)
    if a>0:flash(d,a**2*amount,c)
def seedshake(t,amp=9):
    return amp*(.48*cos(147*t)+.52*sin(314*t)),amp*(.79*sin(218*t)+.21*cos(165*t))
def gridShade(top,bottom):
    z=np.arange(H,dtype=np.float32)
    r=np.maximum(np.clip((top-z)/max(1,top),0,1),np.clip((z-H+bottom)/max(1,bottom),0,1))
    return np.tile(np.uint8(255*r**.92)[:,None],(1,W))
# Heat-darkened edge. Preserve midtones behind the silhouettes.
@lru_cache(None)
def edge(density=1):
    x=np.linspace(-1,1,W,dtype='f');y=np.linspace(-1,1,H,dtype='f')
    return np.uint8(np.clip((x[None,:]**4*.58+y[:,None]**4*.48)*density,0,1)*255)
logo=cv2.imread(str(LIVE/'takes/iron/TerraFalls-Title.png'),-1)

