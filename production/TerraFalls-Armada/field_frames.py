"""Read artwork evidence from a verified isolated test job."""
from source import *
from hashlib import sha256
from base64 import b64encode
GAMESHA=(LIB/'version.txt').read_text().splitlines()[1]
def digest(p):return sha256(p.read_bytes()).hexdigest()

def get_job(mode):
    mat=Path((ROOT/'obj/rearm/matrix.log').read_text().splitlines()[0])
    log=mat/(mode+'.log')
    folder=Path(log.read_text().splitlines()[0]).resolve()
    assert folder.parent==ROOT/'obj'and folder.name.startswith('atlascheck-')
    assert digest(folder/'save/Mods/Warhammer40kMod.tmod')==GAMESHA
    assert json.loads((folder/'result.json').read_text())['pass'] is True
    assert json.loads((folder/'audit.json').read_text())['error_count']==0
    return folder
