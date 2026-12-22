"""「收回神意」图标：原版 iconStrongMinded 的小人与双弧原样保留，额头印记换成一顶 7 格宽的小皇冠。
皇冠照 iconKings 那顶的形状与配色缩小；原尺寸 10 格宽，放不进内弧，且与 11 格宽的头对不齐。
用法: compose.py 原版图标目录 输出文件"""
import sys
from PIL import Image

src, out = sys.argv[1], sys.argv[2]
SKIN, MARK = (150, 112, 181, 255), (199, 166, 225, 255)
PAL = {"L": (255, 229, 99), "G": (255, 177, 0), "D": (255, 132, 0), "B": (183, 64, 7), "M": (195, 0, 198), "P": (253, 132, 255), "K": (120, 0, 122)}
# 左上角为 (10, 8)
CROWN = [".L.L.G.", ".G.G.D.", "LGLMGDD", "GGPMKGB"]
im = Image.open(f"{src}/iconStrongMinded.png").convert("RGBA")
for y in range(28):
    for x in range(28):
        if im.getpixel((x, y)) == MARK: im.putpixel((x, y), SKIN)
# 皇冠所在的头顶先清空，避免从尖角之间露出
for y in range(8, 10):
    for x in range(10, 17):
        if im.getpixel((x, y)) == SKIN: im.putpixel((x, y), (0, 0, 0, 0))
for j, row in enumerate(CROWN):
    for i, c in enumerate(row):
        if c != ".": im.putpixel((10 + i, 8 + j), PAL[c] + (255,))
im.save(out)
print(im.getbbox())
