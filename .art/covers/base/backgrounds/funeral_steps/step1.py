from PIL import Image,ImageDraw,ImageFilter
import numpy as np
o=Image.open("funeral_1.png").convert("RGB"); l=Image.open("lay_2.png").convert("RGB"); W,H=o.size
s=Image.new("RGB",(W,H)); s.paste(l,(0,-1)); O,L=np.array(o).astype(float),np.array(s).astype(float)
# 天空色调对齐：取两图都没有旗子和棺材的天空
sky=(slice(20,150),slice(800,2150)); d=np.median((O[sky]-L[sky]).reshape(-1,3),0); print("tone",d)
L=np.clip(L+d,0,255)
m=Image.new("L",(W,H),0); ImageDraw.Draw(m).polygon([(765,130),(1300,130),(1500,60),(W,60),(W,905),(2075,880),(1960,850),(1760,782),(1560,735),(1330,684),(1215,622),(1130,600),(1010,583),(930,572),(860,560),(800,520),(765,480)],fill=255)
m=m.filter(ImageFilter.GaussianBlur(4)); a=np.array(m)[...,None]/255
r=Image.fromarray((O*(1-a)+L*a).astype(np.uint8)); r.save("s1.png"); r.crop((700,60,2176,1000)).save("s1v.png")
