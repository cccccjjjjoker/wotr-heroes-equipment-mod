# -*- coding: utf-8 -*-
"""效果文本渲染：参照本体传说武器（莫塔披肩）的"逐阶觉醒"句式。

三条硬规则
1. 每阶一句、只写本阶**新增**内容（spec 里的数值是累计值，这里做差分）；
2. 术语套本体 glossary 标签，数值留在标签外；
3. 只渲染 spec 里真实存在的数据，不虚构机制。
"""

import vanilla_text

# ---------------------------------------------------------------- glossary
def g(tag, text):
    return "{g|Encyclopedia:%s}%s{/g}" % (tag, text)


def c(cond, text):
    return "{g|Condition%s}%s{/g}" % (cond, text)


BONUS = g("Bonus", "加值")
ROUND = g("Combat_Round", "轮")
REST = g("Rest", "休息")
FREE = g("Free_Action", "自由动作")
DC = g("DC", "豁免难度等级")
CL = g("Caster_Level", "施法者等级")
SLOT = "法术"
SPELL = g("Spell", "法术")
DICE = lambda s: g("Dice", str(s))
DR = g("Damage_Reduction", "伤害减免")
RES = g("Energy_Resistance", "抗性")
IMM = g("Energy_Immunity", "免疫")
HP = g("HP", "生命值")
FASTHEAL = g("Fast_Healing", "快速治疗")
CRIT = g("Critical", "重击")
AOO = g("Attack_Of_Opportunity", "借机攻击")
AC = g("Armor_Class", "防御等级")
ATK = g("Attack", "攻击")
SAVE = lambda n: g("Saving_Throw", n + "豁免检定")
INIT = g("Initiative", "先攻")
CMD = g("CMD", "CMD")

SAVE_STATS = {"SaveFortitude": "强韧", "SaveReflex": "反射", "SaveWill": "意志"}
SAVE_TYPE_CN = {"Fortitude": "强韧", "Reflex": "反射", "Will": "意志"}

# 属性名取本体用词（智力，而不是旧表里的"智能"）
STAT_TAGS = {
    "Strength": ("Strength", "力量"),
    "Dexterity": ("Dexterity", "敏捷"),
    "Constitution": ("Constitution", "体质"),
    "Intelligence": ("Intelligence", "智力"),
    "Wisdom": ("Wisdom", "感知"),
    "Charisma": ("Charisma", "魅力"),
    "SkillMobility": (None, "灵巧"),
    "SkillThievery": (None, "诡计"),
    "SkillStealth": (None, "隐匿"),
}

DESCRIPTOR_CN = {
    "Insight": "洞察",
    "Competence": "表现",
    "Morale": "士气",
    "Enhancement": "增强",
    "Sacred": "崇圣",
    "Profane": "污邪",
    "Luck": "幸运",
    "Deflection": "偏斜",
    "Resistance": "抗力",
    "Circumstance": "环境",
    "Dodge": "闪避",
    "Armor": "护甲",
    "NaturalArmor": "天生护甲",
    "NaturalArmorEnhancement": "天生护甲增强",
    "UntypedStackable": "",
}

SCHOOL_CN = {
    "Abjuration": "防护系",
    "Conjuration": "咒法系",
    "Divination": "预言系",
    "Enchantment": "惑控系",
    "Evocation": "塑能系",
    "Necromancy": "死灵系",
    "Illusion": "幻术系",
    "Transmutation": "变化系",
    "Universal": "通用系",
}

DESC_MASK_CN = {"1": "火焰", "2": "酸液", "4": "寒冷", "8": "电击", "16": "心智", "1073741824": "音波"}

ELEMENT_CN = {
    "Fire": "火焰",
    "Cold": "寒冷",
    "Electricity": "电击",
    "Acid": "酸液",
    "Sonic": "音波",
    "Force": "力场",
    "Negative": "负能量",
    "NegativeEnergy": "负能量",
    "Positive": "正能量",
    "Holy": "神圣",
    "Unholy": "邪恶",
    "Magic": "魔法",
}

CONDITION_CN = {
    "Fear": ("Shaken", "恐惧效应"),
    "Shaken": ("Shaken", "惶恐"),
    "Frightened": ("Frightened", "惊惧"),
    "Fatigued": ("Fatigued", "疲惫"),
    "Exhausted": ("Exhausted", "力竭"),
    "Sickened": ("Sickened", "恶心"),
    "Nauseated": ("Nauseated", "反胃"),
    "Stunned": ("Stunned", "眩晕"),
    "Dazed": ("Dazed", "恍惚"),
    "Blindness": ("Blind", "目盲"),
    "Paralyzed": ("Paralyzed", "麻痹"),
    "Slowed": ("Slowed", "减速"),
    "Entangled": ("Entangled", "纠缠"),
    "Prone": ("Prone", "俯卧"),
}

ENCH_CN = {
    "Frost": "寒霜",
    "ElderIce2d6": "古冻寒",
    "ElderFrost": "古冻寒",
    "Shock": "震电",
    "Shock2d6": "震电",
    "ElderShock": "古震电",
    "Flaming": "炽焰",
    "ElderFlaming": "古炽焰",
    "FlamingBurst": "焰爆",
    "FlameBurst": "焰爆",
    "ElderIcyBurst": "古霜爆",
    "ElderIce": "古冻寒",
    "Keen": "锐锋",
    "Holy": "神圣",
    "Axiomatic": "公正",
    "Anarchic": "无序",
    "Cruel": "残忍",
    "Bleed": "流血",
    "Heartseeker": "觅心",
    "GhostTouch": "幽冥",
    "BaneLiving": "破敌（活物）",
    "BaneOutsiderEvil": "破敌（邪恶异界）",
}

PIERCE_CN = {
    "ColdIron": "寒铁",
    "Adamantine": "精金",
    "Good": "善良阵营",
    "Chaos": "混乱阵营",
    "Chaotic": "混乱阵营",
    "Law": "守序阵营",
    "Lawful": "守序阵营",
    "Evil": "邪恶阵营",
}

ABILITY_CN = {
    "RayOfEnfeeblement": "衰弱射线",
    "WavesOfExhaustion": "力竭波",
    "VampiricTouch": "吸血鬼之触",
    "LightningBolt": "闪电束",
    "CallLightning": "召雷",
    "CallLightningStorm": "召唤雷暴",
    "Stormbolts": "风暴束",
    "DispelMagic": "解除魔法",
    "DispelMagicGreater": "高等解除魔法",
    "KiExtraAttack": "战斗鼓舞",
    "Prayer": "祈祷术",
    "DeathWard": "防死结界",
    "FreedomOfMovement": "行动自如",
    "HeroismGreater": "高等英雄气概",
    "HeroicInvocation": "英雄祈神",
    "Fireball": "火球术",
    "FireStorm": "烈焰风暴",
    "IceStorm": "冰风暴",
    "Tsunami": "津波",
    "Shout": "咆哮术",
    "ShoutGreater": "高等咆哮术",
    "SummonDragonI": "召唤巨龙 I",
    "LichSummonAbilityTier9": "召唤掠劫亡龙",
    "SummonMonsterVSingle": "召唤怪物 V",
    "SummonMonsterIXSingle": "召唤怪物 IX",
    "BreakEnchantment": "破除魔咒",
    "ThornBody": "荆棘之躯",
    "Barkskin": "树肤术",
    "Blur": "朦胧术",
    "Displacement": "移位术",
    "ProtectionFromArrows": "防护箭矢",
    "Stoneskin": "石肤术",
    "Haste": "加速术",
    "HoldMonster": "定身怪物",
    "HoldMonsterMass": "群体定身怪物",
    "InvisibilityGreater": "高等隐形术",
    "DimensionDoor": "群体次元门",
    "Web": "蛛网术",
    "BreathOfLifeCast": "生命之息",
    "AngelFortressOfTheFaithful": "信仰堡垒",
    "AngelArmyOfHeaven": "天堂军势",
    "AngelSunMarked": "太阳印记",
    "AngelCleansingFlames": "净化烈焰",
    "CorruptedBlood": "腐化之血",
    "SiphonLife": "汲取生命",
    "RainbowArrows": "虹彩箭",
    "FieldOfFlowers": "繁花原野",
    "AbyssalStorm": "深渊风暴",
    "ZoneOfPredetermination": "预定之域",
    "SummonDragonIII": "召唤巨龙 III",
    "AbsoluteOrderFall": "绝对指令（倒）",
    "AbsoluteOrderHalt": "绝对指令（停）",
    "Waterfall": "低温瀑布",
    "TricksterPhantasmalHealer": "魅影医师",
    "TrueForm": "回归原形",
    "VampiricBlade": "吸血鬼之刃",
    "MagesDisjunction": "法师裂解术",
    "CleaveFeature": "顺势斩",
    "GreatCleaveFeature": "强力顺势斩",
    "CombatReflexes": "战斗反射",
    "Disruptive": "扰乱施法",
    "ImprovedCritical": "精通重击",
    "Outflank": "包抄",
    "RageFeature": "狂暴",
    "SpellbreakerFeature": "破法者",
    "WeaponFinesse": "武器娴熟",
    "Slow": "缓慢术",
    "ChaosHammer": "混沌之锤",
    "SummonMonsterVIISingle": "召唤怪物 VII",
    "SummonMonsterVIIISingle": "召唤怪物 VIII",
    "AnimateDead": "操纵亡者",
    "DimensionDoorCasterOnly": "单体任意门",
    "Heal": "医疗术",
    "GoldenDragonBreathAbility": "金龙吐息",
    "ChainLightning": "链状闪电",
    "PhantasmalKiller": "魅影杀手",
    "Weird": "诡影杀手",
    "BestowCurse": "降咒",
    "Doom": "丧志术",
    "Glitterdust": "闪光尘",
}

PATH_CN = {
    "Angel": "天使",
    "Demon": "恶魔",
    "Aeon": "御衡者",
    "Azata": "灵使",
    "Lich": "巫妖",
    "Trickster": "诡计大师",
    "Devil": "魔鬼",
    "GoldDragon": "金龙",
    "Legend": "传奇",
    "SwarmThatWalks": "虫群",
}

# 觉醒序数：首次 / 二次 / 三次 …
AWAKEN_CN = ("首", "二", "三", "四", "五")
ORDINAL_CN = ("一", "二", "三", "四", "五")
TIER_LEVELS = (1, 5, 9, 13, 17)


def name_cn(name):
    return ABILITY_CN.get(name, ENCH_CN.get(name, name))


def pronoun(it):
    kind = it.get("kind") or ""
    cn = it.get("cn") or ""
    if "斗篷" in cn or kind == "shoulders":
        return "此斗篷"
    if kind == "armor":
        return "此法袍" if "十字褡" in cn else "此护甲"
    if kind == "belt":
        return "此圣契" if "圣契" in cn else "此腰带"
    if kind == "feet":
        return "此战靴"
    if kind == "neck":
        return "此砂漏" if "砂漏" in cn else "此护符"
    if kind == "ring":
        return "此指环"
    if kind == "shirt":
        return "此秘宝"
    if kind == "wrist":
        return "此围巾" if "围巾" in cn else "此护腕"
    if kind == "gloves":
        return "此臂铠" if "肩甲" in cn else "此护手"
    if kind == "head":
        return "此头盔"
    if kind == "staff":
        return "此杖"
    wtype = (it.get("wtype") or "").lower()
    if "dagger" in wtype:
        return "此匕"
    if "scimitar" in wtype or "saber" in wtype:
        return "此刀"
    if "estoc" in wtype:
        return "此剑"
    if "trident" in wtype:
        return "此戟"
    if "sword" in wtype or "blade" in wtype:
        return "此剑"
    if "axe" in wtype:
        return "此斧"
    if "crossbow" in wtype or "bow" in wtype:
        return "此弩"
    return "此武器"


DESCRIPTOR_WORD = {
    "1": "火焰", "2": "酸蚀", "4": "寒冷", "8": "电", "16": "心智",
    "32": "音波", "1073741824": "音波", "64": "毒素", "128": "力场",
    "1073741832": "电击或音波",
}


def descriptor_cn(key):
    key = str(key)
    return DESCRIPTOR_WORD.get(key) or (element_cn(key) if key not in DESCRIPTOR_WORD else key)


def element_cn(key):
    key = str(key)
    return ELEMENT_CN.get(key) or DESC_MASK_CN.get(key, key)


# ---------------------------------------------------------------- 单词条
def _up(text):
    """把增量句改成累计句。"""
    if "提高 " in text:
        return text.replace("提高 ", "提高至 ", 1)
    if " +" in text:
        return text.replace(" +", " 升至 +", 1)
    return text


def stat_line(stat, value, descr=None):
    suffix = ""
    if descr:
        word = DESCRIPTOR_CN.get(descr, descr)
        suffix = (" " + word) if word else "（无类型）"
    if stat in SAVE_STATS:
        return "%s %+d%s" % (SAVE(SAVE_STATS[stat]), value, suffix)
    if stat == "Initiative":
        return "%s %+d%s" % (INIT, value, suffix)
    if stat == "AdditionalCMD":
        return "%s %+d%s" % (CMD, value, suffix)
    if stat == "AdditionalAttackBonus":
        return "%s %+d%s" % (ATK, value, suffix)
    if stat == "AC":
        return "%s %+d%s" % (g("Armor_Class", "防御等级"), value, suffix)
    if stat == "BaseAttackBonus":
        return "基础攻击加值 +%d" % value
    if stat == "AdditionalDamage":
        return "武器伤害 %+d%s" % (value, suffix)
    if stat == "Speed":
        return "移动速度 +%d 尺%s" % (value, suffix)
    if stat in STAT_TAGS:
        tag, cn = STAT_TAGS[stat]
        disp = g(tag, cn) if tag else cn
        return "%s %+d%s" % (disp, value, suffix)
    return "%s %+d%s" % (stat, value, suffix)


def special_line(tag, it, stage=1):
    p = pronoun(it)
    table = {
        "greater_persistent_metamagic": "白名单死灵法术常驻顽强；每天可施放 3 个顽强法术",
        "greater_maximize_metamagic": "每天可施放 3 个极效且瞬发法术与 3 个顽强且瞬发法术",
        "sandro_lesser_metamagic": "每天可施放 1 个极效或瞬发法术（共用充能）",
        "masterpiece_metamagic": "每天可施放 3 个强效且极效法术，并无视目标法术抗力",
        "heartrend_hymn_metamagic": "每天可施放 4 个延时且极效支援或治疗法术",
        "urgash_fire_metamagic": "每场战斗可施放 2 个强效且极效火焰法术",
        "tides_cold_metamagic": "每场战斗可施放 2 个极效且顽强寒冷法术",
        "lesser_extend_metamagic": "每天可施放 3 个延时法术",
        "greater_extend_metamagic_5": "每天可施放 5 个延时法术",
        "lesser_asha_metamagic": "每天可施放 2 个强效且增效法术",
        "empower_maximize_metamagic": "每天可施放 4 个强效、极效且增效法术",
        "greater_extend_metamagic": (
            "每天可施放 3 个延时法术"
            + ("（限支援法术）" if it["slug"] == "heartrending-song" else "")),
        "persistent_sl8_metamagic": "每天可施放 3 个顽强法术（不超过 8 环）",
        "maximize_sl7_metamagic": "每天可施放 3 个极效法术（不超过 7 环）",
        "quicken_sl5_metamagic": "每天可施放 2 个瞬发法术（不超过 5 环）",
        "reroll_sr": "法术穿透检定双骰取高",
        "dex_damage_scimitar": "弯刀攻击以敏捷调整值计算伤害",
        "evasion": "常驻{g|Encyclopedia:Evasion}反射闪避{/g}",
        "ascendant_element_electricity": "电击伤害无视%s与%s" % (RES, IMM),
        "ascendant_element_fire": "火焰伤害无视%s与%s" % (RES, IMM),
        "ascendant_element_cold": "寒冷武器伤害无视%s与%s" % (RES, IMM),
        "element_toggle_electric": "可以%s将火、寒、酸、音法术伤害转为电击" % FREE,
        "spell_slot_refund": (
            "灵魂回响：伤害或控场敌人积累回响（每轮 1 次），战后按 1/2/3 层返还 1–4/5–7/8–10 环法术位"
            "（8 环日 3 / 9 环日 2 / 10 环日 1，其余每日各 4 次）"),
        "soul_slot_refund_4": "初级灵魂回响：每战至多返还 2 个 1–4 环已消耗法术位",
        "soul_slot_refund_6": "灵魂回响：每战至多返还 3 个 1–6 环已消耗法术位",
        "first_hit_2d6": "每%s首次命中额外造成 %s 挥砍伤害" % (ROUND, DICE("2d6")),
        "first_hit_4d6_fire": "每%s首次命中额外造成 %s 火焰伤害" % (ROUND, DICE("4d6")),
        "first_hit_6d6_fire": "每%s首次命中额外造成 %s 火焰伤害" % (ROUND, DICE("6d6")),
        "first_hit_heal_2d6": "每%s首次命中回复自身 %s %s" % (ROUND, DICE("2d6"), HP),
        "first_hit_heal_4d6": "每%s首次命中回复自身 %s %s" % (ROUND, DICE("4d6"), HP),
        "break_defect": "每%s首次命中标记「大破绽」：下名盟友命中额外造成 %s 无视 DR 真伤" % (ROUND, DICE("6d6")),
        "sweep": "命中波及 10 尺内至多 2 敌各受 %s 挥砍伤害" % DICE("1d6"),
        "holy_sweep_1d6": "命中波及 10 尺内至多 2 敌各受 %s 神圣伤害" % DICE("1d6"),
        "holy_sweep_2d6": "命中波及 10 尺内至多 2 敌各受 %s 神圣伤害" % DICE("2d6"),
        "holy_sweep_3d6": "命中波及 10 尺内至多 2 敌各受 %s 神圣伤害" % DICE("3d6"),
        "crit_multiplier_plus_one": "%s倍率 +1" % CRIT,
        "crit_multiplier_plus_two": "%s倍率 +2" % CRIT,
        "crit_range_plus_one": "%s威胁范围 +1" % CRIT,
        "crit_slow": "%s使目标减速 5 %s" % (CRIT, ROUND),
        "crit_dispel_15": "%s以 15 级%s解除目标 1 项增益" % (CRIT, CL),
        "crit_dispel_20": "%s以 20 级%s解除目标 1 项增益" % (CRIT, CL),
        "evil_target_bonus": "对邪恶生物额外造成 %s 神圣/魔法伤害" % DICE("2d6"),
        "hit_force_2d6": "命中额外造成 %s 力场伤害" % DICE("2d6"),
        "hit_force_4d6": "命中额外造成 %s 无视 DR 力场伤害" % DICE("4d6"),
        "hit_force_1d8": "命中额外造成 %s 力场伤害" % DICE("1d8"),
        "aoo_2d6": "%s命中额外造成 %s 挥砍伤害" % (AOO, DICE("2d6")),
        "aoo_4d6": "%s命中额外造成 %s 挥砍伤害" % (AOO, DICE("4d6")),
        "aoo_2d6_force": "%s命中额外造成 %s 力场伤害" % (AOO, DICE("2d6")),
        "aoo_4d6_force": "%s命中额外造成 %s 无视 DR 力场伤害" % (AOO, DICE("4d6")),
        "aoo_2d6_cold": "%s命中额外造成 %s 寒冷伤害" % (AOO, DICE("2d6")),
        "aoo_4d6_cold": "%s命中额外造成 %s 寒冷伤害" % (AOO, DICE("4d6")),
        "kill_fast_healing": "击杀后获快速治疗 5（3 %s）" % ROUND,
        "kill_fast_healing_8": "击杀后获快速治疗 8（3 %s）" % ROUND,
        "kill_bonus_2": "击杀后攻击 +2（3 %s）" % ROUND,
        "kill_bonus_4": "击杀后攻击 +4（3 %s）" % ROUND,
        "kill_energy_2d6": "击杀后武器附 %s 电击伤（3 %s）" % (DICE("2d6"), ROUND),
        "kill_energy_4d6": "击杀后武器附 %s 电击伤（3 %s）" % (DICE("4d6"), ROUND),
        "charge_2d6_slashing": "冲锋额外造成 %s 挥砍伤害" % DICE("2d6"),
        "charge_4d6_slashing": "冲锋额外造成 %s 挥砍伤害" % DICE("4d6"),
        "charge_2d6_cold": "冲锋或%s额外造成 %s 寒冷伤害" % (AOO, DICE("2d6")),
        "charge_4d6_cold": "冲锋或%s额外造成 %s 寒冷伤害" % (AOO, DICE("4d6")),
        "charge_2d6_force": "冲锋额外造成 %s 力场伤害" % DICE("2d6"),
        "charge_4d6_force": "冲锋或%s额外造成 %s 无视 DR 力场伤害" % (AOO, DICE("4d6")),
        "charge_extra_attack": "冲锋后额外获得 1 次全 BAB 攻击",
        "bleed_1d6": "命中施加「深渊骨蚀」（每%s %s 直伤）" % (ROUND, DICE("1d6")),
        "bleed_2d6": "命中施加「深渊骨蚀」（每%s %s 直伤）" % (ROUND, DICE("2d6")),
        "bleed_3d6": "命中施加「深渊骨蚀」（每%s %s 直伤）" % (ROUND, DICE("3d6")),
        "bleed_4d6": "命中施加「深渊骨蚀」（每%s %s 直伤）" % (ROUND, DICE("4d6")),
        "bleed_5d6": "命中施加「深渊骨蚀」（每%s %s 直伤）" % (ROUND, DICE("5d6")),
        "battle_inspiration": "主动「战斗鼓舞」（每%s 3 次，%s，1 小时内额外 +1 次攻击）" % (REST, FREE),
        "sneak_extra_2d6": "偷袭额外 +%s 伤害" % DICE("2d6"),
        "sneak_extra_4d6": "偷袭额外 +%s 伤害" % DICE("4d6"),
        "first_shot_double_bolt": "每轮首次射击射出两支弩矢",
        "ally_aura_morale_1": "30 尺友军攻击与全豁免 +1 士气",
        "ally_aura_morale_2": "30 尺友军攻击与全豁免 +2 士气",
        "ally_aura_ac_saves": "30 尺友军%s与全豁免 +3 崇圣" % AC,
        "ally_aura_sacred_1": "30 尺友军%s与全豁免 +1 崇圣" % AC,
        "ally_aura_sacred_2": "30 尺友军%s +1、%s与全豁免 +2（崇圣）" % (ATK, AC),
        "ally_aura_sacred_3": "30 尺友军%s +2、%s与全豁免 +3（崇圣），免疫恐惧" % (ATK, AC),
        "ally_aura_sacred_4": "30 尺友军%s +3、%s与全豁免 +4（崇圣），免疫恐惧" % (ATK, AC),
        "ally_aura_sacred_5": "30 尺友军%s +5（无类型），免疫恐惧、即死与心智控制，武器视同善良与神圣" % INIT,
        "ally_aura_cold_20": "15 尺友军寒冷抗性 20",
        "ally_aura_cleansing_v": "30 尺友军 SR 15 + 等级/2，免疫疾病、毒素与能量吸取",
        "ally_aura_celestial": "30 尺友军%s与全豁免 +4 崇圣、全五系抗性 20，免疫恐惧与支配" % AC,
        "breath_of_life_rescue": "每日 1 次濒死自动触发满效《生命之息》（CL 18）",
        "crit_smiting_dispel_25": "重击或爆发触发《噬敌》（物理伤 ×2 + CL 25 高等解除）",
        "active_smiting_2": "每战 2 次（迅捷动作）开启《噬敌》（下次物理伤 ×2）",
        "crit_smiting_phys_2": "确认重击触发《噬敌》（物理伤 ×2）",
        "griffin_mark": "受近战攻击（含未中）标记攻击者",
        "griffin_counter": "每轮首次受击自动反斩 1 次；借机降目标 AC -2（2 轮，至多 2 层）",
        "griffin_aoo_touch_trip": "每轮额外 2 次借机；借机按接触 AC 结算并附免费绊摔",
        "iron_feather_stun": (
            "受击令攻击者攻击 -2、AC -2（1 轮）" if stage >= 3 else "受击令攻击者攻击 -2（1 轮）"
        ),
        "iron_feather_downgrade": "每战 2 次将震慑/麻痹/晕眩等强控降级为 1 轮《恍惚》",
        "iron_feather_parry": "强化受击格挡反击",
        "iron_feather_reflect_lethal": "每战 1 次免疫致死能量/法术伤害并反弹一半",
        "flawless_opening_2": "命中叠「无瑕破绽」（AC -2，至多 2 层）",
        "flawless_opening_3": "命中叠「无瑕破绽」（AC -2，至多 3 层，全队共享）",
        "seeing_gap_touch_1": "「见隙刺击」（每战 1 次，迅捷，3 轮内按接触 AC 结算）",
        "seeing_gap_touch_2": "「见隙刺击」（每战 2 次，迅捷，3 轮内按接触 AC 结算，重击续延 3 轮）",
        "weakness_sense": "常驻《弱点感知》（伤害骰双骰取高）",
        "cleaver_shatter_6": "命中附流血与「碎甲」（天生 AC -1，至多 6 层）",
        "cleaver_shatter_8": "命中附流血与「碎甲」（天生 AC -1，至多 8 层）",
        "cleaver_combo": "同轮第 2 刀起命中 +2、附 %s 钝击伤害" % DICE("2d6"),
        "cleaver_frenzy_2": "「狂斩沸腾」（每战 2 次，自由动作，5 轮内主手额外 +1 次全 BAB 攻击）",
        "assassin_pierce_imm": "夹击或异常目标强行偷袭并穿透 50% 重击/偷袭免疫；每轮首次偷袭按接触 AC 结算",
        "assassin_force_3d6": "偷袭额外造成 %s 无视 DR 力场伤" % DICE("3d6"),
        "assassin_force_5d6": "偷袭额外造成 %s 无视 DR 力场伤" % DICE("5d6"),
        "assassin_auto_crit_opener": "战斗首轮或脱隐首击自动确认重击",
        "chaos_1d4": "每次攻击附 %s 直伤" % DICE("1d4"),
        "chaos_unbalance": "命中令目标失敏且全豁免 -2（1 轮）",
        "chaos_crit_hammer_steal": "重击触发《混乱之锤》（CL 20 / DC 30）并窃取 1 项增益化为 +3d6 全伤（3 轮）",
        "pirate_opening_1d6": "每轮先手或首击额外造成 %s 伤害" % DICE("1d6"),
        "pirate_r1_atk_3": "战斗首轮攻击 +3",
        "pirate_haste_strip_2": "加速或先手时攻击 +2 并剥除目标 2 点闪避/敏捷 AC",
        "pirate_r1_extra_atk": "战斗首轮额外 +1 次全 BAB 攻击（与加速叠加）",
        "pirate_crit_team_buff": "重击使 30 尺友军攻伤 +2 士气（1 轮）",
        "flame_mark_3": (
            "命中叠「龙炎印记」（火抗 -5/层，至多 3 层）并无视 15 火抗"
            if stage >= 2 else "命中叠「龙炎印记」（火抗 -5/层，至多 3 层）"
        ),
        "flame_crit_kill_fireball": "重击或击杀自动施放《火球术》（CL 15 / DC 26）",
        "flame_pierce_res_vuln25": "火焰伤无视常规火抗，命中附 2d6 灼烧并叠至 +25% 火焰易伤",
        "flame_imm_ignore_vuln25": "火焰伤无视免疫，命中附 2d6 灼烧并叠至 +25% 火焰易伤",
        "flame_first_hit_4d6": "每轮首击额外造成 %s 破防火焰伤" % DICE("4d6"),
        "flame_ash_storm_1": "每战 1 次（迅捷）释放「灰烬龙息风暴」（不伤友军，CL 20 / DC 32 致盲与 +50% 火焰易伤）",
        "kirin_chill": "命中施加「麒麟冰缓」（移速减半、反射 -2）",
        "kirin_cold_2d6_4d6": "近战命中附 %s 寒冷伤，冲锋或借机造成 %s 寒冷伤" % (DICE("2d6"), DICE("4d6")),
        "kirin_cold_2d6_6d6": "近战命中附 %s 寒冷伤，冲锋或借机造成 %s 寒冷伤" % (DICE("2d6"), DICE("6d6")),
        "kirin_ice_prison_burst": "每战首击或重击触发 15 尺「冰狱震爆」（强韧 DC 32 僵直，成功仍降全 AC 与属性 2 点）",
        "soul_neg_1d4": "命中附 %s 负能量伤" % DICE("1d4"),
        "soul_shield_drain": (
            "每轮首击回复 3d6 生命；溢出吸血转 1 分钟临时生命"
            if stage >= 4 else "溢出吸血转 1 分钟临时生命"
        ),
        "soul_neg_level_3": "每轮首击或重击施加 1 层临时负向等级（至多 3 层）",
        "soul_neg_level_5": "每轮首击或重击施加 1 层临时负向等级（至多 5 层）",
        "soul_steal_shield_4d6": "命中窃取目标护盾/抗性化为 %s 临时生命" % DICE("4d6"),
        "nemesis_ally_mark": "对刚攻击自身或 15 尺友军的敌人命中 +1",
        "nemesis_fury_4": "自身或 30 尺友军受击叠「复仇怒火」（至多 4 层，每层 +1 攻与 +1d4 电伤）",
        "nemesis_fury_5": (
            "自身或 30 尺友军受击叠「复仇怒火」（至多 5 层，最高 +3 攻、+2d6 破免电伤）；击杀叠满，受击反震，满层泄放附 DC 32 震慑与 6d6 力电爆发"
            if stage >= 5 else
            "自身或 30 尺友军受击叠「复仇怒火」（至多 5 层，最高 +3 攻、+2d6 破免电伤）；击杀叠满，受击反震"
        ),
        "balance_dispel_18": "每轮首击或重击触发 CL 18 解除魔法（至多 1 项增益）",
        "balance_unbalance_1": "命中令目标全豁免 -1",
        "balance_crit_dispel_23": "重击触发 CL 23 解除魔法（至多 2 项增益）",
        "balance_crit_steal_28": "重击以 CL 28 解除并将至多 2 项敌方增益窃取至自身",
        "arachne_silk_2": (
            "命中施加「蛛毒丝络」（移速 -10 尺、敏捷 -4、闪避 AC -2，无视毒素免疫）"
            if stage >= 3 else (
                "命中施加「蛛毒丝络」（移速 -10 尺、敏捷 -4）"
                if stage == 2 else "命中施加「蛛毒丝络」（移速 -10 尺、敏捷 -2）"
            )
        ),
        "arachne_debuff_atk_2": "对减速、纠缠或属性减损目标命中 +2",
        "arachne_web_swift": "迅捷主动「黏网束缚」（DC 26，3 次/休）；重击亦自动喷射黏网",
        "arachne_crit_slow_28": "重击附加《缓慢术》（CL 18 / DC 28）与 2d4 力敏减损",
        "arachne_crit_paralyze": "重击令非免疫强敌麻痹 1 轮（免疫者陷入 3 轮蹒跚）",
        "binding_anchor_slow5": "命中降目标移速 5 尺",
        "binding_shackle_anchor": "命中施加《次元锚》并降 AC -2（2 轮）",
        "binding_first_3d6_force": "冲锋与每轮首击额外造成 %s 力场真伤" % DICE("3d6"),
        "binding_team_res_2d6": "命中挂「锁链共鸣」，下次盟友命中额外引爆 %s 力场伤" % DICE("2d6"),
        "whistle_regen_half": "骨蚀目标的快速治疗与再生减半",
        "whistle_fort_ac_drain": "骨蚀每跳降目标强韧 -1、天生 AC -2（至多 2 层）",
        "whistle_crit_detonate": "重击立即引爆目标残留流血造成直伤",
        "wolf_flank_atk_1": "夹击目标命中 +1",
        "wolf_flank_first_2d6": "每轮首次夹击命中额外造成 %s 挥砍伤" % DICE("2d6"),
        "wolf_flank_first_4d6": "每轮首次夹击命中额外造成 %s 挥砍伤" % DICE("4d6"),
        "wolf_flank_3": "夹击命中 +2、降目标 AC -4；重击以总 AB 免费绊摔",
        "wolf_flank_5": "被夹击目标承受全队额外 %s 伤害；重击追咬 1 刀" % DICE("2d6"),
        "dirge_hymn_t1": "施放增益或治疗法术使 30 尺友军全豁免 +1 崇圣、敌军攻击 -1",
        "dirge_hymn_t2": "施放增益或治疗法术使 30 尺友军全豁免 +2 崇圣与 5 临时生命、敌军攻击 -1；支援列表时长 +50%",
        "dirge_guard_t3": "每战 3 次在 30 尺友军濒死时赋予 15 点护盾并解除恐惧与恍惚",
        "dirge_hymn_t4": "施放增益或治疗法术使 30 尺友军全豁免 +3 崇圣与 15 临时生命、敌军全豁免 -2；支援列表时长 +50%",
        "dirge_hymn_t5": "施放增益或治疗法术使 30 尺友军全豁免 +3 崇圣与 15 临时生命、敌军全豁免 -2；支援列表时长 +50%",
        "rose_res_t1": "防护、变化与幻术法术穿透 +1",
        "rose_res_t3": "防护、变化与幻术法术穿透 +6；防护、变化、幻术与治疗法术自动强效；施放治疗或增益法术时清除目标恐惧、疲惫、力竭、恶心与恍惚（每目标每轮 1 次）",
        "rose_death_ward_t5": "每战 1 次致死锁 1 HP 并本轮免伤，对 15 尺敌爆发 10d6 力场伤",
        "thunder_dual_stack": "电击与音波双系 CL / DC / 每骰加值独立叠加",
        "thunder_pierce_res": "电击伤害无视常规电抗",
        "thunder_arc_bounce": "电击命中弹射 1 名邻近敌人造成 4d6 破免电伤",
        "urgash_scorch_10": "法术与武器命中降目标火抗 -10",
        "urgash_fire_meta_cost": "火焰法术《强效》《极效》超魔环位消耗 -1",
        "urgash_fire_pierce_res": "火焰伤害无视常规火抗",
        "urgash_scorch_vuln25": "命中同时施加 +25% 火焰易伤",
        "tides_pierce_cold_50": "寒冷伤害无视常规寒抗，对寒免目标仍造成 50% 伤害",
        "tides_pierce_cold_100": "寒冷伤害无视抗性与免疫",
        "tides_ice_brittle": "寒冷伤害降目标 AC -3（2 轮）",
        "batu_sonic_pierce": "音波伤害无视抗性与常规免疫",
        "batu_shockwave": "音波法术命中降目标强韧 -2、专注 -6",
        "batu_sonic_stun_50": "单次 ≥50 音波伤或重击附震慑（免疫者改为失衡 AC -4，1 轮）",
        "nether_ray_no_save_2": "《衰弱射线》命中必附 2 点无豁免力敏惩罚",
        "sandro_vamp_shield": "《吸血鬼之触》与死灵吸血溢出转 1 分钟临时生命",
        "soulreaver_shock": "死灵、幻术或惑控法术命中降目标全豁免与 AC -2（2 轮）",
        "nameless_illusion_backlash": "幻术即死遭豁免仍造成 %s 精神反噬" % DICE("4d6"),
        "nameless_dispel_dyn_dc": "成功解除敌方增益触发《幻象冲击》（动态 DC，8d6 灵能伤与目盲）",
        "cleansing_break_wide": "《破除魔咒》解除上限放宽至全环位",
        "cleansing_aura_sr": "守护灵光赋予 15 + 等级/2 法术抗力",
        "sar_double_duration": "增益与防护法术持续时间翻倍",
        "sar_team_shield_15": "施放增益法术为 30 尺全队附 15 点崇圣临时生命",
        "oblivion_fail_ac_2": "解除检定未全剥时降目标天生 AC -2（3 轮）",
        "titan_lightning_2d6_bounce": "近战命中附 %s 破抗电伤并弹射 1 邻敌" % DICE("2d6"),
        "sandro_cloak_undead_mind": "心智法术可作用于免疫心智的不死生物，并强化心智法穿",
        "sandro_cloak_drain": "死灵或心智法术伤害/击杀敌人汲取「4 × 环位」临时生命（1 分钟）",
        "dwarven_ignore_armor_5": "无视目标 5 点护甲与盾牌 AC",
        "dwarven_touch_sniper": "「破甲狙击」（每战 1 次，迅捷，2 轮内按接触 AC 结算）",
        "shadow_axe_crit_invis_touch": "常驻 25% 虚体隐蔽；重击或击杀获 1 轮《高等隐形术》且下击打接触 AC",
        "celestial_save_ally": "每战 1 次 30 尺友军致死时自动代抵并回复 50% 最大 HP",
        "summon_aura_1": "我方召唤生物攻防 +1",
        "dragonbone_spell_save_2": "对敌方%s豁免 +2 洞察" % SPELL,
        "summon_aura_3": "召唤生物力/体 +4、天生 AC +4、寒铁穿透",
        "summon_aura_4": "召唤生物 DR 10/—、攻防 +6",
        "summon_max_3": "每战前 3 次召唤法术数量与时长极大化",
        "undead_bloodline_range": "亡灵血承%s施法距离翻倍" % SPELL,
        "cast_no_interrupt": "免疫受伤引发的施法专注打断",
        "lich_cloak_enemy_save_aura": "30 尺内敌方全豁免 -2",
        "hourglass_enemy_fort_will_aura": "30 尺内敌方强韧与意志 -2",
        "unrepentant_necro_die_profane_2": "死灵伤害法术每骰 +2 污邪伤害",
        "amulet_necro_summon_undead": "我方召唤不死与亡龙 HP +(30 + 等级 × 2)、攻伤 +4 污邪",
        "neg_energy_absorb_50": "50% 负能量伤害吸收为生命",
        "blood_scarf_temp_hp_20": "死灵法术与近战/接触伤的 20% 转为 1 分钟临时生命",
        "bone_spaulders_thorns": "遭近战命中反刺 4d6 污邪伤并降强韧 -2（2 轮）",
        "cloak_darkness_flatfooted": "隐身、隐蔽或首轮攻击按措手不及 AC 结算",
        "melee_miss_sunder_3": "近战未命中仍降目标 AC -2（2 轮）",
        "melee_miss_sunder_4": "近战未命中仍降目标 AC -3（2 轮）",
        "melee_miss_sunder_5": "近战未命中仍降目标 AC -4（2 轮）",
        "staff_overcharge_3": "每天 1 次「亚山秘能过载」（全王朝法杖共用）",
        "staff_overcharge_4": "每天 1 次「亚山秘能过载」（全王朝法杖共用）",
        "staff_overcharge_5": "每天 1 次「亚山秘能过载」（全王朝法杖共用）",
        "angelic_hearth_1": "「守护炉台」（1 次/休，标准动作，30 尺 10 分钟）：友军攻击 +4 表现、全豁免 +4 抗力",
        "angelic_hearth_2": "「守护炉台」（1 次/休，标准动作，30 尺 10 分钟）：友军攻击 +5 表现、全豁免 +5 抗力",
        "angelic_hearth_3": "「守护炉台」（1 次/休，标准动作，30 尺 10 分钟）：友军攻击 +6 表现、全豁免 +6 抗力",
        "angelic_hearth_4": "「守护炉台」（1 次/休，标准动作，30 尺 10 分钟）：友军攻击 +8 表现、全豁免 +8 抗力",
        "angelic_hearth_5": "「守护炉台」（1 次/休，标准动作，30 尺 10 分钟）：友军攻击 +10 表现、全豁免 +10 抗力",
    }
    return table.get(tag)


def vanilla_spell_desc(name):
    entry = vanilla_text.VANILLA_SPELLS.get(name) or {}
    return (entry.get("desc_zh") or "").strip()


def ability_card_desc(name, uses, cl, dc, shared_pool=False, is_no_save=False, opts=None):
    """T2 rule: reuse full native zhCN spell body + concise item cast/charge footer."""
    opts = dict(opts or {})
    body = vanilla_spell_desc(name)
    act = opts.get("action")
    act_cn = {"Swift": "，迅捷动作", "Free": "，%s" % FREE}.get(act, "")
    per_combat = bool(opts.get("per_combat"))
    freq = ("每场战斗 %d 次" % uses) if per_combat else ("每天 %d 次" % uses)

    if name == "KiExtraAttack":
        footer = "装备主动（%s，持续 1 小时）：%s。" % (FREE, freq)
    else:
        cl_txt = ("动态%s（等级%+d）" % (CL, int(opts.get("cl_bonus", 0))) if opts.get("cl_bonus")
                  else "动态%s" % CL) if cl == "dyn" else ("%s %s" % (CL, cl))
        parts = [cl_txt + act_cn]
        if not is_no_save:
            if dc == "dyn":
                parts.append("动态%s" % DC)
            elif dc:
                parts.append("%s %s" % (DC, dc))
        pool_note = ("同阶共用充能，%s" % freq) if shared_pool else freq
        footer = "装备主动（%s）：%s。" % ("，".join(parts), pool_note)
    return (body + "\n\n" + footer) if body else footer


def resonance_card_desc(name, path_cn, uses):
    """T2 rule for mythic resonance abilities: full native zhCN body + resonance footer."""
    body = vanilla_spell_desc(name)
    footer = "道途共鸣（%s，13 级且神话 6 阶，%s）：每天 %d 次。" % (path_cn, FREE, uses)
    return (body + "\n\n" + footer) if body else footer


def ability_line(name, uses, cl, dc, opts=None, brief=False):
    opts = dict(opts or {})
    freq = ("每战 %d 次" % uses) if opts.get("per_combat") else ("每天 %d 次" % uses)
    disp = opts.get("name_cn") or name_cn(name)
    if brief:
        return "%s「%s」" % (freq, disp)
    act_cn = {"Swift": "迅捷", "Free": FREE}.get(opts.get("action"), "")
    if name == "LichSummonAbilityTier9":
        return "%s「召唤掠劫亡龙」（1 分钟）" % freq
    cl_s = ("动态" + ("%+d" % opts["cl_bonus"] if opts.get("cl_bonus") else "")) if cl == "dyn" else str(cl)
    meta = [x for x in (act_cn, "%s %s" % (CL, cl_s)) if x]
    if dc == "dyn" and name not in vanilla_text.NO_SAVE_SPELLS:
        meta.append("动态%s" % DC)
    elif dc and name not in vanilla_text.NO_SAVE_SPELLS:
        meta.append("%s %s" % (DC, dc))
    return "%s「%s」（%s）" % (freq, disp, "，".join(meta))


# ---------------------------------------------------------------- 差分
SCALARS = ("allcl", "pen", "dispel", "dr", "fort", "fastheal", "aoo", "blindsight")
DICTS = ("st", "sdc", "scl", "ddc", "dcl", "die", "res", "listcl", "pen_descriptor")
LISTS = ("special", "ench", "feats", "cond", "pierce")


def _delta(cur, prev):
    """数值差分；prev 缺省视为 0。"""
    cur = cur or 0
    prev = prev or 0
    return cur - prev


BLOCKED_TAGS = {}


def pending_notes(it):
    """返回该武器尚未实装、因此未写进面板的机制说明（给改稿预览用）。"""
    notes = []
    stages = [it["static"]] if it.get("static") else [t for t in it.get("tiers") or []]
    for tier in stages:
        for tag in tier.get("special") or []:
            if tag in BLOCKED_TAGS and BLOCKED_TAGS[tag] not in notes:
                notes.append(BLOCKED_TAGS[tag])
    return notes


PROF_CN = {"Estoc": "穿甲剑", "Scimitar": "弯刀", "Longsword": "长剑", "Greatsword": "巨剑",
           "Greataxe": "巨斧", "Dagger": "匕首", "ElvenCurvedBlade": "精灵弯刃",
           "Trident": "三叉戟", "HeavyCrossbow": "重弩", "Battleaxe": "战斧"}


def tier_clauses(it, tier, prev, stage, split_native=False):
    """本阶新增内容 → 子句列表。prev 为上一阶的累计 tier（一阶为 None）。"""
    prev = prev or {}
    out = []
    is_staff = (it.get("kind") == "staff")

    for stat, value in (tier.get("st") or {}).items():
        before = (prev.get("st") or {}).get(stat) or 0
        d = _delta(value, before)
        if d:
            out.append(_up(stat_line(stat, value)) if before else stat_line(stat, d))
    for prof in (tier.get("prof") or []):
        out.append("使持用者擅长使用%s" % PROF_CN.get(prof, prof))
    # 三个豁免检定同值时合并成一句；支持 st_desc 单项为 tuple 或 list of tuples
    def _pairs(sd_map, stat_k):
        val = (sd_map or {}).get(stat_k)
        if not val:
            return []
        return val if isinstance(val, list) else [val]

    save_order = ("SaveFortitude", "SaveReflex", "SaveWill")
    groups = []
    for stat in save_order:
        for descr, value in _pairs(tier.get("st_desc"), stat):
            prev_val = next((v for d2, v in _pairs(prev.get("st_desc"), stat) if d2 == descr), 0)
            d = _delta(value, prev_val)
            if not d:
                continue
            for entry in groups:
                if entry[0] == (descr, d, prev_val, value):
                    entry[1].append(stat)
                    break
            else:
                groups.append(((descr, d, prev_val, value), [stat]))
    for (descr, d, prev_val, value), stats in groups:
        names = [SAVE_STATS[s] for s in save_order if s in stats]
        joined = "所有" if len(names) == 3 else "、".join(names)
        descr_cn = DESCRIPTOR_CN.get(descr, descr or "")
        suf = (" " + descr_cn) if descr_cn else ""
        if len(names) > 1 and prev_val:
            out.append("%s豁免升至 +%d%s" % (joined, value, suf))
        elif len(names) > 1:
            out.append("%s豁免 +%d%s" % (joined, d, suf))
        elif prev_val:
            out.append(_up(stat_line(stats[0], value, descr)))
        else:
            out.append(stat_line(stats[0], d, descr))

    # 非豁免属性 (支持同属性叠多类型如 Untyped+Sacred+Profane；同描述同数值并组)
    mentals = ("Intelligence", "Wisdom", "Charisma")
    non_save_grouped = {}
    for stat, val_spec in (tier.get("st_desc") or {}).items():
        if stat in save_order:
            continue
        for descr, value in (val_spec if isinstance(val_spec, list) else [val_spec]):
            prev_val = next((v for d2, v in _pairs(prev.get("st_desc"), stat) if d2 == descr), 0)
            d = _delta(value, prev_val)
            if d:
                non_save_grouped.setdefault((descr, value, prev_val, d), []).append(stat)
    for (descr, value, prev_val, d), stats in non_save_grouped.items():
        descr_cn = DESCRIPTOR_CN.get(descr, descr or "")
        kind_suf = (" " + descr_cn) if descr_cn else "（无类型）"
        if len(stats) > 1 and all(s in STAT_TAGS for s in stats):
            names = "、".join((g(STAT_TAGS[s][0], STAT_TAGS[s][1]) if STAT_TAGS[s][0] else STAT_TAGS[s][1]) for s in stats)
            if prev_val:
                out.append("%s升至 +%d%s" % (names, value, kind_suf))
            else:
                out.append("%s +%d%s" % (names, d, kind_suf))
        else:
            for st_name in stats:
                if prev_val:
                    out.append(_up(stat_line(st_name, value, descr)))
                else:
                    out.append(stat_line(st_name, d, descr))

    def _alldc_val(v):
        if isinstance(v, list):
            return sum(x[1] if isinstance(x, tuple) else x for x in v)
        return v[1] if isinstance(v, tuple) else (v or 0)

    d_alldc = _delta(_alldc_val(tier.get("alldc")), _alldc_val(prev.get("alldc")))
    if d_alldc:
        before = _alldc_val(prev.get("alldc"))
        out.append("全%s %s%s" % (SPELL, DC, ("升至 +%d" % _alldc_val(tier.get("alldc"))) if before else ("+%d" % d_alldc)))

    for field in ("allcl", "pen"):
        d = _delta(tier.get(field), prev.get(field))
        if not d:
            continue
        before = prev.get(field) or 0
        head = ("全%s %s" % (SPELL, CL)) if field == "allcl" else ("%s穿透" % SPELL)
        out.append(head + ("升至 +%d" % tier.get(field) if before else " +%d" % d))

    def _sdc_val(v):
        if isinstance(v, tuple):
            return v[1]
        if isinstance(v, list):
            return sum(x[1] for x in v)
        return v or 0

    for field, label in (("sdc", DC), ("scl", CL)):
        grouped = {}
        for school, v_spec in (tier.get(field) or {}).items():
            value = _sdc_val(v_spec)
            before = _sdc_val((prev.get(field) or {}).get(school))
            d = _delta(value, before)
            if d:
                descr = v_spec[0] if isinstance(v_spec, tuple) else ""
                grouped.setdefault((value, bool(before), d, descr), []).append(school)
        for (value, had, d, descr), schools in grouped.items():
            names = [SCHOOL_CN.get(s, s) for s in schools]
            d_txt = ("（%s）" % DESCRIPTOR_CN.get(descr, descr)) if descr and descr != "UntypedStackable" else ""
            joined = "、".join(names)
            out.append("%s%s %s %s%s" % (joined, SPELL, label, ("升至 +%d" % value) if had else ("+%d" % d), d_txt))

    for stype, value in (tier.get("save_dc") or {}).items():
        before = (prev.get("save_dc") or {}).get(stype) or 0
        d = _delta(value, before)
        if d:
            sname = SAVE_TYPE_CN.get(stype, stype)
            out.append("%s豁免%s %s %s" % (sname, SPELL, DC, ("升至 +%d" % value) if before else ("+%d" % d)))

    if tier.get("reach") and tier.get("reach") != prev.get("reach"):
        out.append("攻击距离 +%d 尺" % int(tier["reach"]))

    dgroups = {}
    for key, value in (tier.get("ddc") or {}).items():
        v_cur = value[1] if isinstance(value, tuple) else value
        p_raw = (prev.get("ddc") or {}).get(key)
        v_pre = (p_raw[1] if isinstance(p_raw, tuple) else p_raw) or 0
        dgroups.setdefault(str(key), {})["dc"] = (v_cur, v_pre)
    for key, value in (tier.get("die") or {}).items():
        dgroups.setdefault(str(key), {})["die"] = (value, (prev.get("die") or {}).get(key) or 0)
    for key, value in (tier.get("pen_descriptor") or {}).items():
        dgroups.setdefault(str(key), {})["pen"] = (value, (prev.get("pen_descriptor") or {}).get(key) or 0)
    for key, value in (tier.get("dcl") or {}).items():
        dgroups.setdefault(str(key), {})["cl"] = (value, (prev.get("dcl") or {}).get(key) or 0)

    for key, parts in dgroups.items():
        desc = descriptor_cn(key)
        dc_v, dc_b = parts.get("dc", (0, 0))
        die_v, die_b = parts.get("die", (0, 0))
        pen_v, pen_b = parts.get("pen", (0, 0))
        cl_v, cl_b = parts.get("cl", (0, 0))

        subs = []
        if _delta(cl_v, cl_b):
            subs.append("%s %s" % (CL, ("升至 +%d" % cl_v) if cl_b else ("+%d" % cl_v)))
        if _delta(dc_v, dc_b):
            subs.append("%s %s" % (DC, ("升至 +%d" % dc_v) if dc_b else ("+%d" % dc_v)))
        if _delta(die_v, die_b):
            subs.append("每伤害%s +%d" % (DICE("骰"), die_v))
        if _delta(pen_v, pen_b):
            subs.append("法穿 %s" % (("升至 +%d" % pen_v) if pen_b else ("+%d" % pen_v)))
        if subs:
            out.append("%s描述符%s：%s" % (desc, SPELL, "、".join(subs)))

    dispel = tier.get("dispel_active") or tier.get("dispel")
    prev_dispel = prev.get("dispel_active") or prev.get("dispel")
    d = _delta(dispel, prev_dispel)
    if d:
        out.append("解除%s检定%s +%d" % (SPELL, "升至" if prev_dispel else "", dispel))

    if tier.get("dr") and tier.get("dr") != prev.get("dr"):
        out.append("%s%s %d/—" % (DR, "升至" if prev.get("dr") else "", tier["dr"]))
    if tier.get("fort") and tier.get("fort") != prev.get("fort"):
        out.append("护命%s %d%%" % ("升至" if prev.get("fort") else "", tier["fort"]))
    if tier.get("fastheal") and tier.get("fastheal") != prev.get("fastheal"):
        out.append("%s%s %d" % (FASTHEAL, "升至" if prev.get("fastheal") else "", tier["fastheal"]))
    for element, value in (tier.get("res") or {}).items():
        if value and value != (prev.get("res") or {}).get(element):
            out.append("%s%s%s %d" % (element_cn(element), RES, "升至" if (prev.get("res") or {}).get(element) else "", value))

    new_cond = [k for k in (tier.get("cond") or []) if k not in (prev.get("cond") or [])]
    if new_cond:
        names = []
        for key in new_cond:
            pair = CONDITION_CN.get(key)
            names.append(c(pair[0], pair[1]) if pair else key)
        out.append("免疫%s" % "、".join(names))

    _van_energy = {"Shock2d6": ("Electricity", 2, "D6")}
    cur_energy = list(tier.get("energy") or []) + [_van_energy[v] for v in (tier.get("van_ench") or []) if v in _van_energy]
    prev_energy = list(prev.get("energy") or []) + [_van_energy[v] for v in (prev.get("van_ench") or []) if v in _van_energy]

    new_energy = []
    for element, value, die in cur_energy:
        before = 0
        for e2, v2, _d in prev_energy:
            if e2 == element:
                before = v2
        d = _delta(value, before)
        if d:
            shown = DICE("%d%s" % (value, die.lower()))
            if before:
                new_energy.append("每次命中额外造成的%s伤害提高为 %s" % (element_cn(element), shown))
            else:
                new_energy.append("每次命中额外造成 %s 点%s伤害" % (shown, element_cn(element)))
    out.extend(new_energy)

    if not split_native:
        new_pierce = [p for p in (tier.get("pierce") or []) if p not in (prev.get("pierce") or [])]
        if new_pierce:
            out.append("%s攻击视为带有%s穿透" % (pronoun(it), "、".join(PIERCE_CN.get(p, p) for p in new_pierce)))

    if tier.get("slots") and tier.get("slots") != prev.get("slots"):
        slot_bits = ["%d–%d 环各 +%d 个" % (lvls[0], lvls[-1], amt) for amt, lvls in tier["slots"]]
        out.append("每日%s位额外增加：%s" % (SLOT, "、".join(slot_bits)))

    if tier.get("sr") and tier.get("sr") != prev.get("sr"):
        sr = tier["sr"]
        if isinstance(sr, tuple) and sr[0] == "level":
            out.append("获得%s抗力 %d + 角色等级" % (SPELL, sr[1]))
        else:
            out.append("获得%s抗力 %d" % (SPELL, sr))

    if tier.get("blindsight") and tier.get("blindsight") != prev.get("blindsight"):
        out.append("盲视 %d 尺" % tier["blindsight"])

    if tier.get("sneak_dice") and tier.get("sneak_dice") != prev.get("sneak_dice"):
        out.append("偷袭伤害骰额外提高 %s" % DICE("%dd6" % tier["sneak_dice"]))

    if tier.get("desc_imm") and tier.get("desc_imm") != prev.get("desc_imm"):
        _di_map = {16: "心智影响", 256: "毒素", 16384: "疾病"}
        _di_names = [_di_map.get(int(b), str(b)) for b in tier["desc_imm"]]
        out.append("免疫%s效应" % "与".join(_di_names))

    if tier.get("armor_enh"):
        out.append("护甲提供 +%d 护甲增强加值（含精良全板甲底座合计 +11 护甲防御等级）" % tier["armor_enh"])

    if tier.get("advance_armor"):
        asf, acp, mdex = tier["advance_armor"]
        out.append("重甲改制：最大敏捷加值上限提高 %+d、护甲检定减值消除（%+d）、奥术施法失败率降至 0%%（%d%%）"
                   % (mdex, acp, asf))

    if tier.get("conceal") and tier.get("conceal") != prev.get("conceal"):
        if "cloak_darkness_flatfooted" in (tier.get("special") or []):
            pct = "25%"
        else:
            pct = "50%" if tier["conceal"] == "Total" else "20%"
        out.append("常驻 %s 隐蔽失手率" % pct)

    if it.get("slug") == "shadowsteel-armor":
        if it.get("ignore_armor_group"):
            out.append("特殊穿戴（方案二）：免除重甲熟练度要求（除龙类外全人形均可穿戴）")
        else:
            out.append("特殊穿戴：巫妖道途或持有可与巫妖合书的奥术法书者，即使无重甲熟练也可正常穿戴（变龙形态除外）")

    if tier.get("imm_prec") and not prev.get("imm_prec"):
        out.append("免疫精准伤害")
    if tier.get("imm_drain") and not prev.get("imm_drain"):
        out.append("免疫能量与等级吸取")
    if tier.get("imm_stat_dmg") and not prev.get("imm_stat_dmg"):
        out.append("免疫属性伤害与属性吸取")

    if not split_native:
        new_ench = [e for e in (tier.get("ench") or []) if e not in (prev.get("ench") or [])]
        if new_ench:
            out.append("%s附带%s附魔" % (pronoun(it), "、".join(ENCH_CN.get(e, e) for e in new_ench)))

    new_feats = [f for f in (tier.get("feats") or []) if f not in (prev.get("feats") or [])]
    for feat in new_feats:
        out.append("获得专长「%s」" % name_cn(feat))

    prev_abil = {tuple(a[:1])[0] for a in (prev.get("abil") or [])}
    prev_abil_pairs = {(a[0], a[2]) for a in (prev.get("abil") or [])}
    for entry in (tier.get("abil") or []):
        a_name, a_uses, a_cl, a_dc = entry[0], entry[1], entry[2], entry[3]
        a_opts = entry[4] if len(entry) > 4 else None
        if (a_name, a_cl) in prev_abil_pairs and a_name in prev_abil and not (a_opts or {}).get("force_line"):
            continue
        out.append(ability_line(a_name, a_uses, a_cl, a_dc, opts=a_opts, brief=is_staff))

    prev_listcl = prev.get("listcl") or {}
    by_value = {}
    for spell, value in (tier.get("listcl") or {}).items():
        if _delta(value, prev_listcl.get(spell)):
            by_value.setdefault(value, []).append(spell)
    prev_names = set(prev_listcl)
    for value, spells in sorted(by_value.items(), reverse=True):
        rose = any(prev_listcl.get(s) for s in spells)
        if stage > 1 and prev_names and set(spells) == prev_names:
            out.append("上述法术 %s %s +%d" % (CL, "升至" if rose else "", value))
        else:
            names = "、".join("「%s」" % name_cn(s) for s in spells)
            out.append("%s %s %s+%d" % (names, CL, "升至 " if rose else "", value))

    if _delta(tier.get("aoo"), prev.get("aoo")):
        out.append("%s命中%s +%d" % (AOO, "升至" if prev.get("aoo") else "", tier["aoo"]))

    if tier.get("damage_dice") and tier.get("damage_dice") != prev.get("damage_dice"):
        out.append("武器伤害骰提升为 %s" % DICE("%dd%d" % tuple(tier["damage_dice"])))
    if tier.get("range_ft") and tier.get("range_ft") != prev.get("range_ft"):
        out.append("射程提高至 %d 尺" % tier["range_ft"])

    new_special = [s for s in (tier.get("special") or []) if s not in (prev.get("special") or [])]
    for tag in new_special:
        if tag == "oblivion_greater_dispel":
            uses = tier.get("dispel_uses", 1)
            if is_staff:
                out.append("每天 %d 次「高等解除魔法」" % uses)
            else:
                out.append("每次%s可用 %d 次「高等解除魔法」（固定施法者等级 35，最多剥离 8 项敌方增益）" % (REST, uses))
            continue
        if tag == "oblivion_disjunction":
            if is_staff:
                out.append("共用充能池可用「法师裂解术」")
            else:
                out.append("每次%s共享充能池解锁 TTT「法师裂解术」（固定 CL 35 / 意志 DC 38）" % REST)
            continue
        if tag.startswith("oblivion_"):
            continue
        parts = tag.split("_")
        dice_part = parts[1] if len(parts) > 1 else ""
        is_dice_tag = "d" in dice_part and dice_part.replace("d", "").isdigit()
        if is_dice_tag and stage > 1 and tag.startswith("charge_") and any(
                x.startswith("charge_") for x in (prev.get("special") or [])):
            dice = dice_part
            elem = {"cold": "寒冷", "force": "力场", "slash": "挥砍"}.get(parts[2] if len(parts) > 2 else "", "")
            out.append("冲锋或发动%s时额外造成的%s伤害提高至 %s" % (AOO, elem, DICE(dice)))
            continue
        if tag.startswith("holy_sweep_") and stage > 1 and any(
                x.startswith("holy_sweep_") for x in (prev.get("special") or [])):
            dice = tag.split("_")[-1]
            out.append("命中时波及周围 10 尺内至多两名敌人的神圣伤害提高至 %s" % DICE(dice))
            continue
        line = special_line(tag, it, stage)
        if line:
            out.append(line)
    for buff_name, _cl in (tier.get("buffs") or {}).items():
        if buff_name in (prev.get("buffs") or {}):
            continue
        out.append("常驻「%s」效果" % ABILITY_CN.get(buff_name, buff_name))

    seen, uniq = set(), []
    for line in out:
        if line not in seen:
            seen.add(line)
            uniq.append(line)
    uniq.sort(key=lambda x: 1 if x.startswith("每") or x.startswith("持用者能以") or x.startswith("持用者每") else 0)
    return uniq


def _prev_listcl(prev, spells):
    values = {s: v for s, v in (prev.get("listcl") or {}).items()}
    if not values:
        return 0
    return max(values.get(s, 0) for s in spells)


def group_listcl(tier):
    grouped = {}
    for spell, value in (tier.get("listcl") or {}).items():
        grouped.setdefault(value, []).append(spell)
    return grouped


# ---------------------------------------------------------------- 整阶
def tier_sentence(it, tier, prev, stage):
    level = TIER_LEVELS[stage - 1]
    head = "%s（%d 级）：" % (["一阶", "二阶", "三阶", "四阶", "五阶"][stage - 1], level)
    clauses = tier_clauses(it, tier, prev, stage)
    if stage == 1 and it.get("kind") == "staff":
        clauses = ["武器增强固定 +5"] + clauses
    body = "；".join(clauses) if clauses else "随等级成长"
    return head + body + "。"


# ---------------------------------------------------------------- 静态死灵防具/饰品精修文本
_SET_SUMMARY_POLISHED = {
    "LichSet": (
        "套装·大巫妖（2/4/6 件，可由 1 件死灵兵器或泛用替补计件）："
        "2 件全法术 CL +2、法穿 +4、死灵/咒法 DC +1、50% 负能量吸收；"
        "4 件全 DC +1，死灵/咒法攻击或控场附 CL d6 污邪伤并获 40+等级×3 临时生命；"
        "6 件智感魅 +4 污邪、全 DC +2、免流血/毒/病/震慑、每战 1 次锁 1 HP 并回 100 HP。"
        "（主角共鸣：2 件持久法术，4 件高等持久法术）"
    ),
    "UndeadKingSet_self": (
        "套装·鬼王斗篷（2/3/4 件，可由 1 件死灵兵器或泛用替补计件）："
        "2 件全豁免 +7 抗力、免能量/等级吸取、死灵 DC +2、心智 DC +3；"
        "3 件全 1–10 环法术位 +1、全 DC +2；"
        "4 件智感魅 +4 洞察、友方不死全属性 +6 污邪与 DR 10/善良，施放 ≥6 环死灵法术或击杀自动唤起强化掠劫亡龙。"
        "（主角共鸣：2 件持久法术，3 件高等持久法术）"
    ),
    "UndeadKingSet": (
        "套装·鬼王斗篷（2/3/4 件，与《桑德罗的斗篷》等成套）："
        "2 件全豁免 +7 抗力、免能量/等级吸取、死灵 DC +2、心智 DC +3；"
        "3 件全 1–10 环法术位 +1、全 DC +2；"
        "4 件智感魅 +4 洞察、友方不死强化与自动唤起强化掠劫亡龙。"
        "（主角共鸣：2 件持久法术，3 件高等持久法术）"
    ),
    "CursedArmorSet": (
        "套装·诅咒铠甲（2/3/4 件）："
        "2 件全豁免 +4 抗力、+5 偏斜 AC、全 CL/DC +1、死灵/咒法 DC +1；"
        "3 件 30 尺敌方四重灾厄灵光（迟缓、战栗、力敏 -4、攻与全豁免 -2）；"
        "4 件齐穿重装并持死灵兵器，按剑或杖触发对应共鸣。"
        "（主角共鸣：2 件持久法术，3 件高等持久法术）"
    ),
    "UniversalNecroWildcard": (
        "死灵泛用替补：已穿戴至少 1 件任意死灵套装主件时，额外计作 +1 件（单角色上限 +1）。"
    ),
}


def static_polished_body(it):
    """返回 15 件静态死灵防具/饰品的简洁规则正文，供物品卡、附魔与特性复用。"""
    slug = it.get("slug")
    if slug == "cloak-of-sandro":
        return "\n".join([
            "所有%s +4 抗力；%s穿透 +4；死灵与心智%s %s 各 +3。" % (SAVE(""), SPELL, SPELL, DC),
            "亡灵血承%s施法距离翻倍；心智%s可作用于免疫心智的不死生物，并强化心智法穿。" % (SPELL, SPELL),
            "吸魂屏障：死灵或心智%s伤害/击杀敌人时，获得「4 × 法术环位」临时%s（1 分钟）。" % (SPELL, HP),
            "每日额外法术位：1–3 环 +3、4–6 环 +2、7–10 环 +1。",
        ])
    if slug == "amulet-of-necromancy":
        return "\n".join([
            "+7 天生护甲增强 %s；%s 5/—。" % (AC, DR),
            "死灵%s %s +2、%s +2（洞察）；咒法%s %s +2。" % (SPELL, CL, DC, SPELL, DC),
            "友方召唤不死与亡龙 %s +(30 + 召唤者等级 × 2)，攻伤 +4 污邪。" % HP,
            "每天可施放 2 次「操纵亡者」（动态%s）。" % CL,
        ])
    if slug == "heart-of-darkness":
        return "\n".join([
            "%s、%s各 +6 污邪。" % (g("Charisma", "魅力"), g("Constitution", "体质")),
            "全%s %s +2；幻术%s %s 额外 +2。" % (SPELL, DC, SPELL, DC),
            "承受负能量伤害减半并将 50%% 转化为自身%s。" % HP,
        ])
    if slug == "blood-scarf":
        return "\n".join([
            "+9 护甲 %s；%s抗力 32。" % (AC, SPELL),
            "变化%s %s +2；惑控%s %s +2（洞察）。" % (SPELL, DC, SPELL, DC),
            "死灵%s与近战/接触攻击伤害的 20%% 转化为 1 分钟临时%s。" % (SPELL, HP),
        ])
    if slug == "skull-ring":
        return "\n".join([
            "+7 偏斜 %s；50%% 护命。" % AC,
            "%s穿透 +3；死灵与心智%s %s 各 +2。" % (SPELL, SPELL, DC),
        ])
    if slug == "cloak-of-the-lich":
        return "\n".join([
            "所有%s +7 抗力；负能量%s 30；免疫能量/等级吸取与属性伤害/吸取。" % (SAVE(""), RES),
            "死灵与咒法%s %s 各 +2（洞察）。" % (SPELL, DC),
            "尸巫枯萎灵光：30 尺内敌方全%s -2。" % SAVE(""),
        ])
    if slug == "libram-of-last-rites":
        return "\n".join([
            "%s、%s、%s各 +8 增强。" % (g("Strength", "力量"), g("Dexterity", "敏捷"), g("Constitution", "体质")),
            "全%s %s +2；咒法%s %s 额外 +2；免疫受伤引发的施法打断。" % (SPELL, DC, SPELL, DC),
            "每天可施放 3 个顽强法术（不超过 8 环）。",
        ])
    if slug == "boots-of-the-walking-dead":
        return "\n".join([
            "移动速度 +15 尺；%s +6 洞察；常驻「行动自如」。" % INIT,
            "死灵%s %s +2；变化与塑能%s %s 各 +2。" % (SPELL, CL, SPELL, DC),
        ])
    if slug == "hourglass-of-order":
        return "\n".join([
            "所有%s +3 洞察；+7 天生护甲增强 %s；%s 10/—。" % (SAVE(""), AC, DR),
            "全%s %s +1；幻术%s %s 额外 +2。" % (SPELL, DC, SPELL, DC),
            "时序凋零灵光：30 尺内敌方强韧与意志%s -2。" % SAVE(""),
        ])
    if slug == "necromancers-chasuble":
        return "\n".join([
            "+10 护甲 %s；%s抗力 22 + 角色等级。" % (AC, SPELL),
            "全%s %s +3、%s +1；死灵%s %s 额外 +3（污邪）；每日 1–6 环法术位各 +1。" % (SPELL, CL, DC, SPELL, DC),
            "每天可施放 3 个极效法术（不超过 7 环）与 2 个瞬发法术（不超过 5 环）。",
        ])
    if slug == "ring-of-the-unrepentant":
        return "\n".join([
            "+7 偏斜 %s；50%% 护命。" % AC,
            "死灵%s %s +3；咒法%s %s +2（污邪）；死灵伤害%s每%s额外 +2 污邪伤。" % (SPELL, DC, SPELL, DC, SPELL, DICE("骰")),
            "每天可迅捷施放 3 次「单体任意门」（%s 15）。" % CL,
        ])
    if slug == "bone-spaulders":
        return "\n".join([
            "%s、%s、%s各 +6 污邪；50%% 护命。" % (g("Strength", "力量"), g("Dexterity", "敏捷"), g("Constitution", "体质")),
            "死灵%s %s +2（洞察）；变化%s %s +2。" % (SPELL, DC, SPELL, DC),
            "白骨反刺：遭近战命中反刺 %s 污邪伤并降强韧 -2（2 %s）。" % (DICE("4d6"), ROUND),
        ])
    if slug == "spiders-helm":
        return "\n".join([
            "%s、%s、%s各 +8 增强。" % (g("Intelligence", "智力"), g("Wisdom", "感知"), g("Charisma", "魅力")),
            "咒法与塑能%s %s 各 +2。" % (SPELL, DC),
            "盲视 60 尺；免疫%s、心智影响与毒素。" % c("Paralyzed", "麻痹"),
        ])
    if slug == "shadowsteel-armor":
        wear_line = (
            "无重甲熟练要求（龙类除外）。"
            if it.get("ignore_armor_group")
            else "巫妖或可合书奥术施法者无需重甲熟练亦可穿戴（变龙除外）。"
        )
        return "\n".join([
            "+2 护甲增强（共 +11 护甲 %s）；%s 10/—；%s抗力 34；20%% 隐蔽。" % (AC, DR, SPELL),
            "全%s %s +2、%s +2；死灵%s %s 额外 +2（污邪）。" % (SPELL, CL, DC, SPELL, DC),
            "最大敏捷上限 +8、护甲检定减值 0、奥术失败率 0%。",
            wear_line,
        ])
    if slug == "cloak-of-darkness":
        return "\n".join([
            "所有%s +7 抗力；25%% 隐蔽；免疫能量/等级吸取与属性伤害/吸取。" % SAVE(""),
            "灵巧、诡计与隐匿 +10 表现；偷袭 +%s。" % DICE("3d6"),
            "隐身、隐蔽或战斗首%s攻击按措手不及 %s 结算。" % (ROUND, AC),
        ])
    return None


def enchant_full_desc(it, tier, stage):
    """当前激活档位的完整累计效果（不依赖上阶、不出现升至）。"""
    split_native = (not it.get("static")) and bool(it.get("tiers")) and it.get("kind") in ("melee", "staff")
    clauses = tier_clauses(it, tier, None, stage, split_native=split_native)
    enh = tier.get("enh") or 0
    if not split_native and enh and it.get("kind") in ("staff", "melee"):
        clauses = ["武器增强 +%d" % enh] + clauses
    return ("；".join(clauses) + "。") if clauses else (
        it.get("cn", "") + "专属特效。" if split_native else ("武器增强 +%d。" % enh)
    )


def item_desc(it):
    polished = static_polished_body(it)
    if polished:
        lines = [polished]
        for st_tag in (it.get("set_tags") or []):
            key = "UndeadKingSet_self" if (st_tag == "UndeadKingSet" and it.get("slug") == "cloak-of-sandro") else st_tag
            if key in _SET_SUMMARY_POLISHED:
                lines.append(_SET_SUMMARY_POLISHED[key])
        return "\n".join(lines)
    if not it.get("static"):
        # 成长型王朝武器：本体只保留极简成长说明与 [死灵兵器] 标识，不剧透未激活档位与未触发共鸣
        prefix = "[死灵兵器] " if "NecroWeaponToken" in (it.get("set_tags") or []) else ""
        return prefix + "亚山王朝武器，随使用者等级觉醒。"
    lines = []
    s = it["static"]
    clauses = tier_clauses(it, s, None, 1)
    for clause in clauses:
        lines.append(clause + "。")
    if it.get("set_tags"):
        _set_names = {
            "LichSet": _SET_SUMMARY_POLISHED["LichSet"],
            "UndeadKingSet": _SET_SUMMARY_POLISHED["UndeadKingSet"],
            "CursedArmorSet": _SET_SUMMARY_POLISHED["CursedArmorSet"],
            "UniversalNecroWildcard": _SET_SUMMARY_POLISHED["UniversalNecroWildcard"],
            "NecroWeaponToken": "[死灵兵器]",
        }
        for st_tag in it["set_tags"]:
            if st_tag in _set_names:
                lines.append(_set_names[st_tag])
    return "\n".join([x for x in lines if x and x.strip()])


PASSIVE_RESO_DESC = {
    "AngelSwordEffectBuff": "常驻「天堂之剑」（联动已习得强化）",
    "DemonRageBuff": "常驻「恶魔狂怒」（联动已激活恶魔面貌）",
}


def resonance_sentence(it):
    r_list = it.get("resonances") or ([it["resonance"]] if it.get("resonance") else [])
    parts = []
    for idx, r in enumerate(r_list):
        if r.get("per_path"):
            b = r["base_bonus"]
            parts.append(
                "道途共鸣（13 级且神话 6 阶）：当前道途原生资源上限在神话 6/8/10 阶 +%d/+%d/+%d（覆盖七大道途）。"
                % (b + 3, b + 4, b + 5)
            )
            continue
        p_cn = PATH_CN.get(r["path"], r["path"])
        if r.get("rage_plus"):
            parts.append("道途共鸣（%s，13 级且神话 6 阶）：恶魔狂怒每日次数 +%d。" % (p_cn, r["rage_plus"]))
            continue
        ab_key = r.get("ability") or ""
        if r.get("passive"):
            eff = PASSIVE_RESO_DESC.get(ab_key) or ("常驻「%s」" % name_cn(ab_key))
            parts.append("道途共鸣（%s，13 级且神话 6 阶）：%s。" % (p_cn, eff))
            continue
        ab_cn = name_cn(ab_key) if ab_key else ""
        prefix = "道途共鸣" if idx == 0 else "兼容共鸣"
        parts.append(
            "%s（%s，13 级且神话 6 阶）：%s「%s」（神话 6/8/10 阶，每天 3/4/5 次）。"
            % (prefix, p_cn, FREE, ab_cn)
        )
    return "\n".join(parts)


def tier_desc(it, tier, stage, prev=None):
    return tier_sentence(it, tier, prev, stage)


def item_desc_en(it):
    return item_desc(it)
