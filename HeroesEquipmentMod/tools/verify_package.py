"""Package-level verification: reads ONLY the produced ZIP.

This simulates what a player actually installs (Info.json + dll + data/ + blueprints/),
so it catches manifest/blueprint drift that a source-tree check would miss.
"""
import io
import json
import os
import sys
import zipfile

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
WS = os.path.abspath(os.path.join(ROOT, '..', '..'))
with open(os.path.join(ROOT, 'Info.json'), encoding='utf-8-sig') as info_file:
    current_version = json.load(info_file)['Version']
ZIP_PATH = sys.argv[1] if len(sys.argv) > 1 else os.path.join(WS, 'outputs', f'HeroesEquipmentMod-{current_version}.zip')

problems = []
notes = []


def check(name, ok, detail=''):
    print(('PASS ' if ok else 'FAIL ') + name + ((' (' + detail + ')') if detail else ''))
    if not ok:
        problems.append(name + ' ' + detail)


z = zipfile.ZipFile(ZIP_PATH)
names = set(z.namelist())

info = json.loads(z.read('Info.json').decode('utf-8-sig'))
check('Info.json entry point', info.get('EntryMethod') == 'HeroesEquipmentMod.Main.Load', str(info.get('EntryMethod')))
check('Info.json assembly name', info.get('AssemblyName') == 'HeroesEquipmentMod.dll', str(info.get('AssemblyName')))
check('dll present', 'HeroesEquipmentMod.dll' in names,
      str(len(z.read('HeroesEquipmentMod.dll'))) + ' bytes')
check('README present', 'README.txt' in names)
check('no custom weapon FX hooks or shipped map',
      'weapon-fx.json' not in names and b'PatchAttachModelFx' not in z.read('HeroesEquipmentMod.dll'))
transforms = json.loads(z.read('AssetBundles/weapon-transforms.json'))
rolls = {name: spec for name, spec in transforms.items() if isinstance(spec, dict) and 'euler' in spec}
if info['Version'] in {'0.1.13c', '0.1.13d', '0.1.13e'}:
    check('historical per-sword rolls', len(rolls) == 8
          and all(spec == {'euler': [0, 180, 0]} for spec in rolls.values()))
else:
    check('baked melee orientations with estoc and pirate-king blade corrections',
          rolls == {
              'LivingArtifact_AngelicAlliance': {'euler': [0, 90, 0]},
              'Sword_of_the_pirate_king': {'euler': [0, 180, 0]},
          })
lengths = {name: spec for name, spec in transforms.items() if isinstance(spec, dict) and 'length' in spec}
if info['Version'] in {'0.1.13e', '0.1.13g'}:
    with open(os.path.join(ROOT, 'tools', 'staff-preview-lengths.json'), encoding='utf-8') as fh:
        expected = {name: {'length': length} for name, length in json.load(fh).items()}
    check('trial targets only the 15 custom staff models', lengths == expected and len(lengths) == 15)
elif info['Version'] in {'0.1.13j', '0.1.13k', '0.1.13l', '0.1.13m'} or info['Version'].startswith(('0.1.14', '0.1.15', '0.1.16')):
    check('carries the 0.1.13i dragonbone staff length adjustment',
          lengths == {'DragonboneStaff': {'length': 2.28}}, str(lengths))
else:
    check('standard package uses the existing staff proportions', not lengths)

manifest = json.loads(z.read('data/manifest.json').decode('utf-8'))
items = manifest['items'] if isinstance(manifest, dict) else manifest
loc = json.loads(z.read('data/localization.json').decode('utf-8'))
loc_entries = loc['LocalizedStrings'] if isinstance(loc, dict) else loc
vendors_doc = json.loads(z.read('data/vendors.json').decode('utf-8'))
vendors = vendors_doc['vendors'] if isinstance(vendors_doc, dict) else vendors_doc

jbp = {n for n in names if n.endswith('.jbp')}
blobs = {}

# overwrite-install ledger: data/blueprints.lst must match the shipped .jbp set exactly
check('data/blueprints.lst shipped', 'data/blueprints.lst' in names, '')
if 'data/blueprints.lst' in names:
    lst = {line.strip() for line in z.read('data/blueprints.lst').decode('utf-8-sig').splitlines()
           if line.strip()}
    zipped_names = {n.split('/')[-1] for n in jbp}
    check('blueprints.lst matches shipped .jbp set', lst == zipped_names,
          'missing=%s extra=%s' % (sorted(zipped_names - lst)[:3], sorted(lst - zipped_names)[:3]))


def load(guid):
    """Find a blueprint inside the zip by its AssetId."""
    if guid in blobs:
        return blobs[guid]
    for n in jbp:
        if n.endswith(guid + '.jbp'):
            bp = json.loads(z.read(n).decode('utf-8-sig'))
            blobs[guid] = bp
            return bp
    return None


check('items are 51', len(items) == 51, str(len(items)))
check('distinct item guids', len({i['guid'] for i in items}) == 51)
check('localization entries shipped', len(loc_entries) > 0, str(len(loc_entries)))
check('vendor entries are 51', len(vendors) == 51, str(len(vendors)))

# every blueprint the manifest points at must be inside the package
missing = []
for it in items:
    groups = list(it['tiers']) if it['tiers'] else ([it['static']] if it.get('static') else [])
    refs = [it['guid']]
    for g in groups:
        refs += [g.get('feature'), g.get('buff'), g.get('enchant'), g.get('resource')]
        refs += list(g.get('abilities') or [])
    if it.get('resonance'):
        res = it['resonance']
        refs += [res.get('feature')]      # native_guid is a game blueprint, not shipped
        refs += [b.get('feature') for b in (res.get('buckets') or [])]
    for r in refs:
        if r and load(r) is None:
            missing.append((it['slug'], r))
check('all manifest blueprints shipped', not missing, str(missing[:5]))

# every shipped blueprint must parse and its internal references must resolve inside or outside
unresolved = []
nested = 0
for n in sorted(jbp):
    bp = json.loads(z.read(n).decode('utf-8-sig'))
    if 'AssetId' not in bp or 'Data' not in bp:
        unresolved.append(n + ': bad wrapper')
        continue
    txt = z.read(n).decode('utf-8-sig')
    for token in txt.split('!bp_')[1:]:
        guid = token[:32]
        if guid in blobs or load(guid) is not None:
            continue
        if os.path.exists(os.path.join(ROOT, 'tools', 'index', 'all_guids.json')):
            nested += 1          # resolved later against the game index
        else:
            unresolved.append(n + ': ' + guid)
check('blueprints parse as BlueprintJsonWrapper', not unresolved, str(unresolved[:5]))

# native references resolve against the installed game
all_guids = json.load(open(os.path.join(ROOT, 'tools', 'index', 'all_guids.json'), encoding='utf-8'))
bad_native = set()
for n in jbp:
    txt = z.read(n).decode('utf-8-sig')
    for token in txt.split('!bp_')[1:]:
        guid = token[:32]
        if guid in blobs:
            continue
        if guid not in all_guids:
            bad_native.add(guid)
check('native references exist in game data', not bad_native, str(sorted(bad_native)[:5]))

# shop placement must match the design sheet exactly
design = {
    '序章': ('PrologueVendor', 5),
    '第一章': (('C1Barkeep', 6), ('C1Jorum', 6)),
    '第二章': (('C2Wilcer', 7), ('C2Scroll', 9)),
    '第三章': (('C3Arsinoe', 9), ('C3Exotic', 9)),
}
chapter = {}
for v in vendors:
    chapter[v['table']] = chapter.get(v['table'], 0) + 1
pairs = {'PrologueVendor': 5, 'C1Barkeep': 6, 'C1Jorum': 6,
         'C2Wilcer': 7, 'C2Scroll': 9, 'C3Arsinoe': 9, 'C3Exotic': 9}
by_chapter = {
    '序章': sum(chapter.get(k, 0) for k in ('PrologueVendor',)),
    '第一章': sum(chapter.get(k, 0) for k in ('C1Barkeep', 'C1Jorum')),
    '第二章': sum(chapter.get(k, 0) for k in ('C2Wilcer', 'C2Scroll')),
    '第三章': sum(chapter.get(k, 0) for k in ('C3Arsinoe', 'C3Exotic')),
}
check('shop distribution per table', chapter == pairs, str(sorted(chapter.items())))
check('shop distribution 5/12/16/18', by_chapter == {'序章': 5, '第一章': 12, '第二章': 16, '第三章': 18},
      str(by_chapter))

# every vendor row must point at a real item blueprint with matching cost and stock 1
vendor_bad = []
for v in vendors:
    bp = load(v['item'])
    if bp is None:
        vendor_bad.append((v['name'], v['item'], 'missing item'))
        continue
    cost = bp['Data'].get('m_Cost')
    if cost != v['cost']:
        vendor_bad.append((v['name'], v['item'], 'cost %s != %s' % (cost, v['cost'])))
    if v['count'] != 1:
        vendor_bad.append((v['name'], v['item'], 'count %s' % v['count']))
    if not bp['Data'].get('m_DisplayNameText', {}).get('m_Key'):
        vendor_bad.append((v['name'], v['item'], 'no display name'))
check('vendor rows point at shipped items (cost/stock/name)', not vendor_bad, str(vendor_bad[:5]))

# Chinese names must be the official Heroic-might localisation from the design sheet
zh = {}
for e in loc_entries:
    zh[e['Key'].replace('-', '')] = e
name_bad = []
for it in items:
    bp = load(it['guid'])
    key = bp['Data']['m_DisplayNameText']['m_Key'].replace('-', '')
    entry = zh.get(key)
    if entry is None:
        name_bad.append((it['slug'], 'no loc entry'))
    elif entry.get('zhCN') != it['cn']:
        name_bad.append((it['slug'], entry.get('zhCN'), it['cn']))
check('chinese names match manifest', not name_bad, str(name_bad[:5]))

# every localisation key referenced from a shipped blueprint must exist in the pack
loc_keys = {e['Key'].replace('-', '') for e in loc_entries}
missing_keys = set()
for n in jbp:
    bp = json.loads(z.read(n).decode('utf-8-sig'))
    data = bp.get('Data') or {}
    for field, value in data.items():
        if not field.endswith('Text') or not isinstance(value, dict):
            continue
        key = (value.get('m_Key') or '').replace('-', '')
        if key and key not in loc_keys:
            missing_keys.add((n, key))
check('every blueprint text key has a localisation entry', not missing_keys, str(sorted(missing_keys)[:5]))

# 0.1.11b: every staff carries a non-empty flavour line (native light-italic field)
loc_entries_all = loc_entries
flav = {e['SimpleName'][:-7]: (e.get('zhCN') or '') for e in loc_entries_all
        if e['SimpleName'].endswith('.flavor')}
staff_slugs = [it['slug'] for it in items if it.get('kind') == 'staff']
all_slugs = [it['slug'] for it in items]
flav_missing = [s for s in all_slugs if not flav.get(s, '').strip()]
check('all 51 items carry non-empty flavour text', not flav_missing, str(flav_missing))

expected_rods = {
    'sandro-staff': {'Maximize, Quicken': 3, 'Persistent, Quicken': 3, 'Empower, Maximize': 3},
    'netherworld-staff': {'Persistent': 3, 'Empower, Maximize': 3},
    'heartrending-song': {'Extend, Maximize': 4},
    'staff-of-sar-aggreth': {'Extend': 5},
    'staff-of-ashas-eightfold': {'Empower, Maximize, Bolstered': 4},
}
for item in items:
    if not item['tiers'] or item['slug'] not in staff_slugs:
        continue
    spell_sets = [set(t['spell_guids']) - {''} for t in item['tiers']]
    if item['slug'] == 'dragonbone-staff':
        pools = set()
        for tier, count in zip(item['tiers'][2:], (2, 2, 3)):
            ability = load(tier['abilities'][0])['Data']
            components = {c['$type'].split(', ')[1]: c for c in ability['Components']}
            clear, summon = components['AbilityEffectRunAction']['Actions']['Actions']
            pool = summon['m_SummonPool']
            pools.add(pool)
            checker = components['AbilityResourceLogic']
            charge_resource = load(checker['m_RequiredResource'][4:])['Data']
            duration = summon['DurationValue']
            check('dragonbone-staff tier %d uses the native undead dragon on its own summon pool' % tier['stage'],
                  len(tier['abilities']) == 1 and ability['ActionType'] == 'Standard' and ability['CanTargetPoint']
                  and summon['m_Blueprint'] == '!bp_4aee3aa342404ad089f73998e02322f9'
                  and pool == clear['m_SummonPool'] and load(pool[4:]) is not None
                  and duration['Rate'] == 'Minutes' and duration['BonusValue']['Value'] == 1
                  and checker['Amount'] == 1 and charge_resource['m_MaxAmount']['BaseValue'] == count)
        check('dragonbone-staff III to V share the same independent summon pool', len(pools) == 1)
    check(item['slug'] + ' keeps earlier spells',
          all(previous <= following for previous, following in zip(spell_sets, spell_sets[1:])))
    if item['slug'] not in expected_rods:
        continue
    feature = load(item['tiers'][-1]['feature'])['Data']['Components']
    rods = {}
    charges = set()
    holding = set()
    for component in feature:
        if component['$type'].endswith(', AddFeatureOnApply'):
            holder = load(component['m_Feature'][4:])['Data']
            holding.update(c['m_Resource'][4:] for c in holder['Components'])
        if not component['$type'].endswith(', AddFacts'):
            continue
        for reference in component['m_Facts']:
            bp = load(reference[4:])
            if not bp or not bp['Data']['name'].startswith('StaffRod_'):
                continue
            toggle = bp['Data']
            buff = load(toggle['m_Buff'][4:])['Data']['Components'][0]
            spend = toggle['Components'][0]
            pool = spend['m_RequiredResource'][4:]
            is_grandmaster = toggle['name'].startswith('StaffRod_Grandmaster_')
            check(toggle['name'] + ' uses native cast-time metamagic',
                  toggle['Group'] == 'MetamagicRod' and not toggle['IsOnByDefault']
                  and spend['SpendType'] == 'Never' and buff['MaxSpellLevel'] == 10
                  and buff['m_RodAbility'] == reference
                  and buff['ForceIgnoreSpellResist'] == is_grandmaster)
            rods[buff['Metamagic']] = load(pool)['Data']['m_MaxAmount']['BaseValue']
            charges.add(pool)
    check(item['slug'] + ' separate per-rest pools',
          rods == expected_rods[item['slug']] and charges == holding and len(charges) == len(rods),
          str(rods))

icon_entries = [n for n in names if n.startswith('data/icons/') and n.endswith('.png')]
check('rendered item icons shipped in zip (47)', len(icon_entries) == 47, str(len(icon_entries)))
check('icon manifest shipped', 'data/icons/manifest.json' in names)
check('equipment enchantments do not ship weapon FX prefabs',
      all(not json.loads(z.read(n))['Data'].get('WeaponFxPrefab') for n in jbp))
bundle_name = 'AssetBundles/HeroesWeapons_content'
bundle_size = len(z.read(bundle_name)) if bundle_name in names else 0
check('asset bundle shipped (0.1.13i dragonbone baseline)', bundle_size == 17781166, str(bundle_size))

# 0.1.14 release package integrity checks
check('no python scripts shipped in zip', not any(n.endswith('.py') for n in names))
forbidden_word = '\u547d\u5323'
zip_forbidden = [
    n for n in names
    if n.endswith(('.jbp', '.json', '.txt')) and forbidden_word in z.read(n).decode('utf-8', errors='ignore')
]
check('zero forbidden word inside zip payload', not zip_forbidden, str(zip_forbidden[:4]))
sets_map = manifest.get('sets') or {}
set_feat_guids = [g for s in sets_map.values() for g in s.values()]
check('all 10 necromancer set features shipped in zip',
      len(set_feat_guids) == 10 and all(load(g) is not None for g in set_feat_guids),
      str(len(set_feat_guids)))
sh_bp = (load('ec15818295fe5149b8826824e39d30b3') or {}).get('Data') or {}
sh_comps = sh_bp.get('Components') or []
check('shadowsteel armor ships with Scheme-3 defaults in zip',
      manifest.get('shadowsteel_scheme2') is False
      and len(sh_comps) == 1
      and 'EquipmentRestrictionClass' in (sh_comps[0].get('$type') or '')
      and sh_comps[0].get('Not') is True
      and not any('IgnoreArmorGroup' in (c.get('$type') or '') for c in sh_comps))

print('')
print('blueprints in zip: %d' % len(jbp))
print('items: %d  vendors: %d  loc: %d' % (len(items), len(vendors), len(loc_entries)))
print('RESULT: ' + ('OK' if not problems else 'PROBLEMS'))
sys.exit(0 if not problems else 1)
