from PIL import Image,ImageDraw,ImageFont
import numpy as np
from skimage.color import rgb2lab,lab2rgb
f=ImageFont.load_default(40); t=Image.open("title_c.png"); W=1340; t=t.resize((W,round(t.height*W/t.width)),Image.LANCZOS)
S=Image.new("RGB",(2000,1000),(27,40,56)); d=ImageDraw.Draw(S)
for i in (0,1):
    L=rgb2lab(np.array(Image.open(f"../cov4/mapmaker_{i}.png").convert("RGB"))/255); a,b=L[...,1],L[...,2]; c=np.hypot(a,b)
    warm=np.clip(b/6,0,1)*np.clip((44-c)/14,0,1)*np.clip((20-a)/8,0,1)   # 纸面、石墙、木头、光柱；红黄国土和人物袍子不动
    for n,k in enumerate((0,.35,.6,.85)):
        M=L.copy(); M[...,2]=b*(1-k*warm)-1.5*k*warm; M[...,1]=a*(1-.8*k*warm); M[...,0]=np.clip(L[...,0]*(1+.06*k*warm),0,100)
        im=Image.fromarray((np.clip(lab2rgb(M),0,1)*255).round().astype(np.uint8)); nm=f"{7+i}"+" ABC"[n].strip()
        if n: im.save(f"wb{i}_{n-1}.png")
        im.paste(t,((2048-W)//2,2048-130-t.height),t); im.save(f"t_{nm}.png"); x,y=n*500,i*500; S.paste(im.resize((494,494),Image.LANCZOS),(x,y)); d.rectangle((x,y,x+26*len(nm)+14,y+46),fill=(0,0,0)); d.text((x+6,y),nm,fill=(255,197,49),font=f)
S.save("wb.png")
