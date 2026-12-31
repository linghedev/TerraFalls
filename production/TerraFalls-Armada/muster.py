"""Produce the poster at 4K with each unit re-rasterized from its in-game print. The offline copy has 388 selectable original sprites."""
from gallery import *
from armory import asset
from base64 import b64encode

extras={'Dreadnought':'无畏机甲','ImperialKnight':'帝国骑士','Leviathan':'虫巢生物舰',
        'ThunderWing':'雷翼战机','Citadel':'空中要塞舰'}
def group(k):
    for prefix,name in [('arm','武器'),('part','战甲部件'),('suit','成套战甲'),('supply','其他物品')]:
        if k.startswith(prefix):return name
    if k in roster:
        i=roster.index(k)
        return '首领' if i in COMMAND else '敌军' if i in sum(HOST,[]) else '角色与机关'
    return '机甲' if k in ('Dreadnought','ImperialKnight','walker4')else '舰艇与战机'
def assemble():
    d=scale(shrine(),3840)
    data=[]
    for key,x,y,w,h,opts in panorama():
        # Only the rails and room lighting are doubled. Every figure is sampled at its new size.
        spr(d,key,2*x,2*y,2*w,2*h,shadow=12 if h>=140 else 6,**opts)
        alternate=''
        if key.startswith('arm') and int(key[3:])<34:alternate=names['suit'+key[3:]]
        if key.startswith('part'):alternate=names['suit'+str(int(key[4:])//3)]
        if key.startswith('suit'):alternate=names['part'+str(int(key[4:])*3)].split('·')[0].strip()
        n=extras.get(key,names.get(key))
        assert n and 'Mods.'not in n
        data.append(dict(n=n,cat=group(key),tag=alternate,x=round(x,2),y=round(y,2),w=w,h=h,src=asset(key)))
    layer(d,logo,1920,830,w=1206)
    assert len({r['n']for r in data})==len(data)==388
    assert Counter(r['cat']for r in data)=={'武器':110,'其他物品':79,'成套战甲':34,'战甲部件':102,'首领':11,
        '敌军':31,'角色与机关':15,'机甲':3,'舰艇与战机':3}
    path=OUT/'TerraFalls-Collection-4K.png'
    snap(d,path)
    code=(BASE/'muster-template.html').read_text()
    code=code.replace('__POSTER__','data:image/png;base64,'+b64encode(path.read_bytes()).decode('ascii'))
    code=code.replace('__ENTRIES__',json.dumps(data,ensure_ascii=False,separators=(',',':')).replace('<',r'\u003c'))
    assert code.count('data:image/png;base64,')==389
    (OUT/'TerraFalls-Collection.html').write_text(code)
    (CHECK/'muster.html').write_text(code)
    print('UHD 3840x2160,',len(data),'entries,',len(code),'bytes')
if __name__=='__main__':assemble()
