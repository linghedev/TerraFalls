from pathlib import Path
p=Path('film.py')
s=p.read_text().replace('return 281+t*205,211,359','return 323+t*195,216,478').replace('),.9),526', '),.9),526').replace('],.9),526,212','],.97),477,214')
s=s.replace('X=x+(rx+d)','X=x+(rx+d)').replace("if t>=18.95:burst(545,333,t-18.99,.6,8,True)","if t>=18.95:burst(548,332,t-18.99,.43,8,True)").replace(' mob();hero()',' mob()').replace('burst(542,251,t-19.38,1.28,11);fire(525,258,1.37,10)','burst(569,231,t-19.38,1.17,11);fire(543,242,1.37,10)\n hero()')
s=s.replace('u=s(5.1,6)-s(7.46,8)','u=s(5.1,6)-s(7.46,8)+s(18.37,18.66)').replace("place(tr(gun,.83,20*u,True),lerp(609,x-13,u),lerp(305,y-24+bo,u))","place(tr(gun,.83,12*u,True),lerp(609,x-16,u),lerp(305,y-24+bo,u)-10*sin(u*pi))")
s=s.replace('y=109+220*u','y=109+220*u').replace('return 415,167+56*u,391+69*u','return 403,171+47*u,438+45*u')
a=s.index(' x=414;y=');b=s.index(' for i in range(7):burst',a)
s=s[:a]+''' x=470-13*u;y=113+71*u
 ang=-1.63+3.71*u
 def sword(X,Y):return (x+X*cos(ang)-Y*sin(ang),y+X*sin(ang)+Y*cos(ang))
 def shape(points,c):poly([sword(*pt) for pt in points],c)
 for j in range(1,10):
  l=ang-j*.093
  if .04<u<1:
   line(x+141*cos(l),y+141*sin(l),x+141*cos(l-.11),y+141*sin(l-.11),mix(warm,hot,j*.11),20-j*2)
 for w,c in [(17,ink),(14,(255,112,32)),(11,cream),(8,(160,39,20)),(4,(255,179,47))]:
  shape([(0,-w),(142,-w),(177,0),(142,w),(0,w)],c)
 for i in range(30,141,19):shape([(i-6,0),(i,-6),(i+6,0),(i,6)],ink)
 for w,c in [(10,ink),(6,warm),(3,(106,35,27))]:
  shape([(-39,-w),(0,-w),(0,w),(-39,w)],c)
  shape([(0,-w*4),(w+8,-w*5),(w+4,0),(w+8,5*w),(0,4*w)],c)
 dot(x,y,12,ink);dot(x,y,8,warm);dot(x,y,5,hot)
 glow(*sword(134,0),98,(255,65,29),140)
''' +s[b:]
s=s.replace('burst(414+(i-3)*55','burst(380+(i-3)*55')
s=s.replace('for i in range(5):\n   b=a-.174-i*.135','for i in range(5):\n   b=a-.174-i*.135').replace('burst(590,214,b-.12,1,i)','burst(551,214,b-.11,1,i)\n    if b<.073:poly([(400,206),(497,217),(402,222),(437,214)],cream)')
s=s.replace('if t>15:f.blit','if t>15:f.blit').replace('if t>16.27:', '''if t>13.12:
  glow(555,276,110,(130,6,4),v=.42+.12*sin(t*7))
  for i in range(4):
   glow(89+205*i,339,94,(235,70,19),23,v=.47+.14*cos(t*9+i))
 if t>16.27:''')
s=s.replace('if t<17.8:rain()','''if t<15.4:rain()
 if 3<t<9.5:
  a=sin(t*4)
  for x,y in [(481,276),(641,276)]:
   line(x,256,x+a*2,y,ink,2);rect(x-3+a*2,y,7,11,ink);rect(x-2+a*2,y+2,5,7,warm);rect(x+a*2,y+2,1,6,cream);glow(x,y+5,37,(192,93,14),v=.88+.1*sin(t*6))
  glow(516,323,59,(171,69,10),8,.52)
  for i in range(30):
   X=497+(i*19.23+t*5)%131;Y=330-(i*7+t*9)%61
   dot(X,Y,1,mix((64,40,34),(224,164,69),.45+.45*sin(i+t*3)))
''').replace('if 3<t<9.5:', 'if t>=3:')
s=s.replace('if t<13.48:', 'if t<13.48:').replace('u=s(6.89,10.58)','u=s(6.69,10.27)').replace('y-25+bo+18*sin(theta)','y-25+bo+18*sin(theta)')
s=s.replace("return x-101-4*u,lerp(y-33,239,u)+18*s(22.87,24.68),390+119*u-121*s(22.3,24.72)","""if 21.91<=t<23.12:return x-65,y+7,278+46*s(21.91,23.12)
 return x-101-4*u,lerp(y-33,239,u)+18*s(22.87,24.68),390+119*u-121*s(22.3,24.72)""")
s=s.replace('p.transform.scale(f.subsurface(X,Y,w,h),(640,360))','p.transform.scale(f.subsurface(X,Y,w,h),(1280,720))').replace('np.linspace(-1,1,640)','np.linspace(-1,1,1280)').replace('np.linspace(-1,1,360)','np.linspace(-1,1,720)').replace("'640x360'","'1280x720'").replace("p.image.save(frame(round(float(v)*60)),","p.image.save(p.transform.scale(frame(round(float(v)*60)),(640,360)),")
p.write_text(s)

