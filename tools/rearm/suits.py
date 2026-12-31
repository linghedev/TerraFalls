"""Pack 34 model-painted suits into Terraria's 2px player grid and 102 inventory slots.
All cuts refer to the cleaned full-resolution model image, in a centered reference cell
141x166 (height-normalized). The head, visor, belt and boots are registered independently.
The original colors & silhouettes remain in art_studies/rearm/armor*/clean.
"""
from pack import *
# (left to right jaw contour, bridges between horns, visor center, horizontal belt joint).
# Polygon is closed along the top outside the sprite. Each set has its own cut.
CUTS=[
 ([(32,23),(56,30),(66,42),(80,51),(97,51),(110,43),(117,37)],90,31,93),
 ([(28,23),(41,24),(59,21),(66,39),(86,50),(102,51),(109,38)],91,35,95),
 ([(48,18),(58,29),(77,41),(94,40),(106,28)],85,25,94),
 ([(64,13),(69,32),(85,38),(103,36),(111,29)],93,24,91),
 ([(48,23),(53,37),(70,43),(81,55),(96,54),(108,44),(118,27)],90,37,93),
 ([(63,11),(60,30),(69,38),(89,45),(105,43),(113,25)],93,21,89),
 ([(54,18),(57,37),(70,44),(81,55),(97,54),(107,39)],89,38,93),
 ([(55,20),(58,38),(72,46),(81,56),(100,54),(106,30)],92,36,93),
 ([(51,14),(62,31),(74,41),(120,52),(124,24)],93,21,92),
 ([(36,19),(49,23),(59,21),(66,43),(84,53),(98,51),(105,29)],85,35,94),
 ([(56,14),(59,36),(78,44),(95,43),(102,23)],84,23,91),
 ([(41,20),(54,25),(65,43),(84,52),(98,49),(112,28)],84,35,95),
 ([(51,17),(57,36),(68,39),(74,49),(89,54),(100,49),(106,26)],88,37,97),
 ([(64,11),(67,32),(76,44),(97,50),(105,40),(115,23)],91,33,97),
 ([(54,20),(59,36),(68,43),(74,55),(93,57),(99,48),(104,27)],84,35,93),
 ([(43,18),(57,21),(62,36),(73,48),(87,53),(101,46),(108,26)],87,36,97),
 ([(45,21),(58,30),(64,45),(83,54),(97,54),(104,28)],84,37,97),
 ([(60,17),(62,36),(75,48),(93,49),(101,43),(105,28)],85,30,97),
 ([(63,8),(63,31),(75,40),(93,45),(99,33),(103,16)],83,20,87),
 ([(49,7),(51,30),(62,40),(78,47),(92,41),(97,21),(98,3)],79,27,85),
 ([(56,27),(63,33),(83,43),(95,37),(99,17)],83,25,86),
 ([(52,12),(55,34),(70,55),(92,55),(103,45),(104,14)],82,32,85),
 ([(59,16),(67,30),(73,39),(87,42),(97,40),(101,23)],85,22,85),
 ([(56,18),(66,34),(78,43),(92,48),(104,41),(106,17)],88,31,86),
 ([(52,18),(55,34),(65,43),(86,45),(97,34),(99,20)],80,26,88),
 ([(35,22),(48,25),(58,25),(64,39),(80,50),(94,53),(101,37)],83,37,90),
 ([(44,22),(56,27),(63,37),(86,46),(96,40),(99,24)],82,31,88),
 ([(47,17),(46,41),(64,50),(83,57),(101,50),(104,36)],82,27,91),
 ([(61,9),(64,36),(74,46),(91,49),(103,37),(103,18)],86,26,88),
 ([(38,20),(48,32),(56,34),(65,47),(81,53),(92,49),(97,37),(107,23)],80,36,92),
 ([(42,24),(53,32),(68,39),(79,51),(102,59),(112,49),(115,24)],89,37,92),
 ([(49,22),(60,33),(65,43),(83,54),(89,44),(93,32),(100,26)],77,32,94),
 ([(55,16),(63,26),(64,40),(74,47),(91,49),(99,43),(103,25)],85,25,92),
 ([(47,13),(57,31),(71,43),(91,47),(98,40),(103,26)],84,28,89)]
SLOTS=DEST/'Pieces'
INK=(20,17,32)
def matrix(src,mask):
    p=np.array(src)
    p[~mask]=0
    return Image.fromarray(p)
def split(i):
    # Crop transparent outer gutters prior to marking the neck / visor / belt.
    src=crop(Image.open(master(i,True,True)).convert('RGBA'))
    a=np.array(src)
    h,w=a.shape[:2]
    outline,vx,vy,belt=CUTS[i]
    yy,xx=np.mgrid[0:h,0:w]
    x=70.5+(xx+.5-w/2)*166/h
    y=(yy+.5)*166/h
    xx,yy=zip(*outline)
    helm=(x>=xx[0])&(x<=xx[-1])&(y<np.interp(x,xx,yy))
    joint=belt+np.maximum(0,abs(x-75)-23)*.22
    # Greaves start inside the belt and pass behind the fists.
    legs=(y>=joint)&((y>=119)|((x>=42-(y-belt)*.28)&(x<=105+(y-belt)*.18)))
    chest=~(helm|legs)
    return src,helm,chest,legs,x,y
def icons(i,parts):
    src,head,body,legs,x,y=parts
    out=[]
    for j,msk in enumerate((head,body&(y<112),legs)):
        art=crop(matrix(src,msk))
        # Keep the entire outline of the horns, backpack, fist and boot flares.
        mw,mh=((14,13),(17,12),(15,11))[j]
        k=min(mw/art.width,mh/art.height)
        w,h=round(art.width*k),round(art.height*k)
        q=sample(art,(w,h),.42,15,.39)
        q=lights(q,True)
        out.append(q)
    return out
def blank():return np.zeros((28,24,4),np.uint8)
def blit(pic,x,y):
    a=blank(); h,w=pic.shape[:2]
    a[y:y+h,x:x+w]=pic
    return a
def plate(i,parts):
    """Re-map the model's face and trunk to common vanilla head / waist / foot pivots."""
    src,head,body,legs,x,y=parts
    shape,vx,vy,belt=CUTS[i]
    full=crop(src)
    width=round(np.clip(1.1*full.width/full.height*23,13,19))
    wh=width,23
    # Align the belt with the other sets. Preserve the model's flared silhouette.
    down=sample(full,wh,.40,22,.46)
    down=lights(down,True)
    x0=(24-down.width)//2
    suit=blit(np.array(down),x0,27-down.height)
    def coverage(m):
        q=(m*np.asarray(src)[:,:,3]).astype(np.float32)/255.
        return blit(cv2.resize(q,wh,interpolation=cv2.INTER_AREA)[:,:,None].repeat(4,2)*255,x0+1,27-wh[1]-1)[:,:,0].astype(float)
    hh,bb,ll=[coverage(m) for m in (head,body,legs)]
    u,v=np.meshgrid(np.arange(24),np.arange(28))
    intact=suit[:,:,3]>0
    def expand(m,r=1):
        return cv2.dilate(m.astype(np.uint8),cv2.getStructuringElement(cv2.MORPH_CROSS,(3,3)),iterations=r)>0
    neck=(hh>bb)&(hh>ll)
    cut=expand(neck)&(bb<20)&(ll<5)
    face=(neck|cut)&intact
    leg=(~face)&intact&((ll>bb)|(v>=20)|((v>=17)&(bb<10)&expand(ll>20)))
    torso=intact&~(face|leg)
    # Mirror the feet around the gap, with a short two-cell overlap for the hip joint.
    gap=np.argmin([np.count_nonzero(intact[v>=23].reshape(-1,24)[:,cx])+.5*abs(cx-12) for cx in range(9,16)])+9
    divider=round(np.clip(gap,11,13))
    far=leg&(u<divider); near=leg&~far
    # Shoulder cap and both arms occupy separate planes; full greaves move under the cuirass.
    pack=torso&((u<=x0+1)|((u<x0+4)&(v<=7))|((u<x0+3)&(v>=16)))
    palm=torso&(u<10)&(v>=12)&~pack
    shoulder=torso&(u<=10)&(v<12)&(v>=7)&~pack
    elbow=torso&(u>=16)&(v>=12)&~pack
    core=torso&~(pack|palm|shoulder|elbow)
    def part(mask,under=None):
        a=blank()
        if under is not None:a[under]=[*INK,255]
        a[mask]=suit[mask]
        return a
    def knee(mask):
        hip=expand(mask)&(v<19)&(core|palm|shoulder)
        return part(mask,hip)
    # Anchor eye to measured model lens. Preserve the emitter as a separate lighting layer.
    ex=round(x0+.5+(vx-70.5)*(src.height/166.)*wh[0]/src.width+wh[0]*.5)
    ey=round(26-wh[1]-.5+vy*wh[1]/166.)
    xx=np.clip(ex,11,16)
    yy=np.clip(ey,5,8)
    lamp=(abs(y-vy)<3.2)&(abs(x-vx)<8)&head
    colors=np.asarray(src)[:,:,:3][lamp]
    eye=np.array([235,225,190]) if not len(colors) else colors[np.argmax(colors.max(1).astype(int)+np.ptp(colors,axis=1)*.4)]
    eye=eye.astype(float)
    glow=np.clip(eye*246/max(1,max(eye)),25,255)
    shrinkface=cv2.erode(intact.astype(np.uint8),cv2.getStructuringElement(cv2.MORPH_CROSS,(3,3)))>0
    iris=(v==yy)&(u>=xx-1)&(u<=xx+1)&face&shrinkface
    if not iris.any():iris=(v==yy)&(u>=xx-1)&(u<=xx+1)&face
    if not iris.any():
        row,col=np.where(face)
        if not len(row):raise ValueError(i)
        k=np.argmin((row-yy)**2+(col-xx)**2)
        iris[row[k],col[k]]=True
    brow=(v==yy-1)&(u>=xx-1)&(u<=xx+1)&face
    suit[brow,:3]=(suit[brow,:3]*.40).astype(np.uint8)
    suit[iris,:3]=glow
    # Dark fill is occluded when at rest and revealed only while the limbs are moving.
    under=(expand(core,2)&(shoulder|palm))|(expand(core,1)&face)
    back=part(pack)
    pieces=[back,knee(far),knee(near),part(core,under),part(face),part(shoulder),
            part(palm,expand(palm)&shoulder),part(iris),part(elbow,expand(elbow)&core),
            part(leg&(v<=19)&(u>=9)&(u<=14))]
    # Keep a uniform visual vocabulary even in combinations of three different suits.
    layers=[Image.fromarray(z) for z in pieces]
    check=compose(layers)
    assert np.all(np.asarray(check)==suit),i
    return layers
def compose(p):
    scene=Image.new('RGBA',(24,28))
    for idx in (0,9,1,2,8,3,4,6,5,7):scene.alpha_composite(p[idx])
    return scene
def suits():
    assert len(CUTS)==34
    SLOTS.mkdir(parents=True,exist_ok=True)
    sheet=Image.new('RGBA',(24*10,28*34))
    show=[];sets=[];seams=[]
    for i in range(34):
        parts=split(i)
        ico=icons(i,parts)
        for j,pic in enumerate(ico):
            save(pic,SLOTS/f'A{i:02}_{j}.png')
            show.append((i,pitch(pic)))
        layers=plate(i,parts)
        for idx,pic in enumerate(layers):
            sheet.paste(pic,(idx*24,28*i))
            seams.append((idx,pitch(pic)))
        sets.append((i,pitch(compose(layers))))
    save(sheet,DEST/'Regalia.png')
    contact(show,WORK/'slots.png',98,90,12,2)
    contact(sets,WORK/'suits.png',160,185,9,3)
    contact(seams,WORK/'seams.png',72,69,18)
    print('Packed',len(sets),'suits',len(show),'inventory pieces')
if __name__=='__main__':suits()
