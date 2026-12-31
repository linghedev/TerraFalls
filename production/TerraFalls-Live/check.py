from pathlib import Path
import json,sys,subprocess
folder=Path(Path(sys.argv[1]+'.path').read_text())
rows=[json.loads(k) for k in (folder/'events.jsonl').read_text().splitlines()]
w,h=[(e["payload"]["w"],e["payload"]["h"]) for e in rows if e["kind"]=="screen"][0]
path=folder/'shot.rgba'
size=w*h*4
print(w,h,path.stat().st_size//size)
with open(path,'rb') as f:
 for number in sys.argv[2:]:
  f.seek(int(number)*size);frame=f.read(size)
  if len(frame)<size:continue
  subprocess.run(['ffmpeg','-loglevel','error','-y','-f','rawvideo','-pixel_format','rgba','-video_size',f'{w}x{h}','-i','-','-vf','scale=1056:-2','-frames:v','1',number+'.png'],input=frame,check=True)

