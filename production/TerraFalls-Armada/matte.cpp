// Integer, straight-alpha video compositing. Camera motion is expressed in picture pixels.
#include <algorithm>
#include <cstdint>
#include <cmath>
using u8=uint8_t;
extern "C" void layer(u8*dst,int W,int H,const u8*src,int sw,int sh,int x,int y,int w,int h,
                      int alpha,int flash,int darkness,int dir,int line){
    const int left=std::max(0,-x),right=std::min(w,W-x);
    const int top=std::max(0,-y),bottom=std::min(h,H-y);
    if(right<=left||bottom<=top||alpha<=0||w<=0||h<=0)return;
    const int64_t dx=(int64_t(sw)<<18)/w;
    for(int j=top;j<bottom;j++){
        const int r=std::min(sh-1,(2*j+1)*sh/(h*2));
        auto p=dst+3*((y+j)*W+x+left);
        const auto row=src+4*r*sw;
        int64_t tx=left*dx+dx/2;
        for(int i=left;i<right;i++,p+=3,tx+=dx){
            int u=int(tx>>18);
            const auto q=row+4*(dir>0?u:sw-u-1);
            if(!q[3])continue;
            int a=(q[3]*alpha+128)>>8;
            if(!flash&&!darkness&&a==255&&line<0){p[0]=q[0];p[1]=q[1];p[2]=q[2];continue;}
            int glint=flash;
            if(line>=0){
                int d=abs(2*(i+x)+(j+y)-line);
                if(d<175)glint+=((175-d)*(175-d)*117)>>15;
            }
            for(int k=0;k<3;k++){
                int l=(q[k]*(256-darkness))>>8;
                if(glint)l+=((255-l)*std::min(256,glint))>>8;
                p[k]=u8((a*l+(255-a)*p[k]+127)/255);
            }
        }
    }
}
extern "C" void shade(u8*dst,int W,int H,const u8*grid,int a){
   for(int k=0;k<W*H;k++,dst+=3){
       int g=256-((grid[k]*a)>>8);
       dst[0]=dst[0]*g>>8;dst[1]=dst[1]*g>>8;dst[2]=dst[2]*g>>8;
   }
}
extern "C" void glow(u8*dst,int W,int H,int cx,int cy,int rx,int ry,int b,int g,int r){
   if(rx<1||ry<1)return;
   int x0=std::max(0,cx-rx),x1=std::min(W,cx+rx);
   if(x1<=x0)return;
   float xS=1.f/(rx*rx),yS=1.f/(ry*ry);
   for(int y=std::max(0,cy-ry);y<std::min(H,cy+ry);y++){
       u8*p=dst+3*(W*y+x0);
       float dy=1-(y-cy)*(y-cy)*yS;
       for(int x=x0;x<x1;x++,p+=3){
           float a=dy-(x-cx)*(x-cx)*xS;
           if(a<=0)continue;
           a*=a; a*=a;
           p[0]=std::min(255,p[0]+int(a*b+.5f));
           p[1]=std::min(255,p[1]+int(a*g+.5f));
           p[2]=std::min(255,p[2]+int(a*r+.5f));
       }
   }
}
