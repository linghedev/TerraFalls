// Sprite-sheet reduction onto the same two-pixel grid as the existing player.
// No interpolation at export. Each input is a keyed frame from the original model sheet.
import {execFileSync} from 'node:child_process'
import {dirname, resolve} from 'node:path'
import {mkdirSync,writeFileSync,readFileSync} from 'node:fs'
export const dest = resolve(process.env.MOD_OUT ?? 'Warhammer40kMod')
const magick = (args,input)=>execFileSync('magick',args,{input,maxBuffer:1<<25})
const alphabet = '0123456789abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ_+=~^!@#%&'
export const inks = {
  ink:'160f24 30223a 433858 64617b 9999ae d8d9dd fff6da',
  steel:'19152a 272643 414569 6773a2 98add6 d0dbef f7faff',
  red:'4c1b33 8f2037 cf2e38 ff5441 ffa45d',
  gold:'6e372c a4612c da9136 fac955 ffed9c',
  blue:'19265e 234795 395ec7 688df1 a7bfff',
  mint:'104449 13836a 4deb96 c6ff9a',
  cyan:'0b476f 087eb8 14bde8 51faff d4fffe',
  acid:'30512a 518d26 86d925 bfff32 e3ff91',
  dirt:'583a33 89573a b98358 ddb075 f2dda7',
  bone:'62504e 968275 ccae84 f1dfb6 fff4dc',
  rose:'521d40 951c5a cf3278 f362ab ffabdc',
  purp:'30154d 5d2678 9744bd c46af3 ecc6ff',
  olive:'393524 6d6c34 949843 cdd656 e5ea82',
  moss:'304038 4a6950 74935e b4c789 daf1ae',
  fire:'8e2b1c d45427 ff7d2c ffb933 fff24a'
}
function palette(s){
  return [...new Set(s.split(' ').flatMap(t=>(inks[t]??t).split(' ')))].map(h=>[...Buffer.from(h,'hex')])
}
export function reduce(file,w,h,colours,{dark=0.9,threshold=0.32,outline=true,boost=1.08,inner=0,transform=[]}={}){
  const p=palette(colours), S=9
  const src=magick([file,...transform,'-alpha','on','-channel','A','-threshold','55%','+channel','-trim','+repage','-sample',S*w+'x'+S*h+'!','-depth','8','rgba:-'])
  let grid=Array.from({length:h},()=>Array(w).fill('.'))
  if(src.length!==w*h*S*S*4||p.length>alphabet.length)throw Error(file)
  const cache=new Map()
  for(let y=0;y<h;y++)for(let x=0;x<w;x++){
    let hist=Array(p.length).fill(0), coverage=0
    for(let i=0;i<S*S;i++){
      const n=4*((S*y+Math.floor(i/S))*w*S+S*x+i%S)
      const r=src[n],g=src[n+1],b=src[n+2]
      if(src[n+3]<128||r>130&&g<55&&b>145)continue
      const id=r*65536+g*256+b
      let k=cache.get(id)
      if(k===undefined){
        let best=Infinity
        for(let j=0;j<p.length;j++){
          const [u,v,t]=p[j]
          const d=(r-u)**2+1.16*(g-v)**2+(b-t)**2
          if(d<best){best=d;k=j}
        }
        cache.set(id,k)
      }
      coverage++
      hist[k]+= (k===0?dark:Math.max(r,g,b)-Math.min(r,g,b)>100?boost:1)*(i%S>=2&&i%S<=6&&i>=S*2&&i<S*7?1.25:1)
    }
    if(coverage<S*S*threshold)continue
    if(coverage<S*S*.76&&hist[0]>9) hist[0]+=26
    grid[y][x]=alphabet[hist.indexOf(Math.max(...hist))]
  }
  if(outline){
    let source=grid.map(r=>r.slice())
    for(const [y,row]of source.entries())for(const [x,c]of row.entries()){
      const around=[source[y-1]?.[x],source[y+1]?.[x],source[y][x-1],source[y][x+1]]
      if(c==='.' && around.every(t=>t&&t!=='.'))grid[y][x]='0'
      if(c==='.'||c==='0')continue
      for(const [u,v]of[[x-1,y],[x+1,y],[x,y-1],[x,y+1]])if(grid[v]?.[u]==='.')grid[v][u]='0'
      if(inner&&around.some(t=>t===undefined))grid[y][x]='0'
    }
  }
  const colors=Object.fromEntries(p.map((t,i)=>[alphabet[i],Buffer.from(t).toString('hex')]))
  return {colors,grid:grid.map(r=>r.join(''))}
}
export function readFrame(sheet,index,w,h,p,opt){
  return reduce('refs/'+sheet+'/unit-'+index+'.png',w,h,p,opt)
}
export function stamp(sprite,fn=(x,y,c)=>[x,y,c],width=sprite.grid[0].length,height=sprite.grid.length) {
  const dest=Array.from({length:height},()=>Array(width).fill('.'))
  sprite.grid.forEach((row,y)=>[...row].forEach((c,x)=>{
    if(c==='.')return
    const v=fn(x,y,c)
    if(!v)return
    const [a,b,ink=c]=v
    if(dest[b]?.[a]===undefined) throw Error('Out of bounds '+[x,y,a,b,width,height])
    dest[b][a]=ink
  }))
  return {colors:sprite.colors,grid:dest.map(row=>row.join(''))}
}
export function write(file,frames,cols=1,scale=2) {
  if(!Array.isArray(frames))frames=[frames]
  const w=frames[0].grid[0].length,h=frames[0].grid.length, width=w*cols, height=h*frames.length/cols
  if(!Number.isInteger(frames.length/cols))throw Error(file)
  const buf=Buffer.alloc(width*height*4)
  for(const [i,{grid,colors}]of frames.entries()){
    if(grid.length!==h||grid.some(row=>row.length!==w))throw Error('Frame shape '+file)
    for(let y=0;y<h;y++)for(let x=0;x<w;x++){
      const c=grid[y][x]
      if(c==='.')continue
      if(!colors[c])throw Error('Palette '+file+' '+c)
      buf.writeUInt32BE(parseInt(colors[c].replace('#','')+'ff',16),4*((Math.floor(i/cols)*h+y)*width+i%cols*w+x))
    }
  }
  const path=resolve(dest,file+'.png')
  mkdirSync(dirname(path),{recursive:true})
  magick(['-size',width+'x'+height,'-depth','8','rgba:-','-sample',scale*100+'%','-strip','PNG32:'+path],buf)
}
export function save(name,data){
  writeFileSync('tools/campaign/'+name+'.json',JSON.stringify(data,null,2)+'\n')
}
export function load(name){return JSON.parse(readFileSync('tools/campaign/'+name+'.json','utf8'))}
