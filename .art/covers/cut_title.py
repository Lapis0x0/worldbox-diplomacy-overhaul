"""把纯绿底（#00FF00）上的标题抠成透明图层，并裁到标题边缘。

usage: python cut_title.py 绿底标题.png 输出.png [--blue R,G,B]

--blue 把字侧的蓝色校到指定值，用于模型重画后蓝色偏暗的情况。
"""
import argparse

import numpy as np
from PIL import Image

ap = argparse.ArgumentParser()
ap.add_argument("src")
ap.add_argument("out")
ap.add_argument("--blue", help="字侧蓝色的目标值，如 9,48,120")
a = ap.parse_args()

px = np.array(Image.open(a.src).convert("RGB")).astype(float)
bg = np.median(px[:20, :20].reshape(-1, 3), 0)
spill = px[..., 1] - np.maximum(px[..., 0], px[..., 2])
full = bg[1] - max(bg[0], bg[2])
if full < 150:
    raise SystemExit(f"底色不是纯绿：{bg}")
alpha = 1 - np.clip((spill - 45) / (full * .8 - 45), 0, 1)
rgb = np.where(alpha[..., None] > .02, (px - (1 - alpha[..., None]) * bg) / np.maximum(alpha[..., None], .02), 0).clip(0, 255)
cap = np.maximum(rgb[..., 0], rgb[..., 2])
rgb[..., 1] = np.where(rgb[..., 1] > cap + 8, cap, rgb[..., 1])  # 去掉边缘残留的绿

if a.blue:
    r, g, b = rgb[..., 0], rgb[..., 1], rgb[..., 2]
    side = (b > 90) & (b > r + 60) & (b > g + 35) & (alpha > .9)
    gain = np.array([float(v) for v in a.blue.split(",")]) / np.maximum(np.median(rgb[side], 0), 8)
    w = np.clip((b - r - 25) / 60, 0, 1)[..., None]
    rgb = rgb * (1 - w) + np.clip(rgb * gain, 0, 255) * w

im = Image.fromarray(np.dstack([rgb, alpha * 255]).astype(np.uint8), "RGBA")
im = im.crop(im.getchannel("A").point(lambda v: 255 * (v > 60)).getbbox())
im.save(a.out)
print(a.out, im.size)
