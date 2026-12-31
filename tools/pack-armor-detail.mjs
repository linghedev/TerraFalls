// Archive exporter for the initial detailed D and B sprite parts on tModLoader's equipment grids.
// All pixel data comes from the four imagegen originals, in 464 x 512 coordinates.
import { execFileSync } from 'node:child_process';
import { resolve, dirname } from 'node:path';
import { mkdirSync } from 'node:fs';
// Run from the repo root. Pass Warhammer40kMod as the argument to update the mod itself.
const root = resolve(process.argv[2] || './obj/armor-detail-export') + '/Content/';
const armor = root + 'Items/Armor/Astartes';
const magick = (args,input) => execFileSync('magick', args, { input, maxBuffer: 20000000 });
function source(path) {
  const pixels=magick(['art_studies/armor/'+path+'.png','-depth','8','rgba:-']);
  if (pixels.length !== 464*512*4) throw Error(path);
  return pixels;
}
const D=source('D/detail/power-idle'), rifle=source('D/detail/power-armed');
const B=source('B/detail/chaos-idle'), bolter=source('B/detail/chaos-armed');
// Limit each cutout to its outline, leaving shared joint pixels on both pieces.
function cut(src,points) {
  const pixels=Buffer.alloc(src.length);
  for (let y=0;y<512;y++) {
    const edges=[];
    for(let j=0;j<points.length;j+=2) {
      let [x1,y1]=points.slice(j,j+2), i=(j+2)%points.length;
      let [x2,y2]=points.slice(i,i+2);
      if((y1>y)!=(y2>y)) edges.push(Math.round(x1+(x2-x1)*(y-y1)/(y2-y1)));
    }
    edges.sort((a,b)=>a-b);
    for(let i=0;i<edges.length;i+=2){
      let offset=4*(464*y+edges[i]);
      src.copy(pixels,offset,offset,4*(464*y+edges[i+1]));
    }
  }
  return pixels;
}
const S=5;
class Grid {
  constructor(w=40,h=56,cols=1,rows=1) {
    Object.assign(this,{w,h,cols,rows});
    this.wide=w*cols*S;
    this.data=Buffer.alloc(this.wide*h*rows*S*4);
    this.cell(0,0);
  }
  cell(x,y) {this.x=x;this.y=y;return this}
  // Rigid parts pivot at the shoulder, elbow, hip and knee.
  place(pixels,px,py,x,y,sx,sy=sx,angle=0) {
    const c=Math.cos(angle),s=Math.sin(angle);
    for (let v=0;v<this.h*S;v++) {
      const dy=(v+0.5)/S-y;
      for(let u=0;u<this.w*S;u++){
        const dx=(u+0.5)/S-x;
        const a=Math.floor(px+(c*dx+s*dy)/sx),b=Math.floor(py+(c*dy-s*dx)/sy);
        if(a<0||b<0||a>=464||b>=512)continue;
        const src=4*(b*464+a);
        if(!pixels[src+3])continue;
        const dst=4*((v+this.y*this.h*S)*this.wide+u+this.x*this.w*S);
        this.data.writeUInt32LE(pixels.readUInt32LE(src),dst);
      }
    }
    return this;
  }
  save(path) {
    mkdirSync(dirname(path), {recursive:true});
    const w=this.wide/S,h=this.h*this.rows;
    const img=magick(['-size',this.wide+'x'+h*S,'-depth','8','rgba:-','-channel','RGB','-gamma','1.34','+channel','-modulate','108,124,100','-filter','Lanczos','-define','filter:blur=0.82','-resize',w+'x'+h+'!','-channel','A','-threshold','42%','+channel','-channel','RGB','-unsharp','0x0.65+0.74+0.02','+channel','-depth','8','rgba:-'],this.data);
    // Preserve the small saturated glints that disappear with ordinary averaging.
    for(let y=0;y<h;y++)for(let x=0;x<w;x++){
      const k=4*(y*w+x);if(!img[k+3])continue;
      let eye=0,core=0;
      for(let j=0;j<S;j++)for(let i=0;i<S;i++){
        const p=4*((y*S+j)*this.wide+x*S+i);
        const r=this.data[p],g=this.data[p+1],b=this.data[p+2];
        if(!this.data[p+3])continue;
        if(r>175 && g<85 && b<100)eye++;
        if(g>142 && g>r*1.26 && g>b*1.32)core++;
      }
      if(core>=4)img.writeUInt32BE(0xb5ff35ff,k);
      if(eye>=2 && path.includes('Helmet'))img.writeUInt32BE(0xff5438ff,k);
    }
    magick(['-size',w+'x'+h,'-depth','8','rgba:-','+dither','-colors','110','-strip','PNG32:'+path],img);
  }
}
const helm=cut(D,[244,91,251,70,269,54,294,49,347,47,344,104,324,120,321,133,300,134,293,129,270,123,246,105]);
const shoulder=cut(D,[74,181,120,104,174,85,216,79,242,90,258,106,254,152,240,215,175,198,166,256,154,261,148,242,127,253,140,195,113,203,85,194]);
const pack=cut(D,[81,10,312,10,304,50,263,58,246,88,217,116,101,135]);
const cape=cut(D,[12,284,114,236,172,232,188,319,163,367,130,451,128,490,11,475]);
const vest=cut(D,[181,113,235,94,271,126,309,133,330,112,337,131,353,190,335,230,334,282,305,288,218,283,191,245,162,197]);
const backPlate=cut(D,[326,101,400,111,401,209,356,213,341,150,326,130]);
const arm=cut(D,[104,215,142,198,174,199,202,211,224,309,188,328,149,306,120,250,105,247]);

const behind=cut(D,[337,218,375,197,427,240,421,324,356,325,329,254]);
const grip=cut(rifle,[151,239,173,200,205,208,222,221,256,222,291,228,279,264,265,279,169,271,152,261]);
const hip=cut(D,[194,264,340,267,361,328,321,356,243,362,167,350]);
const near=cut(D,[101,508,109,459,153,396,177,351,198,350,204,326,225,315,256,314,274,342,268,383,251,429,266,504]);
const far=cut(D,[263,485,271,374,301,356,328,319,357,308,413,393,428,501,265,506]);
const body=new Grid(40,56,9,4),head=new Grid(40,56,1,20),legs=new Grid(40,56,1,20);
for(let row of [0,2]) {
  for(let col of [0,1])body.cell(col,row).place(vest,258,282,20,31,.108,.1);
  body.cell(1,row+1).place(cape,250,500,20,52,.092,.097).place(pack,223,111,16,14,.109).place(backPlate,330,155,28,18,.11);
  body.cell(0,row+1).place(shoulder,172,160,13.4,18.5,.11);
}
// Front and rear arms, with the held item drawn by Terraria between them.
for(let [col,row,angle,backAngle] of [[2,0,0,0],[3,0,-2.82,-2.8],[4,0,-2,-1.8],[5,0,-1.35,-1.18],[6,0,-.77,-.5],[2,1,-2.57,-2.6],[3,1,-.08,.05],[4,1,.48,-.31],[5,1,-.28,.17],[6,1,-.65,.46]]){
  body.cell(col,row);
  if(col===5 && row===0)body.place(grip,174,224,14,24,.139,.12);
  else body.place(arm,157,203,13,23,.105,.108,angle);
  body.cell(col,row+2).place(behind,359,211,27,23,.092,.104,backAngle);
}
for(let row=0;row<4;row++){
  const extent=[.104,.086,.068,.05][row];
  body.cell(7,row).place(arm,157,203,14,22,.097,extent,.24);
  body.cell(8,row).place(behind,359,211,26,22,.097,extent,.22);
}
for(let i=0;i<20;i++){
  head.cell(0,i).place(helm,285,126,24.4,16.6,.176,.176);
  legs.cell(0,i);
  const phase=(i-7)*Math.PI*2/13;
  let step=i>=7 ? Math.cos(phase) : 0, lift=i>=7 ? Math.sin(phase) : 0;
  if(i===5) {step=-.35; lift=-1.5}
  legs.place(far,326,365,24.6-3.1*step,38.55-3.7*Math.max(0,-lift),.089,.101,step*.21+Math.max(0,-lift)*.29)
      .place(hip,264,278,20,29,.1,.11)
      .place(near,224,362,16.4+3.1*step,38.55-3.7*Math.max(0,lift),.091,.096,-step*.21+Math.max(0,lift)*.29);
}
head.save(armor+'Helmet_Head.png');legs.save(armor+'Greaves_Legs.png');body.save(armor+'Breastplate_Body.png');
new Grid(24,24).place(helm,286,93,12,12,.245).save(armor+'Helmet.png');
new Grid(30,24).place(vest,262,194,16,12,.095).place(backPlate,332,159,21,11,.097).place(shoulder,172,163,9,10,.097).save(armor+'Breastplate.png');
new Grid(24,22).place(far,326,365,16,10,.076).place(hip,264,278,12,3,.074).place(near,224,362,8,10,.074).save(armor+'Greaves.png');
// Left-facing enemy. Both stances use the same leg pivots and tassets.
const upper=cut(B,[72,2,407,2,408,321,303,322,301,284,274,255,172,257,155,319,73,324]);
const aim=cut(bolter,[61,3,404,3,402,277,298,268,284,255,136,255,62,264]);
const waist=cut(B,[173,237,269,237,303,286,325,363,273,396,239,376,192,389,147,374,155,298]);
const cloth=cut(B,[166,248,263,249,251,293,264,480,196,474,182,334,166,313]);
const left=cut(B,[111,327,152,324,181,345,192,405,203,511,68,511,68,435]);
const right=cut(B,[251,382,259,346,275,324,344,321,385,505,249,510]);
const skull=cut(B,[165,35,232,5,271,7,273,82,254,101,236,134,197,145,193,125,169,90]);
const chaos=new Grid(52,64,1,20);
for(let i=0;i<20;i++){
  const firing=i>=10,frame=i%10,walk=frame>0&&frame<9;
  const phase=(frame-1)*Math.PI/4;
  const step=walk?Math.cos(phase):0;
  const lift=walk?Math.sin(phase):frame===9?1.55:0;
  const bob=walk?Math.round(Math.abs(lift)*1.2):0;
  chaos.cell(0,i)
    .place(left,149,364,19+step*4,43.65-4*Math.max(0,lift),.116,.119,-step*.24-Math.max(0,lift)*.25)
    .place(waist,224,248,26,31-bob,.127,.135)
    .place(right,294,363,32-step*4,43.65-4*Math.max(0,-lift),.116,.119,step*.24-Math.max(0,-lift)*.25)
    .place(cloth,215,251,25,31-bob,.13,.125,-.12*Math.abs(step)+lift*.10)
    .place(firing?aim:upper,firing?239:226,249,26,30.6-bob,.131,.122)
    .place(skull,220,137,25.3,17.6-bob,.151,.126);
}
chaos.save(root+'NPCs/Chaos/ChaosSpaceMarine.png');

// Gunmetal carbine from D. The two gloves stay with the player sprite.
const gun=cut(rifle,[229,193,237,183,253,182,259,173,280,173,285,181,296,179,298,174,316,174,318,175,377,175,400,174,409,166,454,169,451,223,419,218,413,239,397,239,395,217,345,217,340,239,323,239,325,268,298,276,293,239,289,239,290,225,263,223,255,219,230,219]);
const handle=cut(rifle,[297,228,320,228,323,267,298,274]);
new Grid(50,24).place(handle,309,231,10,8.5,.155,.244,.23)
    .place(gun,331,217,25,11,.2,.184).save(root+'Items/Weapons/PlasmaGun.png');
