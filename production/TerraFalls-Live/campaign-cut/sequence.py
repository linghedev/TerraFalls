"""Terra Falls. Negative-space matches and hit points. Film times at 60 Hz.
MASTER INs are seconds. Fresh tML coverage INs are frame numbers from tick 150.
The edit never reads audio from the stitched master.
"""
from dataclasses import dataclass
from pathlib import Path
import math
fps=60
duration=96
master='../finale/TerraFalls.mp4'
def frame(t):return int(math.floor(t*60+.5))
@dataclass
class Shot:
    caption:str
    first:int
    last:int
    src:str
    inpt:int
    outpt:int
    lens:tuple
    def index(self,f):
        return min(self.outpt-1,self.inpt+int(((f-self.first)+.5)*(self.outpt-self.inpt)/(self.last-self.first)))
    def stamp(self,i):
        return (self.first+(i-self.inpt)*(self.last-self.first)/(self.outpt-self.inpt))/fps
    @property
    def span(self):return self.last-self.first
    @property
    def speed(self):return (self.outpt-self.inpt)/self.span
    @property
    def path(self):return master if self.src=='F' else 'work/'+self.src+'.mp4'
rollmap={'Brood':(43,68),'Pantheon':(68,118),'Siege':(118,153)}
shots=[]
def cut(name,until,i,o,lens=(1,),src='F'):
    first=shots[-1].last if shots else 0
    if isinstance(lens,(float,int)):lens=(lens,)
    if len(lens)==1:lens=(lens[0],lens[0])
    if len(lens)==2:lens=(*lens,.5,.5)
    if len(lens)==4:lens=(*lens,*lens[2:])
    if src=='F':
        i,o=frame(i),frame(o)
        for roll,(a,b) in rollmap.items():
            if a*fps<=i<b*fps:
                assert o<=b*fps
                i,o,src=i-a*fps,o-a*fps,roll
                break
    shots.append(Shot(name,first,frame(until),src,i,o,lens))
# The opening music box lands on the clock, the piston and the bell tower.
cut('Clockmaker',1.976,18,137,(1.04,1.0,.543,.48),'Home')
cut('The shift',3.493,62,153,(1.07,1.02,.52,.53),'Passage')
cut('Emberline',5.70,334,466,1,'Suit')
cut('The lid',6.64,466,520,(1,1.05,.5,.372),'Suit')
cut('The street',7.49,474,527,(1,1.055,.51,.45),'Gate')
cut('Break the skyline',8.03,517,542,1,'Suit')
cut('Same clock',9.28,571,650,(1.05,1.19,.5,.49),'Home')
cut('Mouth of the rift',11.17,7.74,9.6,(1.69,2.23,.471,.338,.383,.292))
# Cut through the moving shutter and servo steps instead of freezing the hero.
cut('The survivor',11.98,543,580,(1.08,1.16,.459,.575),'Suit')
cut('Greaves',12.23,587,598,(3.25,3.08,.437,.616,.45,.60),'Suit')
cut('Pauldrons',12.50,598,608,(3.23,2.92,.412,.548,.426,.533),'Suit')
cut('Visor',13.16,608,629,(2.2,2.60,.486,.457),'Suit')
cut('Break cover',13.88,629,649,(1.27,1.07,.41,.563),'Suit')
cut('Ignition',14.68,649,695,(1.07,1.0,.42,.48),'Suit')
cut('Drop on the wave',15.88,11.34,12.56,(1.11,1.0,.55,.445))
cut('Backswing',17.08,12.97,14.19,(1.08,1.19,.49,.42))
cut('The cutting edge',18.68,19.30,21.10,(1.18,1.03,.472,.57))
cut('Bolt',20.08,23.5,24.97,(1.03,1.12,.469,.56))
cut('Enemy beam',21.45,120.52,122.0,(1.06,1.16,.49,.596))
cut('Split',22.68,30.32,31.66,(1.12,1.02,.45,.55))
cut('Hammer',24.28,34.06,35.96,(1.04,1.105,.456,.56))
cut('Thunder',25.48,36.71,37.95,(1.23,1.09,.473,.53))
cut('White',26.48,38.10,39.18,(1.16,1.2,.47,.53))
cut('Fire',27.48,39.29,40.45,(1.205,1.145,.505,.525))
cut('Blue',28.48,40.55,41.67,(1.17,1.26,.44,.55))
cut('Angels',30.08,41.8,42.99,(1.20,1.53,.484,.574))
# A golden pair of wings fills the centre, the bio-fleet sweeps across that line.
cut('Biofleet',32.48,43.79,46.42,(1.07,1.0,.5,.45))
cut('Falling spores',33.28,47.91,48.79,(1.05,1.12,.47,.56))
cut('Rupture',35.35,49.34,51.84,(1.0,1.24,.532,.526))
cut('Jump jets',36.17,53.38,54.29,(1.05,1.0,.43,.404))
cut('Overrun',37.235,56.57,58.16,(1.025,1.08,.43,.53,.437,.57))
cut('Call down',38.72,58.16,59.56,(1.08,1.0,.437,.57))
cut('Return fire',41.46,59.56,62.4,(1.0,1.116,.451,.58))
cut('Acquisition',42.52,63.20,64.46,(1.06,1.15,.52,.43))
cut('One salvo',44.905,66.04,67.99,(1.0,1.18,.51,.46))
# Through the missile's burning centre to a red portal. Leave one breath.
cut('Four domains',48.83,68.12,71.37,(1.56,1.04,.5,.329,.5,.45))
cut('Blood',50.78,72.64,74.86,(1.03,1.14,.5,.49))
cut('Break armour',52.88,75.33,77.97,(1.13,1.04,.52,.581))
cut('Garden',54.515,83.01,84.84,(1.03,1.17,.543,.523))
cut('Heartfire',56.74,86.46,88.92,(1.08,1.18,.43,.543))
cut('Counterpoint',58.515,109.35,111.42,(1.24,1.07,.40,.51))
cut('Broken choir',60.555,114.09,116.75,(1.02,1.198,.562,.412))
cut('The disc',62.01,97.24,98.88,(1.294,1.03,.529,.354))
cut('The prism',63.885,100.39,102.20,(1.05,1.15,.573,.539))
cut('Crossfire',65.755,141.19,143.35,(1.0,1.05,.495,.535))
cut('Against the odds',67.175,144.06,145.89,(1.06,1.12,.492,.558))
cut('Hold',68.975,1899,2040,(1.04,1.06,.5,.5),'Siege')
# The inside of the same workshop. The music drops before the last light goes green.
cut('Last man out',72.26,546,689,(1.0,1.076,.486,.566,.589,.561),'Gate')
cut('Green',73.985,689,778,(1.076,1.15,.589,.561,.615,.557),'Gate')
cut('Acknowledge',75.315,2040,2123,(1.06,1.17,.5,.5),'Siege')
cut('Fire',76.12,2123,2172,(1.17,1.0,.5,.5),'Siege')
cut('Fracture',77.31,2185,2274,(1.36,1.02,.45,.39),'Siege')
cut('Walk out of it',78.9,123.64,125.31,(1.19,1.05,.436,.57))
cut('Strike team',80.47,128.43,130.52,(1.04,1.169,.532,.516))
cut('Across the breach',82.1,154.71,156.66,(1.095,1.12,.47,.554))
cut('The vanguard',83.64,158.18,160.41,(1.06,1.0,.4,.55))
cut('Titanfall',85.42,162.08,163.83,(1.03,1.08,.453,.52))
cut('Full battery',86.99,163.83,165.66,(1.08,1.008,.453,.52))
cut('Cruiser down',89.33,165.66,168.40,(1.008,1,.457,.517))
cut('The last shot',91.46,168.4,170.96,1)
cut('Terra Falls',96,171.08,172.92,1)
assert shots[-1].last==duration*fps
def onscreen():
    from events import events
    table=list(events())
    for s in shots:
        if s.src not in rollmap and s.src!='F':continue
        off=rollmap.get(s.src,(0,0))[0]*fps
        for t,e,k,p in table:
            i=frame(t)-off
            if s.inpt<=i<s.outpt and (s.src!='Siege' or t<153):yield s,s.stamp(i),e,k,p
if __name__=="__main__":
    from events import events
    table=list(onscreen())
    for s in shots:
        assert s.outpt>s.inpt and s.last>s.first
        cues='  '.join(f'{k[:8]} {t:.2f}' for row,t,e,k,p in table if e in ['release','art','fall','block','evade'] or e=='shot' and k in ['ThunderImpact','ColossusSiegeBeam','DoctrineShockwaveProj','GreatCleave','ReaperSweep','Inbound','BrassGunlineSalvoProj'] if s==row)
        print('%6.2f %4.2f  %-22s %s'%(s.first/60,s.speed,s.caption,cues))

