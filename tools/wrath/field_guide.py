#!/usr/bin/env python3
"""Build a single offline Legion guide from untouched in-game captures and localized Mod data."""
from __future__ import annotations

import argparse
import base64
from hashlib import sha256
import json
from pathlib import Path
import re
import struct

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
PRODUCTION = ROOT / 'production/EmperorsWrath'
MOD = ROOT / 'Warhammer40kMod'
PROFILES = re.compile(
    r'new\(LegionId\.(\w+),\s*"(\w+)", LegionAllegiance\.(\w+), DoctrineArchetype\.(\w+),'
    r'\s*UnlockRule\.(\w+),\s*new Color\([^)]+\), new Color\([^)]+\), new Color\(([^)]+)\),'
    r'\s*cooldownTicks: (\d+)'
)


def read_json(path):
    return json.loads(path.read_text(encoding='utf-8'))


def data_uri(path):
    data = path.read_bytes()
    if data[:8] != b'\x89PNG\r\n\x1a\n' or struct.unpack('>II', data[16:24]) != (1280, 720):
        raise ValueError(f'Expected 1280 x 720 gameplay at {path}')
    return 'data:image/png;base64,' + base64.b64encode(data).decode('ascii')


def load_data(job, tmod):
    if (ROOT / 'obj') not in job.resolve().parents:
        raise ValueError('Use a doctrinecheck output under obj/')
    digest = sha256(tmod.read_bytes()).hexdigest()
    run = read_json(job / 'summary.json')
    if not run['passed'] or run['artifacts']['mod_tmod_sha256'] != digest:
        raise ValueError('Expected a passing test against the supplied binary')
    sweep = read_json(job / 'main_zh/sweep24.json')
    night = read_json(job / 'night_zh/sweep24.json')
    for mode, expected in (('main_zh', 'art_day_standard'), ('night_zh', 'art_night_reduced')):
        verdict = run['sessions'][mode]['verdict']
        if not verdict['passed'] or not any(c['id'] == expected and c['status'] == 'pass' for c in verdict['checks']):
            raise ValueError('Expected verified lighting and effects for ' + mode)
    labels = read_json(PRODUCTION / 'legions.json')
    src = (MOD / 'Common/Doctrines/LegionData.cs').read_text(encoding='utf-8')
    profiles = PROFILES.findall(src)
    if len(sweep) != 24 or len(night) != 24 or len(profiles) != 24:
        raise ValueError('Expected 24 daytime and 24 nighttime casts and 24 Legion profiles')
    rows = []
    for i, (member, key, faction, role, unlock, accent, ticks) in enumerate(profiles):
        cast = sweep[i]
        if not all(r['id'] == i and member == key == r['key'] and r['passed'] and r['enemyHits'] > 0
                   and r['actualCooldownOnCast'] == int(ticks) for r in (cast, night[i])):
            raise ValueError(f'Live results do not match {key}')
        entry = {k.lower(): labels[f'Doctrines.Legions.{key}.{k}'] for k in ('Name', 'Art', 'Summary', 'Rank3')}
        if entry['name']['zh'] != cast['name'] or entry['art']['zh'] != cast['art']:
            raise ValueError(f'Localized name mismatch for {key}')
        rows.append(dict(entry, key=key, number=f'{i+1:02d}', group=faction, starter=unlock == 'Starter',
                         role=labels['Doctrines.Archetype.' + role], unlock=labels['Doctrines.Unlock.' + unlock],
                         color='#' + ''.join(f'{int(x):02x}' for x in accent.split(',')), seconds=int(ticks) / 60,
                         image=data_uri(job / f'main_zh/stills/art_{i:02d}_{key}.png'),
                         night=data_uri(job / f'night_zh/stills/art_{i:02d}_{key}.png')))
        phase = {'BlackLegion': 'collapse', 'BloodAngels': 'impact'}.get(key)
        if phase:
            extra = f'stills/art_{key}_{phase}.png'
            rows[-1]['second'] = dict(image=data_uri(job / 'main_zh' / extra), night=data_uri(job / 'night_zh' / extra))
    captures = {stages[env] for row in rows for stages in (row, row.get('second', {}))
                for env in ('image', 'night') if env in stages}
    if len(captures) != 52:
        raise ValueError('Duplicate gameplay frame')
    return {'digest': digest, 'rows': rows}


def build(job, tmod, out):
    render(load_data(job, tmod), out)


def render(data, out):
    payload = json.dumps(data, ensure_ascii=False, separators=(',', ':')).replace('<', r'\u003c')
    template = (HERE / 'field_guide.html').read_text(encoding='utf-8')
    if template.count('/*LEGION_DATA*/') != 1:
        raise ValueError('Guide template has no unique data slot')
    out.parent.mkdir(parents=True, exist_ok=True)
    out.write_text(template.replace('/*LEGION_DATA*/', payload), encoding='utf-8')
    print(f'52 original day and night stills, 24 matching skill entries, {out.stat().st_size} bytes: {out}')


if __name__ == '__main__':
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument('job', type=Path)
    cli.add_argument('--tmod', type=Path, default=ROOT / 'dist/v1.1.0/Warhammer40kMod.tmod')
    cli.add_argument('--out', type=Path, default=ROOT / 'production/evidence/v1.1.0/Legions.html')
    args = cli.parse_args()
    build(args.job, args.tmod, args.out)
