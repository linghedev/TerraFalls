"""Keep full, unpainted tML backbuffers with the boss pose comparison."""
from source import *
from field_frames import get_job,GAMESHA,digest,b64encode

DIRECTORY=LIB/'battles'
shots=[
    ('丝绒无面咏者','紫庭终曲','Divine','divine_17_velvet_',[
        ('降临','intro_boss'),('静默缺口','p2_alcove'),('玫瑰花窗','p3_rose'),('终曲','p4_grandstrike')]),
    ('巢心母体','巢心深潜','Champions','champions_broodheart_',[
        ('举镰预警','telegraph'),('虹吸','siphon'),('反噬','backlash'),('第三阶段','phase3')]),
    ('折光终相','折光星盘','Divine','divine_16_refraction_',[
        ('降临','p1'),('负空间','p2_negspace'),('折射','p3_reflect'),('反击','p4_counterfire')])]
countershots = [
    ('Loadout','loadout_17_velvet_p2','实弹还击'),
    ('Champions','champions_broodheart_phase2','二阶段交火'),
    ('Loadout','loadout_16_refraction_p1','实弹还击')]
def archive():
    DIRECTORY.mkdir(exist_ok=True)
    receipt=[]
    for n,(name,stage,case,prefix,items)in enumerate(shots):
        art=[]
        sources=[(case,prefix+key,label) for label,key in items]
        sources.append(countershots[n])
        for test_name,key,label in sources:
            test=get_job(test_name)
            events=map(json.loads,(test/'events.jsonl').read_text().splitlines())
            assert any(x['name']=='still' and x['details']['name']==key for x in events),key
            p=test/'stills'/(key+'.png')
            a=cv2.imread(str(p))
            assert a.shape==(720,1280,3)
            out=DIRECTORY/(key+'.webp')
            assert cv2.imwrite(str(out),a,[cv2.IMWRITE_WEBP_QUALITY,101])
            assert np.array_equal(cv2.imread(str(out)),a)
            art.append(dict(label=label,src=out.name,sha256=digest(out)))
        receipt.append(dict(name=name,stage=stage,shots=art))
    (DIRECTORY/'shots.json').write_text(json.dumps(dict(build=GAMESHA,units=receipt),ensure_ascii=False,indent=2)+'\n')
def insert(h):
    path=DIRECTORY/'shots.json'
    if not path.is_file():return h
    data=json.loads(path.read_text())
    assert data['build']==GAMESHA
    for unit in data['units']:
        for shot in unit['shots']:
            p=DIRECTORY/shot['src']
            assert digest(p)==shot['sha256']
            shot['src']='data:image/webp;base64,'+b64encode(p.read_bytes()).decode('ascii')
    jsontext=json.dumps(data['units'],ensure_ascii=False,separators=(',',':')).replace('<',r'\u003c')
    fragment="""<style>
#stages{margin-top:18px;padding-top:16px;border-top:1px solid #7b563d}
#stages h2{margin:0 0 10px;font-size:17px;color:#f4d3a1}
#stages nav{display:flex;flex-wrap:wrap;width:100%;margin:8px 0 10px;gap:6px}
#stages button{font-size:13px}
#stages img{display:block;width:100%;height:auto;background:#0c0a11;image-rendering:auto}
#stages h3{font-size:13px;color:#e4d2b9;font-weight:400;margin:7px 0 0}
#stages summary{color:#d1b79b}
#stages .wide{border:0;padding:0;width:100%;cursor:zoom-in;background:#070608;display:block}
#stages dialog{padding:0;border:1px solid #98723a;max-width:96%;width:1280px;background:#181418}
#stages dialog::backdrop{background:#040207dc}
#stages dialog button{width:100%;padding:0;cursor:zoom-out;border:none;display:block}
@media (max-width:610px){#stages button{font-size:12px;padding:5px 7px}}
</style>
<div id="stages">
<h2>战区实机</h2>
<nav id="bossTabs" aria-label="战区"></nav>
<button class="wide" id="inspect" aria-label="查看实机原图"><img id="frame" width="1280" height="720" alt=""></button>
<nav id="sceneTabs" aria-label="战斗阶段"></nav>
<h3 id="moment" aria-live="polite"></h3>
<footer>来自 2.0.1 隔离存档的脚本战斗测试，保留游戏界面。点击画面可查看原图。</footer>
<dialog id="zoomIn"><button aria-label="收起原图" id="dismiss"><img id="shot" alt=""></button></dialog>
</div>
<script id="liveData" type="application/json">__LIVE__</script>
<script>
(()=>{
 const el=id=>document.getElementById(id);
 const all=JSON.parse(el('liveData').textContent);
 const menu=(id,names,act)=>{
   const n=el(id);
   n.replaceChildren();
   names.forEach((name,i)=>{
     const b=document.createElement('button');
     b.textContent=name;
     b.onclick=()=>{Array.from(n.children).forEach((button,q)=>button.setAttribute('aria-pressed',String(q===i)));act(i)};
     n.appendChild(b);
   });
   n.firstChild.click();
 };
 menu('bossTabs',all.map(x=>x.stage),j=>{
   const unit=all[j];
   menu('sceneTabs',unit.shots.map(q=>q.label),i=>{
     const s=unit.shots[i];
     el('moment').textContent=unit.name+'　·　'+s.label;
     el('frame').src=s.src;
     el('frame').alt=el('moment').textContent;
   });
 });
 el('inspect').onclick=()=>{el('shot').src=el('frame').src;el('shot').alt=el('frame').alt;el('zoomIn').showModal()};
 el('dismiss').onclick=()=>el('zoomIn').close();
 el('zoomIn').onclick=e=>{if(e.target===el('zoomIn'))e.target.close()};
})();
</script>""".replace('__LIVE__',jsontext)
    return h.replace('</body>',fragment+'</body>')
if __name__=='__main__':archive()
