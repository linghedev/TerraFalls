import {readFrame, stamp, write, save, load} from './pixels.mjs'

const plan = {
  weapons: [
    ['Bolter',25,14,'steel blue red gold'],
    ['PlasmaGun',28,14,'steel cyan'],
    ['Lasgun',26,11,'ink moss red fire'],
    ['Meltagun',30,17,'ink gold fire'],
    ['GaussFlayer',30,15,'ink bone acid'],
    ['SonicBlaster',29,18,'ink purp rose gold'],
    ['DropFlare',18,12,'ink bone red gold'],
    ['AirstrikePod',26,15,'ink gold red'],
    ['OrbitalTargeter',22,15,'steel cyan gold']
  ],
  blades: [
    ['Chainsword',25,25,'steel blue gold'],
    ['Eviscerator',34,34,'ink red gold'],
    ['PowerSword',25,25,'steel cyan gold dirt'],
    ['ThunderHammer',31,31,'steel blue gold cyan'],
    ['Chainaxe',27,27,'ink red gold'],
    ['WarpStaff',26,26,'ink gold purp cyan'],
    ['Saw',32,10,'steel blue gold'],
    ['HeavySaw',40,13,'ink red gold'],
    ['StormLance',34,34,'steel purp gold cyan']
  ]
}

const art = process.argv.includes('--reduce') ? {} : load('arsenal')
for (const [sheet,group] of Object.entries(plan)){
  for(const [i,[name,w,h,p]] of group.entries()){
    if(process.argv.includes('--reduce'))art[name]=readFrame(sheet,i+1,w,h,p,{boost:1.33})
    const sprite=art[name]
    if(name.endsWith('Saw')){
      // Advance the last two rows of the chain through the track, leaving the hilt fixed.
      const start=Math.round(w*.305),end=w-3
      const frames=Array.from({length:4},(_,k)=>stamp(sprite,(x,y,c)=>{
        if(x<start||x>=end||y<Math.round(h*.72))return [x,y]
        return [start+(x-start+k)%(end-start),y,c]
      }))
      write('Content/Projectiles/'+(name==='Saw'?'ChainswordSawProjectile':'HeavySaw'),frames)
    }else{
      const folder=sheet==='weapons'&&i>5?'Support':'Weapons'
      write('Content/Items/'+folder+'/'+name,sprite)
    }
  }
}
if(process.argv.includes('--reduce'))save('arsenal',art)
write('Common/Graphics/Brass',{colors:{0:'4c251c',1:'cf7127',2:'ffe384'},grid:['0000','1221','0110']})
