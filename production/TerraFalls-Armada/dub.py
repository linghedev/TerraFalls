"""Conform the project's own recordings. No music downloads or synthesis.
Hold the old dialogue and high points on their cuts. All inserts are in 800-sample ticks.
"""
from encounters import *
import soundfile as sf
from scipy.signal import resample_poly
from contextlib import chdir
from functools import lru_cache
with chdir(ROLL):
    import mix as desk

HZ=48000
def read(p):
    a,r=sf.read(p,dtype='float32',always_2d=True)
    assert r==HZ and a.shape[1]==2,(p,r,a.shape)
    return a
def db(g):return 10.**(g/20.)
def tick(t):return round(t*HZ)

class Dub:
    def __init__(self,cut):
        self.cut=cut
        self.length=cut.length*800
        self.main=np.zeros((self.length,2),'f')
        desk.L=self.length
        desk.fx=np.zeros_like(self.main)
        desk.record=[]
        desk.last.clear()
        self.recent={}
    def lay(self,a,c,start,gain=0,splice=.075):
        # Short, equal-power edits with handles wherever the original is continuous.
        src=tick(start)
        dst=c.at*800
        span=c.length*800
        assert 0<=src and src+span<=len(a),(start,c,len(a))
        before=min(tick(splice),src,dst)
        after=min(tick(splice),len(a)-src-span,self.length-dst-span)
        w=np.ones(span+before+after,'f')
        if before:w[:2*before]=np.sin(np.linspace(0,math.pi/2,2*before))
        if after:w[-2*after:]=np.cos(np.linspace(0,math.pi/2,2*after))
        if not before and dst:w[:1680]*=np.linspace(0,1,1680)
        if not after and dst+span<self.length:w[-1920:]*=np.linspace(1,0,1920)
        self.main[dst-before:dst+span+after]+=a[src-before:src+span+after]*(w*db(gain))[:,None]
    def score(self):
        cut=self.cut
        m=desk.read('score')
        if cut.tag in ('Walls','Encounters'):
            self.main[:]=m[-self.length:]*db(-.86)
            self.main[:600]*=np.linspace(0,1,600)[:,None]
            if cut.tag=='Encounters':
                # Continue the final chord and leave space under the reveal.
                desk.at('bell',14.71,-16,.12,.64,room=.74,span=2.55,tail=.84)
            return
        long=cut.tag=='Saga'
        src=read(WORK/'suite.wav' if long else ROLL/'work/mix.wav')
        if long:
            theme=read(next((LIVE/'finale/sound').glob('music-105s-*.wav')))
            metal=read(ROOT/'production/TerraFalls-Trailer/Project/audio/Anvil.wav')
        for c in cut.clips:
            if c.name=='live':self.lay(src,c,c.src,-3.0 if long else -.25)
            elif long:
                choice={
                    'arms':(metal,26.25,-.48),
                    'legions':(metal,39.80,-.86),
                    'heart':(theme,3.35,-1.26),
                    'beasts':(theme,7.8166666666667,.02),
                    'engine':(theme,55.16666666666667-199/60,-1.50),
                    'grand':(theme,105-c.dur,-.57)
                }
                self.lay(choice[c.name][0],c,*choice[c.name][1:])
            else:
                if c.name=='grand':
                    self.lay(src,c,c.src,-.25)
                else:
                    st,g={
                        'arms':(17.08333333-3.2,.96),'legions':(25.48333333-3.2,.6),
                        'dynasty':(20.08333333-1.6,1.15),
                        'heart':(38.5,.43),'beasts':(41.7,-.6),
                        'engine':(77.31666666,-1.72)
                    }[c.name]
                    self.lay(m,c,st,g)
    def events(self,k,start,i,o,n):
        lines=(SHOOT/(k+'.jsonl')).read_text().splitlines()
        extra={'BroodheartLashProj':('Spit',.35,-10,.83),'HostileVolley':('Rush',.26,-17,.81)}
        for e in map(json.loads,lines):
            f=e['ticks']-150
            if not i<=f<o:continue
            p=e['payload']
            if not isinstance(p,dict):continue
            t=start+(f-i)/(o-i)*n/60
            name=p.get('kind')
            pan=np.clip(p.get('x',0)/885.,-.46,.46)
            if e['kind']=='shot'and (name in desk.effects or name in extra):
                cue,gap,gain,speed=extra.get(name,desk.effects.get(name))
                if t<self.recent.get(cue,-100)+gap:continue
                self.recent[cue]=t
                if cue=='Gauss':
                    # Keep the pulse at the on-screen shot, give rapid repeat volleys room.
                    gain-=6.75
                    speed=.81+.065*(f%4)
                    if t>self.recent.get('arc-power',-1)+.67:
                        self.recent['arc-power']=t
                        desk.at('arc',t,-14.6,pan,1.37,span=.4)
                desk.at(cue,t,gain+1.5,pan,speed,span=.74,room=.21)
            elif e['kind']=='fall'and name=='VelvetResonatorNpc':
                desk.at('steel',t,-8.3,pan,1.37,room=.78)
            elif e['kind']=='hit'and name in ('BroodheartLashProj','PlasmaBoltProjectile','BoltProjectile') and t>self.recent.get('impact',-5)+.27:
                self.recent['impact']=t
                desk.at('Chitin',t,-16,.25,1.+.025*(f%5))
    def sounds(self):
        at,up=desk.at,desk.up
        cut=self.cut
        for c in cut.clips:
            t,d=c.start,c.dur
            if c.name=='arms':
                if t>=.6:up(t,'swing',-12,.88,sec=.5)
                at('slab',t+.037,-6.9,.06,1.16,span=1.68,room=.55)
                at('gear',t+.25,-14,-.34,1.31,span=.8)
                at('Cleave',t+.112,-11,-.31,1.12)
                for j in range(5):
                    at('steel',t+.31+j*.069,-14.-j,.46*(-1)**j,1.46-j*.15,span=.7,room=.26)
                at('bolt',t+.81,-10.2,.3,.78,room=.52)
                at('sparks',t+1.07,-14,-.27,1.07)
                at('arc',t+1.33,-13.5,.32,.86,span=.77)
                at('Saw',t+d-.78,-18,-.30,.75,span=.97)
                up(t+d,'swing',-13.8,1.06,.14,.52)
            elif c.name=='dynasty':
                up(t,'swing',-15,.81,.4,.41)
                at('Rift',t+.01,-14,.31,.91,span=d,room=.37)
                at('Lock',t+.36,-15,.21,.66)
                at('Gauss',t+.74,-12,-.28,.84)
                at('arc',t+1.175,-10,.21,1.13,room=.5)
                self.events('Siege',t,48,151,c.length)
            elif c.name=='legions':
                up(t,'step',-13,.87,sec=.69)
                at('gear',t+.14,-12.4,.35,1.09)
                for j in range(3):
                    at('step',t+.203+.187*j,-8.5+j*.5,[0.,-.32,.31][j],1.1-j*.114,room=.51,span=1.08)
                    at('Servo',t+.175+j*.185,-17+.3*j,.25*(-1)**j,1.05+.07*j)
                at('Honours',t+.767,-15.2,-.06,1.,span=1.86,tail=.4)
                at('swing',t+1.25,-13.2,-.21,1.25,room=.5)
                at('ratchet',t+1.73,-14.6,.37,.92)
                up(t+d,'slab',-15,1.14,sec=.49)
            elif c.name=='heart':
                at('earth',t+.02,-5.8,.1,.79,room=.46)
                at('flicker',t,-3,-.25,1.26,span=c.dur,tail=.44)
                pos=t
                for i,o,n in heart_parts(c):
                    self.events('Heart',pos,i,o,n)
                    if i<=100<o:
                        roar=pos+(100-i)/(o-i)*n/60
                        at('Chitin',roar-.29,-9,.24,.82)
                        at('beast',roar-.054,-8.2,.16,.79,span=1.65,room=.62)
                        at('Roar',roar,-13,.31,.84,room=.5)
                        at('weight',roar,-10.5,.02,1.07,span=1.43)
                    pos+=n/60
            elif c.name=='beasts':
                up(t,'fall',-12,.92,sec=.73)
                at('slab',t+.09,-6.5,.05,.85,span=2.31,room=.42)
                at('flock',t+.21,-7,-.37,1.08,span=2.2)
                at('beast',t+.46,-9.1,.20,.76,room=.67,span=1.52)
                at('Rift',t+.52,-17,-.07,.72)
                at('step',t+.77,-13,.1,1.21,room=.4)
                at('Chitin',t+1.,-15.5,.29,.82)
                at('swing',t+1.49,-13.8,-.16,1.24)
                at('Toll',t+2.09,-21,.23,1.21,room=.8)
                if cut.tag!='Encounters':up(t+d,'arc',-17,.91,sec=.46)
            elif c.name=='engine':
                up(t,'slab',-13,.98,sec=.6)
                at('gear',t+.1,-14,0,1.33)
                for j,x in enumerate([.16,.34,.54,.77]):
                    at('steel',t+x,-14.8+j*.85,(-1)**j*.21,1.33-j*.19,room=.64)
                    at('Servo',t+x-.05,-16.2,(-1)**j*.42,1.7-j*.18)
                for i,x in enumerate([.526,.742]):
                    at('step',t+x,-9.5,-.49+i*.98,.89,span=.96)
                at('weight',t+.778,-6.5,.0,.81,span=2.24,room=.5)
                at('Landing',t+.76,-12,.04,.95,room=.35)
                at('gun',t+1.15,-12,-.39,1.05,span=.87)
                at('gun',t+1.37,-10.8,.36,.93,span=1.04)
                at('Plane',t+.93,-17,.31,1.08,span=2.18,tail=.43)
                up(t+d,'fall',-13.5,.89,sec=.77)
            elif c.name=='grand':
                if cut.single:
                    if cut.tag=='Saga':
                        up(t,'crash',-15,1.5,sec=.54)
                        at('slab',t+.025,-6.4,.0,.84,room=.63,span=2.65)
                        at('bell',t+.16,-17,.0,.87,room=.72,span=4.05,tail=1.3)
                    continue
                if cut.tag!='Rally':
                    up(t,'crash',-14.2,1.5,sec=.64)
                    at('slab',t+.086,-5.3,.024,.8,room=.67,span=2.44)
                    at('bell',t+.278,-15.9,-.12,.84,room=.87,span=3.96,tail=1.3)
                    at('flicker',t+.42,1.3,.08,.98,span=3.9,tail=.87)
                    at('clock',t+3.26,3.8,.04,.78,room=.8)
                at('sparks',t+.52,-12.1,-.23,1.26,span=.89)
                at('swing',t+1.27,-17,.33,1.24,span=.82)
            elif c.name in blocks:
                pt=t
                for k,i,o,n,_ in blocks[c.name][1]:
                    self.events(k,pt,i,o,n);pt+=n/60
                if c.name=='mother':
                    at('earth',.044,-5.8,0,.89,room=.51)
                    at('Chitin',.13,-12,.27,1.12)
                    at('beast',.595,-8.3,.18,.82,span=1.62)
                    at('weight',.613,-8.4,.13,1.09,span=1.2,room=.28)
                    at('arc',1.63,-11.7,-.30,1.23)
                    at('Rush',3.35,-15.9,.14,.91)
                elif c.name=='chorus':
                    up(t,'swing',-11.5,1.18,sec=.48)
                    at('shatter',t+.09,-8.4,.15,1.26,span=2.65)
                    at('Toll',t+.24,-15,-.15,1.19,room=.55)
                    at('swing',t+1.73,-9,-.21,.72,room=.31)
                    at('Sonic',t+2.94,-12.1,.35,.91)
                    at('arc',t+3.76,-10,.3,.79,span=1.15)
                else:
                    up(t,'arc',-13,.72,sec=.62)
                    at('Rift',t+.015,-12,.18,1.09,room=.72)
                    at('steel',t+.055,-12.4,.01,1.09,room=.93)
                    at('Blink',t+1.57,-13.5,-.45,.87,room=.59)
                    at('arc',t+3.15,-10.4,.21,1.1,span=1.25)
                    at('slab',t+3.61,-10.3,.02,1.16,span=1.94)
                    at('shatter',t+4.34,-9.3,.23,1.52,span=1.16)
    def render(self):
        with chdir(ROLL):
            self.score()
            self.sounds()
        d=self.cut
        live=desk.filt(desk.fx,30)
        x=self.main+np.tanh(live*.97)
        x[:640]*=np.linspace(0,1,640)[:,None]
        x[-17160:]*=np.linspace(1,0,17160)[:,None]
        gain={'Rally':0,'Saga':0,'Encounters':-.57,'Walls':-1.03}[d.tag]
        y=desk.finish(x,gain)
        assert y.shape==(d.length*800,2)and np.isfinite(y).all()
        sf.write(d.audio,y,HZ,subtype='PCM_24')
        (WORK/(d.edit+'-effects.json')).write_text(json.dumps(sorted(desk.record),indent=1))
        print(d.tag,len(desk.record),'new sound events',flush=True)
if __name__=='__main__':
    for name in sys.argv[1:]:Dub(Cut(name)).render()

