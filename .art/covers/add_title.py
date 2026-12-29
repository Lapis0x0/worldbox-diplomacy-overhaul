"""给横版背景叠上固定的标题图层，每张的位置和大小完全一致。

usage: python add_title.py 输出目录 背景1.png [背景2.png ...]

除成品外，另输出 sheet.png，把所有成品拼在一起供对比。
"""
import os
import sys

from PIL import Image

W, H = 2176, 1536  # 横版主视觉的出图尺寸
TITLE_W, LEFT, BOTTOM = 1010, 88, 62  # 标题宽度、左边距、下边距

if len(sys.argv) < 3:
    raise SystemExit(__doc__)
out, srcs = sys.argv[1], sys.argv[2:]
title = Image.open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "base", "title_layer.png"))
title = title.resize((TITLE_W, round(title.height * TITLE_W / title.width)), Image.LANCZOS)
os.makedirs(out, exist_ok=True)

cols = min(len(srcs), 4)
sheet = Image.new("RGB", (cols * 600, (len(srcs) + cols - 1) // cols * 430))
for i, p in enumerate(srcs):
    im = Image.open(p).convert("RGB")
    if abs(im.width / im.height - W / H) > .01:
        raise SystemExit(f"{p} 比例不是 {W}:{H}，请重新出图，不要拉伸")
    im = im.resize((W, H), Image.LANCZOS)
    im.paste(title, (LEFT, H - BOTTOM - title.height), title)
    im.save(os.path.join(out, "titled_" + os.path.basename(p)))
    sheet.paste(im.resize((594, 419), Image.LANCZOS), (i % cols * 600, i // cols * 430))
sheet.save(os.path.join(out, "sheet.png"))
print(f"{len(srcs)} 张，见 {out}/sheet.png")
