"""Verified exports for the local film project."""
from cut import Cut
from source import *
import datetime, re
from fractions import Fraction
from hashlib import sha256
TITLES={'Encounters':'三位首领 · 实机演示','Walls':'全军图鉴','Rally':'正式预告','Saga':'六幕完整版'}
def metadata(c):
    return ['-metadata','title=泰拉沦陷 · '+TITLES[c.tag],'-metadata','artist=Linghe',
            '-metadata','comment=Terra Falls • tModLoader • Warhammer40kMod '+(LIB/'version.txt').read_text().splitlines()[0],
            '-movflags','+faststart']
def validate(c,p,rate):
    j=probe(p)
    st=j['streams']
    assert len(st)==2 and st[0]['codec_name']=='h264'and st[1]['codec_name']=='aac'
    v,a=st
    w,h=(1920,1080) if rate==60 else (1280,720)
    assert (v['width'],v['height'],v['pix_fmt'])==(w,h,'yuv420p')
    assert v['color_space']=='bt709'
    assert Fraction(v['avg_frame_rate'])==rate
    assert int(v['nb_frames'])==int(c.length*rate/60+.5),(v['nb_frames'],rate,c.length)
    assert a['channels']==2 and a['sample_rate']=='48000'
    assert abs(float(a['duration'])-c.duration)<.025
    assert abs(float(v['duration'])-float(a['duration']))<.03
    with p.open('rb')as f:data=f.read(1024*1024)
    assert b'moov'in data and b'mdat'in data and data.index(b'moov')<data.index(b'mdat')
    print(c.tag,'verified',p.stat().st_size/1e6,'MB',v['nb_frames'],'frames',a['duration'],'s',flush=True)
def hq(c):
    path=c.hq.with_suffix('.partial.mp4')
    ff('-i',c.neg,'-i',c.audio,'-map','0:v:0','-map','1:a:0','-c:v','copy','-c:a','aac','-b:a','256k',
       '-ar','48000',*metadata(c),path)
    validate(c,path,60)
    path.replace(c.hq)
def share(c):
    path=c.share.with_suffix('.partial.mp4')
    # Two-pass local copies. Scan boundaries contain more motion than the dwell on the sprite racks.
    base=['-i',c.hq,'-filter_threads','2','-vf','fps=30:round=near,scale=1280:720:flags=lanczos+accurate_rnd,format=yuv420p',
          '-c:v','libx264','-pix_fmt','yuv420p','-profile:v','high','-level','4.0','-threads','6','-preset','fast',
          '-colorspace','bt709','-color_trc','bt709','-color_primaries','bt709','-b:v','3800k'if c.duration<30 else '3170k',
          '-maxrate','6600k','-bufsize','11600k','-passlogfile',str(WORK/(c.edit+'-low')),'-g','60']
    ff(*base,'-pass','1','-an','-f','null','-')
    ff(*base,'-pass','2','-c:a','aac','-b:a','176k',*metadata(c),path)
    validate(c,path,30)
    path.replace(c.share)
if __name__=='__main__':
    for tag in sys.argv[1:]:
        if tag.startswith('-'):continue
        d=Cut(tag)
        if '--low' not in sys.argv:hq(d)
        if '--hq' not in sys.argv:share(d)

