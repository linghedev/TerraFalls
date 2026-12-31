"""Frame-locked review from either input or encoded output."""
from source import *
SHORT=VIDEO/'TerraFalls-Rally-1080p-Cover.mp4'
LONG=VIDEO/'TerraFalls-Original-Fixed-1080p-Cover.mp4'
def still(path,t,w=1920,h=None):
    if h==None:h=round(w*9/16)
    d=sp.check_output([FF,'-v','error','-nostdin','-threads','3','-ss',f'{t:.7f}','-i',str(path),
            '-an','-frames:v','1','-filter_threads','2','-vf',f'scale={w}:{h}:in_color_matrix=bt709:flags=area,format=bgr24','-f','rawvideo','-'])
    return np.frombuffer(d,dtype=np.uint8).reshape(h,w,3).copy()
def contact(path,ts,cols=4,w=336,dest='footage',modify=None):
    from concurrent.futures import ThreadPoolExecutor
    def single(t):
        if modify:
            q=modify(still(path,t),t)
            q=cv2.resize(q,(w,round(w*9/16)),interpolation=cv2.INTER_AREA)
        else:q=still(path,t,w)
        cv2.putText(q,str(t),(4,14),cv2.FONT_HERSHEY_SIMPLEX,.414,(0,0,0),3,cv2.LINE_AA)
        cv2.putText(q,str(t),(4,14),cv2.FONT_HERSHEY_SIMPLEX,.414,(252,241,200),1,cv2.LINE_AA)
        return q
    with ThreadPoolExecutor(4)as pool:ls=list(pool.map(single,ts))
    while len(ls)%cols:ls.append(np.zeros_like(ls[0]))
    a=np.vstack([np.hstack(ls[i:i+cols])for i in range(0,len(ls),cols)])
    snap(a,CHECK/(dest+'.png'))
if __name__=='__main__':
    contact(LONG,[4.8,7.5,12.7,18.9,27.6,37.7,43.55,49.84,59.8,69.1,71.35,73.19,81,83.3,85,90,93,96.2,101,106,109,111,115.4,118.4,120,121.5,123.5,129.3,134.5,141,148.2,154,160,163.14,166,170.4],6,256)

