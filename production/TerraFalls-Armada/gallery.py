"""Kinetic display sequences, time in seconds. Clean frames can also be inspected at quarter speed."""
from sets import *
from collections import Counter
SCENES=['arms','legions','beasts','engine','grand']
def wash(d,y,height,amt=.83,c='090913'):
    y=round(y);h=round(height*.5)
    for edgeY in (y-h,y+h):
        if 0<edgeY<H:
            box(d,0,edgeY-4,1920,9,'0c0912')
            box(d,0,edgeY-2,1920,2,'7e4b35')
    part=d[max(0,y-h):min(H,y+h)]
    if len(part):cv2.addWeighted(part,1-amt,part,0,0,part);cv2.add(part,tuple(round(k*amt)for k in col(c))+(0,),part)
def countTitle(d,pivot,t,num,subject,extra,accent='ffb44d',speed=1):
    clock=t*speed
    k=pop(clock/.28)
    if k<.005:return
    y=pivot
    glow(d,960,y,754,231,accent,.18*k)
    mark=typeplate(str(num),68,'gold',1,'display',1)
    main=typeplate(subject,49,'ivory',3,'song',2)
    z=2*(1+.31*(1-out(clock,0,.25)))
    width=(mark.shape[1]+main.shape[1]+4)*z
    y-=24 if extra else 0
    x=960-width/2
    lineAt=round(-650+clock*2360) if clock<2.3 else -1
    for s in [-1,1]:
        wings(d,960+s*(width*.5+3),y+4,235,s,accent,out(clock,.1,.39))
    layer(d,mark,x+mark.shape[1]*z*.5,y,k=z,op=k,shine=(1-k)*.6,glint=lineAt)
    layer(d,main,960+width/2-main.shape[1]*z*.5,y+1,k=z,op=k,shine=(1-k)*.55,glint=lineAt)
    if extra:
        label(d,extra,960,pivot+62+10*(1-k),20,'gold' if accent!='7ddcff' else 'blue',3,'hei',op=out(clock,.14,.33))
    flare(d,960,y+64,682,accent,k*max(0,1-clock/.45))
def handTitle(d,x,y,t,title,tag,accent='ffbb61',wide=38):
    k=pop(t/.23)
    if k<=.02:return
    h=typeplate(title,wide,'ivory',4,'song',2)
    w=h.shape[1]
    for s in [-1,1]:wings(d,x+s*(w+6),y+4,153,s,accent,out(t,.08,.33))
    layer(d,h,x,y,k=2.0*(1+.13*(1-k)),op=k,glint=int(-180+t*3070) if t<1.44 else -1)
    if tag:label(d,tag,x,y+67,19,'gold',3,'hei',op=out(t,.12,.29))
def finish(d,t,dur,energy=.05,impact=.0,colr='ff9951',exit=True):
    v=1-out(t,0,.53)
    drift=1.0+energy*(1-smooth(t,.18,dur-.24))
    end=smooth(t,dur-.19,dur) if exit else 0
    dx,dy=seedshake(t,v*10+impact*10)
    d=push(d,drift+v*.17+end*.066+impact*.02,dx,dy)
    if t<.22:flash(d,.36*(1-smooth(t,0,.17)),colr)
    if end>0:glow(d,960,540,1470,1070,colr,.59*end)
    return d
def arsenalOrder():
    # Paired display weapons take the two central mounts. 6 shelves of 18 fill the wings.
    heroes=[95,102]
    seq=[98,15,13,2,34,94,3,38,107,4,36,96,40,7,44,14,9,6,
         10,57,26,5,51,106,18,31,100,103,24,33,54,104,46,25,50,17,
         81,77,64,72,43,79,59,67,108,69,76,66,70,80,60,55,74,65,
         91,1,11,16,20,45,22,41,97,99,28,29,39,8,21,30,12,42,
         84,0,47,37,27,58,89,53,101,105,23,56,92,49,87,32,48,88]
    assert len(set(seq+heroes))==len(seq)+2
    rest=[i for i in range(110) if i not in heroes+seq]
    # The two heaviest launchers near the centre of the last rail.
    seq+=rest
    assert sorted(seq+heroes)==list(range(110))
    return seq,heroes
ARMS,HEROES=arsenalOrder()
def arms(t,dur):
    d=bg('arms',t)
    wash(d,535,224,.82,'0d0916')
    clock=1.02*t
    for i,idx in enumerate(ARMS):
        row,c=divmod(i,18)
        x=round(97+1726*c/17); y=(84,214,346,602+120,854,986)[row]
        sd=1 if row>=3 else -1
        distance=abs(c-8.5)/8.5
        n=clock-.093-abs(row-2.5)*.065-distance*.30
        if n<0:continue
        k=pop(n/.365)
        strength=1-smooth(n,.11,.35)
        v=(1-out(n,.02,.415))
        x+=(-1 if c<9 else 1)*v*192
        y+=sd*(v*179+sin(n*19)*v*7)
        size=92 if row in [0,2,3] else 94
        if strength>0:glow(d,x,y,122,94,'ff9d32',strength*.48)
        spr(d,'arm'+str(idx),x,y,size,99,k=k,op=sat(n/.125),shadow=5,shine=strength*.84,
             glint=round(5650*(t-.88)/1.41) if .88<t<2.22 else -1)
        if .16<n<.365:four(d,x+35,y+22,8*strength,'ffe191')
    for i,idx in enumerate(HEROES):
        f=-1 if not i else 1
        a=out(clock,.015,.63)
        x=960+f*679*a
        y=532+(1-a)*57*f
        glow(d,x,y,380,210,'e85329' if i else '4e83fe',.39+.18*(1-a))
        spr(d,'arm'+str(idx),x,y,238 if i else 225,213,op=.92+.08*a,
            k=1+(2.0 if not i else .85)*(1-a),flip=bool(i),shadow=10,glint=round(t*2530))
        if t<1.26:burst(d,t-.35,960+646*f,597,'ff8f35',28,591,142+i,True)
    for j in range(3):
        for s in (-1,1):
            y=539+s*(106+j*3)
            w=(523-71*j)*out(t,.2+j*.055,.74)
            line(d,960-w,y,960+w,y,'d59247' if j==0 else '643032',2)
    countTitle(d,536,t-.31,110,'件武器','近战  ·  远程  ·  灵能  ·  召唤  ·  重型')
    sparks(d,t,'ffb94f',73,.8)
    return finish(d,t,dur,.022,0,'ffbc82')
BANNER=['194e3a','a9bbd3','63839d','ce9522','ab1627','6b737e','205dc5','287134','42465b',
        'ab2886','756150','234391','99341a','5c7529','2378af','3a827c','931e32','10757e',
        '65616b','748599','395185','ad6d19','782836','626178','636536','a67928','acbecc','ce2e2c',
        '274882','72268e','7b4086','1b865c','5c8a30','b68529']
@lru_cache(None)
def standard(i):
    c=BANNER[i];a=np.zeros((132,68,4),np.uint8)
    def col4(c):return (*col(c),255)
    for w,top,basec in [(29,5,'0d0a14'),(28,6,'996133'),(27,6,'392639'),(25,7,tone(c,.42)),(23,8,tone(c,.25))]:
        path(a,[(34-w,top),(34+w,top),(34+w,108),(34,104+w*.71),(34-w,108)],col4(basec))
    for j in [13,18,48,54]:
        box(a,j,8,2,99,col4(tone(c,.40)))
    for j,h in enumerate(['170f1c','c59059','785139','392233','130d1c']):
        box(a,3,4+j,62,1,col4(h))
    for x in (4,64):
        box(a,x-2,2,4,8,col4('4a231d'));box(a,x-1,3,2,4,col4('f2b859'))
    for k in range(3):
        for s in (-1,1):
            line(a,34,106+k*4,34+s*(21-k*4),98+k*4,col4('ba894c' if k==0 else '9b5732'),1)
    return a
def legions(t,dur):
    d=bg('legions',t)
    wash(d,621,184,.81,'0c0f20')
    for hgt in (254,516,1045):rack(d,hgt,1920,0,'b88149')
    for i in range(34):
        row=0 if i<12 else 1 if i<24 else 2
        n=[12,12,10][row];j=i-(12*row)
        x=960+(j-(n-1)/2)*(151 if row!=2 else 177)
        y=[130,392,887][row]
        delay=.04+row*.116+abs(x-960)*.00036
        a=t-delay
        if a<0:continue
        sign=-1 if row!=2 else 1
        b=1-out(a,.0,.42)
        y+=sign*(320*b+7*sin(a*22)*(1-smooth(a,.18,.47)))
        active=1-smooth(a,.24,.48)
        oo=out(a,0,.26)
        s=1.95 if row<2 else 2.46
        layer(d,standard(i),x,y,k=s,op=oo,glint=int(4000*(t-.75))if t>.75 else -1)
        glow(d,x,y,148,184,BANNER[i],.62*oo)
        w,h=(102,157)if row<2 else(130,189)
        z=1.0+(1-out(a,0,.40))*.66
        spr(d,'suit'+str(i),x,y-9,w,h,shadow=7,k=z,flip=x>960,op=oo,
            shine=.71*active,glint=int(3560*(t-.93))if t>.93 else -1)
        if .24<a<.67:flare(d,x,y+72,96,'ffc375',1-smooth(a,.24,.62))
    for side in (-1,1):
        for hgt in [546,701]:line(d,960+side*230,hgt,960+side*(218+537*out(t,.24,.81)),hgt,'985f45',2)
        for idx in range(3):
            spr(d,'part'+str((6 if side<0 else 4)*3+idx),960+side*(596+idx*91),619,77,80,shadow=6,op=out(t,.31+idx*.08,.74+idx*.055),glint=int(t*2300))
    countTitle(d,625,t-.255,34,'套战甲','24 支军团   ·   102 件誓印装备','7ddcff')
    sparks(d,t,'ef9c48',82,.82,1.18,106)
    return finish(d,t,dur,.028,0,'fbd599')


# Six campaign bosses, the broodheart and the four dominion bosses.
COMMAND=[6,25,40,53,8,14,20,5,15,18,16]
ALPHA=[(6,199,270,311,254),(25,574,220,327,310),(40,960,185,318,313),(53,1344,220,307,297),(8,1712,267,295,266),
       (14,172,490,310,300),(20,463,488,310,325),(5,782,459,379,340),(15,1132,476,362,354),
       (18,1464,473,323,317),(16,1751,495,300,293)]
HOST=[[33,31,32,13,21,3,17,9,22,36,42,50,46,45,28,30,29,35],
      [34,43,39,24,23,4,26,7,49,52,51,19,27]]
WARDS=[0,1,2,10,11,12,37,38,41,44,47,48,54,55,56]
assert sorted(COMMAND+sum(HOST,[])+WARDS)==list(range(57))
PAINTED={8,40,53}  # each has its own anticipation and release, no death pose on the wall
def anim(idx,t,calm=False):
    if idx in PAINTED and len(sprites[roster[idx]])==8:
        idle=int((t+.16*(idx%3))*(2.65 if idx!=8 else 2.20))%2
        if calm:return idle
        a=t-({8:.62,40:1.14,53:1.76}[idx])
        if 0<=a<.32:return 2
        if .32<=a<.75:return 4 if idx==53 else 3
        if .75<=a<1.03:return 1
        return idle
    return int((t*(6.9+idx%5*.23)+idx*.833)%min(4,len(sprites[roster[idx]])))
def beasts(t,dur):
    d=bg('beasts',t)
    v=out(t,0,.55)
    # The eclipsed sun remains visible between the outstretched wings.
    for z in [-1,1]:
        x=960+z*(667+70*t)
        spr(d,'Leviathan',x,140+sin(2*t+z)*13,615,264,dim=.62,op=.73,flip=z<0)
    for i,(idx,x,y,w,h) in enumerate(ALPHA):
        back=i<5
        s=1 if x>960 else -1
        g=(abs(x-960)/960)
        age=t-.29*(not back)-.21*g+.04
        if age<0:continue
        drift=1-out(age,0,.41)
        phase=1-smooth(age,.055,.29)
        x+=s*drift*295
        y+=(-302 if back else 315)*drift + (9 if back else 4)*sin(3.7*t+idx)
        c={25:'88c524',40:'409eff',53:'f659ce',8:'9545f1',18:'1b70da',20:'67ff37',15:'a82cc3',14:'99832a'}.get(idx,'ff5225')
        glow(d,x,y,w*.94,h*.86,c,.21+.54*phase)
        spr(d,roster[idx],x,y,w,h,pose=anim(idx,t),shadow=12,
            k=1+.43*drift,op=out(age,0,.18),shine=.95*phase,flip=(x>960 if idx in PAINTED or idx==6 else x<960),dim=.08*back)
        if .14<age<.83:
            burst(d,age-.16,x,y+h*.34,c,22,421,idx+22,True,True)
    glow(d,960,747,1290,167,'f44223',.47)
    for r,team in enumerate(HOST):
        n=len(team)
        for i,idx in enumerate(team):
            x=960+((i+.5)/n-.5)*1810
            v0=abs(x-960)/920
            offset=t-(.44+r*.12+v0*.28)
            if offset<0:continue
            j=1-out(offset,0,.39)
            y=735+r*94+191*j+3*sin(i+t*6.)+v0*22
            w=1810/n-1
            h=(122,84)[r]
            spr(d,roster[idx],x+(1 if x>960 else -1)*j*110,y,w,h,pose=anim(idx,t),shadow=6,foot=True,
                shine=.68*(1-smooth(offset,0,.22)),flip=x<960,op=out(offset,.0,.19))
    shade(d,gridShade(0,285),1)
    sparks(d,t,'ff984e',181,.91,.94,12,True)
    for z in (-1,1):flare(d,960+z*565,966,207,'ff4c49',.4)
    countTitle(d,945,t-.54,11,'位首领','混沌恶魔  ·  太空死灵  ·  泰伦虫族','ff5b48')
    return finish(d,t,dur,.045,max(0,1-abs(t-.50)/.24),'ff7859')
WALK=[q for q in atlas if q['group']=='walker']
def titan(d,x,y,h,stage=4,**kw):
    r=WALK[stage]
    scale=h/266.
    cx=x+scale*(r['left']+r['w']*.5-403.5)
    cy=y+scale*(r['top']+r['h']*.5-497)
    layer(d,sprites['walker'+str(stage)][0],cx,cy,k=scale,**kw)
def landing(d,age,x,y,r):
    if age<-.08 or age>1.17:return
    amp=1-smooth(age,.01,.52)
    flare(d,x,y,r,'ff8b2c',amp*1.6)
    burst(d,age,x,y,'ff7d21',83,1110,int(x),True,True)
    for s in (1,-1):
        burst(d,age-.027,x+s*r*.29,y,'ffc464',51,773,int(x+s),True)
        if age<.6:glow(d,x+s*(r*.16+sqrt(abs(age))*410),y-25,210,82,'ff8b3c',amp*.98)
def engine(t,dur):
    d=bg('engine',t)
    # Aircraft cut across the vanishing lines behind the restoration cranes.
    for j in [1,-1]:
        xx=960+(660-t*81)*j
        h=132+40*(1+sin(t*2+j))
        ship='Citadel' if j<0 else 'ThunderWing'
        spr(d,ship,xx,h,485,231,shadow=8,flip=j<0 if ship=='Citadel' else j>0,op=.89,dim=.16)
        flare(d,xx+j*204,h-6,127,'ffb455' if j<0 else '76ceff',.79+.19*sin(20*t))
    # The build passes use the exact in-game draw anchor of each stage.
    low=1-out(t,.02,.41)
    ground=806+10*sin((t-.38)*22)*(1-smooth(t,.35,.61))
    stage=0 if t<.16 else (1 if t<.34 else 2 if t<.54 else 3 if t<.77 else 4)
    age=t-(.0,.16,.34,.54,.77)[stage]
    glow(d,960,458,494,555,'fe7726',.47)
    if stage<4:titan(d,960,ground,721,4,op=.45,dim=.96)
    titan(d,960,ground,721,stage,shine=.66*(1-smooth(age,0,.118)),glint=int(3230*(t-.65)) if t>.65 else -1)
    for z in [-1,1]:
        for when,yy,xx in [(.17,703,111),(.346,420,112),(.54,256,239),(.77,361,101)]:
            burst(d,t-when,960+z*xx,yy,'fff3ab',37,633,round(when*100+z))
            flare(d,960+z*xx,yy,171,'ffd585',max(0,1-abs(t-when)/.16))
    landing(d,t-.772,959,ground,573)
    for sign,key,h,w,dx,hit,title in [(-1,'Dreadnought',421,530,579,.526,'无畏机甲'),(1,'ImperialKnight',534,520,585,.742,'帝国骑士')]:
        j=t-hit
        drop=1-u(j,-.39,0)**2
        x=960+dx*sign
        y=852-1011*drop+sin(j*28)*12*(1-smooth(j,.0,.24))
        glow(d,x,y-h*.55,410,356,'ed5a2b' if sign>0 else'4877ea',.48)
        pose=0 if j<.61 else (8 if j<.95 else 0)
        spr(d,key,x,y,w,h,pose=pose,flip=sign>0,shadow=16,foot=True,
            shine=.64*max(0,1-abs(j)/.16),glint=int(2110*(t-.98)) if t>.98 else -1)
        if .59<j<1.04:
            c='8dc6ff' if sign<0 else 'ff7525'
            q=1-smooth(j,.62,.95)
            burst(d,j-.62,x-sign*w*.42,y-h*.53,c,40,760,129+sign)
            flare(d,x-sign*w*.42,y-h*.53,265,c,q)
        landing(d,j,x,y,397)
    shade(d,gridShade(0,290),.94)
    sparks(d,t,'ffac47',166,.97,1.,33,True)
    for x,j,name in [(367,.56,'无畏机甲'),(1553,.78,'帝国骑士'),(960,.79,'巨像泰坦')]:
        at=t-j
        if at<=0:continue
        glow(d,x,947,434,111,'ff6937',.29)
        z=2*(1+(1-out(at,0,.24))*.28)
        focus=x==960
        sz=48 if focus else 33
        a=typeplate(name,sz,'gold' if focus else 'ivory',3,'song',2)
        layer(d,a,x,944,k=z,op=out(at,.0,.16),glint=int((t-.88)*2980))
        for s in [-1,1]:
            wings(d,x+s*(a.shape[1]+8),949,60 if focus else 73,s,'ffa653',out(at,.07,.35))
    return finish(d,t,dur,.048,max(0,1-abs(t-.785)/.32),'ffa055')


@lru_cache(None)
def panorama():
    # All entries have their own rest positions. The inset rails are aligned at 1920 px.
    a=[]
    def tile(name,x,y,w,h,**kw):
        a.append((name,x,y,w,h,kw))
    order=ARMS[:44]+HEROES+ARMS[44:]
    first=0
    for j,N in enumerate([27,28,28,27]):
        for i in range(N):
            p=order[first+i]
            x=960+(i+.5-N/2)*1692/N
            tile('arm'+str(p),x,38+57*j,55,51)
        first+=N
    for colid in range(4):
        N=[20,20,19,20][colid]
        x=[29,81,1839,1891][colid]
        for row in range(N):
            tile('supply'+str(colid*20+row-(colid==3)),x,540+(row+.5-N/2)*1047/N,45,45)
    for i in range(34):
        x=960+(i+.5-17)*49.5
        tile('suit'+str(i),x,874,46,63,flip=x>960)
        for j in range(3):
            tile('part'+str(i*3+j),x,943+51*j,43,42)
    # The left and right choirs frame the crest. No duplicated item stands in for another.
    for sign,choir in [(-1,[6,25,40,14,20,5]),(1,[53,8,'Leviathan',15,18,16])]:
        for i,p in enumerate(choir):
            row,c=divmod(i,3)
            xx=960+sign*569+(c-1)*179
            tile(roster[p] if type(p)==int else p,xx,329+row*176,176,164,flip=sign>0 if p in PAINTED or p==6 else sign<0)
    troops=[33,32,31,30,35,34,29,28,27,13,21,43,39,12,11,'Citadel',
        4,23,36,24,26,9,3,17,50,49,46,7,22,45,42,52,
        51,19,41,47,48,54,55,44,56,0,1,2,37,38,10,'ThunderWing']
    for j,p in enumerate(troops):
        row,i=divmod(j,16)
        s=1 if i>=8 else -1
        x=960+s*569+(i%8-3.5)*67.8
        key=roster[p] if type(p)==int else p
        tile(key,x,623+row*80,64,68, flip=x<960 if type(p)==int else True)
    for name,x,y,w,h in [('walker4',960,703,224,238),('Dreadnought',770,737,181,163),('ImperialKnight',1155,727,179,188)]:
        tile(name,x,y,w,h,flip=x>960)
    allkeys=[k for k,x,y,w,h,opt in a]
    catalog=[g+str(i) for g,n in [('arm',110),('supply',79),('part',102),('suit',34)] for i in range(n)]
    catalog+=roster+['Dreadnought','ImperialKnight','walker4','Leviathan','ThunderWing','Citadel']
    assert Counter(allkeys)==Counter(catalog)
    return a
@lru_cache(None)
def shrine():
    a=bg('grand',1.54)
    cv2.multiply(a,(.64,.64,.64,0),a)
    for x in (107,1812):iron(a,x,0,1080,6)
    for y in [237,831,915]:
        rack(a,y,1704,108,'bf8540')
    for j in range(3):
        for y in (66+57*j,969+51*j):
            if y>1066:continue
            line(a,118,y,1800,y,'643634',2);line(a,118,y+1,1800,y+1,'281423',1)
    for sign in [-1,1]:
        x=960+sign*569
        glow(a,x,442,377,281,'893827' if sign<0 else '522d82',.67)
        for y in [582,661,740]:line(a,x-266,y,x+266,y,'6d3931',2)
        for x in (960+sign*288,960+sign*847):
            line(a,x,255,x,824,'d38e57',2)
            for y in [270,803]:
                four(a,x,y,10,'ffd497')
    glow(a,960,497,407,434,'df421d',.81)
    return a
def grand(t,dur,still=False):
    d=shrine().copy()
    a=panorama()
    j=0 if still else 1-out(t,0,.53)
    if not still:
        glow(d,960,489,622,434,'fd7238',.11+.09*sin(4*t)+.63*j)
    for key,x,y,w,h,opt in a:
        dist=max(abs(x-960)/940,abs(y-480)/551)
        age=t+.09-dist*.62
        if age<0 and not still:continue
        k=0 if still else 1-out(age,.0,.44)
        glint=-1 if still else round(4980*(t-1.01)/1.59)
        big=h>=140
        pose=0 if still or not big else anim(roster.index(key),t,True) if key in roster else 0
        spr(d,key,x+(x-960)*k*.53,y+(y-480)*k*.46,w,h,pose=pose,
            shadow=(3 if not big else 6),op=1 if still else out(age,.0,.22),
            k=1+.62*k,glint=glint,shine=k*.62,**opt)
    layer(d,logo,960,415,w=603,k=1+j*.34,glint=-1 if still else int((t-.41)*2650))
    if not still:
        sparks(d,t,'ffa45e',84,.88,1.19,28)
        for side in [-1,1]:
            burst(d,t-.12,960+side*217,431,'ffae63',87,1271,43+side)
            glow(d,960+side*147,520,167,64,'fd622b',.25*(.5+.5*sin(4*t)))
        z=1.0+.27*(1-smooth(t,.01,1.19))+.019*(1-smooth(t,.13,2.36))
        dx,dy=seedshake(t,j*10)
        d=push(d,z+j*.66,dx,dy)
        if t<.24:flash(d,.88*(1-smooth(t,0,.221)),'fff6e1')
        if t>dur-.41:cv2.multiply(d,(1-smooth(t,dur-.41,dur-.055),)*3+(0,),d)
    return d

