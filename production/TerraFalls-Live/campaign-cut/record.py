"""Build a recording-only control mod in this shot folder, never in the release."""
from pathlib import Path
import sys,os,tempfile,shutil,secrets,json,subprocess,time
sys.path.insert(0,str(Path(__file__).resolve().parent.parent))
from build_local import Runtime,sha
cut=Path(__file__).resolve().parent
stage=cut.parents[2]/"obj"/"lastplank"
root=Path(os.environ.get("TERRAFALLS_ROOT",stage.parent.parent)).resolve()
home=(stage/'sim/steamapps/common/tModLoader').resolve()
assert home.is_relative_to(stage) and home.joinpath('tModLoader.dll').is_file()
os.environ['TML_DIR']=str(home)
job=Path(tempfile.mkdtemp(prefix="rehearsal-",dir=stage/"obj"))
mode=sys.argv[1] if len(sys.argv)>1 else "reel"
assert mode.replace("-","").isalnum()
print("Shot",job,mode,flush=True)
(cut/(mode+".path")).write_text(str(job))
save=job/'save'
rt=Runtime(job)
env={k:os.environ[k] for k in ('PATH','USER','LOGNAME','LANG') if k in os.environ}
env.update({'TML_DIR':str(home),'HOME':os.environ['HOME'],'TMPDIR':str(stage/'sim/tmp'),'SteamAppId':'1281930','DOTNET_ROOT':str(home/'dotnet'),'DOTNET_NOLOGO':'1'})
# Retina needs an offscreen back buffer when 1080p exceeds the window's usable height.
if sys.platform=='darwin':
    env['FNA_GRAPHICS_ENABLE_HIGHDPI']='1'
for key in ('VK_ICD_FILENAMES','DYLD_FALLBACK_LIBRARY_PATH'):
    if key in rt.env:env[key]=rt.env[key]
rt.env=env
mods=save/'Mods'
mods.mkdir(parents=True)
if 'REUSE' in os.environ:
    prev=Path((cut.parent/(os.environ['REUSE']+'.path')).read_text())
    prod=Path(shutil.copyfile(prev/'save/Mods/Warhammer40kMod.tmod',mods/'Warhammer40kMod.tmod'))
else:prod=rt.build(root/'Warhammer40kMod',save)
print('Preview build',sha(prod),flush=True)
(mods/'enabled.json').write_text('["Warhammer40kMod"]')
world=stage/'sim/fixture'
(save/'Worlds').mkdir()
for ext in ('.wld','.twld'):
    src=world/('Emberline'+ext)
    assert src.is_file() and not src.is_symlink()
    shutil.copy2(src,save/'Worlds')
rt.build(cut/'FieldTest',save)
if '--build' in sys.argv:sys.exit(0)
ticket=secrets.token_hex(20)
(job/'ticket').write_text(ticket)
(mods/'enabled.json').write_text('["Warhammer40kMod","FieldTest"]')
config={"DisplayWidth":1920,"DisplayHeight":1080,"Fullscreen":False,"WindowMaximized":False,
        "VolumeSound":0,"VolumeAmbient":0,"VolumeMusic":0,"MapEnabled":False,
        "AutoSave":False,"AutoPause":False,"ThrottleWhenInactive":False,"Language":"zh-Hans",
        "FrameSkipMode":0,"GraphicsQuality":2,"BackgroundEnabled":True,
        "LastLaunchedVersion":279,"LastLaunchedTModLoaderVersion":"2026.10.3.1"}
(save/'config.json').write_text(json.dumps(config,indent=2))
env|={"STRIDE":os.getenv("STRIDE","1"),"TERRA_TEST_DIR":str(job),"TERRA_TEST_KEY":ticket,"TERRA_TAKE":mode,"MOVIE_FIRST":sys.argv[2] if len(sys.argv)>2 else "65","MOVIE_LAST":sys.argv[3] if len(sys.argv)>3 else "1500"}
with (job/"client.log").open('w') as out:
    result=subprocess.run(rt.args(save,"-steamworkshopfolder",str(stage/'sim/steamapps/workshop'),"-disableugcplaytime"),cwd=rt.home,env=env,stdout=out,stderr=subprocess.STDOUT,timeout=490)
if result.returncode!=0 or not (job/'result.json').is_file():
    print((job/'client.log').read_text()[-850:])
    raise SystemExit(1)
report=json.loads((job/'result.json').read_text())
print(report)
assert report['passed']

