"""Assemble the offline review edition. Requires only Python 3.10+ and the adjacent source files."""
from pathlib import Path
import json,re,csv,shutil,hashlib,math,sys
from decimal import Decimal
from collections import Counter
from editorial import FILMS,MODE,UI,TOUR,GROUPS,KEYS,ARMS
import marks
SRC=Path(__file__).resolve().parent
BASE=SRC.parent
ROOT=BASE.parents[1]
FPS=60
DOC=BASE/'docs'
DATA=BASE/'data'
FOLDER=BASE/'frames'
for d in (DOC,DATA,FOLDER):d.mkdir(exist_ok=True)
def load(p):return json.loads(p.read_text(encoding='utf8'))
def save(p,s):
    p.write_text(s,encoding='utf8')
def dump(p,d):
    save(p,json.dumps(d,ensure_ascii=False,indent=1)+'\n')
def frames(x):
    n=Decimal(x)*60
    assert n==int(n),x
    return int(n)
def tc(x):
    return f'{x//3600:02}:{(x//60)%60:02}:{x%60:02}'
def dur(x):
    return ('%.3f'%(x/60)).rstrip('0').rstrip('.')
def rng(a,b):
    return tc(a)+' – '+tc(b)
def index(k,n):return f'{k}{n:03}'
def table(p,fields,rows):
    with p.open('w',encoding='utf-8-sig',newline='')as fp:
        w=csv.writer(fp)
        w.writerow(fields);w.writerows(rows)
def digest(p):
    return hashlib.sha256(p.read_bytes()).hexdigest()
def cue_style(k,s,ui,tag):
    if not s:return ''
    if s in [x[0]for x in FILMS.values()]:return '字标落定 · 上下留白'
    if tag:return '势力名签 · 同一角跨镜'
    if ui in ['神','敌'] or ' · ' in s and k=='B':return '首领名牌 · 与原生名牌择一'
    if k=='M' and ('钟只响' in s or '回来' in s):return '叙事短句 · 静入静出'
    return '功能短签 · 给操作区让位'
def name_for(s):
    return {'C':'构图示意，待制作','R':'场景实机静帧，动作待实录','P':'调度示意，原动作待补拍'}[s['mode']]
def scan(k):
    meta=FILMS[k]
    m={'k':k,'title':meta[0],'duration':meta[1],'lead':meta[2],'intent':meta[3],'palette':meta[4],'color':meta[5],'chapters':[],'shots':[],'cc':[]}
    prev=0
    for line in (SRC/(k+'.board')).read_text().splitlines():
        if not line:continue
        a=line.split('|')
        if line[0]=='#':
            assert len(a)==5
            i,t,motif,mx,note=a
            left,right=map(frames,i[1:].split('-'))
            assert prev==left and (not m['chapters'] or ch['end']==prev)
            ix=len(m['chapters'])
            ch={'n':ix+1,'start':left,'end':right,'title':t,'goal':motif,'music':mx,'prep':note,'from':len(m['shots']),'to':None}
            m['chapters'].append(ch)
            continue
        assert 8<=len(a)<=10,line
        end,ref,title,cam,act,foley,cut,ui,cc,tag=a+['']*(10-len(a))
        end=frames(end)
        ii=len(m['shots'])
        code=index(k,ii+1)
        assert prev<end<=ch['end'] and ui in UI,(code,line)
        mode='C' if ref.startswith('!') else ('P' if ref.startswith('~')else 'R')
        cine=ref[1:].split(':')[0] if mode=='C' else ''
        ref=ref.split(':')[-1].lstrip('~')
        if ref:needed.add(ref)
        assert ref or code=='M135'
        assert all([title,cam,act,foley,cut])
        assert mode!='P'or code in sketches,code
        if tag:assert 0<=int(tag[1:])<34 and k=='L'
        cue=''
        if cc:
            cue,*tail=cc.split('~')
            out=prev+frames(tail[0]) if tail else end
            assert out-prev>=72 and out<=meta[1]*60 and (not m['cc']or prev>=m['cc'][-1]['end']),(code,cue)
            m['cc'].append({'id':code,'txt':cue,'start':prev,'end':out,'type':cue_style(k,cue,ui,tag)})
        ccount=len(m['cc'])-1
        if ccount<0 or m['cc'][ccount]['end']<=prev:ccount=-1
        s={'id':code,'i':ii,'ch':ix,'start':prev,'end':end,'mode':mode,'ref':ref,'art':cine,'layout':sketches.get(code),'title':title,'cam':cam,'act':act,'foley':foley,'cut':cut,'ui':ui,'cc':ccount,'tag':tag}
        if cine:assert (BASE/f'plates/{cine}.svg').is_file(),code
        lookup[code]=s
        m['shots'].append(s);prev=end;ch['to']=ii
    assert prev==meta[1]*FPS==ch['end']
    m['cinema']=sum(s['end']-s['start']for s in m['shots']if s['mode']=='C')
    return m
sketches=marks.parse()
needed=set()
lookup={}
movies={k:scan(k)for k in FILMS}
assert all(i in lookup for i in sketches)
inv=load(SRC/'inventory.json')
verified=ROOT/'production/evidence/v2.0.0/verified.json'
guide=ROOT/'docs/Fieldbook.html'
if guide.exists() and verified.exists():
    source=json.loads(guide.read_text().split('id="registry" type="application/json">')[1].split('</script>')[0])['zh']
    base=load(verified)
    assert base['version']=='2.0.0' and all(x['passed'] for x in base['runs'].values())
    archive={'verified':{k:base[k] for k in ('version','tModLoader','mod_sha256')},'registry':source}
    dump(SRC/'registry.json',archive)
else:archive=load(SRC/'registry.json')
refs={}
for key in sorted(needed,key=lambda i:(i[0],int(i[1:]))):
    info=inv[key]
    source=ROOT/info['path']
    dest=FOLDER/(key+'.png')
    if not dest.exists()or digest(dest)!=info['sha']:
        assert digest(source)==info['sha']
        shutil.copyfile(source,dest)
    assert digest(dest)==info['sha']
    refs[key]={j:info[j]for j in ('group','file','tick','w','h')}
    refs[key]['src']='frames/'+dest.name
reg=archive['registry']
fac=reg['factions']
arms=reg['arms']
recipes=reg['recipes']
assert (len(fac),len(arms),len(recipes))==(34,110,259)
assert sum(1 for a in arms if any(r['key']==a['key'] for r in recipes))==108
for a in fac:
    ids=[s['id'] for s in movies['L']['shots']if s['tag']=='F'+str(a['i'])]
    assert len(ids)==2 and int(ids[1][1:])==int(ids[0][1:])+1
    assert movies['L']['cc'][lookup[ids[0]]['cc']]['txt']==a['label'],a['label']
    a['shots']=ids
    a['tactic']='军团战技' if a['i']<24 else '试炼专武'
for a in arms:
    a['shot']=ARMS.get(a['i'],'')
    a['recipes']=[]
    for r in recipes:
        if r['key']!=a['key']:continue
        station='、'.join({'Workbench':'工作台','ImperialForge':'帝国铸造台','Anvil':'铁砧'}[j]for j in r['stations'])
        a['recipes'].append(station+' · '+'、'.join(item['label']+' ×'+str(item['stack']) for item in r['needs'])+(' · '+'、'.join(r['when']) if r['when'] else ''))
    a['route']=a['route'].replace('巨眼降临','亚空间降临')
multi=Counter(s['mode'] for s in lookup.values())
assert len(lookup)==440 and sum(m['duration'] for m in movies.values())==720
assert movies['M']['cinema']==36*60 and all(movies[k]['cinema']==0 for k in 'LWBT')
for k in [x[0]for x in TOUR]+[s for g in GROUPS for s in g[1].split()]+[q for r in KEYS for q in r[:2]]+list(ARMS.values()):assert k in lookup,k
beatrows=[]
for line in (SRC/'beats.txt').read_text().splitlines():
    sid,*items=line.split('|')
    shot=lookup[sid]
    assert 'beats' not in shot
    shot['beats']=[]
    last=-1
    for it in items:
        fr,what=it.split(' ',1)
        fr=int(fr)
        assert last<fr<shot['end']-shot['start'],(sid,fr)
        last=fr
        shot['beats'].append([fr,what])
        beatrows.append([sid,'演出节拍' if shot['mode']=='C' else '实录目标，以真实动作调整',fr,tc(shot['start']+fr),what])
assert all('beats' in x for x in lookup.values()if x['mode']=='C')
table(DATA/'Keyframes.csv',['镜号','性质','镜内建议帧','计划时间码','动作与视线'],beatrows)
print('Key beats',len(beatrows),'in',len({r[0]for r in beatrows}),'shots')
project={'movies' :movies,'order':list(movies),'ui':UI,'modes':MODE,'tour':TOUR,'groups':GROUPS,'keys':KEYS,'arms':arms,'fac':fac,'refs':refs,'version':archive['verified'],'counts':dict(multi)}
dump(DATA/'Storyboard.json',project)
print('shots',len(lookup),'chapters',sum(len(m['chapters'])for m in movies.values()),'cards',sum(len(m['cc'])for m in movies.values()),'frames',sum(m['duration']*60 for m in movies.values()),'refs',len(refs),'routes',len(sketches),multi)
def cueOf(m,s,export=False):
    if s['cc']<0:return ''
    c=m['cc'][s['cc']]
    a=c['txt']
    if export:
        return ('延续 · ' if s['id']!=c['id'] else '')+a
    return a
def seq(s):
    a='frames/'+s['ref']+'.png' if s['ref'] else ''
    b='plates/'+s['art']+'.svg' if s['art']else ''
    c='blocking/'+s['id']+'.svg' if s['layout']else ''
    return c or b or a, a, b or c
def doc(k,m):
    lines=['# 《'+m['title']+'》逐镜审阅稿','',m['lead']+' '+m['intent'],'',f"本片共 {m['duration']} 秒，{len(m['shots'])} 镜。采用 60 帧时间码，依次为分、秒、帧。出点对应下一镜首帧。",'','当前仅用于方案审批。原档截图含测试场景与界面。拍摄时重新构图、录制，字卡和声效均为提案。','']
    for j,ch in enumerate(m['chapters']):
        lines+=['## '+f"{j+1:02}　{ch['title']}　{rng(ch['start'],ch['end'])}",'',ch['goal'],'','**声音走向**　'+ch['music'],'','**取景条件**　'+ch['prep'],'']
        for s in m['shots'][ch['from']:ch['to']+1]:
            code=s['id'];f=s['end']-s['start']
            primary,ref,art=seq(s)
            media=[]
            if art:media.append('[构图图解](../'+art+')')
            if ref:media.append('[实机参考](../'+ref+')')
            lines+=['### '+code+'　'+s['title']+'　'+rng(s['start'],s['end']),'',f"{dur(f)} 秒 · {f} 帧　/　{name_for(s)}　/　{s['cam']}　/　"+'　'.join(media),'',s['act'],'','- **动作声**　'+s['foley'],'- **剪点**　'+s['cut'],'- **界面**　'+UI[s['ui']]]
            if s['layout']:lines+=['- **动作次序**　'+' → '.join(s['layout'])]
            if 'beats' in s:
                lines+=['- **镜内节拍**　'+('电影演出设计' if s['mode']=='C' else '建议取材位置，实际按游戏动作对齐')+'。'+' → '.join(f'第 {n} 帧 {t}' for n,t in s['beats'])]
            if s['cc']>=0:
                card=m['cc'][s['cc']]
                lines+=['- **画面文字**　'+cueOf(m,s,True)+'　'+rng(card['start'],card['end'])+'　'+card['type']]
            lines+=['']
    save(DOC/(k+'-Shots.md'),'\n'.join(lines))
allrows=[];pickup=[];cards=[];bychap=[];cinema=[]
for k,m in movies.items():
    doc(k,m)
    for ch in m['chapters']:
        bychap.append([m['title'],ch['n'],ch['title'],index(k,ch['from']+1),index(k,ch['to']+1),tc(ch['start']),tc(ch['end']),dur(ch['end']-ch['start']),ch['goal'],ch['music'],ch['prep']])
    for c in m['cc']:cards.append([m['title'],c['id'],tc(c['start']),tc(c['end']),c['end']-c['start'],c['txt'],c['type']])
    for s in m['shots']:
        ch=m['chapters'][s['ch']]
        _,ref,layout=seq(s)
        raw=inv[s['ref']] if ref else {}
        row=[m['title'],s['id'],ch['title'],tc(s['start']),tc(s['end']),s['start'],s['end'],s['end']-s['start'],dur(s['end']-s['start']),'电影演出' if s['mode']=='C'else '计划实机',name_for(s),s['title'],s['cam'],s['act'],s['foley'],s['cut'],UI[s['ui']],cueOf(m,s,True),' → '.join(s['layout']or[]),ch['prep'],ref,layout,raw.get('file',''),raw.get('tick','')]
        allrows.append(row)
        if s['mode']=='P':pickup.append(row)
        if s['mode']=='C':cinema.append(row)
heads='片名 镜号 章节 入点 出点 入帧 出帧不含 时长帧 时长秒 画面来源 审阅依据 镜头名 景别与机位 画面动作和结果 拟音 剪点与衔接 画面界面 画面文案 动作次序 拍摄条件 实机路径 示意图路径 来源文件名 验收记录Tick'.split()
for filename,rows in [('Shotlist',allrows),('Pickups',pickup),('Cinema',cinema)]:
    table(BASE/(filename+'.csv') if filename=='Shotlist'else DATA/(filename+'.csv'),heads,rows)
table(DATA/'Titles.csv','片名 首镜 入点 出点 帧数 文字 字卡类别'.split(),cards)
table(DATA/'Chapters.csv','影片 段号 章节 首镜 尾镜 入点 出点 秒数 目的 声音方向 取景条件'.split(),bychap)
table(DATA/'Factions.csv','势力 主打 首镜 尾镜 联络人 委托 试炼 专武 战甲'.split(),[[a['label'],a['tactic'],*a['shots'],a['post'],a['mission'],a['trial'],a['seal'],'、'.join(a['gear'])] for a in fac])
table(DATA/'Arms.csv','武器 镜头示例 攻击类别 操作 获取 配方'.split(),[[a['label'],a['shot'] or '仅收录武库索引',a['damageClass'].strip(),a['controls'],a['route'],'\n'.join(a['recipes']) or '战役掉落'] for a in arms])
table(DATA/'Stills.csv','素材编号 文件 验收场景 原文件名 横像素 纵像素 记录Tick 原始校验码 相关镜号'.split(),[[k,o['src'],o['group'],o['file'],o['w'],o['h'],o['tick'],inv[k]['sha'],' '.join(s['id'] for s in lookup.values()if s['ref']==k)]for k,o in refs.items()])
timing=['# 泰拉沦陷　导演审阅路线','','当前审阅五支片的镜头、节奏、文字、声音意图和实机边界。全系列时长 12 分钟，按 60 帧逐镜计算。只看关键镜可先读以下 24 项。','','| 镜号 | 入点 | 本次看什么 | 预览 |','|---|---|---|---|']
for code,t in TOUR:
    s=lookup[code];primary,ref,alt=seq(s)
    timing.append(f"| {code} | {tc(s['start'])} | {t} | [{s['title']}](../{primary}) |")
timing+=['','## 影片与章节','','首帧从零计，出点不包含在本镜内。每支片时间独立。']
for k,m in movies.items():
    timing+=['',f"### [{m['title']}]({k}-Shots.md)　{m['duration']} 秒 · {len(m['shots'])} 镜",'',m['intent'],'','| 时间码 | 镜号范围 | 章节 | 观众要看见什么 |','|---|---|---|---|']
    for ch in m['chapters']: timing.append('| '+rng(ch['start'],ch['end'])+' | '+index(k,ch['from']+1)+'–'+index(k,ch['to']+1)+' | '+ch['title']+' | '+ch['goal']+' |')
timing+=['','## 关键剪点','','以秒和帧为节奏提案。拍摄时优先服从真实出招与可读性。','']
for a,b,t,z in KEYS:
    timing+=['### '+a+('–'+b if a!=b else '')+'　'+t,'',rng(lookup[a]['start'],lookup[b]['end']),'',z,'']
save(DOC/'Director.md','\n'.join(timing))
if (SRC/'viewer.html').exists():
    template=(SRC/'viewer.html').read_text()
    raw=json.dumps(project,ensure_ascii=False,separators=(',',':')).replace('<','\\u003c')
    assert template.count('%%PROJECT%%')==1
    save(BASE/'index.html',template.replace('%%PROJECT%%',raw))
