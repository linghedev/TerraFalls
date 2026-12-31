#!/usr/bin/env python3
from conform import *
def packets(path,stream,until=None):
    args=[F/'ffprobe','-v','error','-select_streams',stream,'-show_packets','-show_data_hash','sha256',
          '-show_entries','packet=pts,dts,duration,flags,data_hash','-of','json']
    if until: args+=['-read_intervals','%+'+str(until)]
    docs=json.loads(sp.check_output(args+[path]))['packets']
    return [(int(p['pts']), int(p['dts']), int(p['duration']), p['flags'], p['data_hash']) for p in docs]
def mux(key):
    src=media[key]
    basis='Original' if key=='Original-Fixed' else key
    intro=W/(basis+'-head.mp4')
    play=W/(key+'.ffconcat')
    tail=W/(key+'-tail.mp4')
    v,a=probe(src)
    h=probe(intro)[0]
    assert h['extradata_hash']==v['extradata_hash'],key
    fps=int(v['r_frame_rate'].split('/')[0])
    N=int(h['nb_frames'])
    ext=v['height']
    final=D/('TerraFalls-'+key.replace('-Share','')+f'-{ext}p-Cover.mp4')
    review=W/(key+'-pending.mp4')
    incoming=packets(src,'v:0',10)
    assert incoming[N][0]==15360*N//fps and incoming[N][3][0]=='K',incoming[N]
    run('-ss',f'{N/fps:.9f}','-i',src,'-map','0:v:0','-an','-c:v','copy',tail)
    assert int(probe(tail)[0]['nb_frames'])==int(v['nb_frames'])-N,key
    play.write_text("ffconcat version 1.0\nfile '"+intro.name+"'\nduration %.9f\nfile '"%(N/fps)+tail.name+"'\n")
    run('-f','concat','-safe','0','-auto_convert','0','-i',play,'-i',src,
        '-map','0:v:0','-map','1:a:0','-map_metadata','1','-c','copy','-movflags','+faststart',review)
    out=probe(review)
    assert len(out)==2
    for orig,fin in zip([v,a],out):
        for field in ('codec_name','width','height','sample_rate','channels','nb_frames','time_base','duration','r_frame_rate','start_time','extradata_hash'):
            assert orig.get(field)==fin.get(field),(field,orig.get(field),fin.get(field))
    assert packets(review,'a:0')==packets(src,'a:0'),'Audio mismatch'
    outgoing=packets(review,'v:0')
    assert outgoing[N:]==packets(src,'v:0')[N:],'Video mismatch at or after splice'
    assert sorted(x[0] for x in outgoing)==list(range(0,len(outgoing)*(15360//fps),15360//fps)),key
    assert outgoing[0][3][0]=='K' and outgoing[0][0]==0
    with review.open('rb') as f:
        data=f.read(2**20)
        assert 0<data.find(b'moov')<data.find(b'mdat')
    if key=='Rally-Share': assert review.stat().st_size<50_000_000
    review.replace(final)
    print(final.name,final.stat().st_size,'bytes',v['duration'],'s',v['nb_frames'],'frames; original audio, PTS, IDR and all',len(outgoing)-N,'following frames verified',flush=True)
    tail.unlink()
    play.unlink()
if __name__=='__main__':
    for k in sys.argv[1:]:
        mux(k)

