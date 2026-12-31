import cv2,numpy as np,sys,pathlib
f=cv2.VideoCapture(sys.argv[1]);fps=f.get(cv2.CAP_PROP_FPS)
ts=[float(i) for i in sys.argv[3:]] if len(sys.argv)>3 else np.arange(.5,96,1)
w,h=416,234
imgs=[]
for j,t in enumerate(ts):
 idx=round(t*fps)
 if int(f.get(1))>idx or int(f.get(1))+120<idx:f.set(1,idx)
 else:
  while f.get(1)<idx:f.grab()
 ret,im=f.read()
 if not ret:raise RuntimeError(t)
 im=cv2.resize(im,(w,h),interpolation=cv2.INTER_AREA)
 cv2.putText(im,"%.2f"%t,(5,15),0,.42,(0,0,0),3,cv2.LINE_AA);cv2.putText(im,"%.2f"%t,(5,15),0,.42,(203,251,255),1,cv2.LINE_AA)
 imgs.append(im)
 if len(imgs)==12 or j==len(ts)-1:
  while len(imgs)%3:imgs.append(np.zeros_like(imgs[0]))
  cv2.imwrite("review/"+sys.argv[2]+str(j//12)+".jpg",np.vstack([np.hstack(imgs[i:i+3]) for i in range(0,len(imgs),3)]),[cv2.IMWRITE_JPEG_QUALITY,93])
  imgs=[]
