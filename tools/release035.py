"""Release-specific invariants checked against the content entering the archive."""
from pathlib import Path
import re
from .content import check, load, read, ROOT


def verify(bp, cfg, loc, gear, frozen):
    names = {d['name']: d for d in bp.values()}
    rows = {i['slug']: i for i in gear.values()}
    new = load('tests/new-items.json')
    added = load('tests/delta-037.json')['gear']
    check(len(new) == 67 and not (set(new.values()) & frozen.keys()), 'new item IDs')
    check(all(i['guid'] in frozen for slug, i in rows.items() if slug not in new and slug not in added), 'existing gear IDs')
    check(set(cfg['effects'].values()) <= bp.keys(), 'unknown effect')
    for slug in new:
        i = rows[slug]
        feature = i['feature']
        check(cfg['effects'][slug] == feature and bp[feature]['name'] == slug + '_Feature', slug)
        enchant = bp[i['enchant']]
        check(any(c.get('m_Feature') == '!bp_' + feature for c in enchant['Components']), slug)
        part = bp[i.get('armor_component') or i['guid']]
        check('!bp_' + i['enchant'] in part['m_Enchantments'] and part['m_Enchantments'].count('!bp_' + i['enchant']) == 1, slug)
    check(all(gear[i['id']]['shop'] in {'PrologueVendor','C1Barkeep','C1Jorum'}
              for i in cfg['items'][138:153]), 'early utility gear')
    staff = rows['staff-of-cleansing']
    check(staff['shop'] == 'C1Barkeep' and staff['cost'] == 3800, 'cleansing staff')
    for key in load('tests/contracts.json')['cold_toggle']:
        check(bp[key]['m_Icon'] == dict(guid='b7f3ee62bee490c448f9e0546b4f93b5', fileid=21300000), 'cold icon')

    def card(slug):
        return loc[names[slug]['m_DescriptionText']['m_Key']]
    dynasty = [s for s, i in rows.items() if i.get('tiers')]
    check(len(dynasty) == 32, 'dynasty')
    for slug in dynasty:
        body = card(slug)
        check(re.fullmatch(r'(?:【死灵兵器】)?亚山王朝武器，随使用者等级觉醒。', body['zhCN'])
              and not re.search(r'\d', body['enGB']), slug)
    check('护命' in card('shadowsteel-armor')['zhCN'].split('<b>独特效果')[0], 'shadowsteel')
    for t in loc.values():
        check('每日' not in t['zhCN'], t['SimpleName'])
        for language in ('zhCN','enGB'):
            value = t[language]
            if not value.startswith('<b>'):
                continue
            links = re.findall(r'\{g\|([^}]+)\}([^{]+)\{/g\}', value)
            check(len(set(k for k, _ in links)) == len(links) and
                  not any(re.search(r'\d', word) for _, word in links), t['SimpleName'])
    for slug in ['spiders-helm','supreme-crown-magister','guardians-helm','crag-hack-helmet',
                 'humble-coif-of-the-prophet','thunderblades-helmet','helmet-of-naga-lord',
                 'libram-of-last-rites','primal-rage-belt']:
        expected = {'Strength','Dexterity','Constitution'} if slug in ('libram-of-last-rites','primal-rage-belt') else {'Intelligence','Wisdom','Charisma'}
        check(expected <= {c['Stat'] for c in bp[rows[slug]['static']['feature']]['Components']
              if c.get('Descriptor') == 'Enhancement' and c.get('Value') == 8}, slug)
    for slug in ('lions-shield','celestial-shield','dwarven-shield','flamegold-shield'):
        bonus = '783d7d496da6ac44f9511011fc5f1979' if slug == 'lions-shield' else 'bdba267e951851449af552aa9f9e3992'
        check('!bp_' + bonus in bp[names[slug]['m_WeaponComponent'][4:]]['m_Enchantments'], slug)
    for slug in ('ribcage-armor','shantiri-armor','armor-of-legendary-hero','pirate-armour'):
        armor = names[slug]
        leather = slug == 'pirate-armour'
        check(armor['m_Type'] == '!bp_' + ('c850ba40ed3a61b489b438a5ffa71de9' if leather else
              'afd9065539b3ac5499eddca923654c4b'), slug)
        check(leather or '!bp_7b95a819181574a4799d93939aa99aff' in armor['m_Enchantments'], slug)
        check(any(c.get('MaxDexBonusShift') == (24 if leather else 17)
                  for c in names[slug + '_Enchant']['Components']), slug)
    bow = names['shroomwood-bow']['m_Enchantments']
    check(bow.count('!bp_ea30c02bc5814d8fb600e66dc9d3d520') == 1 and
          '!bp_c7fa5c82d5bb4baf8458dd30981908d1' not in bow, 'acid burst without extra 1d6 acid')
    for key, expected, profs in [('titans-gladius', {'DoubleSlice'}, 0),
                                 ('gauntlets-of-giant-slayer', {'DoubleSlice','EffortlessDualWielding'}, 0),
                                 ('ShadowHunterSet_2pc', {'EffortlessDualWielding'}, 6),
                                 ('titan-storm-fauchard', set(), 1)]:
        parts = names[key + '_Feature']['Components']
        check({c['m_Feature'] for c in parts if c['$type'].endswith(', AddMechanicsFeature')} == expected, key)
        check(sum(c['$type'].endswith(', AddProficiencies') for c in parts) == profs, key)
        check(any(c.get('m_Facts') == [] for c in parts), 'missing migration component ' + key)
    staff_ids = {'c6e1f260f4a15ee881632c4e32ee788c','913de4119a935f96b52d816a6d6e916b',
                 '70627866e1d553618b046fa42b49dea9','860038fabb3c5be6baa88e92c2fc94a6'}
    check(all(i['p'] == [0,0,1,0,0,0,0,0,2 if i['id'].startswith('860038fa') else 1,0]
              for i in cfg['items'] if i['id'] in staff_ids), 'staff points')
    check('施法者等级 +2' in re.sub(r'{[^}]+}', '', card('bone-boots')['zhCN']) and 'spell DC +1' in re.sub(r'{[^}]+}', '', card('bone-boots')['enGB']), 'bone boots')
    batch = sorted(k for k in new.values() if gear[k]['shop'] == 'C3Arsinoe')
    frozen_batch = re.findall(r'^        "([a-f0-9]{32})", //',read('src/Arsinoe.cs'), re.M)
    check(len(batch) == 16 and batch == frozen_batch and all(gear[k]['stock'] == 1 for k in batch), 'Arsinoe 035 batch')

    # Existing player-activated spells retain their original effects.
    protected = ('03464790f40c3c24aa684b57155f3280','e6b35473a237a6045969253beb09777c')
    src = '\n'.join(read(p) for p in Path('src').rglob('*.cs') if 'obj' not in p.parts and 'bin' not in p.parts)
    for uid in protected:
        check(uid not in src and uid not in read(ROOT/'data/manifest.json'), 'runtime buff overwrite')
        refs = [v['name'] for v in bp.values() if uid in str(v)]
        check(len(refs) == 3 and all(re.fullmatch(r'(assassins-blade_InvisibilityGreater|sword-of-the-pirate-king_Haste)_T[345]_fixed', n)
              and names[n]['$type'].endswith('BlueprintAbility') for n in refs), refs)
    check('KeyCode.F11' not in src and 'HeroesWeaponVisuals_PrefabVault' in src and
          'mesh.isReadable' in src and 'RecreateModel' in src and 'RodKind.TidesCold' in src, 'model or cold conversion')
    check(not re.search(r':\s*(?:UnitFactComponentDelegate|EntityPart)\b', src), 'custom saved components')
    check(len(set(cfg['party'].values()) & frozen.keys()) == 13 and len(set(cfg['party'].values()) - frozen.keys()) == 9,
          'party effects')
    for source, effect in cfg['party'].items():
        check(bp[source]['$type'].endswith('BlueprintFeature') and bp[effect]['$type'].endswith('BlueprintBuff'), source)
    new_areas = {k for k, v in bp.items() if k not in frozen and v['$type'].endswith('BlueprintAbilityAreaEffect')}
    check(len(new_areas) == 2, new_areas)
    for v in bp.values():
        for c in v.get('Components', []):
            if not c['$type'].endswith(', AddAreaEffect'):
                continue
            area_id = c['m_AreaEffect'][4:]
            area = bp[area_id]
            if area['m_TargetType'] == 'Ally':
                check(area['name'].startswith(('dynasty-staff_OverchargeArea_', 'legions-war-banner_RallyArea')), area['name'])
            if area_id in new_areas:
                check(area['m_TargetType'] == 'Enemy' and v['name'] in ('Ashan_Gaze','Ashan_Shackles'), area['name'])
                slug = area['name'].removesuffix('_Field')
                action = names[slug+'_Ability']['Components'][1]['Actions']['Actions'][0]
                check(bp[action['m_Buff'][4:]] == v and not action['Permanent']
                      and action['DurationValue']['Rate'] == 'Rounds' and action['DurationValue']['BonusValue']['Value'] == 10
                      and names[slug+'_Uses']['m_MaxAmount']['BaseValue'] == 3, slug)
    print('PASS: dynasty text, glossary, gear baselines, protected spells, passive auras and timed fields')
