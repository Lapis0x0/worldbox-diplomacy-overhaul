import sys,os
from PIL import Image
import numpy as np
src="/Users/shizhiyun/Documents/Git/worldbox-diplomacy-overhaul/.art/covers/base/square6/mapmaker_blue_final.png"
o=Image.open(src).convert("RGB").transpose(Image.FLIP_LEFT_RIGHT).crop((0,0,2048,1536)); X0=2736-2048
if sys.argv[1]=="prep":
    c=Image.new("RGB",(2736,1536),(128,128,128)); c.paste(o,(X0,0)); c.save("in.png"); raise SystemExit
o=np.array(o).astype(float); OG=o.mean(2); C="/Users/shizhiyun/Documents/Git/worldbox-diplomacy-overhaul/.art/covers/"
T=Image.open(C+"base/title_layer.png"); T=T.resize((1010,round(T.height*1010/T.width)),Image.LANCZOS); S=Image.new("RGB",(2000,1130))
for i in range(4):
    p=f"w_{i}.png"
    if not os.path.exists(p): continue
    g=np.array(Image.open(p).convert("RGB")).astype(float); GG=g.mean(2); t=OG[40:1496:3,8:208:3]
    e,dx,dy=min((np.abs(GG[40+dy:1496+dy:3,X0+8+dx:X0+208+dx:3]-t).mean(),dx,dy) for dy in range(-16,17) for dx in range(-16,17)); print(i,round(float(e),1),dx,dy)
    s=g[np.clip(np.arange(1536)+dy,0,1535)][:,np.clip(np.arange(2736)+dx,0,2735)]; s=np.clip(s+np.median((o[:,:200]-s[:,X0:X0+200]).reshape(-1,3),0),0,255)
    a=np.clip((56-np.arange(2048))/56,0,1)[None,:,None]; r=s.copy(); r[:,X0:]=o*(1-a)+s[:,X0:]*a
    im=Image.fromarray(r.astype(np.uint8)).crop((6,0,2736,1536)); im.save(f"j_{i}.png"); q=im.copy(); q.paste(T,(88,1536-62-T.height),T); q.resize((1920,1080),Image.LANCZOS).save(f"t_{i}.png"); S.paste(q.resize((994,559),Image.LANCZOS),((i%2)*1004,(i//2)*568))
S.save("view.png")
