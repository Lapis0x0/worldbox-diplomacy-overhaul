"""给方形封面叠上带火漆印的标题：字居中，印章挂在右下角外侧。"""
from PIL import Image
C="/Users/shizhiyun/Documents/Git/worldbox-diplomacy-overhaul/.art/covers/"
im=Image.open(C+"base/square6/mapmaker_blue_final.png").convert("RGB"); t=Image.open(C+"base/title_layer.png").convert("RGBA")
LET,H=1340,543; k=1360/LET; t=t.resize((round(t.width*k),round(t.height*k)),Image.LANCZOS)   # LET、H 为不含印章的字宽与字高
im.paste(t,((2048-1360)//2,2048-150-round(H*k)),t); im.save(C+"base/square6/cover_final.png"); im.resize((512,512),Image.LANCZOS).save(C+"base/square6/cover_512.png",optimize=True)
S=Image.new("RGB",(1340,1010),(27,40,56)); S.paste(im.resize((1000,1000),Image.LANCZOS),(5,5)); S.paste(im.resize((268,268),Image.LANCZOS),(1020,5)); S.paste(im.resize((160,160),Image.LANCZOS),(1020,290)); S.save("ed/fv.png")
