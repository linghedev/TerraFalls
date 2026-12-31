from pathlib import Path
import sys,json
from collections import Counter
job=Path(Path(sys.argv[1]+'.path').read_text())
rows=[json.loads(x) for x in (job/'events.jsonl').read_text().splitlines() if x.endswith('}')]
print('spawns',Counter(r['payload']['kind'] for r in rows if r['kind']=='spawn'))
for row in rows:
 if row['kind']!='pose':continue
 mobs=row['payload']['mobs']
 if not mobs:continue
 print((row['ticks']-150)//60,'s',len(mobs),'enemies',sum(i['y']< -65 for i in mobs),'airborne',len({(m['x']//40,m['y']//50) for m in mobs}),'cells')
print('last tick',rows[-1]['ticks'])

