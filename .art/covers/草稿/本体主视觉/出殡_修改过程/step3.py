from PIL import Image,ImageDraw,ImageFilter
import numpy as np
s=Image.open("s2.png").convert("RGB"); l=Image.open("last_3.png").convert("RGB"); W,H=s.size
g=lambda i:np.array(i.convert("L")).astype(float); A,B=g(s),g(l)
def off(b,R=8):
    x0,y0,x1,y1=b; t=A[y0:y1,x0:x1]; return min((np.abs(B[y0+dy:y1+dy,x0+dx:x1+dx]-t).mean(),dx,dy) for dy in range(-R,R+1) for dx in range(-R,R+1))
o=off((1600,760,1960,960)); print("offset",o); _,dx,dy=o
sh=Image.new("RGB",(W,H)); sh.paste(l,(-dx,-dy)); S,L=np.array(s).astype(float),np.array(sh).astype(float)
t=np.median((S[880:1000,2150:2165]-L[880:1000,2150:2165]).reshape(-1,3),0); print("sky tone",t)
c=np.median((S[900:1000,1700:1790]-L[900:1000,1700:1790]).reshape(-1,3),0); print("crowd tone",c)
w=np.clip((np.arange(W)-1800)/160,0,1)[None,:,None]; L=np.clip(L+c*(1-w)+t*w,0,255)
m=Image.new("L",(W,H),0); ImageDraw.Draw(m).polygon([(1806,900),(1840,880),(1945,872),(2040,866),(2085,880),(2170,880),(W,900),(W,1150),(2080,1112),(1930,1112),(1786,1125),(1786,1062),(1800,1000)],fill=255)
soft=np.array(m.filter(ImageFilter.GaussianBlur(9))).astype(float); 
rng=np.random.default_rng(3); q=m.resize((W//8,H//8),Image.BOX); Q=np.array(q).astype(float)+rng.normal(0,70,(H//8,W//8)); hard=np.array(Image.fromarray(np.where(Q>127,255,0).astype(np.uint8)).resize((W,H),Image.NEAREST)).astype(float)
core=np.array(m.filter(ImageFilter.MinFilter(17)))>0; far=np.array(m.filter(ImageFilter.MaxFilter(17)))==0; hard[core]=255; hard[far]=0
k=np.clip((np.arange(W)-1960)/60,0,1)[None,:]; low=np.clip((np.arange(H)-1085)/20,0,1)[:,None]; k=np.maximum(k,low*(np.arange(W)>1800)[None,:])
a=(hard*(1-k)+soft*k)[...,None]/255
r=Image.fromarray((S*(1-a)+L*a).astype(np.uint8)); 
R=np.array(r).astype(float); src=np.roll(R,92,axis=1); p=Image.new("L",(W,H),0); ImageDraw.Draw(p).ellipse((2036,1088,2122,1166),fill=255); pa=np.array(p.filter(ImageFilter.GaussianBlur(4)))[...,None]/255
sk=np.median(R[1090:1160,2124:2150].reshape(-1,3),0)-np.median(src[1090:1160,2040:2120].reshape(-1,3),0); r=Image.fromarray(np.clip(R*(1-pa)+(src+sk)*pa,0,255).astype(np.uint8)); r.save("s3.png")
V=Image.new("RGB",(1900,1330)); V.paste(r.crop((1100,700,2176,1536)).resize((1000,777),Image.LANCZOS),(0,0)); V.paste(r.crop((1700,820,2176,1260)).resize((890,823),Image.NEAREST),(1005,0)); V.save("s3v.png")
