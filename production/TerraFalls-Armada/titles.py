"""Lower-thirds in source time. Each title and the boss it identifies survive on one shot.
The short edit inserts a mob reveal from the original Siege take before its counterattack.
"""
from gallery import *
from dataclasses import dataclass
from sequence import frame
@dataclass(frozen=True)
class Plate:
    a:float
    b:float
    text:str
    small:str=''
    color:str='ffb656'
    item:str=''
    style:str='big'
    def __post_init__(self):
        assert self.a<self.b and self.text
def kit(a,b,key,color):
    return Plate(a,b,{94:'链锯剑',100:'爆弹枪',102:'等离子枪',98:'雷霆战锤'}[key],'',color,'arm'+str(key),'gear')
def unit(a,b,key,color):
    return Plate(a,b,names['suit'+str(key)],'',color,'suit'+str(key),'unit')
def action(a,b,name,color):
    return Plate(a,b,name,'',color,'','action')
# The four encounters run in a different order in the two edits.
FURNACE=('黄铜熔炉化身','恐虐  ·  黄铜熔炉','ff753a')
GARDEN=('枯园花骸','纳垢  ·  腐朽花园','bce449')
ORRERY=('折光终相','奸奇  ·  折光星盘','73cfff')
CHOIR=('丝绒无面咏者','色孽  ·  紫庭终曲','f08bdb')
NECRON=('太空死灵霸主','墓穴苏醒','8ff756')
FLEET=('泰伦虫巢舰队','虫巢入侵','e884ef')
TYRANT=('虫巢暴君','巨兽破土','ea7aae')
MATRIARCH=('巢心母体','虫巢深处','ff79a5')
GOLD='ffc470';BLUE='6fbfff';CRIMSON='ff6659'
D_MODE=Plate(20.0833333333-1.60,21.45,*NECRON)
RALLY=[
    Plate(5.72,7.55,'亚空间风暴','','f281ef'),
    Plate(11.99,13.85,'阿斯塔特动力甲','',GOLD,'','action'),
    kit(17.08,18.68,94,'ffc662'),kit(18.68,20.0833333333,100,'ffa147'),D_MODE,
    kit(21.45,22.68,102,'7ce7ff'),kit(22.68,25.22,98,'89afff'),
    unit(25.48,26.48,1,'eedbcc'),unit(26.48,27.48,7,'9fef57'),
    unit(27.48,28.48,6,BLUE),unit(28.48,30.04,4,CRIMSON),
    Plate(30.08,32.97,*FLEET),Plate(33.30,36.72,*TYRANT),
    Plate(38.04,40.65,'帝国骑士','',GOLD),
    Plate(48.83,50.96,*FURNACE),action(50.96,52.79,'指挥炮阵齐射',FURNACE[-1]),
    Plate(52.88,55.02,*GARDEN),action(55.02,56.68,'击碎腐脉心囊',GARDEN[-1]),
    Plate(56.74,58.87,*CHOIR),action(58.87,60.46,'打断致命合唱',CHOIR[-1]),
    Plate(60.55,63.66,*ORRERY),action(63.89,66.22,'用棱镜反射光束',ORRERY[-1]),
    Plate(77.32,78.89,'无畏机甲','',GOLD),
    Plate(78.94,80.49,'雷翼空袭','','f68e5d','ThunderWing','gear'),
    Plate(84.24,87.25,'巨像泰坦','重装空降','ffad46')]
SAGA=[
    Plate(3.10,5.15,'黑钟城区','',GOLD,'','action'),
    Plate(5.23,8.80,'亚空间风暴','','db76fc'),
    Plate(10.30,13.54,'阿斯塔特动力甲','',BLUE),
    kit(18.01,21.78,94,'ffc662'),kit(23.03,26.62,100,'ffa147'),
    kit(28.01,31.74,102,'7ce7ff'),kit(33.02,36.78,98,'93aeff'),
    unit(38,39.25,1,'eedbcc'),unit(39.25,40.5,7,'9fef57'),unit(40.5,41.75,6,BLUE),unit(41.75,43,4,CRIMSON),
    Plate(43.04,47.50,*FLEET),Plate(49.13,53.37,*TYRANT),
    Plate(58.76,62.48,'帝国骑士','地面增援',GOLD),
    Plate(68.20,70.92,'四重神域','','ff7373'),
    Plate(71.08,74.88,*FURNACE),action(75.34,78.18,'指挥炮阵齐射',FURNACE[-1]),
    Plate(82.54,86.13,*GARDEN),action(86.58,89.61,'击碎腐脉心囊',GARDEN[-1]),
    Plate(95.11,99.51,*ORRERY),action(99.64,102.84,'用棱镜反射光束',ORRERY[-1]),
    Plate(108.24,111.67,*CHOIR),action(113.27,116.89,'打断致命合唱',CHOIR[-1]),
    Plate(118.03,122.39,*NECRON),
    Plate(123.22,126.86,'无畏机甲','重装驰援',GOLD),
    Plate(128.55,131.73,'雷翼空袭','','ff9654','ThunderWing','gear'),
    Plate(134.46,137.88,'折光终相','神域再临',ORRERY[-1]),
    action(148.64,151.86,'轨道打击',BLUE),
    Plate(153.15,156.38,'全面战争','',CRIMSON),
    Plate(157.83,160.81,'帝国骑士','',GOLD),
    Plate(162.04,165.48,'巨像泰坦','重装空降','ffad46')]
# Retain only the pre-existing dialogue, the district title and the four-domain intertitle.
RADIO=[(2.05,5.24,'黑钟城区'),(7.72,10.97,'工坊里还有人！'),(45.20,48.27,'四重神域\n恐虐  ·  纳垢  ·  色孽  ·  奸奇'),
       (68.46,70.40,'先别开火！'),(72.22,74.12,'最后一人已撤离。'),(74.25,75.26,'开火')]
def plates(tag,t,dynasty=False):
    if tag=='Rally' and dynasty:return D_MODE
    for q in (RALLY if tag=='Rally' else SAGA):
        if q is D_MODE and t<20.0833:continue
        if frame(q.a)<=frame(t)<frame(q.b):return q
@lru_cache(None)
def lowerfade(size):
    y=np.clip((np.arange(H,dtype='f')-(H-size))/size,0,1)
    r=y*y*(3-2*y)
    return np.ascontiguousarray(np.repeat(np.uint8(r[:,None]*255),W,axis=1))
@lru_cache(None)
def tinttype(txt,sz,clr,spacing=2):
    a=typeplate(txt,sz,'ivory',spacing,'song',1).copy()
    p=a[:,:,:3].astype('f')
    colr=np.array(col(clr),'f')/255
    m=p.mean(-1,keepdims=True)
    p=np.where(m>100,m*colr*1.25+np.maximum(0,m-209)*.94,p)
    a[:,:,:3]=np.clip(p,0,255)
    return a
def over(d,tag,t,dynasty=False):
    q=plates(tag,t,dynasty)
    if not q:return d
    return draw_plate(d,q,t)
def draw_plate(d,q,t):
    age=t-q.a
    left=q.b-t
    swift=q.style in ('unit','gear','action')
    intro=.10 if swift else .19
    ext=.105 if swift else .18
    vis=min(out(age,0,intro),smooth(left,0,ext))
    if vis<.001:return d
    ico=bool(q.item)
    long=bool(q.small)
    # The film leaves unlit space below the platform. Keep the main action and the reticle clear.
    y=(953 if long else 929)+round((1-out(age,0,intro+.065))*18)
    shade(d,lowerfade(363 if long else 291),(.83 if long else .75)*vis)
    glow(d,960,y,620,121,q.color,.115*vis)
    size=(30 if ico else 29 if swift else 39 if long else 38)
    title=typeplate(q.text,size,'ivory',3 if len(q.text)<7 else 2,'song',2)
    iconW=(91 if q.style=='unit' else 123) if ico else 0
    width=title.shape[1]*2+iconW
    k=1+.11*(1-out(age,.0,.22))
    # Tiny animated antenna/fluting on either end of the caption. Identity hues come from its faction.
    for s in [-1,1]:
        wings(d,960+s*(width*.5+8),y,112 if long else 96,s,
              mix(q.color,'fff7dc',.16),min(out(age,0,intro+.19),vis))
    if ico:
        x=960-width*.5+iconW*.40
        glow(d,x,y,132,101,q.color,.21*vis)
        spr(d,q.item,x,y-3,iconW-14,107 if q.style=='unit' else 94,shadow=7,k=k,op=vis)
    layer(d,title,960+iconW*.5,y,k=2*k,op=vis,glint=-1 if swift else int(2400*(age-.07)))
    if long:
        mark=tinttype(q.small,22,q.color,2)
        layer(d,mark,960,y-76,k=2.,op=vis)
    return d
def clock(t):
    ms=int(round(t*1000))
    return f'{ms//3600000:02d}:{ms//60000%60:02d}:{ms//1000%60:02d},{ms%1000:03d}'
def export_subs(cut):
    cues=[]
    for q in RALLY if cut.tag=='Rally' else SAGA if cut.tag=='Saga' else []:
        a=cut.cues['dynasty'].start if q is D_MODE else cut.pos(q.a)
        cues.append((a,cut.pos(q.b,False),(q.small+'\n' if q.small else '')+q.text))
    if cut.tag=='Rally':
        for a,b,text in RADIO:cues.append((cut.pos(a),cut.pos(b,False),text))
    if 'heart' in cut.cues:
        c=cut.cues['heart']
        cues.append((c.start+.22,c.end-.08,MATRIARCH[1]+'\n'+MATRIARCH[0]))
    if cut.tag=='Encounters':
        for key,unit_spec in [('mother',MATRIARCH),('chorus',CHOIR),('prism',ORRERY)]:
            c=cut.cues[key]
            cues.append((c.start+.04,c.start+3.44,unit_spec[1]+'\n'+unit_spec[0]))
    for k,s in [('arms','110 件武器\n近战 · 远程 · 灵能 · 召唤 · 重型'),
                ('legions','34 套战甲\n24 支军团 · 102 件誓印装备'),
                ('beasts','11 位首领\n混沌恶魔 · 太空死灵 · 泰伦虫族'),
                ('engine','无畏机甲 · 巨像泰坦 · 帝国骑士'),
                ('grand','泰拉沦陷\nTERRA FALLS')]:
        if k not in cut.cues:continue
        c=cut.cues[k]; cues.append((c.start+(.12 if k=='grand' else .49),c.end-.13,s))
    cues.sort()
    prev=0
    with (OUT/(cut.prefix+'-zh-Hans.srt')).open('w')as f:
        for n,(a,b,name)in enumerate(cues,1):
            assert a+1e-5>=prev and b>a,(cut.tag,n,a,b,prev,name)
            prev=b
            f.write(f'{n}\n{clock(a)} --> {clock(b)}\n{name}\n\n')
if __name__=='__main__':
    from cut import Cut
    for name in ('Rally','Saga','Walls'):export_subs(Cut(name))

