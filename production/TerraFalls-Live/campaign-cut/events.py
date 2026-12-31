from pathlib import Path
import json
def events():
 for name,start in [('iron',0),('wrath3',18),('swarm2',43),('gods3',68),('siege2',118),('ashes3',153)]:
  roll={'swarm2':'Brood','gods3':'Pantheon','siege2':'Siege'}.get(name)
  path=Path('work')/(roll+'.jsonl') if roll else Path('../takes')/name/'events.jsonl'
  for line in path.read_text().splitlines():
   r=json.loads(line)
   p=r['payload']
   if not isinstance(p,dict):continue
   t=(r['ticks']-(330 if name=='iron' else 150))/60
   if 0<=t<{0:18,18:25,43:25,68:50,118:35,153:20}[start]:yield start+t,r['kind'],p.get('kind',r['kind']),p
if __name__=='__main__':
 import collections
 by=collections.defaultdict(list)
 for t,e,k,p in events():
  if e not in ('shot','hit','spawn','art','fall','release','evade','block'): continue
  key=e[:2]+k
  if len(by[key])==0 or t>by[key][-1]+.28:by[key].append(t)
 for k,times in by.items():
  if k.startswith(('hi','sp')) or k.endswith(('ChaosBoltProjectile','WarpNeedle','VenomSpit')):continue
  print(k,' '.join(f'{t:.2f}' for t in times[:24]))

