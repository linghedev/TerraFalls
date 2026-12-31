"""Get a transparent render of every in-game weapon, armour set, and hostile from the shipped tmod."""
from pathlib import Path
import sys,os,tempfile,shutil,secrets,json,subprocess
from collections import Counter
base=Path(__file__).resolve().parent
root=base.parents[1]
sys.path.insert(0,str(root/'tools'))
from build_local import Runtime,sha
stage=root/'obj/lastplank'
home=(stage/'sim/steamapps/common/tModLoader').resolve()
assert home.is_relative_to(stage) and home.joinpath('tModLoader.dll').is_file()
os.environ['TML_DIR']=str(home)
job=Path(tempfile.mkdtemp(prefix="rehearsal-armada-",dir=stage/"obj"))
print("Studio:",job,flush=True)
(base/'work').mkdir(exist_ok=True)
(base/'art').mkdir(exist_ok=True)
save=job/'save'
rt=Runtime(job)
env={k:os.environ[k] for k in ('PATH','USER','LOGNAME','LANG') if k in os.environ}
env.update({'TML_DIR':str(home),'HOME':os.environ['HOME'],'TMPDIR':str(stage/'sim/tmp'),'SteamAppId':'1281930','DOTNET_ROOT':str(home/'dotnet'),'DOTNET_NOLOGO':'1'})
for key in ('VK_ICD_FILENAMES','DYLD_FALLBACK_LIBRARY_PATH'):
    if key in rt.env:env[key]=rt.env[key]
rt.env=env
mods=save/'Mods'
mods.mkdir(parents=True)
src=root/'Warhammer40kMod'
version=next(l.split('=')[-1].strip()for l in (src/'build.txt').read_text().splitlines()if l.startswith("version"))
if '--source' in sys.argv or '--basecheck' in sys.argv:
    prod=rt.build(src,save,portable=True)
    if "--basecheck" in sys.argv:
        (base/'work/basecheck.path').write_text(str(job))
        print("base compiles",version,prod,sha(prod),flush=True)
        sys.exit(0)
else:
    dist=root/'dist'/('v'+version)
    prod=Path(shutil.copyfile(dist/'Warhammer40kMod.tmod',mods/'Warhammer40kMod.tmod'))
    assert (sha(prod)+'  '+prod.name) in (dist/'SHA256SUMS').read_text().splitlines()
(mods/'enabled.json').write_text('["Warhammer40kMod"]')
world=stage/'sim/fixture'
(save/'Worlds').mkdir()
for ext in ('.wld','.twld'):
    src=world/('Emberline'+ext)
    assert src.is_file() and not src.is_symlink()
    shutil.copy2(src,save/'Worlds')
rt.build(base/'ArmadaPrint',save)
if '--build' in sys.argv:sys.exit(0)
ticket=secrets.token_hex(20)
(job/'ticket').write_text(ticket)
(mods/'enabled.json').write_text('["Warhammer40kMod","ArmadaPrint"]')
config={"DisplayWidth":960,"DisplayHeight":540,"Fullscreen":False,"WindowMaximized":False,
        "VolumeSound":0,"VolumeAmbient":0,"VolumeMusic":0,"MapEnabled":False,
        "AutoSave":False,"AutoPause":False,"ThrottleWhenInactive":False,"Language":"zh-Hans",
        "FrameSkipMode":0,"GraphicsQuality":1,"BackgroundEnabled":True,
        "LastLaunchedVersion":279,"LastLaunchedTModLoaderVersion":"2026.10.3.1"}
(save/'config.json').write_text(json.dumps(config,indent=2))
env|={"ARMADA_STUDIO":str(job),"ARMADA_KEY":ticket}
env["ARMADA_PROOF"]="1"
with (job/"client.log").open('w') as out:
    result=subprocess.run(rt.args(save,"-steamworkshopfolder",str(stage/'sim/steamapps/workshop'),"-disableugcplaytime"),cwd=rt.home,env=env,stdout=out,stderr=subprocess.STDOUT,timeout=220)
if result.returncode!=0 or not (job/'result.json').is_file():
    print((job/'client.log').read_text()[-1100:])
    raise SystemExit(1)
report=json.loads((job/'result.json').read_text())
print(report)
assert report['passed']
assert not (job/'unseen.log').exists()
groups=Counter(json.loads(x)['group'] for x in (job/'atlas.jsonl').read_text().splitlines())
for key,count in {'arm':110,'suit':34,'part':102,'drop':212,'hold':194,'pose':80,'render':54}.items():
    assert groups[key]==count,(key,groups[key],count)
for n in ('atlas.jsonl','frames.rgba'):
    tmp=base/'art'/(n+'.tmp')
    shutil.copyfile(job/n,tmp)
    tmp.replace(base/'art'/n)
(base/'art/version.txt').write_text(f'Terra Falls v{version}\n'+sha(prod)+'\n')
(base/'work/capture.path').write_text(str(job))

