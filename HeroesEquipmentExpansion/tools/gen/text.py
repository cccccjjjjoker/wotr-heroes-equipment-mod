# -*- coding: utf-8 -*-
"""Localization & polished PF1e official Chinese text formatting for HeroesEquipmentExpansion."""

COMMANDER_ENDURING_NOTE = "（主角共鸣：2 件持久法术，4 件高等持久法术）"

SET_DESC_SUMMARY = {
    "MagisterSet": (
        "套装·魔导师与先知（2/4/6 件，共鸣一期 12 把非死灵王朝法杖 +1）：\n"
        "· 2 件：法穿 +4、全法术 CL +2、全 DC +1。\n"
        "· 4 件：法术每骰 +2 力场伤；免疫心智影响与麻痹；每战首发 ≥6 环法术目标豁免 -3。\n"
        "· 6 件：智/感/魅 +4（无类型）；6–9 环法术位 +1；每轮 1 次单体伤害或控制法术弹射 30 尺内另 1 敌。\n"
        + COMMANDER_ENDURING_NOTE
    ),
    "GuardianAllianceSet": (
        "套装·圣堂守护与天使联盟（2/4/6 件，共鸣一期圣光兵器 +1）：\n"
        "· 2 件：AC +4 崇圣、DR 15/—、免疫能量与属性吸取。\n"
        "· 4 件：30 尺灵光——友军攻与全豁免 +3 崇圣、武器视同善良与寒铁；邪恶敌攻击 -2。\n"
        "· 6 件：每轮首击触发 15 尺圣光震荡（敌 6d6 神圣伤、友回 30 HP）；全队每战 1 次濒死满效《生命之息》。\n"
        + COMMANDER_ENDURING_NOTE
    ),
    "WarlordSet": (
        "套装·军阀战神（2/4 件，共鸣一期 9 把力量近战兵器 +1）：\n"
        "· 2 件：力/体 +4 洞察；无视困难地形；武器视同精金与寒铁。\n"
        "· 4 件：重击回 40 HP，且本轮下击按接触 AC 结算并物理伤害 +35%。\n"
        + COMMANDER_ENDURING_NOTE
    ),
    "ShadowHunterSet": (
        "套装·暗影猎手（2/4 件，共鸣一期黑暗斗篷与刺客兵器 +1）：\n"
        "· 2 件：敏捷 +4（无类型）；偷袭 +3d6；武器无视普通隐蔽。\n"
        "· 4 件：先攻双骰取高；首轮攻击按措手不及 AC 结算；对低于 50% 血敌人武器伤害 +30%。\n"
        + COMMANDER_ENDURING_NOTE
    ),
    "DragonBlessingSet": (
        "套装·龙之祝福（2/4 件，共鸣一期龙系兵器 +1）：\n"
        "· 2 件：最大生命 +（等级 × 5）、全豁免 +3（无类型）、免疫震慑与恐惧。\n"
        "· 4 件：全六维 +4（无类型）；每战 1 次免死锁 1 HP 并回 120 HP；攻击与施法无视常规元素抗性。\n"
        + COMMANDER_ENDURING_NOTE
    ),
}

WILDCARD_NOTE_ZH = "死灵泛用替补：启用一期《英雄无敌装备 Mod》时，可替补三大死灵套装计件 +1（单角色上限 +1）。"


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
