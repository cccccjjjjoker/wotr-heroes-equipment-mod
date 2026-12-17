"""First mention of each concept on a card, using Owlcat's case-sensitive keys."""
import re

TERMS = {
    "Armor_Class": ("防御等级", "Armor Class|AC"),
    "Caster_Level": ("施法者等级", "caster level|CL"),
    "DC": ("豁免难度等级|难度等级", "saving throw DC|spell DC|DCs?|difficulty class"),
    "Attack": ("攻击检定|命中检定|攻击加值|攻击", "attack rolls?|attacks?"),
    "Saving_Throw": ("强韧豁免检定|反射豁免检定|意志豁免检定|豁免检定|豁免", "saving throws?|saves?"),
    "Damage_Reduction": ("伤害减免", "damage reduction|DR"),
    "Spell_Resistance": ("法术抗力", "spell resistance|SR"),
    "Initiative": ("先攻", "initiative"),
    "Critical": ("重击威胁范围|重击", "critical hits?|critical"),
    "Concealment": ("隐蔽", "concealment"),
    "Attack_Of_Opportunity": ("借机攻击", "attacks? of opportunity"),
    "Max_Dex_Bonus": ("最大敏捷加值", "maximum Dexterity bonus"),
    "Speed": ("移动速度", "movement speed|speed"),
    "HP": ("生命值", "hit points?|HP"),
    "Stealth": ("隐匿", "Stealth"),
    "Perception": ("察觉", "Perception"),
    "Strength": ("力量", "Strength"),
    "Dexterity": ("敏捷", "Dexterity"),
    "Constitution": ("体质", "Constitution"),
    "Wisdom": ("感知", "Wisdom"),
    "Intelligence": ("智力", "Intelligence"),
    "Charisma": ("魅力", "Charisma"),
    "TouchAttack": ("接触攻击", "touch attacks?"),
    "AbilityDamage": ("属性伤害", "ability damage"),
    "Skills": ("技能检定|技能", "skill checks?|skills"),
    "Healing": ("治疗", "healing"),
    "Damage": ("伤害检定|伤害", "damage"),
    "Spell": ("法术", "spells?"),
    "Free_Action": ("自由动作", "free action"),
    "Swift_Action": ("迅捷动作", "swift action"),
    "Standard_Actions": ("标准动作", "standard action"),
}
for condition, zh, en in [
    ("Fatigued", "疲乏|疲劳", "fatigue|fatigued"), ("Blind", "目盲", "blindness|blinded"),
    ("Shaken", "战栗", "shaken"), ("Stunned", "震慑", "stunned|stun"),
    ("Staggered", "恍惚", "staggered"), ("Exhausted", "力竭", "exhaustion|exhausted"),
    ("Nauseated", "反胃", "nauseated|nausea"), ("Entangled", "纠缠", "entangled|entangle"),
    ("Prone", "倒地|俯卧", "prone"), ("Paralyzed", "麻痹", "paralysis|paralyzed"),
    ("Invisible", "隐形", "invisible|invisibility"),
]:
    TERMS["Condition" + condition] = (zh, en)


def pattern(lang):
    parts = []
    for key, values in TERMS.items():
        word = values[lang]
        if lang:
            word = rf"\b(?:{word})\b"
        parts.append(f"(?P<{key}>{word})")
    return re.compile(r"<[^>]*>|" + "|".join(parts), re.I)


MATCH = [pattern(0), pattern(1)]


def link(body, english):
    seen = set()

    def wrap(match):
        key = match.lastgroup
        if not key or key in seen:
            return match[0]
        seen.add(key)
        target = key if key.startswith("Condition") else "Encyclopedia:" + key
        return "{g|" + target + "}" + match[0] + "{/g}"

    return MATCH[english].sub(wrap, re.sub(r"\{(?:g\|[^}]*|/g)\}", "", body))
