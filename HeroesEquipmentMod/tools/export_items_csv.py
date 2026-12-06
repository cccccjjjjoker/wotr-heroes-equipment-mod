"""Export the shipped item list as CSV for human acceptance review."""
import csv
import json
import os

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
WS = os.path.abspath(os.path.join(ROOT, '..', '..'))
with open(os.path.join(ROOT, 'Info.json'), encoding='utf-8-sig') as _info_fh:
    _VERSION = json.load(_info_fh)['Version']
OUT = os.path.join(WS, 'outputs', f'HeroesEquipmentMod-{_VERSION}-items.csv')

manifest = json.load(open(os.path.join(ROOT, 'data', 'manifest.json'), encoding='utf-8'))
items = manifest['items'] if isinstance(manifest, dict) else manifest

CHAPTER = {
    'PrologueVendor': '序章',
    'C1Barkeep': '第一章', 'C1Jorum': '第一章',
    'C2Wilcer': '第二章', 'C2Scroll': '第二章',
    'C3Arsinoe': '第三章', 'C3Exotic': '第三章',
}
SHOP_CN = {
    'PrologueVendor': '地底村落·黛拉',
    'C1Barkeep': '守护者之心·格米尔·霍克斯',
    'C1Jorum': '守护者之心·乔兰·卫恒',
    'C2Wilcer': '十字军营地·怀尔瑟·格阿姆斯',
    'C2Scroll': '十字军营地·拉西姆斯/凯多',
    'C3Arsinoe': '眷泽城神殿·阿尔西诺伊',
    'C3Exotic': '眷泽城·异种武器商',
}

BP_DIR = os.path.join(ROOT, 'blueprints')
ALL = json.load(open(os.path.join(ROOT, 'tools', 'index', 'all_guids.json'), encoding='utf-8'))


def weapon_type_name(item_guid):
    for name in os.listdir(BP_DIR):
        if name.endswith(item_guid + '.jbp'):
            bp = json.load(open(os.path.join(BP_DIR, name), encoding='utf-8'))
            ref = (bp['Data'].get('m_Type') or '').replace('!bp_', '')
            if not ref:
                return 'cloak/other'
            path = ALL.get(ref, '')
            return os.path.basename(path).replace('.jbp', '')
    return ''


rows = []
for it in sorted(items, key=lambda i: (list(CHAPTER).index(i['shop']), i['slug'])):
    tiers = it['tiers']
    res = it.get('resonance') or {}
    rows.append({
        'slug': it['slug'],
        'guid': it['guid'],
        'chinese_name': it['cn'],
        'english_name': it['en'],
        'kind': it['kind'],
        'weapon_type': weapon_type_name(it['guid']),
        'chapter': CHAPTER[it['shop']],
        'vendor': SHOP_CN[it['shop']],
        'vendor_table': it['shop'],
        'stock': it['stock'],
        'cost_gp': it['cost'],
        'tier_levels': '/'.join(str(t['level']) for t in tiers) if tiers else 'static',
        'tier_features': '/'.join(t['feature'] for t in tiers) if tiers else (it['static']['feature'] if it.get('static') else ''),
        'staff_actives': (sum(len(t.get('abilities') or []) for t in tiers)
                          + (1 if it.get('disjunction') else 0)) if tiers
                         else len((it.get('static') or {}).get('abilities') or []),
        'resonance_kind': res.get('kind', ''),
        'resonance_path': res.get('path', ''),
    })

os.makedirs(os.path.dirname(OUT), exist_ok=True)
with open(OUT, 'w', encoding='utf-8-sig', newline='') as f:
    w = csv.DictWriter(f, fieldnames=list(rows[0].keys()))
    w.writeheader()
    w.writerows(rows)
print('csv:', OUT, len(rows), 'rows')