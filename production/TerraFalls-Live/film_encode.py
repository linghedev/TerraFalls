from pathlib import Path
import os,sys,subprocess,json,shutil
base=Path(__file__).resolve().parent
os.chdir(base)
os.environ["PATH"]=str((base/"../../obj/lastplank/bin").resolve())+":"+os.environ["PATH"]
def ff(*args):
    subprocess.run(['ffmpeg','-y','-nostdin','-v','error','-xerror',*args],check=True)
def job(name):
    return Path(Path(name+'.path').read_text().strip())
def log(name):
    return list(map(json.loads,(job(name)/'events.jsonl').read_text().splitlines()))
def encode(name,secs):
    d=job(name)
    assert json.loads((d/'result.json').read_text())['passed']
    stamps=(d/'frames.txt').read_text().splitlines()
    assert stamps[0]=='1920 1080'
    ids=list(map(int,stamps[1:]))
    assert ids==list(range(150,150+secs*60)),(name,len(ids),log(name)[-1])
    assert (d/'shot.rgba').stat().st_size==len(ids)*8294400
    out=base/'takes'/name
    out.mkdir(exist_ok=True)
    shutil.copy(d/'events.jsonl',out)
    shutil.copytree(d/'snapshot' if (d/'snapshot').exists() else 'FieldTest',out/'source',dirs_exist_ok=True)
    src=['-f','rawvideo','-pixel_format','rgba','-video_size','1920x1080','-framerate','60','-i',str(d/'shot.rgba')]
    scale='scale=out_color_matrix=bt709,format=yuv420p'
    graph=['-vf',scale]
    if name.startswith('ashes'):
        # Match the approved title, hard cut from a two-frame flash to black.
        src+=['-loop','1','-framerate','60','-t','2','-i','takes/iron/type.png']
        graph=['-filter_complex',f'[1:v]format=rgba,fade=in:st=0.08:d=0.25:alpha=1,fade=out:st=1.78:d=0.22:alpha=1[logo];color=c=black:s=1920x1080:r=60:d=2,format=rgba[k];[k][logo]overlay=0:0:shortest=1:format=rgb[card];[0:v][card]concat=n=2:v=1:a=0,{scale}[v]','-map','[v]','-r','60']
    ff(*src,*graph,'-colorspace','bt709','-color_trc','bt709','-color_primaries','bt709','-c:v','libx264','-threads','6','-preset','veryfast','-crf','16','-movflags','+faststart',str(d/'silent.mp4'))
    print(name,'encoded',flush=True)
if __name__=='__main__':
    for name in sys.argv[1:]:
        encode(name,50 if name.startswith('gods') else 35 if name.startswith('siege') else 18)
