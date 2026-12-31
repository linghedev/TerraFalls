"""One fixed end card. All weapon icons and suited characters are the game's actual sprite prints."""
from sets import *
from collections import Counter
from hashlib import sha256

# Read left-to-right on the racks. Weapons above and below the skull are centered.
RACKS=[
    [98,2,13,35,37,23,34,38,94,95,97,12,42,3,41,14,7,31],
    [10,46,5,20,48,50,24,0,100,6,26,101,104,32,27,47,54,83],
    [80,77,72,81,70,64,79,62,59,63,61,69,58,74,78,75,76,73,71],
    [16,21,1,44,25,43,36,4,96,107,45,18,39,99,11,40,19,22,29],
    [87,82,88,53,86,84,28,90,102,89,93,85,92,91,52,57,55,56],
    [8,67,9,49,33,103,60,108,30,106,68,65,17,109,51,105,66,15],
]
LEFT=[[0,1,2,3,4,5],[6,7,8,18,19],[20,22,23,24,25,26]]
RIGHT=[[9,10,11,12,13,14],[15,16,17,21,29],[27,28,30,31,32,33]]
assert sorted(sum(RACKS,[]))==list(range(110))
assert sorted(sum(LEFT+RIGHT,[]))==list(range(34))
def texture():
    d=theatre('crest').copy()
    cv2.multiply(d,(.44,.42,.45,0),d)
    vault=d[161:382].copy()
    glow(vault,480,117,295,177,'b42b17',.86)
    cog(vault,480,109,149,'71301b',0,24,2)
    stamp(vault,0,480,109,141,'9d4321')
    d[161:382]=vault
    for sign in [-1,1]:
        x=480+sign*313
        glow(d,x,270,208,157,'435ea4'if sign<0 else'aa2549',.34)
        for y in (29,80,125,408,460,503):
            glow(d,x,y,442,90,'773431',.14)
    for y in [59,107,429,477]:
        stripes(d,0,y,960,['130f17','633539','36202b','150e19'])
    for y in [154,382]:
        rack(d,y,960,0,'bb7c42')
    for x in (0,959):
        iron(d,x,0,540,8)
    for x in [12,948,285,675]:
        iron(d,x,159,382,5)
    for x in [19,681]:
        for y in (232,306):
            stripes(d,x,y,260,['ae683c','61312b','160e18','362025'])
    for y in [5,532]:
        stripes(d,6,y,948,['1f161b','84532e','321e27'])
    return d
def positions():
    for r,(row,y) in enumerate(zip(RACKS,[69,167,264,815,914,1011])):
        spacing=1812/len(row)
        for i,idx in enumerate(row):
            x=960+(i-(len(row)-1)*.5)*spacing
            yield 'arm'+str(idx),x,y,spacing-8,83,False
    for side,rows in [(-1,LEFT),(1,RIGHT)]:
        for row,ids in enumerate(rows):
            for i,idx in enumerate(ids):
                x=960+side*664+(i-.5*(len(ids)-1))*85
                yield 'suit'+str(idx),x,397+147*row,79,118,side>0
def poster(k=1):
    entries=list(positions())
    keys=[e[0] for e in entries]
    assert Counter(keys)==Counter(['arm'+str(i)for i in range(110)]+['suit'+str(i)for i in range(34)])
    assert len({sha256(sprites[key][0].tobytes()).digest() for key in keys})==len(keys)
    d=scale(texture(),1920*k)
    used=np.zeros(d.shape[:2],'uint8')
    def put(im,cx,cy,mw,mh,flip,shadow):
        h,w=im.shape[:2]
        z=min(mw/w,mh/h)*k
        x,y=round(cx*k),round(cy*k)
        a,b=round(w*z),round(h*z)
        l,t=round(x-a*.5),round(y-b*.5)
        assert l>=0 and t>=0 and l+a<=d.shape[1]and t+b<=d.shape[0]
        mask=used[t:t+b,l:l+a]
        assert not np.any(mask),(cx,cy,mw,mh)
        mask[:]=1
        layer(d,im,x+shadow*k*.5,y+shadow*k,w=a,h=b,dim=1,op=.75,flip=flip)
        layer(d,im,x,y,w=a,h=b,flip=flip)
    for key,x,y,w,h,flip in entries:
        put(sprites[key][0],x,y,w,h,flip,5 if key.startswith('arm')else 7)
    put(logo,960,539,744,461,False,9)
    return d
if __name__=='__main__':
    for scale_factor in [1,2]:
        pic=poster(scale_factor)
        tag='4K'if scale_factor==2 else'1080p'
        dest=OUT/('TerraFalls-Logo-'+tag+'.png')
        snap(pic,dest)
        assert np.array_equal(cv2.imread(str(dest)),pic)
        if scale_factor==1:snap(scale(pic,1040),CHECK/'logo-check.png')
        print(tag,'110 weapon icons, 34 full suits, one logo',sha256(dest.read_bytes()).hexdigest())
