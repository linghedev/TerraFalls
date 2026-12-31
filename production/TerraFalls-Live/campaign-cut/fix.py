"""Conform the new combat takes to the original cues. No change to acts I, II, VI or soundtrack."""
from pathlib import Path
import subprocess as sp,os,json
root=Path(__file__).resolve().parent
os.chdir(root)
os.environ["PATH"]=str((root/"../../../obj/lastplank/bin").resolve())+":"+os.environ["PATH"]
def ff(*args):
    sp.run(['ffmpeg','-xerror','-v','error','-nostdin','-y',*args],check=True)
def check(path,n):
    js=json.loads(sp.check_output(['ffprobe','-v','error','-select_streams','v','-show_entries','stream=nb_frames,width,height,r_frame_rate','-of','json',path]))['streams'][0]
    assert js['width']==1920 and js['height']==1080 and js['r_frame_rate']=='60/1' and int(js['nb_frames'])==n,(path,js,n)
    print(path,js['nb_frames'],flush=True)
src=Path('../finale/TerraFalls.mp4')
out=Path('TerraFalls-Original-Fixed.mp4')
assert any('"coreHit":2123' in r for r in open('work/Siege.jsonl'))
# The new take contains 40 extra ticks of a charged aim. Keep the original Inbound (1964)
# and orbital impact (2083) frame numbers by a small speed change ahead of that cue.
ff('-i','work/Siege.mp4','-filter_complex',
  '[0:v]split=3[a][b][c];[a]trim=end_frame=1700,setpts=PTS-STARTPTS[ia];'
  '[b]trim=start_frame=1700:end_frame=2004,setpts=(PTS-STARTPTS)*264/304,fps=fps=60:round=near,trim=end_frame=264[ib];'
  '[c]trim=start_frame=2004:end_frame=2140,setpts=PTS-STARTPTS[ic];'
  '[ia][ib][ic]concat=n=3:v=1:a=0,setpts=N/(60*TB)[out]',
  '-map','[out]','-an','-r','60','-c:v','libx264','-crf','13','-preset','veryfast','-threads','6',
  '-g','30','-colorspace','bt709','-color_trc','bt709','-color_primaries','bt709','work/War35.mp4')
join=['ffconcat version 1.0']
for j,(p,n) in enumerate([('../takes/wrath3/TerraFalls-Acts1-2.mp4',43),('work/Brood.mp4',25),('work/Pantheon.mp4',50),('work/War35.mp4',35),('../finale/TerraFalls-Act6.mp4',20)]):
    check(p,n*60)
    # Keep the demuxer's stream layout identical for every segment.
    if j in (0,4):
        name='work/book%d.mp4'%j
        ff('-i',p,'-map','0:v','-c:v','copy','-an',name)
        p=name
    join+=["file '"+Path(p).name+"'","duration "+str(n)]
Path('work/fixed.ffconcat').write_text('\n'.join(join)+'\n')
ff('-f','concat','-safe','0','-i','work/fixed.ffconcat','-i',src,'-map','0:v:0','-map','1:a:0','-c','copy','-movflags','+faststart','-metadata','title=泰拉沦陷 · 六幕实机修正版',out)
check(out,10380)
