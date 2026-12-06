"""Collect one or two example JSON instances for every component type.

Output: tools/index/component_examples.json  { typeName: [example, ...] }
Example keeps the serialized component dict (with "$type"), so field names and
enum string values can be copied verbatim by the blueprint generator.
"""
import json
import os
import re
import sys
import zipfile

GAME = r"D:/Steam/steamapps/common/Pathfinder Second Adventure"
ZIP = GAME + "/blueprints.zip"
HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "index", "component_examples.json")
WANT_PER_TYPE = 2


def main():
    z = zipfile.ZipFile(ZIP)
    names = [n for n in z.namelist() if n.endswith(".jbp")]
    examples = {}
    for i, n in enumerate(names):
        if i % 40000 == 0:
            print(i, len(examples), flush=True)
        text = z.read(n).decode("utf-8-sig", "replace")
        if '"Components"' not in text:
            continue
        try:
            doc = json.loads(text)
        except Exception:
            continue
        comps = doc.get("Data", {}).get("Components") or []
        if not isinstance(comps, list):
            continue
        for c in comps:
            if not isinstance(c, dict):
                continue
            t = c.get("$type", "")
            name = t.split(", ")[-1] if ", " in t else t
            if not name:
                continue
            bucket = examples.setdefault(name, [])
            if len(bucket) < WANT_PER_TYPE:
                bucket.append(c)
    os.makedirs(os.path.dirname(OUT), exist_ok=True)
    with open(OUT, "w", encoding="utf-8") as f:
        json.dump(examples, f, ensure_ascii=False, indent=1, sort_keys=True)
    print("wrote", OUT, len(examples))


if __name__ == "__main__":
    sys.exit(main())