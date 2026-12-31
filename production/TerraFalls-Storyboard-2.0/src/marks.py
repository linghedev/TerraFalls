"""Original staging and timing diagrams. Positions are not coordinates in the game."""
from pathlib import Path
import re,html,math
from plates import INK,MECH,COPPER,HOT,GOLD,box,path,group,stroke,ring,orb,ray,knight,soldier,blaze,grad
HERE=Path(__file__).resolve().parent
OUT=HERE.parent/'blocking'
OUT.mkdir(exist_ok=True)
A='#ffc670'
E='#f07e79'
P='#67ddcf'
B='#d4c0fc'
S='#8392a9'
D='#1d2634'
def txt(x,y,v,col='#dfe8f1',size=9,anchor='start',bold=500):
    return f'<text x="{x}" y="{y}" text-anchor="{anchor}" fill="{col}" font-weight="{bold}" font-size="{size}" font-family="PingFang SC,Microsoft YaHei,sans-serif">{html.escape(str(v))}</text>'
def route(q,c=A,dashes=False,w=1.7):
    points=q.copy()
    if len(points)==4:
        start='M%d %d L%d %d'%tuple(points)
    elif len(points)==6:
        start='M%d %d Q%d %d %d %d'%tuple(points)
    elif len(points)==8:
        start='M%d %d C%d %d %d %d %d %d'%tuple(points)
    else:raise ValueError(q)
    a=math.degrees(math.atan2(points[-1]-points[-3],points[-2]-points[-4]))
    dash='stroke-dasharray="4 3"' if dashes else ''
    return f'<path d="{start}" fill="none" stroke="{c}" stroke-width="{w}" {dash}/>'+group(path('M1 0L-8 -3L-6 0L-8 3Z',c),*points[-2:],1,round(a))
def draw(t):
    op=t[0];args=t[1:]
    if op=='@':
        x,y,v=args.split(',',2)
        return txt(int(x),int(y),v,A,9,'middle',600)
    q=[int(v) for v in args.split(',')]
    x=q[0]; y=q[1] if len(q)>1 else 157; r=q[2] if len(q)>2 else 23
    if op in 'PCFE':
        c={'P':A,'C':'#8f99af','F':P,'E':E}[op]
        human=soldier().replace(INK,'#121824').replace(COPPER,c).replace(GOLD,c).replace('#353447',c)
        return group(human,x,y,1.47,0,.43 if op=='C' else 1,op=='E')+box(x-9,y,18,1,c)+orb(x,y-38,1.8,c)
    if op=='B':
        return group(path('M-21 -16L-11 -10L-4 -16L0 -24L5 -16L12 -10L21 -16L17 3L9 10L0 21L-8 11L-17 4Z','#492936')+stroke('M-21 -16L-11 -10L-4 -16L0 -24L5 -16L12 -10L21 -16L17 3L9 10L0 21L-8 11L-17 4Z',E,1.5)+path('M-11 -4L-3 -2L-2 2H-8ZM11 -4L3 -2L2 2H8Z',E)+box(-1,4,2,7,E),x,y,r/23)
    if op in 'DG':
        c=P if op=='D' else B
        return group(path('M0 -15L9 -3L7 7L0 15L-8 7L-10 -3Z','#263344')+stroke('M0 -15L9 -3L7 7L0 15L-8 7L-10 -3ZM0 15V-15M-9 -3H9',c,1.5),x,y,.95)
    if op=='U':
        return group(path('M-19 0V-9H-16V-31H-18V-35H-10V-31H-6V-35H6V-31H10V-35H18V-31H16V-9H19V0Z','#37475a')+box(-17,-30,34,2,P)+box(-7,-18,14,18,INK)+box(-2,-16,4,8,A),x,y)
    if op=='K':return group(knight().replace(MECH,'#465670'),x,y,1.24)
    if op=='T':
        return group(box(-13,-29,26,21,'#364658')+box(-20,-9,42,10,INK)+box(2,-29,33,5,A)+box(-8,-18,17,3,P)+box(-9,-6,20,2,'#6d7b92'),x,y)
    if op=='J':
        return group(path('M-37 0L-39 -9H-32V-15H-19V-24H7L12 -19H32L39 -8L32 0Z','#354358')+box(-11,-23,38,3,A)+box(-25,-16,48,1,P)+box(-31,-6,63,3,INK),x,y)
    if op=='H':
        return group(box(-14,-8,28,6,P)+box(-16,-5,32,1,HOT)+path('M-9 -2L-2 4H6L10 -2Z','#55697d'),x,y)
    if op in 'ALQ':return route(q,{'A':A,'L':P,'Q':E}[op],op=='A',1.9)
    if op=='Z':
        return stroke(f'M{x} {y}l-7 30l10 -2l-9 22h9l-6 27',P,2)
    if op=='X':
        return group(path('M-18 0L-6 -2L-14 -11L-2 -5L0 -19L3 -5L12 -12L7 -2L20 1L5 3L11 12L2 6L-2 17L-5 5L-14 9L-9 2Z',A)+orb(0,0,4,HOT),x,y,r/24)
    if op=='I':return ring(x,y,9,9,'#fff0cb',.9)+stroke(f'M{x-13} {y}h7m12 0h7M{x} {y-13}v7m0 12v7','#fff0cb',1)
    if op in 'OV':return group(orb(x,y,r,P if op=='O' else E),alpha=.07)+ring(x,y,r,r,P if op=='O' else E,1.2)
    if op=='R':
        return group(box(x-y//2,38,y,120,E),alpha=.13)+box(x-y//2,155,y,3,E)+stroke(f'M{x-y//2} 38V158M{x+y//2} 38V158',E,.8)
    if op=='S':
        h=r if len(q)>2 else 6
        return box(x,y,q[2],q[3] if len(q)>3 else 6,'#2d3d50')+box(x,y,q[2],1.5,S)
    if op=='W':
        return box(x-r/2,y,r,157-y,'#27374b')+box(x-r/2,y,r,2,P)
    if op=='Y':
        return group(path('M-4 0L-8 -21L0 -55L6 -34L10 -24L6 -7L1 -1Z',COPPER)+path('M-3 0L0 -38L6 -19L3 -3Z',A),x,y,r/23)
    if op=='M':
        return box(x-20,y-1,40,4,'#334356')+box(x-20,y-1,int(.4*r),4,P if r<80 else E)
    if op=='N':
        return box(x,y,4,4,P)+box(x-2,y+1,8,1,'#ffffff')
    raise KeyError(t)
def table(a,b,c):
    ans=''
    for i,v in enumerate((a,b,c)):
        x=20+i*129
        ans+=box(x,58,102,82,D)+box(x,58,102,1,A if i==2 else '#536274')
        ans+=txt(x+10,75,('01','02','03')[i],S,8)
        ans+=txt(x+51,101,v.split('/')[0],A if i==2 else '#edf3fa',11,'middle',600)
        if '/' in v:ans+=txt(x+51,119,v.split('/')[1],P,8.5,'middle')
        if i<2:ans+=route([x+104,100,x+123,100],A)
    return ans
def render(k,words,shapes):
    res='<svg xmlns="http://www.w3.org/2000/svg" width="1600" height="900" viewBox="0 0 400 225" role="img">'+box(0,0,400,225,'#101723')
    res+=txt(15,20,k+'   /   调度示意',S,8.6)+txt(385,20,'位置与轨迹仅作构图参考',S,8.4,'end')
    res+=box(14,29,371,1,'#2b394a')
    for x in range(20,390,20):res+=box(x,33,.42,135,'#223041')
    for y in range(38,170,20):res+=box(14,y,371,.42,'#223041')
    if shapes[0]=='=':
        res+=table(*shapes[1:].split(','))
    else:
        res+=box(14,158,371,2,'#45546a')
        for t in shapes.split():res+=draw(t)
    res+=box(0,178,400,47,'#192332')
    for i,w in enumerate(words):
        res+=txt(15+i*128,204,'0'+str(i+1),A,9,'start',600)+txt(34+i*128,205,w,'#f4f3ee',10.4,'start',600)
        if i<2:res+=txt(128+i*128,205,'›',S,14,'middle')
    (OUT/(k+'.svg')).write_text(res+'</svg>')
def parse():
    seen={}
    for line in (HERE/'layout.notes').read_text().splitlines():
        if not line or line.startswith('#'): continue
        k,words,shapes=line.split('|')
        words=words.split()
        assert k not in seen and len(words)==3 and all(len(w)<=9 for w in words),line
        render(k,words,shapes)
        seen[k]=words
    return seen
if __name__=='__main__':print(len(parse()))
