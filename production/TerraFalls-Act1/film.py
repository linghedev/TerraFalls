import os,sys,random,subprocess
os.environ['PYGAME_HIDE_SUPPORT_PROMPT']='1'
import pygame as p,numpy as np
from math import sin,cos,pi,atan2,hypot,exp,degrees
from functools import lru_cache
from pathlib import Path
os.chdir(Path(__file__).resolve().parent)
W,H,G=840,420,337
A='../../Warhammer40kMod/'
R=random.Random
D=p.draw
add=p.BLEND_RGB_ADD
def clamp(x):return min(1,max(0,x))
def lerp(a,b,u):return a+(b-a)*u
def smooth(x):
 x=clamp(x);return x*x*(3-2*x)
def s(a,b):return smooth((t-a)/(b-a))
def pulse(a,d=.2):return exp(-(t-a)/d) if t>=a else 0
def mix(a,b,v):return tuple(round(lerp(x,y,clamp(v))) for x,y in zip(a,b))
def rect(x,y,w,h,c):D.rect(f,c,(round(x),round(y),int(w),int(h)))
def dot(x,y,r,c):D.circle(f,c,(round(x),round(y)),max(1,round(r)))
def line(x,y,u,v,c,w=1):D.line(f,c,(round(x),round(y)),(round(u),round(v)),w)
def poly(pts,c):D.polygon(f,c,pts)
def ellipse(x,y,rx,ry,c,w=0):D.ellipse(f,c,(int(x-rx),int(y-ry),int(2*rx+1),int(2*ry+1)),w)
def place(im,x,y):f.blit(im,(round(x-im.get_width()/2),round(y-im.get_height()/2)))
def tr(im,z=1,a=0,flip=False):
 if flip:im=p.transform.flip(im,True,False)
 if z!=1:im=p.transform.scale_by(im,z)
 if a:im=p.transform.rotate(im,a)
 return im
def asset(path):return p.image.load(A+path+'.png')
def frames(path,n):
 im=asset(path);w,h=im.get_size();return [im.subsurface(0,j*h//n,w,h//n) for j in range(n)]
mech=frames('Assets/Walkers/ImperialKnight',10)
marine=frames('Content/NPCs/Chaos/ChaosSpaceMarine',20)
demon=frames('Content/NPCs/Chaos/KhorneBloodletter',4)
boss=frames('Content/NPCs/Bosses/Bloodthirster',10)
helmet,body,legs=[asset('Content/Items/Armor/Astartes'+n) for n in ['Helmet','Breastplate','Greaves']]
gun=asset('Content/Items/Weapons/Bolter')
blade=asset('Content/Items/Weapons/PowerSword')
ink=(10,8,21);warm=(255,192,86);cream=(255,248,205);ice=(141,239,255);hot=(255,86,20);lilac=(226,165,255)
@lru_cache(450)
def light(rx,ry,c):
 a=np.linspace(-1,1,2*rx+1)[:,None]**2+np.linspace(-1,1,2*ry+1)[None,:]**2
 return p.surfarray.make_surface(((np.maximum(0,1-np.sqrt(a))**2)[:,:,None]*np.array(c)).astype('uint8'))
def glow(x,y,r,c,ry=0,v=1):
 r=int(r);ry=int(ry or r)
 if r<1 or ry<1 or v<.01:return
 im=light(r,ry,c)
 if v<.998:
  im=im.copy();im.fill((int(255*v),)*3,special_flags=p.BLEND_RGB_MULT)
 f.blit(im,(int(x-r),int(y-ry)),special_flags=add)
def flash(c,v):
 if v>.002:f.fill(mix((0,0,0),c,v),special_flags=add)
def lightning(x,y,u,v,seed,width=2,c=(160,59,255),branch=True):
 r=R(seed);n=max(4,int(hypot(u-x,v-y)/11));pts=[(x,y)]
 for i in range(1,n):
  a=i/n;pts.append((lerp(x,u,a)+r.uniform(-10,10),lerp(y,v,a)+r.uniform(-5,5)))
 pts.append((u,v))
 D.lines(f,c,False,pts,width+2);D.lines(f,(255,243,255),False,pts,width)
 if branch:
  for j in range(4):
   a,b=r.choice(pts);lightning(a,b,a+r.randint(-53,53),b+r.randint(12,47),seed+j,1,c,False)
def beam(x,y,u,v,w,c):
 dx,dy=u-x,v-y;L=max(1,hypot(dx,dy));a,b=-dy/L,dx/L
 for m,col in [(1.2,c),(.76,mix(c,cream,.42)),(.45,(255,255,248))]:
  q=w*m;poly([(x-a*q,y-b*q),(x+a*q,y+b*q),(u+a*q,v+b*q),(u-a*q,v-b*q)],col)
 for i in range(20):glow(x+dx*i/20,y+dy*i/20,54,c,v=.34)
def burst(x,y,a,z,seed=5,blue=False):
 if not 0<=a<1.65:return
 r=R(seed);col=(101,32,255) if blue else (255,79,9);edge=(65,27,128) if blue else (143,33,23);gold=lilac if blue else warm
 if a<.43:
  rad=z*(1-(1-a/.43)**3)*100
  ellipse(x,y,rad,rad*.65,mix(gold,(86,50,85),a/.42),max(1,int(4-9*a)))
  glow(x,y,int(z*134),col,int(72*z),1-a/.44);glow(x,y,int(z*188),gold,7,1-a/.43)
 for i in range(26):
  phi=r.random()*6.28;speed=z*r.uniform(.32,1.12);b=a*r.uniform(.8,1.4)
  q=(1-exp(-b*6))*speed;X=x+cos(phi)*q*42;Y=y+sin(phi)*q*32-32*b*z
  size=(.4+.6*speed)*z*(6+16*(1-exp(-a*20)))*clamp(1.35-b)
  if size<1:continue
  dot(X,Y,size+1,mix((53,26,43),(31,24,48),b))
  dot(X,Y,size,mix(edge,(58,45,67),b*2))
  if b<.54:
   dot(X,Y+1,size*.93,mix(gold,col,b*2.1))
   dot(X,Y+1,size*clamp(1-b*2.6),cream)
 for i in range(65):
  phi=r.uniform(-3.5,.27);speed=z*r.uniform(40,380)
  dx,dy=cos(phi)*speed,sin(phi)*speed
  q=(1-exp(-2*a))*.5;X=x+dx*q;Y=y+dy*q+a*a*167*z
  if a<.74 and Y<G+8:line(X,Y,X-dx*.045*(1-a),Y-dy*.045*(1-a)-a*8,[cream,gold,col,ink][i%4],r.randint(1,3))
 if a<.32:
  glow(x,y-6*z,int(90*z),gold,v=clamp(1.5-5*a))
  if a<.13:
   for i in range(14):
    h=r.uniform(35,125)*z*(1-a*6);b=i*2*pi/14
    poly([(x-5*sin(b),y+5*cos(b)),(x+h*cos(b),y+h*sin(b)),(x+6*sin(b),y-6*cos(b))],cream)

def canvas():return p.Surface((W,H),p.SRCALPHA)
f=p.Surface((W,H))
for y in range(H):rect(0,y,W,1,mix((6,9,30),(63,80,127),y/325))
r=R(337)
for i in range(540):dot(r.randrange(W),r.randrange(220),1,r.choice([(45,52,89),(88,109,157),(23,34,71)]))
for j in range(3):
 pts=[(x,190+j*39+22*sin(x*.022+j)+12*cos(x*.044)+r.randrange(6)) for x in range(0,841,4)]
 poly(pts+[(840,420),(0,420)],[(41,49,87),(32,36,67),(21,24,53)][j])
base=f
def cloudsheet(k):
 global f
 f=canvas();r=R(123+k)
 for j in range(19):
  x,y=r.randrange(W),r.randrange(12,222)
  for i in range(14):
   a,b=x+r.randrange(-60,60),y+r.randrange(-5,6);w=r.randint(12,54);h=r.randint(2,11)
   ellipse(a,b-2,w,h,(77,76,135,65));ellipse(a,b,w,h,(19,18,50,116))
 return f
clouds=[cloudsheet(i) for i in range(2)]
def citylayer(k):
 global f
 f=canvas();r=R(k*37);x=-10
 while x<W:
  w=r.randrange(16,46);y=r.randrange(195,253)+k*36;h=r.randint(8,27)
  if r.random()<.28:w=18;h=52;y-=24
  shade=[(28,29,60),(19,18,40)][k]
  rect(x,y,w,155,shade);poly([(x-4,y+2),(x+w/2,y-h),(x+w+4,y+2)],shade)
  line(x+w/2,y-h-10,x+w/2,y,shade,2);rect(x+3,y-14,4,19,shade)
  line(x+w/2+1,y-h+2,x+w+2,y,(55,43,76))
  for u in range(x+4,x+w-3,8):
   for v in range(y+5,331,13):
    if r.random()<.46:rect(u,v,2,5,r.choice([(186,108,62),(99,69,75),(223,154,84),(45,39,70)]))
  x+=w+r.randint(-3,5)
 return f
cities=[citylayer(i) for i in range(2)]
def stone(x,y,w,h):
 r=R(int(3*x+y));rect(x,y,w,h,ink)
 for j in range(0,h-3,6):
  for i in range(-6 if j%12 else 0,w,12):
   a=x+max(0,i);b=min(w,i+11)-max(0,i)
   if b<=0:continue
   c=r.choice([(41,42,65),(56,58,79),(37,35,56),(68,63,82)])
   rect(a,y+j,b,5,c);rect(a,y+j,b,1,mix(c,(127,125,156),.36))
def roof(x,y,w,h):
 for j in range(h):
  d=(w//2-3)*(1-j/h)
  rect(x+d,y-h+j,w-2*d,1,[(99,59,65),(63,39,54),(63,39,54),(31,22,41)][j%4])
  if j%4==2:
   for i in range(int(x+d)+j%8,int(x+w-d),10):rect(i,y-h+j-1,1,2,(35,23,37))
 for c,n in [(ink,4),((146,103,82),1)]:
  line(x-1,y,x+w/2,y-h-2,c,n);line(x+w/2,y-h-2,x+w,y,c,n)
 rect(x-3,y,w+6,5,ink);rect(x-3,y,w+6,1,(154,123,109))
def window(x,y,w=13,h=26):
 rect(x-3,y-2,w+6,h+5,ink);rect(x-1,y,w+2,h,(145,84,39))
 rect(x,y+1,w,h-2,warm);rect(x,y+3,w,h//2,cream)
 rect(x+w//2,y,2,h,ink);rect(x,y+h//2,w,2,ink)
 rect(x-3,y+h,w+6,2,(116,81,60));glow(x+w/2,y+h//2,w*2,(124,59,14))
f=canvas()
for x,w,h in [(0,108,69),(105,61,54),(236,62,40),(637,100,60),(735,106,85)]:
 y=G-h;stone(x,y,w,h);rect(x+8,y-30,10,38,ink);roof(x-3,y,w+6,30)
 for j in range(x+9,x+w-14,23):window(j,y+10,10,18)
for x in range(0,W,18):
 rect(x,G-13,3,14,ink);rect(x+1,G-12,1,11,(93,85,109))
rect(0,G-15,W,3,ink);rect(0,G-15,W,1,(116,110,134))
stone(0,G,W,93);rect(0,G,W,1,(156,160,178))
for x in range(10,860,84):
 dot(x,G+59,35,ink);rect(x-34,G+59,69,40,ink)
 for i in range(13):
  b=pi*i/12;rect(x+37*cos(b)-3,G+59-37*sin(b)-3,6,6,(71,66,85))
street=f;f=canvas()
rect(488,256,148,81,ink)
for i in range(258,335,5):
 rect(491,i,142,4,(57,33,36));rect(491,i,142,1,(73,42,40))
for x in (493,531,592,629):
 rect(x-2,254,9,83,ink);rect(x,254,5,83,(89,51,43));rect(x,254,1,83,(142,82,52))
for x in [505,602]:window(x,275,17,28)
rect(608,205,14,46,ink);stone(609,206,12,40);rect(605,205,20,4,ink)
roof(477,253,170,43)
rect(486,335,153,3,ink);rect(486,335,153,1,(144,95,68))
for x in [494,591]:
 rect(x,316,42,5,ink);rect(x,316,42,2,(163,93,52));rect(x+1,321,4,14,(108,62,42));rect(x+36,321,4,14,(108,62,42))
for i in range(3):rect(498+i*5,306-i*2,4,10+i*2,[(105,32,26),(27,51,73),(48,69,42)][i])
for x in (555,574,587):rect(x,260,1,13,ink);rect(x-2,273,5,3,(113,75,48))
place(tr(blade,.58,-45),563,276)
shop=f;f=canvas()
stone(177,188,48,148);rect(175,149,52,43,ink);roof(170,146,62,39)
rect(200,93,2,17,warm);rect(197,99,8,2,warm)
for u in [176,218]:stone(u,148,8,44)
for y in [148,188,235,290,329]:
 rect(172,y,58,6,ink);rect(173,y+1,56,1,warm);rect(175,y+2,52,2,(99,89,92))
for x in [186,209]:window(x,251,6,22)
window(196,302,10,23)
for r,c in [(19,ink),(17,(168,115,62)),(15,ink),(13,cream)]:dot(201,214,r,c)
for j in range(12):dot(201+11*cos(j*pi/6),214+11*sin(j*pi/6),1,ink)
line(201,214,201,205,ink,2);line(201,214,194,211,ink,2)
tower=f;f=canvas()
dot(201,165,10,(183,106,30));rect(191,165,20,13,(194,119,28));dot(201,182,3,warm)
for j in range(5):rect(191-j,174+j*2,20+j*2,2,[cream,(145,76,27),warm,cream,(126,75,34)][j])
rect(195,161,3,12,warm);rect(200,155,2,16,(102,54,24))
bell=f.subsurface(184,151,34,35)

def eye(x,y,u,eyex,eyew):
 global f
 if u<=.001:return
 rx=218*(.22+.78*min(1,u*4));ry=83*u
 glow(x,y,342,(115,12,236),212,u);glow(x,y,291,(151,66,248),19,1-u)
 # serrated event horizon around an occluding eyelid
 def profile(i):return (1-abs(i/rx)**2)**1.55
 for side in [-1,1]:
  for j in range(6):
   pts=[]
   for i in range(-int(rx),int(rx)+1,3):
    b=profile(i)
    pts.append((x+i*1.17,y+side*(ry*(.95+.102*j)*b+u*7*sin(i*.044+t*2+j)*sin(i*.023+j))-i*.035))
   D.lines(f,[(136,75,178),(61,25,99),(64,34,113),(100,44,170),(72,27,117),(98,40,154)][j],False,pts,1)
 for i in range(-int(rx),int(rx)+1):
  h=profile(i)*ry
  for m,c in [(1.07,(9,4,21)),(1.018,(227,127,255)),(.985,(22,6,42)),(.84,(43,14,69)),(.64,(66,21,99)),(.43,(84,26,123))]:
   line(x+i,y-h*m-i*.035,x+i,y+h*m-i*.035,c)
 # visible slice of the iris
 save=f;f=p.Surface((166,166));f.fill((1,0,0));f.set_colorkey((1,0,0))
 for r,c in [(77,ink),(72,(85,26,135)),(65,(154,38,215)),(51,(199,73,255)),(41,(255,134,116)),(32,warm),(25,cream)]:dot(83,83,r,c)
 rng=R(70)
 for j in range(150):
  a=j*2*pi/150+t*.038;rr=rng.uniform(26,65);b=rng.uniform(.14,.42)
  line(83+cos(a)*rr,83+sin(a)*rr,83+cos(a)*rr*(1-b),83+sin(a)*rr*(1-b),rng.choice([(148,42,190),(255,197,135),(246,124,255)]),rng.randint(1,2))
 for w,c in [(eyew+3,cream),(eyew+1,(53,7,68)),(eyew,(6,2,16))]:
  for i in range(-62,63):
   z=w*(1-abs(i/63)**1.4)**.75
   line(83-z,83+i,83+z,83+i,c)
 dot(73,51,7,(255,244,253));dot(82,57,2,cream);dot(98,105,3,lilac)
 iris=f;f=save
 for i in range(166):
  q=int(eyex)+i-83
  if abs(q-x)>=rx:continue
  h=int(profile(q-x)*ry*.973)
  if h>0:f.blit(iris,(q,y-h-int((q-x)*.035)),(i,83-h,1,h*2))
 for i in range(65):
  a=i*1.616+t*.19;d=(i*713.87-t*46)%120
  X=x+(rx+d)*cos(a);Y=y+(ry+d*.55)*sin(a)
  if i%3==0:line(X,Y,X+6*cos(a),Y+3*sin(a),mix((35,16,66),lilac,u*.82))
  else:dot(X,Y,1,mix(ink,lilac,u*.67))
 glow(eyex,y,95,(201,63,13),85,u*.44)
def rain():
 r=R(526)
 for j in range(1080):
  v=r.uniform(.3,1);X=(r.random()*W-110*v*t)%W;Y=(r.random()*H+480*v*t)%H
  if Y>G or (483<X<640 and Y>249):continue
  line(X,Y,X-v*2,Y+v*8,mix((39,47,79),(114,139,181),v*v*.76))
 for i in range(65):
  x=r.randrange(W)
  if 483<x<640:continue
  h=int((t*21+i*1.9)%8)
  if h<4:line(x-h,G-1,x,G-1-h//2,(132,155,179))
def fire(x,y,z,seed):
 r=R(seed)
 for j in range(20):
  a=(t*r.uniform(.6,1.2)+r.random())%1
  X=x+z*(r.uniform(-16,16)*(1-a)+a*13+3*sin(j+t*9));Y=y-z*45*a
  dot(X,Y,z*(1-a)*9,mix((254,104,14),(85,29,46),a))
  if a<.5:dot(X,Y,z*(1-a)*6,mix(cream,(255,107,6),2*a))
 glow(x,y-13*z,56*z,(224,60,7),v=.74+.2*sin(t*21+seed))
def destruction():
 if t<13.12:
  f.blit(tower,(0,0));place(tr(bell,1,6*sin(4*t)),201,169)
  glow(201,214,43,(160,103,16),v=.44)
 else:
  a=t-13.12;f.blit(tower,(172,294),(172,294,58,43))
  r=R(154)
  for k in range(45):
   X=r.randrange(141,266);Y=G-r.randrange(6,17)*max(0,1-abs(X-201)/65)
   if a>.8:rect(X,Y,r.randint(4,13),G-Y,r.choice([ink,(49,43,65),(94,79,99)]))
  for j in range(0,192,12):
   for i in range(0,72,12):
    b=max(0,a-j*.0018-r.random()*.09);X=171+i+(i-31)*b*1.82+r.uniform(-39,39)*b;Y=97+j+203*b*b-r.uniform(15,112)*b
    if Y<335:place(tr(tower.subsurface(165+i,91+j,12,12),1,b*r.randint(-315,315)),X,Y)
  b=min(1.24,a);place(tr(bell,1,-240*b),201+84*b,169+150*b*b-60*b)
  for j,(x,y,dt,z) in enumerate([(199,217,0,.91),(178,255,.22,.66),(218,288,.52,.87),(180,317,.9,1.12),(305,321,1.24,.68)]):burst(x,y,a-dt,z,j+47)
  if a>.85:fire(188,331,1.3,0);fire(231,334,.78,3)
def invasion():
 if t<15:return
 u=s(15,15.78);x,y=151,264
 glow(x,y,152,(163,18,248),v=u)
 for m,c in [(1.15,(93,23,155)),(1,lilac),(.95,(164,57,251)),(.81,(68,9,112)),(.67,ink)]:
  ellipse(x,y,52*m*u,96*m*u,c)
 r=R(28)
 for i in range(72):
  a=i*2.44+t*(1+i%3);d=r.uniform(.56,1.34)*u
  line(x+52*d*cos(a),y+95*d*sin(a),x+51*d*cos(a+.13),y+94*d*sin(a+.13),r.choice([lilac,(201,77,241),ink]))
 if t<15.7:lightning(365,135,x,y,int(t*17))
def pos(T):
 return 556-38*smooth((T-18.87)/.54)-107*smooth((T-19.25)/1.9)-83*smooth((T-22.45)/1.94),G-75*smooth((T-18.95)/.7)-48*smooth((T-19.49)/1.03)+62*smooth((T-20.67)/1.07)-39*smooth((T-21.81)/.77)+82*smooth((T-23)/1.52)
shots=[19.93,20.11,20.29,20.47,20.98,21.16,21.34,21.52,22.05,22.23,22.41,22.59,23.14,23.32,23.5,23.68,24.17,24.34,24.52]
def target(i):return [416,374,336,273,361,311,266,214,307,246,212,170,263,237,181,151,211,186,153][i],313-(i%3)*3
def mob():
 if t<15.38:return
 for i in range(26):
  start=15.42+i*.384
  if t<start:continue
  row=i%3
  if i<len(shots):
   end=shots[i]+.14;X,Y=target(i)
   if t>end:continue
   x=153+(X-153)*clamp((t-start)/(end-start))
  else:x=154+(t-start)*41
  if t>24.6 and x<226:continue
  ims=demon if i%3==1 else marine
  z=(.63 if row==2 else .89)*(1+.1*sin(i*97))*min(1,(t-start)*5)
  if z<.1:continue
  im=tr(ims[int(t*12+i)% (4 if ims==demon else 8)],z,0,True)
  if row==2:im.fill((156,147,190),special_flags=p.BLEND_RGB_MULT)
  place(im,x,G-im.get_height()/2-abs(2*sin(t*10+i)))
def hero():
 x,y=pos(t);x+=10*(1-s(4.3,5.3));bo=round(sin(t*3.7))
 if t<18.3:bo+=int(4*s(5.35,6.12)-4*s(6.42,7.3))
 if 18.6<t<19.1:bo+=round(5*sin((t-18.6)*6.28))
 if 18.94<t<24.55:
  q=.92+.13*sin(51*t)
  for d,c in [(1,(20,94,249)),(.67,ice),(.41,cream)]:
   poly([(x+8,y-25),(x+20,y-26),(x+17+17*d,y-24+q*42*d),(x+13,y-9)],c)
  glow(x+15,y-10,43,(23,145,246))
  for j in range(22):
   a=(j*.32+t*3.8)%1;dot(x+15+28*a+7*sin(j),y-20+60*a,1,ice)
 place(tr(legs,.92,-17 if y<G-4 else 0,True),x+3,y-10)
 rect(x-10,y-32+bo,22,17,(9,19,43))
 rect(x+9,y-36+bo,8,17,ink);rect(x+11,y-35+bo,4,13,(61,95,155))
 place(tr(body,1,0,True),x,y-25+bo)
 if t<18.27:
  dot(x-3,y-40+bo,9,ink);rect(x-11,y-43+bo,14,13,(159,84,60));rect(x-11,y-42+bo,10,9,(251,180,108))
  rect(x-10,y-47+bo,13,6,(74,39,37));rect(x-12,y-46+bo,14,3,(111,68,43))
  rect(x-9,y-40+bo,2,3,ink);rect(x-2,y-43+bo,7,7,(62,35,33))
  u=s(17.68,18.26);place(tr(helmet,1,12*sin(u*pi),True),lerp(526,x-4,u),lerp(305,y-42,u)-17*sin(pi*u))
 else:
  place(tr(helmet,1,0,True),x-4,y-41+bo);glow(x-11,y-40+bo,10,(255,55,12),v=clamp(.44+pulse(18.33)))
  glow(x-11,y-40+bo,37,(255,60,16),3,pulse(18.33))
 if t<18.66:
  u=s(5.1,6)-s(7.46,8)+s(18.37,18.66)
  place(tr(gun,.83,12*u,True),lerp(609,x-16,u),lerp(305,y-24+bo,u)+2*sin(u*pi))
  if u>.01:
   arm=lerp(x+15,lerp(609,x-16,u),min(1,3*u))
   line(x+3,y-24+bo,arm+4,lerp(310,y-21+bo,u),ink,8)
   line(x+3,y-24+bo,arm+4,lerp(310,y-21+bo,u),(50,81,135),5)
   rect(arm+1,lerp(307,y-24+bo,u),6,5,(115,139,175))
  if u>.5:rect(x-12+5*s(6.85,7.3),y-23+bo,8,7,(46,76,124))
  return
 i=min(range(len(shots)),key=lambda j:abs(t-shots[j]));a=t-shots[i];u,v=target(i)
 theta=atan2(v-y+26,x-u);kick=exp(-a*28) if a>=0 else 0
 theta-=.14*kick
 place(tr(gun,.91,degrees(theta),True),x-(18-kick*5)*cos(theta),y-25+bo+18*sin(theta))
 if 0<=a<.092:
  X=x-38*cos(theta);Y=y-26+38*sin(theta)
  glow(X,Y,55,(255,112,24));glow(X,Y,78,warm,5)
  poly([(X,Y-7),(X-34*cos(theta),Y+34*sin(theta)),(X,Y+8)],cream)
 for j,T in enumerate(shots):
  b=t-T
  if 0<=b<.14:
   X,Y=pos(T);Y-=26;U,V=target(j)
   l=clamp(.18+b*6);q=max(.16,l-.21)
   beam(lerp(X,U,q),lerp(Y,V,q),lerp(X,U,l),lerp(Y,V,l),2,hot)
  if 0<=b<.56:
   X,Y=pos(T);rect(X+b*59,Y-25-80*b+b*b*340,4,2,warm)
  if .14<=b<1.3:burst(*target(j),b-.14,.49 if j%4!=3 else .84,j)
 if t>24.6:burst(151,279,t-24.6,1.9,29,True)

def setpiece():
 global f
 f=base.copy();u=s(7.8,9.24);q=s(8.6,11.04)
 glow(404,128,154,(116,166,221),v=1-u);dot(404,128,27,mix(cream,(62,31,97),u));dot(414,120,24,mix((32,39,69),(69,24,105),u))
 for i in range(2):
  dx=int((t*(3+4*i)+i*266+90*q)%W)
  for j in (0,-W):f.blit(clouds[i],(dx+j,0))
 glow(372,161,436,(111,12,135),272,u*.61)
 if 7.85<t<9.63:
  a=s(7.85,8.62);lightning(404,135,405-196*a,130,int(t*11),1);lightning(404,135,405+199*a,118,int(t*11)+93,1)
 ex=401-51*s(11.51,11.85)+82*s(16.43,17.14)+18*sin((t-17)*1.6)*s(17,19)
 if t>8.23:eye(401,125,s(8.23,9.2)*.093+.907*s(9.18,10.84),ex,23-14*s(12.1,12.7)+9*s(13.1,14))
 if t>10:
  for j in [10.32,11.24,12.63,13.16,13.63,14.43,15.21,16.03,17.42,19.3,20.7,22.43,23.87]:
   if j<=t<j+.13:
    x=int(j*752)%676+80;lightning(x,0,x+79,261,int(t*22));flash((117,86,146),pulse(j,.052))
 f.blit(cities[0],(0,0))
 if t>13.2:
  for i,x in enumerate([670,365,83,472,701,269,411]):
   a=t-(13.29+i*.46)
   if a>0:fire(x,262,1.2,i);burst(x,228,a,.86,i)
 f.blit(cities[1],(0,0));f.blit(street,(0,0));destruction()
 if 11.93<t<13.51:
  v=s(11.93,13.07);glow(ex,125,99,(226,67,239),v=v);glow(ex,125,171,lilac,6,v)
  line(ex,125,201,217,(255,77,151),1)
  if t>=13.11:
   lightning(ex,125,201,217,int(t*26),2)
   beam(ex,125,201,217,16*(1-s(13.17,13.5)),(165,46,252))
 invasion()
 if t>15:f.blit(street,(0,G),(0,G,W,H-G))
 f.blit(shop,(0,0));glow(554,306,97,(94,39,5),v=.79+.06*sin(15*t))
 for x in [514,610]:glow(x,293,44,(117,51,4),v=.83+.08*sin(x+t*13))
 if t>13.12:
  glow(555,276,110,(130,6,4),v=.42+.12*sin(t*7))
  for i in range(4):
   glow(89+205*i,339,94,(235,70,19),23,v=.47+.14*cos(t*9+i))
 if t>16.27:
  burst(472,260,t-16.28,.97,8);fire(483,263,.75,8)
  if t>17.1:fire(658,328,1.4,10)
 if t<15.4:rain()
 if t>=3:
  a=sin(t*4)
  for x,y in [(481,276),(641,276)]:
   line(x,256,x+a*2,y,ink,2);rect(x-3+a*2,y,7,11,ink);rect(x-2+a*2,y+2,5,7,warm);rect(x+a*2,y+2,1,6,cream);glow(x,y+5,37,(192,93,14),v=.88+.1*sin(t*6))
  glow(516,323,59,(171,69,10),8,.52)
  for i in range(30):
   X=497+(i*19.23+t*5)%131;Y=330-(i*7+t*9)%61
   dot(X,Y,1,mix((64,40,34),(224,164,69),.45+.45*sin(i+t*3)))

 mob()
 if t>=18.95:burst(548,332,t-18.99,.43,8,True)
 if t>19.38:burst(569,231,t-19.38,1.17,11);fire(543,242,1.37,10)
 hero()
 if t>13:
  flash((255,219,255),.91*pulse(13.12,.052));flash((250,140,62),.46*pulse(14.36,.083)+.35*pulse(16.28,.08)+.43*pulse(19.4,.06)+.64*pulse(24.6,.083))
  for i in range(187):
   a=(i*.726+t*.31)%1;x=(i*117.9+a*136+12*sin(i+t*2))%840;y=338-a*312
   line(x,y,x+1,y-2,mix((79,48,92),warm,1-a))
def first():
 global f
 f=base.copy();f.blit(cities[0],(0,0));f.blit(cities[1],(0,0));f.blit(street,(0,0))
 if t<.82:
  glow(376,183,300,(105,16,193));place(tr(boss[int(t*11)%8],.97),477,214)
  for i in range(4):place(tr(marine[int(t*12+i)%8],.86),377+i*55,310)
  for i in range(3):lightning(211+i*166,0,331+i*87,326,int(t*17+i*16))
  x=192+505*t;beam(81,0,x,331,11+5*sin(23*t),(124,45,250))
  for i in range(6):burst(198+i*73,325,t-i*.144,.86,50+i,True)
  flash(lilac,.5*pulse(.08,.061))
  return 323+t*195,216,478
 if t<1.68:
  glow(396,190,340,(196,54,19));fire(542,325,2,83)
  a=t-.82;place(tr(mech[8 if a<.2 else 9],1.34),308-7*pulse(1.034),213)
  for i in range(5):
   b=a-.174-i*.135
   if 0<b<.24:
    beam(404+1310*b,213,468+1310*b,213,4,(255,135,25))
    glow(410,213,115,(255,140,32),v=exp(-b*11));glow(416,213,186,cream,6,exp(-b*15))
    burst(531,214,b-.11,1,i)
    if b<.073:poly([(400,206),(497,217),(402,222),(437,214)],cream)
  flash(warm,.55*pulse(1.008,.056))
  return 344+a*85,207,445-68*a
 a=t-1.68;u=s(1.94,2.24)
 glow(420,200,445,(230,35,9));place(tr(boss[3+int(u*5)],1.45),411,129+u*42)
 for x in [260,578]:fire(x,333,1.8,x)
 for i in range(3):lightning(316+i*87,0,212+i*164,320,int(t*13)+i,1,(229,43,19))
 # descending giant sword
 x=470-13*u;y=113+71*u
 ang=-1.63+3.71*u
 def sword(X,Y):return (x+X*cos(ang)-Y*sin(ang),y+X*sin(ang)+Y*cos(ang))
 def shape(points,c):poly([sword(*pt) for pt in points],c)
 for j in range(1,10):
  l=ang-j*.093
  if .04<u<1:
   line(x+141*cos(l),y+141*sin(l),x+141*cos(l-.11),y+141*sin(l-.11),mix(warm,hot,j*.11),20-j*2)
 for w,c in [(17,ink),(14,(255,112,32)),(11,cream),(8,(160,39,20)),(4,(255,179,47))]:
  shape([(0,-w),(142,-w),(177,0),(142,w),(0,w)],c)
 for i in range(30,141,19):shape([(i-6,0),(i,-6),(i+6,0),(i,6)],ink)
 for w,c in [(10,ink),(6,warm),(3,(106,35,27))]:
  shape([(-39,-w),(0,-w),(0,w),(-39,w)],c)
  shape([(0,-w*4),(w+8,-w*5),(w+4,0),(w+8,5*w),(0,4*w)],c)
 dot(x,y,12,ink);dot(x,y,8,warm);dot(x,y,5,hot)
 glow(*sword(134,0),98,(255,65,29),140)
 for i in range(7):burst(380+(i-3)*55,322,t-2.19-abs(i-3)*.082,1.14,i)
 flash(cream,.8*pulse(2.2,.062))
 return 403,171+47*u,438+45*u
def camera():
 if t<3:return first()
 setpiece()
 if t<13.48:
  u=s(6.69,10.27)
  return lerp(548+12*s(3,6.9),396,u),lerp(289+5*s(3,7.5),194,u)-8*s(10.5,12.97),lerp(252-34*s(3,7.4),663,u)-63*s(10.6,13.11)
 if t<15.02:return 207+23*s(13.48,14.62),209+69*s(13.48,14.64),357+77*s(13.48,14.78)
 if t<17.73:return 251+89*s(15,17.79),239,473+86*s(15,17.5)
 if t<19.33:return 547-26*s(18.72,19.33),299-44*s(18.91,19.4),169+106*s(18.78,19.43)
 x,y=pos(t);u=s(19.31,20.77)
 if 21.91<=t<23.12:return x-65,y+7,278+46*s(21.91,23.12)
 return x-101-4*u,lerp(y-33,239,u)+18*s(22.87,24.68),390+119*u-121*s(22.3,24.72)
def frame(k):
 global t
 t=k/60;x,y,w=camera()
 shake=4*(pulse(.09)+pulse(1.02)+pulse(2.21)+pulse(10.58)+pulse(14.36)+pulse(16.28)+pulse(19.4))+8*(pulse(13.12)+pulse(24.6))+sum(pulse(i+.14,.067)*2 for i in shots)
 r=R(k);x+=shake*r.uniform(-1,1);y+=shake*r.uniform(-1,1)
 h=w*.5625;X=min(W-w,max(0,x-w/2));Y=min(H-h,max(0,y-h/2))
 # Continuous dolly with hard pixel edges
 xx=(X+np.arange(1280)*w/1280).astype('int32')
 yy=(Y+np.arange(720)*h/720).astype('int32')
 out=p.Surface((1280,720))
 p.surfarray.pixels2d(out)[:]=p.surfarray.pixels2d(f)[xx[:,None],yy[None,:]]
 out.blit(vig,(0,0),special_flags=p.BLEND_RGB_MULT)
 fade=1-s(2.68,2.83)+s(3,3.24)-s(24.84,25)
 if fade<1:out.fill((round(255*fade),)*3,special_flags=p.BLEND_RGB_MULT)
 return out
vig=p.surfarray.make_surface(np.repeat((255*np.clip(1-.2*(np.linspace(-1,1,1280)[:,None]**2+np.linspace(-1,1,720)[None,:]**2)**1.6,.4,1)).astype('uint8')[:,:,None],3,axis=2))
if __name__=='__main__':
 if sys.argv[1]=='full':
  proc=subprocess.Popen(['../../obj/lastplank/bin/ffmpeg','-loglevel','error','-y','-f','rawvideo','-pix_fmt','rgb24','-s','1280x720','-r','60','-i','-','-vf','scale=1920:1080:flags=neighbor:out_color_matrix=bt709,format=yuv420p','-colorspace','bt709','-color_trc','bt709','-color_primaries','bt709','-c:v','libx264','-preset','veryfast','-crf','14','work/picture.mp4'],stdin=subprocess.PIPE)
  for k in range(1500):proc.stdin.write(p.image.tobytes(frame(k),'RGB'))
  proc.stdin.close();sys.exit(proc.wait())
 for v in sys.argv[1:]:p.image.save(p.transform.scale(frame(round(float(v)*60)),(640,360)),f'work/{v}.png')

