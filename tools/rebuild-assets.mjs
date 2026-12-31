// Build into a private scratch directory. Never change installed or project images.
import {execFileSync} from 'node:child_process'
import {existsSync,readFileSync,writeFileSync,mkdirSync,mkdtempSync,cpSync,readdirSync,realpathSync} from 'node:fs'
import {basename,resolve,relative,join,dirname} from 'node:path'
import {fileURLToPath} from 'node:url'
import {homedir} from 'node:os'
import {createHash} from 'node:crypto'

const root=dirname(dirname(fileURLToPath(import.meta.url)))
const args=process.argv.slice(2)
if(args.some(x=>!['--from-sheets','--music'].includes(x))) {
  throw Error('Usage: node tools/rebuild-assets.mjs [--from-sheets] [--music]')
}
const original=join(root,'Warhammer40kMod')
const temp=join(root,'obj')
mkdirSync(temp,{recursive:true})
if (realpathSync(temp)!==temp)throw Error('Expected a local obj directory')
const work=mkdtempSync(join(temp,'assets-'))
const dest=join(work,'Warhammer40kMod')
const env={...process.env,MOD_OUT:dest}
const mode=args.includes('--from-sheets')
console.log('Local export',work)
function run(tool,argv) {
  return execFileSync(tool,argv.map(String),{cwd:work,env,encoding:'utf-8',maxBuffer:32<<20})
}
function findAudioTool(){
  // Never require FFmpeg for gameplay, a tmod build or ordinary sprite checks.
  if (env.FFMPEG)return env.FFMPEG
  const bundled=join(root,'obj/tryon/video-tools/imageio_ffmpeg/binaries')
  if(existsSync(bundled)){
    const local=readdirSync(bundled).find(name=>name.startsWith('ffmpeg-'))
    if(local)return join(bundled,local)
  }
  return 'ffmpeg'
}
if(args.includes('--music')){
  env.FFMPEG=findAudioTool()
  run(env.FFMPEG,['-version'])
}
const pack=join(work,'tools/campaign')
mkdirSync(pack,{recursive:true})
for(const f of readdirSync(join(root,'tools/campaign'))) {
  if(f.endsWith('.json'))cpSync(join(root,'tools/campaign',f),join(pack,f))
}
cpSync(join(root,'tools/armor-grid.json'),join(work,'tools/armor-grid.json'))
const node=(script,...args)=>run(process.execPath,[join(root,'tools',script+'.mjs'),...args])
const groups={weapons:[3,3],blades:[3,3],legions:[3,3],colossi:[2,3],landfall:[3,3],
  implements:[4,4],insignia:[4,4],salvage:[4,4]}
if(mode){
  const helper=env.SPRITE_PROCESSOR||join(homedir(),'.codex/skills/generate2dsprite/scripts/generate2dsprite.py')
  if(!existsSync(helper))throw Error('Install generate2dsprite or set SPRITE_PROCESSOR to generate2dsprite.py.')
  const refs=join(work,'refs')
  mkdirSync(refs)
  for(const [name,[rows,cols]] of Object.entries(groups)){
    const src=join(root,'art_studies/campaign',name)
    let raw=join(src,'sheet.png')
    if(name!=='weapons'&&name!=='blades'){
      const recentered=join(refs,name+'-rect.png')
      node('campaign/recell',raw,rows,cols,recentered)
      raw=recentered
    }
    console.log('Preparing',name)
    run(env.PYTHON||'python3',[helper,'process','--input',raw,'--output-dir',join(refs,name),
      '--target','asset','--mode','single','--rows',rows,'--cols',cols,'--cell-size',448,
      '--label-prefix','unit','--fit-scale',.95,'--align','bottom','--shared-scale','--component-mode','largest',
      '--threshold',25,'--edge-threshold',35,'--trim-border',0,'--edge-clean-depth',1,'--component-padding',0,
      '--min-component-area',4,'--edge-touch-margin',0,'--reject-edge-touch','--prompt-file',join(src,'prompt.txt')])
  }
}
for(const name of ['arsenal','figures','relics','scenery','supplies']){
  node('campaign/'+name,...(mode?['--reduce']:[]))
}
node('campaign/ordnance')
node('campaign/foley')
for(const suit of ['Astartes','Scout','Terminator'])node('pack-armor',dest,suit)
node('pack-bestiary',dest)
if(args.includes('--music'))console.log(node('campaign/score').trim())

function digest(file){
  if(file.endsWith('.ogg'))return run(env.FFMPEG,['-v','error','-i',file,'-map','0:a:0','-f','hash','-']).trim()
  const data=file.endsWith('.png') ?
    execFileSync('magick',[file,'-alpha','on','-depth','8','rgba:-'],{maxBuffer:32<<20}):readFileSync(file)
  return createHash('sha256').update(data).digest('hex')
}
function assets(parent) {
  const list=[]
  function visit(dir){
    for (const item of readdirSync(dir,{withFileTypes:true})){
      if(['bin','obj'].includes(item.name)||item.name.startsWith('.'))continue
      const file=join(dir,item.name)
      if(item.isDirectory())visit(file)
      else if(/\.(png|wav)$/.test(item.name)||args.includes('--music')&&item.name.endsWith('.ogg'))
        list.push(relative(parent,file))
    }
  }
  visit(parent)
  return list.sort()
}
const expected=assets(original),actual=assets(dest)
const mismatches=[]
for(const key of new Set([...expected,...actual])){
  const a=join(original,key),b=join(dest,key)
  if(!existsSync(a)||!existsSync(b)){mismatches.push(key);continue}
  if(readFileSync(a).equals(readFileSync(b)))continue
  if(digest(a)!==digest(b)||key.endsWith('.png') &&
    run('magick',['identify','-format','%wx%h',a])!==run('magick',['identify','-format','%wx%h',b]))
    mismatches.push(key)
}
const result={source:mode?'sheets':'grids',music:args.includes('--music'),assets:actual.length,mismatches}
writeFileSync(join(work,'report.json'),JSON.stringify(result,null,2)+'\n')
if(mismatches.length)throw Error('Differences: '+mismatches.join(', '))
console.log('PASS',actual.length,'assets',basename(work))
