#!/usr/bin/env python3
"""Conform the two intros and stream-copy the rest of the picture plus all original audio."""
from pathlib import Path
import sys, json, subprocess as sp, os
D=Path(__file__).resolve().parent
C=D.parent
W=D/'checks'
L=C.parent/'TerraFalls-Live'
F=C.parents[1]/'obj/lastplank/bin'
media={'Rally-Share':L/'campaign-cut/TerraFalls-Rally-Share.mp4',
       'Original-Share':L/'finale/TerraFalls-Share.mp4',
       'Rally':L/'campaign-cut/TerraFalls-Rally.mp4',
       'Original':L/'finale/TerraFalls.mp4',
       'Original-Fixed':L/'campaign-cut/TerraFalls-Original-Fixed.mp4'}
def run(*args):
    sp.run([F/'ffmpeg','-y','-nostdin','-v','error','-xerror',*args],check=True)
def probe(path):
    return json.loads(sp.check_output([F/'ffprobe','-v','error','-show_streams','-show_data_hash','sha256','-of','json',path]))['streams']
def head(key):
    src=media[key]
    r=key.startswith('Rally')
    s=key.endswith('Share')
    art=C/('TerraFalls-'+key.split('-')[0]+'-Cover.png')
    v,a=probe(src)
    fps=int(v['r_frame_rate'].split('/')[0])
    w,h=v['width'],v['height']
    N=(60 if s else 119) if r else 250
    pre=W/(key+'-encoding.mp4')
    # Stop before the second IDR frame. Fade directly into the live shot, never via black.
    if r:
        alpha="clip((T-0.60)/0.30,0,1)"
        lo,hi=.60,.90
    else:
        # The source already has a centered title. Reveal the passing ships on the
        # sides before exposing the center where the old title fades at 2.78s.
        alpha="clip((T-2.61+0.88*clip((abs(X/W-0.5)-0.195)/0.30,0,1)+0.16*clip((0.22-Y/H)/0.22,0,1))/0.38,0,1)"
        lo,hi=1.55,2.99
    mix=f"if(lte(T,{lo}),B,st(0,{alpha});B+(A-B)*ld(0)*ld(0)*(3-2*ld(0)))"
    graph=(f'[0:v]trim=end_frame={N},setpts=PTS-STARTPTS[shot];'
           f'[1:v]scale={w}:{h}:flags=lanczos:out_color_matrix=bt709:out_range=tv,setsar=1,format=yuv420p[card];'
           f"[shot][card]blend=all_expr='{mix}':enable='lt(t,{hi})':shortest=1[out]")
    prof='slow' if r and s else 'fast' if r else 'veryfast'
    run('-i',src,'-framerate',str(fps),'-loop','1','-i',art,'-filter_complex_threads','6','-filter_complex',graph,
        '-map','[out]','-frames:v',str(N),'-r',str(fps),'-an','-c:v','libx264','-preset',prof,'-threads','7',
        *(['-crf','30','-x264-params','zones=0,59,b=5.00'] if s and r else
          ['-crf','23','-x264-params','zones=0,249,b=2.05'] if s else
          ['-crf','15' if r else '16','-x264-params','zones=0,249,b=1.55']),'-g',str(2*fps if r else 250),'-pix_fmt','yuv420p','-colorspace','bt709',
        '-color_trc','bt709','-color_primaries','bt709','-video_track_timescale','15360',pre)
    hv=probe(pre)[0]
    assert int(hv['nb_frames'])==N
    assert hv['extradata_hash']==v['extradata_hash'],(key,"mismatched H.264 headers")
    print(key,'intro',N,'frames; H.264 parameters match source',flush=True)
    ready=W/(key+'-head.mp4')
    pre.replace(ready)
    return ready,N,fps
def show(key,pre):
    t='0,0.5,0.6,0.68,0.75,0.82,0.9,1.25' if key.startswith('Rally') else '0,0.5,1.5,1.77,1.90,2.1,2.25,2.45,2.55,2.6,2.67,2.72,2.76,2.82,2.9,3.1'
    fps=int(probe(pre)[0]['r_frame_rate'].split('/')[0])
    ticks=[round(float(x)*fps) for x in t.split(',')]
    sel='+'.join('eq(n,%d)'%x for x in ticks)
    run('-i',pre,'-vf',f"select='{sel}',scale=288:162:flags=lanczos,tile=4x{len(ticks)//4}",'-frames:v','1','-update','1',W/(key+'-test.png'))
if __name__=='__main__':
    for key in sys.argv[1:]:
        pre,n,fps=head(key)
        show(key,pre)

