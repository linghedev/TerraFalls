// Instrumental battle miniatures. All oscillators, percussion, tonal patterns and
// echo are synthesized here. No downloaded samples or commercial recordings.
import {execFileSync} from 'node:child_process'
import {resolve} from 'node:path'
import {mkdirSync} from 'node:fs'
const rate=44100, tau=2*Math.PI
const base=resolve(process.env.MOD_OUT||'Warhammer40kMod','Assets/Music')
mkdirSync(base,{recursive:true})
const themes=[
  {name:'Vigil',bpm:116,key:38, progression:[0,0,-5,1,0,-2,-5,-7,3,3,-2,-5,1,1,-5,-7],
   air:[12,19,20,19,15,14,12,7, 12,10,7,8,5,8,7,3],
   bass:[0,3,6,8,11,14],arp:[0,7,12,15,14,12,7,3],beat:[0,3,8,10,14]},
  {name:'Chitin',bpm:142,key:36,progression:[0,1,0,-2,0,6,1,0,-5,-5,1,0,3,1,-2,-1],
   air:[12,13,19,18,13,12,7,6, 7,13,15,13,12,7,6,3],
   bass:[0,2,4,7,9,10,11,14],arp:[0,1,7,0,3,1,13,12],beat:[0,2,6,7,10,14]},
  {name:'Sepulchre',bpm:104,key:35,progression:[0,-4,0,3,0,-4,-5,-2,0,3,0,6,-2,3,1,-2],
   air:[7,12,19,18,14,12,7,6, 7,8,11,12,18,15,11,7],
   bass:[0,4,7,8,12,15],arp:[0,7,15,18,12,7,11,6],beat:[0,4,8,12,15]},
  {name:'LastLight',bpm:152,key:40,progression:[0,-2,-5,-7,0,3,-2,1,0,5,3,-2,-5,-7,-2,-1],
   air:[12,15,19,24,23,19,17,15, 12,10,7,5,3,7,11,12],
   bass:[0,2,3,4,6,7,8,10,11,12,14,15],arp:[0,7,12,15,19,15,12,7],beat:[0,2,3,6,8,10,11,14]}
]
for(const [theme,{name,bpm,key,progression,air,bass,arp,beat}] of themes.entries()){
  const step=Math.round(60*rate/(bpm*4))
  const n=step*16*32, left=new Float32Array(n),right=new Float32Array(n)
  let seed=123456*(theme+1)
  const noise=()=>((seed=Math.imul(seed,1664525)+1013904223>>>0)/2147483648)-1
  function play(at,kind,midi,len,level,pan=0){
    let start=Math.round(at*step),N=Math.round(len*step),p=0,q=0,z=0
    const freq=440*Math.pow(2,(midi-69)/12),L=Math.sqrt(.5-.5*pan)*level,R=Math.sqrt(.5+.5*pan)*level
    const atk=(kind==='choir'?.22:kind==='horn'?.032:kind==='lead'?.013:.003)*rate
    const loss=({kick:5,rim:5,hh:4,pluck:4,crash:4,bass:1.87,horn:.64,organ:.83,lead:.83,choir:.51})[kind]
    for(let i=0;i<N;i++){
      const t=i/rate,u=i/N
      p+=freq/rate;q+=freq*1.006/rate
      let v
      switch(kind){
        case 'kick': v=Math.sin(tau*(49*t+2.3*(1-Math.exp(-43*t))))+.24*noise()*Math.exp(-t*153); break
        case 'rim':z+=.76*(noise()-z);v=.78*z+.56*Math.sin(tau*p)*Math.exp(-t*29);break
        case 'hh':case 'crash':{let a=noise();v=(a-z)*.65;z=a;break}
        case 'bass': v=.7*Math.tanh(1.73*Math.sin(tau*p))+.28*Math.sin(2*tau*p)+.13*Math.sin(3*tau*p);break
        case 'choir':v=.51*Math.sin(tau*p+.56*Math.sin(17*t))+.37*Math.sin(tau*q)+.19*Math.sin(tau*p*2.002);break
        case 'organ':v=.53*Math.sin(tau*p)+.28*Math.sin(tau*q*2)+.19*Math.sin(tau*p*3);break
        case 'horn':v=.48*Math.tanh(2.6*Math.sin(tau*p))+.32*Math.sin(tau*q)+.23*Math.sin(tau*p*2+.32*Math.sin(19*t));break
        case 'lead':v=.55*(4*Math.abs(p%1-.5)-1)+.29*Math.sin(q*tau)+.21*Math.sin(tau*p+.23*Math.sin(t*29));break
        case 'pluck':v=.71*Math.sin(tau*p)+.24*Math.sin(tau*q*2.01)+.13*Math.sin(tau*p*3.96);break
      }
      let env=Math.exp(-loss*u)*Math.min(1,i/atk)*Math.min(1,(N-i)/(Math.min(N*.29,rate*.081)))
      const j=(start+i)%n
      left[j]+=v*L*env;right[j]+=v*R*env
    }
  }
  for(let b=0;b<32;b++){
    const a=b*16,r=key+progression[b%16],bridge=b>=16&&b<20,peak=b>=24,turn=b%8===7
    const chord=[0,7,12,progression[b%16]===3||progression[b%16]===-5?16:15]
    for(let i=0;i<4;i++)play(a,'choir',r+12+chord[i],18,.089,(i%2?.54:-.55))
    if(!bridge||b%2===0){
      for(const k of bass){
        if(bridge&&k>4)continue
        play(a+k,'bass',r+(k===15?7:k%5===4?12:0),theme===3?1.9:2.55,.29)
      }
      for(const k of beat)if(!bridge||k===0)play(a+k,'kick',0,2.1,.53)
      if(!bridge)for(const k of [4,12])play(a+k,'rim',53,1.81,.32,-.1)
      if(!bridge)for(let k=0;k<16;k+=peak||theme===1?1:2)play(a+k,'hh',0,.69,k%4===2?.079:.044,k%2?.31:-.22)
    }
    if(b%8===0)play(a,'crash',0,10,.109,.35)
    if(turn)for(let k=0;k<6;k++)play(a+10+k,'rim',55-k*2,2.2,.18+.023*k,-.44+k*.176)
    for(let i=0;i<8;i++){
      if(b<4&&i%2!==0)continue
      if(bridge&&i%2===0)continue
      const k=(i+(b%4)*2)%8
      play(a+i*2,'pluck',r+24+arp[k],2.89,theme===2?.14:.105,i%2?.48:-.48)
    }
    if(!bridge&&(b<4||b>=8))for(const t of (turn?[0,4,8,12]:[0,6,12])){
      play(a+t,'horn',r+12,turn?2.5:3.4,.15,-.24)
      play(a+t,'horn',r+19,turn?2.5:3.4,.13,.22)
    }
    if(b>=4){
      let line=(b%4)*4
      for(let j=0;j<4;j++){
        if(bridge&&j%2)continue
        const note=key+12+air[line+j]+(b>=12&&b<16?-12:0)
        const shift=theme===1?[0,3,7,12][j]:[0,4,8,12][j]
        const duration=bridge?8.14:turn&&j>1?2.1:3.8
        play(a+shift,theme===2||bridge?'organ':'lead',note,duration,bridge?.14:.195)
        if(peak||b%8===6)play(a+shift+.06,'horn',note-12,duration+.18,.155,-.1)
        if(j===3&&b%4===2)play(a+shift+2.1,'pluck',note+7,1.9,.13,.34)
      }
    }
  }
  const pcm=Buffer.alloc(n*4),d=step*3
  let sum=0,peak=0
  for(let i=0;i<n;i++){
    const a=(i-d+n)%n,c=(i-2*d+n)%n
    const l=left[i]+.19*right[a]+.067*left[c],r=right[i]+.19*left[a]+.067*right[c]
    for(const [k,x] of [[0,l],[2,r]]){
      const v=.72*Math.tanh(x*1.51)
      peak=Math.max(peak,Math.abs(v));sum+=v*v
      pcm.writeInt16LE(Math.round(v*32767),i*4+k)
    }
  }
  console.log(name,(n/rate).toFixed(2),'s RMS',(10*Math.log10(sum/(n*2))).toFixed(1),'dB peak',(20*Math.log10(peak)).toFixed(1))
  execFileSync(process.env.FFMPEG||'ffmpeg',['-hide_banner','-loglevel','error','-y','-f','s16le','-ar','44100','-ac','2','-i','pipe:0',
    '-vn','-c:a','libvorbis','-q:a','4','-metadata','title='+name,'-metadata','artist=Terra Falls',resolve(base,name+'.ogg')],{input:pcm})
}
