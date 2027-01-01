import sys
from PIL import Image
for src,name in zip(sys.argv[1::2],sys.argv[2::2]):
    a=Image.open(src).convert("RGB"); assert a.size==(2176,1536)
    c=Image.new("RGB",(2736,1536),(128,128,128)); c.paste(a,(280,0)); c.save(name+"_in.png")
