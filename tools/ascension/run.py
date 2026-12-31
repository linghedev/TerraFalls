"""Exercise a given Terra Falls build using private save copies and a test-only companion."""
import argparse,os,secrets,subprocess,json,hashlib,shutil,sys
from pathlib import Path
from world import ROOT,Runtime,workspace,safe_stop_child,audit_log,MOD
# Load the legacy test utilities under a separate name to avoid confusing both run.py files.
import importlib.util
spec=importlib.util.spec_from_file_location("frontutil",ROOT/"tools/frontcheck/run.py")
frontutil=importlib.util.module_from_spec(spec)
spec.loader.exec_module(frontutil)
PROBE='AtlasCheck'

def copyset(src,dst,name,types):
    for suffix in types:
        source=src/(name+'.'+suffix)
        if source.is_symlink() or not source.is_file():raise SystemExit('Invalid fixture '+str(source))
        shutil.copyfile(source,dst/source.name)

def isolated(folder):
    resolved=Path(folder).resolve()
    rel=resolved.relative_to(ROOT/'obj')
    if not rel.parts[0].startswith(('atlasfield-','wrathcheck-','frontcheck-','atlascheck-')):
        raise SystemExit('Refuse to read personal saves')
    return resolved

def test(opts):
    job=workspace('atlascheck')
    print(job,flush=True)
    runtime=Runtime(job)
    save=job/'save'
    for folder in ['Worlds','Players','Mods','ModConfigs']:(save/folder).mkdir(parents=True)
    target=save/'Mods'/(MOD+'.tmod')
    shutil.copy2(opts.mod,target)
    if opts.probe:
        src=isolated(Path(opts.probe).parent)/'AtlasCheck.tmod'
        if src.resolve()!=Path(opts.probe).resolve():raise SystemExit('Unexpected probe file')
        probe=save/'Mods'/(PROBE+'.tmod')
        shutil.copy2(src,probe)
    else:
        probe=runtime.build(ROOT/'tools/ascension'/PROBE,save)
    print(probe,flush=True)
    if opts.mode=='Build':return
    fixture=isolated(opts.source) if opts.source else frontutil.discover_existing_fixture()
    if not fixture:raise SystemExit('Run the isolated frontcheck fixture creator first.')
    field=isolated(opts.field) if opts.field else fixture
    copyset(fixture/'Players',save/'Players','Vanguard',('plr','tplr'))
    copyset(field/'Worlds',save/'Worlds','WrathField',('wld','twld'))
    ticket=secrets.token_hex(20)
    (job/'ticket').write_text(ticket)
    (save/'Mods'/'enabled.json').write_text(json.dumps([MOD,PROBE]))
    (save/'config.json').write_text(json.dumps(frontutil.make_config(opts.lang)|{
        "MapEnabled":opts.mode == "UI",
        "DisplayWidth":opts.width,"DisplayHeight":opts.height,"UIScale":opts.scale},indent=2))
    if opts.reduced:
        (save/'ModConfigs'/f'{MOD}_BattleOptions.json').write_text(json.dumps({
            'ShowBattleSky':False,'ReduceFlashes':True,'CameraImpulse':0}))
    params={key:str(value) for key,value in vars(opts).items()}
    for f in (target,probe):params[f.name]=hashlib.sha256(f.read_bytes()).hexdigest()
    (job/'parameters.json').write_text(json.dumps(params,indent=2))
    env=runtime.env|{"SteamAppId":"1281930","ASCENSION_JOB":str(job),"ASCENSION_TOKEN":ticket,
        "ASCENSION_MODE":opts.mode,"ASCENSION_OFFSET":str(opts.offset),"ASCENSION_LIMIT":str(opts.limit),
        "ASCENSION_STILLS":"0" if opts.no_stills else "1"}
    print(f'Launching isolated {opts.mode} {opts.lang}',flush=True)
    with (job/'client.log').open('w',encoding='utf8') as out,subprocess.Popen(runtime.args(save),cwd=runtime.home,env=env,
            stdout=out,stderr=subprocess.STDOUT) as child:
        try:
            child.wait(opts.timeout)
        finally:
            safe_stop_child(child,save)
    report=job/'result.json'
    audit=audit_log(job/'client.log','client')
    (job/'audit.json').write_text(json.dumps(audit,indent=2))
    if not report.is_file():raise SystemExit('No result. Inspect '+str(job))
    data=json.loads(report.read_text())
    print(opts.mode,len(data['checks']),'checks',data['failed'],'failures',audit['error_count'],'log error(s)',child.returncode,'exit',flush=True)
    for test in data['checks']:
        if not test['pass']:print(test['name'],test['detail'][:500])
    if not data['pass'] or audit['error_count'] or child.returncode:raise SystemExit(1)

if __name__=='__main__':
    p=argparse.ArgumentParser()
    p.add_argument('mode')
    p.add_argument('mod',type=Path)
    p.add_argument('--probe',type=Path)
    p.add_argument('--source',type=Path)
    p.add_argument('--field',type=Path)
    p.add_argument('--lang',default='zh-Hans')
    p.add_argument('--width',type=int,default=1280)
    p.add_argument('--height',type=int,default=720)
    p.add_argument('--scale',type=float,default=1.0)
    p.add_argument('--no-stills',action='store_true')
    p.add_argument('--reduced',action='store_true')
    p.add_argument('--offset',type=int,default=0)
    p.add_argument('--limit',type=int,default=120)
    p.add_argument('--timeout',type=int,default=750)
    test(p.parse_args())
