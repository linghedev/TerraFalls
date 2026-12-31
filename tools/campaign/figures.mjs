// Bind the new units to a common 2-pixel walk cycle. Coordinates in the
// model grid refer to individual joints, not texture-space scaled pixels.
import {readFrame,stamp,write,save,load} from './pixels.mjs'
const model=[
  // Name, width, height, palette, hip, split, wrist x/y, head x/y,
  // face crop size, leg stride, extra motion annotation.
  ['Termagant',24,19,'ink bone purp red',13,14,8,12,13,8,0,2,'tail'],
  ['TyranidWarrior',30,32,'ink bone purp red cyan',22,15,9,12,16,8,0,3,'claws'],
  ['Scarab',19,14,'ink acid',8,10,6,10,8,7,0,2,'fly'],
  ['FlayedOne',25,27,'ink red bone acid',18,15,9,15,10,6,0,3,'claws'],
  ['Nurgling',17,18,'ink olive acid bone',13,10,6,11,9,7,0,2,'belly'],
  ['Berserker',30,28,'ink red gold bone',19,18,12,18,17,8,0,3,'axe'],
  ['PlagueMarine',29,28,'ink olive acid gold',19,17,12,17,13,8,0,3,'gun'],
  ['RubricMarine',27,30,'steel blue gold cyan',21,16,11,17,13,9,0,3,'gun'],
  ['NoiseMarine',30,27,'ink purp gold rose',18,18,13,17,16,7,0,3,'gun'],
  ['Bloodthirster',69,61,'ink gold bone red fire',44,38,26,36,31,17,24,5,'wings'],
  ['GreatUncleanOne',65,58,'ink olive dirt bone acid',44,35,20,33,29,14,23,4,'belly'],
  ['LordOfChange',61,60,'ink blue gold cyan bone',45,30,15,26,23,17,23,4,'wings'],
  ['KeeperOfSecrets',54,57,'ink purp gold rose bone',42,26,11,33,26,12,22,4,'claws'],
  ['HiveTyrant',73,70,'ink purp bone red',50,36,23,40,23,23,24,6,'scythes'],
  ['NecronOverlord',54,54,'ink gold acid 17526a 257386',39,28,14,25,25,12,21,4,'staff'],
  ['Dreadnought',57,44,'steel gold blue red',27,31,40,20,34,12,0,5,'armour'],
  ['ImperialKnight',76,79,'ink gold bone red cyan',44,31,46,34,33,13,0,7,'armour']
]
const refresh=process.argv.includes('--reduce')
const art=refresh?{}:load('figures')
for(const [i,[name,w,h,p]] of model.entries()){
  if(refresh)art[name]=readFrame(i<9?'legions':i<15?'colossi':'landfall',i<9?i+1:i<15?i-8:i-14,w,h,p,{boost:1.38,dark:.9,threshold:.32})
  if(process.argv.includes('--inspect'))write('../models/'+name,art[name],1,4)
}
if(refresh)save('figures',art)
// Add back eye clusters and tiny insets below the reduction threshold.
const glints={
  Termagant:[[7,6,'k0'],[14,4,'ee']],
  TyranidWarrior:[[13,12,'k0'],[15,12,'k']],
  FlayedOne:[[7,7,'aa0'],[8,6,'0']],Nurgling:[[6,8,'fb']],
  Berserker:[[14,9,'ff00f']],PlagueMarine:[[10,7,'bf0f']],
  NoiseMarine:[[14,7,'kk0k']],Bloodthirster:[[31,18,'ab'],[32,17,'b']],
  GreatUncleanOne:[[29,15,'pq'],[28,16,'p']],
  LordOfChange:[[23,17,'fg'],[24,16,'g']],KeeperOfSecrets:[[23,11,'kl'],[26,12,'lk']],
  HiveTyrant:[[16,27,'jk'],[17,26,'k']],NecronOverlord:[[22,9,'fg0fg']],
  ImperialKnight:[[33,15,'op00o']]
}
const clip=(v,l=0,h=1)=>Math.min(h,Math.max(l,v))
for(const [i,[name,w,h,p,hip,middle,wx,wy,hx,hy,hs,span,kind]]of model.entries()){
  let {colors,grid:base}=art[name]
  const grid=base.map(row=>row.split(''))
  for(const [u,v,s] of glints[name]??[])for(const [a,t] of [...s].entries())grid[v][u+a]=t
  if(name==='FlayedOne')colors.a='acff42'
  const pose={colors,grid:grid.map(r=>r.join(''))}
  const big=i>=9, biped=i>=15
  const margin=big?14:6, top=big?12:6, foot=biped?0:2, W=w+margin*2,H=h+top+foot
  const frames=[]
  for(let f=0;f<10;f++){
    const walk=f>0&&f<=6
    const beat=(f-1)*Math.PI/3+.34
    const stride=walk?Math.sin(beat):0, lift=walk?Math.cos(beat):0
    const ready=f===7,release=f===8,hit=f===9
    const body=ready?1:release?-1:hit?1:0
    const dip=ready?2:release?-1:hit?-1:walk?Math.round(Math.abs(lift)*(big?2:1)):0
    const dir=biped?-1:1
    let output=Array.from({length:H},()=>Array(W).fill('.'))
    // Per-joint inverse sampling, anchored to the hip and boot line.
    for(let yy=0;yy<H;yy++)for(let xx=0;xx<W;xx++){
      let x=xx-margin,y=yy-top, u=x,v=y
      const thigh=clip((y-hip)/(h-hip)*1.4)
      const footBlend=clip((y-hip)/(h-hip)*1.55 - .34)
      const right=x>=middle
      const forward=right?1:-1
      let dx=dir*body*(big?3:1)*clip(1-(y-h*.28)/(h*.62))
      let dy=dip*(1-thigh)
      const limb=kind==='scythes'&&x>w*.72||kind==='claws'&&y<hip+2&&x<w*.25||kind==='staff'&&x<w*.24
      if(kind==='fly'){
        const flap=clip((x-6)/5)*clip((8-y)/5)
        dy=(walk?Math.sin(beat)*3:ready?-2:release?3:hit?-1:0)*flap
        dx+=(walk?Math.cos(beat):0)*flap
        if(y>7)dx+=stride*(right?1:-1)
      }else{
        if(!limb){
          const travel=(biped?-1:1)*span*stride
          dx+=thigh*(forward*travel+Math.abs(lift)*-forward*(big?2.8:1))
          dy-=footBlend*Math.max(0,lift*forward)*(big?4:2)
        }
        let reach=clip((biped?x-wx:wx-x)/Math.max(3,(biped?w-wx:wx)*.67))
        reach*=clip(1-(Math.abs(y-wy)-.125*h)/(.14*h))
        dx+=reach*dir*(ready?(big?2:1):release?(big?-4:-2):hit?2:0)
        dy+=reach*(ready?(big?-7:-3):release?(big?3:1):hit?-2:Math.round(stride*(big?2:1)))
        if(kind==='claws'||kind==='scythes'){
          let hand=clip((Math.abs(x-w*.5)-w*.20)/(w*.23))*clip((hip-y+6)/7)
          dy+=hand*(ready?-3:release?2:-stride*forward*1.7)
        }
        if(kind==='wings'||kind==='scythes'||(kind==='tail'&&right)){
          const f=clip((Math.abs(x-w*.5)-w*.13)/(w*.34))*clip((.59*h-y)/(.3*h))
          dy+=f*(ready?-5:release?6:hit?2:walk?lift*(big?5:1):0)
          dx+=f*forward*(ready?-2:release?3:stride*(big?1.5:.7))
        }
        if(kind==='belly')dx+=clip((h*.82-y)/(h*.21))*clip(y/(h*.45))*stride
      }
      u=Math.round(u-dx);v=Math.round(v-dy)
      if(grid[v]?.[u])output[yy][xx]=grid[v][u]
    }
    if(output[0].some(c=>c!=='.')||output.some(r=>r[0]!=='.'||r[W-1]!=='.'))throw Error('Sprite margins '+name+' '+f)
    frames.push({colors,grid:output.map(r=>r.join(''))})
  }
  const folder=biped?'Assets/Walkers/':'Content/NPCs/'+(big?'Bosses/':'Legions/')
  write(folder+name,frames)
  if(hs){
    const icon=Array.from({length:18},(_,y)=>Array.from({length:18},(_,x)=>{
      let a=(x-8.5)/8.5, b=(y-8.5)/8.5,rr=Math.hypot(a,b)
      if(rr>1.01)return '.'
      if(rr>.88)return '0'
      return grid[hy+Math.round(b*hs/2)]?.[hx+Math.round(a*hs/2)]??'.'
    }).join(''))
    write(folder+name+'_Head_Boss',{colors,grid:icon})
  }
  if(process.argv.includes('--inspect'))write('../models/'+name+'-poses',[0,2,5,7,8].map(j=>frames[j]),5,big?2:4)
}
