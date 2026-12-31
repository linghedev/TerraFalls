// Short original synthesis patches. Render uncompressed PCM so tML can
// load the samples directly, including in an offline install.
import {mkdirSync,writeFileSync} from 'node:fs'
import {resolve} from 'node:path'
const out=resolve(process.env.MOD_OUT||'Warhammer40kMod','Assets/Sounds')
mkdirSync(out,{recursive:true})
const rate=44100, tau=Math.PI*2
let seed=667, buffer
const random=()=>((seed=Math.imul(seed,1664525)+1013904223>>>0)/2147483648)-1
// a voice is [wave, initial Hz, final Hz, gain, length, delay, attack, decay]
// metal is inharmonic partials. 'air' sweeps a one-pole band-pass.
function voice([form,start,end,gain,length,delay=0,attack=.002,decay=3]){
  let p=0,lo=0,lp=0
  for(let i=0,k=Math.floor(delay*rate);i<length*rate;i++,k++){
    let u=i/(length*rate),hz=end+(start-end)*(1-u)**3
    p+=hz/rate
    let x=0
    switch(form){
      case 'air':{
        let a=1-Math.exp(-tau*hz/rate)
        lo+=a*(random()-lo)
        lp+=a*.18*(lo-lp)
        x=(lo-lp)*2.6;break
      }
      case 'metal': x=.64*Math.sin(p*tau)+.33*Math.sin(p*tau*1.425)+.2*Math.sin(p*tau*2.817);break
      case 'grit': x=Math.tanh(4*Math.sin(p*tau+.7*Math.sin(p*tau*2.03)))*(.72+.28*random());break
      case 'chip': x=Math.round(8*(4*Math.abs(p%1-.5)-1))*.125;break
      default:x=Math.sin(p*tau)
    }
    let env=Math.min(1,(i+1)/(rate*attack))*Math.exp(-decay*u)*Math.min(1,(1-u)*length*185)
    buffer[k]+=x*env*gain
  }
}
function cue(key,...voices){
  const n=Math.ceil(rate*Math.max(...voices.map(v=>v[4]+(v[5]||0))))+2
  buffer=new Float32Array(n)
  voices.forEach(voice)
  const wav=Buffer.alloc(44+2*n)
  wav.write('RIFF');wav.writeUInt32LE(36+n*2,4);wav.write('WAVEfmt ',8)
  wav.writeUInt32LE(16,16);wav.writeUInt16LE(1,20);wav.writeUInt16LE(1,22)
  wav.writeUInt32LE(rate,24);wav.writeUInt32LE(rate*2,28)
  wav.writeUInt16LE(2,32);wav.writeUInt16LE(16,34)
  wav.write('data',36);wav.writeUInt32LE(n*2,40)
  let peak=.41
  for(const s of buffer)peak=Math.max(peak,Math.abs(s))
  for(let i=0;i<n;i++)wav.writeInt16LE(Math.trunc(Math.tanh(buffer[i]*1.8/peak)*26400),44+i*2)
  writeFileSync(resolve(out,key+'.wav'),wav)
}
const click=['air',7900,1800,.27,.044]
const crack=['air',6000,650,.62,.14]
const punch=['sine',185,53,.86,.24]
const hiss=['air',400,4500,.34,.24,0,.11,1]
cue('Bolt',click,crack,punch,['metal',1250,470,.22,.08,.04],['air',1900,305,.3,.24,.062])
cue('Burst',['air',2800,480,.82,.26],['sine',150,49,1,.33],['grit',83,39,.42,.45,.046])
cue('Split',['air',2200,6300,.21,.11],['chip',1430,680,.57,.18],['metal',880,1320,.47,.21,.034],['chip',1720,1170,.36,.17,.077])
cue('Ready',['chip',592,587,.36,.18],['metal',884,880,.37,.31,.077],['sine',1178,1174,.26,.34,.139])
cue('Shield',['metal',1700,351,.42,.36],['air',6500,2100,.38,.45],['metal',833,318,.29,.32,.044],['sine',300,64,.41,.22])
cue('Saw',['grit',103,112,.64,.255,0,.019,.32],['grit',214,229,.21,.258,0,.019,.32],['air',3200,4600,.31,.255,0,.022,.32],
    ...Array.from({length:13},(_,i)=>['metal',760,677,.33,.02,i*.0185]))
cue('Cleave',['air',7000,420,.84,.29,0,.045],['grit',270,58,.39,.25,.025],['metal',1410,880,.18,.37,.112])
cue('Step',['air',2400,301,.5,.138],['metal',493,440,.23,.112,.04],['sine',165,64,.8,.17],['air',3000,250,.3,.09,.105])
cue('Boost',['air',5500,530,.56,.49,0,.017,1.6],['grit',107,207,.17,.24],['sine',176,40,.58,.35])
cue('Las',click,['chip',1760,363,.52,.14],['sine',502,171,.34,.155])
cue('Gauss',click,['metal',1620,311,.42,.24],['chip',679,232,.36,.27,.023],['air',6400,700,.23,.155])
cue('Melta',punch,['grit',275,117,.44,.35],['air',8400,752,.75,.3,.01,.027])
cue('Sonic',['grit',352,102,.44,.36],['sine',280,143,.47,.42,.03],['chip',756,213,.36,.34,.055])
cue('Warp',['metal',471,762,.42,.21],['chip',414,118,.39,.32,.065],hiss)
cue('Hammer',['metal',411,248,.44,.49],punch,crack,['metal',937,714,.31,.44,.021],['air',5200,440,.32,.39,.04])
cue('Rift',['grit',56,92,.53,1.62,0,.61,1.17],['air',150,3200,.43,1.4,0,.58,1.65],['sine',331,49,.67,.91,.54],['metal',590,90,.37,1.22,.56])
cue('Alarm',...Array.from({length:3},(_,i)=>['chip',391,440,.34,.17,i*.216,.013,.95]),['sine',196,220,.25,.63])
cue('Wave',['grit',147,146,.29,.28],['metal',221,220,.28,.59,.15],['chip',314,294,.27,.48,.29])
cue('Victory',...[294,349,440,587,698,880].map((v,i)=>['metal',v*1.012,v,.34,.68,i*.128,.01]),['sine',146,147,.52,1.25,0,.24,1.55])
cue('Defeat',['grit',154,87,.34,.66,0,.071],['metal',219,110,.4,1.2,0,.056,1.77],['sine',146,73,.51,1.2,.46])
cue('Roar',['grit',102,42,.47,1.12,0,.13,1.7],['grit',153,61,.43,.97,.125,.05],['air',1260,362,.38,1.17,.06,.09,2.1])
cue('Chitin',['air',4950,781,.37,.216],['metal',1050,511,.21,.15],['grit',213,107,.19,.18,.05])
cue('Toll',['metal',420,392,.54,.82],['metal',306,294,.31,1.23,.02],['sine',194,98,.48,.59,.067])
cue('Blink',['air',3000,7997,.27,.28,0,.069],['chip',1188,628,.39,.34],['sine',187,479,.36,.26,.041])
cue('Rush',hiss,['air',4680,502,.64,.31,.145],['sine',344,79,.7,.28,.176])
cue('Spit',['air',2880,630,.52,.16],['chip',528,153,.38,.22],['metal',293,168,.23,.18,.067])
cue('Lock',['sine',560,1210,.46,.12],['chip',998,997,.36,.125,.116])
cue('Strike',['air',500,7502,.48,.51,0,.278,1],['air',6000,415,.88,.68,.3],['grit',247,64,.58,.76,.32],['sine',166,39,.94,1.07,.33])
cue('Landing',crack,punch,['metal',455,226,.34,.45],['air',450,240,.72,.68],['metal',380,282,.35,.26,.24])
cue('Plane',['grit',146,64,.21,1.5,0,.56,1.55],['sine',875,322,.24,1.53,0,.76,1.1],['air',5100,462,.65,1.48,0,.65,1.24])
cue('Servo',['metal',185,262,.27,.25],['air',1500,1100,.38,.31],['sine',105,64,.73,.21],['metal',583,420,.26,.22,.15])
cue('Missile',click,['air',7300,582,.49,.45],['grit',259,58,.45,.45])
cue('Supply',['air',4400,370,.38,.3],['metal',673,571,.39,.17,.12],['sine',1316,1316,.31,.21,.19])
cue('Overload',['metal',473,1761,.36,.46],['sine',176,911,.45,.48],['air',800,4200,.27,.43])

// A short answered phrase, used once when the ninth campaign seal lights.
cue('Honours', ...[293.665,349.228,440,587.33,659.255,880,783.99,698.46,880].flatMap((hz,i)=>{
  const t=.20+i*.103
  return [['metal',hz*1.002,hz,.23,.86,t,.008,4.7],['chip',hz*.5,hz*.5,.18,.43,t,.033,3]]
}), ...[146.83,220,293.66,369.99,440,587.33].map((hz,i)=>
 ['sine',hz*.99,hz,.38-.026*i,2.18,1.01+i*.025,.125,3]),['air',3400,320,.12,1.6,.8,.18,3.8])
