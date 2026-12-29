from PIL import Image,ImageDraw,ImageFont
import os
T=Image.open("/Users/shizhiyun/Documents/Git/worldbox-diplomacy-overhaul/.art/covers/base/title_layer.png"); T=T.resize((1010,round(T.height*1010/T.width)),Image.LANCZOS)
P=[("00_crown","crownfix_0"),("01_funeral","funeral_0"),("02_colossus","colossus_1"),("03_lion_eagle","lion_0"),("04_strings","strings_1"),("05_homage","homage_0"),("06_chest","chest_1"),("07_parliament","parl/j_1"),("08_laurel","laurel_0"),("09_mask","maskfix_0"),("10_child","child_1"),("11_burning_treaty","burning_1"),("12_reflection","reflection_0")]
os.makedirs("out",exist_ok=True); f=ImageFont.load_default(30)
S=Image.new("RGB",(4*498,4*284)); M=Image.new("RGB",(13*150,2*640)); d=ImageDraw.Draw(M)
for i,(n,s) in enumerate(P):
    p=(s if "/" in s else "j_"+s)+".png"
    if not os.path.exists(p): print("缺",p); continue
    im=Image.open(p).convert("RGB")
    for r,x in enumerate((280,280+2176)): 
        c=im.crop((x-180,0,x+180,1536)).resize((148,632),Image.LANCZOS); M.paste(c,(i*150,r*640))
    d.text((i*150+4,2),n[:2],fill=(255,255,0),font=f)
    im.save("out/"+n+"_bg.png"); im=im.resize((2730,1536)); im.paste(T,(88,1536-62-T.height),T); o=im.resize((1920,1080),Image.LANCZOS); o.save("out/"+n+".jpg",quality=93,subsampling=0,optimize=True); S.paste(o.resize((494,278),Image.LANCZOS),((i%4)*498,(i//4)*284))
S.save("final.png"); M.save("seams.png")
