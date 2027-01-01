"""给横版背景叠上固定的标题图层，位置和大小按图高等比缩放。

usage: python add_title.py 输出目录 背景1.png [背景2.png ...]

除成品外，另输出 sheet.png，把所有成品拼在一起供对比。
"""
import os
import sys

from PIL import Image

BASE_H = 1536  # 下列数值对应的图高
TITLE_W, LEFT, BOTTOM = 1010, 88, 62  # 标题宽度、左边距、下边距

if len(sys.argv) < 3:
    raise SystemExit(__doc__)
out, srcs = sys.argv[1], sys.argv[2:]
title = Image.open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "base", "title_layer.png"))
os.makedirs(out, exist_ok=True)

cols = min(len(srcs), 4)
sheet = Image.new("RGB", (cols * 600, (len(srcs) + cols - 1) // cols * 430))
for i, p in enumerate(srcs):
    im = Image.open(p).convert("RGB")
    k = im.height / BASE_H
    w = round(TITLE_W * k)
    t = title.resize((w, round(title.height * w / title.width)), Image.LANCZOS)
    im.paste(t, (round(LEFT * k), im.height - round(BOTTOM * k) - t.height), t)
    im.save(os.path.join(out, "titled_" + os.path.basename(p)))
    im.thumbnail((594, 424), Image.LANCZOS)
    sheet.paste(im, (i % cols * 600, i // cols * 430))
sheet.save(os.path.join(out, "sheet.png"))
print(f"{len(srcs)} 张，见 {out}/sheet.png")
