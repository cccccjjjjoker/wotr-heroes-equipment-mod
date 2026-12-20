"""Check held weapon effects in the extracted release against the local game."""
import json
from pathlib import Path

# These weapons receive continuous energy damage from AppendWeaponDamage.
# Use the visual from the named enchantment without adding its damage component.
SCRIPTED = {
    'shroomwood-bow': 'ElderCorrosive',
    'armageddons-blade': 'ElderFlaming',
    'titan-storm-fauchard': 'ElderShock',
    'titans-gladius': 'ElderShock',
    'blackshard-dead-knight': 'Unholy',
    'sword-of-judgement': 'Holy',
}


# First tier with a persistent native effect. A burst alone has no held FX.
NATIVE = {
    'titan-trident': ('ElderShock', 1),
    'unicorn-horn-bow': ('Holy', 1),
    'silksword-of-the-kirin': ('Frost', 2),
    'dragon-flame-tongue': ('ElderFlaming', 2),
    'sword-of-nemesis': ('ElderShock', 2),
    'sword-of-the-griffin': ('Holy', 3),
    'angelic-alliance': ('Holy', 3),
    'blade-of-binding': ('Axiomatic', 3),
    'edge-of-balance': ('Axiomatic', 3),
    'edge-of-chaos': ('Anarchic', 3),
    'souldrinker': ('Unholy', 5),
}


def visual(enchantment):
    # The game's export contains both serialized forms of PrefabLink.
    link = enchantment.get('WeaponFxPrefab') or {}
    return link.get('AssetId') or link.get('guid')


def verify_weapon_fx(manifest, bp, vanilla):
    native = {}
    donors = {}
    for name in vanilla.namelist():
        if not name.endswith('.jbp') or not (name.startswith('Weapons/Enchantments/') or
                name.endswith(('/SilverWeaponEnchantment.jbp', '/QuickbladeEnchant.jbp',
                               '/ElderToothEnchantmentLethal.jbp'))):
            continue
        obj = json.loads(vanilla.read(name))
        native[obj['AssetId']] = obj['Data']
        if name.startswith('Weapons/Enchantments/'):
            donors[Path(name).stem] = obj['AssetId']

    weapons = [i for i in manifest['items'] if i['slot'] == 'weapon']
    assert len(weapons) == 56 and (SCRIPTED.keys() | NATIVE.keys()) <= {i['slug'] for i in weapons}
    stages = 0
    for item in weapons:
        slug = item['slug']
        base = [ref.removeprefix('!bp_') for ref in bp[item['guid']]['m_Enchantments']]
        for tier in item.get('tiers') or [item['static']]:
            stages += 1
            carrier = tier['enchant']
            active = base if item['is_static'] else [carrier, *tier['native_enchants']]
            if tier.get('stage') == 1:
                assert sorted(base) == sorted(active), slug
            assert active.count(carrier) == 1, slug
            own = bp[carrier]
            assert own['$type'].endswith(', BlueprintWeaponEnchantment'), slug
            if slug in SCRIPTED:
                expected = visual(native[donors[SCRIPTED[slug]]])
                assert expected and own['WeaponFxPrefab'] == {'AssetId': expected}, slug
                assert len(own['Components']) == 1 and own['Components'][0]['m_Feature'] == '!bp_' + tier['feature'], slug
            else:
                assert not visual(own), (slug, 'unexpected custom effect')
            effects = [visual(own if k == carrier else native[k]) for k in active]
            effects = [v for v in effects if v]
            assert len(effects) == len(set(effects)), (slug, 'duplicate effect')
            if slug == 'shroomwood-bow':
                assert sorted(base) == sorted([carrier, donors['Enhancement4'], donors['ElderCorrosiveBurst']]), slug
            if slug in NATIVE:
                element, start = NATIVE[slug]
                expected = visual(native[donors[element]])
                stage = tier.get('stage', 1)
                assert expected and effects.count(expected) == int(stage >= start), (slug, stage)
    assert stages == 184
    print('PASS HEM-036-04: 56 weapons, 184 configurations, six visual links, no duplicate effects')
