"""Proof prints made from NPC, item and armor renders read back from tModLoader."""
from gallery import *
import base64
books=CHECK/'boss'
books.mkdir(exist_ok=True)
DARK='171421'
units=[('VelvetCantorNpc','丝绒无面咏者','d0519f'),('BroodheartMatriarch','巢心母体','e54a61'),('RefractionAvatar','折光终相','397def')]
def scans():
    ed=BASE/'art-2.0.0'
    old=np.memmap(ed/'frames.rgba',np.uint8,mode='r')
    a={}
    for i in map(json.loads,(ed/'atlas.jsonl').read_text().splitlines()):
        if i['group']=='npc' and i['index']!=0:continue
        k=i['key'] if i['group']=='npc' else i['group']+str(i['index'])
        raw=old[i['pos']:i['pos']+i['h']*i['w']*4].reshape(i['h'],i['w'],4)
        b=raw[:,:,[2,1,0,3]].copy()
        b[:,:,:3]=np.rint(np.minimum(255.,b[:,:,:3]*255./np.maximum(b[:,:,3:],1)))
        a[k]=b
    return a
def gameframes(old):
    for j,(key,_,_)in enumerate(units):
        assert len(sprites[key])==8
        assert cv2.imwrite(str(books/f'{j}-old.png'),old[key])
        for i,a in enumerate(sprites[key]):
            entry=next(r for r in atlas if r['group']=='npc'and r['key']==key and r['index']==i)
            w,h=[(160,160),(208,192),(176,160)][j]
            y,x=entry['top']+(h-entry['size'])//2,entry['left']+(w-entry['size'])//2
            plate=np.zeros((h,w,4),np.uint8)
            plate[y:y+a.shape[0],x:x+a.shape[1]]=a
            assert np.count_nonzero(plate[:,:,3])==np.count_nonzero(a[:,:,3])
            assert cv2.imwrite(str(books/f'{j}-{i}.png'),plate)

def proofs(old):
    h,w=1230,1640
    board=np.full((h,w,3),col('171320'),np.uint8)
    line(board,40,134,w-40,134,'ac7845',2)
    label(board,'泰拉沦陷',180,78,30,'gold',5)
    label(board,'首领图鉴',w-183,80,22,'ivory',6,'hei')
    for z,s in enumerate(['旧版','现版','蓄力','出招']):
        label(board,s,[459,777,1095,1413][z],184,18,'gold' if not z else 'ivory',3,'hei')
    for y,(key,name,color) in enumerate(units):
        cy=371+y*326
        box(board,39,cy-143,1562,303,'221b2a' if y%2==0 else '1f1c2e')
        box(board,39,cy-143,5,303,color)
        label(board,name if len(name)<6 else name[:4],167,cy-20 if len(name)>5 else cy,19,'ivory',3)
        if len(name)>5:label(board,name[4:],167,cy+37,19,'ivory',3)
        for i,n in enumerate([-1,0,2,3]):
            x=[459,777,1095,1413][i]
            a=old[key] if n==-1 else sprites[key][n]
            glow(board,x,cy,189,145,color,.086 if n==-1 else .25)
            z=min(291/a.shape[1],272/a.shape[0],2.)
            layer(board,a,x+2,cy+9,k=z,op=.52,dim=1)
            layer(board,a,x,cy,k=z)
    snap(board,OUT/'TerraFalls-Bosses.png')
    snap(scale(board,844),CHECK/'boss-compare.png')

def webpage(inline=False):
    def uri(p):
        if not inline:return str(p.resolve())
        return 'data:image/png;base64,'+base64.b64encode(p.read_bytes()).decode('ascii')
    cells=[]
    for j,(k,name,_) in enumerate(units):
        layers=''.join(f'<img src="{uri(books/f"{j}-{i}.png")}" data-pose="{i}" alt="{name}"'+(' hidden' if i!=0 else '')+'>' for i in range(8))
        cells.append(f'''<section><b>{name}</b><div class="before"><img alt="{name}旧版" src="{uri(books/f"{j}-old.png")}"></div><div class="after">{layers}</div><small aria-live="polite"></small></section>''')
    h='''<!doctype html><html lang="zh-CN"><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1">
<title>泰拉沦陷 · 三位首领</title>
<style>
*{box-sizing:border-box}body{margin:0;color:var(--foreground,#eee);font:14px/1.5 var(--font-sans,system-ui)}
header{display:flex;align-items:center;flex-wrap:wrap;gap:8px;margin:0 0 13px;font-size:13px;color:var(--muted-foreground,#999)}
nav{display:flex;align-items:center;gap:5px;flex-wrap:wrap}
button{font:inherit;color:var(--foreground,#ddd);border:1px solid var(--border,#464451);border-radius:var(--radius,6px);background:transparent;padding:4px 11px;cursor:pointer}
button[aria-pressed=true]{background:var(--foreground,#eee);border-color:var(--foreground,#eee);color:var(--background,#121222)}
main{display:grid;grid-template-columns: repeat(3,minmax(0,1fr));gap:1px;overflow:hidden;border-radius:var(--radius,8px)}
section{background:#191621;color:#ffdd9d;text-align:center;min-width:0}
b{display:block;padding:13px 0 8px;font-weight:600;letter-spacing:.07em}
.before,.after{display:flex;align-items:center;justify-content:center;height:207px;background:#232030;padding:0}
.before{background:#191621;border-bottom:1px solid #423448}.after{background:radial-gradient(ellipse 80% 83% at center,#39283e,#211d30)}
section:nth-child(2) .after{background:radial-gradient(ellipse 80% 83% at center,#3d2130,#201c2a)}
section:last-child .after{background:radial-gradient(ellipse 80% 83% at center,#203557,#191b2a)}
img{image-rendering:pixelated;max-width:100%;max-height:100%;object-fit:contain}
small{display:block;padding:7px 2px 11px;color:#f1e6d3;font-size:12px}
footer{font-size:12px;color:var(--muted-foreground,#bbb);margin:9px 0}
@media(max-width:610px){b{font-size:12px;letter-spacing:0}.before,.after{height:35vw}button{padding:3px 7px}header{gap:5px}nav{display:grid;grid-template-columns:repeat(4,1fr);width:100%}}
</style>
<body><header><span>上排为旧版，下排切换动作</span><nav></nav></header><main>''' + ''.join(cells) + '''</main>
<footer>tModLoader 实机图鉴 · 每位首领 8 个姿态</footer>
<script>
const keys=['待机一','待机二','蓄力','姿态四','姿态五','姿态六','姿态七','姿态八'];
const poses=[
  ['待机','呼吸','抬爪蓄力','冲刺','鸣钟','阶段转换','硬直','受击踉跄'],
  ['待机','呼吸','举镰预警','突击 / 转阶段','前镰斩击','虹吸 / 核心暴露','失衡','濒死'],
  ['待机','呼吸','收翼蓄力','展翼 / 转阶段','施法','护盾破裂','折光攻击','濒死']
];
const nav=document.querySelector('nav');
const imgs=[...document.querySelectorAll('[data-pose]')];
function choose(i){document.querySelectorAll("section small").forEach((e,j)=>e.textContent=poses[j][i]);imgs.forEach(el=>el.hidden=Number(el.dataset.pose)!==i);[...nav.children].forEach((el,k)=>el.setAttribute('aria-pressed',i===k))}
keys.forEach((s,i)=>{const el=document.createElement('button');el.innerText=s;el.onclick=()=>choose(i);nav.append(el)});choose(0);
</script></body></html>'''
    if inline:
        h=h.replace('<style>','<style>body{max-width:780px;padding:28px 16px;margin:0 auto!important;background:#111017}header{margin-top:12px!important}')
    return h
if __name__=='__main__':
    orig=scans()
    gameframes(orig)
    proofs(orig)
    (CHECK/'boss.html').write_text(webpage())
    from arena import insert
    (OUT/'TerraFalls-Bosses.html').write_text(insert(webpage(True)))

