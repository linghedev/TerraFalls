"""Pack model outputs into tModLoader strips with registered, art-only emission.
No illustration generation. Fails closed on a missing frame or an inconsistent pixel grid.
"""
from pack import ART, WORK, MOD, Image, np, contact, save, tiny, pitch
import sys, json, hashlib
from pathlib import Path
BOSSES={
    'velvet':('VelvetCantor',160,160),
    'brood':('Broodheart',208,192),
    'prism':('Refraction',176,160)
}
OUT=MOD/'Assets/Apparitions'

def emission(pic,key,pose):
    raw=np.asarray(pic,dtype=np.int16)
    r,g,b,a=raw.transpose(2,0,1)
    y,x=np.mgrid[:a.shape[0],:a.shape[1]]
    if key=='velvet':
        # Only the hot vertical slit within the pale mask. Keep red textile unlit.
        pink=(r>=182)&(b>100)&(b>=g+12)
        hit=pink&(y<33)
        q=np.where(hit,np.where(r>240,226,110),0)
    elif key=='brood':
        # Luminescent sap has a separate hue from the shell and bone.
        acid=(g>r+25)&(g>b+61)&(g>143)
        hot=(r>=160)&(r>g+47)&(b>=50)&(b>g+4)&(b<r*.84)
        q=np.where(acid,229,np.where(hot,np.clip((r-152)*1.73+(g*.18),0,201),0))
    elif key=='prism':
        # The diamond is the anchor. Only narrow secondary facets on the wings catch its light.
        core=(x-44)**2+(y-40)**2<87
        facet=(b>=220)&(b>r+3)&(g>=147)&(b>=g)
        q=np.where(facet,np.where(core,204,np.where(r>=151,79,22)),0)
    q=np.where(a>0,np.rint(q*.25 if pose==7 else q),0).astype(np.uint8)
    return Image.fromarray(np.dstack([q,q,q,255*(q>0).astype(np.uint8)]))

def assemble(key):
    g,w,h=BOSSES[key]
    folder=ART/('boss-'+key)/'final'
    box=(w//2,h//2)
    strip,glow=[Image.new('RGBA',(box[0],8*box[1]))for _ in range(2)]
    frames=[];data=[]
    for i in range(8):
        src=folder/f'{i:02}.png'
        pic=Image.open(src).convert('RGBA')
        assert pic.size==(w,h)
        tile=tiny(pic)
        x,y,x1,y1=pic.getbbox()
        assert 0<x<x1<w and 0<y<y1<h
        mask=emission(tile,key,i)
        area=int(np.count_nonzero(np.asarray(tile)[...,3]))
        lit=int(np.count_nonzero(np.asarray(mask)[...,3]))
        assert lit<area*.38 and (lit or i>=6),(key,i,area,lit)
        strip.paste(tile,(0,i*box[1]))
        glow.paste(mask,(0,i*box[1]))
        frames.append((key+' '+str(i),pic))
        data.append(dict(pose=i,painted=area,light=lit,box=[x,y,x1,y1],source=str(src.relative_to(ART)),sha256=hashlib.sha256(pic.tobytes()).hexdigest()))
    assert len({q['sha256']for q in data})==8
    OUT.mkdir(exist_ok=True,parents=True)
    for image,suffix in ((strip,''),(glow,'_Light')):
        save(image,OUT/(g+suffix+'.png'))
    print(g,[(d['painted'],d['light'])for d in data])
    return frames,data

if __name__=='__main__':
    frames=[];m={}
    for key in sys.argv[1:] or BOSSES:
        q,m[key]=assemble(key);frames.extend(q)
    contact(frames,WORK/'bosses.png',218,200,4)
    (WORK/'poses.json').write_text(json.dumps(m,indent=2)+'\n')

