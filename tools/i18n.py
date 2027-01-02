#!/usr/bin/env python3
"""其他语言的译文同步。开发时只维护 ch / cz / en，发版前用本工具把其余语言补齐。

用法：
  tools/i18n.py check                 检查译文是否已同步，未同步时返回非零
  tools/i18n.py todo [语言]           输出待翻译条目（JSON）：中文、英文、上次翻译时的英文、现有译文
  tools/i18n.py apply 语言 译文.json   写入译文（{key: 译文}），并删除英文里已不存在的 key

Locales/ 里除 ch / cz / en 以外的语言都归本工具管。tools/i18n/<语言>.json 记录每条译文对应的英文原文，
英文改动后据此判断译文过期；译文不需要变时，用原译文再 apply 一次即可。
"""
import json
import re
import sys
from collections import Counter
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
LOCALES = ROOT / "Locales"
SOURCES = ROOT / "tools" / "i18n"
MAINTAINED = {"ch", "cz", "en"}


def load(path):
    return json.loads(path.read_text(encoding="utf-8")) if path.exists() else {}


def save(path, data):
    path.write_text(json.dumps(data, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")


def placeholders(text):
    return Counter(re.findall(r"\$\w+\$", text))


def pending(en, loc, src):
    return [k for k in en if k not in loc or src.get(k) != en[k]]


def main(args):
    en = load(LOCALES / "en.json")
    langs = sorted(p.stem for p in LOCALES.glob("*.json") if p.stem not in MAINTAINED)
    cmd = args[0] if args else ""

    if cmd == "check" and len(args) == 1:
        ok = True
        for lang in langs:
            loc, src = load(LOCALES / f"{lang}.json"), load(SOURCES / f"{lang}.json")
            todo = pending(en, loc, src)
            extra = [k for k in loc if k not in en]
            broken = [k for k in loc if k in en and k not in todo and placeholders(loc[k]) != placeholders(en[k])]
            if todo or extra or broken:
                ok = False
                print(f"✗ {lang}：待翻译 {len(todo)}，多余 {len(extra)}，占位符不符 {len(broken)}")
                for k in (todo + extra + broken)[:10]:
                    print(f"    {k}")
            else:
                print(f"✓ {lang}：{len(loc)} 条已同步")
        return 0 if ok else 1

    if cmd == "todo" and len(args) <= 2:
        ch = load(LOCALES / "ch.json")
        out = {}
        for lang in args[1:] or langs:
            loc, src = load(LOCALES / f"{lang}.json"), load(SOURCES / f"{lang}.json")
            out[lang] = {
                k: {"ch": ch.get(k), "en": en[k], "old_en": src.get(k), "current": loc.get(k)}
                for k in pending(en, loc, src)
            }
        print(json.dumps(out, ensure_ascii=False, indent=2))
        return 0

    if cmd == "apply" and len(args) == 3:
        lang, new = args[1], load(Path(args[2]))
        if lang in MAINTAINED:
            sys.exit(f"{lang} 由开发时直接维护")
        if not new and not Path(args[2]).exists():
            sys.exit(f"找不到 {args[2]}")
        bad = [f"{k}：英文里没有这个 key" for k in new if k not in en]
        bad += [f"{k}：占位符与英文不符" for k in new if k in en and placeholders(new[k]) != placeholders(en[k])]
        if bad:
            sys.exit("未写入：\n  " + "\n  ".join(bad))
        loc, src = load(LOCALES / f"{lang}.json"), load(SOURCES / f"{lang}.json")
        loc.update(new)
        src.update({k: en[k] for k in new})
        SOURCES.mkdir(exist_ok=True)
        save(LOCALES / f"{lang}.json", {k: loc[k] for k in en if k in loc})
        save(SOURCES / f"{lang}.json", {k: src[k] for k in en if k in src})
        print(f"{lang}：写入 {len(new)} 条，还差 {len(pending(en, loc, src))} 条")
        return 0

    print(__doc__)
    return 2


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
