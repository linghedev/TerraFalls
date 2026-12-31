"""Contact prints, alignment guides and actual scale QA. Uses pre-generated sprites only."""
from pathlib import Path
import json,sys
from PIL import Image,ImageDraw,ImageFont
BASE=Path(__file__).resolve().parents[2]
ART=BASE/'art_studies/rearm'
WORK=BASE/'obj/rearm'
WORK.mkdir(exist_ok=True,parents=True)
MOD=BASE/'Warhammer40kMod'
DEST=MOD/'Assets/Arsenal'
ARM=BASE/'production/TerraFalls-Armada'
PACKS=tuple([0,17,34,46,58,70,82,94,110])
SQUADS=tuple([0,9,18,26,34])
def folder(idx,armor=False):
    a=SQUADS if armor else PACKS
    j=next(i for i in range(1,len(a))if idx<a[i])
    return ART/(('armor' if armor else 'neon')+f'{j:02}')
def master(i,armor=False,origs=False):
    return folder(i,armor)/('clean'if origs else 'final')/(f'{i:02}.png'if armor else f'{i:03}.png')
def metadata(i,armor=False):
    j=json.loads((folder(i,armor)/'manifest.json').read_text())
    if not isinstance(j,list):
        for key in ('items','entries','weapons','images','suits'):
            if key in j:
                j=j[key];break
    return next(r for r in j if int(r['index'])==i)
def validate(a):
    import numpy as np
    rgba=np.asarray(a)
    assert a.mode=='RGBA'
    assert not np.any(rgba[...,3]%255)
    assert (rgba==rgba[::2,::2].repeat(2,0).repeat(2,1)).all()
    assert a.getbbox()
def contact(ims,dest,x,y,n,zoom=1,bg=(32,30,46),labels=True):
    rows=(len(ims)+n-1)//n
    a=Image.new('RGB',(x*n,y*rows),bg)
    pen=ImageDraw.Draw(a)
    for pos,(i,pic)in enumerate(ims):
        xx,yy=(pos%n)*x,(pos//n)*y
        if pic is not None:
            b=pic.resize((pic.width*zoom,pic.height*zoom),Image.Resampling.NEAREST)
            a.paste(b,(xx+(x-b.width)//2,yy+(y-b.height)//2),b)
        if labels:pen.text((xx+1,yy+1),str(i),fill=(164,153,152))
    a.save(dest)
def originals(ids,armor):
    return [(i,Image.open(master(i,armor)).convert("RGBA")if master(i,armor).is_file() else None)for i in ids]
if __name__=='__main__':
    contact(originals(range(110),False),WORK/'weapons.png',151,91,10,2)
    contact(originals(range(34),True),WORK/'armors.png',160,185,9,3)

