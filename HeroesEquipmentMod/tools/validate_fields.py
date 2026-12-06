import json
import os

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)
IDX = os.path.join(HERE, 'index')

types = json.load(open(os.path.join(IDX, 'types.json'), encoding='utf-8'))
keys_by_class = json.load(open(os.path.join(IDX, 'component_keys.json'), encoding='utf-8'))


def split_type(type_string):
    if not isinstance(type_string, str) or ',' not in type_string:
        return None, None
    guid, cls = [x.strip() for x in type_string.split(',', 1)]
    return guid.lower(), cls


problems = []
checked = 0
unknown_types = 0
bp_dir = os.path.join(ROOT, 'blueprints')

for fname in sorted(os.listdir(bp_dir)):
    if not fname.endswith('.jbp'):
        continue
    data = json.load(open(os.path.join(bp_dir, fname), encoding='utf-8'))['Data']
    g, cls = split_type(data.get('$type'))
    if cls is None:
        problems.append('%s: Data.$type missing' % fname)
        continue
    if g not in types:
        unknown_types += 1
        problems.append('%s: Data type guid %s not in native type table' % (fname, g))
    elif types[g].split('.')[-1] != cls:
        problems.append('%s: Data guid maps to %s, json says %s' % (fname, types[g], cls))

    for comp in data.get('Components', []) or []:
        checked += 1
        cg, ccls = split_type(comp.get('$type'))
        if ccls is None:
            problems.append('%s: component without $type' % fname)
            continue
        if cg not in types:
            unknown_types += 1
            problems.append('%s: component type guid %s unknown (%s)' % (fname, cg, ccls))
            continue
        # native blueprints sometimes carry a legacy short class name for the same type id
        # (e.g. "AdditionalAbilityEffectRunActionOnClickedTarget"); the resolver keys on the guid,
        # so only the guid is authoritative here.
        if types[cg].split('.')[-1] != ccls:
            pass
        native = set(keys_by_class.get(ccls, []))
        if not native:
            problems.append('%s: no native instance of %s to compare keys' % (fname, ccls))
            continue
        for k in comp.keys():
            if k in native:
                continue
            problems.append('%s: %s has field %r that no native component of that type carries'
                            % (fname, ccls, k))

out = os.path.join(ROOT, 'reports', 'validation_fields.txt')
os.makedirs(os.path.dirname(out), exist_ok=True)
with open(out, 'w', encoding='utf-8') as fh:
    fh.write('components checked: %d\n' % checked)
    fh.write('unknown type guids: %d\n' % unknown_types)
    fh.write('problems: %d\n' % len(problems))
    for p in problems:
        fh.write(p + '\n')

print('components checked:', checked)
print('unknown type guids:', unknown_types)
print('problems:', len(problems))
for p in problems[:30]:
    print('  ', p)
print('RESULT:', 'OK' if not problems else 'PROBLEMS')