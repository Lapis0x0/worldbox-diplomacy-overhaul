"""画标题比例草图：中文一行、英文一行，英文用高窄粗体。a 为两行等宽（定稿所用），b 为英文更宽更高。输出到本目录。"""
import os
from PIL import Image,ImageDraw,ImageFont
imp=next(p for p in ["/System/Library/Fonts/Supplemental/Impact.ttf","/Library/Fonts/Impact.ttf"] if os.path.exists(p))
cn=next(p for p in ["/System/Library/Fonts/Hiragino Sans GB.ttc","/System/Library/Fonts/STHeiti Medium.ttc"] if os.path.exists(p))
def word(t,f,idx,h,w=None):
    F=ImageFont.truetype(f,400,index=idx); b=F.getbbox(t,stroke_width=8 if f==cn else 0); im=Image.new("L",(b[2]-b[0],b[3]-b[1])); ImageDraw.Draw(im).text((-b[0],-b[1]),t,255,font=F,stroke_width=8 if f==cn else 0); return im.resize((w or round(im.width*h/im.height),h),Image.LANCZOS)
for k,cw,ew,eh in (("a",900,900,120),("b",860,1080,150)):
    c=word("外交大修",cn,1 if "Hiragino" in cn else 0,215,cw); e=word("DIPLOMACY OVERHAUL",imp,0,eh,ew)
    S=Image.new("RGB",(2176,1536),(70,70,80)); y=1536-90-eh-26-215
    for im,yy in ((c,y),(e,y+215+26)):
        m=im.width*(0.5 if im is c else 9.3/18); col=Image.new("RGB",im.size,(255,190,40)); col.paste((240,232,205),(0,0,int(m),im.height)); S.paste(col,(90,yy),im)
    S.save(os.path.join(os.path.dirname(os.path.abspath(__file__)),f"layout_{k}.png"))
