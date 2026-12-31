import AppKit

// Block lettering in world pixels. All strokes, lit edges and silhouettes share one grid.
let W=640, H=360, scale=3
var rock=Set<Int>(), pixels=[Int:Int]()
func key(_ x:Int,_ y:Int)->Int {y*W+x}
var left=92
let top=52
func line(_ x:Int,_ y:Int,_ u:Int,_ v:Int,_ width:Int=4,_ height:Int=4){
    let n=max(1,abs(u-x),abs(v-y))
    for i in 0...n {
        let a=left+x+Int((Double(i*(u-x))/Double(n)).rounded())
        let b=top+y+Int((Double(i*(v-y))/Double(n)).rounded())
        for dy in 0..<height {for dx in 0..<width {rock.insert(key(a+dx,b+dy))}}
    }
}
func row(_ x:Int,_ end:Int,_ y:Int,_ size:Int=3){line(x,y,end,y,1,size)}
func col(_ x:Int,_ y:Int,_ end:Int,_ size:Int=4){line(x,y,x,end,size,1)}
// 泰
row(3,27,2); row(4,26,7); row(0,30,12)
line(14,0,11,12); line(11,12,5,17,4,3); line(5,17,0,19,3,3)
line(17,12,24,17,4,3); line(24,17,28,19,3,3)
col(14,16,31); row(11,15,29)
line(7,20,9,21,3,3); line(22,20,20,21,3,3)
line(9,24,2,28,4,3); line(19,24,26,28,4,3)
// 拉
left+=35
col(4,0,30); row(1,7,28); row(0,10,7,4); line(0,18,8,15,3,4)
line(18,0,20,3,5,3); row(12,30,6,4)
line(13,12,16,22,4,3);line(26,12,21,26,4,3);row(10,30,27,4)
// 沦
left+=35
line(2,1,6,4,4,4);line(0,10,3,13,4,4);line(6,19,1,27,4,4)
line(18,0,13,7,4,4);line(13,7,8,11,4,4)
line(19,1,24,8,4,4);line(24,8,28,10,3,4)
col(13,14,28); line(24,14,15,20,4,4)
row(15,28,27,4);col(27,23,28)
// 陷
left+=35
col(0,1,30);row(0,10,1,4)
line(7,4,5,11,4,3);line(5,11,8,16,4,3)
col(8,17,21);row(5,10,21,3)
line(17,0,12,6,4,4);row(18,29,2,4);line(26,5,22,10,4,3)
line(18,11,13,13,4,3);col(13,14,30);col(27,12,30)
row(24,30,12);row(14,20,19);row(24,30,19);row(14,30,27,4)

let ink=0x0c0b13
func put(_ x:Int,_ y:Int,_ c:Int){ pixels[key(x,y)]=c }
func border(_ k:Int,_ c:Int){for j in -1...1 {for i in -1...1 {pixels[k+j*W+i]=c}}}
func noise(_ x:Int,_ y:Int)->Int {
    var h=UInt32(truncatingIfNeeded:x &* 439813 + y &* 32759)
    h = (h ^ (h >> 13)) &* 1597334677
    return Int(h ^ (h >> 16)) & 255
}
// Re-cut the four silhouettes at half-tile precision for chamfers and battle damage.
var steel=Set<Int>()
for k in rock {for a in 0...1 {for b in 0...1 {steel.insert(key(2*(k%W)+a,2*(k/W)+b+6))}}}
let base=steel
for k in base {
    for s in [-1,1] {for v in [-W,W] {
        if !base.contains(k+s) && !base.contains(k+v) && base.contains(k-2*s) && base.contains(k-2*v) && base.contains(k-2*s-2*v) {steel.remove(k)}
    }}
}
let bronze=[0x301c21,0x593023,0x855036,0xb67c44,0xeabd72,0xffe7ac]
let iron=[0x15131c,0x262330,0x393541,0x565261,0x746e72,0xa89a8b]
let red=[0x290c17,0x510f1c,0x821923,0xad2222,0xe24425,0xff883c,0xffdf86]
func box(_ x:Int,_ y:Int,_ w:Int,_ h:Int,_ c:Int){
    for j in 0..<h {for i in 0..<w {put(x+i,y+j,c)}}
}
func pair(_ d:Int,_ y:Int,_ c:Int){put(319-d,y,c);put(320+d,y,c)}
func rail(_ a:Int,_ b:Int,_ y:Int,_ c:Int){if a<=b {for d in a...b{pair(d,y,c)}}}
func rivet(_ d:Int,_ y:Int){
    for i in -2...2 {rail(d-2+abs(i)/2,d+2-abs(i)/2,y+i,ink)}
    rail(d-1,d+1,y-1,bronze[4]);rail(d-1,d+1,y,bronze[2]);pair(d,y+1,bronze[1])
}
// The horizontal girder is torn open below the last two characters.
for y in 98...203 {
    let d=y<108 ? 139-(108-y) : y>179 ? 139-(y-179)*2 : 139
    rail(0,d+2,y,ink)
    rail(0,d,y,y==98 || y==203 ? bronze[3]:iron[1])
    rail(0,d-2,y,y==100 || y==201 ? bronze[1]:ink)
    if y>=102 && y<199 {rail(0,d-4,y,y<182 ? 0x19151d:0x0f0e17)}
}
for y in 0..<10 {
    let d=96-y*2
    rail(0,d+1,203+y,ink)
    rail(0,d-1,203+y,y<2 ? bronze[2]:iron[1])
    rail(d-31,d-3,203+y,iron[2])
    rail(d-29,d-9,203+y,ink)
    if y%5<2 {rail(d-26,d-15,203+y,bronze[2])}
}
for side in [-1,1] {
    let pole=side<0 ? 171:468
    // Torn cloth with a gold split chevron and a few hanging fibres.
    for i in -8...8 {
        let h=104+noise(i/2,side)%13-abs(i-3)
        for j in 0..<h {
            let x=pole+side*(i+(j>70 ? (j-70)/13:0))
            var c=abs(i)==8 ? ink: red[i < -4 ? 1:i < 0 ? 2:i < 4 ? 3:2]
            if j>64 && j+abs(i)>86 {c=red[1]}
            if j>15 && j<65 && abs(i)==6 {c=bronze[2]}
            if j+abs(i)>=65 && j+abs(i)<=67 && abs(i)<7 {c=bronze[3]}
            if j+abs(i)>=72 && j+abs(i)<=73 && abs(i)<7 {c=bronze[1]}
            if j>h-13 && noise(i,j/3)%4==0 {continue}
            put(x,85+j,c)
        }
    }
    for j in 0..<23 {
        let w=min(4,j/3)
        box(pole-w,62+j,2*w+1,1,ink)
        if w>0 {box(pole-w+1,62+j,w,1,bronze[4]);box(pole+1,62+j,w-1,1,bronze[2])}
    }
}
for j in 0..<14 {
    rail(18,122,84+j,ink)
    rail(30,117-j,85+j,j==2 ? red[4]:red[1])
    rail(36,115-j,89+j,red[0])
}
for j in 0..<10 {rail(100,156,82+j,[ink,bronze[4],bronze[3],bronze[2],bronze[1],iron[1],iron[1],bronze[2],ink,ink][j])}
for d in [121,148]{rivet(d,86)}
for j in 0...12 {
    rail(96+j,124,91+j,ink)
    rail(99+j,120,91+j,iron[2])
    if j<8 {rail(105+j,108+j,91+j,bronze[3])}
}
// Cast bronze vanes with a black stepped cut between each tier.
for j in 0..<5 {
    let length=127-j*18, y=52+j*10
    for d in 12...length {
        let h=y+max(0,(length-d)/11)
        let cut=min(8,(length-d)*2/3)
        for i in -2...cut+2 {
            let c=i<0 || i>cut ? ink : i==0 ? bronze[5] : i==1 ? bronze[4] : i==cut ? bronze[1] : i==cut-1 ? bronze[2] : bronze[j==0 ? 3:2]
            pair(d,h+i,c)
        }
        if cut>=6 && (d-11)%16<2 {for i in 2...cut {pair(d,h+i,bronze[1])}}
    }
}
for j in 0..<13 {rail(17,24+j,79+j,bronze[12-j<2 ? 4:1])}
// A serrated aureole, riveted bone mask and two red coals.
for y in 18...108 {for d in 0...43 {
    let u=Double(d)+0.5,v=Double(75-y),r=sqrt(u*u+v*v)
    let theta=atan2(u,v)
    let tooth=(1+cos(theta*16))/2
    let edge=31+floor(tooth*4)+(d<4 && y<65 ? Double(4-d)*3:0)
    if r<edge {pair(d,y,r>edge-2 ? ink : r>edge-3.5 ? bronze[4]:r>29 ? bronze[2]:r>26 ? ink:r>24 ? bronze[4]:r>21 ? bronze[2]:0x400f1c)}
}}
for j in 0..<46 {
    let width=[6,9,12,14,15,16,17,17,18,18,18,18,18,18,18,18,17,17,16,15,15,15,15,15,16,16,17,17,16,15,13,10,9,9,10,10,10,10,10,10,10,10,9,9,8,7][j]
    let y=55+j
    rail(0,width+1,y,ink)
    for d in 0..<width {
        var c=d<width-5 ? 0xd8c3a0 : d<width-2 ? 0x987762 : 0x56404a
        if j<=1 || (j<9 && d==width-5){c=0xffedc0}
        if j>14 && j<21 && d+2*j>=41 {c=0x997862}
        if j>=16 && j<=25 && d>=3 && d<=14 && j*2+d>=46 && d+j<=38 {c=ink}
        if j>=20 && j<=23 && d>=6 && d<=11 && j*2+d>=51 && d+j<=32 {c=0xfa3620}
        if j==22 && d==8 {c=0xffd168}
        if j>=24 && j<32 && d<1+(j-24)/3 {c=ink}
        if j>=27 && j<=30 && d>=6 && d+j<=41 && d+j>=37 {c=0xffdf9f}
        if j>31 && j<35 {c=0x71554a}
        if j>=34 && (d%4==0 || j==39){c=0x35222b}
        if j>40 && d%4 != 0 {c=0x96735b}
        pair(d,y,c)
    }
}
// A single cracked temple, iron staples and a bronze forehead stud.
for j in 0..<15 {
    let x=310+(j*3/5)-(j>7 ? 3:0)
    put(x,58+j,j<4 ? 0x644230:0x946855)
    if j>4 {put(x+1,58+j,0xffdfa4)}
}
for d in [22,27]{rivet(d,77)}
for j in 0...10 {
    let w=max(0,3-abs(j-4)/2)
    rail(0,w,56+j,bronze[1])
    rail(0,w-1,56+j,bronze[4])
    rail(0,w-2,56+j,red[2])
}
for j in 0...3 {rail(0,2-j/2,78+j,ink)}
for j in 0...9 {
    let d=14+j
    rail(d,d+1,92+j,bronze[1])
}

// Pitted iron lettering. The lower bevel catches reflected heat from below.
for k in steel {for j in -1...6 {border(k+j*W,ink)}}
for j in (1...5).reversed() {for k in steel {
    pixels[k+j*W]=[0,0x74291e,0xaf3a1e,0x73251e,0x46151b,0x2b1017][j]
}}
for k in steel{
    let x=k%W, y=k/W
    let light=(x+2*y)%93
    var c=[0xc6c6bc,0xe4dfcb,0xabaeb0,0x96949d][min(3,(y-110)/16)]
    if light<9 || light>74 {c=[0xdaddd0,0xf4ebd6,0xd0ccbf,0xafaaa6][min(3,(y-110)/16)]}
    if noise(x/3,y/2)<17 {c=0x8a8487}
    if !steel.contains(k+2*W) || !steel.contains(k+2){c=0x676571}
    if !steel.contains(k+W) || !steel.contains(k+1){c=0x443943}
    if !steel.contains(k-2*W) || !steel.contains(k-2){c=0xe1dcca}
    if !steel.contains(k-W) || !steel.contains(k-1){c=0xfff4d8}
    if y>165 && !steel.contains(k+W){c=0xf57d44}
    if noise(x,y)<2 {c=0x4a4147}
    pixels[k]=c
}
func fault(_ x:Int,_ y:Int,_ span:Int,_ drift:Int){
    for j in 0..<span {
        let u=x+drift*j/9+noise(x,j/4)%3
        for i in -2...2 {
            let k=key(u+i,y+j)
            if steel.contains(k){
                pixels[k]=[0x603038,0x3a1820,0xff6129,0x98342a,0xfbb275][i+2]
            }else if i==0 && noise(u,j)%3==1{pixels[k]=red[3]}
        }
    }
}
fault(225,110,31,-7);fault(273,139,31,-4);fault(394,111,52,-7);fault(434,148,28,4)
for d in [110,118] {for i in 0..<6 {rail(d-i,d-i+3,185+i,red[i<2 ? 4:2])}}
for d in [105,122] {rivet(d,104)}
for y in 0...69 {
    pair(136,109+y,bronze[y%23<2 ? 4:1])
    pair(137,109+y,iron[2])
}
for j in 0...3 {rail(24+j*3,91-j*2,206+j,bronze[j==0 ? 2:0])}
for j in 0..<8 {rail(0,26-j*3,204+j,j<2 ? bronze[3]:iron[2])}
for j in 0...9 {rail(0,9-j,208+j,ink);rail(0,6-j,208+j,red[j<2 ? 5:3])}

let alphabet:[Character:[Int]]=[
"T":[31,31,4,4,4,4,4],"E":[31,16,16,30,16,16,31],
"R":[30,17,17,30,20,18,17],"A":[14,17,17,31,17,17,17],
"F":[31,16,16,30,16,16,16],"L":[16,16,16,16,16,16,31],
"S":[15,16,16,14,1,1,30]]
var label=Set<Int>()
var pos=220
for letter in "TERRA FALLS" {
    guard let rows=alphabet[letter] else{pos+=18;continue}
    for (j,r) in rows.enumerated(){for i in 0..<5 where r & (16>>i) != 0 {
        for dy in 0...1 {for dx in 0...2 {label.insert(key(pos+i*2+dx,182+j*2+dy))}}
    }}
    pos+=19
}
for k in label {border(k,ink);border(k+W,ink)}
for k in label {pixels[k+W]=bronze[1]}
for k in label {pixels[k]=k/W<189 ? bronze[5]:bronze[3]}
let image=NSBitmapImageRep(bitmapDataPlanes:nil,pixelsWide:W*scale,pixelsHigh:H*scale,bitsPerSample:8,samplesPerPixel:4,hasAlpha:true,isPlanar:false,colorSpaceName:.deviceRGB,bytesPerRow:W*scale*4,bitsPerPixel:32)!
let out=image.bitmapData!
out.initialize(repeating:0,count:W*H*scale*scale*4)
for (k,c) in pixels{
    for v in 0..<scale {for u in 0..<scale {
        let i=((k/W*scale+v)*W*scale+(k%W*scale+u))*4
        out[i]=UInt8((c>>16)&255);out[i+1]=UInt8((c>>8)&255);out[i+2]=UInt8(c&255);out[i+3]=255
    }}
}
try image.representation(using:.png,properties:[:])!.write(to:URL(fileURLWithPath:"type.png"))
