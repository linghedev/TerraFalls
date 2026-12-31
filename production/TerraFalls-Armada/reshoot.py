"""Capture the tested release in a disposable world. Only verified take files are replaced."""
from source import *
from pathlib import Path
import tempfile,secrets
sys.path.insert(0,str(LIVE))
from build_local import Runtime,sha
stage=ROOT/'obj/lastplank'
reels=WORK/'shoot'
reels.mkdir(exist_ok=True)
takes={'Foundry':('iron',1260),'Heart':('swarmFloorHeart',480),'Armory':('wrath3',1500),'Pantheon':('godsFloor2',3000),'Siege':('siegeFloor1',2300),
       'Brood':('swarmFloor1',1500),'Suit':('seal3',727),'Ashes':('ashes3',1080),
       'Home':('homecoming1',655),'Gate':('refuge1',788),'Passage':('passage1',170)}
class InterruptedShot(Exception):pass
def setup(name,prod):
    mode,n=takes[name]
    job=Path(tempfile.mkdtemp(prefix='rehearsal-rearm-',dir=stage/'obj'))
    print('Local fixture',job,name,n,flush=True)
    home=(stage/'sim/steamapps/common/tModLoader').resolve()
    assert home.is_relative_to(stage) and home.joinpath('tModLoader.dll').is_file()
    os.environ['TML_DIR']=str(home)
    (reels/(name+'.path')).write_text(str(job))
    save=job/'save'
    rt=Runtime(job)
    env={k:os.environ[k] for k in ('PATH','USER','LOGNAME','LANG') if k in os.environ}
    env.update({'TML_DIR':str(home),'HOME':os.environ['HOME'],'TMPDIR':str(stage/'sim/tmp'),'SteamAppId':'1281930',
                'DOTNET_ROOT':str(home/'dotnet'),'DOTNET_NOLOGO':'1','FNA_GRAPHICS_ENABLE_HIGHDPI':'1'})
    for key in ('VK_ICD_FILENAMES','DYLD_FALLBACK_LIBRARY_PATH'):
        if key in rt.env:env[key]=rt.env[key]
    rt.env=env
    mods=save/'Mods'
    mods.mkdir(parents=True)
    shutil.copyfile(prod,mods/'Warhammer40kMod.tmod')
    (mods/'enabled.json').write_text('["Warhammer40kMod"]')
    world=stage/'sim/fixture'
    (save/'Worlds').mkdir()
    for ext in ('.wld','.twld'):
        p=world/('Emberline'+ext)
        assert p.is_file() and not p.is_symlink()
        shutil.copy2(p,save/'Worlds')
    # Preserve the rehearsed encounter choreography. Use the new social armor itself in
    # the four Legion cuts in place of the early proxy that dyed a shared armor sprite.
    src=job/'FieldTest'
    shutil.copytree(ROLL/'FieldTest',src,ignore=shutil.ignore_patterns('obj','bin'))
    # A macOS display-mode switch can interrupt delivery of a draw callback. Reject
    # this run right away instead of silently stretching or duplicating its frames.
    p=src/'FieldTest.cs'
    z=p.read_text()
    text='        if(output==null)\n'
    assert z.count(text)==1
    p.write_text(z.replace(text,'''        if(w!=1920 || h!=1080 || (previous>=0 && ticks!=previous+1)) {
            Finish(false, $"Capture changed at {ticks}, previous {previous}, buffer {w} x {h}");
            return;
        }
'''+text))
    p=src/'Armaments.cs'
    s=p.read_text()
    a=s.index('            int dye=c switch')
    b=s.index('            var id=arts[c-4];',a)
    s=s[:a]+'''            Armor(a,c is 5 or 7?"Terminator":"Astartes");
            int suit=c switch {4=>1,5=>7,6=>4,_=>6};
            for(int slot=0;slot<3;slot++){
                a.dye[slot]=new Item();
                string part=slot switch{0=>"Helm",1=>"Body",_=>"Legs"};
                a.armor[slot+10]=Thing($"Seal{part}{suit:00}");
            }
'''+s[b:]
    p.write_text(s)
    if name=='Heart':
        shutil.copyfile(BASE/'HeartTake.cs',src/'HeartTake.cs')
        for f,a,b in [('FieldTest','else if(Swarm) Invade();','else if(Swarm) MatriarchTake();'),
                      ('FieldTest','else if(Swarm) Repel(player);','else if(Swarm) MatriarchInput(player);'),
                      ('Swarm','if(Swarm&&f>=0&&f<544)Hail(b);',''),
                      ('Deck','"HiveTyrant" => 132,','"BroodheartMatriarch" => 86, "HiveTyrant" => 132,')]:
            file=src/(f+'.cs'); z=file.read_text();assert a in z;file.write_text(z.replace(a,b))
    rt.build(src,save)
    ticket=secrets.token_hex(20)
    (job/'ticket').write_text(ticket)
    (mods/'enabled.json').write_text('["Warhammer40kMod","FieldTest"]')
    cfg={"DisplayWidth":1920,"DisplayHeight":1080,"Fullscreen":False,"WindowMaximized":False,
         "VolumeSound":0,"VolumeAmbient":0,"VolumeMusic":0,"MapEnabled":False,
         "AutoSave":False,"AutoPause":False,"ThrottleWhenInactive":False,"Language":"zh-Hans",
         "FrameSkipMode":0,"GraphicsQuality":2,"BackgroundEnabled":True,
         "LastLaunchedVersion":279,"LastLaunchedTModLoaderVersion":"2026.10.3.1"}
    (save/'config.json').write_text(json.dumps(cfg,indent=2))
    env.update({'STRIDE':'1','TERRA_TEST_DIR':str(job),'TERRA_TEST_KEY':ticket,'TERRA_TAKE':mode,
                'MOVIE_FIRST':'150','MOVIE_LAST':str(149+n)})
    with (job/'client.log').open('w')as log:
        r=sp.run(rt.args(save,'-steamworkshopfolder',str(stage/'sim/steamapps/workshop'),'-disableugcplaytime'),
                cwd=rt.home,env=env,stdout=log,stderr=sp.STDOUT,timeout=620)
    if r.returncode or not (job/'result.json').is_file():
        print((job/'client.log').read_text()[-1360:])
        raise RuntimeError('client did not report a take')
    return job
def encode(name,job):
    mode,n=takes[name]
    assert job.parent==stage/'obj' and job.name.startswith('rehearsal-rearm-')
    stat=json.loads((job/'result.json').read_text())
    print(name,stat,flush=True)
    if not stat['passed'] and stat['reason'].startswith('Capture changed at '):
        partial=job/'shot.rgba'
        if partial.is_file() and not partial.is_symlink():partial.unlink()
        raise InterruptedShot(stat['reason'])
    assert stat['passed']
    seq=(job/'frames.txt').read_text().splitlines()
    assert seq[0]=='1920 1080',seq[:3]
    stamps=list(map(int,seq[1:]))
    assert stamps==list(range(150,150+n)),(n,len(stamps))
    raster=job/'shot.rgba'
    assert raster.stat().st_size==n*1920*1080*4 and not raster.is_symlink()
    out=reels/(name+'.mp4'); tmp=job/(name+'.mp4')
    ff('-f','rawvideo','-pixel_format','rgba','-video_size','1920x1080','-framerate','60','-i',raster,
       '-an','-filter_threads','3','-vf','scale=out_color_matrix=bt709,format=yuv420p','-r','60',
       '-colorspace','bt709','-color_primaries','bt709','-color_trc','bt709','-g','30',
       '-c:v','libx264','-threads','6','-preset','veryfast','-crf','12','-movflags','+faststart',tmp)
    v=probe(tmp)['streams'][0]
    assert (v['width'],v['height'],v['r_frame_rate'],int(v['nb_frames']))==(1920,1080,'60/1',n)
    rows=[json.loads(line) for line in (job/'events.jsonl').read_text().splitlines()]
    clean=[e['payload']for e in rows if e['kind']=='clearance']
    events=sorted(set(q['boss'] for q in clean))
    if mode in ('godsFloor2','siegeFloor1','swarmFloor1','swarmFloorHeart'):
        assert clean and not any(e['embedded'] or e['margin']<-.02 for e in clean)
    report={'mode':mode,'tmod_sha256':sha(job/'save/Mods/Warhammer40kMod.tmod'),'frames':n,
            'clearance_ticks':len(clean),'bosses':events,'touching_stage':sum(e['embedded'] for e in clean)}
    (reels/(name+'.json')).write_text(json.dumps(report,indent=2)+'\n')
    shutil.copy2(job/'events.jsonl',reels/(name+'.jsonl'))
    tmp.replace(out)
    raster.unlink() # only our own verified transient 8–25 GB backbuffer
    print(report,flush=True)
if __name__=='__main__':
    pkg=Path((WORK/'capture.path').read_text())/'save/Mods/Warhammer40kMod.tmod'
    for k in sys.argv[1:]:
        if k=='--encode':continue
        assert k in takes
        for attempt in range(3):
            if '--encode' in sys.argv:job=Path((reels/(k+'.path')).read_text())
            else:job=setup(k,pkg)
            try:
                encode(k,job)
                break
            except InterruptedShot:
                if attempt==2 or '--encode' in sys.argv:raise
