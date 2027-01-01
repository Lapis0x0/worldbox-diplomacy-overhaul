import sys
from PIL import Image
import numpy as np
src=sys.argv[1]; o=np.array(Image.open(src).convert("RGB")).astype(float); H,W=o.shape[:2]
if sys.argv[2]=="prep":
    c=Image.new("RGB",(2736,1536),(128,128,128)); c.paste(Image.open(src).convert("RGB"),(0,0)); c.save("in.png"); raise SystemExit
import os
S=Image.new("RGB",(2000,1130))
for i in range(4):
    p=f"w_{i}.png"
    if not os.path.exists(p): continue
    g=np.array(Image.open(p).convert("RGB")).astype(float); OG,GG=o.mean(2),g.mean(2); x0=W-208; t=OG[40:1496:3,x0:x0+200:3]
    e,dx,dy=min((np.abs(GG[40+dy:1496+dy:3,x0+dx:x0+200+dx:3]-t).mean(),dx,dy) for dy in range(-16,17) for dx in range(-16,17)); print(i,round(float(e),1),dx,dy)
    s=g[np.clip(np.arange(H)+dy,0,H-1)][:,np.clip(np.arange(2736)+dx,0,2735)]; s=np.clip(s+np.median((o[:,W-200:]-s[:,W-200:W]).reshape(-1,3),0),0,255)
    r=s.copy(); a=np.clip((np.arange(W)-(W-56))/56,0,1)[None,:,None]; r[:,:W]=o*(1-a)+s[:,:W]*a
    im=Image.fromarray(r.astype(np.uint8)).crop((0,0,2730,1536)); im.save(f"j_{i}.png"); S.paste(im.resize((994,559),Image.LANCZOS),((i%2)*1004,(i//2)*568))
S.save("view.png")
