// Assemble the approved 2 px grid studies on the existing tModLoader layer templates.
// All coordinates here (except the final PNG dimensions) are logical pixels.
import { execFileSync } from 'node:child_process';
import { readFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';

const source = new URL('./armor-grid.json', import.meta.url);
import {variant} from './campaign/armor-variants.mjs';
const { player: baseline, enemy } = JSON.parse(readFileSync(source, 'utf8'));
const model = process.argv[3] || 'Astartes';
const player = model === 'Astartes' ? baseline : variant(model);
const root = resolve(process.argv[2] || './obj/armor-export', 'Content');
const armor = 'Items/Armor/' + model;
const magick = (args, input) => execFileSync('magick', args, {input});

// Inclusive bounds in the original study. The position is retained for the rig.
function part(figure, x1, y1, x2, y2, mask = () => true) {
  const points = [];
  for (let y = y1; y <= y2; y++) for (let x = x1; x <= x2; x++) {
    const ink = figure.grid[y][x];
    if (ink !== '.' && mask(x,y)) points.push([x,y,ink]);
  }
  return points;
}

class Atlas {
  constructor(palette, w, h, cols = 1, rows = 1) {
    this.palette = Object.fromEntries(Object.entries(palette).map(([key, rgb]) =>
      [key, parseInt(rgb.slice(1) + 'ff', 16)]));
    this.w = w;
    this.h = h;
    this.width = cols * w;
    this.height = rows * h;
    this.data = Buffer.alloc(4 * this.width * this.height);
    this.cell(0, 0);
  }
  cell(col, row) {
    this.x = col * this.w;
    this.y = row * this.h;
    return this;
  }
  stamp(points, dx = 0, dy = -1) {
    for (const [x,y,ink] of points) {
      const u = x + dx, v = y + dy;
      if (u < 0 || v < 0 || u >= this.w || v >= this.h)
        throw Error('Part exceeds slot at ' + [this.x,this.y,u,v]);
      if (!this.palette[ink]) throw Error('Missing color ' + ink);
      this.data.writeUInt32BE(this.palette[ink], 4 * ((this.y + v) * this.width + this.x + u));
    }
    return this;
  }
  save(key) {
    const path = resolve(root, key + '.png');
    mkdirSync(dirname(path), {recursive:true});
    magick(['-size', this.width+'x'+this.height, '-depth','8','rgba:-',
      '-sample','200%', '-strip', 'PNG32:'+path], this.data);
  }
}

// Inverse sampling around the upper arm pivot keeps the hand solid at oblique angles.
function pose(arm, px, py, angle, length = 1) {
  if (!angle && length === 1) return arm;
  const map = new Map(arm.map(([x,y,c]) => [y*64 + x,c]));
  const cos = Math.cos(angle), sin = Math.sin(angle), points = [];
  for (let y = py-11; y <= py+11; y++) for (let x = px-11; x <= px+11; x++) {
    const u = Math.round(px + cos*(x-px) + sin*(y-py));
    const v = Math.round(py + (cos*(y-py) - sin*(x-px)) / length);
    const ink = map.get(v*64 + u);
    if (ink) points.push([x,y,ink]);
  }
  return points;
}

// During a stride, keep the hip fixed, bend towards the knee and lift the trailing boot.
function step(leg, hip, knee, travel, lift) {
  return leg.map(([x,y,c]) => {
    const t = Math.min(1, Math.max(0, (y-hip)/(knee-hip)));
    return [x+Math.round(travel*t), y-Math.round(lift*t), c];
  });
}

const head = part(player, 8,2,18,11, (x,y) => y<=7 || x >= (y===8 ? 11 : 12));
// The helmet slot hides the vanilla head down to the shirt, so include the
// gorget. Keep the face area out of the breastplate when worn by itself.
const headWithCollar = part(player, 8,2,18,15, (x,y) =>
  y<=11 || (y<=13 ? x>=9 : x>=9 && x<=15));
const pack = part(player, 2,3,7,7);
const cape = part(player, 0,15,5,23, (x,y) => x<4 || (x===4 && y<20) || (x===5 && y<18));
const shoulder = part(player, 3,7,12,15, (x,y) =>
  y===7 ? x>=6 && x<=9 : y===14 ? x<=11 : y===15 ? x<=6 : x<=9);
// With the top skin hidden, the chest must reach the vanilla pants on
// its own. Use the center of the same tassets, leaving the boots free.
const vest = part(player, 6,14,16,21, (x,y) =>
  y<19 || (y===19 ? x>=6 : x>=7 && x<=15));
const front = part(player, 4,14,11,21, (x,y) =>
  x >= [7,5,5,5,4,4,4,4][y-14] && x <= [11,11,11,11,10,10,9,5][y-14]);
const back = part(player, 16,14,19,18);
const belt = part(player, 6,19,16,19);
const near = part(player, 4,19,11,26);
const far = part(player, 12,19,19,26);
const body = new Atlas(player.colors, 20,28,9,4);
const helmet = new Atlas(player.colors, 20,28,1,20);
const legs = new Atlas(player.colors, 20,28,1,20);

// Male and female composite grids. The held item is drawn between the arms.
for (const row of [0,2]) {
  for (const col of [0,1]) body.cell(col,row).stamp(vest);
  body.cell(0,row+1).stamp(shoulder);
  body.cell(1,row+1).stamp(pack).stamp(cape);
}
const angles = [[0,-2.92,-2.3,-1.57,-0.88],[-2.55,0.1,0.53,-0.24,-0.70]];
for (let row = 0; row < 2; row++) {
  for (let i = 0; i < 5; i++) {
    const angle = angles[row][i];
    body.cell(i+2,row).stamp(pose(front,8,14,angle));
    body.cell(i+2,row+2).stamp(pose(back,17,13, row ? -angle : angle), angle ? -3 : 0);
  }
}
for (let row = 0; row < 4; row++) {
  const stretch = [1,0.82,0.66,0.50][row];
  body.cell(7,row).stamp(pose(front,8,14,0,stretch));
  body.cell(8,row).stamp(pose(back,17,13,0,stretch),-2);
}
for (let i=0; i<20; i++) {
  helmet.cell(0,i).stamp(headWithCollar);
  const phase = (i-7)*Math.PI*2/13;
  const stride = i>=7 ? Math.cos(phase) : 0, lift = i>=7 ? Math.sin(phase) : 0;
  const jump = i===5;
  legs.cell(0,i).stamp(belt)
      .stamp(step(far,19,23,i>=7 ? -3.5-3.5*stride : jump ? -1 : 0, jump ? 3 : Math.max(0,-2*lift)))
      .stamp(step(near,19,23,i>=7 ? 1+4*stride : jump ? -2 : 0, jump ? 1 : Math.max(0,2*lift)));
}
helmet.save(armor+'Helmet_Head');
body.save(armor+'Breastplate_Body');
legs.save(armor+'Greaves_Legs');
// Inventory icons use their own origins, with no player/doll offsets.
new Atlas(player.colors,12,12).stamp(head,-8,-1).save(armor+'Helmet');
new Atlas(player.colors,15,12).stamp(part(player,4,7,18,17),-4,-7).save(armor+'Breastplate');
new Atlas(player.colors,12,11).stamp(part(player,6,17,16,19),-5,-16)
  .stamp(far.filter(([x])=>x>12),-8,-16)
  .stamp(near.filter(([x])=>x<11),-4,-16).save(armor+'Greaves');

if (model === "Astartes") {
  // The approved left-facing NPC grip uses its own compact, iron-grey weapon.
  // New inventory icons must not overwrite the arm positions or silhouette.
  const bolter = part({grid:[
    '..xx..qqqqqq..', 'xnlltttttttttx', 'xqqqtttttttttx', 'xqqqnnnyyynnnx',
    '.xxxxxxxxxxxxx', '.....nqn...qq.', '.....qqx...qq.', '....xnn....nn.'
  ]},0,0,13,7).map(([x,y,ink])=>[x+1,y+13,ink]);

  const chaos = new Atlas({...enemy.colors, n:'#383345', t:'#66647a', q:'#a6a1a2'},26,32,1,20);
  const upper = part(enemy,3,1,22,19, (x,y) => y<15 || x>=7 && x<=15);
  const leftArm = part(enemy,3,14,7,20);
  const rightArm = part(enemy,15,15,22,22, (x,y) => y<21 || x>15);
  const waist = part(enemy,6,18,15,22);
  const cloth = part(enemy,9,20,15,27, (x,y) => x>=10 && x<16 && (y<26 || x<15));
  const leftLeg = part(enemy,4,20,10,30, (x,y) => x<10 || y===23 || y===24 || y===25);
  const rightLeg = part(enemy,14,21,21,30, (x,y) => x>=16 || y>=28 || (y>22 && x===15));
  const gauntlet = part(enemy,16,17,21,22);
  const brace = part(enemy,3,17,7,20);
  for (let i=0; i<20; i++) {
    const frame=i%10;
    const walk = frame>0 && frame<9, jump=frame===9;
    const phase = (frame-1)*Math.PI/4;
    const stride = walk ? Math.cos(phase) : 0, lift = walk ? Math.sin(phase) : 0;
    const y = walk && Math.abs(lift)<0.5 ? 0 : -1;
    const reach = walk ? Math.round(3*stride) : 0;
    chaos.cell(0,i)
      .stamp(step(leftLeg,20,26,reach, jump ? 3 : Math.max(0,2*lift)))
      .stamp(waist,0,y).stamp(cloth,0,y)
      .stamp(step(rightLeg,21,26,jump ? 2 : -reach, jump ? 1 : Math.max(0,-2*lift)))
      .stamp(upper,0,y);
    if (i<10) {
      chaos.stamp(leftArm,0,y).stamp(rightArm,0,y);
    } else {
      chaos.stamp(rightArm,-1,y-1).stamp(leftArm,1,y-1)
        .stamp(bolter,0,y).stamp(brace,1,y-1).stamp(pose(gauntlet,18,17,Math.PI/2),-2,y);
    }
  }
  chaos.save('NPCs/Chaos/ChaosSpaceMarine');
}
