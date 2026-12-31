#!/bin/zsh
set -eu
cd "${0:A:h}"
export PATH="$PWD/../../obj/lastplank/bin:$PATH"
unset STRIDE
export REUSE=breach
python=/Users/linghe/miniconda3/bin/python3
[[ -x "$python" ]] || python=python3
name="swarm$(date +%Y%m%d%H%M%S)"
"$python" live.py "$name" 150 1649
"$python" finish_swarm.py "$name"
"$python" - "$name" <<'PY'
from pathlib import Path
import sys
p=Path(Path(sys.argv[1]+'.path').read_text()).resolve()
if p.parent==Path('../../obj/lastplank/obj').resolve() and p.name.startswith('rehearsal-'):
 (p/'shot.rgba').unlink()
PY
echo "$PWD/takes/$name/TerraFalls-Act3.mp4"
