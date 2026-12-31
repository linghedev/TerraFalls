"""Create a disposable field on loopback. Never use a named local game save."""
import argparse, hashlib, json, os, shutil, subprocess, sys, threading
from pathlib import Path
ROOT=Path(__file__).resolve().parents[2]
sys.path.insert(0,str(ROOT/'tools/frontcheck'))
from run import Runtime, workspace, free_port, safe_stop_child, audit_log
MOD="Warhammer40kMod"

def generate(mod, size, seed):
    job=workspace('atlasfield')
    runtime=Runtime(job)
    save=job/'save'
    (save/'Mods').mkdir(parents=True)
    (save/'Worlds').mkdir()
    shutil.copy2(mod,save/'Mods'/f'{MOD}.tmod')
    (save/'Mods'/'enabled.json').write_text(json.dumps([MOD]))
    world=save/'Worlds'/'WrathField.wld'
    port=free_port()
    log=job/'server.log'
    args=runtime.args(save,'-server','-nosteam','-noupnp','-ip','127.0.0.1','-port',str(port),'-maxplayers','2',
                      '-world',str(world),'-autocreate',str(size),'-worldname','WrathField','-seed',seed)
    print(job,flush=True)
    ready=threading.Event()
    with log.open('w',encoding='utf8') as out,subprocess.Popen(args,cwd=runtime.home,env=runtime.env,
            stdout=subprocess.PIPE,stderr=subprocess.STDOUT,stdin=subprocess.PIPE,text=True,errors='replace') as server:
        def read():
            for line in server.stdout:
                out.write(line)
                if 'Server started' in line or '服务器已启动' in line:
                    ready.set()
                if 'error' in line.lower() or 'Exception' in line or 'Press any key' in line:
                    out.flush()
                    if 'Press any key' in line: break
                if '%' not in line: out.flush()
            ready.set()
        reader=threading.Thread(target=read,daemon=True)
        reader.start()
        try:
            if not ready.wait(480) or server.poll() is not None or not world.is_file():
                raise RuntimeError('No generated world. Inspect '+str(log))
            server.stdin.write('exit\n')
            server.stdin.flush()
            server.wait(90)
        finally:
            safe_stop_child(server,save)
            reader.join(15)
    audit=audit_log(log,'dedicated server')
    info=dict(version=hashlib.sha256(Path(mod).read_bytes()).hexdigest(),size=size,seed=seed,log=audit,code=server.returncode)
    (job/'result.json').write_text(json.dumps(info,ensure_ascii=False,indent=2))
    if server.returncode or not world.with_suffix('.twld').is_file() or audit['error_count']:
        raise RuntimeError('World generation failed, see '+str(job))
    print('Generated',world)
    return save

if __name__=='__main__':
    p=argparse.ArgumentParser()
    p.add_argument('tmod',type=Path)
    p.add_argument('--size',type=int,choices=(1,2,3),default=1)
    p.add_argument('--seed',default='Blackbell-171')
    a=p.parse_args()
    generate(a.tmod,a.size,a.seed)
