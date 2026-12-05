#!/usr/bin/env python3
"""Generates linux/lang.json from src/Lang.cs, so both versions share one translation table.

Run after editing translations:  python tools/gen_lang.py
"""
import json
import os
import re

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SRC = os.path.join(ROOT, "src", "Lang.cs")
OUT = os.path.join(ROOT, "linux", "lang.json")

STR = r'"((?:[^"\\]|\\.)*)"'


def unescape(s):
    return s.replace('\\"', '"').replace("\\\\", "\\")


def main():
    with open(SRC, encoding="utf-8") as f:
        text = f.read()
    table = {}
    for m in re.finditer(r'^\s*A\((.*)\);\s*$', text, re.M):
        parts = [unescape(p) for p in re.findall(STR, m.group(1))]
        if len(parts) != 7:
            raise SystemExit("Bad entry (need 7 strings): " + m.group(0))
        table[parts[0]] = parts[1:]
    os.makedirs(os.path.dirname(OUT), exist_ok=True)
    with open(OUT, "w", encoding="utf-8", newline="\n") as f:
        json.dump(table, f, ensure_ascii=False, indent=0, sort_keys=True)
        f.write("\n")
    print("lang.json: %d entries" % len(table))


if __name__ == "__main__":
    main()
