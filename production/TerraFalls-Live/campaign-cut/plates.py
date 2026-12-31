"""2D title design for the 1920x1080 negative; all plates in game pixels."""
from pathlib import Path
from functools import lru_cache
from PIL import Image,ImageFont,ImageDraw
import numpy as np,cv2,math
from sequence import frame
OUT='#0d0b15'
RUST='#722330'
BRASS='#b07945'
LIGHT='#ffdf9e'
PEARL='#fff3dc'
STEEL='#cbc5c5'
LINE='#784243'
def bgr(col):
    if isinstance(col,tuple):return tuple(col)
    return tuple(int(col[k:k+2],16) for k in (5,3,1))
def clip(x):return min(1.,max(0.,x))
def ease(x):
    p=clip(x)
    return p*p*(3-2*p)
def ramp(t,a,b,d=.155,e=.17):
    return ease((t-a)/d)*ease((b-t)/e)
def base(w,h):
    return np.zeros((h,w,4),np.uint8)
def put(dst,src,x=None,y=None):
    h,w=src.shape[:2];H,W=dst.shape[:2]
    x=round((W-w)*.5 if x==None else x);y=round((H-h)*.5 if y==None else y)
    assert 0<=x<=W-w and 0<=y<=H-h,(W,H,w,h,x,y)
    np.copyto(dst[y:y+h,x:x+w],src,where=src[:,:,3:]!=0)
    return dst
def resize(src,w,h=None,interp=cv2.INTER_NEAREST):
    return cv2.resize(src,(round(w),round(h if h else src.shape[0]*w/src.shape[1])),interpolation=interp)
def rect(b,x,y,w,h,c):
    if w<1 or h<1:return
    cv2.rectangle(b,(int(x),int(y)),(int(x+w-1),int(y+h-1)),(*bgr(c),255),-1)
def textblock(txt,size,metal='ivory',tracking=1,font='song',rim=1):
    # Draw in the trailer's two-pixel grid. Quantise the contours before shading.
    path,idx={'song':('Supplemental/Songti.ttc',0),'hei':('Hiragino Sans GB.ttc',2),
        'din':('Supplemental/DIN Condensed Bold.ttf',0),'display':('Supplemental/Impact.ttf',0),
        'title':('Supplemental/Georgia Bold.ttf',0)}[font]
    typ=ImageFont.truetype('/System/Library/Fonts/'+path,size*4,index=idx)
    page=Image.new('L',((len(txt)+2)*(size+tracking+2)*4,size*8))
    pen=ImageDraw.Draw(page)
    x=0
    for c in txt:
        pen.text((x,0),c,fill=255,font=typ)
        x+=round(typ.getlength(c)+tracking*4)
    x0,y0,x1,y1=page.getbbox()
    glyph=np.asarray(page.crop((x0,y0,x1,y1)))
    glyph=resize(glyph,glyph.shape[1]/4,glyph.shape[0]/4,cv2.INTER_AREA)
    ink=np.pad(glyph>83 if font=='song' else glyph>102,((rim+2,rim+5),(rim+3,rim+3))).astype(np.uint8)
    h,w=ink.shape
    out=base(w,h)
    edge=cv2.dilate(ink,np.ones((2*rim+1,2*rim+1),np.uint8))
    metalcol={
      'ivory':('#94838c','#ebd9be','#fff6e0','#fffce9','#d6b299','#98534b','#482537'),
      'gold':('#864732','#e7a953','#ffe2a2','#ffefbd','#e5a456','#944329','#431f25'),
      'voice':('#a39caa','#f7eddf','#fff9ea','#fff7e3','#e3ddd0','#a69798','#422b3b'),
      'blue':('#426578','#8accdc','#c8f2ee','#fcfff9','#88c2d7','#485579','#1d2037'),
      'red':('#a63e36','#ffc171','#ffdec1','#ffecd1','#f89055','#b34632','#68213c')
    }[metal]
    def over(mask,c):
        out[mask>0]=(*bgr(c),255)
    over(np.maximum(edge,np.roll(edge,3,axis=0)),OUT)
    over(np.roll(ink,2,axis=0),metalcol[6])
    over(np.roll(ink,1,axis=0),metalcol[5])
    v=(np.arange(h)[:,None]-rim-2)/max(1,h-2*rim-7)
    over(ink,metalcol[2]);over((v>.53)*ink,metalcol[1]);over((v>.82)*ink,metalcol[4])
    over(ink*(1-np.roll(ink,-1,axis=0)),metalcol[0])
    over(ink*(1-np.roll(ink,1,axis=0)),metalcol[3])
    return out
def wing(w=92,c=BRASS):
    # Gold stepped wing, halved to leave a transparent centre.
    b=base(w,36)
    for k,n in enumerate([w,w*.69,w*.37]):
        n=int(n)
        y=11+6*k
        for j in range(n):
            u=int(4*(j/w)**1.8)
            rect(b,j,y-u-1,1,7,OUT)
            rect(b,j,y-u,1,3,c)
            rect(b,j,y-u,1,1,LIGHT if k==0 else c)
            rect(b,j,y-u+3,1,1,LINE)
    return b
def star(n=24):
    b=base(n,n)
    for j in range(n):
        d=abs(j-n//2)
        w=max(0,round(.5*(n//2-d)**1.3))
        if d<2:w=n-3
        w=min(w,n-3);x=(n-w)//2
        rect(b,x,j,w,1,BRASS)
        rect(b,x+2,j,w-4,1,LIGHT)
    return b
def herald(lozenge,sz=86):
    w=wing(sz);d=star(20)
    b=base(lozenge.shape[1]+2*(sz+36),max(44,lozenge.shape[0]+12))
    put(b,lozenge)
    put(b,w,0);put(b,w[:,::-1],b.shape[1]-w.shape[1])
    put(b,d,sz+5);put(b,d,b.shape[1]-sz-25)
    return b
def radio(green):
    icon=base(42,38)
    col='#85e9bb' if green else '#ff8f56'
    for j,h in enumerate([5,12,21,10,30,19,7]):
        x=3+j*5
        rect(icon,x-1,(38-h)//2-1,5,h+3,OUT)
        rect(icon,x,(38-h)//2,3,h,col)
        rect(icon,x,(38-h)//2,3,2,PEARL)
    return icon
def lineplate(parts,gap=8,dy=0):
    w=sum(p.shape[1] for p in parts)+gap*(len(parts)-1)
    h=max(p.shape[0] for p in parts)
    b=base(w,h+4);x=0
    for i,p in enumerate(parts):
        put(b,p,x,(h-p.shape[0])/2+2+(dy if i!=0 else 0))
        x+=gap+p.shape[1]
    return b
def window(b):
    # Fade is part of the composite, never a solid intertitle.
    h,w=b.shape[:2]
    out=base(w+65,h+6)
    put(out,b)
    return out
@lru_cache(None)
def graphic(key):
    if key=='place':
        return herald(textblock('黑钟城区',31,'ivory',5),64)
    if key in ('danger','clear'):
        return lineplate([radio(key=='clear'),textblock('工坊里还有人！' if key=='danger' else '最后一人已撤离。',29,'voice',2,'hei')],gap=9)
    if key=='cease':
        return lineplate([radio(False),textblock('先别开火！',30,'voice',2,'hei')],gap=9)
    if key in ('salvo','pods','choir'):
        return herald(textblock(dict(salvo='指挥炮阵齐射',pods='击碎腐脉心囊',choir='打断致命合唱')[key],31,'ivory',3),73)
    if key=='fire':
        return herald(textblock('开火',46,'gold',9),68)
    if key in ('arsenal','legions'):
        return lineplate([textblock('110' if key=='arsenal' else '24',42,'gold',2,'display'),
                         textblock('件武器' if key=='arsenal' else '支军团',28,'ivory',3)],gap=3)
    if key.startswith('kit'):
        i=int(key[-1]);n=('Chainsword','Bolter','PlasmaGun','ThunderHammer')[i]
        icon=cv2.imread(f'../../../Warhammer40kMod/Content/Items/Weapons/{n}.png',-1)
        if icon.shape[0]>56:icon=resize(icon,48)
        return lineplate([icon,textblock(('链锯剑','爆弹枪','等离子枪','雷霆战锤')[i],26,'ivory',2,'hei')],gap=10)
    if key.startswith('group'):
        i=int(key[-1]);c=['#c1e4ec','#a9d657','#54a6f4','#f55f3a'][i]
        # Hanging, notched pennant in the colour of the kit on screen.
        b=base(38,48)
        rect(b,2,2,34,5,OUT);rect(b,2,2,34,3,BRASS);rect(b,3,2,32,1,LIGHT)
        for j in range(29):
            h=28+round(abs(j-14)*.70)
            rect(b,j+5,5,1,h+2,OUT);rect(b,j+5,5,1,h,c)
            if j>2 and j<26:rect(b,j+5,5,1,h-3,'#302235')
        put(b,star(20),None,8)
        return lineplate([b,textblock(('白色伤疤','火蜥蜴','极限战士','圣血天使')[i],26,'ivory',2,'hei')],gap=12)
    if key=='knight':return herald(textblock('驾驶帝国骑士',34,'ivory',4))
    if key=='domains':
        a=herald(textblock('四重神域',48,'ivory',8,rim=2),110)
        z=lineplate([textblock(t,22,'gold',4,'hei') if t else star(11) for t in ['恐虐','','纳垢','','色孽','','奸奇']],8)
        b=base(a.shape[1],a.shape[0]+z.shape[0]+4);put(b,a,None,0);put(b,z,None,a.shape[0]+4);return b
    if key=='mirror':return herald(textblock('用棱镜反射光束',31,'ivory',3),73)
    if key=='seal':return herald(textblock('装配动力甲',31,'ivory',3),73)
    if key=='brand':return lineplate([textblock('泰拉瑞亚',27,'ivory',4),star(17),textblock('战锤',27,'ivory',4),textblock('40K',33,'gold',1,'display')],6)
    if key=='edition':return lineplate([textblock('tModLoader',22,'gold',2,'title'),textblock('模组',20,'gold',2,'hei'),star(10),textblock('v2.0.0',23,'gold',2,'title')],7)
    if key=='star':return star(24)
    if key=='logo':
        return cv2.imread('../takes/iron/TerraFalls-Title.png',-1)
    raise ValueError(key)

