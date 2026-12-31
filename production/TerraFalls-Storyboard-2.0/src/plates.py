"""Draw the static 16:9 cinematic blocking diagrams. No raster footage is composited."""
from pathlib import Path
from math import sin,cos,pi
from random import Random
import html, json
BASE=Path(__file__).resolve().parents[1]
OUT=BASE/'plates'
OUT.mkdir(exist_ok=True)
INK='#090b16'
COAL='#161729'
COPPER='#be643e'
GOLD='#f9b868'
HOT='#fff1b1'
FIRE='#ec6638'
VIO='#b674ff'
MECH='#353447'
def path(d,col,attr=''):return f'<path fill="{col}" d="{d}" {attr}/>'
def box(x,y,w,h,c):return f'<rect x="{x}" y="{y}" width="{w}" height="{h}" fill="{c}"/>'
def stroke(d,c,w=1):return f'<path d="{d}" stroke="{c}" stroke-width="{w}" fill="none"/>'
def ring(x,y,r,ry,c,t=1):return f'<ellipse cx="{x}" cy="{y}" rx="{r}" ry="{ry}" fill="none" stroke="{c}" stroke-width="{t}"/>'
def orb(x,y,r,c,ry=None):return f'<ellipse cx="{x}" cy="{y}" rx="{r}" ry="{ry if ry is not None else r}" fill="{c}"/>'
def group(obj,x=0,y=0,z=1,rot=0,alpha=1,flip=False):
    return f'<g transform="translate({x} {y}) rotate({rot}) scale({-z if flip else z} {z})" opacity="{alpha}">{obj}</g>'
def use(name,*args,**kw):
    return group(f'<use href="#{name}"/>',*args,**kw)
def grad(id,cols,rad=False):
    tag='radialGradient' if rad else 'linearGradient'
    a='' if rad else ' x1="0" y1="0" x2="0" y2="1"'
    return f'<{tag} id="{id}"{a}>'+''.join(f'<stop offset="{off}%" stop-color="{c}" stop-opacity="{alpha}"/>' for off,c,alpha in cols)+f'</{tag}>'
def blaze(x,y,r,mode='sun',ry=None):return orb(x,y,r,'url(#'+mode+')',ry)
def sparks(n,x1,y1,x2,y2,dx=0,palette=(GOLD,FIRE,HOT,COPPER)):
    return ''.join(box(rng.randint(x1,x2),rng.randint(y1,y2),rng.choice([1,1,2])+dx,1,rng.choice(palette))for _ in range(n))
def ray(x0,y0,x1,y1,w=2,col=GOLD,hot=HOT):
    return group(stroke(f'M{x0} {y0}L{x1} {y1}',col,w*4),alpha=.19)+stroke(f'M{x0} {y0}L{x1} {y1}',col,2*w)+stroke(f'M{x0} {y0}L{x1} {y1}',hot,w)
def glow(x,y,r=15,c=HOT,mode='sun'):
    return blaze(x,y,r,mode)+box(x-1,y-1,3,3,c)+box(x-r//2,y,r,1,c)
def soldier():
    return (path('M-8 0V-3H-6V-8H-9V-17H-5V-19H-3V-23H3V-22H5V-16H8V-14H18V-10H11V-8H4V-5H6V-2H8V0H1V-5H-1V-3H-3V0Z',INK)
     +path('M-5 -15V-18H-2V-22H3V-21H-1V-18H4V-17H6V-15Z',COPPER)
     +path('M-7 -16H-5V-18H0V-16H2V-12H-6Z',MECH)
     +box(-6,-17,6,1,GOLD)+box(1,-20,4,1,'#ff7755')+box(8,-14,10,1,GOLD)+box(5,-11,5,1,COPPER)+box(2,-8,2,3,MECH)+box(-8,-15,1,4,FIRE))
def swarm():
    return (path('M-12 -15L-9 -21L-4 -22L1 -18L8 -15L12 -17L17 -23L15 -14L8 -11L5 -9L10 -5L11 0L7 -5L-1 -7L-4 0H-7L-5 -8L-9 -12L-15 -5L-14 -10L-8 -16Z',INK)
     +path('M-12 -16L-8 -21H-4L0 -18L-6 -19ZM2 -16L8 -15L7 -14Z',COPPER)+box(-10,-16,3,1,'#e692ea')+stroke('M-3 -15L-12 -24L-22 -13L-14 -20',INK,2))
def knight():
    return (path('M-26 0V-6H-22L-25 -19V-29L-18 -38H-25V-45H-32V-57H-28V-69H-23V-73H-15V-79H-8V-72H-5V-76H11V-73H20V-70H27V-65H31V-55H25V-50H48V-46H54V-39H23V-32H14L20 -26V-18H17V-6H24V0H6V-4H8L4 -18L-3 -21L-9 -14L-11 -6H-8V0Z',INK)
    +path('M-25 -55V-65H-21V-69H-7V-64H-4V-54ZM0 -66V-73H12V-70H21V-67H25V-62H27V-57H18V-62H12V-66Z',MECH)
    +path('M-25 -63V-66H-22V-70H-8V-68H-19V-65H-23V-62ZM-3 -74H10V-72H0V-67H-3ZM20 -68H24V-65H27V-62H25Z',GOLD)
    +path('M-24 -56H-7V-52H-21V-48H-25ZM-18 -35H-9L-16 -26H-22ZM7 -30H13L19 -24V-19H13ZM25 -49H48V-47H25Z',COPPER)
    +box(-17,-61,8,2,INK)+box(-14,-64,2,9,INK)+box(8,-60,6,2,'#fff2ac')+box(18,-48,5,6,FIRE)+box(23,-39,10,2,MECH)+box(36,-43,14,1,GOLD)+box(-20,-19,6,9,MECH)+box(-19,-18,4,2,COPPER)+box(-25,-5,15,1,COPPER)+box(7,-5,16,1,COPPER)+box(-14,-79,6,2,GOLD)+box(-21,-74,5,1,COPPER))
def make_defs():
    return ('<defs>'+grad('night',[(0,'#0b1024',1),(53,'#242050',1),(84,'#654578',1),(100,INK,1)])
    +grad('war',[(0,'#0a0e1a',1),(39,'#432739',1),(68,'#c75b42',1),(90,'#f5a353',1),(100,INK,1)])
    +grad('sun',[(0,'#fff9d0',.98),(13,'#ffab47',.94),(50,'#ff5b1c',.41),(100,'#ff2b10',0)],True)
    +grad('warp',[(0,'#ffdcff',1),(14,'#e994ff',.94),(50,'#a052fd',.52),(100,'#8500ff',0)],True)
    +grad('aqua',[(0,'#faffff',1),(10,'#6bf4fe',.98),(48,'#19bbfa',.4),(100,'#1056ff',0)],True)
    +f'<g id="troop">{soldier()}</g><g id="beast">{swarm()}</g><g id="bot">{knight()}</g></defs>')
def hills(y,col,dy=18):
    pts=' '.join(f'{x} {y+rng.randint(-dy,dy)}' for x in range(-20,441,20))
    return path(f'M-30 245 L{pts} V240Z',col)
def cloud(x,y,c,w):
    return group(path('M0 3H5V1H16V-2H22V-4H38V-3H41V-1H53V1H74V2H48V4H18V3Z',c),x,y,w)
def sky(nite=False):
    return box(0,0,400,225,'url(#night)' if nite else 'url(#war)')+sparks(80,0,0,400,132,palette=['#534359','#6c5473','#363045','#635380'])+''.join(group(cloud(rng.randint(-42,356),rng.randint(4,114),INK,rng.uniform(.48,1.84)),alpha=.32) for i in range(16))
def block(x,y,w,h,col,lit=True):
    s=box(x,y,w,h,col)+path(f'M{x-2} {y}L{x+w//2} {y-w//3}L{x+w+2} {y}Z',col)
    if w>15:s+=box(x+4,y-w//3-4,3,10,col)+box(x,y+1,w,1,MECH)
    if lit:
        for k in range(x+3,x+w-3,5):
            for j in range(y+5,y+h-5,9):
                if rng.random()>.58:s+=box(k,j,2,rng.choice([3,4]),rng.choice((GOLD,COPPER,MECH)))
    return s
def city(y=163,lit=True,damaged=False):
    s=''
    for i in range(2):
        x=-23
        while x<400:
            w=rng.randrange(10,24) if i==0 else rng.randrange(16,32)
            h=rng.randrange(33,55) if i==0 else rng.randrange(18,39)
            if damaged:h=h*2//3
            s+=block(x,y-h,w,h,'#242338' if i==0 else '#121426',lit)
            x+=w+rng.randrange(1,5)
    s+=box(0,y,400,74,INK)+box(0,y,400,2,'#524051')+box(0,y+3,400,1,'#302536')
    for x in range(0,400,21):
        s+=box(x,y+5,5,17,'#262334')+path(f'M{x} {y+5} h19 l-4 2 h-10 v5Z','#302738')
    return s
def clockface(x,y,r):
    s=orb(x,y,r,INK)+ring(x,y,r,r,COPPER,2)+ring(x,y,r-2,r-2,GOLD)
    for a in range(0,360,30):
        s+=group(box(-.55,2-r,1.1,max(1,r//7),HOT),x,y,1,a)
    return s+stroke(f'M{x-r*.48} {y-r*.24}L{x} {y}V{y-r*.67}',HOT,1.3)+orb(x,y,1,GOLD)
def tower(rot=0,lit=True):
    s=path('M-14 0V-45H-12V-65H-14V-69H-11V-83H-13V-86H-10L-6 -91L0 -111L6 -91L11 -86H14V-83H11V-69H14V-65H12V-45H14V0Z',INK)
    s+=path('M-10 -84L0 -107L9 -84Z','#312638')+box(-13,-68,26,2,COPPER)+box(-12,-84,24,1,'#73505b')+box(-12,-43,24,1,'#7b4b3b')+box(-10,-40,2,40,'#41313c')+box(9,-41,2,41,MECH)
    if lit:s+=box(-5,-23,10,17,COPPER)+box(-3,-21,6,15,GOLD)+blaze(0,-16,20)
    s+=box(-7,-81,14,11,'#442433')+box(-4,-78,8,6,COPPER)+box(-6,-73,12,2,GOLD)+clockface(0,-55,9)
    return group(s,106,163,1,rot)
def moon(x=233,y=63):
    return orb(x,y,9,'#eee0d9')+orb(x-3,y-1,8,'#2c2751')
def rim():
    return path('M0 225V187L24 179L37 187L58 182L70 190L123 201L158 211H232L285 196L320 199L330 183L352 187L400 164V225Z','#070911')
def ground():
    return hills(135,'#5d3340',16)+hills(154,'#382438',11)+hills(176,COAL,8)+hills(191,INK,5)
def toplevel():
    return '<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 400 225" width="1600" height="900" shape-rendering="crispEdges" role="img">'
def finish(key,svg):
    (OUT/(key+'.svg')).write_text(toplevel()+DEFS+svg+'</svg>')
DEFS=make_defs()
rng=Random(405)
def eye(x=225,y=72,pupil=0,open_height=1):
    s=blaze(0,0,175,'warp',83)
    for z,c in [(1.04,'#744190'),(1.015,'#270d48'),(1,INK),(.92,'#361451'),(.84,'#1c123e')]:
        s+=group(path('M-156 0L-136 -3L-112 -17L-61 -35L-29 -42H28L67 -35L117 -16L145 -4L162 -2L113 10L62 32L34 39H-37L-78 29L-117 11Z',c),0,0,z)
    for side in (-1,1):
        for i in range(9):
            q=rng.randrange(40,140)
            s+=stroke(f'M{side*q} {-int(40-q/4)} l{side*14} -6 l{side*12} 1 l{side*16} -8',rng.choice(['#110f24','#603372',INK]),1)
    s+=blaze(pupil,1,92,'warp',46)+orb(pupil,0,36,'#531ca4')+ring(pupil,0,34,34,VIO,2)
    for i in range(0,360,5):
        s+=group(box(-1,-33,2,rng.randint(3,17),rng.choice((VIO,'#f2bcff','#4618a0','#cd91fe','#9561d2'))),pupil,0,1,i)
    s+=orb(pupil,0,20,'#f2b2f4')+orb(pupil,0,18,GOLD)+blaze(pupil,0,23)
    s+=group(path('M0 -34L7 -17L10 0L7 19L0 34L-9 12L-10 -4L-7 -17Z',INK),pupil,0)
    s+=box(pupil+11,-21,3,5,'#fffbff')+box(pupil+15,-18,2,2,'#fffbff')
    return f'<g transform="translate({x} {y}) scale(1 {open_height})">{s}</g>'
def fracture(x,y,n,c=HOT):
    ans=''
    for _ in range(n):
        z=rng.randrange(12,49)
        ans+=group(path(f'M-1 -{z}l-2 -6l2 1l1 -8l2 8Z',rng.choice((c,COPPER,INK,'#9a7170'))),x,y,1,rng.randrange(360))
    return ans
def explosion(x,y,r):
    s=blaze(0,0,68)
    for _ in range(13):
        X=rng.randrange(-21,22);Y=rng.randrange(-15,9)
        s+=orb(X,Y,rng.randrange(6,18),rng.choice((FIRE,'#f78132','#9c4231')))
    s+=blaze(0,-3,40)+path('M-40 4L-16 -3L-25 -20L-11 -11L-6 -36L0 -17L8 -26L5 -8L27 -20L14 -6L51 -3L3 3L-5 5Z',HOT)
    return group(s+fracture(0,0,23),x,y,r)
def barrel():
    s=sky()+ground()
    s+=path('M-8 38L57 12L160 0H272L299 18L342 26L362 119L302 173L222 201H132L113 180H68L29 160H-8Z',INK)
    s+=path('M0 46L90 17L133 3H204L116 37H87L47 53H0ZM0 73L109 44L128 106L69 142L0 146Z','#352c3b')
    s+=path('M0 155H50L90 142L150 202L79 179H0ZM0 43L101 11H129L60 34Z','#824438')
    for i in range(5):
        s+=stroke(f'M{44+i*9} 64l11 48',INK,4)
    s+=stroke('M0 60L108 34L132 10',GOLD,2)
    s+=box(6,156,41,16,INK)+box(12,161,28,3,FIRE)
    for r,c in [(103,INK),(92,COPPER),(87,COAL),(77,INK),(64,'#743730'),(57,INK)]:
        s+=orb(232,101,r,c,int(r*.94))
    for a in (5,125,245):
        p=path('M-42 -95L0 -108L52 -90L39 -63L8 -53L-30 -58Z',INK)+path('M-36 -94L1 -101L47 -88L36 -70L4 -62L-28 -66Z',MECH)+stroke('M-25 -68L-4 -65L26 -70',GOLD,3)
        s+=group(p,232,101,1,a)
    for a in range(0,360,15):
        s+=group(box(-2,-55,4,26,GOLD)+box(-1,-49,2,14,HOT),232,101,1,a+5)
    s+=blaze(232,101,91)+orb(232,101,21,HOT)+ray(75,102,400,102,1)
    return s+sparks(55,0,0,399,224,4)
def opening():
    finish('barrel',barrel())
    s=sky()+ground()
    for x,y,z in [(276,133,.65),(167,156,1.24),(39,195,2.38)]:
        s+=use('bot',x,y,z)+ray(x+54*z,y-43*z,421,y-51*z,2*z)+explosion(int(x+55*z),int(y-43*z),z*.41)
    for x in range(-10,436,43):s+=use('troop',x,221,1.7)
    finish('volley',s+sparks(54,3,26,396,198,8))
    s=sky()+blaze(204,97,173)+ground()+ring(202,31,140,139,COPPER,2)+ring(202,31,118,118,GOLD)
    h=path('M-82 -39L-91 16L-66 47L-41 40H58L70 27L77 -41Z',INK)
    for x in [-58,-30,-2,26]:
        h+=box(x,-13,26,49,MECH)+box(x,18,26,12,'#8d3f2e')+box(x,29,23,2,GOLD)+box(x+1,-10,3,18,COPPER)
    h+=path('M-100 42L-83 54L-26 49L-10 57H12L28 49L83 54L100 42L90 65L34 62L18 73H-16L-32 60L-82 65Z',INK)+stroke('M-90 56L-27 55L-15 65H14L27 55L88 56',GOLD,2)
    h+=path('M-18 73L-14 132L0 164L16 131L18 73Z',COPPER)+path('M-11 73V128L0 159L5 90V73Z',INK)+stroke('M-12 73V130L0 163L15 130V75',HOT,2)
    s+=group(h,202,-2)+blaze(202,161,39)+use('troop',199,188,.61)+rim()
    finish('sword',s+sparks(36,15,0,377,182))
    s=sky(True)+path('M-45 186L115 152L271 169L434 106V225H0Z',COAL)
    for n in range(8):s+=stroke(f'M-42 {174+n*3}L116 {142+n*3}L269 {159+n*3}L416 {109+n*3}',rng.choice([INK,MECH,COPPER]),2)
    s+=ring(205,152,139,37,'#50dce9',1)+ring(205,152,87,25,'#acf7fa',2)+blaze(205,146,131,'aqua',68)+ray(222,-7,205,152,10,'#40caf6','#defbff')+glow(205,150,66,'white','aqua')
    finish('orbit',s+sparks(62,65,105,351,189))
    s=box(0,0,400,225,INK)+path('M-40 119L45 18L162 0H381L409 20V97L307 57L153 77L102 125L32 160ZM59 213L149 143L282 127L400 158V231H41Z',MECH)
    s+=path('M0 75L126 7L242 0L144 14ZM35 223L138 139L273 124L357 141L162 148L78 225Z',COPPER)
    s+=path('M67 132L155 84L270 69L367 97L263 110L151 124Z','#9e2636')+blaze(193,102,99,'sun',35)+stroke('M92 125L173 98L266 84L355 98',GOLD,3)+orb(218,98,12,HOT)+orb(219,99,9,INK)+glow(229,96,12)
    finish('breath',s+sparks(13,0,92,387,212,2))
def firstact():
    for idx,key in enumerate(('slit','eye','look','blackout','bell','collapse','smoke')):
        rng.seed(5)
        s=sky(True)
        if idx==0:s+=moon()+blaze(214,70,44,'warp',29)+path('M211 41L217 65L214 97L211 77L195 85L211 68Z',INK)+stroke('M211 42L217 65L214 93','#c588ff',1)
        elif idx<6:
            s+=eye(224,70,(0,1,-9,-22,-22,-22,-22)[idx])
        s+=city(lit=idx<3,damaged=idx>=5)
        if idx<5:s+=tower([0,0,0,0,-9][idx],idx<3)
        if idx==5:
            s+=group(block(0,0,22,49,INK),97,147,1,-39)+group(block(0,0,19,40,INK),54,124,1,40)
            s+=group(clockface(0,0,10),101,151,1,-32)
        if idx==2:s+=blaze(211,147,31,'warp')+stroke('M214 88L211 146',VIO,.9)
        if idx in (3,4):
            s+=ray(203,70,106,105,1 if idx==3 else 3,VIO,'#ffedff')+glow(106,105,23 if idx==3 else 48,HOT,'warp')+fracture(106,105,13+idx*5)
        if idx==4:
            s+=group(path('M-7 -6V-10L-3 -15H4L7 -10V-6L12 1H-12Z',GOLD)+box(-11,2,22,2,COPPER)+box(-2,3,4,4,GOLD),91,151,1,-21)
            s+=stroke('M94 81L89 89L90 117L97 124L93 140',MECH,2)
        if idx==5:
            for i in range(27):
                x=rng.randint(-25,153);y=rng.randint(130,174)
                s+=orb(x,y,rng.randint(9,34),rng.choice(['#534567','#736282','#3f3950','#302e44']))
            s+=fracture(166,147,29)+explosion(50,136,.76)
        s+=use('troop',195 if idx<2 else 211,163,.98)
        if idx in (0,1):
            for j in (0,1,2):
                s+=box(209+j*8,140,6,6,'#313666')+box(209+j*8,140,5,1,'#89b2e8')
        if idx==6:
            s+=blaze(211,133,154,'warp',141)
            for x in [25,103,159,196,241,287,358]:s+=use('troop',x,165,.96,0,.8,True)
            for x in range(-10,420,37):
                s+=group(orb(x,rng.randrange(152,192),rng.randrange(23,36),'#877497'),alpha=.64)
            s+=group(boots(),357,185,.87,-2,1,True)+group(boots(),139,174,.49,13,.95,True)
            s+=sparks(29,32,139,371,188,3)
        s+=rim()+sparks(10 if idx<3 else 46,0,98,391,218)
        if idx==4:s=group(s,-32,-62,1.45)
        finish(key,s)
def wipes():
    s=sky(True)+city()+tower()
    s+=clockface(189,113,91)+blaze(220,100,170,'sun',137)
    s+=path('M194 0H400V225H185L228 189L216 156L228 135L190 109L210 82L199 42L214 28Z','#204d48')
    s+=path('M178 223L195 110L239 -2L278 18L268 47L294 41L242 105L316 84L368 96L313 121L241 131L266 143L336 168L278 173L323 194L224 182Z','#63985c')
    for y,x in [(11,268),(57,282),(99,311),(131,300),(161,337),(186,246)]:
        s+=stroke(f'M195 112L{x} {y}',HOT,1)
    s+=stroke('M195 225L195 110L228 0',HOT,4)+blaze(197,112,36)+orb(205,111,22,'#d5d268')+orb(200,110,15,'#c67634')+glow(194,108,16)
    finish('match',s)
    s=sky()+box(0,150,400,75,INK)+path('M-6 119H354L324 144L285 156L276 225H124L114 157L55 151Z',COAL)+box(38,118,320,6,COPPER)
    s+=path('M91 -1H290V81L270 95H109L91 80ZM319 47H399V70H319Z',INK)+box(124,0,135,76,MECH)+box(119,79,148,4,COPPER)
    s+=ring(192,65,37,37,GOLD,2)+ring(192,65,30,30,COPPER,4)+stroke('M175 47L192 55L210 47L192 81Z',GOLD,4)
    s+=box(96,106,191,13,FIRE)+box(103,108,177,6,HOT)+blaze(188,112,188,'sun',55)+sparks(89,20,65,374,157,5)
    finish('seal',s)
    s=sky(True)+ground()+blaze(202,120,185,'aqua')
    s+=group(ray(-240,0,240,0,8,'#4db7ef','white'),201,111,1,-21)
    s+=group(box(-234,7,463,36,INK)+box(-230,7,460,3,GOLD)+box(-230,35,460,3,COPPER)+''.join(orb(x,19,3,COPPER)for x in range(-210,212,24))+path('M0 6L14 11L3 20L13 26L-4 43L-7 28L-18 22Z',GOLD),201,111,1,-21)
    s+=blaze(204,115,70)+fracture(204,115,24)
    finish('bridge',s)
def banner(x,y,h,flip=False):
    s=box(-1,-53,2,53,INK)+path('M-2 -58L2 -53H-3ZM0 -51L-32 -56L-28 -50L-39 -47L-24 -46L-26 -40L-9 -40L0 -36Z','#532234')
    s+=stroke('M-24 -48L-10 -44L-8 -50',GOLD,1)
    return group(s,x,y,h/53,0,1,flip)
def ranks(count,x0,x1,y,z,name,spread=3):
    return ''.join(use(name,x0+i*(x1-x0)//count,y+rng.randint(-spread,spread),round(z*rng.uniform(.86,1.08),2))for i in range(count))
def boots():
    q=path('M4 -197H99L106 -162L102 -145L118 -133L112 -91L99 -80L104 -58L123 -34L171 -29L183 -16L176 0H14L7 -15L11 -40L22 -51L12 -82L1 -89L-3 -126L10 -141Z',INK)
    q+=path('M6 -130L23 -145H95L108 -132V-108L93 -100L84 -77L32 -77L23 -91L7 -99ZM25 -69H78L87 -48L69 -29H28L14 -36ZM28 -24L97 -27L111 -36L121 -27L168 -23L175 -15H104V-11H18Z',MECH)
    q+=path('M9 -112L17 -129H94L101 -116L83 -124H25L12 -110ZM87 -59L103 -54L112 -37L95 -40ZM130 -26H168L177 -17L167 -20H136Z',COPPER)
    q+=stroke('M10 -130L21 -143H94L108 -132M105 -91L99 -79L105 -61M123 -34L170 -29',GOLD,2)
    for x in range(15,172,17):q+=box(x,-5,6,6,COAL)
    return q
def ship():
    return (path('M-200 -2L-155 -10L-119 -11L-118 -18L-35 -18L-28 -30H-17L-9 -43V-67H-4V-49H3V-36H8V-29H33V-45H38V-27H49V-20H114V-15H137V-21L158 -14V14L144 22H133V17H94L73 21H-19V25L-95 18L-131 14L-145 10L-180 12Z',INK)
    +path('M-194 -1H-133V-6H-23V-1H68L116 -11L130 -6L88 3L31 4L-7 7L-112 5L-136 10Z',MECH)
    +''.join(box(x,8,9,2,GOLD)for x in range(-116,112,16))+stroke('M-184 3L-32 14H67L111 6',COPPER,2))
def endwar():
    rng.seed(611)
    s=sky()+ground()+ranks(14,-14,419,155,2.3,'troop')+blaze(202,163,157,'sun',39)
    s+=group(clockface(0,0,39),272,183,.93,21)+group(boots(),-66,143,1,8)+group(boots(),95,184,1.56,-6)
    finish('boot',s+sparks(74,13,107,390,190,5)+rim())
    s=sky()+blaze(309,108,130)+ground()
    for y,z in [(136,.54),(147,.81),(169,1.3),(194,2.2)]:
        s+=ranks(18,int(-30*z),420,y,z,'troop',5)
    for x,h in [(62,111),(119,63),(205,88),(269,64),(345,89)]:s+=banner(x,167,h)
    s+=use('troop',30,240,9)+use('troop',223,226,3.6)+ray(275,176,400,166,1)+sparks(61,0,87,400,209,6)
    finish('charge',s)
    s=sky()+blaze(196,147,185)+ground()
    for i in range(4):
        s+=ranks(16,0,178-i*8,136+i*12,.47+i*.24,'troop')
        s+=ranks(18,234+i*11,415,136+i*13,.5+i*.28,'beast')
    for x,y,h in [(45,154,73),(125,154,42),(70,130,36)]:s+=banner(x,y,h)
    s+=use('beast',361,196,3.1)+use('troop',35,201,2.45)+sparks(68,0,109,400,192,1)+rim()
    finish('swarm',s)
    s=sky()+blaze(356,126,173)+ground()
    for x,y,z in [(340,150,.79),(266,160,1.07),(177,178,1.31),(55,211,2.26)]:
        s+=use('bot',x,y,z)
        for j in range(3):
            xx=x+int(15*z)+j*8;yy=y-int(68*z)+j*4
            s+=ray(xx,yy,xx+91-j*11,yy-84-j*4,1,GOLD,HOT)+glow(xx,yy,14)
    s+=ranks(26,3,408,210,.97,'troop')+sparks(60,0,50,400,196,3)+rim()
    finish('knights',s)
    s=sky(True)+blaze(239,68,173,'aqua',90)+hills(101,'#112639',25)+hills(122,INK,8)
    for i in range(5):
        z=.5+(.23*i)**2
        for x in range(-11,432,int(22*z)):
            y=121+i*i*5
            q=path('M-4 -3V-19H-9V-27L-3 -29V-36H3V-29L8 -27L9 -20H5L8 -3H4L0 -14L-2 -3Z',INK)
            q+=box(-2,-34,5,1,'#c4ffac')+box(-1,-28,2,5,'#4fe5a9')+stroke('M2 -14L16 -40','#458d7f',2)+stroke('M7 -25L13 -36','#a3ff9c',1)
            s+=group(q,x+i*7,y,z)
    finish('ranks',s+rim()+sparks(23,2,77,395,187,2,['#52ea94','#599f8c']))
    s=sky(True)+blaze(197,103,201,'warp')
    s+=path('M210 -30L272 21L261 31L293 51L288 70L314 128L282 169L111 180L89 137L111 95L96 67L143 45L126 28Z','#33184a')
    s+=path('M216 -12L251 18L246 32L278 53L267 68L304 111L270 154L110 156L116 117L136 88L123 67L159 49L154 32Z',INK)
    s+=stroke('M176 -1L138 31L151 49L113 67L126 89L94 130M242 1L266 27L256 41L290 62L284 79L312 128','#cc98ff',3)
    s+=glow(202,108,89,'#fff3cb','sun')+ray(93,107,302,107,1)
    for x in range(0,430,35):s+=block(x,135,34,65,COAL,False)
    s+=box(0,163,400,69,INK)+ranks(14,0,151,174,.8,'troop')+ranks(14,242,420,179,.9,'beast')+use('bot',49,166,1.22)
    for x in range(127,282,21):
        s+=use('troop',x,132,.84,0,.7)+path(f'M{x} 132 l{(x-200)//2} 93h17Z','#141020')
    finish('gate',s+sparks(52,10,54,390,224,2,['#e69dff','#b475f0']))
    s=sky()+blaze(218,90,120)+ground()
    s+=use('bot',101,209,2.45,-4)+ray(225,94,418,86,9)+explosion(224,94,1.53)+ranks(14,21,401,202,1.14,'troop')+banner(302,196,64)+sparks(75,12,41,383,193,5)
    finish('reprise',s+rim())
    s=sky(True)+group(ship(),195,39,.62,-17,.5)+ground()
    for x,y,z in [(307,130,.54),(241,159,.78),(107,175,1.3)]:
        s+=blaze(x,y,113*z,'aqua',47*z)+ray(x+37,-5,x,y,7*z,'#30a9f6','#cffeff')+ring(x,y,68*z,13*z,'#a1f0fd',2)+glow(x,y,71,'#e1fbff','aqua')
        s+=sparks(32,x-34,y-32,x+39,y,1,['#dafbff','#66baf4'])
    finish('rain',s+use('bot',339,205,.92,0,1,True)+ranks(19,3,413,207,.71,'troop')+rim())
    s=sky()+blaze(115,115,195)+hills(143,'#613343',25)
    for x in range(33,446,25):
        y=166-int(x*.33)
        s+=orb(x,y-20,rng.randint(11,32),'#422233')+explosion(x,y-18,rng.uniform(.31,.75))
    s+=group(ship(),211,86,1.18,-18)+explosion(65,144,1.23)+hills(166,'#322133',13)+hills(192,INK,7)
    finish('wreck',s+use('bot',274,195,.89)+ranks(16,-26,401,194,.78,'troop')+banner(121,197,83)+sparks(64,0,38,390,212,7)+rim())
    s=sky()+blaze(221,68,145,'sun',59)+hills(86,'#834743',9)+hills(100,'#352236',10)
    for x,y,z in [(66,26,.16),(138,39,.09),(328,35,.2),(216,48,.1),(364,65,.08),(91,67,.08)]:s+=group(ship(),x,y,z,1)
    s+=path('M0 107L37 91L155 100L297 91L400 110V225H0Z',COAL)+path('M0 106L42 110L126 122L57 133L38 141L98 168L45 225H0Z','#2b3650')
    s+=group(tower(),38,111,.33)+group(tower(),339,129,.21)
    for i in range(2):
        for sign in [-1,1]:
            last=None
            for x in range(48,389,5):
                y=150+sign*int((1-((x-212)/170)**2)*(37+i*17))+rng.randint(-2,2)
                c=rng.choice((COPPER,GOLD,FIRE,HOT)) if sign>0 else rng.choice(('#85bfc8','#76a5bb','#7198ba'))
                s+=box(x,y,3,1,c)
                if rng.random()<.12:s+=glow(x,y,rng.randint(7,17),c,'sun' if sign>0 else 'aqua')
    s+=blaze(207,147,73,'sun',44)+orb(207,147,21,INK,32)+blaze(207,147,35,'sun',19)+ray(207,112,207,180,1)
    s+=explosion(58,142,.45)+sparks(77,69,105,357,194)
    finish('retreat',s+hills(223,INK,12))
    s=box(0,0,400,225,INK)+blaze(200,114,200,'sun',135)+ring(200,113,167,98,FIRE,2)+ring(200,113,124,70,GOLD,1)
    for a in range(0,360,6):
        x=rng.randrange(16,92)
        s+=group(path('M0 -1L'+str(x)+' 0L1 2Z',rng.choice((FIRE,GOLD,HOT,COPPER))),200+int(65*cos(a*pi/180)),113+int(65*sin(a*pi/180)),1,a,.8)
    s+=orb(200,113,43,HOT,81)+orb(200,113,30,'#de6326',79)+orb(200,113,17,INK,77)+ray(200,19,200,204,2)
    finish('flare',s+sparks(92,12,20,395,219,3))
    s=box(0,0,400,225,INK)+group(blaze(200,102,179,'sun',95),alpha=.15)+sparks(43,34,34,373,209,1,[COPPER,'#854431','#4d3234'])
    s+=stroke('M55 109H88M312 109H345M170 58H190L200 48L210 58H230M173 166H192L200 173L208 166H227',COPPER,1)+path('M200 49L204 56L200 65L196 56Z',GOLD)
    s+='<text x="204" y="124" font-size="42" font-family="Songti SC,STSong,Noto Serif CJK SC,serif" font-weight="900" fill="#ffdfa0" text-anchor="middle" letter-spacing="9">泰拉沦陷</text><text x="200" y="146" font-size="7.5" font-family="Georgia,serif" fill="#eda957" text-anchor="middle" letter-spacing="2">WARHAMMER40KMOD  ·  2.0.0</text>'
    finish('title',s)
if __name__=='__main__':
    opening()
    firstact()
    wipes()
    endwar()
