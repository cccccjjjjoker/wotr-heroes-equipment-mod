"""Build a union of serialized keys per component class, from every native blueprint.

Needed because a 1-2 sample view of a component type cannot tell an unknown field name
from a field that merely kept its default value in those samples.
"""
import json
import os
import zipfile
from collections import defaultdict

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)
ZIP = 'D:/Steam/steamapps/common/Pathfinder Second Adventure/blueprints.zip'


def cls_of(type_string):
    if not isinstance(type_string, str) or ',' not in type_string:
        return None
    return type_string.split(',', 1)[1].strip()


used = set()
bp_dir = os.path.join(ROOT, 'blueprints')
for fname in os.listdir(bp_dir):
    if not fname.endswith('.jbp'):
        continue
    data = json.load(open(os.path.join(bp_dir, fname), encoding='utf-8'))['Data']
    used.add(cls_of(data.get('$type')))
    for comp in data.get('Components', []) or []:
        used.add(cls_of(comp.get('$type')))
used.discard(None)
print('classes used by our blueprints:', len(used))

keys = defaultdict(set)
scanned = 0
with zipfile.ZipFile(ZIP) as z:
    for info in z.infolist():
        if not info.filename.endswith('.jbp'):
            continue
        scanned += 1
        try:
            doc = json.loads(z.read(info))
        except Exception:
            continue
        data = doc.get('Data') or {}
        comps = data.get('Components') or []
        for comp in comps:
            cls = cls_of(comp.get('$type'))
            if cls in used:
                keys[cls].update(comp.keys())
print('blueprints scanned:', scanned)
print('classes with key data:', len(keys))

out = os.path.join(HERE, 'index', 'component_keys.json')
json.dump({k: sorted(v) for k, v in keys.items()}, open(out, 'w', encoding='utf-8'), indent=1)
print('wrote', out)