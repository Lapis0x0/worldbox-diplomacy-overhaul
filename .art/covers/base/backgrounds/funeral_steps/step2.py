from PIL import Image,ImageDraw,ImageFilter
import numpy as np
s=Image.open("s1.png").convert("RGB"); W,H=s.size; b=Image.open("last_5.png").convert("RGB"); n=Image.new("RGB",(W,H)); n.paste(b,(1,-2)); n.paste(s.crop((0,H-2,W,H)),(0,H-2)); n.paste(b.crop((0,H-1,W,H)).resize((W,2)),(1,H-2))
S,L=np.array(s).astype(float),np.array(n).astype(float)
ref=(slice(300,560),slice(2060,2170)); t=np.median((S[ref]-L[ref]).reshape(-1,3),0); print("tone",t); L=np.clip(L+t,0,255)
diff=np.abs(S-L).mean(2); dm=Image.fromarray(np.clip(diff*4,0,255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(9)); big=np.array(dm)>62
reg=Image.new("L",(W,H),0); ImageDraw.Draw(reg).polygon([(1240,H),(1240,1010),(1640,1026),(1780,1059),(1850,1077),(1905,1096),(1935,1094),(1975,1086),(2030,1080),(2030,1050),(W,1050),(W,H)],fill=255)
m=Image.fromarray(np.where(big&(np.array(reg)>0),255,0).astype(np.uint8)).filter(ImageFilter.MaxFilter(15)).filter(ImageFilter.MinFilter(9))
# 断口右侧全部用新画面
d=ImageDraw.Draw(m); d.polygon([(1450,1190),(1690,1190),(1690,1420),(1450,1420)],fill=255); d.polygon([(1780,1059),(1850,1077),(1905,1096),(1935,1098),(1975,1088),(2030,1080),(2030,1050),(W,1050),(W,H),(1700,H),(1700,1150)],fill=255)
m=Image.fromarray(np.minimum(np.array(m),np.array(reg)))
d=ImageDraw.Draw(m); d.polygon([(2028,1052),(2062,1060),(2112,1088),(2112,1128),(2098,1138),(2076,1140),(2074,1152),(2062,1140),(2046,1124),(2032,1096)],fill=0)
m.save("m.png"); a=np.array(m.filter(ImageFilter.GaussianBlur(1.5)))[...,None]/255
r=Image.fromarray((S*(1-a)+L*a).astype(np.uint8))
# 坠落的两人调到 4 像素一格
def coarse(im,b=4):
    w,h=im.size; q=im.resize((w//b,h//b),Image.BOX).filter(ImageFilter.UnsharpMask(1,80,0)); return q.resize((w,h),Image.NEAREST)
for bx in ((1648,1200,1880,1500),(1896,1172,2136,1428)):
    r.paste(coarse(r.crop(bx)),bx[:2])
r.save("s2.png")
V=Image.new("RGB",(1900,1250)); V.paste(r.crop((1100,800,2176,1536)).resize((1240,848),Image.LANCZOS),(0,0)); V.paste(m.convert("RGB").resize((600,424)),(1260,0)); V.paste(r.crop((1880,850,2176,1250)).resize((592,800),Image.NEAREST),(1260,440)); V.save("s2v.png")
