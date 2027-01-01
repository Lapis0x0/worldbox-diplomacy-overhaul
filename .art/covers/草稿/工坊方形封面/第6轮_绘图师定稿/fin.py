from PIL import Image,ImageDraw,ImageFilter
import numpy as np
from skimage.color import rgb2lab,lab2rgb
o=Image.open("clean_0.png").convert("RGB"); e=Image.open("ed/f1_1.png").convert("RGB"); O=np.array(o).astype(float)
g=lambda i:np.array(i.convert("L")).astype(float); A,B=g(o),g(e); x0,y0,x1,y1=560,340,1200,1000
off=min((np.abs(B[y0+dy:y1+dy,x0+dx:x1+dx]-A[y0:y1,x0:x1]).mean(),dx,dy) for dy in range(-8,9) for dx in range(-8,9)); print(off); _,dx,dy=off
sh=Image.new("RGB",o.size); sh.paste(e,(-dx,-dy)); E=np.array(sh).astype(float); L=rgb2lab(E/255); OL=rgb2lab(O/255)
Y,X=np.mgrid[:2048,:2048]; box=(X>740)&(X<965)&(Y>225)&(Y<610)
new=box&(L[...,2]<-12)&(OL[...,1]>14)          # 原来是红、现在是蓝
m=Image.fromarray((new*255).astype(np.uint8)).filter(ImageFilter.MaxFilter(17)).filter(ImageFilter.MinFilter(9)); M=np.array(m)/255*box
br=(X>770)&(X<850)&(Y>340)&(Y<420); M=np.maximum(M,br*1.0)
wet=(L[...,2]<-12)&(L[...,1]>-40); T=L.copy(); T[...,1]=np.where(wet,L[...,1]*.55+(-1)*.45+1,L[...,1]); T[...,2]=np.where(wet,L[...,2]*.7-34*.3,L[...,2]); T[...,0]=np.where(wet,L[...,0]*.75+58*.25,L[...,0])
C=np.clip(lab2rgb(T),0,1)*255; f=np.array(Image.fromarray((M*255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(1.5)))[...,None]/255
r=Image.fromarray((O*(1-f)+C*f).round().astype(np.uint8)); r.save("ed/final1.png")
t=Image.open("title_c.png"); W=1340; t=t.resize((W,round(t.height*W/t.width)),Image.LANCZOS); q=r.copy(); q.paste(t,((2048-W)//2,2048-130-t.height),t); q.save("ed/final1_t.png")
S=Image.new("RGB",(1900,1010),(27,40,56)); S.paste(q.resize((1000,1000),Image.LANCZOS),(5,5)); S.paste(r.crop((520,180,1220,880)).resize((620,620),Image.NEAREST),(1015,5)); S.paste(q.resize((268,268),Image.LANCZOS),(1015,640)); S.paste(q.resize((160,160),Image.LANCZOS),(1300,640)); S.save("ed/fv.png")
