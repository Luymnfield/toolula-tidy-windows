#!/usr/bin/env python3
"""把翻译交来的 tr_<语言>.json 合并进 translations.json (合并后删掉 tr_ 文件)"""
import json, pathlib
HERE = pathlib.Path(__file__).resolve().parent
LANGS = ["en", "zh-Hant", "ja", "ko", "de", "fr", "es", "pt", "ru"]
table = json.loads((HERE / "translations.json").read_text(encoding="utf-8"))
for lang in LANGS:
    f = HERE / f"tr_{lang}.json"
    if not f.exists():
        continue
    for k, v in json.loads(f.read_text(encoding="utf-8")).items():
        table.setdefault(k, {})[lang] = v
    f.unlink()
    print("merged", f.name)
(HERE / "translations.json").write_text(json.dumps(dict(sorted(table.items())), ensure_ascii=False, indent=1) + "\n", encoding="utf-8")
