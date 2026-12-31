"""Re-open the exported films, decode both tracks, verify proof sources and run full subtitle checks."""
from source import *
from frames import SHORT,LONG,still
from deliver import validate
from cut import Cut
from hashlib import sha256
import re
def digest(p):
    h=sha256()
    with p.open('rb')as f:
        for b in iter(lambda:f.read(1024*1024),b''):h.update(b)
    return h.hexdigest()

def subtitles(c):
    path=OUT/(c.prefix+'-zh-Hans.srt')
    s=path.read_text(encoding='utf-8')
    def time(code):
        x=re.fullmatch(r'([0-9]{2}):([0-5][0-9]):([0-5][0-9]),([0-9]{3})',code)
        assert x,code
        h,m,t,ms=map(int,x.groups())
        return 3600*h+60*m+t+ms*.001
    prev=0;shortest=999
    for n,line in enumerate(s.strip().split('\n\n'),1):
        no,interval,body=line.split('\n',2)
        t0,t1=map(time,interval.split(' --> '))
        assert no==str(n) and prev<=t0<t1<=c.duration+.001 and body.strip() and 'Mods.' not in body,(no,body)
        prev=t1;shortest=min(shortest,t1-t0)
    if c.tag!='Walls':
        for title in ['丝绒无面咏者','巢心母体','折光终相']:assert title in s,title
    if c.single:
        assert c.tag in ('Rally','Saga') and '泰拉沦陷' in s and '巨像泰坦'in s
        assert all(label not in s for label in ('110 件武器','34 套战甲','11 位首领'))
        assert not set(c.cues).intersection(('arms','legions','beasts','engine'))
    elif c.tag!='Encounters':
        for title in ['110 件武器','34 套战甲','11 位首领','巨像泰坦','泰拉沦陷']:assert title in s,title
    if c.tag in ['Rally','Saga']:
        for title in ['太空死灵霸主','泰伦虫巢舰队','虫巢暴君','黄铜熔炉化身','枯园花骸','紫庭终曲','折光星盘']:
            assert title in s,title
    return dict(count=n,shortest=round(shortest,3),digest=digest(path))

def check_endcard(c,path,rate):
    from crest import poster
    end=c.clips[-1]
    assert end.name=='grand' and end.length==272 and c.clips[-2].name=='live'
    # Enter on a whole second of gameplay, then compare every remaining frame.
    # Keep the timestamps in display order without duplicating leading frames.
    total=int(c.length*rate/60+.5)
    count=round(end.dur*rate)
    start=math.floor(end.start)-1
    raw=sp.check_output([FF,'-v','error','-xerror','-threads','4','-ss',str(start),'-i',path,
             '-an','-filter_threads','2','-vf','scale=480:270:in_color_matrix=bt709:flags=area,format=bgr24',
             '-fps_mode','passthrough',
             '-f','rawvideo','-'])
    film=np.frombuffer(raw,dtype='uint8').reshape(total-start*rate,270,480,3)
    art=poster()
    assert np.array_equal(art,cv2.imread(str(OUT/'TerraFalls-Logo-1080p.png')))
    ref=cv2.resize(art,(480,270),interpolation=cv2.INTER_AREA)
    diffs=[float(cv2.absdiff(p,ref).mean())for p in film]
    first=next(i for i,e in enumerate(diffs) if e<9)
    assert first>0 and diffs[first-1]>12 and max(diffs[first:])<9
    actual=len(film)-first
    assert abs(actual-count)<=(end.at*rate%60!=0),(actual,count)
    assert max(float(cv2.absdiff(p,film[-1]).mean())for p in film[first:])<3
    return dict(start_seconds=round(start+first/rate,5),frames=actual,max_mean_error=round(max(diffs[first:]),3))
def check_tracks(c,rate):
    path=c.hq if rate==60 else c.share
    validate(c,path,rate)
    # Linear decode of every frame. Do not rely on the container index alone.
    proc=sp.run([FF,'-v','info','-hide_banner','-nostdin','-nostats','-xerror','-threads','4','-i',path,
                 '-filter_threads','2','-map','0:v:0','-map','0:a:0','-af','ebur128=peak=true:framelog=verbose',
                 '-vf','blackdetect=d=0.23:pix_th=0.08:pic_th=0.99','-f','null','-'],
                 stderr=sp.PIPE,text=True,check=True)
    report=proc.stderr.rsplit('Summary:',1)[-1]
    loudness=float(re.search(r'I:\s+(-?\d+\.\d+) LUFS',report)[1])
    peak=float(re.search(r'Peak:\s+(-?\d+\.\d+) dBFS',report)[1])
    n=int(re.findall(r'frame=\s*(\d+)',proc.stderr)[-1])
    assert n==int(c.length*rate/60+.5)
    assert -16<=loudness<=-12 and peak<0,(loudness,peak)
    dark=re.findall(r'black_start:([.0-9]+) black_end:([.0-9]+)',proc.stderr)
    a=still(path,0,w=256)
    lit=np.max(a,axis=2)>75
    assert a.mean()>25 and lit.mean()>.07,(path,a.mean(),lit.mean())
    if c.tag in ('Rally','Saga'):
        match=still(SHORT if c.tag=='Rally' else LONG,0,w=256)
        err=cv2.absdiff(match,a).mean()
        assert err<5,(path,err)
    result=dict(sha256=digest(path),bytes=path.stat().st_size,frames=n,fps=rate,integrated_LUFS=loudness,
                true_peak_dBTP=peak,light_fraction=round(lit.mean(),4),black_intervals=dark)
    if c.single:
        assert not dark,dark
        result['end_card']=check_endcard(c,path,rate)
    print(c.tag,rate,loudness,peak,'black',dark,flush=True)
    return result
def verify(tag):
    c=Cut(tag)
    doc=dict(name=tag,game_sha256=(LIB/'version.txt').read_text().splitlines()[1],duration=round(c.duration,6),
             subtitles=subtitles(c),master=check_tracks(c,60),share=check_tracks(c,30))
    (CHECK/(tag+'-verified.json')).write_text(json.dumps(doc,indent=2)+'\n')
if __name__=='__main__':
    for tag in sys.argv[1:]:verify(tag)
