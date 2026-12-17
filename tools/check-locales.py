#!/usr/bin/env python3
"""Check that every locale in Locales/ matches en.json.

Verifies for each Locales/<lang>.json:
  * the same key set as Locales/en.json (no missing, no extra keys)
  * every $placeholder$ of the English text is kept (order ignored; a
    translation may add its own, e.g. Chinese wording that names the ruler)
  * no empty value where English has text
  * leading/trailing spaces of unit strings are preserved (skipped for the
    space-less CJK locales ch/cz)

Note: vn.json is the Vietnamese locale; the game's language id is `vn`
(NML ships resources/locales/vn.json for the same code).

Usage: python3 tools/check-locales.py
Exit code 1 on any mismatch, printing the offending keys.
"""
import json
import pathlib
import re
import sys

ROOT = pathlib.Path(__file__).resolve().parent.parent
LOCALES = ROOT / "Locales"
PLACEHOLDER = re.compile(r"\$[A-Za-z_][A-Za-z0-9_]*\$")
BASE = "en"
# Locales whose text does not use spaces between words; the leading space of
# unit strings (" cities") would be meaningless there.
SPACELESS = {"ch", "cz"}


def load(lang):
    path = LOCALES / f"{lang}.json"
    try:
        return json.loads(path.read_text(encoding="utf-8"))
    except Exception as exc:  # noqa: BLE001
        sys.exit(f"✗ {path.name}: not valid JSON: {exc}")


def main():
    en = load(BASE)
    ok = True
    langs = sorted(p.stem for p in LOCALES.glob("*.json"))
    for lang in langs:
        if lang == BASE:
            continue
        data = load(lang)
        problems = []
        missing = sorted(set(en) - set(data))
        extra = sorted(set(data) - set(en))
        if missing:
            problems.append(f"missing {len(missing)} keys: {', '.join(missing[:8])}")
        if extra:
            problems.append(f"extra {len(extra)} keys: {', '.join(extra[:8])}")
        for key in sorted(set(en) & set(data)):
            src, dst = str(en[key]), str(data[key])
            lost = sorted(set(PLACEHOLDER.findall(src)) - set(PLACEHOLDER.findall(dst)))
            if lost:
                problems.append(f"placeholder {', '.join(lost)} dropped in {key}: {dst!r}")
            elif src and not dst:
                problems.append(f"empty translation for {key}")
            elif lang not in SPACELESS and (
                src.startswith(" ") != dst.startswith(" ") or src.endswith(" ") != dst.endswith(" ")
            ):
                problems.append(f"leading/trailing space lost in {key}: {src!r} -> {dst!r}")
        if problems:
            ok = False
            print(f"✗ {lang}.json ({len(problems)} problems)")
            for line in problems[:20]:
                print(f"    {line}")
        else:
            print(f"✓ {lang}.json: {len(data)} keys match {BASE}.json")
    print(f"checked {len(langs)} locale files")
    if not ok:
        sys.exit(1)


if __name__ == "__main__":
    main()
