import {readFrame, stamp, write, save, load} from './pixels.mjs'
const plan = {
  insignia: [
    ['Relics/WarpBeacon','ink gold purp'],['Relics/HiveLure','ink bone purp red'],['Relics/TombKey','ink mint acid'],['Relics/FieldManual','ink steel gold red'],
    ['Relics/BloodSigil','ink gold red'],['Relics/PlagueCenser','ink gold acid'],['Relics/ShiftingEye','ink gold blue cyan'],['Relics/SirenPearl','ink purp rose'],
    ['Relics/BroodFang','ink purp bone red'],['Relics/RoyalCrown','ink gold acid'],['Support/DreadnoughtCore','steel blue red'],['Support/KnightCore','ink bone red gold'],
    ['Materials/RiftSeal','ink gold purp'],['Materials/HiveSynapse','ink purp cyan'],['Materials/DynastySigil','ink acid'],['Relics/VictoryStandard','ink gold cyan',18,16]
  ],
  salvage: [
    ['Materials/CeramiteBar','steel gold',15,12],['Materials/CeramiteScrap','ink red dirt',12,12],['Materials/TyranidChitin','ink purp bone',13,12],['Materials/NecrodermisShard','ink acid',12,13],
    ['Materials/WarpEssence','ink purp',12,12],['Ammo/BoltRound','ink gold red',8,11],['Placeables/ImperialForgeItem','steel cyan gold fire',18,14],['../Buffs/ChainsawBleed','ink red',16,16],
    ['Materials/BloodEmber','ink red'],['Materials/RotHeart','ink acid olive'],['Materials/PrismEye','ink cyan gold blue'],['Materials/DiscordPearl','ink rose purp'],
    ['Materials/TyrantFang','ink purp bone'],['Materials/CrownShard','ink gold acid'],['../Buffs/PlasmaOverheat','ink gold fire'],['../Buffs/IronHalo','ink gold blue cyan']
  ]
}
const rebuilding=process.argv.includes('--reduce')
const art=rebuilding?{}:load('relics')
for(const [sheet,group] of Object.entries(plan)){
  for(const [i,[name,palette,w=16,h=16]] of group.entries()){
    if(rebuilding)art[name]=readFrame(sheet,i+1,w,h,palette,{boost:1.55})
    write('Content/Items/'+name,art[name])
  }
}
if(rebuilding){
  art.forge=readFrame('salvage',7,24,17,'steel cyan gold fire',{boost:1.4})
  save('relics',art)
}
// 3x2 furniture has 2px gutters and an extra 2px at its feet.
write('Content/Tiles/ImperialForge',stamp(art.forge,(x,y)=>[x+Math.floor(x/8),y+(y>=8?1:0)],27,19))
