"""Compile the unified content trees into the runtime layout. No game writes."""
from pathlib import Path
import hashlib
import json
import re
import zipfile

ROOTS = (Path('HeroesEquipmentMod'), Path('HeroesEquipmentExpansion'))
CHAIN = '4d9340136b3a5e10840d90ae968f2898'
BAN = '\u547d\u5323'


def check(ok, reason):
    if not ok:
        raise ValueError(reason)


def read(path):
    return Path(path).read_text(encoding='utf-8-sig')


def load(path):
    return json.loads(read(path))


def walk(obj):
    yield obj
    if isinstance(obj, dict):
        for v in obj.values():
            yield from walk(v)
    if isinstance(obj, list):
        for v in obj:
            yield from walk(v)


def encode(obj):
    return (json.dumps(obj, ensure_ascii=False, indent=1) + '\n').encode('utf-8')


def generate(files, game):
    contract = load('tests/contracts.json')
    cfg = load(ROOTS[0] / 'data/resonance.json')
    all_bp, loc, gear = {}, {}, {}
    trees = []
    for root, prefix in zip(ROOTS, ('', 'Expansion/')):
        data = root / 'data'
        manifest = load(data / 'manifest.json')
        rows = load(data / 'localization.json')
        trees.append((root, prefix, manifest, rows))
        for x in rows['LocalizedStrings']:
            check(x['Key'] and x['Key'] not in loc, x['SimpleName'])
            loc[x['Key']] = x
        names = []
        for path in sorted((root / 'blueprints').glob('*.jbp')):
            obj = load(path)
            uid = obj['AssetId']
            check(uid not in all_bp and uid in path.name, path)
            all_bp[uid] = obj['Data']
            files[prefix + 'blueprints/' + path.name] = encode(obj)
            names.append(path.name)
        files[prefix + 'data/blueprints.lst'] = ('\n'.join(names) + '\n').encode()
        items = manifest['items']
        check(len(items) == manifest['items_count'], root)
        vendors = []
        for item in items:
            uid = item['guid']
            check(contract['items'][item['slug']] == uid and uid not in gear, item['slug'])
            gear[uid] = item
            vendors.append(dict(table=item['shop'], item=uid, count=item['stock'],
                                cost=item['cost'], name=item['name']))
        files[prefix + 'data/vendors.json'] = encode(vendors)
        files[prefix + 'data/manifest.json'] = encode(manifest)

    check(len(gear) == 86 and set(gear) == {x['id'] for x in cfg['items']}, 'item ID drift')
    digest = hashlib.sha256('\n'.join(sorted(all_bp)).encode()).hexdigest()
    check(digest == contract['asset_ids_sha256'], 'existing blueprint ID changed')
    check(sorted(cfg['legacy']) == contract['legacy'], 'legacy drift')
    check(len(cfg['sets']) == len(cfg['setsEn']) == 7, 'sets')
    for t in cfg['tiers']:
        key = str(t['s']) + '/' + str(t['need'])
        check(contract['tiers'][key] == t['id'], key)
        feature = all_bp[t['id']]
        title = loc[feature['m_DisplayName']['m_Key']]
        desc = loc[feature['m_Description']['m_Key']]
        title['zhCN'] = f"{cfg['sets'][t['s']]} · {t['title']}（{t['need']}点）"
        title['enGB'] = f"{cfg['setsEn'][t['s']]} · {t['titleEn']} ({t['need']} points)"
        desc['zhCN'], desc['enGB'] = t['desc'], t['descEn']
        if t['id'] == CHAIN:
            check(desc['Key'] == '8bd66c97-b3de-52e5-aa1e-6a684e33dbd3', key)
            check(t['desc'].startswith(t['baseZh'] + '\n冥法连咏') and
                  t['descEn'].startswith(t['baseEn'] + '\nNecromantic Chain Casting'), key)
    for root, prefix, manifest, rows in trees:
        files[prefix + 'data/localization.json'] = encode(rows)
        validate_mechanics(root, manifest, contract, all_bp)
    files['data/resonance.json'] = encode(cfg)

    refs = {v[4:] for v in walk(all_bp) if isinstance(v, str) and v.startswith('!bp_')}
    missing = refs - all_bp.keys() - contract['vanilla'].keys()
    check(not missing, ('missing blueprints', sorted(missing)))
    with zipfile.ZipFile(game / 'blueprints.zip') as vanilla:
        lich = json.loads(vanilla.read("Mythic/Lich/LichMythicSpelllist.jbp"))["Data"]
        exclusive = {s[4:] for level in lich["SpellsByLevel"] for s in level["m_Spells"]
                     if s.startswith("!bp_")}
        # This shared cleric spell is also on the original mythic spell list.
        exclusive.discard("03944622fbe04824684ec29ff2cec6a7")
        source = read("src/ChainCasting.cs")
        check(set(re.findall(r'BlueprintGuid\.Parse\("([a-f0-9]{32})"\)', source)) == exclusive,
              "exclusive lich spell list changed")
        for uid, name in contract['vanilla'].items():
            check(json.loads(vanilla.read(name))['AssetId'] == uid, name)
    keys = {v['m_Key'] for v in walk(all_bp) if isinstance(v, dict) and v.get('m_Key')}
    for lang in ('zhCN', 'enGB'):
        missing = keys - loc.keys()
        if missing:
            lang_file = game / 'Wrath_Data/StreamingAssets/Localization' / (lang + '.json')
            missing -= load(lang_file)['strings'].keys()
            check(not missing, (lang, missing))
    validate_text(all_bp, loc, gear)
    print('Verified 356 mechanics, 86 equipment IDs, 1469 blueprint IDs and both locales.')


def validate_mechanics(root, manifest, contract, bp):
    defs = contract[root.name]
    mechanics = manifest['mechanics']
    check(len(mechanics) == (299 if root == ROOTS[0] else 57), root)
    check(set(defs) == {x['kind'] for x in mechanics}, root)
    code = '\n'.join(read(p) for p in Path('src').rglob('*.cs') if 'obj' not in p.parts)
    # Non-dispatched rows are backed by native components, the cloak hook or resource handling.
    for row in mechanics:
        kind = row['kind']
        fields = ' '.join(sorted(k for k, v in row.items() if v not in ('', None)))
        check(fields in defs[kind], (kind, fields))
        if kind == 'thunder_dual_stack':
            types = [c['$type'].split(', ')[-1] for c in bp[row['feature']]['Components']]
            check('IncreaseSpellDescriptorCasterLevel' in types and
                  (not row['dice'] or 'AddSpellDiceBonusTrigger' in types), kind)
        elif kind == 'sandro_cloak_undead_mind':
            check(row['feature'] in read('src/Mod/HeroesEquipmentMod/SandroCloakBonuses.cs'), kind)
        elif kind == 'per_combat_res_only':
            check(row['per_combat_res'] in bp, kind)
        else:
            check('"' + kind + '"' in code, 'no consumer: ' + kind)
        for key in set(row).intersection(contract['guid_fields']):
            value = row[key]
            if value not in (None, ''):
                check(isinstance(value, str) and re.fullmatch('[a-f0-9]{32}', value),
                      ('invalid GUID', kind, key, value))
        for v in walk(row):
            if isinstance(v, str) and re.fullmatch('[a-f0-9]{32}', v):
                check(v in bp or v in contract['vanilla'], (kind, v))
        if kind == 'undead_king_4pc_lord':
            check(row['feature'] == CHAIN, kind)
        if kind == 'kirin_chill':
            check(row['rounds'] == 2 and any(c.get('Condition') == 'Slowed'
                  for c in bp[row['buff']]['Components']), kind)
        if kind == 'spell_save_bonus':
            check(row['bonus'] == 2 and row['descriptor'] == 'Insight', kind)


def validate_text(bp, loc, gear):
    def text(v, prop):
        return loc.get((v.get(prop) or {}).get('m_Key'), {}).get('zhCN', '')
    for x in loc.values():
        check(x['zhCN'].strip() and x['enGB'].strip() and
              not re.search('[一-鿿]', x['enGB']), x['SimpleName'])
    names = {i['cn'] for i in gear.values()}
    for uid, v in bp.items():
        kind = v['$type'].split(', ')[-1]
        label = text(v, 'm_DisplayName')
        if uid in gear:
            desc = text(v, 'm_DescriptionText')
            check(not re.search('套装·|死灵泛用替补|主角共鸣|同时穿戴', desc), uid)
            if kind == 'BlueprintItemWeapon' and gear[uid].get('is_static', True):
                check(not desc, uid)
        if kind == 'BlueprintItemShield':
            armor = bp[v['m_ArmorComponent'][4:]]
            check(not armor['m_DisplayNameText']['m_Key'] and not armor['m_DescriptionText']['m_Key'], uid)
        if kind in ('BlueprintEquipmentEnchantment', 'BlueprintArmorEnchantment'):
            check(not any((v.get(k) or {}).get('m_Key') for k in ('m_EnchantName', 'm_Description')), uid)
        if kind in ('BlueprintAbility', 'BlueprintActivatableAbility'):
            check(not re.search('：|·', label), label)
        if kind == 'BlueprintAbility' and not v['name'].startswith('Legacy013m_'):
            check(v['LocalizedSavingThrow']['m_Key'] or 'SavingThrow' in str(v['Components'])
                  or any('HideDCFromTooltip' in c['$type'] for c in v['Components']), uid)
        if kind == 'BlueprintBuff' and 'HiddenInUi' not in str(v.get('m_Flags')):
            check((v.get('m_Icon') or {}).get('guid') and label and label not in names and
                  len(text(v, 'm_Description')) <= 350, v['name'])
    for root in [*ROOTS, Path('src'), Path('tests'), Path('docs'), Path('tools')]:
        for p in root.rglob('*'):
            if p.suffix in ('.cs', '.md', '.py', '.json', '.jbp') and 'obj' not in p.parts:
                check(BAN not in read(p), p)
    for p in Path('.').iterdir():
        if p.suffix in ('.py', '.md', '.ps1'):
            check(BAN not in read(p), p)
