"""Pack verified screeners and offline plates, never source captures or studio paths."""
from verify import *
from reshoot import takes
import zipfile,collections
def check_reels():
    release=(LIB/'version.txt').read_text().splitlines()[1]
    assert digest(ROOT/'dist/v2.0.1/Warhammer40kMod.tmod')==release
    runs={}
    for k,(mode,n) in takes.items():
        job=WORK/'shoot'
        path=job/(k+'.mp4')
        meta=json.loads((job/(k+'.json')).read_text())
        assert meta['tmod_sha256']==release and meta['mode']==mode and meta['frames']==n
        v=probe(path)['streams'][0]
        assert int(v['nb_frames'])==n and v['r_frame_rate']=='60/1' and v['height']==1080 and v['width']==1920
        assert meta['touching_stage']==0
        events=[json.loads(l) for l in (job/(k+'.jsonl')).read_text().splitlines()]
        assert next(e['payload']for e in events if e['kind']=='ready')['version']=='2.0.1',k
        clear=[e['payload']for e in events if e['kind']=='clearance']
        assert all(not r['embedded'] and r['margin']>=-.02 for r in clear)
        assert len(clear)==int(meta['clearance_ticks'])
        runs[k]=dict(frames=n,bosses=meta['bosses'],clearance_observations=len(clear),
                     embedded=sum(int(q['embedded'])for q in clear))
    assert {'VelvetCantorNpc','RefractionAvatar','BroodheartMatriarch','HiveTyrant','NecronOverlord'}<=set(b for v in runs.values() for b in v['bosses'])
    return dict(version='2.0.1',tmod_sha256=release,print_counts=dict(collections.Counter(x['group'] for x in atlas)),
                recordings=runs,films={})
def package():
    verified=check_reels()
    files={};share={}
    for tag,name in [('RallyLogo','01-正式预告'),('SagaLogo','02-六幕完整版'),
                     ('Rally',None),('Saga',None),('Encounters',None),('Walls',None)]:
        c=Cut(tag)
        info=json.loads((CHECK/(tag+'-verified.json')).read_text())
        assert info['game_sha256']==verified['tmod_sha256'] and info['name']==tag
        for path,job in [(c.hq,'master'),(c.share,'share'),(OUT/(c.prefix+'-zh-Hans.srt'),'subtitles')]:
            sig=digest(path)
            assert sig==info[job].get('sha256',info[job].get('digest'))
            files[path]=sig
        verified['films'][tag]=info
        if name:
            assert c.single and info['master']['end_card']['frames']==272
            assert info['share']['end_card']['frames']==136
            share[c.share]=name+'.mp4'
            share[OUT/(c.prefix+'-zh-Hans.srt')]='剪辑用字幕/'+name+'.srt'
    from crest import poster as end_card
    for resolution,scale_factor in [('4K',2),('1080p',1)]:
        p=OUT/('TerraFalls-Logo-'+resolution+'.png')
        assert np.array_equal(cv2.imread(str(p)),end_card(scale_factor))
        files[p]=digest(p)
        share[p]='泰拉沦陷-'+resolution+'.png'
    for k,name in [('Weapons','武器'),('Legions','战甲'),('Engines','战争机器'),('Bestiary','敌人和首领'),
                   ('Collection','全军图鉴'),('Bosses','首领动作对照')]:
        p=OUT/('TerraFalls-'+k+'.png')
        im=cv2.imread(str(p))
        assert im.shape[:2]==((1230,1640)if k=='Bosses'else(1080,1920))
        files[p]=digest(p)
    poster=OUT/'TerraFalls-Collection-4K.png'
    assert cv2.imread(str(poster)).shape[:2]==(2160,3840)
    files[poster]=digest(poster)
    for k,t in [('Armory','装备对照'),('Bosses','首领动作对照'),('Collection','全军图鉴')]:
        p=OUT/('TerraFalls-'+k+'.html')
        s=p.read_text()
        assert '/Users/' not in s and 'file:///'not in s and 'http://'not in s and 'https://'not in s
        assert s.count('data:image/png;base64,')=={'Bosses':27,'Armory':932,'Collection':389}[k]
        assert s.count('data:image/webp;base64,')=={'Bosses':15,'Armory':0,'Collection':0}[k]
        if k=='Armory':
            rows=json.loads(s.split('<script type="application/json" id="data">',1)[1].split('</script>')[0])
            assert len(rows)==144
            assert sum(len(row['pairs'])for row in rows)==246
            assert all('field' not in row for row in rows)
        if k=='Bosses':
            rows=json.loads(s.split('<script id="liveData" type="application/json">',1)[1].split('</script>')[0])
            assert len(rows)==3 and all(len(row['shots'])==5 for row in rows)
        files[p]=digest(p)
    bundle=OUT/'TerraFalls-2.0.1-Logo.zip'
    legacy=OUT/'TerraFalls-2.0.1-Preview.zip'
    if legacy.is_file():files[legacy]=digest(legacy)
    temp=bundle.with_suffix('.tmp')
    with zipfile.ZipFile(temp,'w',allowZip64=True)as z:
        for p,dest in share.items():
            z.write(p,'泰拉沦陷 2.0.1/'+dest,compress_type=zipfile.ZIP_STORED if p.suffix in {'.mp4','.png'}else zipfile.ZIP_DEFLATED)
    with zipfile.ZipFile(temp)as z:
        assert len(z.namelist())==6
        for p,dest in share.items():
            with z.open('泰拉沦陷 2.0.1/'+dest)as f:assert sha256(f.read()).hexdigest()==files[p]
    temp.replace(bundle)
    files[bundle]=digest(bundle)
    (OUT/'SHA256SUMS').write_text(''.join(f'{h}  {p.name}\n' for p,h in sorted(files.items())))
    verified['single_card']=dict(weapon_icons=110,complete_suits=34,frames_at_60fps=272)
    verified['offline_plates']=dict(equipment_pairs=246,
                                    boss_poses=24,boss_stills=15,selectable_poster_entries=388)
    (CHECK/'verified.json').write_text(json.dumps(verified,ensure_ascii=False,indent=2)+'\n')
    print(bundle.name,round(bundle.stat().st_size/1000000,2),'MB',len(share),'files')
if __name__=='__main__':package()
