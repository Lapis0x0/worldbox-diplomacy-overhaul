from PIL import Image,ImageFilter
import numpy as np
C="/Users/shizhiyun/Documents/Git/worldbox-diplomacy-overhaul/.art/covers/"
# 标题：去掉火漆印，补回 L 右侧和下方的黑边
t=np.array(Image.open(C+"base/title_layer.png").convert("RGBA")); H,W=t.shape[:2]
rgb=t[...,:3].astype(int); t[380:,1328:]=0; t[560:,1300:]=0
lit=(t[...,3]>128)&(t[...,:3].max(2)>75); lit[:, :1240]=False; lit[:330]=False
ring=np.array(Image.fromarray((lit*255).astype(np.uint8)).filter(ImageFilter.MaxFilter(37)))>0
ink=np.median(rgb[(t[...,3]>250)&(rgb.max(2)<40)],0); fill=ring&(t[...,3]<200); t[fill,:3]=ink; t[fill,3]=255
t=Image.fromarray(t); t=t.crop(t.getbbox()); t.save("title_c2.png"); t.crop((1100,250,t.width,t.height)).resize(((t.width-1100)*3,(t.height-250)*3)).save("ed/tl.png"); print(t.size)
# 新颜料对齐 8 像素一格
o=np.array(Image.open("clean_0.png").convert("RGB")); r=np.array(Image.open("ed/final1.png").convert("RGB")); ch=np.abs(o.astype(int)-r).max(2)>6
b=8; out=r.copy()
for y in range(216,624,b):
    for x in range(736,976,b):
        if ch[y:y+b,x:x+b].mean()>.3 and not (770<=x<850 and 330<=y<430): out[y:y+b,x:x+b]=np.median(r[y:y+b,x:x+b].reshape(-1,3),0)
im=Image.fromarray(out); im.save("ed/final2.png")
T=1360; tt=t.resize((T,round(t.height*T/t.width)),Image.LANCZOS); q=im.copy(); q.paste(tt,((2048-T)//2,2048-128-tt.height),tt); q.save("ed/cover.png"); q.resize((512,512),Image.LANCZOS).save("ed/cover512.png",optimize=True)
S=Image.new("RGB",(1900,1010),(27,40,56)); S.paste(q.resize((1000,1000),Image.LANCZOS),(5,5)); S.paste(im.crop((640,180,1040,640)).resize((540,621),Image.NEAREST),(1015,5)); S.paste(q.crop((1300,1380,1760,1960)).resize((300,378)),(1570,5)); S.paste(q.resize((268,268),Image.LANCZOS),(1015,640)); S.paste(q.resize((160,160),Image.LANCZOS),(1300,640)); S.save("ed/fv.png")
