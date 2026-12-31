from pathlib import Path
from base64 import b64encode
def url(file,mime):
    return 'data:'+mime+';base64,'+b64encode(Path(file).read_bytes()).decode()
marks=[(0,'巨眼'),(11.16,'着甲'),(25.29,'军团'),(30.08,'虫巢'),(44.9,'神域'),(67.18,'反击')]
nav=''.join(f'<button data-t="{t}"><span>{round(t)//60:02d}:{round(t)%60:02d}</span>{title}</button>' for t,title in marks)
html='''<!doctype html><html lang="zh-CN"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>泰拉沦陷 · 反击</title>
<style>
body{margin:0}
video{display:block;width:100%;height:auto;aspect-ratio:16/9;border-radius:var(--radius,7px);outline-offset:2px}
figure{display:block;margin:0;position:relative}
figure img{position:absolute;pointer-events:none;width:27%;height:auto;left:36.5%;top:47%;filter:drop-shadow(0 2px 7px #030107)}
figure.played img{display:none}
nav{display:grid;grid-template-columns:repeat(6,minmax(0,1fr));gap:6px;margin-top:8px}
button{display:flex;align-items:center;justify-content:center;gap:7px;font:500 13px/1.3 var(--font-sans,sans-serif);min-height:34px;
border-radius:var(--radius,7px);border:1px solid var(--border,#cccccc);color:var(--secondary-foreground,inherit);background:var(--secondary,transparent);cursor:pointer;padding:6px 1px;white-space:nowrap}
button span{font:500 11px/1.2 var(--font-mono,monospace);opacity:.84;font-variant-numeric:tabular-nums}
button:focus-visible,button:hover{border-color:var(--primary,currentColor)}
button[aria-current="true"]{color:var(--primary-foreground,white);background:var(--primary,#414142);border-color:var(--primary,#414142)}
button[aria-current="true"] span{color:inherit}
@media(max-width:605px){nav{grid-template-columns:repeat(3,minmax(0,1fr))}}
@media(max-width:291px){nav{grid-template-columns:repeat(2,minmax(0,1fr))}}
</style></head><body>
<figure><video playsinline controls preload="metadata" aria-label="泰拉沦陷 · 反击，一分三十六秒实机宣传片" poster="'''+url('cover.png','image/png')+'''" src="'''+url('Review.mp4','video/mp4')+'''"></video><img alt="" aria-hidden="true" src="'''+url('../takes/iron/TerraFalls-Title.png','image/png')+'''"></figure>
<nav aria-label="跳转到片段">'''+nav+'''</nav><script>
const v=document.querySelector('video'),marks=[...document.querySelectorAll('button')];
v.addEventListener('play',()=>v.parentElement.classList.add('played'),{once:true});
function show(){let at=marks.filter(b=>Number(b.dataset.t)<=v.currentTime+.001).pop();for(const b of marks)b.setAttribute('aria-current',String(b===at&&!v.ended))}
for(const b of marks)b.addEventListener('click',()=>{v.currentTime=+b.dataset.t;v.play().catch(()=>{});show()});
v.addEventListener('timeupdate',show);v.addEventListener('ended',show);
</script></body></html>'''
assert len(html.encode())<25*1024*1024
Path("player.html").write_text(html)
print('player',round(len(html.encode())/2**20,2),'MiB')

