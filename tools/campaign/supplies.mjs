import {readFrame,stamp,write,save,load} from './pixels.mjs'
const base = 'Content/Items/Materials/'
const plan = [
  [base+'RageCog','ink red gold'],[base+'BlightCell','ink olive acid dirt'],[base+'RunePlate','steel blue gold cyan'],[base+'Resonator','ink purp rose gold'],
  ['Content/NPCs/Bosses/ReanimationOrb','ink acid',19,19],['Content/NPCs/Bosses/MirrorShard','ink purp cyan gold',21,20],['Content/NPCs/Bosses/BlightBud','ink olive acid dirt',20,22],['Assets/Field/Grub','ink olive bone',18,14],
  ['Assets/Field/Thruster','steel blue gold'],['Assets/Field/Clock','ink gold'],['Assets/Field/Medkit','ink red bone'],['Content/Items/Support/SupplyCrate','ink red gold',18,14],
  ['Assets/Field/SporeNest','ink purp bone rose',30,22],['Assets/Field/Wound','ink purp',40,54],['Content/Projectiles/SupportRocket','ink red bone gold',10,18],
  ['Assets/Field/Standard','ink red gold',19,32]
]
const refresh=process.argv.includes('--reduce')
const art=refresh?{}:load('supplies')
for(const [i,[name,p,w=16,h=16]] of plan.entries()){
  if(refresh)art[name]=readFrame('implements',i+1,w,h,p,{boost:1.4})
  write(name,art[name])
}
if(refresh)save('supplies',art)
