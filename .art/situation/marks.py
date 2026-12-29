"""合成局势标记开关的图标：原版密谋标记开关的草地与小人，去掉信封，局势图标中的闪电落在两人之间。
用法: marks.py 原版iconPlotsToggle.png vd_situation.png 输出.png"""
import sys
from PIL import Image

base, sit = (Image.open(p).convert('RGBA') for p in sys.argv[1:3])
o, s = base.load(), sit.load()
GRASS, LIGHT, SHADE = (101, 161, 63, 255), (134, 188, 78, 255), (78, 132, 44, 255)
# 擦去信封与投影（y 11 以上整行，y 12–15 的密谋印章），草地沿菱形边缘补齐
for y in range(0, 12):
    for x in range(28): o[x, y] = (0, 0, 0, 0)
for y, x0, x1 in ((9, 13, 14), (10, 11, 16), (11, 9, 18), (12, 7, 20)):
    for x in range(x0, x1 + 1):
        if y < 12: o[x, y] = GRASS
o[17, 12] = LIGHT
for y in range(12, 16):
    for x in range(12, 16): o[x, y] = GRASS
for x in (13, 14): o[x, 17] = SHADE
# 左侧小人改为红衣，对应局势图标的红蓝双方
for y in range(28):
    for x in range(14):
        r, g, b, a = o[x, y]
        if a and b > 140 and r < 60: o[x, y] = (214, 58, 40, 255) if b > 180 else (150, 39, 32, 255)
bolt = [(x, y, s[x, y]) for y in range(8, 24) for x in range(11, 20)
        if s[x, y][3] and s[x, y][0] > 245 and s[x, y][1] > 140 and s[x, y][2] < 95]
tip = max(bolt, key=lambda p: p[1])
dx, dy = 14 - tip[0], 16 - tip[1]
for x, y, _ in bolt: o[x + dx + 1, y + dy + 1] = (0, 0, 0, 255)
for x, y, c in bolt: o[x + dx, y + dy] = c
base.save(sys.argv[3])
