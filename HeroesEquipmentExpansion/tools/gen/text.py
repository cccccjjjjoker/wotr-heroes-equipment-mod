# -*- coding: utf-8 -*-
"""Localization & polished PF1e official Chinese text formatting for HeroesEquipmentExpansion."""

SET_DESC_SUMMARY = {
    "MagisterSet": (
        "【套装：魔导师与先知（6 件）】可与一期 12 根非死灵王朝法杖共鸣（计 +1 件）。\n"
        "· 2 件：法术穿透 +4，全法术 CL +2，全法术 DC +1。\n"
        "· 4 件：法术每个伤害骰额外造成 +2 点力场伤害；免疫心智影响与麻痹；每场战斗首次施放 6 环+法术时目标豁免 -3。\n"
        "· 6 件·大法师真传：智力/感知/魅力各 +4（无类型）；每日 6–9 环法术位各 +1；每轮 1 次单体伤害或控制法术向 30 尺内另一名敌人弹射。"
    ),
    "GuardianAllianceSet": (
        "【套装：圣堂守护与天使联盟（6 件）】可与一期《天使联盟》《天界法杖》《狮鹫之剑》《净化法杖》共鸣（计 +1 件）。\n"
        "· 2 件：防御等级 +4 崇圣加值，伤害减免 15/—，免疫能量与属性吸取。\n"
        "· 4 件：30 尺「圣堂光辉灵光」——友军攻击与全豁免 +3 崇圣、武器视同善良与寒铁穿透，范围内邪恶敌人攻击 -2。\n"
        "· 6 件·天使联盟降临：每回合首次命中触发 15 尺圣光震荡（敌方 6d6 神圣伤、友方回血 30）；全队每战 1 次濒死触发满效《生命之息》。"
    ),
    "WarlordSet": (
        "【套装：军阀战神（4 件套）】可与一期 9 把力量近战兵器共鸣（计 +1 件）。\n"
        "· 2 件：力量与体质各 +4 洞察；移动与冲锋无视困难地形；武器视同精金与寒铁穿透。\n"
        "· 4 件·战神无双：确认重击立即回复 40 点生命，并使本轮下一次攻击按接触防御等级结算且物理伤害提高 35%。"
    ),
    "ShadowHunterSet": (
        "【套装：暗影刺客与精灵射手（4 件套）】可与一期《黑暗斗篷》《刺客之刃》《完美软剑》《麒麟软剑》《矮人弩》共鸣（计 +1 件）。\n"
        "· 2 件：敏捷 +4（无类型）；偷袭伤害 +3d6；武器攻击无视普通隐蔽失手率。\n"
        "· 4 件·暗影猎手：先攻双骰取高；每场战斗第 1 轮全部攻击自动打措手不及 AC；对生命低于 50% 的敌人武器伤害提高 30%。"
    ),
    "DragonBlessingSet": (
        "【套装：龙之祝福（4 件套）】可与一期《炎龙火舌》《龙骨法杖》《泰坦三叉戟》《亚莎八蛇杖》共鸣（计 +1 件）。\n"
        "· 2 件：最大生命提高「角色等级 × 5」，全豁免 +3（无类型），免疫眩晕与恐惧。\n"
        "· 4 件·龙神降福：全六维 +4（无类型）；每战 1 次「龙鳞护体」免死锁 1 HP 并回复 120 点生命；攻击与施法无视常规元素抗性。"
    ),
}

WILDCARD_NOTE_ZH = (
    "【跨 Mod 死灵泛用替补】同时启用一期《英雄无敌装备 Mod》时，此圣物可自动计入"
    "「大巫妖的法衣」「鬼王斗篷」「被诅咒的铠甲」套装计数（单角色至多替补 +1 件）。"
)


def item_desc_zh(it):
    parts = [it["desc_zh"]]
    tags = it.get("set_tags") or []
    for tag in tags:
        if tag in SET_DESC_SUMMARY:
            parts.append(SET_DESC_SUMMARY[tag])
        elif tag == "UniversalNecroWildcard":
            parts.append(WILDCARD_NOTE_ZH)
    return "\n\n".join(parts)


def item_desc_en(it):
    parts = [it["desc_en"]]
    for tag in (it.get("set_tags") or []):
        if tag == "UniversalNecroWildcard":
            parts.append("Universal Necromancy Wildcard: counts toward Phase-1 necromancy sets (+1 cap) when both mods are installed.")
        else:
            parts.append("Part of %s." % tag)
    return "\n\n".join(parts)


def enchant_desc_zh(it):
    return it["desc_zh"]


def enchant_desc_en(it):
    return it["desc_en"]
