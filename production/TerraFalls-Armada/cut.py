"""60 Hz negative cut list. Insertions anchor to source frames, before that frame plays."""
from dataclasses import dataclass
from source import WORK,OUT,BASE
from sequence import frame
FPS=60
ACTIONS=('arms','dynasty','legions','heart','beasts','engine')
@dataclass(frozen=True)
class Piece:
    name:str
    at:int
    length:int
    original:int
    @property
    def stop(self):return self.at+self.length
    @property
    def start(self):return self.at/FPS
    @property
    def dur(self):return self.length/FPS
    @property
    def end(self):return self.stop/FPS
    @property
    def src(self):return self.original/FPS
class Cut:
    def __init__(self,tag):
        self.edit=tag
        self.single=tag in ('RallyLogo','SagaLogo')
        if self.single:tag=tag.removesuffix('Logo')
        self.tag=tag
        if tag=='Rally':
            changes=[(17.08,192),(20.08,96),(25.48,192),(44.905,192),(44.905,192),(77.31,190)]
            self.close=frame(91.46)
            self.tail=5760-self.close
        elif tag=='Saga':
            changes=[(18,192),(0,0),(38,192),(68,268),(68,201),(123.16667,199)]
            self.close=frame(170.95)
            self.tail=272
        elif tag=='Walls':
            changes=[(0,192),(0,0),(0,192),(0,0),(0,192),(0,190)]
            self.close=0;self.tail=272
        elif tag=='Encounters':
            changes=[(0,0)]*len(ACTIONS)
            self.close=0;self.tail=0
        else:raise ValueError(tag)
        # Keep the gameplay and boss reveals. In the single-card cut the only
        # inventory graphic is the stationary title at the end.
        if self.single:
            changes=[(at,n if key in ('dynasty','heart') else 0)
                     for key,(at,n) in zip(ACTIONS,changes,strict=True)]
        cursor=0
        src=0
        self.clips=[]
        self.cues={}
        assert len(ACTIONS)==len(changes)
        for key,(point,span) in zip(ACTIONS+('grand',),changes+[(self.close/FPS,self.tail)]):
            if not span: continue
            target=frame(point)
            assert target>=src
            if target>src:
                self.clips.append(Piece('live',cursor,target-src,src))
                cursor+=target-src
            src=target
            q=Piece(key,cursor,span,src)
            self.cues[key]=q
            self.clips.append(q)
            cursor+=span
        if tag=='Encounters':
            for name,span in (('mother',288),('chorus',288),('prism',288),('beasts',174)):
                cue=Piece(name,cursor,span,0)
                self.clips.append(cue)
                self.cues[name]=cue
                cursor+=span
        self.length=cursor
        self.duration=cursor/60
        self.prefix='TerraFalls-'+tag+('-Logo' if self.single else '-Armada')
        self.hq=OUT/(self.prefix+'-1080p.mp4')
        self.share=OUT/(self.prefix+'-720p.mp4')
        self.audio=WORK/(self.edit+'-mix.wav')
        self.neg=WORK/(self.edit+'-print.mp4')
    def pos(self,t,post=True):
        x=frame(t)
        return (x+sum(c.length for c in self.cues.values()if (c.original<x or (post and c.original==x)) and c.name!='grand'))/FPS
    def show(self):
        print(self.tag,self.duration,[(c.name,round(c.start,2))for c in self.clips])
if __name__=='__main__':
    for n in ('Rally','Saga','Walls'):Cut(n).show()

