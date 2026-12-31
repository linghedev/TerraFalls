// Center each cell on the nearest true gutter if generation shifted the grid.
import { execFileSync } from 'node:child_process'
const [src, rows, cols, out]=process.argv.slice(2)
const convert=(...args)=>execFileSync('magick', args,{maxBuffer:1<<25})
const [w,h]=convert('identify','-format','%w %h',src).toString().split(' ').map(Number)
const data=convert(src,'-depth','8','rgb:-')
const xs=Array(w).fill(0),ys=Array(h).fill(0)
for(let i=0;i<w*h;i++){
  const [r,g,b]=data.subarray(i*3,i*3+3)
  if(r>197&&g<58&&b>197)continue
  xs[i%w]++;ys[Math.floor(i/w)]++
}
function cuts(arr,n){
  const step=arr.length/n, a=[0]
  for(let i=1;i<n;i++){
    let best=Infinity,at=-1
    for(let x=Math.floor(step*(i-.22));x<step*(i+.22);x++){
      const near=arr.slice(x-3,x+4).reduce((v,t)=>v+t,0)
      const score=near*1000+Math.abs(x-step*i)
      if(score<best){best=score;at=x}
    }
    if(arr[at]>0)throw Error('No free gutter at '+at)
    a.push(at)
  }
  a.push(arr.length)
  return a
}
const X=cuts(xs,cols),Y=cuts(ys,rows)
console.log(src,X,Y)
const commands=[]
for(let i=0;i<rows;i++){
  commands.push('(')
  for(let j=0;j<cols;j++){
    commands.push('(',src,'-gravity','NorthWest','-crop',(X[j+1]-X[j])+'x'+(Y[i+1]-Y[i])+'+'+X[j]+'+'+Y[i],'+repage','-background','#ff00ff','-gravity','center','-extent',w+'x'+h,')')
  }
  commands.push('+append',')')
}
// Remove the extra border uniformly after the horizontal and vertical origins are fixed.
const W=Math.max(...X.slice(1).map((v,i)=>v-X[i]))+20
const H=Math.max(...Y.slice(1).map((v,i)=>v-Y[i]))+20
convert(...commands.map(a=>a===w+'x'+h?W+'x'+H:a),'-append','-strip',out)
