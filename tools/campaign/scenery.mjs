import {readFrame,stamp,write,save,load} from './pixels.mjs'
const plan=[
  ['DropPod',38,40,'steel blue gold'],
  ['ThunderWing',84,49,'steel blue red gold'],
  ['Relay',27,36,'ink gold red bone fire'],
  ['Pylon',35,52,'ink acid'],
  ['Citadel',102,66,'ink purp gold fire bone'],
  ['Leviathan',103,55,'ink purp bone rose'],
  ['Crescent',88,72,'ink acid']
]
const refresh=process.argv.includes('--reduce')
const art=refresh?{}:load('scenery')
for(const [i,[name,w,h,p]] of plan.entries()){
  if(refresh) art[name]=readFrame('landfall',i+3,w,h,p,{boost:1.36})
  let frame=art[name]
  if(name==='DropPod'){
    const poses=[frame]
    for(let level=1;level<5;level++){
      const grid=frame.grid.map(row=>row.split(''))
      const hatch=10+level*4
      for(let y=13;y<=hatch;y++)for(let x=14;x<24;x++)grid[y][x]=x===14||x===23?'1':y===hatch?'9':'0'
      if(level>=3){
        for(let y=19;y<=hatch-1;y++)for(let x=16;x<22;x++)
          grid[y][x]=y===19||x===16||x===21?'3':y===20?'b':'9'
      }
      poses.push({colors:frame.colors,grid:grid.map(row=>row.join(''))})
    }
    write('Assets/Field/'+name,poses)
  }else write('Assets/Field/'+name,frame)
}
if(refresh)save('scenery',art)
