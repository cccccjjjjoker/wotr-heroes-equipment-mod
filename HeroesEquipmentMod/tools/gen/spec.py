# -*- coding: utf-8 -*-
"""Item specification for the Heroes Equipment mod (0.1.14: Phase 2 reworked 37 items)."""

TIER_LEVELS = (1, 5, 9, 13, 17)
TIER_ROMAN = ("I", "II", "III", "IV", "V")

# 《影钢护甲》(N13) 方案切换开关：
#   False = 主方案三（Harmony ShadowsteelArmorPatch 仅放行重甲熟练、巫妖道途与可合书奥法）
#   True  = 备用方案二（纯蓝图挂载 IgnoreArmorGroupComponent，无视重甲熟练限制）
SHADOWSTEEL_USE_FALLBACK_SCHEME2 = False

SONG_SUPPORT = ("Prayer", "DeathWard", "FreedomOfMovement", "HeroismGreater")
CRYSTAL_GUARD = ("Barkskin", "ProtectionFromArrows", "Stoneskin", "ThornBody", "Blur", "Displacement")


def spell_list(names, value):
    return {name: value for name in names}


FIRE = 1
ACID = 2
COLD = 4
ELEC = 8
SONIC = 0x40000000
MIND = 0x10

SHOP_CHAPTER = {
    "PrologueVendor": "序章",
    "C1Barkeep": "第一章",
    "C1Jorum": "第一章",
    "C2Wilcer": "第二章",
    "C2Scroll": "第二章",
    "C3Arsinoe": "第三章",
    "C3Exotic": "第三章",
}

ITEMS = [{'slug': 'netherworld-staff', 'cn': '冥界手杖', 'en': 'Staff of the Netherworld', 'kind': 'staff', 'wtype': 'Quarterstaff', 'donor': 'StaffOfTheNetherworld', 'shop': 'C1Barkeep', 'cost': 26000, 'stock': 1, 'material': None, 'tiers': [{'enh': 5, 'pen': 4}, {'enh': 5, 'pen': 6, 'scl': {'Necromancy': 1}, 'sdc': {'Necromancy': 1}, 'st_desc': {'Intelligence': ('Profane', 2), 'Wisdom': ('Profane', 2), 'Charisma': ('Profane', 2)}}, {'enh': 5, 'pen': 8, 'scl': {'Necromancy': 2}, 'sdc': {'Necromancy': 2}, 'st_desc': {'Intelligence': ('Profane', 2), 'Wisdom': ('Profane', 2), 'Charisma': ('Profane', 2)}, 'special': ['reroll_sr', 'nether_ray_no_save_2'], 'abil': [('RayOfEnfeeblement', 3, 'dyn', 0)]}, {'enh': 5, 'pen': 9, 'scl': {'Necromancy': 3}, 'sdc': {'Necromancy': 3}, 'st_desc': {'Intelligence': ('Profane', 4), 'Wisdom': ('Profane', 4), 'Charisma': ('Profane', 4)}, 'special': ['reroll_sr', 'nether_ray_no_save_2'], 'abil': [('RayOfEnfeeblement', 3, 'dyn', 0), ('WavesOfExhaustion', 2, 'dyn', 'dyn')]}, {'enh': 5, 'pen': 10, 'scl': {'Necromancy': 5}, 'sdc': {'Necromancy': 4}, 'st_desc': {'Intelligence': ('Profane', 6), 'Wisdom': ('Profane', 6), 'Charisma': ('Profane', 6)}, 'special': ['reroll_sr', 'nether_ray_no_save_2', 'greater_persistent_metamagic', 'masterpiece_metamagic'], 'abil': [('RayOfEnfeeblement', 3, 'dyn', 0), ('WavesOfExhaustion', 2, 'dyn', 'dyn')]}], 'resonance': {'path': 'Lich', 'ability': 'CorruptedBlood', 'tier': 5}, 'set_tags': ['NecroWeaponToken'], 'weapon_branch': 'staff'}, {'slug': 'sandro-staff', 'cn': '桑德罗法杖', 'en': 'Staff of Sandro', 'kind': 'staff', 'wtype': 'Quarterstaff', 'donor': 'StaffOfSandro', 'shop': 'C1Barkeep', 'cost': 30000, 'stock': 1, 'material': None, 'tiers': [{'enh': 5, 'scl': {'Necromancy': 1}, 'sdc': {'Necromancy': 1}, 'st': {'Intelligence': 2, 'Wisdom': 2, 'Charisma': 2}}, {'enh': 5, 'scl': {'Necromancy': 2}, 'sdc': {'Necromancy': 2}, 'st': {'Intelligence': 3, 'Wisdom': 3, 'Charisma': 3}, 'pen': 4}, {'enh': 5, 'scl': {'Necromancy': 3}, 'sdc': {'Necromancy': 3}, 'st': {'Intelligence': 4, 'Wisdom': 4, 'Charisma': 4}, 'pen': 6, 'special': ['sandro_lesser_metamagic', 'sandro_vamp_shield'], 'abil': [('VampiricTouch', 3, 'dyn', 0)]}, {'enh': 5, 'scl': {'Necromancy': 4}, 'sdc': {'Necromancy': 3}, 'st': {'Intelligence': 5, 'Wisdom': 5, 'Charisma': 5}, 'pen': 7, 'special': ['sandro_lesser_metamagic', 'sandro_vamp_shield'], 'abil': [('VampiricTouch', 3, 'dyn', 0)]}, {'enh': 5, 'scl': {'Necromancy': 5}, 'sdc': {'Necromancy': 4}, 'st': {'Intelligence': 6, 'Wisdom': 6, 'Charisma': 6}, 'pen': 8, 'special': ['sandro_vamp_shield', 'greater_maximize_metamagic', 'masterpiece_metamagic'], 'abil': [('VampiricTouch', 3, 'dyn', 0)]}], 'resonance': {'path': 'Lich', 'ability': 'SiphonLife', 'tier': 5}, 'set_tags': ['NecroWeaponToken'], 'weapon_branch': 'staff'}, {'slug': 'thunder-staff', 'cn': '雷鸣法杖', 'en': 'Thunder Staff', 'kind': 'staff', 'wtype': 'Quarterstaff', 'donor': 'ThunderStaff', 'shop': 'C1Barkeep', 'cost': 24000, 'stock': 1, 'material': None, 'tiers': [{'enh': 5, 'scl': {'Evocation': 1}, 'dcl': {8: 1, 1073741824: 1}, 'special': ['thunder_dual_stack']}, {'enh': 5, 'scl': {'Evocation': 1}, 'dcl': {8: 1, 1073741824: 1}, 'ddc': {8: 2, 1073741824: 2}, 'pen': 4, 'st': {'Intelligence': 2, 'Wisdom': 2, 'Charisma': 2}, 'special': ['thunder_dual_stack']}, {'enh': 5, 'scl': {'Evocation': 1}, 'dcl': {8: 2, 1073741824: 2}, 'ddc': {8: 2, 1073741824: 2}, 'die': {8: 2, 1073741824: 2}, 'pen': 6, 'st': {'Intelligence': 2, 'Wisdom': 2, 'Charisma': 2}, 'special': ['thunder_dual_stack', 'thunder_pierce_res', 'element_toggle_electric'], 'abil': [('CallLightning', 3, 'dyn', 'dyn', {'action': 'Swift'})]}, {'enh': 5, 'scl': {'Evocation': 1}, 'dcl': {8: 3, 1073741824: 3}, 'ddc': {8: 3, 1073741824: 3}, 'die': {8: 3, 1073741824: 3}, 'pen': 7, 'st': {'Intelligence': 4, 'Wisdom': 4, 'Charisma': 4}, 'special': ['thunder_dual_stack', 'thunder_pierce_res', 'element_toggle_electric'], 'abil': [('CallLightning', 3, 'dyn', 'dyn', {'action': 'Swift'}), ('CallLightningStorm', 2, 'dyn', 'dyn')]}, {'enh': 5, 'scl': {'Evocation': 1}, 'dcl': {8: 4, 1073741824: 4}, 'ddc': {8: 4, 1073741824: 4}, 'die': {8: 4, 1073741824: 4}, 'pen': 8, 'st': {'Intelligence': 6, 'Wisdom': 6, 'Charisma': 6}, 'special': ['thunder_dual_stack', 'thunder_pierce_res', 'element_toggle_electric', 'ascendant_element_electricity', 'thunder_arc_bounce'], 'abil': [('CallLightning', 3, 'dyn', 'dyn', {'action': 'Swift'}), ('CallLightningStorm', 2, 'dyn', 'dyn'), ('Stormbolts', 1, 'dyn', 'dyn', {'action': 'Swift', 'dc_bonus': 2, 'per_combat': True})]}], 'resonance': {'path': 'Azata', 'ability': 'RainbowArrows', 'tier': 5}}, {'slug': 'heartrending-song', 'cn': '悲歌法杖', 'en': 'Heartrending Song', 'kind': 'staff', 'wtype': 'Quarterstaff', 'donor': 'HeartrendingSong', 'shop': 'PrologueVendor', 'cost': 900, 'stock': 1, 'material': None, 'tiers': [{'enh': 5, 'listcl': {'Prayer': 1, 'DeathWard': 1, 'FreedomOfMovement': 1, 'HeroismGreater': 1}, 'special': ['dirge_hymn_t1']}, {'enh': 5, 'listcl': {'Prayer': 2, 'DeathWard': 2, 'FreedomOfMovement': 2, 'HeroismGreater': 2}, 'st': {'Wisdom': 2, 'Charisma': 2}, 'special': ['dirge_hymn_t2']}, {'enh': 5, 'listcl': {'Prayer': 2, 'DeathWard': 2, 'FreedomOfMovement': 2, 'HeroismGreater': 2}, 'st': {'Wisdom': 3, 'Charisma': 3}, 'special': ['dirge_hymn_t2', 'dirge_guard_t3'], 'abil': [('FreedomOfMovement', 2, 'dyn', 0, {'action': 'Swift'}), ('DeathWard', 2, 'dyn', 0, {'action': 'Swift'}), ('HeroismGreater', 2, 'dyn', 0, {'action': 'Swift'})]}, {'enh': 5, 'listcl': {'Prayer': 2, 'DeathWard': 2, 'FreedomOfMovement': 2, 'HeroismGreater': 2}, 'st': {'Intelligence': 4, 'Wisdom': 4, 'Charisma': 4}, 'special': ['dirge_hymn_t4', 'dirge_guard_t3'], 'abil': [('FreedomOfMovement', 2, 'dyn', 0, {'action': 'Swift'}), ('DeathWard', 2, 'dyn', 0, {'action': 'Swift'}), ('HeroismGreater', 2, 'dyn', 0, {'action': 'Swift'})]}, {'enh': 5, 'listcl': {'Prayer': 3, 'DeathWard': 3, 'FreedomOfMovement': 3, 'HeroismGreater': 3}, 'scl': {'Abjuration': 3, 'Conjuration': 3}, 'st': {'Intelligence': 6, 'Wisdom': 6, 'Charisma': 6}, 'special': ['dirge_hymn_t5', 'dirge_guard_t3', 'heartrend_hymn_metamagic'], 'abil': [('FreedomOfMovement', 2, 'dyn', 0, {'action': 'Swift'}), ('DeathWard', 2, 'dyn', 0, {'action': 'Swift'}), ('HeroismGreater', 2, 'dyn', 0, {'action': 'Swift'})]}], 'resonance': {'path': 'Angel', 'ability': 'AngelFortressOfTheFaithful', 'tier': 5}}, {'slug': 'staff-of-crystal-roses', 'cn': '水晶玫瑰法杖', 'en': 'Staff of Crystal Roses', 'kind': 'staff', 'wtype': 'Quarterstaff', 'donor': 'StaffOfCrystalRoses', 'shop': 'PrologueVendor', 'cost': 1100, 'stock': 1, 'material': None, 'tiers': [{'enh': 5, 'buffs': {'Blur': 1}, 'sdc': {'Transmutation': 1, 'Abjuration': 1, 'Illusion': 1}, 'special': ['rose_res_t1']}, {'enh': 5, 'buffs': {'Blur': 1, 'ThornBody': 5}, 'dr': 3, 'st_desc': {'Wisdom': ('Insight', 2), 'Charisma': ('Insight', 2), 'Constitution': ('Insight', 2)}, 'sdc': {'Transmutation': 1, 'Abjuration': 1, 'Illusion': 1}, 'special': ['rose_res_t1']}, {'enh': 5, 'buffs': {'Blur': 1, 'ThornBody': 9}, 'dr': 3, 'conceal': 'Partial', 'fort': 35, 'st_desc': {'Wisdom': ('Insight', 4), 'Charisma': ('Insight', 4), 'Constitution': ('Insight', 2)}, 'sdc': {'Transmutation': 1, 'Abjuration': 1, 'Illusion': 1}, 'special': ['rose_res_t3']}, {'enh': 5, 'buffs': {'Displacement': 13, 'ThornBody': 13}, 'dr': 6, 'conceal': 'Total', 'fort': 50, 'st_desc': {'Wisdom': ('Insight', 5), 'Charisma': ('Insight', 5), 'Constitution': ('Insight', 4)}, 'scl': {'Transmutation': 3, 'Abjuration': 3, 'Illusion': 3}, 'sdc': {'Transmutation': 2, 'Abjuration': 2, 'Illusion': 2}, 'special': ['rose_res_t3']}, {'enh': 5, 'buffs': {'Displacement': 17, 'ThornBody': 17}, 'dr': 10, 'conceal': 'Total', 'fort': 75, 'st_desc': {'Wisdom': ('Insight', 6), 'Charisma': ('Insight', 6), 'Constitution': ('Insight', 6)}, 'scl': {'Transmutation': 3, 'Abjuration': 3, 'Illusion': 3}, 'sdc': {'Transmutation': 2, 'Abjuration': 2, 'Illusion': 2}, 'special': ['rose_res_t3', 'rose_death_ward_t5']}], 'resonance': {'path': 'Azata', 'ability': 'FieldOfFlowers', 'tier': 5}}, {'slug': 'will-of-urgash', 'cn': '鄂加斯的意愿', 'en': 'Will of Urgash', 'kind': 'staff', 'wtype': 'Quarterstaff', 'donor': 'WillOfUrgash', 'shop': 'C2Scroll', 'cost': 42000, 'stock': 1, 'material': None, 'tiers': [{'enh': 5, 'dcl': {1: 2}}, {'enh': 5, 'dcl': {1: 3}, 'ddc': {1: 1}, 'pen': 4, 'st_desc': {'Intelligence': ('Profane', 2), 'Wisdom': ('Profane', 2), 'Charisma': ('Profane', 2)}, 'special': ['urgash_scorch_10']}, {'enh': 5, 'dcl': {1: 3}, 'ddc': {1: 2}, 'die': {1: 2}, 'pen': 6, 'st_desc': {'Intelligence': ('Profane', 2), 'Wisdom': ('Profane', 2), 'Charisma': ('Profane', 2)}, 'special': ['urgash_scorch_10', 'urgash_fire_pierce_res', 'urgash_fire_meta_cost'], 'abil': [('Fireball', 3, 'dyn', 'dyn')]}, {'enh': 5, 'dcl': {1: 4}, 'ddc': {1: 3}, 'die': {1: 3}, 'pen': 7, 'st_desc': {'Intelligence': ('Profane', 4), 'Wisdom': ('Profane', 4), 'Charisma': ('Profane', 4)}, 'special': ['urgash_scorch_10', 'urgash_fire_pierce_res', 'urgash_fire_meta_cost'], 'abil': [('Fireball', 3, 'dyn', 'dyn'), ('FireStorm', 2, 'dyn', 'dyn')]}, {'enh': 5, 'dcl': {1: 4}, 'ddc': {1: 3}, 'die': {1: 4}, 'pen': 8, 'st_desc': {'Intelligence': ('Profane', 6), 'Wisdom': ('Profane', 6), 'Charisma': ('Profane', 6)}, 'special': ['urgash_scorch_vuln25', 'urgash_fire_meta_cost', 'ascendant_element_fire', 'urgash_fire_metamagic'], 'abil': [('Fireball', 3, 'dyn', 'dyn'), ('FireStorm', 2, 'dyn', 'dyn')]}], 'resonance': {'path': 'Demon', 'ability': 'AbyssalStorm', 'tier': 5}}, {'slug': 'soulreaver-staff', 'cn': '灵魂掠夺法杖', 'en': 'Soulreaver Staff', 'kind': 'staff', 'wtype': 'Quarterstaff', 'donor': 'SoulreaverStaff', 'shop': 'C2Scroll', 'cost': 46000, 'stock': 1, 'material': None, 'tiers': [{'enh': 5, 'scl': {'Necromancy': 1}, 'sdc': {'Necromancy': 1, 'Illusion': 1, 'Enchantment': 1}}, {'enh': 5, 'scl': {'Necromancy': 1}, 'sdc': {'Necromancy': 2, 'Illusion': 2, 'Enchantment': 2}, 'pen': 5, 'st_desc': {'Intelligence': ('Insight', 2), 'Wisdom': ('Insight', 2), 'Charisma': ('Insight', 2)}}, {'enh': 5, 'scl': {'Necromancy': 2, 'Illusion': 2, 'Enchantment': 2}, 'sdc': {'Necromancy': 3, 'Illusion': 3, 'Enchantment': 3}, 'ddc': {16: 1}, 'pen': 7, 'st_desc': {'Intelligence': ('Insight', 2), 'Wisdom': ('Insight', 2), 'Charisma': ('Insight', 2)}, 'special': ['soulreaver_shock', 'soul_slot_refund_4']}, {'enh': 5, 'scl': {'Necromancy': 3, 'Illusion': 3, 'Enchantment': 3}, 'sdc': {'Necromancy': 3, 'Illusion': 3, 'Enchantment': 3}, 'ddc': {16: 2}, 'pen': 8, 'st_desc': {'Intelligence': ('Insight', 4), 'Wisdom': ('Insight', 4), 'Charisma': ('Insight', 4)}, 'special': ['soulreaver_shock', 'soul_slot_refund_6']}, {'enh': 5, 'scl': {'Necromancy': 4, 'Illusion': 4, 'Enchantment': 4}, 'sdc': {'Necromancy': 4, 'Illusion': 4, 'Enchantment': 4}, 'ddc': {16: 2}, 'pen': 9, 'st_desc': {'Intelligence': ('Insight', 6), 'Wisdom': ('Insight', 6), 'Charisma': ('Insight', 6)}, 'special': ['soulreaver_shock', 'spell_slot_refund', 'masterpiece_metamagic']}], 'resonance': {'path': 'Lich', 'ability': 'CorruptedBlood', 'tier': 5}, 'resonances': [{'path': 'Lich', 'ability': 'CorruptedBlood', 'tier': 5}, {'path': 'Aeon', 'ability': 'ZoneOfPredetermination', 'tier': 5}], 'set_tags': ['NecroWeaponToken'], 'weapon_branch': 'staff'}, {'slug': 'dragonbone-staff', 'cn': '龙骨法杖', 'en': 'Dragonbone Staff', 'kind': 'staff', 'wtype': 'Quarterstaff', 'donor': 'DragonboneStaff', 'shop': 'C2Scroll', 'cost': 44000, 'stock': 1, 'material': None, 'tiers': [{'enh': 5, 'scl': {'Conjuration': 1, 'Necromancy': 1}, 'sdc': {'Conjuration': 1, 'Necromancy': 1}, 'special': ['summon_aura_1']}, {'enh': 5, 'scl': {'Conjuration': 2, 'Necromancy': 2}, 'sdc': {'Conjuration': 2, 'Necromancy': 1}, 'pen': 4, 'st': {'Intelligence': 2, 'Wisdom': 2, 'Charisma': 2}, 'special': ['summon_aura_1', 'dragonbone_spell_save_2']}, {'enh': 5, 'scl': {'Conjuration': 3, 'Necromancy': 3}, 'sdc': {'Conjuration': 3, 'Necromancy': 2}, 'pen': 6, 'st': {'Intelligence': 4, 'Wisdom': 4, 'Charisma': 4}, 'special': ['summon_aura_3', 'dragonbone_spell_save_2'], 'abil': [('LichSummonAbilityTier9', 2, 18, 0)]}, {'enh': 5, 'scl': {'Conjuration': 4, 'Necromancy': 4}, 'sdc': {'Conjuration': 3, 'Necromancy': 3}, 'pen': 7, 'st': {'Intelligence': 5, 'Wisdom': 5, 'Charisma': 5}, 'special': ['summon_aura_4', 'dragonbone_spell_save_2'], 'abil': [('LichSummonAbilityTier9', 2, 20, 0)]}, {'enh': 5, 'scl': {'Conjuration': 5, 'Necromancy': 5}, 'sdc': {'Conjuration': 4, 'Necromancy': 4}, 'pen': 8, 'st': {'Intelligence': 6, 'Wisdom': 6, 'Charisma': 6}, 'special': ['summon_aura_4', 'dragonbone_spell_save_2', 'summon_max_3', 'masterpiece_metamagic'], 'abil': [('LichSummonAbilityTier9', 3, 22, 0)]}], 'resonance': {'path': 'Lich', 'ability': 'SiphonLife', 'tier': 5}, 'resonances': [{'path': 'Lich', 'ability': 'SiphonLife', 'tier': 5}, {'path': 'GoldDragon', 'ability': 'GoldenDragonBreathAbility', 'tier': 5}], 'set_tags': ['NecroWeaponToken'], 'weapon_branch': 'staff'}, {'slug': 'batu-totem', 'cn': '拔都的图腾', 'en': "Batu's Totem", 'kind': 'staff', 'wtype': 'Quarterstaff', 'donor': 'BatusTotem', 'shop': 'C1Barkeep', 'cost': 20000, 'stock': 1, 'material': None, 'tiers': [{'enh': 5, 'scl': {'Evocation': 1}, 'ddc': {1073741824: 2}}, {'enh': 5, 'scl': {'Evocation': 2}, 'ddc': {1073741824: 3}, 'pen': 4, 'feats': ['Disruptive'], 'st': {'Intelligence': 2, 'Wisdom': 2, 'Charisma': 2}}, {'enh': 5, 'scl': {'Evocation': 2}, 'ddc': {1073741824: 3}, 'pen': 6, 'feats': ['Disruptive'], 'st': {'Intelligence': 2, 'Wisdom': 2, 'Charisma': 2}, 'special': ['batu_sonic_pierce', 'batu_shockwave'], 'abil': [('Shout', 1, 'dyn', 'dyn', {'action': 'Swift', 'per_combat': True})]}, {'enh': 5, 'scl': {'Evocation': 3}, 'ddc': {1073741824: 4}, 'die': {1073741824: 2}, 'pen': 7, 'feats': ['Disruptive'], 'st': {'Intelligence': 4, 'Wisdom': 4, 'Charisma': 4}, 'special': ['batu_sonic_pierce', 'batu_shockwave'], 'abil': [('Shout', 1, 'dyn', 'dyn', {'action': 'Swift', 'per_combat': True}), ('ShoutGreater', 2, 'dyn', 'dyn')]}, {'enh': 5, 'scl': {'Evocation': 4}, 'ddc': {1073741824: 5}, 'die': {1073741824: 4}, 'pen': 8, 'feats': ['Disruptive'], 'st': {'Intelligence': 6, 'Wisdom': 6, 'Charisma': 6}, 'special': ['batu_sonic_pierce', 'batu_shockwave', 'batu_sonic_stun_50'], 'abil': [('Shout', 1, 'dyn', 'dyn', {'action': 'Swift', 'per_combat': True}), ('ShoutGreater', 2, 'dyn', 'dyn')]}], 'resonance': {'path': 'Aeon', 'ability': 'AbsoluteOrderFall', 'tier': 5}}, {'slug': 'staff-of-the-tides', 'cn': '潮汐法杖', 'en': 'Staff of the Tides', 'kind': 'staff', 'wtype': 'Quarterstaff', 'donor': 'StaffOfTheTides', 'shop': 'C1Barkeep', 'cost': 22000, 'stock': 1, 'material': None, 'tiers': [{'enh': 5, 'ddc': {4: 2}, 'dcl': {4: 1}}, {'enh': 5, 'ddc': {4: 3}, 'dcl': {4: 2}, 'pen': 4, 'res': {'Cold': 15}, 'st': {'Intelligence': 2, 'Wisdom': 2, 'Charisma': 2}}, {'enh': 5, 'ddc': {4: 4}, 'dcl': {4: 3}, 'pen': 7, 'res': {'Cold': 30}, 'st': {'Intelligence': 2, 'Wisdom': 2, 'Charisma': 2}, 'special': ['tides_pierce_cold_50', 'tides_ice_brittle']}, {'enh': 5, 'ddc': {4: 4}, 'dcl': {4: 3}, 'die': {4: 2}, 'pen': 8, 'res': {'Cold': 30}, 'st': {'Intelligence': 4, 'Wisdom': 4, 'Charisma': 4}, 'special': ['tides_pierce_cold_50', 'tides_ice_brittle', 'ally_aura_cold_20'], 'abil': [('Tsunami', 1, 'dyn', 'dyn', {'action': 'Swift', 'per_combat': True})]}, {'enh': 5, 'ddc': {4: 5}, 'dcl': {4: 4}, 'die': {4: 3}, 'pen': 9, 'res': {'Cold': 50}, 'st': {'Intelligence': 6, 'Wisdom': 6, 'Charisma': 6}, 'special': ['tides_pierce_cold_100', 'tides_ice_brittle', 'ally_aura_cold_20', 'ascendant_element_cold', 'tides_cold_metamagic'], 'abil': [('Tsunami', 1, 'dyn', 'dyn', {'action': 'Swift', 'per_combat': True})]}], 'resonance': {'path': 'Azata', 'ability': 'Waterfall', 'tier': 5}}, {'slug': 'nameless-staff', 'cn': '无名法杖', 'en': 'Nameless Staff', 'kind': 'staff', 'wtype': 'Quarterstaff', 'donor': 'NamelessStaff', 'shop': 'C2Scroll', 'cost': 40000, 'stock': 1, 'material': None, 'tiers': [{'enh': 5, 'sdc': {'Illusion': 2}, 'scl': {'Illusion': 1}}, {'enh': 5, 'sdc': {'Illusion': 3}, 'scl': {'Illusion': 1}, 'dispel': 2}, {'enh': 5, 'sdc': {'Illusion': 4}, 'scl': {'Illusion': 2}, 'pen': 6, 'dispel': 4, 'special': ['nameless_illusion_backlash'], 'abil': [('DispelMagic', 3, 'dyn', 0, {'cl_bonus': 4}), ('DispelMagic', 1, 'dyn', 0, {'cl_bonus': 4, 'action': 'Swift', 'per_combat': True, 'name_cn': '解除魔法（迅捷）', 'force_line': True})]}, {'enh': 5, 'sdc': {'Illusion': 4}, 'scl': {'Illusion': 3}, 'pen': 7, 'dispel': 5, 'st': {'Intelligence': 4, 'Wisdom': 4, 'Charisma': 4}, 'special': ['nameless_illusion_backlash'], 'abil': [('DispelMagic', 3, 'dyn', 0, {'cl_bonus': 4}), ('DispelMagic', 1, 'dyn', 0, {'cl_bonus': 4, 'action': 'Swift', 'per_combat': True, 'name_cn': '解除魔法（迅捷）', 'force_line': True}), ('DispelMagicGreater', 2, 'dyn', 0)]}, {'enh': 5, 'sdc': {'Illusion': 5}, 'scl': {'Illusion': 4}, 'pen': 8, 'dispel': 7, 'st': {'Intelligence': 6, 'Wisdom': 6, 'Charisma': 6}, 'special': ['nameless_illusion_backlash', 'nameless_dispel_blast'], 'abil': [('DispelMagic', 3, 'dyn', 0, {'cl_bonus': 4}), ('DispelMagic', 1, 'dyn', 0, {'cl_bonus': 4, 'action': 'Swift', 'per_combat': True, 'name_cn': '解除魔法（迅捷）', 'force_line': True}), ('DispelMagicGreater', 2, 'dyn', 0)]}], 'resonance': {'path': 'Trickster', 'ability': 'TricksterPhantasmalHealer', 'tier': 5}}, {'slug': 'the-oblivion', 'cn': '湮灭法杖', 'en': 'The Oblivion', 'kind': 'staff', 'wtype': 'Quarterstaff', 'donor': 'TheOblivion', 'shop': 'C3Arsinoe', 'cost': 120000, 'stock': 1, 'material': None, 'tiers': [{'enh': 5, 'scl': {'Abjuration': 2}, 'dispel': 2}, {'enh': 5, 'allcl': 1, 'alldc': 1, 'scl': {'Abjuration': 2}, 'dispel': 4, 'pen': 4}, {'enh': 5, 'allcl': 2, 'alldc': 2, 'scl': {'Abjuration': 2}, 'dispel': 6, 'dispel_active': 6, 'dispel_uses': 1, 'pen': 5, 'special': ['oblivion_greater_dispel', 'oblivion_fail_ac_2']}, {'enh': 5, 'allcl': 3, 'alldc': 2, 'scl': {'Abjuration': 2}, 'st': {'Intelligence': 4, 'Wisdom': 4, 'Charisma': 4}, 'dispel': 8, 'dispel_active': 8, 'dispel_uses': 2, 'pen': 6, 'special': ['oblivion_greater_dispel', 'oblivion_fail_ac_2']}, {'enh': 5, 'allcl': 4, 'alldc': 3, 'scl': {'Abjuration': 3}, 'st': {'Intelligence': 4, 'Wisdom': 4, 'Charisma': 4}, 'st_desc': {'Intelligence': ('Profane', 4), 'Wisdom': ('Profane', 4), 'Charisma': ('Profane', 4)}, 'dispel': 10, 'dispel_active': 10, 'dispel_uses': 3, 'pool': 4, 'pen': 7, 'special': ['oblivion_greater_dispel', 'oblivion_fail_ac_2', 'oblivion_disjunction']}], 'resonance': {'per_path': [('Angel', 'AngelSwordResource'), ('Demon', 'DemonRageResource'), ('Aeon', 'InquisitorBaneResource'), ('Azata', 'AzataPerformanceResource'), ('Lich', 'DeadlyMagicResource'), ('Trickster', 'TricksterFirstAscensionResource'), ('Devil', 'HellsSealResource')], 'base_bonus': 2, 'tier': 5}}, {'slug': 'sword-of-the-griffin', 'cn': '狮鹫之剑', 'en': 'Sword of the Griffin', 'kind': 'melee', 'wtype': 'Longsword', 'donor': 'SwordOfTheGriffin', 'shop': 'PrologueVendor', 'cost': 950, 'stock': 1, 'material': None, 'tiers': [{'enh': 1, 'st_desc': {'AC': ('Sacred', 1)}, 'special': ['griffin_mark']}, {'enh': 2, 'st_desc': {'AC': ('Sacred', 1)}, 'feats': ['CombatReflexes'], 'special': ['griffin_mark']}, {'enh': 3, 'pierce': ['ColdIron', 'Good'], 'st_desc': {'AC': ('Sacred', 1)}, 'feats': ['CombatReflexes'], 'ench': ['Holy'], 'cond': ['Fear'], 'special': ['griffin_mark', 'griffin_counter']}, {'enh': 4, 'pierce': ['ColdIron', 'Good'], 'st_desc': {'AC': ('Sacred', 1)}, 'feats': ['CombatReflexes'], 'ench': ['Holy'], 'cond': ['Fear'], 'aoo': 4, 'special': ['griffin_mark', 'griffin_counter', 'aoo_2d6']}, {'enh': 5, 'pierce': ['ColdIron', 'Good'], 'st_desc': {'AC': ('Sacred', 1)}, 'feats': ['CombatReflexes'], 'ench': ['Holy', 'BaneOutsiderEvil'], 'cond': ['Fear'], 'aoo': 4, 'special': ['griffin_mark', 'griffin_counter', 'griffin_aoo_touch_trip']}], 'resonance': {'path': 'Angel', 'ability': 'AngelSwordEffectBuff', 'tier': 5, 'passive': True}}, {'slug': 'sword-of-the-wolf', 'cn': '恶狼之剑', 'en': 'Sword of the Wolf', 'kind': 'melee', 'wtype': 'Longsword', 'donor': 'SwordOfTheWolf', 'shop': 'PrologueVendor', 'cost': 900, 'stock': 1, 'material': None, 'tiers': [{'enh': 1, 'st': {'AdditionalAttackBonus': 1}, 'special': ['wolf_flank_atk_1']}, {'enh': 2, 'st': {'AdditionalAttackBonus': 1}, 'feats': ['RageFeature'], 'special': ['wolf_flank_atk_1', 'wolf_flank_first_2d6']}, {'enh': 3, 'pierce': ['ColdIron'], 'st': {'AdditionalAttackBonus': 1}, 'st_desc': {'Initiative': ('Insight', 4)}, 'feats': ['RageFeature'], 'special': ['wolf_flank_atk_1', 'wolf_flank_first_2d6', 'wolf_flank_3']}, {'enh': 4, 'pierce': ['ColdIron'], 'st': {'AdditionalAttackBonus': 1}, 'st_desc': {'Initiative': ('Insight', 5)}, 'feats': ['RageFeature'], 'special': ['wolf_flank_atk_1', 'wolf_flank_first_4d6', 'wolf_flank_3']}, {'enh': 5, 'pierce': ['ColdIron'], 'st': {'AdditionalAttackBonus': 1}, 'st_desc': {'Initiative': ('Insight', 6)}, 'feats': ['RageFeature', 'Outflank'], 'ench': ['BaneLiving'], 'special': ['wolf_flank_atk_1', 'wolf_flank_first_4d6', 'wolf_flank_3', 'wolf_flank_5']}], 'resonance': {'path': 'Demon', 'ability': 'DemonRageBuff', 'tier': 5, 'passive': True}}, {'slug': 'iron-feather', 'cn': '铁羽宝剑', 'en': 'Iron Feather', 'kind': 'melee', 'wtype': 'Longsword', 'donor': 'IronFeather', 'shop': 'C1Jorum', 'cost': 18000, 'stock': 1, 'material': 'ColdIron', 'tiers': [{'enh': 1, 'dr': 3, 'st_desc': {'AC': ('Dodge', 2)}}, {'enh': 2, 'dr': 3, 'st_desc': {'AC': ('Dodge', 2)}, 'st': {'SaveFortitude': 1, 'SaveReflex': 1, 'SaveWill': 1}, 'fort': 25, 'special': ['iron_feather_stun']}, {'enh': 3, 'pierce': ['ColdIron', 'Adamantine'], 'dr': 8, 'st_desc': {'AC': ('Dodge', 2)}, 'st': {'SaveFortitude': 1, 'SaveReflex': 1, 'SaveWill': 1}, 'fort': 50, 'special': ['iron_feather_stun', 'iron_feather_downgrade']}, {'enh': 4, 'pierce': ['ColdIron', 'Adamantine'], 'dr': 12, 'st_desc': {'AC': ('Dodge', 2), 'SaveFortitude': ('Sacred', 3), 'SaveReflex': ('Sacred', 3), 'SaveWill': ('Sacred', 3)}, 'st': {'SaveFortitude': 1, 'SaveReflex': 1, 'SaveWill': 1}, 'fort': 75, 'special': ['iron_feather_stun', 'iron_feather_downgrade', 'iron_feather_parry']}, {'enh': 5, 'pierce': ['ColdIron', 'Adamantine'], 'dr': 15, 'st_desc': {'AC': ('Dodge', 2), 'SaveFortitude': ('Sacred', 3), 'SaveReflex': ('Sacred', 3), 'SaveWill': ('Sacred', 3)}, 'st': {'SaveFortitude': 1, 'SaveReflex': 1, 'SaveWill': 1}, 'fort': 100, 'crit_imm': True, 'imm_prec': True, 'special': ['iron_feather_stun', 'iron_feather_downgrade', 'iron_feather_parry', 'crit_multiplier_plus_one', 'iron_feather_reflect_lethal']}], 'resonance': None}, {'slug': 'angelic-alliance', 'cn': '天使联盟', 'en': 'Angelic Alliance', 'kind': 'melee', 'wtype': 'Estoc', 'donor': 'AngelicAlliance', 'shop': 'C3Arsinoe', 'cost': 110000, 'stock': 1, 'material': None, 'tiers': [{'enh': 2, 'pierce': ['ColdIron'], 'special': ['holy_sweep_1d6', 'ally_aura_sacred_1']}, {'enh': 3, 'pierce': ['ColdIron'], 'special': ['holy_sweep_2d6', 'ally_aura_sacred_2']}, {'enh': 4, 'pierce': ['ColdIron', 'Adamantine'], 'special': ['holy_sweep_2d6', 'ally_aura_sacred_3'], 'abil': [('AngelFortressOfTheFaithful', 2, 18, 0)]}, {'enh': 5, 'pierce': ['ColdIron', 'Adamantine'], 'ench': ['Holy'], 'special': ['holy_sweep_2d6', 'ally_aura_sacred_4', 'breath_of_life_rescue'], 'abil': [('AngelFortressOfTheFaithful', 2, 18, 0)]}, {'enh': 6, 'pierce': ['ColdIron', 'Adamantine'], 'ench': ['Holy'], 'special': ['holy_sweep_2d6', 'ally_aura_sacred_5', 'breath_of_life_rescue', 'crit_smiting_dispel_25'], 'abil': [('AngelFortressOfTheFaithful', 2, 18, 0), ('AngelArmyOfHeaven', 1, 20, 0)]}], 'resonance': {'path': 'Angel', 'ability': 'AngelSunMarked', 'tier': 5}}, {'slug': 'souldrinker', 'cn': '摄魂者', 'en': 'Souldrinker', 'kind': 'melee', 'wtype': 'Scimitar', 'donor': 'Souldrinker', 'shop': 'C2Wilcer', 'cost': 52000, 'stock': 1, 'material': None, 'tiers': [{'enh': 1, 'st': {'AdditionalAttackBonus': 1}, 'special': ['soul_neg_1d4']}, {'enh': 2, 'st': {'AdditionalAttackBonus': 1}, 'energy': [('NegativeEnergy', 1, 'D6')], 'special': ['soul_shield_drain']}, {'enh': 3, 'pierce': ['Evil', 'ColdIron'], 'st': {'AdditionalAttackBonus': 1}, 'energy': [('NegativeEnergy', 1, 'D6')], 'special': ['soul_shield_drain', 'soul_neg_level_3', 'kill_fast_healing_8']}, {'enh': 4, 'pierce': ['Evil', 'ColdIron'], 'st': {'AdditionalAttackBonus': 1}, 'energy': [('NegativeEnergy', 2, 'D6')], 'special': ['soul_shield_drain', 'soul_neg_level_3', 'kill_fast_healing_8']}, {'enh': 5, 'pierce': ['Evil', 'ColdIron'], 'st': {'AdditionalAttackBonus': 1}, 'energy': [('NegativeEnergy', 3, 'D6')], 'special': ['soul_shield_drain', 'soul_neg_level_5', 'kill_fast_healing_8', 'hit_force_2d6', 'soul_steal_shield_4d6']}], 'resonance': {'path': 'Lich', 'ability': 'VampiricBlade', 'tier': 5}, 'set_tags': ['NecroWeaponToken'], 'weapon_branch': 'sword'}, {'slug': 'blade-of-binding', 'cn': '束缚之刃', 'en': 'Blade of Binding', 'kind': 'melee', 'wtype': 'Scimitar', 'donor': 'BladeOfBinding', 'shop': 'C2Wilcer', 'cost': 48000, 'stock': 1, 'material': 'Adamantine', 'tiers': [{'enh': 1, 'special': ['sweep', 'binding_anchor_slow5']}, {'enh': 2, 'special': ['sweep', 'binding_anchor_slow5', 'charge_2d6_force', 'aoo_2d6_force']}, {'enh': 3, 'pierce': ['ColdIron', 'Law'], 'special': ['sweep', 'binding_anchor_slow5', 'binding_shackle_anchor', 'binding_first_3d6_force', 'charge_2d6_force', 'aoo_2d6_force']}, {'enh': 4, 'pierce': ['ColdIron', 'Law'], 'special': ['sweep', 'binding_anchor_slow5', 'binding_shackle_anchor', 'binding_first_3d6_force', 'charge_4d6_force', 'aoo_4d6_force'], 'abil': [('SummonMonsterVIISingle', 2, 18, 0, {'action': 'Swift'})]}, {'enh': 5, 'pierce': ['ColdIron', 'Law'], 'special': ['sweep', 'binding_anchor_slow5', 'binding_shackle_anchor', 'binding_first_3d6_force', 'charge_4d6_force', 'aoo_4d6_force', 'charge_extra_attack', 'binding_team_res_2d6'], 'abil': [('SummonMonsterVIISingle', 2, 18, 0, {'action': 'Swift'})]}], 'resonance': None}, {'slug': 'edge-of-chaos', 'cn': '混沌利刃', 'en': 'Edge of Chaos', 'kind': 'melee', 'wtype': 'Longsword', 'donor': 'EdgeOfChaos', 'shop': 'C1Jorum', 'cost': 20000, 'stock': 1, 'material': None, 'tiers': [{'enh': 1, 'st': {'AdditionalAttackBonus': 1}, 'special': ['chaos_1d4']}, {'enh': 2, 'st': {'AdditionalAttackBonus': 1}, 'st_desc': {'SaveFortitude': ('Luck', 2), 'SaveReflex': ('Luck', 2), 'SaveWill': ('Luck', 2)}, 'special': ['chaos_1d4']}, {'enh': 3, 'pierce': ['ColdIron', 'Chaos'], 'ench': ['Anarchic', 'GhostTouch'], 'st': {'AdditionalAttackBonus': 1}, 'st_desc': {'SaveFortitude': ('Luck', 2), 'SaveReflex': ('Luck', 2), 'SaveWill': ('Luck', 2)}, 'special': ['chaos_1d4', 'chaos_unbalance']}, {'enh': 4, 'pierce': ['ColdIron', 'Chaos'], 'ench': ['Anarchic', 'GhostTouch'], 'st': {'AdditionalAttackBonus': 1}, 'st_desc': {'SaveFortitude': ('Luck', 3), 'SaveReflex': ('Luck', 3), 'SaveWill': ('Luck', 3)}, 'special': ['chaos_1d4', 'chaos_unbalance', 'hit_force_2d6']}, {'enh': 5, 'pierce': ['ColdIron', 'Chaos'], 'ench': ['Anarchic', 'GhostTouch'], 'st': {'AdditionalAttackBonus': 1}, 'st_desc': {'SaveFortitude': ('Luck', 4), 'SaveReflex': ('Luck', 4), 'SaveWill': ('Luck', 4)}, 'special': ['chaos_1d4', 'chaos_unbalance', 'hit_force_2d6', 'chaos_crit_hammer_steal']}], 'resonance': None}, {'slug': 'arachne', 'cn': '阿拉克尼宝剑', 'en': 'Arachne', 'kind': 'melee', 'wtype': 'Longsword', 'donor': 'Arachne', 'shop': 'C1Jorum', 'cost': 19000, 'stock': 1, 'material': 'ColdIron', 'tiers': [{'enh': 1, 'st': {'AC': 1}, 'special': ['arachne_silk_2']}, {'enh': 2, 'st': {'AC': 1}, 'ench': ['Cruel'], 'special': ['arachne_silk_2', 'arachne_debuff_atk_2']}, {'enh': 3, 'pierce': ['ColdIron'], 'st': {'AC': 1}, 'ench': ['Cruel'], 'special': ['arachne_silk_2', 'arachne_debuff_atk_2', 'arachne_web_swift']}, {'enh': 4, 'pierce': ['ColdIron'], 'st': {'AC': 1}, 'ench': ['Cruel'], 'special': ['arachne_silk_2', 'arachne_debuff_atk_2', 'arachne_web_swift', 'arachne_crit_slow_28']}, {'enh': 5, 'pierce': ['ColdIron'], 'st': {'AC': 1}, 'ench': ['Cruel', 'Heartseeker'], 'special': ['arachne_silk_2', 'arachne_debuff_atk_2', 'arachne_web_swift', 'arachne_crit_slow_28', 'arachne_crit_paralyze']}], 'resonance': None}, {'slug': 'sword-of-whistlebone', 'cn': '惠索朋之剑', 'en': 'Sword of Whistlebone', 'kind': 'melee', 'wtype': 'Longsword', 'donor': 'SwordOfWhistlebone', 'shop': 'C1Jorum', 'cost': 17000, 'stock': 1, 'material': None, 'tiers': [{'enh': 1, 'st': {'AdditionalAttackBonus': 1}, 'special': ['bleed_1d6']}, {'enh': 2, 'st': {'AdditionalAttackBonus': 1}, 'special': ['bleed_2d6', 'whistle_regen_half']}, {'enh': 3, 'pierce': ['ColdIron'], 'st': {'AdditionalAttackBonus': 1}, 'st_desc': {'SaveFortitude': ('Insight', 2), 'SaveReflex': ('Insight', 2), 'SaveWill': ('Insight', 2)}, 'special': ['bleed_2d6', 'whistle_regen_half', 'whistle_fort_ac_drain']}, {'enh': 4, 'pierce': ['ColdIron'], 'st': {'AdditionalAttackBonus': 1}, 'st_desc': {'SaveFortitude': ('Insight', 4), 'SaveReflex': ('Insight', 4), 'SaveWill': ('Insight', 4)}, 'special': ['bleed_3d6', 'whistle_regen_half', 'whistle_fort_ac_drain']}, {'enh': 5, 'pierce': ['ColdIron'], 'st': {'AdditionalAttackBonus': 1}, 'st_desc': {'SaveFortitude': ('Insight', 4), 'SaveReflex': ('Insight', 4), 'SaveWill': ('Insight', 4)}, 'special': ['bleed_5d6', 'whistle_regen_half', 'whistle_fort_ac_drain', 'whistle_crit_detonate']}], 'resonance': None}, {'slug': 'malathua-cleaver', 'cn': '马拉苏阿切肉刀', 'en': "Malathua's Cleaver", 'kind': 'melee', 'wtype': 'Scimitar', 'donor': 'MalathuaCleaver', 'shop': 'C2Wilcer', 'cost': 50000, 'stock': 1, 'material': None, 'tiers': [{'enh': 1, 'special': ['crit_multiplier_plus_one', 'sweep']}, {'enh': 2, 'ench': ['Bleed'], 'special': ['crit_multiplier_plus_one', 'sweep', 'cleaver_shatter_6']}, {'enh': 3, 'pierce': ['ColdIron', 'Adamantine'], 'ench': ['Bleed'], 'special': ['crit_multiplier_plus_one', 'crit_range_plus_one', 'sweep', 'cleaver_shatter_8', 'cleaver_combo', 'cleaver_frenzy_2']}, {'enh': 4, 'pierce': ['ColdIron', 'Adamantine'], 'ench': ['Bleed'], 'st': {'AdditionalDamage': 6}, 'special': ['crit_multiplier_plus_two', 'crit_range_plus_one', 'sweep', 'cleaver_shatter_8', 'cleaver_combo', 'cleaver_frenzy_2']}, {'enh': 5, 'pierce': ['ColdIron', 'Adamantine'], 'ench': ['Bleed'], 'st': {'AdditionalDamage': 6}, 'special': ['crit_multiplier_plus_two', 'crit_range_plus_one', 'sweep', 'cleaver_shatter_8', 'cleaver_combo', 'cleaver_frenzy_2', 'battle_inspiration', 'active_smiting_2', 'crit_smiting_phys_2'], 'abil': [('KiExtraAttack', 3, 20, 0)]}], 'resonance': None}, {'slug': 'sword-of-the-pirate-king', 'cn': '海盗王之宝剑', 'en': 'Sword of the Pirate King', 'kind': 'melee', 'wtype': 'Scimitar', 'donor': 'SwordOfThePirateKing', 'shop': 'C2Wilcer', 'cost': 46000, 'stock': 1, 'material': None, 'tiers': [{'enh': 1, 'st_desc': {'AC': ('Dodge', 2)}, 'special': ['pirate_opening_1d6']}, {'enh': 2, 'st_desc': {'AC': ('Dodge', 2), 'Initiative': ('Insight', 3)}, 'special': ['pirate_opening_1d6', 'pirate_r1_atk_3']}, {'enh': 3, 'pierce': ['ColdIron'], 'st': {'Speed': 10}, 'st_desc': {'AC': ('Dodge', 2), 'Initiative': ('Insight', 3)}, 'special': ['pirate_opening_1d6', 'pirate_r1_atk_3', 'pirate_haste_strip_2'], 'abil': [('Haste', 3, 15, 0, {'action': 'Swift'})]}, {'enh': 4, 'pierce': ['ColdIron'], 'ench': ['GhostTouch'], 'st': {'Speed': 20}, 'st_desc': {'AC': ('Dodge', 2), 'Initiative': ('Insight', 6)}, 'special': ['pirate_opening_1d6', 'pirate_r1_atk_3', 'pirate_haste_strip_2'], 'abil': [('Haste', 3, 15, 0, {'action': 'Swift'})]}, {'enh': 5, 'pierce': ['ColdIron'], 'ench': ['GhostTouch'], 'st': {'Speed': 20}, 'st_desc': {'AC': ('Dodge', 2), 'Initiative': ('Insight', 6)}, 'special': ['pirate_opening_1d6', 'pirate_r1_atk_3', 'pirate_haste_strip_2', 'pirate_r1_extra_atk', 'pirate_crit_team_buff'], 'abil': [('Haste', 3, 15, 0, {'action': 'Swift'})]}], 'resonance': None}, {'slug': 'silksword-of-the-kirin', 'cn': '麒麟软剑', 'en': 'Silksword of the Kirin', 'kind': 'melee', 'wtype': 'Scimitar', 'donor': 'SilkswordOfTheKirin', 'shop': 'C3Exotic', 'cost': 95000, 'stock': 1, 'material': None, 'tiers': [{'enh': 2, 'st': {'AdditionalAttackBonus': 2, 'AdditionalDamage': 2}, 'res': {'Cold': 10}}, {'enh': 3, 'st': {'AdditionalAttackBonus': 2, 'AdditionalDamage': 2}, 'res': {'Cold': 10}, 'ench': ['Frost'], 'special': ['kirin_chill']}, {'enh': 4, 'pierce': ['ColdIron'], 'st': {'AdditionalAttackBonus': 2, 'AdditionalDamage': 2}, 'res': {'Cold': 10}, 'ench': ['ElderFrost'], 'special': ['kirin_chill', 'ascendant_element_cold', 'kirin_cold_2d6_4d6'], 'abil': [('DimensionDoor', 2, 15, 0, {'action': 'Swift'})]}, {'enh': 5, 'pierce': ['ColdIron'], 'st': {'AdditionalAttackBonus': 2, 'AdditionalDamage': 2, 'Speed': 15}, 'res': {'Cold': 25}, 'ench': ['ElderFrost'], 'special': ['kirin_chill', 'ascendant_element_cold', 'kirin_cold_2d6_4d6', 'evasion'], 'abil': [('DimensionDoor', 2, 15, 0, {'action': 'Swift'})]}, {'enh': 6, 'pierce': ['ColdIron'], 'st': {'AdditionalAttackBonus': 2, 'AdditionalDamage': 2, 'Speed': 15}, 'res': {'Cold': 25}, 'ench': ['ElderFrost'], 'special': ['kirin_chill', 'ascendant_element_cold', 'kirin_cold_2d6_6d6', 'evasion', 'kirin_ice_prison_burst'], 'abil': [('DimensionDoor', 2, 15, 0, {'action': 'Swift'})]}], 'resonance': None}, {'slug': 'perfect-silksword', 'cn': '完美软剑', 'en': 'Perfect Silksword', 'kind': 'melee', 'wtype': 'Scimitar', 'donor': 'PerfectSilksword', 'shop': 'C3Exotic', 'cost': 98000, 'stock': 1, 'material': None, 'tiers': [{'enh': 2, 'st_desc': {'AdditionalAttackBonus': ('Circumstance', 2)}, 'st': {'AdditionalDamage': 2}}, {'enh': 3, 'st_desc': {'AdditionalAttackBonus': ('Circumstance', 2)}, 'st': {'AdditionalDamage': 2}, 'special': ['flawless_opening_2']}, {'enh': 4, 'pierce': ['ColdIron', 'Adamantine'], 'ench': ['Keen'], 'st_desc': {'AdditionalAttackBonus': ('Circumstance', 2)}, 'st': {'AdditionalDamage': 2}, 'special': ['flawless_opening_3', 'seeing_gap_touch_1']}, {'enh': 5, 'pierce': ['ColdIron', 'Adamantine'], 'ench': ['Keen'], 'feats': ['ImprovedCritical'], 'st_desc': {'AdditionalAttackBonus': ('Circumstance', 2)}, 'st': {'AdditionalDamage': 2}, 'special': ['flawless_opening_3', 'seeing_gap_touch_1', 'break_defect']}, {'enh': 6, 'pierce': ['ColdIron', 'Adamantine'], 'ench': ['Keen'], 'feats': ['ImprovedCritical'], 'st_desc': {'AdditionalAttackBonus': ('Circumstance', 2)}, 'st': {'AdditionalDamage': 2}, 'special': ['crit_range_plus_one', 'flawless_opening_3', 'seeing_gap_touch_2', 'break_defect', 'weakness_sense']}], 'resonance': None}, {'slug': 'assassins-blade', 'cn': '刺客之刃', 'en': "Assassin's Blade", 'kind': 'melee', 'wtype': 'Scimitar', 'donor': 'AssassinsBlade', 'shop': 'PrologueVendor', 'cost': 1000, 'stock': 1, 'material': None, 'tiers': [{'enh': 1, 'st': {'AdditionalAttackBonus': 1, 'SkillStealth': 4}}, {'enh': 2, 'st': {'AdditionalAttackBonus': 1, 'SkillStealth': 4}, 'feats': ['WeaponFinesse'], 'special': ['dex_damage_scimitar']}, {'enh': 3, 'pierce': ['ColdIron', 'Chaos', 'Law'], 'ench': ['Cruel'], 'st': {'AdditionalAttackBonus': 1, 'SkillStealth': 4}, 'feats': ['WeaponFinesse'], 'special': ['dex_damage_scimitar', 'assassin_pierce_imm'], 'abil': [('InvisibilityGreater', 3, 15, 0, {'action': 'Swift'})]}, {'enh': 4, 'pierce': ['ColdIron', 'Chaos', 'Law'], 'ench': ['Cruel', 'Heartseeker'], 'st': {'AdditionalAttackBonus': 1, 'SkillStealth': 4}, 'feats': ['WeaponFinesse'], 'special': ['dex_damage_scimitar', 'assassin_pierce_imm', 'assassin_force_3d6'], 'abil': [('InvisibilityGreater', 3, 15, 0, {'action': 'Swift'})]}, {'enh': 5, 'pierce': ['ColdIron', 'Chaos', 'Law'], 'ench': ['Cruel', 'Heartseeker'], 'st': {'AdditionalAttackBonus': 1, 'SkillStealth': 4}, 'feats': ['WeaponFinesse'], 'special': ['dex_damage_scimitar', 'assassin_pierce_imm', 'assassin_force_5d6', 'assassin_auto_crit_opener'], 'abil': [('InvisibilityGreater', 3, 15, 0, {'action': 'Swift'})]}], 'resonance': None}, {'slug': 'edge-of-balance', 'cn': '平衡利刃', 'en': 'Edge of Balance', 'kind': 'melee', 'wtype': 'Scimitar', 'donor': 'EdgeOfBalance', 'shop': 'C1Jorum', 'cost': 21000, 'stock': 1, 'material': None, 'tiers': [{'enh': 1, 'st': {'BaseAttackBonus': 1}}, {'enh': 2, 'st': {'BaseAttackBonus': 1}, 'st_desc': {'SaveWill': ('Insight', 2)}, 'special': ['balance_unbalance_1']}, {'enh': 3, 'pierce': ['ColdIron', 'Law'], 'st': {'BaseAttackBonus': 1}, 'st_desc': {'SaveWill': ('Insight', 2)}, 'ench': ['Axiomatic'], 'special': ['balance_unbalance_1', 'balance_dispel_18']}, {'enh': 4, 'pierce': ['ColdIron', 'Law'], 'st': {'BaseAttackBonus': 1}, 'st_desc': {'SaveWill': ('Insight', 4)}, 'ench': ['Axiomatic'], 'special': ['balance_unbalance_1', 'balance_dispel_18', 'balance_crit_dispel_23']}, {'enh': 5, 'pierce': ['ColdIron', 'Law'], 'st': {'BaseAttackBonus': 1}, 'st_desc': {'SaveWill': ('Insight', 4)}, 'ench': ['Axiomatic'], 'special': ['balance_unbalance_1', 'balance_dispel_18', 'balance_crit_steal_28']}], 'resonance': {'path': 'Aeon', 'ability': 'AbsoluteOrderHalt', 'tier': 5}}, {'slug': 'sword-of-nemesis', 'cn': '复仇之刃', 'en': 'Sword of Nemesis', 'kind': 'melee', 'wtype': 'Scimitar', 'donor': 'SwordOfNemesis', 'shop': 'C2Wilcer', 'cost': 54000, 'stock': 1, 'material': None, 'tiers': [{'enh': 1, 'st': {'AdditionalAttackBonus': 1}, 'special': ['nemesis_ally_mark']}, {'enh': 2, 'st': {'AdditionalAttackBonus': 1}, 'ench': ['Shock'], 'special': ['nemesis_ally_mark', 'nemesis_fury_4']}, {'enh': 3, 'pierce': ['ColdIron'], 'st': {'AdditionalAttackBonus': 1}, 'ench': ['ElderShock'], 'special': ['nemesis_ally_mark', 'nemesis_fury_5', 'ascendant_element_electricity']}, {'enh': 4, 'pierce': ['ColdIron'], 'st': {'AdditionalAttackBonus': 1}, 'ench': ['ElderShock'], 'special': ['nemesis_ally_mark', 'nemesis_fury_5', 'ascendant_element_electricity']}, {'enh': 5, 'pierce': ['ColdIron'], 'st': {'AdditionalAttackBonus': 1}, 'ench': ['ElderShock', 'BaneOutsiderEvil'], 'special': ['nemesis_ally_mark', 'nemesis_fury_5', 'ascendant_element_electricity']}], 'resonance': {'path': 'Demon', 'ability': None, 'tier': 5, 'rage_plus': 2}}, {'slug': 'dragon-flame-tongue', 'cn': '炎龙火舌', 'en': 'Dragon Flame Tongue', 'kind': 'melee', 'wtype': 'Longsword', 'donor': 'DragonFlameTongue', 'shop': 'C1Jorum', 'cost': 22000, 'stock': 1, 'material': None, 'tiers': [{'enh': 1, 'st': {'AdditionalAttackBonus': 1}, 'special': ['flame_mark_3']}, {'enh': 2, 'st': {'AdditionalAttackBonus': 1}, 'ench': ['Flaming'], 'special': ['flame_mark_3']}, {'enh': 3, 'pierce': ['ColdIron'], 'st': {'AdditionalAttackBonus': 1}, 'ench': ['Flaming'], 'special': ['flame_mark_3', 'flame_crit_kill_fireball', 'flame_pierce_res_vuln25']}, {'enh': 4, 'pierce': ['ColdIron'], 'st': {'AdditionalAttackBonus': 1}, 'ench': ['FlameBurst'], 'special': ['flame_mark_3', 'flame_crit_kill_fireball', 'flame_pierce_res_vuln25', 'flame_first_hit_4d6']}, {'enh': 5, 'pierce': ['ColdIron'], 'st': {'AdditionalAttackBonus': 1}, 'ench': ['ElderFlaming', 'BaneOutsiderEvil'], 'special': ['flame_mark_3', 'flame_crit_kill_fireball', 'flame_imm_ignore_vuln25', 'flame_first_hit_4d6', 'ascendant_element_fire', 'flame_ash_storm_1']}], 'resonance': None}, {'slug': 'titan-trident', 'cn': '泰坦三叉戟', 'en': "Titan's Trident", 'kind': 'melee', 'wtype': 'Trident', 'donor': 'TridentPlus2', 'shop': 'C2Wilcer', 'cost': 38000, 'stock': 1, 'material': None, 'static': {'enh': 4, 'pierce': ['ColdIron'], 'van_ench': ['Shock2d6'], 'scl': {'Evocation': 2}, 'dcl': {8: 3}, 'ddc': {8: 2}, 'die': {8: 2}, 'cond': ['Stunned', 'Paralyzed'], 'res': {'Electricity': 30}, 'abil': [('LightningBolt', 3, 18, 28, {'action': 'Swift'})], 'special': ['titan_lightning_2d6_bounce']}, 'resonance': None}, {'slug': 'dwarven-crossbow', 'cn': '矮人弩', 'en': 'Dwarven Crossbow', 'kind': 'melee', 'wtype': 'HeavyCrossbow', 'donor': 'HeavyCrossbow', 'shop': 'C3Exotic', 'cost': 90000, 'stock': 1, 'material': None, 'static': {'enh': 5, 'pierce': ['ColdIron', 'Adamantine'], 'ench': ['Keen'], 'damage_dice': (2, 10), 'range_ft': 70, 'st_desc': {'Initiative': ('Insight', 6)}, 'special': ['crit_multiplier_plus_one', 'first_shot_double_bolt', 'dwarven_ignore_armor_5', 'dwarven_touch_sniper']}, 'resonance': None}, {'slug': 'shadow-axe', 'cn': '暗影斧头', 'en': 'Shadow Axe', 'kind': 'melee', 'wtype': 'Battleaxe', 'donor': 'BattleaxePlus5', 'shop': 'C3Exotic', 'cost': 92000, 'stock': 1, 'material': 'ColdIron', 'static': {'enh': 5, 'pierce': ['ColdIron', 'Adamantine', 'Good', 'Chaos', 'Law', 'Evil'], 'ench': ['GhostTouch', 'Keen'], 'st_desc': {'AdditionalAttackBonus': ('Insight', 4)}, 'conceal': 'Partial', 'special': ['hit_force_4d6', 'crit_multiplier_plus_one', 'shadow_axe_crit_invis_touch']}, 'resonance': None}, {'slug': 'staff-of-sar-aggreth', 'cn': '萨-艾格里忒法杖', 'en': 'Staff of Sar-Aggreth', 'kind': 'staff', 'wtype': 'Quarterstaff', 'donor': 'StaffOfSarAggreth', 'shop': 'C2Scroll', 'cost': 43000, 'stock': 1, 'material': None, 'tiers': [{'enh': 5, 'allcl': 1, 'alldc': 1}, {'enh': 5, 'allcl': 2, 'alldc': 1, 'st': {'Intelligence': 2, 'Wisdom': 2, 'Charisma': 2}}, {'enh': 5, 'allcl': 3, 'alldc': 2, 'st': {'Intelligence': 4, 'Wisdom': 4, 'Charisma': 4}, 'pen': 5, 'special': ['lesser_extend_metamagic', 'sar_double_duration']}, {'enh': 5, 'allcl': 4, 'alldc': 3, 'st': {'Intelligence': 4, 'Wisdom': 4, 'Charisma': 4}, 'st_desc': {'Intelligence': ('Sacred', 2), 'Wisdom': ('Sacred', 2), 'Charisma': ('Sacred', 2)}, 'pen': 6, 'special': ['lesser_extend_metamagic', 'sar_double_duration'], 'abil': [('HeroicInvocation', 1, 'dyn', 0)]}, {'enh': 5, 'allcl': 5, 'alldc': 4, 'st': {'Intelligence': 4, 'Wisdom': 4, 'Charisma': 4}, 'st_desc': {'Intelligence': ('Sacred', 4), 'Wisdom': ('Sacred', 4), 'Charisma': ('Sacred', 4)}, 'pen': 7, 'special': ['greater_extend_metamagic_5', 'sar_double_duration', 'sar_team_shield_15'], 'abil': [('HeroicInvocation', 1, 'dyn', 0)]}], 'resonance': None}, {'slug': 'staff-of-ashas-eightfold', 'cn': '亚莎八蛇杖', 'en': "Staff of Asha's Eightfold", 'kind': 'staff', 'wtype': 'Quarterstaff', 'donor': 'StaffOfAshasEightfold', 'shop': 'C3Arsinoe', 'cost': 108000, 'stock': 1, 'material': None, 'tiers': [{'enh': 5, 'pen': 4}, {'enh': 5, 'allcl': 2, 'alldc': 1, 'pen': 4, 'st': {'Intelligence': 2, 'Wisdom': 2, 'Charisma': 2}}, {'enh': 5, 'allcl': 3, 'alldc': 2, 'pen': 7, 'st': {'Intelligence': 2, 'Wisdom': 2, 'Charisma': 2}, 'st_desc': {'Intelligence': ('Sacred', 2), 'Wisdom': ('Sacred', 2), 'Charisma': ('Sacred', 2)}, 'special': ['lesser_asha_metamagic']}, {'enh': 5, 'allcl': 4, 'alldc': 3, 'pen': 8, 'st': {'Intelligence': 3, 'Wisdom': 3, 'Charisma': 3}, 'st_desc': {'Intelligence': [('Sacred', 3), ('Profane', 2)], 'Wisdom': [('Sacred', 3), ('Profane', 2)], 'Charisma': [('Sacred', 3), ('Profane', 2)]}, 'special': ['lesser_asha_metamagic']}, {'enh': 5, 'allcl': 5, 'alldc': 4, 'pen': 9, 'st': {'Intelligence': 4, 'Wisdom': 4, 'Charisma': 4}, 'st_desc': {'Intelligence': [('Sacred', 4), ('Profane', 4)], 'Wisdom': [('Sacred', 4), ('Profane', 4)], 'Charisma': [('Sacred', 4), ('Profane', 4)]}, 'special': ['reroll_sr', 'empower_maximize_metamagic']}], 'resonance': {'path': 'Aeon', 'ability': 'TrueForm', 'tier': 5}}, {'slug': 'staff-of-cleansing', 'cn': '净化法杖', 'en': 'Staff of Cleansing', 'kind': 'staff', 'wtype': 'Quarterstaff', 'donor': 'StaffOfCleansing', 'shop': 'C2Scroll', 'cost': 41000, 'stock': 1, 'material': None, 'tiers': [{'enh': 5, 'scl': {'Abjuration': 2}, 'st_desc': {'SaveFortitude': ('Sacred', 1), 'SaveReflex': ('Sacred', 1), 'SaveWill': ('Sacred', 1)}}, {'enh': 5, 'scl': {'Abjuration': 3}, 'dispel': 2, 'st_desc': {'SaveFortitude': ('Sacred', 2), 'SaveReflex': ('Sacred', 2), 'SaveWill': ('Sacred', 2), 'Wisdom': ('Sacred', 2), 'Charisma': ('Sacred', 2)}}, {'enh': 5, 'scl': {'Abjuration': 4}, 'dispel': 4, 'st_desc': {'SaveFortitude': ('Sacred', 2), 'SaveReflex': ('Sacred', 2), 'SaveWill': ('Sacred', 2), 'Wisdom': ('Sacred', 4), 'Charisma': ('Sacred', 4)}, 'special': ['cleansing_break_wide'], 'abil': [('BreakEnchantment', 3, 18, 0, {'action': 'Swift', 'dispel_max_sl': 0, 'target_allies': True}), ('DispelMagic', 2, 'dyn', 0, {'cl_bonus': 4})]}, {'enh': 5, 'scl': {'Abjuration': 5}, 'dispel': 6, 'st_desc': {'SaveFortitude': ('Sacred', 2), 'SaveReflex': ('Sacred', 2), 'SaveWill': ('Sacred', 2), 'Wisdom': ('Sacred', 5), 'Charisma': ('Sacred', 5)}, 'special': ['cleansing_break_wide'], 'abil': [('BreakEnchantment', 3, 22, 0, {'action': 'Swift', 'dispel_max_sl': 0, 'target_allies': True}), ('DispelMagic', 2, 'dyn', 0, {'cl_bonus': 4})]}, {'enh': 5, 'scl': {'Abjuration': 5}, 'dispel': 8, 'st_desc': {'SaveFortitude': ('Sacred', 2), 'SaveReflex': ('Sacred', 2), 'SaveWill': ('Sacred', 2), 'Wisdom': ('Sacred', 6), 'Charisma': ('Sacred', 6)}, 'special': ['cleansing_break_wide', 'ally_aura_cleansing_v', 'cleansing_aura_sr'], 'abil': [('BreakEnchantment', 3, 25, 0, {'action': 'Swift', 'dispel_max_sl': 0, 'target_allies': True}), ('DispelMagic', 2, 'dyn', 0, {'cl_bonus': 4}), ('DispelMagicGreater', 2, 'dyn', 0, {'action': 'Swift'})]}], 'resonance': {'path': 'Angel', 'ability': 'AngelCleansingFlames', 'tier': 5}}, {'slug': 'staff-of-heaven', 'cn': '天界法杖', 'en': 'Celestial Staff', 'kind': 'staff', 'wtype': 'Quarterstaff', 'donor': 'StaffOfHeaven', 'shop': 'C3Arsinoe', 'cost': 105000, 'stock': 1, 'material': None, 'model_asset': 'b7d841855b0c7e84abcc317644abdb4b', 'static': {'enh': 5, 'allcl': 3, 'scl': {'Abjuration': 3, 'Conjuration': 3}, 'alldc': 2, 'st_desc': {'Intelligence': ('Sacred', 4), 'Wisdom': ('Sacred', 4), 'Charisma': ('Sacred', 4)}, 'special': ['ally_aura_celestial', 'celestial_save_ally']}, 'resonance': None}, {'slug': 'cloak-of-sandro', 'cn': '桑德罗的斗篷', 'en': 'Cloak of Sandro', 'kind': 'equipment', 'wtype': None, 'donor': 'CloakOfMorta', 'ee': 'b1a58056f1fd4ffb8249a61cac9dbb71', 'shop': 'C1Barkeep', 'cost': 32000, 'stock': 1, 'material': None, 'static': {'st_desc': {'SaveFortitude': ('Resistance', 4), 'SaveReflex': ('Resistance', 4), 'SaveWill': ('Resistance', 4)}, 'slots': [(3, [1, 2, 3]), (2, [4, 5, 6]), (1, [7, 8, 9, 10])], 'sdc': {'Necromancy': 3}, 'ddc': {16: 3}, 'pen': 4, 'special': ['undead_bloodline_range', 'sandro_cloak_undead_mind', 'sandro_cloak_drain']}, 'resonance': None, 'set_tags': ['UndeadKingSet']}]


NECRO_ITEMS = [
    {
        'slug': 'cloak-of-the-lich',
        'cn': '尸巫斗篷',
        'en': 'Cloak of the Lich',
        'kind': 'shoulders',
        'wtype': None,
        'donor': 'Artifact_LichCloakItem',
        'shop': 'C3Arsinoe',
        'cost': 98000,
        'stock': 1,
        'material': None,
        'cr': 18,
        'ee': 'e1aca21e1207461195f4f6e7f9d5f413',
        'ramp': 0,
        'set_tags': ['LichSet'],
        'static': {
            'st_desc': {
                'SaveFortitude': ('Resistance', 7),
                'SaveReflex': ('Resistance', 7),
                'SaveWill': ('Resistance', 7),
            },
            'imm_stat_dmg': True,
            'imm_drain': True,
            'res': {'NegativeEnergy': 30},
            'sdc': {'Necromancy': ('Insight', 2), 'Conjuration': ('Insight', 2)},
            'special': ['lich_cloak_enemy_save_aura'],
        },
        'resonance': None,
    },
    {
        'slug': 'libram-of-last-rites',
        'cn': '临终祈祷圣契',
        'en': 'Libram of Last Rites',
        'kind': 'belt',
        'wtype': None,
        'donor': 'BeltOfPerfection6',
        'shop': 'C3Arsinoe',
        'cost': 108000,
        'stock': 1,
        'material': None,
        'cr': 18,
        'ee': '',
        'ramp': 0,
        'set_tags': ['LichSet'],
        'static': {
            'st_desc': {
                'Strength': ('Enhancement', 8),
                'Dexterity': ('Enhancement', 8),
                'Constitution': ('Enhancement', 8),
            },
            'alldc': 2,
            'sdc': {'Conjuration': 2},
            'special': ['cast_no_interrupt', 'persistent_sl8_metamagic'],
        },
        'resonance': None,
    },
    {
        'slug': 'boots-of-the-walking-dead',
        'cn': '僵尸靴',
        'en': 'Boots of the Walking Dead',
        'kind': 'feet',
        'wtype': None,
        'donor': 'BootsOfTheCreepingDeath',
        'shop': 'C2Scroll',
        'cost': 56000,
        'stock': 1,
        'material': None,
        'cr': 14,
        'ee': 'c86976decf4e439d8f8fae4bb9bbd594',
        'ramp': 0,
        'set_tags': ['LichSet'],
        'static': {
            'buffs': {'FreedomOfMovement': 1},
            'st': {'Speed': 15},
            'st_desc': {'Initiative': ('Insight', 6)},
            'sdc': {'Transmutation': 2, 'Evocation': 2},
            'scl': {'Necromancy': 2},
        },
        'resonance': None,
    },
    {
        'slug': 'hourglass-of-order',
        'cn': '命令砂漏',
        'en': 'Hourglass of Order',
        'kind': 'neck',
        'wtype': None,
        'donor': 'AmuletOfNaturalArmor5',
        'shop': 'C3Arsinoe',
        'cost': 105000,
        'stock': 1,
        'material': None,
        'cr': 18,
        'ee': '',
        'ramp': 0,
        'set_tags': ['LichSet'],
        'static': {
            'st_desc': {
                'AC': ('NaturalArmorEnhancement', 7),
                'SaveFortitude': ('Insight', 3),
                'SaveReflex': ('Insight', 3),
                'SaveWill': ('Insight', 3),
            },
            'dr': 10,
            'alldc': 1,
            'sdc': {'Illusion': 2},
            'special': ['hourglass_enemy_fort_will_aura'],
        },
        'resonance': None,
    },
    {
        'slug': 'necromancers-chasuble',
        'cn': '死灵法师十字褡',
        'en': "Necromancer's Chasuble",
        'kind': 'armor',
        'wtype': None,
        'donor': 'RobeOfFalseDeathItem',
        'armor_type': '56d86616f18533e4d87f9a56a85f015d',
        'shop': 'C3Arsinoe',
        'cost': 128000,
        'stock': 1,
        'material': None,
        'cr': 19,
        'ee': 'eca6f66680d52d543bb6607e6e25729a',
        'ramp': 0,
        'set_tags': ['LichSet'],
        'static': {
            'st_desc': {'AC': ('Armor', 10)},
            'sr': ('level', 22),
            'allcl': 3,
            'alldc': 1,
            'sdc': {'Necromancy': ('Profane', 3)},
            'slots': [(1, [1, 2, 3, 4, 5, 6])],
            'special': ['maximize_sl7_metamagic', 'quicken_sl5_metamagic'],
        },
        'resonance': None,
    },
    {
        'slug': 'ring-of-the-unrepentant',
        'cn': '无悔之戒',
        'en': 'Ring of the Unrepentant',
        'kind': 'ring',
        'wtype': None,
        'donor': 'RingOfEvasionItem',
        'shop': 'C3Exotic',
        'cost': 115000,
        'stock': 1,
        'material': None,
        'cr': 18,
        'ee': '',
        'ramp': 0,
        'set_tags': ['LichSet'],
        'static': {
            'st_desc': {'AC': ('Deflection', 7)},
            'fort': 50,
            'sdc': {'Necromancy': 3, 'Conjuration': ('Profane', 2)},
            'special': ['unrepentant_necro_die_profane_2'],
            'abil': [('DimensionDoorCasterOnly', 3, 15, 0, {'action': 'Swift'})],
        },
        'resonance': None,
    },
    {
        'slug': 'amulet-of-necromancy',
        'cn': '巫术护符',
        'en': 'Amulet of Necromancy',
        'kind': 'neck',
        'wtype': None,
        'donor': 'AmuletOfNaturalArmor5',
        'shop': 'C2Scroll',
        'cost': 52000,
        'stock': 1,
        'material': None,
        'cr': 14,
        'ee': '',
        'ramp': 0,
        'set_tags': ['UndeadKingSet'],
        'static': {
            'st_desc': {'AC': ('NaturalArmorEnhancement', 7)},
            'dr': 5,
            'scl': {'Necromancy': 2},
            'sdc': {'Necromancy': ('Insight', 2), 'Conjuration': 2},
            'special': ['amulet_necro_summon_undead'],
            'abil': [('AnimateDead', 2, 'dyn', 0)],
        },
        'resonance': None,
    },
    {
        'slug': 'heart-of-darkness',
        'cn': '黑暗之心',
        'en': 'Heart of Darkness',
        'kind': 'shirt',
        'wtype': None,
        'donor': 'RobeOnTheBrinkOfDeathItem',
        'shop': 'C3Arsinoe',
        'cost': 102000,
        'stock': 1,
        'material': None,
        'cr': 18,
        'ee': '',
        'ramp': 2,
        'set_tags': ['UndeadKingSet'],
        'static': {
            'st_desc': {
                'Charisma': ('Profane', 6),
                'Constitution': ('Profane', 6),
            },
            'alldc': 2,
            'sdc': {'Illusion': 2},
            'special': ['neg_energy_absorb_50'],
        },
        'resonance': None,
    },
    {
        'slug': 'blood-scarf',
        'cn': '鲜血围巾',
        'en': 'Blood Scarf',
        'kind': 'wrist',
        'wtype': None,
        'donor': 'BracersOfArmor9',
        'shop': 'C2Scroll',
        'cost': 58000,
        'stock': 1,
        'material': None,
        'cr': 14,
        'ee': '',
        'ramp': 0,
        'set_tags': ['UndeadKingSet'],
        'static': {
            'st_desc': {'AC': ('Armor', 9)},
            'sr': 32,
            'sdc': {'Transmutation': 2, 'Enchantment': ('Insight', 2)},
            'special': ['blood_scarf_temp_hp_20'],
        },
        'resonance': None,
    },
    {
        'slug': 'skull-ring',
        'cn': '骷髅头戒指',
        'en': 'Skull Ring',
        'kind': 'ring',
        'wtype': None,
        'donor': 'RingOfEvasionItem',
        'shop': 'C3Exotic',
        'cost': 96000,
        'stock': 1,
        'material': None,
        'cr': 18,
        'ee': '',
        'ramp': 0,
        'set_tags': ['UndeadKingSet', 'UniversalNecroWildcard'],
        'static': {
            'st_desc': {'AC': ('Deflection', 7)},
            'fort': 50,
            'sdc': {'Necromancy': 2},
            'ddc': {MIND: ('Profane', 2)},
            'pen': 3,
        },
        'resonance': None,
    },
    {
        'slug': 'bone-spaulders',
        'cn': '白骨肩甲',
        'en': 'Bone Spaulders',
        'kind': 'gloves',
        'wtype': None,
        'donor': 'BloodDrenchedGlovesItem',
        'shop': 'C2Wilcer',
        'cost': 62000,
        'stock': 1,
        'material': None,
        'cr': 15,
        'ee': '804b9579f1170c24687e6a18d72f6f2e',
        'ramp': 0,
        'set_tags': ['CursedArmorSet'],
        'static': {
            'st_desc': {
                'Strength': ('Profane', 6),
                'Dexterity': ('Profane', 6),
                'Constitution': ('Profane', 6),
            },
            'fort': 50,
            'sdc': {'Necromancy': ('Insight', 2), 'Transmutation': 2},
            'special': ['bone_spaulders_thorns'],
        },
        'resonance': None,
    },
    {
        'slug': 'spiders-helm',
        'cn': '蜘蛛头盔',
        'en': 'Spiders Helm',
        'kind': 'head',
        'wtype': None,
        'donor': 'PortalStoneSpiderHeadbandItem',
        'shop': 'C3Exotic',
        'cost': 112000,
        'stock': 1,
        'material': None,
        'cr': 18,
        'ee': '4152032ec9144e7d81b26ed9df06b8fb',
        'ramp': 16,
        'set_tags': ['CursedArmorSet'],
        'static': {
            'st_desc': {
                'Intelligence': ('Enhancement', 8),
                'Wisdom': ('Enhancement', 8),
                'Charisma': ('Enhancement', 8),
            },
            'sdc': {'Conjuration': 2, 'Evocation': 2},
            'blindsight': 60,
            'cond': ['Paralyzed'],
            'desc_imm': [16, 256],
        },
        'resonance': None,
    },
    {
        'slug': 'shadowsteel-armor',
        'cn': '影钢护甲',
        'en': 'Shadowsteel Armor',
        'kind': 'armor',
        'wtype': None,
        'donor': 'DeathCrushersFullPlateItem',
        'armor_type': 'afd9065539b3ac5499eddca923654c4b',
        'shop': 'C3Exotic',
        'cost': 135000,
        'stock': 1,
        'material': None,
        'cr': 19,
        'ee': 'e54efb5dc25a48b4494bbe4cf3a9f741',
        'ramp': 4,
        'restrict_not_classes': ['01a754e7c1b7c5946ba895a5ff0faffc'],
        'ignore_armor_group': SHADOWSTEEL_USE_FALLBACK_SCHEME2,
        'set_tags': ['CursedArmorSet'],
        'static': {
            'armor_enh': 2,
            'advance_armor': (-35, 6, 8),
            'dr': 10,
            'sr': 34,
            'conceal': 'Partial',
            'allcl': 2,
            'alldc': 2,
            'sdc': {'Necromancy': ('Profane', 2)},
        },
        'resonance': None,
    },
    {
        'slug': 'cloak-of-darkness',
        'cn': '黑暗斗篷',
        'en': 'Cloak of Darkness',
        'kind': 'shoulders',
        'wtype': None,
        'donor': 'CloakOfShadows',
        'shop': 'C3Exotic',
        'cost': 110000,
        'stock': 1,
        'material': None,
        'cr': 18,
        'ee': '21d733c2019c4db780a172680e16198c',
        'ramp': 0,
        'set_tags': ['UniversalNecroWildcard'],
        'static': {
            'st_desc': {
                'SaveFortitude': ('Resistance', 7),
                'SaveReflex': ('Resistance', 7),
                'SaveWill': ('Resistance', 7),
                'SkillMobility': ('Competence', 10),
                'SkillThievery': ('Competence', 10),
                'SkillStealth': ('Competence', 10),
            },
            'imm_drain': True,
            'imm_stat_dmg': True,
            'sneak_dice': 3,
            'conceal': 'Partial',
            'special': ['cloak_darkness_flatfooted'],
        },
        'resonance': None,
    },
]

ITEMS.extend(NECRO_ITEMS)


def by_slug(slug):
    for it in ITEMS:
        if it["slug"] == slug:
            return it
    raise KeyError(slug)


TIER_SPECIAL_TAGS = {
    it["slug"]: {i + 1: list(t.get("special") or []) for i, t in enumerate(it.get("tiers") or [])}
    for it in ITEMS
}

SCORES = {'netherworld-staff': (50, 60, 70, 90, 110), 'sandro-staff': (50, 60, 70, 90, 110), 'thunder-staff': (50, 60, 80, 100, 120), 'heartrending-song': (50, 60, 70, 80, 90), 'staff-of-crystal-roses': (50, 60, 70, 80, 90), 'will-of-urgash': (50, 60, 70, 90, 110), 'soulreaver-staff': (50, 60, 70, 90, 110), 'dragonbone-staff': (50, 60, 70, 80, 90), 'batu-totem': (50, 60, 70, 80, 100), 'staff-of-the-tides': (50, 60, 70, 80, 100), 'nameless-staff': (50, 60, 70, 80, 100), 'the-oblivion': (50, 60, 70, 90, 120), 'staff-of-sar-aggreth': (50, 60, 70, 90, 100), 'staff-of-ashas-eightfold': (50, 60, 70, 90, 120), 'staff-of-cleansing': (50, 60, 70, 80, 90), 'sword-of-the-griffin': (50, 60, 70, 90, 110), 'sword-of-the-wolf': (50, 60, 70, 80, 90), 'iron-feather': (50, 60, 70, 80, 100), 'angelic-alliance': (50, 60, 80, 90, 110), 'souldrinker': (50, 60, 70, 90, 110), 'blade-of-binding': (50, 60, 70, 90, 110), 'edge-of-chaos': (50, 60, 70, 80, 100), 'arachne': (50, 60, 70, 80, 90), 'sword-of-whistlebone': (50, 60, 70, 80, 90), 'malathua-cleaver': (50, 60, 70, 90, 110), 'sword-of-the-pirate-king': (50, 60, 80, 90, 100), 'silksword-of-the-kirin': (50, 60, 70, 90, 110), 'perfect-silksword': (50, 60, 70, 90, 110), 'assassins-blade': (50, 60, 80, 90, 100), 'edge-of-balance': (50, 60, 70, 80, 90), 'sword-of-nemesis': (50, 60, 70, 90, 110), 'dragon-flame-tongue': (50, 60, 70, 90, 110), 'titan-trident': (90,), 'dwarven-crossbow': (110,), 'staff-of-heaven': (110,), 'shadow-axe': (90,),     'cloak-of-sandro': (100,),
    'cloak-of-the-lich': (115,),
    'libram-of-last-rites': (115,),
    'boots-of-the-walking-dead': (95,),
    'hourglass-of-order': (115,),
    'necromancers-chasuble': (120,),
    'ring-of-the-unrepentant': (115,),
    'amulet-of-necromancy': (95,),
    'heart-of-darkness': (115,),
    'blood-scarf': (95,),
    'skull-ring': (115,),
    'bone-spaulders': (100,),
    'spiders-helm': (115,),
    'shadowsteel-armor': (120,),
    'cloak-of-darkness': (115,),
}


def score_of(it, stage):
    seq = SCORES.get(it["slug"])
    if not seq:
        return 100
    if it.get("static"):
        return seq[0]
    return seq[min(stage, len(seq)) - 1]


def score_color(score):
    if score >= 115:
        return "青色"
    if score >= 80:
        return "粉色"
    if score >= 50:
        return "橙色"
    return "白色"


FLAVOR = {'angelic-alliance': '自上古战争的晦暗岁月起，这柄专为空战而铸的巨型细剑便是大天使米迦勒最珍视的佩剑；它曾斩落无数无面者，亦蕴含天界纯粹圣光，兼具疗愈与复苏之能。此剑出自三位天使铸造大师之手：三人原本互为劲敌，直至无面者摧毁天使之城奥拉瑞尔斯、屠戮数千天使，方才放下宿怨合力锻成此刃，命名为「天使联盟」，托付给统领天使大军的领袖。', 'arachne': '亡灵巫师阿吉雷久慕娜姆塔茹之秘，在纳-伊斯昆城外巨窟中寻得十余只蜘蛛异兽，发现它们竟以蛛丝与月光织成一座暗黑日晷，不借日光，而是以自身散发的暗黑能量投下阴影。阿吉雷由此推断娜姆塔茹拥有群体意识，必有一位主母统御其间，自此对其痴迷不已。后来敌对巫师率魔剑士清剿洞窟并毁去日晷，阿吉雷唯独抢救出日晷的构图，成为后世亡灵巫师铸造此剑的蓝本。', 'assassins-blade': '这柄黑刃是无面者依马拉萨古仪献出的珍贵秘器。锻造之时，两名无面者自愿献出性命，将自身精魄永封于影钢之内，使冷铁化作有灵之活刃。它静默地铭记着每一次交锋、每一名死于刃下的目标与每一场暗影中的生死相搏，并将历代持刃者的手法与记忆悉数留存，在阴影垂落时引动刀锋直取要害。', 'batu-totem': '地精自诞生之初便被视作残次废品，唯有巫师萨利姆-塞杜尔放走了其中一小撮。拔都正是那场「塞杜尔的朝圣」中的幸存者——于地精而言，他便如同库恩亚克之于兽人。逝去之后，他化作群岛地精的守护灵，信徒照着他粗拙的模样雕成这根短杖：它既是希望的信物，也提醒着族人随时为自由而战。', 'blade-of-binding': '大天使萨拉孤身步入谢尔戈，遭遇在神话纪元受创的混沌龙神鄂加斯化身。鄂加斯的利爪贯穿她的心脏，却反被秩序与牺牲的纯粹魔力击退；萨拉也在混沌侵蚀下耗尽生命，双翼焚为灰烬，躯体泛起熄火般的暗红微光，沦为既非天使亦非恶魔的存在，更令预言中多年后的月蚀提前降临。值恶魔大军初入亚山之际，萨拉遍行谢尔戈，以留在体内的鄂加斯利爪铸成此刃，使持用者得以敕令并掌控恶魔心智。', 'cloak-of-sandro': '蜘蛛教派初立之时，巫妖桑德罗常披这件灰黑斗篷行走于教派内外。他既精于死灵法术与炼金术，亦擅以秘法与言辞操弄人心。贝尔克斯察觉其野心危及教派存续，夺下他的法杖并将其逐出教派，唯独这件斗篷随他一同隐入暗影。斗篷织纹间至今仍残留着他的诡谲魔力，后世亡灵巫师偶得遗物，多忌惮其中未散的惑心余威。', 'dragon-flame-tongue': '七龙纪 104 年，龙骑士团转为秘社并建立多处隐秘之所，以传续第七龙的教义。各分部皆有授任之剑，然尤以萨·巴顿所持之刃力量最为强盛，象征「精通化龙」与「恪守权威」两项戒律。七龙纪 330 年初蚀爆发，掌管萨·巴顿所建隐秘之所的指挥官萨莉诺尔出山援战，不幸战死沙场，圣剑随之失落。后来此剑为凡人所得，辗转流传于亚山各族名将之间，世人皆称之为「炎龙火舌」。', 'dragonbone-staff': '亡灵巫师耗时数十年也未能唤醒死龙，直到贝尔克斯悟出其中关键：巨龙同时存在于物质界与灵界，必先制住它的灵形。龙灵由此诞生，被注入贝尔克斯自己的声音与记忆，是他毕生的骄傲——最终却毁于桑德罗之手。贝尔克斯再也无法将其唤回，只余下几段残骨，制成这根仍能召来鬼龙的法杖。', 'dwarven-crossbow': '格里姆海姆的矮人世代尊奉火龙阿尔卡斯，其深山锻炉出产的符文重器闻名亚山。这具重型战弩以精钢绞盘上弦，弩臂刻有符文祭司亲铭的疾风与破甲古纹，机括内更设有罕见的双槽连发结构。它上弦沉重却射程远超寻常战弩，临阵首射即可双矢齐发，是矮人守卫山隘要塞的精锐重器。', 'edge-of-balance': '兼修武艺与奥术的魔剑士中，近代尤以德拉斯·班最为著名。他出身恒久之院总部阿尔-贝提尔，却未归附蜘蛛教派，而是加入奇美拉院深红巫师，力排众议坚信牛头人与罗刹等兽型人足成魔剑大材。德拉斯·班毕生痴迷于锻造专司导魔的完美之刃，此剑便是其诸多试作之一；尽管世人皆赞其绝伦，他本人却始终未觉满意，据传曾将它赐予一位牛头人门生作为嘉勉。', 'edge-of-chaos': '人称「诡者托比亚斯」的盗贼生而驼背独目，遭埃拉特牧师斥为鄂加斯的印记；其父惊惧之下欲于密林弑子，落刃之际却被偷猎者射向牡鹿的流矢贯背击毙。托比亚斯由偷猎者抚养成人，虽形貌显眼却从未失手，自此奉鄂加斯为庇主。寿终后他在谢尔戈转生为梦魔，因与大恶魔内比罗斯争夺「鄂加斯斗士」之名而运尽遭裂；内比罗斯独取其仍在滴血的活眼球嵌于剑身，成此赐予诡谲好运的混沌利刃。', 'heartrending-song': '天使塞菲尔的歌声曾能点燃勇士的热血，也能抚平垂死者的创伤。可旷日持久的圣战让他沉溺于杀戮的狂喜：疗愈的圣咏日渐低沉，终成摧城裂甲的毁灭之音——最后震碎了他自己的心脏。那道余音化作游魂徘徊于古战场，直到沉默姊妹将其封入此杖。', 'iron-feather': '崇尚自由的狮鹫大公伊什特万生前始终抗拒天使的管束。天使赐下「启示之刃」后，他将剑挂在战利品墙上永不复执，转而命公国铁匠另铸新剑。此剑剑身锻于风龙伊拉斯的神殿，剑柄则以光龙埃拉特之名制成，体形宽大却异常轻盈，正是狮鹫公国双重信仰的写照。剑成不久伊什特万便遭暗杀；此后家族长子多佩狮鹫之剑，铁羽则传予次子，虽历代效忠帝国，仍被视作狮鹫不羁意志的象征。', 'malathua-cleaver': '兽人于七龙纪 330 年为巫师所造，对抗恶魔有功却仍遭奴役。七龙纪 467 年，大酋长马拉苏阿在沙希比迪亚发动起义，誓与诸龙断绝瓜葛；他率军攻入巫师实验室，放出受尽折磨的畸变同胞横行街巷，使此城自此被称为「魔法永不安眠之城」。黎明时分魔剑士重掌全城，马拉苏阿紧握染血切肉刀战死；然逃入荒野的兽人将反抗传遍七城，多年后其子库恩亚克续行其志。', 'nameless-staff': '「我们即多数，约根亦在其中。」无面者从不以真名示人。相传唯有马拉萨知晓每一位无面者的秘名，而呼出其名便能支配其身。这根影钢法杖铭刻着无人能解的远古文符，世人戏称那便是某位无面者的真名——于是便唤它作「无名法杖」。', 'netherworld-staff': '萨-艾朗的第七门徒泰雅巴哈妄图绕过灵界，借虚空走捷径成神。刹那间，他的灵魂在无声的尖叫中凝滞于时空之外，肉身随之崩解，只余一具骷髅头被镶上杖顶。世人皆说，凝望那双空洞眼眶之时，便已直视虚空本身。', 'perfect-silksword': '神话纪元终末，水之龙神莎拉萨离开物质界时蜕去圣水之躯，化为群岛间的神圣之湖，史称「圣蜕」。历代娜迦工匠多将珍宝沉入湖底献祭；湖畔六代武器大师更倾尽心血，合铸一柄足配莎拉萨之名的软剑。七龙纪 130 年，泰士大师终成此剑，却被骄傲与私欲蒙蔽，携剑潜逃而未沉湖献祭。四百余年来，圣湖守护者仍在四处追寻它的下落，而莎拉萨亦仍在等待这件迟来的祭品。', 'sandro-staff': '蜘蛛教派初创之际，身兼施法者、工匠与炼金术士的巫妖桑德罗亲手铸成了这根法杖。然而贝尔克斯察觉他的野心已危及这个新生教派，遂夺下法杖并将其放逐。此后，法杖在亡灵巫师之间代代相传，却再无一人能彻底唤醒其中蕴藏的力量。', 'shadow-axe': '栖居于伊格-查尔幽暗深渊的黑暗精灵恪守与黑暗龙神马拉萨的盟约，惯以暗影秘法淬炼兵刃。这柄寒铁战斧以影钢合锻，斧面漆黑而不映微光，挥落之际寂静无声。斧刃中封存的暗影力场能轻易撕开厚重甲胄与护盾，令敌手在察觉锋芒之前便已受创。', 'silksword-of-the-kirin': '星野氏族始祖星野大名的幼子出生三日便染重疾，莎拉萨祭司断言唯破晓前抵达泉灵之岛方有一线生机。大名明知骑乘麒麟者必死，仍将病子缚于胸前，召神兽渡海疾驰。晨光初现时泉灵救活了幼子，大名怀抱爱子度过余生最后一日，日落之际从容献身麒麟，身躯旋即化作海水。他留下的唯一遗物便是这柄承载无畏与牺牲的软剑，氏族视执剑为至高荣耀，非危急关头绝不轻动。', 'souldrinker': '亚山历史上曾有多柄凶刃名为「摄魂者」。在轮回真实存在的世界里，将灵魂永久囚禁于冰冷钢刃之中，无异于最残酷的诅咒。这柄混沌长刃取自战死沙场的大恶魔镰刃，能拘捕任何生灵乃至恶魔的灵魂。历代野心勃勃的恶魔领主屡次将它视作奖赏，却多半反遭其害；唯因谢尔戈万象无常，被囚之魂终会逸出，化作低阶小恶魔重生。众魔畏其凶险，如今只有效忠苦痛领主的受虐恶魔仍敢执持。', 'soulreaver-staff': '一位初代吸血鬼以黑玛瑙牡鹿之角为杖首，铸成能回溯时光的法杖，只为在爱人逝去前再凝望她一眼。他只能遥望、无法触碰，却已心满意足。岁月流逝，他沉湎于过往而忘了饮血，娜姆塔茹之毒自内里溶蚀了他的身躯——灵魂则被吸入杖中，悲痛远去，唯灵魂永存。', 'staff-of-ashas-eightfold': '这根远古之杖早于亚山绝大多数文明，据传出自香提利人之手——那个辉煌的古国终在天使与无面者的无情战火中化为飞灰。杖顶六蛇被公认为六位元素龙神，其口中所衔的四块水晶，一说象征四季流转；杖身低处的双蛇则是亚莎与鄂加斯，二者共衔的水晶含义至今成谜：有人说，那正是亚山本身的平衡——没有混乱，秩序亦无从存续。', 'staff-of-cleansing': '神话纪元终末，亚莎为孪生兄弟降下的噩梦所伤，唯有马拉萨能将梦魇从她体内吸出。那些梦魇凝成了独立的存在——娜姆塔茹主母；莎拉萨以圣水涤荡伤口，又造出石棺将污秽禁锢其中，并留存此杖：每隔一段时日，它便会净化自洞窟深处渗出的梦魇气息。', 'staff-of-crystal-roses': '为阻止父亲携白崖城叛离帝国，利安德率大军兵临城下。黎明决战前夕，妹妹艾丽丝独自走上桥头，鲜血染红了他的靴前石板；特尔瑟林就此不战而降。此后每年白衣少女之月的第八日，一丛水晶玫瑰都会在她血落之处悄然绽放，仅盛开一日。', 'staff-of-heaven': '圣堂典籍记载，这根法杖是埃拉特创世时留给自己的一枚印记：杖首光翼展开之际，便化作护住整条战线的壁垒。它不以杀戮为能，只将世间万物照回原位——亡者退归墓穴，阴影隐入长夜，倒下的人重新站回队列。每位执杖的天使都曾聆听同一句训诫：「光不是武器，是让人得以屹立活下去的力量。」', 'staff-of-sar-aggreth': '萨-艾格里忒是萨-艾朗的七位门徒之一，也是史上首座魔法学院的院长。他并非其中声名最盛的一位，却以严厉而令人敬重的师长之名留存青史。此杖以独角兽角雕琢、饰以焰金，杖身铭刻着他的印记「贤明之眼」——永生十字中嵌着一枚求索之瞳，寄托着巫师追随萨-艾朗、攀向更高存在的不息执念。', 'staff-of-the-tides': '莎拉萨既是滋养万物的静海，也是吞噬一切的怒涛。在娜迦帝国，膜拜怒涛被视作异端，遭驱逐的珍珠祭司由此堕为美杜莎。这根法杖曾握在某个异端教派首领手中——直到赏金猎人滨户踏平她的巢穴，斩下首级，连人带杖一并收作囊中之物。', 'sword-of-nemesis': '七龙纪 330 年血月蚀期间，恶魔焚毁艾罗兰森林，重兵围困精灵秋宫西里斯·洛斯兰。西莱纳庇护城池未陷，待援军与新生的兽人破围之际，国王泰格率军突击，在焦林亡魂的指引下斩杀毁灭之王。战后此剑滋生出难以遏制的嗜血复仇之念，泰格慎不敢拔，直至两百年后第二次月蚀方再出鞘；他虽再度击溃恶魔，理智却反遭剑意吞噬而殒命。此后宝剑失踪复现，每每现世，总伴随以悲剧收场的复仇与执念。', 'sword-of-the-griffin': '上古纪元末期，连年征战与极低的出生率令埃拉特的天使濒临绝嗣。大天使萨拉寻访散落亚山、原本信奉风龙伊拉斯的人类诸部，扶助猎鹰林地继承人布莱恩统合各部，建立归顺光龙的帝国。萨拉命天使铸师锻成七柄圣剑，各象征埃拉特的一项美德，分赐皇帝与六位公爵；此剑原名「启示之刃」，赐予崇尚自由的狮鹫氏族，以期引导其勇气与胆魄归于圣光。', 'sword-of-the-pirate-king': '亚山谚语有云：「有水之处，便有娜迦与海盗。」荒夷海的海盗虽以劫掠为业，却另立平等议事之制：水手公推船长，船长齐聚海盗委员会投票决事，并推选「海盗王」于战时统率舰队。历任海盗王皆须承袭此剑作为权柄信物，此剑原为落锤城的血匠所铸。上一任海盗王拉玛船长在与娜迦的海战中殒命，宝剑随之沉海失踪，直至近年方再度重现于世。', 'sword-of-the-wolf': '神圣猎鹰帝国初建之时，大天使萨拉命天使铸师锻成七柄圣剑，各象征埃拉特的一项美德，分赐皇帝与六位公爵。这柄原名「正义之刃」的长剑，数百年来始终由恶狼公国历代公爵佩带。萨拉将恶狼氏族源自图腾兽的群猎习性加以熔炼，升华为埃拉特的公正戒律；从此，冷酷果决的恶狼公国既是帝国的赏金猎手，也是皇帝正义的代行者与处刑人。', 'sword-of-whistlebone': '七龙纪 461 年，咆岛的盲眼凶兽咆铠大肆繁衍，严重威胁沿海自由城邦。来自风暴悬崖的惠索朋家族赴岛清剿，历四代仍未能绝患。家族末裔哈迪·惠索朋年老无嗣，遂挑选初抵群岛的年轻兽人传授猎杀技艺，终于令咆铠几近绝迹。岛上最后一只咆铠死于哈迪之手，他本人亦力战身亡；受艺的兽人为他举行盛大葬礼，自立惠索朋部族，取那头咆铠的下颚骨铸成此剑，以承其猎兽遗志。', 'the-oblivion': '盲眼兄弟会曾沿叹息之路朝圣，为守护散落的亚莎之泪，铸成形如沙漏的「湮灭」以遮蔽行踪。宝物终究留有瑕疵：七城的贪婪巫师循迹而至，屠尽了朝圣者。唯一的幸存者将死者的骨灰装入沙漏——从此，这根法杖能夺走时间与记忆，在持用者周身结起一层无形屏障，而尚未降临的预言，便在屏障表面明灭不定。', 'thunder-staff': '咆岛女萨满瓦提瑞为寻雷鸟巢穴，仅凭一支木桨便独身驶入无尽风暴。漫天雷霆尽数劈落在桨身之上，雷鸟的利喙与双翼也未能伤她分毫。待风暴平息、她再度睁眼时，地母已取走了她的双眼——那便是驯服雷鸟的代价。', 'titan-trident': '银色城邦的大法师常以精金与秘银铸造泰坦构装体，为其配发能引动天雷的巨型战戟。这柄三叉戟是学院铸师仿照泰坦雷戟的法阵缩锻而成的奥术圣物，戟身刻满导雷铭文，既可增幅塑能与电击法术之威，也能直接唤落雷霆。虽按凡人手寸缩制，戟尖仍留存着银城泰坦的凛冽电芒。', 'will-of-urgash': '血月战争的余火烧尽了艾罗兰，唯独林间一圈焦土拒不回应西莱纳的祝福。一名德鲁伊折下世界树的枝杈插在焦土中央，污秽便如脓血般尽数退入木中：荒地重披新绿，枝杈却扭曲成恶龙噬舌的狰狞模样。他带着这根木杖走出密林，从此再无人见过它的踪迹。'}

FLAVOR.update({
    'cloak-of-the-lich': '亚山赫雷什（Heresh）墓园高等尸巫披挂的墨绿残破斗篷。以蛛丝与阴翳死气编织而成的斗篷千年不朽，穿戴者仿佛随时置身墓园寒雾之中，令近身强敌的意志与防线悄然松动。',
    'libram-of-last-rites': '蜘蛛教派亡灵大祭司用以主持安魂与招魂仪式的沉重黑皮典籍。书页间记录着生命与死亡的最终律令，能稳固施法者的心智与体魄，使其在剑雨之中亦能从容颂完最复杂的咒文。',
    'boots-of-the-walking-dead': '行尸军团踏过七城废土后遗留的黑铁重靴。足底蕴含冥府阴风与幽绿死火，令穿戴者在泥沼、蛛网与束缚法术之间健步如飞，并总能在战阵交锋前抢占先机。',
    'hourglass-of-order': '黑曜石与磨碎龙骨铸成的双锥砂漏，冷峻地计量着生与死之间的必然均衡。其中流动的幽绿细沙不仅能为持有者抵御沉重兵刃与邪术侵袭，更会悄然侵蚀邻近敌人的生机与信念。',
    'necromancers-chasuble': '赫雷什最高死灵祭司才配穿戴的仪典祭袍。深墨绿与乌金暗纹勾勒出八足蛛母的圣徽，穿袍者虽不披铁甲却犹如立于秘法壁垒之后，施法如臂使指且法力源源不绝。',
    'ring-of-the-unrepentant': '以骨银铸成、铭刻着无悔誓言的古老指环。它赐予执意步入亡灵绝境却毫无怯懦之人以坚实守护，将每一道呼啸而出的死灵咒法都染上阴冷的污邪锐气，并在危急时刻助其瞬间遁离险境。',
    'amulet-of-necromancy': '传说中「鬼王斗篷」三大遗物之一。以乌金与惨白兽骨雕成的骷髅护符能唤醒战场上最狂暴的骸骨军势，让受召而来的不死侍从与鬼龙展现出远超常理的嗜血与韧性。',
    'heart-of-darkness': '一枚仍在微微搏动的暗紫晶核，据传取自深渊与灵界交汇处的阴翳泉眼。系于胸口之后，冰冷的负能量非但不能伤及宿主分毫，反而会化作滋养亡魂与秘法火种的源泉。',
    'blood-scarf': '古代吸血鬼伯爵上阵前缠绕于双臂的暗红丝帛。它仿佛拥有饥渴的触角，能从穿戴者掀起的剑锋血雨与死亡法术中汲取生命精魄，凝成护身的猩红障壁。',
    'skull-ring': '七城黑暗巫师隐秘传承的白骨铭印。戒面上微小的银白骷髅既能与桑德罗的亡灵体系共鸣，又能令渗入敌方灵魂的恐吓、幻象与亡灵咒文变得格外致命。',
    'bone-spaulders': '以巨兽脊骨与硬壳拼合而成的沉重臂铠与护手。凡是胆敢近身劈砍穿戴者的鲁莽敌手，都会立刻遭到逆刺迸发的阴毒骨锋与污邪诅咒反噬。',
    'spiders-helm': '仿造亡灵蜘蛛神祇娜姆塔茹几丁甲壳铸成的尖刺暗钢全盔。面甲闭合时，穿戴者的双眼虽隐于幽暗之中，感知却扩展至四周六十尺内的每一次微弱呼吸与潜行杀意。',
    'shadowsteel-armor': '传说中的禁忌铠甲核心胸甲，以融合了冥界暗影精粹的重钢反复锻打而成。虽然保有着全套板甲的厚重防御与专精潜能，但在死灵秘法的卸力流转下，受过冥界契约或深研奥法合书的巫妖与法师也能毫不费力地身披重甲施展万法。',
    'cloak-of-darkness': '崇信黑暗龙神马拉萨的无面者与暗夜刺客梦寐以求的披风。斗篷下摆仿佛消融在影子之中，令穿戴者在先手突袭或隐匿身形时得以直取敌方要害而避开厚重格挡。',
})


# ---------------------------------------------------------------------------
# 0.1.15 dynasty weapons overhaul (17 melee + 15 staffs):
# 1) Native enchantment layer split (Enhancement, ColdIron/Adamantine separated,
#    alignments, Keen/Lethal/CritMult/Speed/Quickblade/Vorpal/Holy/Burst/Bane)
# 2) Melee multiplier pass: flat crit-scaling AdditionalDamage, Reach +5 ft on
#    selected longblades, Lethal/CritMult/Speed/Quickblade/Vorpal, drop noisy
#    micro-dice; miss-sunder (-2/-3/-4 AC) focused on longsword sunder core
# 3) Staff pass: native +5 enhancement, saving-throw-type DC (Will/Fort/Ref)
#    for control & elemental staffs, concise spell-name-only card descriptions
# ---------------------------------------------------------------------------
_MELEE_AB_FLOOR = (0, 1, 3, 4, 6)
_LONGSWORD_MISS_SUNDER = {"sword-of-the-griffin", "iron-feather", "sword-of-the-wolf"}

_MELEE_0115 = {
    # ---- Longsword group (7) ----
    "sword-of-the-griffin": {
        "pierce": (["ColdIron"], ["ColdIron", "Good"], ["ColdIron", "Adamantine", "Good"], ["ColdIron", "Adamantine", "Good"], ["ColdIron", "Adamantine", "Good"]),
        "ench": ([], [], ["Holy"], ["Holy", "Speed"], ["Holy", "BaneOutsiderEvil", "Speed", "CritMult"]),
        "add_dmg": (0, 2, 4, 6, 8),
        "reach": (0, 0, 5, 5, 5),
        "drop_special": {"aoo_2d6"},
    },
    "iron-feather": {
        "pierce": (["ColdIron"], ["ColdIron"], ["ColdIron", "Adamantine"], ["ColdIron", "Adamantine"], ["ColdIron", "Adamantine"]),
        "ench": ([], [], ["Keen"], ["Keen", "Speed"], ["Keen", "Speed", "CritMult"]),
        "add_dmg": (0, 2, 4, 6, 8),
        "drop_special": {"crit_multiplier_plus_one"},
    },
    "sword-of-the-wolf": {
        "pierce": (["ColdIron"], ["ColdIron"], ["ColdIron"], ["ColdIron"], ["ColdIron"]),
        "ench": ([], [], ["Keen"], ["Keen", "Lethal"], ["Keen", "Lethal", "Speed", "BaneLiving"]),
        "add_dmg": (0, 2, 4, 6, 8),
        "drop_special": {"wolf_flank_first_2d6", "wolf_flank_first_4d6"},
    },
    "edge-of-chaos": {
        "pierce": (["ColdIron"], ["ColdIron", "Chaos"], ["ColdIron", "Chaos"], ["ColdIron", "Chaos"], ["ColdIron", "Chaos"]),
        "ench": ([], [], ["Anarchic", "GhostTouch"], ["Anarchic", "GhostTouch", "Lethal"], ["Anarchic", "GhostTouch", "Lethal", "CritMult", "Speed"]),
        "add_dmg": (0, 3, 5, 7, 10),
        "drop_special": {"chaos_1d4", "hit_force_2d6"},
    },
    "arachne": {
        "pierce": (["ColdIron"], ["ColdIron"], ["ColdIron"], ["ColdIron"], ["ColdIron"]),
        "ench": ([], ["Cruel"], ["Cruel", "Keen"], ["Cruel", "Keen", "Speed"], ["Cruel", "Keen", "Speed", "Heartseeker", "Lethal"]),
        "add_dmg": (0, 2, 4, 6, 8),
    },
    "sword-of-whistlebone": {
        "pierce": (["ColdIron"], ["ColdIron"], ["ColdIron"], ["ColdIron"], ["ColdIron"]),
        "ench": ([], ["Bleed"], ["Bleed", "Keen"], ["Bleed", "Keen", "Lethal"], ["Bleed", "Keen", "Lethal", "CritMult", "Speed"]),
        "add_dmg": (0, 2, 4, 6, 8),
    },
    "dragon-flame-tongue": {
        "pierce": (["ColdIron"], ["ColdIron"], ["ColdIron", "Adamantine"], ["ColdIron", "Adamantine"], ["ColdIron", "Adamantine"]),
        "ench": ([], ["Flaming"], ["ElderFlaming"], ["ElderFlamingBurst", "Keen"], ["ElderFlamingBurst", "Keen", "CritMult", "BaneOutsiderEvil"]),
        "add_dmg": (0, 2, 4, 6, 8),
        "drop_special": {"flame_first_hit_4d6"},
    },
    # ---- Estoc (1) ----
    "angelic-alliance": {
        "pierce": (["ColdIron", "Good"], ["ColdIron", "Good"], ["ColdIron", "Adamantine", "Good"], ["ColdIron", "Adamantine", "Good"], ["ColdIron", "Adamantine", "Good"]),
        "ench": ([], [], ["Holy", "Keen"], ["Holy", "Keen", "Speed"], ["Holy", "Keen", "Speed", "CritMult", "BaneOutsiderEvil"]),
        "add_dmg": (0, 3, 5, 7, 10),
        "reach": (0, 0, 5, 5, 5),
    },
    # ---- Scimitar group (9) ----
    "souldrinker": {
        "pierce": (["ColdIron"], ["ColdIron", "Evil"], ["ColdIron", "Evil"], ["ColdIron", "Evil"], ["ColdIron", "Evil"]),
        "ench": ([], [], ["Keen"], ["Keen", "Lethal"], ["Keen", "Lethal", "CritMult", "Speed", "Unholy"]),
        "add_dmg": (0, 2, 4, 6, 8),
        "drop_special": {"soul_neg_1d4", "hit_force_2d6"},
    },
    "blade-of-binding": {
        "pierce": (["ColdIron", "Adamantine"], ["ColdIron", "Adamantine"], ["ColdIron", "Adamantine", "Law"], ["ColdIron", "Adamantine", "Law"], ["ColdIron", "Adamantine", "Law"]),
        "ench": ([], [], ["Axiomatic"], ["Axiomatic", "Speed"], ["Axiomatic", "Speed", "CritMult"]),
        "add_dmg": (0, 2, 4, 6, 8),
        "reach": (0, 0, 5, 5, 5),
        "drop_special": {"sweep", "binding_anchor_slow5", "charge_2d6_force", "charge_4d6_force", "aoo_2d6_force", "aoo_4d6_force", "binding_first_3d6_force"},
    },
    "malathua-cleaver": {
        "pierce": (["ColdIron"], ["ColdIron"], ["ColdIron", "Adamantine"], ["ColdIron", "Adamantine"], ["ColdIron", "Adamantine"]),
        "ench": (["CritMult"], ["CritMult", "Bleed"], ["CritMult", "Lethal", "Bleed"], ["CritMult", "Lethal", "Bleed", "Speed"], ["CritMult", "Lethal", "Bleed", "Quickblade"]),
        "add_dmg": (0, 3, 5, 8, 10),
        "drop_special": {"crit_multiplier_plus_one", "crit_multiplier_plus_two", "crit_range_plus_one", "sweep", "cleaver_combo"},
        "add_special_by_tier": ((), (), (), ("crit_multiplier_plus_one",), ("crit_multiplier_plus_one",)),
    },
    "sword-of-the-pirate-king": {
        "pierce": (["ColdIron"], ["ColdIron"], ["ColdIron"], ["ColdIron"], ["ColdIron"]),
        "ench": ([], [], ["Speed"], ["Speed", "GhostTouch", "Keen"], ["Quickblade", "GhostTouch", "Keen", "Lethal"]),
        "add_dmg": (0, 2, 4, 6, 8),
        "drop_special": {"pirate_opening_1d6", "pirate_r1_atk_3"},
    },
    "silksword-of-the-kirin": {
        "pierce": (["ColdIron"], ["ColdIron"], ["ColdIron"], ["ColdIron"], ["ColdIron"]),
        "ench": ([], ["Frost"], ["ElderFrost", "Keen"], ["ElderIcyBurst", "Keen", "Speed"], ["ElderIcyBurst", "Keen", "Speed", "CritMult"]),
        "add_dmg": (2, 4, 6, 8, 10),
        "drop_special": {"kirin_cold_2d6_4d6", "kirin_cold_2d6_6d6"},
    },
    "perfect-silksword": {
        "pierce": (["ColdIron"], ["ColdIron"], ["ColdIron", "Adamantine"], ["ColdIron", "Adamantine"], ["ColdIron", "Adamantine"]),
        "ench": ([], [], ["Keen"], ["Keen", "Lethal", "Speed"], ["Keen", "Lethal", "CritMult", "Speed", "Vorpal"]),
        "add_dmg": (2, 4, 6, 8, 10),
        "drop_special": {"crit_range_plus_one"},
        "drop_feats": {"ImprovedCritical"},
    },
    "assassins-blade": {
        "pierce": (["ColdIron"], ["ColdIron"], ["ColdIron", "Chaos", "Law"], ["ColdIron", "Chaos", "Law"], ["ColdIron", "Chaos", "Law"]),
        "ench": ([], ["Cruel"], ["Cruel", "Keen"], ["Cruel", "Keen", "Heartseeker", "Lethal"], ["Cruel", "Keen", "Heartseeker", "Lethal", "CritMult", "Speed"]),
        "add_dmg": (0, 2, 4, 6, 8),
    },
    "edge-of-balance": {
        "pierce": (["ColdIron"], ["ColdIron"], ["ColdIron", "Adamantine", "Law"], ["ColdIron", "Adamantine", "Law"], ["ColdIron", "Adamantine", "Law"]),
        "ench": ([], [], ["Axiomatic", "Keen"], ["Axiomatic", "Keen", "Speed"], ["Axiomatic", "Keen", "Speed", "Lethal", "CritMult"]),
        "add_dmg": (0, 2, 4, 6, 8),
        "reach": (0, 0, 5, 5, 5),
    },
    "sword-of-nemesis": {
        "pierce": (["ColdIron"], ["ColdIron"], ["ColdIron"], ["ColdIron"], ["ColdIron"]),
        "ench": ([], ["Shock"], ["ElderShock", "Keen"], ["ElderShockingBurst", "Keen", "Speed"], ["ElderShockingBurst", "Keen", "Speed", "CritMult", "BaneOutsiderEvil"]),
        "add_dmg": (0, 2, 4, 6, 8),
    },
}

_STAFF_SAVE_DC_0115 = {
    "soulreaver-staff": (None, None, {"Will": 1}, {"Will": 1}, {"Will": 2}),
    "nameless-staff": (None, None, {"Will": 1}, {"Will": 1}, {"Will": 2}),
    "batu-totem": (None, None, {"Fortitude": 1}, {"Fortitude": 1}, {"Fortitude": 2}),
    "staff-of-the-tides": (None, None, {"Reflex": 1}, {"Reflex": 1}, {"Reflex": 2}),
    "will-of-urgash": (None, None, {"Reflex": 1}, {"Reflex": 1}, {"Reflex": 2}),
    "thunder-staff": (None, None, None, {"Reflex": 1}, {"Reflex": 2}),
}

for _it in ITEMS:
    if _it.get("static") or not _it.get("tiers"):
        continue
    _slug = _it["slug"]
    if _it.get("kind") == "melee":
        _cfg = _MELEE_0115.get(_slug) or {}
        _drop_sp = _cfg.get("drop_special") or set()
        _drop_ft = _cfg.get("drop_feats") or set()
        _add_sp_seq = _cfg.get("add_special_by_tier")
        for _idx, _t in enumerate(_it["tiers"]):
            _stage = _idx + 1
            _t["enh"] = max(_t.get("enh") or 0, _stage + 1)
            _ab = _MELEE_AB_FLOOR[_idx]
            if _ab > 0:
                _st = _t.setdefault("st", {})
                _st["AdditionalAttackBonus"] = max(_st.get("AdditionalAttackBonus", 0), _ab)
            if "pierce" in _cfg:
                _t["pierce"] = list(_cfg["pierce"][_idx])
            if "ench" in _cfg:
                _t["ench"] = list(_cfg["ench"][_idx])
            if "add_dmg" in _cfg and _cfg["add_dmg"][_idx] > 0:
                _st = _t.setdefault("st", {})
                _st["AdditionalDamage"] = max(_st.get("AdditionalDamage", 0), _cfg["add_dmg"][_idx])
            if "reach" in _cfg and _cfg["reach"][_idx] > 0:
                _t["reach"] = _cfg["reach"][_idx]
            if _drop_sp and _t.get("special"):
                _t["special"] = [s for s in _t["special"] if s not in _drop_sp]
            if _drop_ft and _t.get("feats"):
                _t["feats"] = [f for f in _t["feats"] if f not in _drop_ft]
            if _add_sp_seq and _add_sp_seq[_idx]:
                _sp = _t.setdefault("special", [])
                for _tag in _add_sp_seq[_idx]:
                    if _tag not in _sp:
                        _sp.append(_tag)
            if _slug in _LONGSWORD_MISS_SUNDER and _stage >= 3:
                _sp = _t.setdefault("special", [])
                _tag = "melee_miss_sunder_%d" % _stage
                if _tag not in _sp:
                    _sp.append(_tag)
        if _slug == "angelic-alliance":
            for _idx, _t in enumerate(_it["tiers"]):
                _sp = _t.setdefault("special", [])
                _htag = "angelic_hearth_%d" % (_idx + 1)
                if _htag not in _sp:
                    _sp.append(_htag)
    elif _it.get("kind") == "staff":
        _sdc_seq = _STAFF_SAVE_DC_0115.get(_slug)
        for _idx, _t in enumerate(_it["tiers"]):
            _stage = _idx + 1
            if _stage >= 3:
                _sp = _t.setdefault("special", [])
                _otag = "staff_overcharge_%d" % _stage
                if _otag not in _sp:
                    _sp.append(_otag)
            if _sdc_seq and _sdc_seq[_idx]:
                _t["save_dc"] = dict(_sdc_seq[_idx])

TIER_SPECIAL_TAGS = {
    it["slug"]: {i + 1: list(t.get("special") or []) for i, t in enumerate(it.get("tiers") or [])}
    for it in ITEMS
}


def validate():
    seen = set()
    for it in ITEMS:
        assert it["slug"] not in seen, it["slug"]
        seen.add(it["slug"])
        assert it["shop"] in SHOP_CHAPTER, it["shop"]
        if it["kind"] not in ("equipment", "armor", "belt", "feet", "neck", "ring", "wrist", "shirt", "head", "shoulders", "gloves"):
            assert it["wtype"], it["slug"]
        if not it.get("static"):
            assert len(it["tiers"]) == 5, (it["slug"], len(it["tiers"]))
    return len(ITEMS)


if __name__ == "__main__":
    print("items:", validate())
