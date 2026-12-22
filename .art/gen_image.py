"""用 GPT Image 2.6 生成图标草图（OpenAI 兼容接口）。

usage:
  python gen_image.py --prompt p.txt --out fig2_v1 [--refs style1.jpg draft.png ...] [--size 2048x2048]
                      [--quality high] [--tier sunburst|flare] [--n 2]

  给出 --refs 时走编辑接口（风格参考图，或待修改的草图），否则按文字生成。
输出 <out>.png；n > 1 时为 <out>_0.png、<out>_1.png ...

接口地址与 key 取自 ~/.env 的 IMAGE_API_BASE、IMAGE_API_KEY，不打印。接口同步返回，高画质大图每张约 5–8 分钟，n 张并行请求。
"""
import argparse
import base64
import os
import sys
import time
from concurrent.futures import ThreadPoolExecutor

import requests
from dotenv import load_dotenv

load_dotenv(os.path.expanduser("~/.env"))
H = {"Authorization": f"Bearer {os.environ['IMAGE_API_KEY']}"}
BASE = os.environ["IMAGE_API_BASE"].rstrip("/") + "/images"

ap = argparse.ArgumentParser()
ap.add_argument("--prompt", required=True, help="提示词文件")
ap.add_argument("--out", required=True, help="输出路径前缀")
ap.add_argument("--refs", nargs="*", default=[])
ap.add_argument("--size", default="2048x2048")
ap.add_argument("--quality", default="high", help="low | medium | high")
ap.add_argument("--tier", default="sunburst", help="sunburst（较大）| flare")
ap.add_argument("--version", default="2.6", help="GPT Image 版本，如 2.6、2.5")
ap.add_argument("--n", type=int, default=2)
a = ap.parse_args()

body = {"model": f"gpt-image-{a.version}-{a.tier}", "prompt": open(a.prompt).read(), "size": a.size, "quality": a.quality, "n": 1}


def one(i):
    t0 = time.time()
    if a.refs:
        files = []
        for p in a.refs:
            mime = "image/jpeg" if p.lower().endswith((".jpg", ".jpeg")) else "image/png"
            files.append(("image[]", (os.path.basename(p), open(p, "rb").read(), mime)))
        r = requests.post(f"{BASE}/edits", headers=H, data={k: str(v) for k, v in body.items()}, files=files, timeout=900)
    else:
        r = requests.post(f"{BASE}/generations", headers=H, json=body, timeout=900)
    if r.status_code != 200:
        return f"failed: {r.status_code} {r.text[:500]}"
    d = r.json()["data"][0]
    png = base64.b64decode(d["b64_json"]) if d.get("b64_json") else requests.get(d["url"], timeout=120).content
    fn = f"{a.out}_{i}.png" if a.n > 1 else f"{a.out}.png"
    open(fn, "wb").write(png)
    print(f"saved {fn} ({int(time.time() - t0)} s)", flush=True)


with ThreadPoolExecutor(a.n) as pool:
    errors = [e for e in pool.map(one, range(a.n)) if e]
if errors:
    sys.exit("\n".join(errors))
