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
    """把增量句改成累计句：获得 +2 → 提升为 +2。"""
    return text.replace("获得 ", "提升为 ")


def stat_line(stat, value, descr=None):
    suffix = ""
    if descr:
        word = DESCRIPTOR_CN.get(descr, descr)
        suffix = (" " + word + BONUS) if word else "（无类型）"
    if stat in SAVE_STATS:
        return "使持用者在%s上获得 %+d%s" % (SAVE(SAVE_STATS[stat]), value, suffix)
    if stat == "Initiative":
        return "使持用者的%s获得 %+d%s" % (INIT, value, suffix)
    if stat == "AdditionalCMD":
        return "使持用者的%s获得 %+d%s" % (CMD, value, suffix)
    if stat == "AdditionalAttackBonus":
        return "使持用者的%s检定获得 %+d%s" % (ATK, value, suffix)
    if stat == "AC":
        if descr and suffix:
            return "使持用者的%s获得 %+d%s" % (g("Armor_Class", "防御等级"), value, suffix)
        return "使持用者的%s提高 %d" % (g("Armor_Class", "防御等级"), value)
    if stat == "BaseAttackBonus":
        return "使持用者的基础攻击加值提高 %d" % value
    if stat == "AdditionalDamage":
        return "使持用者的武器伤害获得 %+d%s" % (value, suffix)
    if stat == "Speed":
        return "使持用者的移动速度提高 %d 尺%s" % (value, suffix)
    if stat in STAT_TAGS:
        tag, cn = STAT_TAGS[stat]
        disp = g(tag, cn) if tag else cn
        if not descr:
            return "使持用者的%s提高 %d" % (disp, value)
        return "使持用者的%s获得 %+d%s" % (disp, value, suffix)
    return "使持用者的%s获得 %+d%s" % (stat, value, suffix)


def special_line(tag, it):
    p = pronoun(it)
    table = {
        "greater_persistent_metamagic": (
            "合格的巫妖及死灵白名单法术常驻顽强；其余合格法书法术可开启顽强超魔（最高 10 环，不升环，每次休息 3 次）"),
        "greater_maximize_metamagic": (
            "可切换「极效＋瞬发」或「顽强＋瞬发」（最高 10 环，不升环，每次休息各 3 次）"),
        "sandro_lesser_metamagic": (
            "提前解锁 1 次/休息的「极效 / 瞬发」小充能池（最高 10 环，不升环）"),
        "masterpiece_metamagic": (
            "额外获得「宗师权杖模式开关」：全 1–10 环法书法术皆可附加「强效＋极效＋无视法术抗力」，每次休息 3 次"),
        "heartrend_hymn_metamagic": (
            "解锁「悲歌大赞美诗」开关：施放支援或治疗法术时免升环附加延时与极效，每次休息 4 次"),
        "urgash_fire_metamagic": (
            "每场战斗可用 2 次「深渊烈焰超魔」开关：免费不升环施放「强效＋极效」火焰爆发法术"),
        "tides_cold_metamagic": (
            "每场战斗可用 2 次「寒潮极效」开关：免费不升环施放「极效＋顽强」冰系爆发法术"),
        "lesser_extend_metamagic": (
            "可开启延时超魔（最高 10 环，不升环，每次休息 3 次）"),
        "greater_extend_metamagic_5": (
            "延时超魔开关提升至每次休息 5 次（10 环以下不升环）"),
        "lesser_asha_metamagic": (
            "解锁「小八蛇」开关：2 次/休息同时附加「强效＋增效」不升环"),
        "empower_maximize_metamagic": (
            "可开启「强效＋极效＋增效」同发超魔，最高 10 环，原环位不变，每次休息 4 次"),
        "greater_extend_metamagic": (
            "可开启延时超魔，最高 10 环，原环位不变，每次休息 3 次"
            + ("（限防死结界、行动自如、高等英雄气概与支援列表）" if it["slug"] == "heartrending-song" else "")),
        "persistent_sl8_metamagic": "解锁每次休息 3 次 1–8 环免升环「顽强超魔」",
        "maximize_sl7_metamagic": "解锁每次休息 3 次 ≤7 环「极效超魔」开关",
        "quicken_sl5_metamagic": "解锁每次休息 2 次 ≤5 环「瞬发超魔」开关",
        "reroll_sr": "克服敌方法术抗力检定可掷两次骰取高",
        "dex_damage_scimitar": "以%s进行弯刀类攻击时直接改以敏捷调整值附加武器伤害（不消耗专长栏位）" % p,
        "evasion": "获得常驻{g|Encyclopedia:Evasion}反射闪避{/g}能力",
        "ascendant_element_electricity": "以%s或法术造成的电击伤害无视敌人的%s与%s" % (p, RES, IMM),
        "ascendant_element_fire": "全部火焰伤害彻底无视敌人的%s与%s" % (RES, IMM),
        "ascendant_element_cold": "寒冷武器伤害彻底无视敌人的%s与%s" % (RES, IMM),
        "element_toggle_electric": "持用者能以%s把火焰、寒冷、酸液与音波法术伤害转为电击伤害" % FREE,
        "spell_slot_refund": (
            "灵魂回响完整版：造成伤害或控制压制敌人积累回响（1 轮限攒 1 次且有可返高环时优先积攒）："
            "1 次回响返还 1–4 环法术位、2 次返还 5–7 环、3 次返还 8–10 环（8环日3/9环日2/10环日1，其余每日各4次）"),
        "soul_slot_refund_4": "解锁「初级灵魂回响」：每场战斗至多返还 2 个已消耗的 1–4 环法术位",
        "soul_slot_refund_6": "「灵魂回响」范围扩展至 1–6 环，每场战斗至多返还 3 个法术位",
        "first_hit_2d6": "每%s首次命中时额外造成 %s 点挥砍伤害" % (ROUND, DICE("2d6")),
        "first_hit_4d6_fire": "每%s首次命中时额外造成 %s 点火焰伤害" % (ROUND, DICE("4d6")),
        "first_hit_6d6_fire": "每%s首次命中时额外造成 %s 点火焰伤害" % (ROUND, DICE("6d6")),
        "first_hit_heal_2d6": "每%s首次命中目标时为自己恢复 %s 点%s" % (ROUND, DICE("2d6"), HP),
        "first_hit_heal_4d6": "每%s首次命中目标时为自己恢复 %s 点%s" % (ROUND, DICE("4d6"), HP),
        "break_defect": "每%s首次命中留下「大破绽」：下一名盟友武器命中时额外造成 %s 点无视伤害减免真伤" % (ROUND, DICE("6d6")),
        "sweep": "命中时波及目标周围 10 尺内至多 2 名其他敌人各造成 %s 点挥砍伤害" % DICE("1d6"),
        "holy_sweep_1d6": "命中波及 10 尺内至多 2 名敌人，各造成 %s 点神圣伤害" % DICE("1d6"),
        "holy_sweep_2d6": "命中波及 10 尺内至多 2 名敌人，各造成 %s 点神圣伤害" % DICE("2d6"),
        "holy_sweep_3d6": "命中波及 10 尺内至多 2 名敌人，各造成 %s 点神圣伤害" % DICE("3d6"),
        "crit_multiplier_plus_one": "%s的%s倍率提高 1" % (p, CRIT),
        "crit_multiplier_plus_two": "%s的%s倍率提高至 ×4" % (p, CRIT),
        "crit_range_plus_one": "%s的%s威胁范围扩大 1" % (p, CRIT),
        "crit_slow": "造成%s时使目标减速 5 %s" % (CRIT, ROUND),
        "crit_dispel_15": "造成%s时以 15 级%s解除目标 1 项增益" % (CRIT, CL),
        "crit_dispel_20": "造成%s时以 20 级%s解除目标 1 项增益" % (CRIT, CL),
        "evil_target_bonus": "对邪恶生物额外造成 %s 点神圣/魔法伤害" % DICE("2d6"),
        "hit_force_2d6": "每次命中额外造成 %s 点力场穿透伤害" % DICE("2d6"),
        "hit_force_4d6": "每次命中额外造成 %s 点无视DR的力场真伤" % DICE("4d6"),
        "hit_force_1d8": "每次命中额外造成 %s 点力场穿透伤害" % DICE("1d8"),
        "aoo_2d6": "发动%s命中额外造成 %s 点挥砍伤害" % (AOO, DICE("2d6")),
        "aoo_4d6": "发动%s命中额外造成 %s 点挥砍伤害" % (AOO, DICE("4d6")),
        "aoo_2d6_force": "发动%s命中额外造成 %s 点力场穿透伤害" % (AOO, DICE("2d6")),
        "aoo_4d6_force": "发动%s命中额外造成 %s 点力场真伤" % (AOO, DICE("4d6")),
        "aoo_2d6_cold": "发动%s命中额外造成 %s 点寒冷伤害" % (AOO, DICE("2d6")),
        "aoo_4d6_cold": "发动%s命中额外造成 %s 点寒冷伤害" % (AOO, DICE("4d6")),
        "kill_fast_healing": "击杀敌人后获得快速治疗 5，持续 3 %s" % ROUND,
        "kill_fast_healing_8": "击杀敌人后获得快速治疗 8，持续 3 %s" % ROUND,
        "kill_bonus_2": "击杀敌人后获得 +2 攻击，持续 3 %s" % ROUND,
        "kill_bonus_4": "击杀敌人后获得 +4 攻击，持续 3 %s" % ROUND,
        "kill_energy_2d6": "击杀后武器附带 %s 点电击伤，持续 3 %s" % (DICE("2d6"), ROUND),
        "kill_energy_4d6": "击杀后武器附带 %s 点电击伤，持续 3 %s" % (DICE("4d6"), ROUND),
        "charge_2d6_slashing": "冲锋时额外造成 %s 点挥砍伤害" % DICE("2d6"),
        "charge_4d6_slashing": "冲锋时额外造成 %s 点挥砍伤害" % DICE("4d6"),
        "charge_2d6_cold": "冲锋或发动%s额外造成 %s 点寒冷伤害" % (AOO, DICE("2d6")),
        "charge_4d6_cold": "冲锋或发动%s额外造成 %s 点寒冷伤害" % (AOO, DICE("4d6")),
        "charge_2d6_force": "冲锋时额外造成 %s 点力场伤害" % DICE("2d6"),
        "charge_4d6_force": "冲锋或发动%s额外造成 %s 点力场真伤" % (AOO, DICE("4d6")),
        "charge_extra_attack": "冲锋后立刻额外获得 1 次完整全 BAB 武器攻击",
        "bleed_1d6": "命中施加「深渊骨蚀」（每%s造成 %s 点直伤）" % (ROUND, DICE("1d6")),
        "bleed_2d6": "命中施加「深渊骨蚀」（每%s造成 %s 点直伤）" % (ROUND, DICE("2d6")),
        "bleed_3d6": "命中施加「深渊骨蚀」（每%s造成 %s 点直伤）" % (ROUND, DICE("3d6")),
        "bleed_4d6": "命中施加「深渊骨蚀」（每%s造成 %s 点直伤）" % (ROUND, DICE("4d6")),
        "bleed_5d6": "命中施加「深渊骨蚀」（每%s造成 %s 点直伤）" % (ROUND, DICE("5d6")),
        "battle_inspiration": "赋予《战斗鼓舞》（每%s 3 次，以%s获得额外 1 次攻击持续 1 小时）" % (REST, FREE),
        "sneak_extra_2d6": "偷袭额外造成 %s 点伤害" % DICE("2d6"),
        "sneak_extra_4d6": "偷袭额外造成 %s 点伤害" % DICE("4d6"),
        "first_shot_double_bolt": "每轮第一次射击同时射出两支弩矢",
        "ally_aura_morale_1": "30 尺友军灵光赋予攻击与全豁免 +1 士气%s" % BONUS,
        "ally_aura_morale_2": "30 尺友军灵光提升为攻击与全豁免 +2 士气%s" % BONUS,
        "ally_aura_ac_saves": "30 尺友军%s与%s获得 +3 崇圣%s" % (AC, SAVE("所有"), BONUS),
        "ally_aura_sacred_1": "30 尺友军灵光使全队在%s与%s获得 +1 崇圣%s" % (AC, SAVE("所有"), BONUS),
        "ally_aura_sacred_2": "30 尺友军灵光升为%s与全豁免 +2 崇圣、%s +1 崇圣" % (AC, ATK),
        "ally_aura_sacred_3": "30 尺友军灵光升为%s +2 崇圣、%s与全豁免 +3 崇圣，并免疫恐惧效应" % (ATK, AC),
        "ally_aura_sacred_4": "30 尺友军灵光升为%s +3 崇圣、%s与全豁免 +4 崇圣，并免疫恐惧效应" % (ATK, AC),
        "ally_aura_sacred_5": "30 尺友军灵光升为全队%s +5 无类型可叠加、免疫恐惧/即死与心智控制，且友军武器视同善良与神圣" % INIT,
        "ally_aura_cold_20": "15 尺友军光环赋予寒冷抗性 20",
        "ally_aura_cleansing_v": "30 尺团队守护灵光赋予法术抗力 15 + 等级/2，并免疫疾病、毒素与能量吸取",
        "ally_aura_celestial": "30 尺天界壁垒灵光使全队%s与全豁免获得 +4 崇圣%s、全五系抗性 20 并免疫恐惧与支配" % (AC, BONUS),
        "breath_of_life_rescue": "持用者生命跌至 0 以下时每日 1 次自动触发满效《生命之息》（固定 CL 18）",
        "crit_smiting_dispel_25": "确认重击或爆发时触发《噬敌》（本次打击总物理伤害 ×2 并触发固定 CL 25 高解）",
        "active_smiting_2": "每场战斗 2 次（迅捷动作）主动开启《噬敌》爆发（下次攻击总物理伤害 ×2）",
        "crit_smiting_phys_2": "确认重击触发《噬敌》（本次打击总物理伤害 ×2）",
        "griffin_mark": "受敌方近战攻击（含未中）立即标记目标「狮鹫标记」",
        "griffin_counter": "每轮首次被攻击时自动免费反斩 1 刀，借机攻击使目标 AC -2 持续 2 轮（可叠 2 层共 -4）",
        "griffin_aoo_touch_trip": "每轮额外获得 2 次借机机会；借机按接触 AC 结算并附带自动免费绊摔",
        "iron_feather_stun": "受击时使攻击者陷入「铁羽震慑」（-2 攻击，III 阶起再降 -2 AC 持续 1 轮）",
        "iron_feather_downgrade": "每场战斗 2 次自动将强控（震慑/麻痹/晕眩等）降级为《恍惚》1 轮",
        "iron_feather_parry": "强化受击格挡反击反馈",
        "iron_feather_reflect_lethal": "每场 1 次直觉偏斜护壁（全免致死能量/法术伤害并向施法者反弹一半）",
        "flawless_opening_2": "每次命中叠 1 层「无瑕破绽」（AC -2，最多 2 层共 -4）",
        "flawless_opening_3": "「无瑕破绽」叠加上限提升至 3 层（共 -6 AC，全队共享）",
        "seeing_gap_touch_1": "获得「见隙刺击」（每场 1 次迅捷开启 3 轮，以接触 AC 结算攻击）",
        "seeing_gap_touch_2": "「见隙刺击」提升至每场 2 次，且确认重击自动续杯 3 轮",
        "weakness_sense": "获得永久《弱点感知》（全部伤害骰掷两次取高）",
        "cleaver_shatter_6": "命中附加流血与「碎甲」（每次命中 -1 天生 AC，最多叠 6 层）",
        "cleaver_shatter_8": "「碎甲」叠加上限提升至 8 层（共 -8 天生 AC）",
        "cleaver_combo": "同一轮连击从第 2 刀起额外获得 +2 无类型命中与 %s 钝击碾压" % DICE("2d6"),
        "cleaver_frenzy_2": "解锁「狂斩沸腾」（每场 2 次自由动作开启 5 轮，额外 +1 全 BAB 主手攻击）",
        "assassin_pierce_imm": "夹击或目标有异常时强行触发偷袭且穿透 50% 重击与偷袭免疫；每轮首次偷袭直接打接触 AC",
        "assassin_force_3d6": "偷袭命中额外造成 %s 点无视 DR 的力场伤害" % DICE("3d6"),
        "assassin_force_5d6": "偷袭额外力场伤提升至 %s" % DICE("5d6"),
        "assassin_auto_crit_opener": "战斗首轮或隐匿脱离后首次命中自动确认重击",
        "chaos_1d4": "每次挥击附带 %s 点直伤" % DICE("1d4"),
        "chaos_unbalance": "命中注入混沌失衡使目标失敏（失去敏捷 AC）且全豁免 -2 持续 1 轮",
        "chaos_crit_hammer_steal": "重击触发《混乱之锤》（固定 CL 20 / DC 30）并窃取目标 1 项增益化为自身 +3d6 全伤持续 3 轮",
        "pirate_opening_1d6": "每回合先手或首次命中额外造成 %s 点掠夺伤害" % DICE("1d6"),
        "pirate_r1_atk_3": "每场战斗首轮额外获得 +3 攻击检定",
        "pirate_haste_strip_2": "处于加速或先手出手时，全攻击 +2 无类型命中并剥夺目标 2 点闪避/敏捷 AC",
        "pirate_r1_extra_atk": "战斗首轮直接获得额外 1 次完整全 BAB 攻击（与加速叠加）",
        "pirate_crit_team_buff": "确认重击鼓舞 30 尺内友军获得 +2 士气攻击与伤害持续 1 轮",
        "flame_mark_3": "命中叠加「龙炎印记」（-5 火抗/层，最高 3 层共 -15 火抗，II 阶起火焰伤直接穿透 15 点抗性）",
        "flame_crit_kill_fireball": "重击或击杀目标时自动朝目标释放《火球术》（固定 CL 15 / DC 26，不占动作）",
        "flame_pierce_res_vuln25": "火焰伤害无视目标常规火焰抗性，命中附带 2d6 灼烧并叠至 +25% 火焰易伤",
        "flame_imm_ignore_vuln25": "全部火焰伤害无视免疫，命中附带 2d6 灼烧并叠至 +25% 火焰易伤",
        "flame_first_hit_4d6": "每轮首次命中额外附加 %s 点破防火焰伤" % DICE("4d6"),
        "flame_ash_storm_1": "每场 1 次（迅捷动作）释放不伤友军的「灰烬龙息风暴」（固定 CL 20 / DC 32 致盲与 +50% 火焰易伤）",
        "kirin_chill": "每次挥砍使目标陷入「麒麟冰缓」（移速减半、反射 -2）",
        "kirin_cold_2d6_4d6": "每次近战命中固定附带 %s 真寒伤，冲锋或借机翻倍为 %s" % (DICE("2d6"), DICE("4d6")),
        "kirin_cold_2d6_6d6": "冲锋或借机真寒伤进一步提高至 %s" % DICE("6d6"),
        "kirin_ice_prison_burst": "每场战斗首次命中或重击引爆 15 尺「冰狱震爆」（强韧 DC 32 失败僵直，成功亦降全 AC 与属性 2 点）",
        "soul_neg_1d4": "命中额外附加 %s 点负能量伤害" % DICE("1d4"),
        "soul_shield_drain": "吸取伤害溢出转化 1 分钟临时生命护盾（IV 阶起每轮首击直接回复 3d6 生命并溢转盾）",
        "soul_neg_level_3": "每轮首击或重击施加 1 层「临时负向等级」（最高 3 层：-3 攻/-3 豁免/-15 血上限）",
        "soul_neg_level_5": "临时负向等级上限提升至 5 层",
        "soul_steal_shield_4d6": "每击窃取目标护盾或抗性化为自身 %s 点临时生命护盾" % DICE("4d6"),
        "nemesis_ally_mark": "对刚攻击过自己或 15 尺内友军的敌方目标攻击额外 +1",
        "nemesis_fury_4": "自身或 30 尺内友军受击立即叠 1 层「复仇怒火」（最高 4 层，每层 +1 攻与 +1d4 电伤）",
        "nemesis_fury_5": "「复仇怒火」扩至 5 层（总计最高 +3 攻击与 +2d6 破免电伤）；击杀叠满、IV 阶受击反震、V 阶满层泄放附固定 DC 32 震慑与 6d6 力电爆发",
        "balance_dispel_18": "每轮首次命中或重击自动对目标执行 1 次高固定 CL 18 解除魔法（至多剥 1 项增益）",
        "balance_unbalance_1": "攻击施加「失衡烙印」使目标全豁免 -1",
        "balance_crit_dispel_23": "确认重击触发固定 CL 23 解除魔法（至多剥 2 项增益）",
        "balance_crit_steal_28": "《窃法之刃》：确认重击剥除增益时（固定 CL 28），最多将敌方 2 项正面增益直接窃取到自身",
        "arachne_silk_2": "命中施加「蛛毒丝络」（移速 -10 尺、敏捷 -2/-4，III 阶起即使目标免疫毒素也必降敏捷与 2 闪避 AC）",
        "arachne_debuff_atk_2": "对受减速、纠缠或属性减损目标命中额外 +2",
        "arachne_web_swift": "解锁迅捷主动「黏网束缚」（固定 DC 26，3 次/休息），重击亦自动喷射黏网",
        "arachne_crit_slow_28": "确认重击附加《缓慢术》（固定 CL 18 / DC 28）与 2d4 敏力减损",
        "arachne_crit_paralyze": "重击令非免疫强敌麻痹 1 轮（免疫者亦陷入 3 轮《重度蹒跚》）",
        "binding_anchor_slow5": "命中使目标移速降低 5 尺",
        "binding_shackle_anchor": "「异界锁链」：命中直接施加《次元锚》禁瞬移并剥 -2 AC 持续 2 轮",
        "binding_first_3d6_force": "冲锋与每轮首次接战斩出 %s 点力场真伤" % DICE("3d6"),
        "binding_team_res_2d6": "命中为被锁目标挂「锁链共鸣」，下次承受任意盟友攻击额外引爆 %s 点力场伤" % DICE("2d6"),
        "whistle_regen_half": "受骨蚀影响目标的快速治疗与再生效果减半",
        "whistle_fort_ac_drain": "骨蚀每轮初跳伤顺带剥除目标 1 点强韧与 2 点天生 AC（最多叠 2 层共 -4 AC）",
        "whistle_crit_detonate": "重击立刻引爆目标身上全部残留流血直接造成高额真实伤害",
        "wolf_flank_atk_1": "与队友或动物伙伴夹击目标时攻击检定再 +1",
        "wolf_flank_first_2d6": "每轮首次夹击命中额外造成 %s 挥砍撕裂" % DICE("2d6"),
        "wolf_flank_first_4d6": "每轮首次夹击撕裂升至 %s 挥砍伤" % DICE("4d6"),
        "wolf_flank_3": "夹击目标额外 +2 无类型命中并撕裂 4 点AC；重击以武器总 AB 替代战技免费绊摔",
        "wolf_flank_5": "被持剑者夹击的目标承受全队额外 %s 伤；重击立刻重置追咬 1 刀" % DICE("2d6"),
        "dirge_hymn_t1": "【战地圣咏】施放有益或治疗法术自动为 30 尺友军附加 +1 崇圣全豁免、敌军 -1 攻击",
        "dirge_hymn_t2": "圣咏提升为友军 +2 崇圣全豁免并赋予 5 点临时生命；支援列表延长 50% 时长",
        "dirge_guard_t3": "【悲歌护卫】每场 3 次当 30 尺友军受损濒死时自动弹出 15 点护盾并解除恐惧与恍惚",
        "dirge_hymn_t4": "圣咏提升为友军 +3 崇圣全豁免、15 点临时生命，且范围内敌军全豁免 -2",
        "dirge_hymn_t5": "圣咏光环巩固最高阶战地庇佑效果",
        "rose_res_t1": "施放防护/变化/治疗/幻术法术充盈「玫瑰共鸣」（下一发法术 +1 法穿与 +1 DC）",
        "rose_res_t3": "高阶玫瑰共鸣使下一发法术获得 +6 法穿并免费强效，并对近身 15 尺敌人反震 4d6 穿甲棘刺力场伤",
        "rose_death_ward_t5": "每场 1 次受到致命伤时锁底保命 1 HP 并本轮免伤，对 15 尺敌人爆发 10d6 力场反伤",
        "thunder_dual_stack": "电击与音波双系各自独立计算 CL / DC / 每骰加值（兼带电与音的法术完整享受双份叠加）",
        "thunder_pierce_res": "电击法术与武器伤害无视敌方常规电击抗性",
        "thunder_arc_bounce": "电击类法术或武器命中目标后自动跳电弹射 1 名邻近敌人造成 4d6 破免电伤",
        "urgash_scorch_10": "法术与武器命中施加「恶魔焦痕」（目标火焰抗性 -10）",
        "urgash_fire_meta_cost": "为火焰法术附加《强效》或《极效》超魔时环位消耗 -1",
        "urgash_fire_pierce_res": "火焰伤害无视目标常规火焰抗性",
        "urgash_scorch_vuln25": "「恶魔焦痕」同时使目标额外承受 25% 火焰易伤",
        "tides_pierce_cold_50": "寒冷伤害无视目标常规寒冷抗性；遭遇寒免敌人时仍强行穿透造成 50% 冻伤",
        "tides_pierce_cold_100": "全面无视寒冷抗性与寒冷免疫",
        "tides_ice_brittle": "「冰脆破甲」寒冷伤害降低目标 3 点 AC 持续 2 轮（助力物理菜刀破防）",
        "batu_sonic_pierce": "音波伤害彻底无视敌人元素抗性与常规免疫",
        "batu_shockwave": "「震波碎防」音波法术命中即降敌方 2 点强韧豁免与 6 点专注检定（即使豁免成功）",
        "batu_sonic_stun_50": "单次造成 ≥50 点音波伤害或重击附带声波震慑（免疫震慑者改陷入失衡 -4 AC 1 轮）",
        "nether_ray_no_save_2": "施放《衰弱射线》时命中必附加 2 点无豁免力量与敏捷惩罚",
        "sandro_vamp_shield": "《吸血鬼之触》与死灵伤害的溢出吸血转化为 1 分钟临时生命护盾",
        "soulreaver_shock": "「灵魂震撼」：施放死灵、幻术或惑控法术命中（或遭免疫/豁免）均降低目标 2 点全豁免与 AC 持续 2 轮",
        "nameless_illusion_backlash": "幻术即死法术遭敌方豁免时仍对其追加 %s 点精神反噬直伤" % DICE("4d6"),
        "nameless_dispel_dyn_dc": "成功解除敌方增益时触发原生《幻象冲击》（动态 DC，失败造成 8d6 灵能伤与目盲）",
        "cleansing_break_wide": "本杖施放《破除魔咒》解除上限全面放宽至所有环位且改用高固定 CL",
        "cleansing_aura_sr": "守护灵光根据穿戴者等级实时赋予 15 + 等级/2 法术抗力",
        "sar_double_duration": "施放有益增益与防护法术持续时间自动延长并配合长效引擎翻倍",
        "sar_team_shield_15": "每施放增益法术顺便为 30 尺内全队附加 15 点崇圣临时生命护盾",
        "oblivion_fail_ac_2": "若施放解除检定未成功全数剥离，则强震敌方使其天生护甲 -2 持续 3 轮",
        "titan_lightning_2d6_bounce": "近战命中附带 %s 无视常规电抗雷伤并跳电弹射 1 名邻近敌人" % DICE("2d6"),
        "sandro_cloak_undead_mind": "保留心智影响法术可作用免疫心智的不死生物，并强化心智类法穿",
        "sandro_cloak_drain": "【吸魂屏障】施放死灵或心智法术伤害/击杀敌人汲取「4 × 环位」临时生命护盾（持续 1 分钟）",
        "dwarven_ignore_armor_5": "常驻无视目标 5 点护甲与盾牌防御等级",
        "dwarven_touch_sniper": "获得「破甲狙击」（每场 1 次迅捷开启 2 轮，完全按目标接触防御等级结算射击）",
        "shadow_axe_crit_invis_touch": "常驻 25% 虚体隐蔽，确认重击或击杀敌人获得 1 轮《高等隐形术》并使下次攻击按接触 AC 结算",
        "celestial_save_ally": "每场 1 次当 30 尺内友军首次生命降至 0 以下时自动触发《神佑救主》代抵致死伤并回复 50% 最大 HP",
        "summon_aura_1": "我方全体召唤生物额外获得 +1 攻防加值",
        "dragonbone_spell_save_2": "对敌方%s的豁免检定获得 +2 洞察%s" % (SPELL, BONUS),
        "summon_aura_3": "「巨龙骸骨光环」：召唤物额外 +4 力量/体质、+4 天生护甲与寒铁穿透",
        "summon_aura_4": "召唤物伤害减免提升至 10/— 并获得 +6 攻防加成",
        "summon_max_3": "每场前 3 次召唤法术生物数量与持久极大化",
        "undead_bloodline_range": "亡灵血承%s的施法距离提高一倍" % SPELL,
        "cast_no_interrupt": "施法时不会因受到伤害而被打断（免疫伤害引发的专注失败）",
        "lich_cloak_enemy_save_aura": "30 尺内敌人在所有豁免检定上承受 -2 减值",
        "hourglass_enemy_fort_will_aura": "30 尺内敌人在强韧与意志豁免检定上承受 -2 减值",
        "unrepentant_necro_die_profane_2": "所有死灵系伤害法术的每个伤害骰额外造成 2 点污邪伤害",
        "amulet_necro_summon_undead": "我方全体召唤不死生物与亡龙获得额外生命值（30 + 召唤者等级 × 2）及命中与伤害 +4 污邪加值",
        "neg_energy_absorb_50": "承受的负能量伤害减半并将吸收部分转化为自身生命值（50% 负能量吸收）",
        "blood_scarf_temp_hp_20": "造成的死灵系法术与近战/接触攻击伤害的 20% 转化为临时生命护盾（持续 1 分钟）",
        "bone_spaulders_thorns": "遭近战攻击命中时自动向攻击者反刺 4d6 点污邪伤害，并使其强韧豁免 -2（持续 2 轮）",
        "cloak_darkness_flatfooted": "处于隐身、隐蔽状态或每场战斗第 1 轮时，武器攻击直接击打目标的措手不及 AC",
        "melee_miss_sunder_3": "【兵刃破势】近战攻击即便未命中，余威也会令目标防御等级 -2（持续 2 轮）",
        "melee_miss_sunder_4": "【兵刃破势】近战攻击即便未命中，余威也会令目标防御等级 -3（持续 2 轮）",
        "melee_miss_sunder_5": "【兵刃破势】近战攻击即便未命中，余威也会令目标防御等级 -4（持续 2 轮）",
        "staff_overcharge_3": "【亚山秘能过载】（每次休息 1 次，全王朝法杖共用，迅捷动作）展开固定 5 分钟 30 尺团队爆发光环：友军攻击 +3、全法术通用 DC +3、全法术 CL +2、法穿 +20、全六维 +4；光环结束后所有曾享受过此增益的友军陷入 10 分钟「力竭」并承受 2 个临时负向等级（10 分钟）",
        "staff_overcharge_4": "【亚山秘能过载】（每次休息 1 次，全王朝法杖共用，迅捷动作）展开固定 5 分钟 30 尺团队爆发光环：友军攻击 +4、全法术通用 DC +4、全法术 CL +3、法穿 +25、全六维 +4；光环结束后反噬大幅减轻，曾受惠友军仅陷入 5 分钟「疲劳」",
        "staff_overcharge_5": "【亚山秘能过载】（每次休息 1 次，全王朝法杖共用，迅捷动作）展开固定 5 分钟 30 尺团队爆发光环：友军攻击 +5、全法术通用 DC +5、全法术 CL +4、法穿 +30、全六维 +6；已完全驾驭秘能，光环结束后无任何反噬",
        "angelic_hearth_1": "每次休息 1 次，以标准动作布下 30 尺、持续 10 分钟的「守护炉台」：区域内全队攻击 +4 表现加值、全豁免 +4 抗力加值（不依赖感知，可与崇圣灵光叠加）",
        "angelic_hearth_2": "每次休息 1 次，以标准动作布下 30 尺、持续 10 分钟的「守护炉台」：区域内全队攻击 +5 表现加值、全豁免 +5 抗力加值（不依赖感知，可与崇圣灵光叠加）",
        "angelic_hearth_3": "每次休息 1 次，以标准动作布下 30 尺、持续 10 分钟的「守护炉台」：区域内全队攻击 +6 表现加值、全豁免 +6 抗力加值（不依赖感知，可与崇圣灵光叠加）",
        "angelic_hearth_4": "每次休息 1 次，以标准动作布下 30 尺、持续 10 分钟的「守护炉台」：区域内全队攻击 +8 表现加值、全豁免 +8 抗力加值（不依赖感知，可与崇圣灵光叠加）",
        "angelic_hearth_5": "每次休息 1 次，以标准动作布下 30 尺、持续 10 分钟的「守护炉台」：区域内全队攻击 +10 表现加值、全豁免 +10 抗力加值（不依赖感知，可与崇圣灵光叠加）",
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
    freq = ("每场战斗可用 %d 次" % uses) if per_combat else ("每次%s可用 %d 次" % (REST, uses))

    if name == "KiExtraAttack":
        footer = "装备主动（%s，效果持续 1 小时）：%s，每次消耗 1 点本装备充能。" % (FREE, freq)
    else:
        cl_txt = ("动态%s（人物等级%+d）" % (CL, int(opts.get("cl_bonus", 0))) if opts.get("cl_bonus")
                  else "动态%s（随人物等级成长）" % CL) if cl == "dyn" else ("固定%s %s" % (CL, cl))
        parts = [cl_txt + act_cn]
        if not is_no_save:
            if dc == "dyn":
                parts.append("动态%s（随等级与最高精神属性成长）" % DC)
            elif dc:
                parts.append("%s %s" % (DC, dc))
        pool_note = ("同阶共享充能池，%s" % freq) if shared_pool else freq
        footer = "装备主动（%s）：%s，每次消耗 1 点本装备充能。" % ("，".join(parts), pool_note)
    return (body + "\n\n" + footer) if body else footer


def resonance_card_desc(name, path_cn, uses):
    """T2 rule for mythic resonance abilities: full native zhCN body + resonance footer."""
    body = vanilla_spell_desc(name)
    footer = "道途共鸣（仅限%s道途，13 级且神话 6 阶后可用，以%s施放）：每次%s可用 %d 次，每次消耗 1 次共鸣充能。" % (
        path_cn, FREE, REST, uses
    )
    return (body + "\n\n" + footer) if body else footer


def ability_line(name, uses, cl, dc, opts=None):
    opts = dict(opts or {})
    act_cn = {"Swift": "以迅捷动作", "Free": "以%s" % FREE}.get(opts.get("action"), "")
    freq = ("每场战斗 %d 次" % uses) if opts.get("per_combat") else ("每次%s %d 次" % (REST, uses))
    if name == "LichSummonAbilityTier9":
        return "持用者%s可使用「召唤掠劫亡龙」，以标准动作召唤亡龙持续 1 分钟（保留超自然属性）" % freq
    cl_s = ("随人物等级动态计算" + ("%+d" % opts["cl_bonus"] if opts.get("cl_bonus") else "")) \
        if cl == "dyn" else ("固定 %s" % cl)
    txt = "持用者%s可%s施放「%s」（%s %s" % (freq, act_cn, name_cn(name), CL, cl_s)
    if dc == "dyn" and name not in vanilla_text.NO_SAVE_SPELLS:
        txt += "，%s随人物属性动态计算" % DC
    elif dc and name not in vanilla_text.NO_SAVE_SPELLS:
        txt += "，%s %s" % (DC, dc)
    return txt + "）"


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


def tier_clauses(it, tier, prev, stage):
    """本阶新增内容 → 子句列表。prev 为上一阶的累计 tier（一阶为 None）。"""
    prev = prev or {}
    out = []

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
        joined = "、".join(names)
        descr_cn = DESCRIPTOR_CN.get(descr, descr or "")
        if len(names) > 1 and prev_val:
            out.append("使持用者在%s豁免检定上的%s%s提升为 +%d" % (joined, descr_cn, BONUS, value))
        elif len(names) > 1:
            out.append("使持用者在%s豁免检定上各获得 +%d %s%s" % (joined, d, descr_cn, BONUS))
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
        kind_suf = (descr_cn + BONUS) if descr_cn else "（无类型）"
        if len(stats) > 1 and all(s in STAT_TAGS for s in stats):
            names = "、".join((g(STAT_TAGS[s][0], STAT_TAGS[s][1]) if STAT_TAGS[s][0] else STAT_TAGS[s][1]) for s in stats)
            if prev_val:
                out.append("使持用者的%s%s提升为 +%d" % (names, kind_suf, value))
            else:
                out.append("使持用者的%s各获得 +%d %s" % (names, d, kind_suf))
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
        head = "使持用者所有%s的%s" % (SPELL, DC)
        out.append(head + ("提高至 %d" % _alldc_val(tier.get("alldc")) if before else "提高 %d" % d_alldc))

    for field in ("allcl", "pen"):
        d = _delta(tier.get(field), prev.get(field))
        if not d:
            continue
        before = prev.get(field) or 0
        if field == "allcl":
            head = "使持用者施放的所有%s的%s" % (SPELL, CL)
        else:
            head = "使持用者的%s穿透" % SPELL
        out.append(head + ("提高至 %d" % tier.get(field) if before else "提高 %d" % d))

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
            if len(names) == 1:
                head = "使持用者%s%s的%s" % (names[0], SPELL, label)
                out.append(head + ("提高至 %d" % value if had else "提高 %d" % d) + d_txt)
            else:
                joined = "、".join(names[:-1]) + "与" + names[-1]
                out.append("使持用者施展%s%s时，%s%s%s" % (
                    joined, SPELL, label,
                    ("提高至 %d" % value) if had else ("提高 %d" % d), d_txt))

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
        if _delta(dc_v, dc_b):
            subs.append("其%s%s" % (DC, ("提高至 %d" % dc_v) if dc_b else ("提高 %d" % dc_v)))
        if _delta(die_v, die_b):
            subs.append("该%s的每个伤害%s额外造成 %d 点伤害" % (SPELL, DICE("骰"), die_v))
        if _delta(pen_v, pen_b):
            subs.append("其%s穿透%s" % (SPELL, ("提高至 %d" % pen_v) if pen_b else ("提高 %d" % pen_v)))
        if subs:
            out.append("使持用者施展具有%s描述符的%s时，%s" % (desc, SPELL, "，".join(subs)))

        if _delta(cl_v, cl_b):
            head = "使持用者计算具有%s描述符的%s时，其%s" % (desc, SPELL, CL)
            out.append(head + ("提高至 %d" % cl_v if cl_b else "提高 %d" % cl_v))

    dispel = tier.get("dispel_active") or tier.get("dispel")
    prev_dispel = prev.get("dispel_active") or prev.get("dispel")
    d = _delta(dispel, prev_dispel)
    if d:
        if prev_dispel:
            out.append("并使持用者施放解除%s时的检定提升为 +%d %s" % (SPELL, dispel, BONUS))
        else:
            out.append("使持用者施放解除%s时的检定获得 +%d %s" % (SPELL, dispel, BONUS))

    # 伤害减免 / 护命 / 快速治疗 / 抗性 都不叠加：首现"使持用者获得"，重复"并使持用者的…提升为"
    if tier.get("dr") and tier.get("dr") != prev.get("dr"):
        if prev.get("dr"):
            out.append("并使持用者的%s提升为 %d/—" % (DR, tier["dr"]))
        else:
            out.append("使持用者获得%s %d/—" % (DR, tier["dr"]))
    if tier.get("fort") and tier.get("fort") != prev.get("fort"):
        tail = "（%s与偷袭有 %d%% 概率降为普通命中）" % (CRIT, tier["fort"])
        if prev.get("fort"):
            out.append("并使持用者的护命提升为 %d%%%s" % (tier["fort"], tail))
        else:
            out.append("使持用者获得 %d%% 护命%s" % (tier["fort"], tail))
    if tier.get("fastheal") and tier.get("fastheal") != prev.get("fastheal"):
        if prev.get("fastheal"):
            out.append("并使持用者的%s提升为 %d 点" % (FASTHEAL, tier["fastheal"]))
        else:
            out.append("使持用者获得 %d 点%s" % (tier["fastheal"], FASTHEAL))
    for element, value in (tier.get("res") or {}).items():
        if value and value != (prev.get("res") or {}).get(element):
            if (prev.get("res") or {}).get(element):
                out.append("并使持用者的%s%s提升为 %d" % (element_cn(element), RES, value))
            else:
                out.append("使持用者获得%s%s %d" % (element_cn(element), RES, value))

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
        out.append("获得 %d 尺盲视（Blindsight）" % tier["blindsight"])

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

    new_ench = [e for e in (tier.get("ench") or []) if e not in (prev.get("ench") or [])]
    if new_ench:
        out.append("%s附带%s附魔" % (pronoun(it), "、".join(ENCH_CN.get(e, e) for e in new_ench)))

    new_feats = [f for f in (tier.get("feats") or []) if f not in (prev.get("feats") or [])]
    for feat in new_feats:
        out.append("使持用者获得「%s」专长" % name_cn(feat))

    prev_abil = {tuple(a[:1])[0] for a in (prev.get("abil") or [])}
    prev_abil_pairs = {(a[0], a[2]) for a in (prev.get("abil") or [])}
    for entry in (tier.get("abil") or []):
        a_name, a_uses, a_cl, a_dc = entry[0], entry[1], entry[2], entry[3]
        a_opts = entry[4] if len(entry) > 4 else None
        if (a_name, a_cl) in prev_abil_pairs and a_name in prev_abil and not (a_opts or {}).get("force_line"):
            continue
        out.append(ability_line(a_name, a_uses, a_cl, a_dc, opts=a_opts))

    prev_listcl = prev.get("listcl") or {}
    by_value = {}
    for spell, value in (tier.get("listcl") or {}).items():
        if _delta(value, prev_listcl.get(spell)):
            by_value.setdefault(value, []).append(spell)
    prev_names = set(prev_listcl)
    for value, spells in sorted(by_value.items(), reverse=True):
        rose = any(prev_listcl.get(s) for s in spells)
        if stage > 1 and prev_names and set(spells) == prev_names:
            names = "上述这些"
            out.append("使持用者对%s法术的%s%s %d"
                       % (names, CL, "提高至" if rose else "提高", value))
        else:
            names = "、".join("「%s」" % name_cn(s) for s in spells)
            out.append("使持用者对%s的%s%s %d"
                       % (names, CL, "提高至" if rose else "提高", value))

    if _delta(tier.get("aoo"), prev.get("aoo")):
        if prev.get("aoo"):
            out.append("使持用者%s的命中提高至 +%d" % (AOO, tier["aoo"]))
        else:
            out.append("使持用者%s的命中获得 +%d" % (AOO, tier["aoo"]))

    if tier.get("damage_dice") and tier.get("damage_dice") != prev.get("damage_dice"):
        out.append("武器伤害骰提升为 %s" % DICE("%dd%d" % tuple(tier["damage_dice"])))
    if tier.get("range_ft") and tier.get("range_ft") != prev.get("range_ft"):
        out.append("射程提高至 %d 尺" % tier["range_ft"])

    new_special = [s for s in (tier.get("special") or []) if s not in (prev.get("special") or [])]
    for tag in new_special:
        if tag == "oblivion_greater_dispel":
            uses = tier.get("dispel_uses", 1)
            out.append("每次%s可用 %d 次「高等解除魔法」（固定施法者等级 35，最多剥离 8 项敌方增益）" % (REST, uses))
            continue
        if tag == "oblivion_disjunction":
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
        line = special_line(tag, it)
        if line:
            out.append(line)
    for buff_name, _cl in (tier.get("buffs") or {}).items():
        if buff_name in (prev.get("buffs") or {}):
            continue
        out.append("使持用者持续处于%s的%s效果影响下" % (ABILITY_CN.get(buff_name, buff_name), SPELL))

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
    p = pronoun(it)
    head = "%s次觉醒：%d 级时，" % (AWAKEN_CN[stage - 1], level)
    clauses = tier_clauses(it, tier, prev, stage)
    if stage == 1:
        if it.get("kind") == "staff":
            body = ("武器增强固定 +5" + ("，" + "，".join(clauses) if clauses else ""))
        else:
            awake = "%s初醒" % p
            body = awake + ("，" + "，".join(clauses) if clauses else "")
    else:
        body = "，".join(clauses) if clauses else "%s的形态更加凝实" % p
    body = body.replace("并使", "使", 1) if body.startswith("并使") else body
    return head + body + "。"


# ---------------------------------------------------------------- 静态死灵防具/饰品精修文本
_SET_SUMMARY_POLISHED = {
    "LichSet": (
        "套装·大巫妖（2/4/6 件）：与其余组件（或 1 件死灵兵器/泛用替补）齐穿，"
        "依次解锁墓园威权、噬魂污邪与「半巫妖真身（《屹立不倒》免死）」。"
    ),
    "UndeadKingSet_self": (
        "套装·鬼王斗篷（2/3/4 件）：与其余鬼王斗篷组件（或 1 件死灵兵器/泛用替补）齐穿，"
        "依次解锁 +7 全豁免抗力、全环额外法术位与强化掠劫亡龙统御。"
    ),
    "UndeadKingSet": (
        "套装·鬼王斗篷（2/3/4 件）：与《桑德罗的斗篷》等组件（或 1 件死灵兵器/泛用替补）齐穿，"
        "依次解锁 +7 全豁免抗力、全环额外法术位与强化掠劫亡龙统御。"
    ),
    "CursedArmorSet": (
        "套装·诅咒铠甲（2/3/4 件）：穿戴 2/3 件依次解锁全豁免、偏斜防御与 30 尺四重灾厄减益灵光；"
        "齐穿三件重装并持死灵兵器时，按剑或杖激活对应的 4 件共鸣。"
    ),
    "UniversalNecroWildcard": (
        "死灵泛用替补：在已穿戴至少 1 件任意死灵套装主件时，可额外计作 +1 件套装数（单角色至多生效 1 件）。"
    ),
}


def static_polished_body(it):
    """返回 15 件静态死灵防具/饰品的精修核心效果正文（不含首句与套装提示），供物品卡、附魔与特性复用。"""
    slug = it.get("slug")
    if slug == "cloak-of-sandro":
        return "\n".join([
            "穿戴者在所有%s上获得 +4 抗力%s，%s穿透提高 4，死灵系%s与心智影响%s的%s各提高 3。"
            % (SAVE(""), BONUS, SPELL, SPELL, SPELL, DC),
            "亡灵血承%s的施法距离翻倍；心智影响%s可作用于通常免疫心智的不死生物，并进一步强化心智类法术穿透。"
            % (SPELL, SPELL),
            "吸魂屏障：以死灵或心智影响%s伤害或击杀敌人时，获得相当于「4 × 法术环位」点的临时%s，持续 1 分钟。"
            % (SPELL, HP),
            "每日额外获得法术位：1–3 环各 +3、4–6 环各 +2、7–10 环各 +1。",
        ])
    if slug == "amulet-of-necromancy":
        return "\n".join([
            "穿戴者获得 +7 天生护甲增强%s的%s与%s 5/—。" % (BONUS, AC, DR),
            "死灵系%s的%s提高 2、%s提高 2（洞察），咒法系%s的%s提高 2。"
            % (SPELL, CL, DC, SPELL, DC),
            "友方全部召唤不死生物与亡龙获得额外%s（30 + 召唤者等级 × 2），攻击与伤害检定获得 +4 污邪%s。"
            % (HP, BONUS),
            "每次%s可施放 2 次「操纵亡者」（%s随人物等级成长）。" % (REST, CL),
        ])
    if slug == "heart-of-darkness":
        return "\n".join([
            "穿戴者的%s与%s各获得 +6 污邪%s。"
            % (g("Charisma", "魅力"), g("Constitution", "体质"), BONUS),
            "所有%s的%s提高 2，幻术系%s的%s额外提高 2。" % (SPELL, DC, SPELL, DC),
            "承受负能量伤害时伤害减半，并将吸收的 50%% 转化为自身%s。" % HP,
        ])
    if slug == "blood-scarf":
        return "\n".join([
            "穿戴者获得 +9 护甲%s的%s与 32 点%s抗力。" % (BONUS, AC, SPELL),
            "变化系%s的%s提高 2，惑控系%s的%s提高 2（洞察）。" % (SPELL, DC, SPELL, DC),
            "穿戴者造成的死灵系%s与近战或接触攻击伤害中，20%% 会转化为持续 1 分钟的临时%s。"
            % (SPELL, HP),
        ])
    if slug == "skull-ring":
        return "\n".join([
            "穿戴者获得 +7 偏斜%s的%s与 50%% 护命（%s与偷袭有 50%% 概率降为普通命中）。"
            % (BONUS, AC, CRIT),
            "%s穿透提高 3，死灵系%s与心智影响%s的%s各提高 2。" % (SPELL, SPELL, SPELL, DC),
        ])
    if slug == "cloak-of-the-lich":
        return "\n".join([
            "穿戴者在所有%s上获得 +7 抗力%s，并获得负能量%s 30。" % (SAVE(""), BONUS, RES),
            "免疫能量与等级吸取，以及属性伤害与属性吸取。",
            "死灵系与咒法系%s的%s各提高 2（洞察）。" % (SPELL, DC),
            "尸巫枯萎灵光：30 尺内敌人在所有%s上承受 -2 减值。" % SAVE(""),
        ])
    if slug == "libram-of-last-rites":
        return "\n".join([
            "穿戴者的%s、%s与%s各获得 +8 增强%s。"
            % (g("Strength", "力量"), g("Dexterity", "敏捷"), g("Constitution", "体质"), BONUS),
            "所有%s的%s提高 2，咒法系%s的%s额外提高 2。" % (SPELL, DC, SPELL, DC),
            "施法时不会因受到伤害而被打断（免疫伤害引发的专注失败）。",
            "每次%s可开启 3 次「顽强」超魔开关，为 1–8 环法术免费附加顽强效果且不提高环位。" % REST,
        ])
    if slug == "boots-of-the-walking-dead":
        return "\n".join([
            "穿戴者的移动速度提高 15 尺，%s获得 +6 洞察%s，并常驻「行动自如」%s效果。"
            % (INIT, BONUS, SPELL),
            "死灵系%s的%s提高 2，变化系与塑能系%s的%s各提高 2。" % (SPELL, CL, SPELL, DC),
        ])
    if slug == "hourglass-of-order":
        return "\n".join([
            "穿戴者在所有%s上获得 +3 洞察%s，获得 +7 天生护甲增强%s的%s与%s 10/—。"
            % (SAVE(""), BONUS, BONUS, AC, DR),
            "所有%s的%s提高 1，幻术系%s的%s额外提高 2。" % (SPELL, DC, SPELL, DC),
            "时序凋零灵光：30 尺内敌人在强韧与意志%s上承受 -2 减值。" % SAVE(""),
        ])
    if slug == "necromancers-chasuble":
        return "\n".join([
            "穿戴者获得 +10 护甲%s的%s，以及 22 + 角色等级的%s抗力。" % (BONUS, AC, SPELL),
            "所有%s的%s提高 3、%s提高 1；死灵系%s的%s额外提高 3（污邪）。"
            % (SPELL, CL, DC, SPELL, DC),
            "每日额外获得法术位：1–6 环各 +1。",
            "每次%s可开启 3 次 7 环及以下「极效」超魔开关与 2 次 5 环及以下「瞬发」超魔开关（均不提高环位）。" % REST,
        ])
    if slug == "ring-of-the-unrepentant":
        return "\n".join([
            "穿戴者获得 +7 偏斜%s的%s与 50%% 护命（%s与偷袭有 50%% 概率降为普通命中）。"
            % (BONUS, AC, CRIT),
            "死灵系%s的%s提高 3，咒法系%s的%s提高 2（污邪）；死灵系伤害%s的每个伤害%s额外造成 2 点污邪伤害。"
            % (SPELL, DC, SPELL, DC, SPELL, DICE("骰")),
            "每次%s可以迅捷动作施放 3 次「单体任意门」（固定%s 15）。" % (REST, CL),
        ])
    if slug == "bone-spaulders":
        return "\n".join([
            "穿戴者的%s、%s与%s各获得 +6 污邪%s，并获得 50%% 护命（%s与偷袭有 50%% 概率降为普通命中）。"
            % (g("Strength", "力量"), g("Dexterity", "敏捷"), g("Constitution", "体质"), BONUS, CRIT),
            "死灵系%s的%s提高 2（洞察），变化系%s的%s提高 2。" % (SPELL, DC, SPELL, DC),
            "白骨反刺：遭到近战攻击命中时，自动向攻击者反刺 %s 点污邪伤害，并使其强韧%s承受 -2 减值，持续 2 %s。"
            % (DICE("4d6"), SAVE(""), ROUND),
        ])
    if slug == "spiders-helm":
        return "\n".join([
            "穿戴者的%s、%s与%s各获得 +8 增强%s。"
            % (g("Intelligence", "智力"), g("Wisdom", "感知"), g("Charisma", "魅力"), BONUS),
            "咒法系与塑能系%s的%s各提高 2。" % (SPELL, DC),
            "获得 60 尺盲视，并免疫%s、心智影响与毒素效应。" % c("Paralyzed", "麻痹"),
        ])
    if slug == "shadowsteel-armor":
        wear_line = (
            "穿戴特性（方案二）：免除重甲熟练度要求，除龙类外所有人形生物均可穿戴。"
            if it.get("ignore_armor_group")
            else "穿戴特性：巫妖道途或拥有可与巫妖合书的奥术法术书者，无需重甲熟练亦可穿戴（变龙形态除外）。"
        )
        return "\n".join([
            "此全板甲提供 +2 护甲增强%s（连同底甲共提供 +11 护甲%s），并赋予%s 10/—、34 点%s抗力与常驻 20%% 隐蔽失手率。"
            % (BONUS, AC, DR, SPELL),
            "所有%s的%s提高 2、%s提高 2；死灵系%s的%s额外提高 2（污邪）。"
            % (SPELL, CL, DC, SPELL, DC),
            "重甲改制：最大敏捷加值上限提高 8 点，消除护甲检定减值，奥术施法失败率降至 0%。",
            wear_line,
        ])
    if slug == "cloak-of-darkness":
        return "\n".join([
            "穿戴者在所有%s上获得 +7 抗力%s，常驻 25%% 隐蔽失手率，并免疫能量与等级吸取、属性伤害与属性吸取。"
            % (SAVE(""), BONUS),
            "灵巧、诡计与隐匿检定各获得 +10 表现%s，偷袭伤害额外增加 %s。" % (BONUS, DICE("3d6")),
            "处于隐身、隐蔽状态或每场战斗第 1 %s时，武器攻击直接针对目标的措手不及%s结算。" % (ROUND, AC),
        ])
    return None


def item_desc(it):
    polished = static_polished_body(it)
    if polished:
        p = pronoun(it)
        lines = ["%s是一件遗落自亚山世界的圣物。" % p, polished]
        for st_tag in (it.get("set_tags") or []):
            key = "UndeadKingSet_self" if (st_tag == "UndeadKingSet" and it.get("slug") == "cloak-of-sandro") else st_tag
            if key in _SET_SUMMARY_POLISHED:
                lines.append(_SET_SUMMARY_POLISHED[key])
        return "\n".join(lines)
    lines = []
    if it.get("static"):
        s = it["static"]
        p = pronoun(it)
        head = "%s是一件遗落自亚山世界的圣物。" % p
        clauses = tier_clauses(it, s, None, 1)
        lines.append(head)
        for clause in clauses:
            lines.append(clause + "。")
    else:
        lines.append("这件圣物遗落自亚山世界，会随着持用者等级逐级觉醒；后一阶包含前一阶的益处。")
        prev = None
        for stage, tier in enumerate(it["tiers"], start=1):
            lines.append(tier_sentence(it, tier, prev, stage))
            prev = tier
    if it.get("resonances") or it.get("resonance"):
        lines.append(resonance_sentence(it))
    if it.get("set_tags"):
        _set_names = {
            "LichSet": "【大巫妖套装（2/4/6 件）】与同伴件（或 1 件死灵兵器/泛用替补）成套解锁墓园威权、噬魂污邪与「半巫妖真身（《屹立不倒》免死）」",
            "UndeadKingSet": "【鬼王斗篷套装（2/3/4 件）】与《桑德罗的斗篷》等成套补足 +7 抗力豁免、4/3/2 环法术位与强化掠劫亡龙统御",
            "CursedArmorSet": "【诅咒铠甲（2/3/4 件）】2/3 件激活全豁免/偏斜与 30 尺四合一诅咒减益光环；齐穿防具并持死灵兵器激活 4 件剑/杖分化共鸣",
            "UniversalNecroWildcard": "【死灵泛用替补】未成套主件下可替补任意死灵套装 +1 件计数（单角色最多替补 1 件且不可从 0 件激活）",
            "NecroWeaponToken": "【死灵兵器池】可作为《大巫妖》《鬼王》《诅咒铠甲》通用死灵兵器替补 +1 件（单角色封顶 +1，不可从 0 激活），亦用于触发《诅咒铠甲》4 件剑/杖分化",
        }
        for st_tag in it["set_tags"]:
            if st_tag in _set_names:
                lines.append(_set_names[st_tag])
    return "\n".join([x for x in lines if x and x.strip()])


PASSIVE_RESO_DESC = {
    "AngelSwordEffectBuff": "常驻获得「天堂之剑」状态（武器攻击附加神圣伤害、破敌穿透并联动已习得的天堂之剑强化，无需开启且不消耗次数）",
    "DemonRageBuff": "常驻获得「恶魔狂怒」状态（攻击、伤害、法术豁免难度与施法者等级随恶魔神话阶提升并联动已激活的恶魔面貌，无需开启且不消耗次数）",
}


def resonance_sentence(it):
    r_list = it.get("resonances") or ([it["resonance"]] if it.get("resonance") else [])
    parts = []
    for idx, r in enumerate(r_list):
        if r.get("per_path"):
            b = r["base_bonus"]
            parts.append(
                "道途共鸣：持用者达到 13 级且神话 6 阶后，当前道途的一项原生资源上限在神话 6/8/10 阶分别提高 +%d/+%d/+%d（覆盖天使、恶魔、御衡者、灵使、巫妖、诡计大师与魔鬼）。"
                % (b + 3, b + 4, b + 5)
            )
            continue
        p_cn = PATH_CN.get(r["path"], r["path"])
        if r.get("rage_plus"):
            parts.append(
                "道途共鸣（%s）：13 级且神话 6 阶后，恶魔狂怒每日可用次数上限 +%d。"
                % (p_cn, r["rage_plus"])
            )
            continue
        ab_key = r.get("ability") or ""
        if r.get("passive"):
            eff = PASSIVE_RESO_DESC.get(ab_key) or ("常驻获得「%s」状态（无需开启且不消耗次数）" % name_cn(ab_key))
            parts.append("道途共鸣（%s）：13 级且神话 6 阶后，%s。" % (p_cn, eff))
            continue
        ab_cn = name_cn(ab_key) if ab_key else ""
        if idx == 0:
            parts.append(
                "道途共鸣（%s）：13 级且神话 6 阶后，获得独立自由动作主动「%s」（不消耗法术位，神话 6/8/10 阶每次休息可用 3/4/5 次）。"
                % (p_cn, ab_cn)
            )
        else:
            parts.append(
                "兼容共鸣（%s）：13 级且神话 6 阶后，亦可获得独立自由动作主动「%s」（神话 6/8/10 阶每次休息可用 3/4/5 次）。"
                % (p_cn, ab_cn)
            )
    return "\n".join(parts)


def tier_desc(it, tier, stage, prev=None):
    return tier_sentence(it, tier, prev, stage)


def item_desc_en(it):
    return item_desc(it)
