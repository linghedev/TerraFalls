// Tiny projectile silhouettes and menu badges on the same 2 x 2 logical grid.
import {readFileSync} from 'node:fs'
import {write} from './pixels.mjs'

const colors={
  x:'160f24',s:'382244',o:'792543',r:'db382f',f:'ff7936',y:'ffc75f',
  w:'fffff7',z:'fff6ae',u:'c1ff69',a:'68dd4b',g:'278338',e:'133e36',
  b:'134986',c:'0ab6e7',l:'64faff',p:'823abc',v:'d966ff',t:'ffb7ff',
  d:'ff2254',m:'9899c3'
}
const shapes={
  BoltProjectile:[
    '...xxxxxx.',
    '.rfxmzyyyx',
    'fywxzyffrx',
    '.roxsyrrrx',
    '...xxxxxx.'
  ],
  ChaosBoltProjectile:[
    '.sp.xxxx..',
    '...xdrdfx.',
    'pvxdtyzzyd',
    '..xoprddx.',
    '.s..xxxx..'
  ],
  GaussBeamProjectile:[
    '......gggggge.',
    '..gaaauuuuuwag',
    'gauwuuwwwwwwug',
    '.....gggaaaag.'
  ],
  PlasmaBoltProjectile:[
    '.....bbb...',
    '...bcccclb.',
    '.bccllllccb',
    'bcllwwwwwlc',
    '.cclwwwwllc',
    '...bcllllcb',
    '....bccccb.',
    '......bb...'
  ],
  WarpFlameProjectile:[
    '.....p...',
    '..p..vp..',
    '..vppvpp.',
    '.pvvtwt.p',
    'pvttwwtvp',
    'ptwwtttv.',
    '.pvttvvp.',
    '..pvvpp..',
    '....p....'
  ]
}
for (const [key,grid] of Object.entries(shapes))write('Content/Projectiles/'+key, {colors,grid})

const figure=JSON.parse(readFileSync('tools/armor-grid.json','utf8')).player
const badgeColors={...figure.colors,d:'32224a',t:'5a3176',u:'993c84',j:'ef71bd',
  q:'fde4b4',n:'693f2c',o:'b7663b',h:'f4b04d',i:'fff2a0',k:'130d26'}
function badge(size,scale,offsetX,offsetY,edge) {
  const grid=Array.from({length:size},(_,y)=>Array.from({length:size},(_,x)=>{
    const frame=Math.min(x,y,size-1-x,size-1-y)
    if(frame+Math.min(Math.abs(x-size/2),Math.abs(y-size/2))>size/2-.8)return '.'
    const ray=Math.floor((x+size/2)*.33+y+Math.sin(x*.5)*1.7)
    if(ray%17===4)return 'u'
    if(ray%17===3||ray%17===5)return 't'
    return (x*23+y*41)%97===1?'j':'d'
  }))
  for(let y=0;y<size;y++)for(let x=0;x<size;x++){
    const px=Math.floor((x-offsetX)/scale),py=Math.floor((y-offsetY)/scale)
    const c=figure.grid[py]?.[px]
    if(c && c!=='.'&&px>=0)grid[y][x]=c
    const d=Math.min(x,y,size-1-x,size-1-y)
    const corner=Math.min(x,size-1-x)+Math.min(y,size-1-y)
    if(d<edge){
      if(d===0)grid[y][x]=corner<edge-1?'.':'k'
      else if(d===1&&edge>2)grid[y][x]=corner<edge+3?'i':(x===1||y===1)?'h':'o'
      else grid[y][x]='k'
    }
  }
  return {colors:badgeColors,grid:grid.map(row=>row.join(''))}
}
write('icon',badge(40,2,-1,2,3))
write('icon_small',badge(15,1,-6,0,1))

// Twin rails and a branching cyan discharge identify the portable overcharge core.
write('Content/Items/Relics/OverchargeCore',{
  colors:{...colors,i:'21264b',n:'4c5c85',h:'965338',a:'f6b446'},
  grid:[
    '.....xxxxxx.....',
    '...xxyaaaahxx...',
    '..xanxxxxxxnhx..',
    '..xixclbblcxix..',
    '.xnmxcwccwcxmnx.',
    '.xsnxbwllwbxnix.',
    '.xyaxbcwwcbxahx.',
    '.xnixbbwwbbxinx.',
    '.xyaxbbwwbbxahx.',
    '.xsnxbcllcbxnix.',
    '.xnmxbcllcbxmnx.',
    '..xixbcbbcbxix..',
    '..xynxxxxxxnhx..',
    '...xxyaaaahxx...',
    '.....xxxxxx.....',
    '................'
  ]
})
