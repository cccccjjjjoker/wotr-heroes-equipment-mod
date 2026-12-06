"""Scan the game's blueprints.zip once and build reusable indexes.

Outputs (tools/index/):
  types.json      type-guid -> short type name (from "$type": "<guid>, <name>")
  items.json      blueprint guid -> {name, path, type, cost, slot} for BlueprintItem* blueprints
  enchant.json    blueprint guid -> {name, path, type} for *Enchantment blueprints
  features.json   blueprint guid -> {name, path, type} for Feature/Buff/Ability blueprints
  components.json type name -> count of component instances seen
"""
import json
import os
import re
import sys
import zipfile

GAME = r"D:/Steam/steamapps/common/Pathfinder Second Adventure"
ZIP = GAME + "/blueprints.zip"
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "index")

TYPE_RE = re.compile(r'"\$type"\s*:\s*"([0-9a-f]{32}),\s*([^"]+)"')


def main():
    os.makedirs(OUT, exist_ok=True)
    types = {}
    comp_counts = {}
    items = {}
    enchant = {}
    features = {}
    z = zipfile.ZipFile(ZIP)
    names = [n for n in z.namelist() if n.endswith(".jbp")]
    total = len(names)
    for i, name in enumerate(names):
        if i % 20000 == 0:
            print(f"{i}/{total}", flush=True)
        raw = z.read(name)
        try:
            text = raw.decode("utf-8-sig")
        except UnicodeDecodeError:
            continue
        m = TYPE_RE.search(text)
        if not m:
            continue
        tguid, tname = m.group(1), m.group(2)
        types[tguid] = tname
        for cg, cn in TYPE_RE.findall(text):
            types.setdefault(cg, cn)
            comp_counts[cn] = comp_counts.get(cn, 0) + 1
        base = os.path.basename(name)[:-4]
        # asset id
        am = re.search(r'"AssetId"\s*:\s*"([0-9a-f]{32})"', text)
        if not am:
            continue
        guid = am.group(1)
        rec = {"name": base, "path": name, "type": tname}
        if tname.startswith("BlueprintItem"):
            cm = re.search(r'"m_Cost"\s*:\s*(-?\d+)', text)
            rec["cost"] = int(cm.group(1)) if cm else None
            items[guid] = rec
        elif tname.endswith("Enchantment"):
            enchant[guid] = rec
        elif tname.endswith(("Feature", "Buff", "Ability")):
            features[guid] = rec

    def dump(fn, obj):
        p = os.path.join(OUT, fn)
        with open(p, "w", encoding="utf-8") as f:
            json.dump(obj, f, ensure_ascii=False, indent=1, sort_keys=True)
        print("wrote", p, len(obj))

    dump("types.json", types)
    dump("items.json", items)
    dump("enchant.json", enchant)
    dump("features.json", features)
    dump("components.json", comp_counts)


if __name__ == "__main__":
    sys.exit(main())