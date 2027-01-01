from PIL import Image,ImageDraw,ImageFont
import os
K=["tents","nightcity","harbor","mapmaker","winter","crowns","globe","oak","book","gate"]; f=ImageFont.load_default(40); t=Image.open("title_c.png"); W=1340; t=t.resize((W,round(t.height*W/t.width)),Image.LANCZOS)
S=Image.new("RGB",(2000,2500),(27,40,56)); M=Image.new("RGB",(10*166,2*166),(27,40,56)); d=ImageDraw.Draw(S)
for i in range(20):
    p=f"{K[i//2]}_{i%2}.png"
    if not os.path.exists(p): print("缺",p); continue
    im=Image.open(p).convert("RGB"); im.paste(t,((2048-W)//2,2048-130-t.height),t); im.save("t_"+p); x,y=(i%4)*500,(i//4)*500
    S.paste(im.resize((494,494),Image.LANCZOS),(x,y)); d.rectangle((x,y,x+54,y+46),fill=(0,0,0)); d.text((x+6,y),str(i+1),fill=(255,197,49),font=f); M.paste(im.resize((160,160),Image.LANCZOS),((i%10)*166,(i//10)*166))
S.save("sheet.png"); M.save("mini.png")
