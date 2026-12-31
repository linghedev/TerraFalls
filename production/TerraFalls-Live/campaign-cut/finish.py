"""Conform the picture and mix, make review copies and an offline preview."""
from pathlib import Path
import subprocess as sp,os,sys,json,time
root=Path(__file__).resolve().parent
os.chdir(root)
os.environ['PATH']=str((root/'../../../obj/lastplank/bin').resolve())+':'+os.environ['PATH']
def ff(*args):
    sp.run(['ffmpeg','-nostdin','-nostats','-xerror','-loglevel','error','-y',*args],check=True)
def check(path,w,fps,seconds=96):
    v,a=json.loads(sp.check_output(['ffprobe','-v','error','-of','json','-show_streams',path]))['streams'][:2]
    assert v['codec_name']=='h264' and v['width']==w and v['height']==w*9//16
    assert v['r_frame_rate']==f'{fps}/1' and v['nb_frames']==str(seconds*fps) and a['codec_name']=='aac' and a['channels']==2
    assert all(abs(float(s['duration'])-seconds)<.0001 and abs(float(s['start_time']))<.0001 for s in [v,a])
    print(path,w,fps,round(Path(path).stat().st_size/(1024*1024),2),'MiB',flush=True)
master='TerraFalls-Rally.mp4'
share='TerraFalls-Rally-Share.mp4'
common=['-colorspace','bt709','-color_primaries','bt709','-color_trc','bt709','-pix_fmt','yuv420p']
meta=['-metadata','title=泰拉沦陷 · 反击','-metadata','comment=Warhammer 40K - Terra Falls / tModLoader v2.0.0 mod / staged in-game capture','-movflags','+faststart']
def package():
    ff('-i','work/Master.mp4','-i','work/mix.wav','-map','0:v:0','-map','1:a:0','-c:v','copy','-c:a','aac','-b:a','256k',*meta,master)
    check(master,1920,60)
def reduce():
    base=['-threads','4','-i','work/Master.mp4','-i','work/mix.wav','-map','0:v','-vf','fps=30,scale=1280:720:flags=lanczos','-c:v','libx264','-preset','slow','-threads','6','-g','60','-b:v','3760k','-maxrate','8100k','-bufsize','12M','-passlogfile','work/share',*common]
    ff(*base,'-pass','1','-an','-f','null','/dev/null')
    ff(*base,'-pass','2','-map','1:a:0','-c:a','aac','-b:a','192k',*meta,'work/share.mp4')
    check('work/share.mp4',1280,30)
    assert Path('work/share.mp4').stat().st_size<50_000_000
    Path('work/share.mp4').replace(share)
def review(rate='1200k'):
    base=['-threads','4','-i','work/Master.mp4','-i','work/mix.wav','-map','0:v','-vf','fps=30,scale=768:432:flags=lanczos','-c:v','libx264',
          '-preset','medium','-threads','6','-g','60','-b:v',rate,'-maxrate','3100k','-bufsize','4800k',
          '-passlogfile','work/mobile',*common]
    ff(*base,'-pass','1','-an','-f','null','/dev/null')
    ff(*base,'-pass','2','-map','1:a:0','-c:a','aac','-b:a','144k',*meta,'Review.mp4')
    check('Review.mp4',768,30)
def poster():
    ff('-ss','8.96667','-i','work/Suit.mp4','-an','-vframes','1','-vf','scale=1024:576:flags=lanczos','-c:v','png','-update','1','cover.png')
if __name__=='__main__':
    todo=sys.argv[1:] or ['package','poster','reduce','review']
    for task in todo:
        print(task,flush=True)
        {'package':package,'poster':poster,'reduce':reduce,'review':review}[task]()

