import sys
from PIL import Image
import numpy as np
def L(p): return np.array(Image.open(p).convert("RGB")).astype(float)
for src,gen,out in zip(sys.argv[1::3],sys.argv[2::3],sys.argv[3::3]):
    o=L(src); g=L(gen); H,W=o.shape[:2]; OG=o.mean(2); GG=g.mean(2)
    def off(x0):  # 边缘一带在新图里的偏移
        t=OG[40:1496:3,x0:x0+200:3]; return min((np.abs(GG[40+dy:1496+dy:3,280+x0+dx:280+x0+200+dx:3]-t).mean(),dx,dy) for dy in range(-14,15) for dx in range(-14,15))
    l,r=off(8),off(W-208); print(out,"左",[round(float(v),1) for v in l],"右",[round(float(v),1) for v in r])
    res=np.zeros((H,2736,3)); res[:,280:280+W]=o; F=56
    for side,(e,dx,dy) in (("l",l),("r",r)):
        s=g[np.clip(np.arange(H)+dy,0,H-1)][:,np.clip(np.arange(2736)+dx,0,2735)]
        z=slice(280,480) if side=="l" else slice(280+W-200,280+W)
        t=np.median((res[:,z]-s[:,z]).reshape(-1,3),0); s=np.clip(s+t,0,255); x=np.arange(2736)
        a=np.clip((280+F-x)/F,0,1) if side=="l" else np.clip((x-(280+W-F))/F,0,1)
        a=a[None,:,None]; res=res*(1-a)+s*a
    Image.fromarray(res.astype(np.uint8)).crop((3,0,2733,1536)).save(out)
