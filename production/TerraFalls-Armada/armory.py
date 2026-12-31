"""Offline side by side comparisons. All image data comes from the two in-game print runs."""
from folio import scans
from source import *
from base64 import b64encode
from hashlib import sha256

old=scans()
version,digest=(LIB/'version.txt').read_text().splitlines()
current=lambda k:sprites[k][0]
categories=['势力专武','近战','远程','灵能','召唤','重型','战役武器']
def asset(k,earlier=False):
    a=old[k] if earlier else current(k)
    assert a.shape[2]==4 and a[:,:,3].max()>0
    ok,data=cv2.imencode('.png',a,[cv2.IMWRITE_PNG_COMPRESSION,9])
    assert ok and np.array_equal(cv2.imdecode(data,-1),a)
    return 'data:image/png;base64,'+b64encode(data).decode('ascii')
def record(k,txt):
    return [txt,asset(k,True),asset(k)]
def export():
    entities=[]
    for i in range(110):
        k='arm'+str(i)
        idx=sum(i>=n for n in [34,46,58,70,82,94])
        info=[['掉落',asset('drop'+str(i))]]
        if i<94 or i>106:
            info.extend([['向左持握',asset('hold'+str(2*i+1))],['向右持握',asset('hold'+str(2*i))]])
        entities.append(dict(n=names[k],id=i,tag=categories[idx],cat=0,
                    house=names['suit'+str(i)] if i<34 else '',pairs=[record(k,'武器')],more=info))
    for i in range(34):
        k='suit'+str(i)
        parts=['part'+str(i*3+j) for j in range(3)]
        codes=[x['key']for x in atlas if x['group']=='part' and x['index']//3==i]
        assert codes==[f'Seal{c}{i:02}'for c in ('Helm','Body','Legs')],codes
        entities.append(dict(n=names[k],id=i,tag='军团战甲' if i<24 else '势力战甲',cat=1,house=names['arm'+str(i)],
            alias=names[parts[0]].split('·')[0].strip(),pairs=[record(k,'整套')]+[record(x,names[x].split('·')[-1].strip())for x in parts],
            more=[['实机穿戴',asset('render'+str(i))]]+[[names[x].split('·')[-1].strip(),asset(x)]for x in parts]))
    assert sum(len(q['pairs'])for q in entities)==246
    assert len({q['pairs'][0][2]for q in entities})==144
    text=(BASE/'armory-template.html').read_text()
    assert text.count('__ASSETS__')==1
    data=json.dumps(entities,ensure_ascii=False,separators=(',',':')).replace('<',r'\u003c')
    text=text.replace('__VER__',version.split()[-1]).replace('__HASH__',digest).replace('__ASSETS__',data)
    assert '/Users/' not in text
    (OUT/'TerraFalls-Armory.html').write_text(text)
    (CHECK/'armory.html').write_text(text)
    print(version,len(entities),'sets and weapons, 246 pairs',len(text))
if __name__=='__main__':export()
