from pathlib import Path
from base64 import b64encode
def url(file,mime):return 'data:'+mime+';base64,'+b64encode(Path(file).read_bytes()).decode()
marks=[(0,'恐虐'),(12,'纳垢'),(24,'奸奇'),(37,'色孽'),(50,'诸神之战'),(85,'泰拉沦陷')]
nav=''.join(f'<button data-t="{t}"><span>{int(t)//60:02d}:{int(t)%60:02d}</span>{title}</button>' for t,title in sorted(marks))
Path('player.html').write_text('''<!doctype html><html lang="zh-CN"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><style>body{margin:0}video{display:block;width:100%;aspect-ratio:16/9;border-radius:var(--radius)}nav{display:flex;flex-wrap:wrap;gap:6px;padding-top:8px}button{font-family:var(--font-sans);padding:6px 7px;background:var(--secondary);color:var(--secondary-foreground);border:1px solid var(--border);border-radius:var(--radius);cursor:pointer;font-size:12px}button:hover,button:focus{color:var(--primary);border-color:var(--primary)}span{font-family:var(--font-mono);margin-right:6px}</style></head><body><video playsinline controls preload="metadata" aria-label="泰拉沦陷 · 第四至六幕" poster="'''+url('cover.png','image/png')+'''" src="'''+url('Review.mp4','video/mp4')+'''"></video><nav>'''+nav+'''</nav><script>const v=document.querySelector('video');for(const b of document.querySelectorAll('button'))b.onclick=()=>{v.currentTime=Number(b.dataset.t);v.play()}</script></body></html>''')

