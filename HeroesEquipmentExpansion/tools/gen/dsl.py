# -*- coding: utf-8 -*-
"""Blueprint DSL for HeroesEquipmentExpansion 0.2.0.

Reads native blueprint indexes and templates strictly read-only from the v0.1.14 baseline
so every component $type GUID and native blueprint reference matches the installed game build.
"""
import json
import os
import re

HERE = os.path.dirname(os.path.abspath(__file__))
TOOLS = os.path.dirname(HERE)
MOD_ROOT = os.path.dirname(TOOLS)
WORK_ROOT = os.path.dirname(MOD_ROOT)
V1_ROOT = os.path.join(WORK_ROOT, "heroes-equipment-mod-0.1.14")
V1_TOOLS = os.path.join(V1_ROOT, "tools")
INDEX = os.path.join(V1_TOOLS, "index")
SAMPLES = os.path.join(V1_TOOLS, "samples")

_GUID_SLUGS = {}


def _load(name):
    with open(os.path.join(INDEX, name + ".json"), encoding="utf-8") as f:
        return json.load(f)


ITEMS = _load("items")
FEATURES = _load("features")
ENCHANTS = _load("enchant")
TYPES = _load("types")

_TYPE_BY_CLASS = {}
for _guid, _cls in TYPES.items():
    _TYPE_BY_CLASS.setdefault(_cls, _guid)

for _src in (ITEMS, FEATURES, ENCHANTS):
    for _guid, _meta in _src.items():
        _GUID_SLUGS.setdefault(_meta["name"], _guid)


class MissingDonor(Exception):
    pass


def ref(name):
    """Return the native blueprint guid for an exact blueprint name."""
    if name in _GUID_SLUGS:
        return _GUID_SLUGS[name]
    raise MissingDonor(name)


_ALL_GUIDS = None


def guid_by_path(path_suffix):
    """Resolve a native blueprint by its path inside blueprints.zip."""
    global _ALL_GUIDS
    if _ALL_GUIDS is None:
        _ALL_GUIDS = _load("all_guids")
    hits = [g for g, p in _ALL_GUIDS.items() if p.lower().endswith(path_suffix.lower())]
    if len(hits) != 1:
        raise MissingDonor("%s (%d matches)" % (path_suffix, len(hits)))
    return hits[0]


def guid_path(guid):
    global _ALL_GUIDS
    if _ALL_GUIDS is None:
        _ALL_GUIDS = _load("all_guids")
    return _ALL_GUIDS.get(guid)


def type_guid(cls):
    if cls not in _TYPE_BY_CLASS:
        raise MissingDonor("component type " + cls)
    return _TYPE_BY_CLASS[cls]


def comp(cls, **fields):
    d = {"$type": "%s, %s" % (type_guid(cls), cls)}
    d.update(fields)
    return d


def val(v):
    if isinstance(v, dict):
        return v
    return {
        "Property": "None",
        "Value": v,
        "ValueRank": "Default",
        "ValueShared": "Damage",
        "ValueType": "Simple",
        "m_CustomProperty": None,
    }


def simple_val(v):
    return {
        "Property": "None",
        "PropertyName": "Value1",
        "Value": v,
        "ValueRank": "Default",
        "ValueShared": "Damage",
        "ValueType": "Simple",
        "m_AbilityParameter": "Level",
        "m_CustomProperty": None,
    }


def empty_loc():
    return {
        "m_Key": "",
        "m_OwnerString": "",
        "m_OwnerPropertyPath": "",
        "m_JsonPath": "",
        "Shared": None,
    }


def icon(guid):
    if not guid:
        return None
    return {"guid": guid, "fileid": 21300000}


# --------------------------------------------------------------------------
# Unit-fact components
# --------------------------------------------------------------------------
def stat(stat_name, value, descriptor="UntypedStackable"):
    return comp(
        "AddStatBonus",
        Descriptor=descriptor,
        ScaleByBasicAttackBonus=False,
        Stat=stat_name,
        Value=int(value),
        m_Flags=0,
    )


def all_spells_dc(value, descriptor="UntypedStackable"):
    return comp(
        "IncreaseAllSpellsDC",
        Descriptor=descriptor,
        SpellsOnly=False,
        Value=dict(val(int(value)), m_AbilityParameter="Level"),
        m_Flags=0,
    )


def school_dc(school, value, descriptor="UntypedStackable"):
    return comp(
        "IncreaseSpellSchoolDC",
        BonusDC=int(value),
        Descriptor=descriptor,
        School=school,
        m_Flags=0,
    )


def school_cl(school, value):
    return comp("IncreaseSpellSchoolCasterLevel", School=school, BonusLevel=int(value), m_Flags=0)


def descriptor_dc(descriptor_bits, value, modifier="UntypedStackable"):
    return comp(
        "IncreaseSpellDescriptorDC",
        BonusDC=int(value),
        Descriptor={"m_IntValue": int(descriptor_bits)},
        ModifierDescriptor=modifier,
        SpellsOnly=False,
        m_Flags=0,
    )


def spell_penetration(value, descriptor="UntypedStackable"):
    return comp(
        "SpellPenetrationBonus",
        CheckFact=False,
        Descriptor=descriptor,
        Value=dict(val(int(value)), m_AbilityParameter="Level"),
        m_Flags=0,
        m_RequiredFact=None,
    )


def dispel_bonus(value):
    return comp("DispelCasterLevelCheckBonus", Value=val(int(value)), m_Flags=0)


def concentration_bonus(value):
    return comp(
        "ConcentrationBonus",
        CheckFact=False,
        Value=val(int(value)),
        m_RequiredFact=None,
        m_Flags=0,
    )


def dr_physical(value, material=None, alignment=None):
    bypass_mat = bool(material and material != "None")
    bypass_align = bool(alignment and alignment != "None")
    return comp(
        "AddDamageResistancePhysical",
        Alignment=alignment if bypass_align else 0,
        BypassedByAlignment=bypass_align,
        BypassedByEpic=False,
        BypassedByForm=False,
        BypassedByMagic=False,
        BypassedByMaterial=bypass_mat,
        BypassedByMeleeWeapon=False,
        BypassedByReality=False,
        BypassedByWeaponType=False,
        Material=material if bypass_mat else "Adamantite",
        Value=val(int(value)),
        Pool=val(0),
        UsePool=False,
        m_Flags=0,
    )


def resist_energy(element, value):
    return comp(
        "AddDamageResistanceEnergy",
        Type=element,
        Value=val(int(value)),
        Pool=val(0),
        UsePool=False,
        UseValueMultiplier=False,
        ValueMultiplier=val(0),
        m_Flags=0,
    )


def fortification(percent):
    return comp(
        "AddFortification",
        Bonus=int(percent),
        UseContextValue=False,
        Value=val(0),
        m_Flags=0,
    )


def fast_healing(value):
    return comp("AddEffectFastHealing", Bonus=val(0), Heal=int(value), m_Flags=0)


def condition_immunity(condition):
    return comp("AddConditionImmunity", Condition=condition, m_Flags=0)


def buff_descriptor_immunity(bits):
    return comp(
        "BuffDescriptorImmunity",
        m_Overrides=[],
        Descriptor={"m_IntValue": int(bits)},
        m_IgnoreFeature=None,
        CheckFact=False,
        m_FactToCheck=None,
    )


def spell_immunity_to_descriptor(bits):
    return comp(
        "SpellImmunityToSpellDescriptor",
        m_Overrides=[],
        Descriptor={"m_IntValue": int(bits)},
        m_CasterIgnoreImmunityFact=None,
    )


def descriptor_immunity_pair(bits):
    return [buff_descriptor_immunity(bits), spell_immunity_to_descriptor(bits)]


def fear_immunity_comps():
    return descriptor_immunity_pair(32)


def immunity_energy_drain():
    return comp("AddImmunityToEnergyDrain", m_Flags=0)


def immunity_ability_damage(drain=True):
    return comp("AddImmunityToAbilityScoreDamage", Drain=bool(drain), StatTypes=[], m_Flags=0)


def concealment(kind="Partial", descriptor="Blur"):
    return comp(
        "AddConcealment",
        CheckDistance=False,
        CheckWeaponRangeType=False,
        Concealment=kind,
        Descriptor=descriptor,
        DistanceGreater={"m_Value": 0.0},
        OnlyForAttacks=False,
        RangeType="Melee",
        m_Flags=0,
    )


def ignore_concealment():
    return comp("IgnoreConcealment", m_Flags=0, m_Overrides=[])


def blindsense(range_ft=30.0, blindsight=True):
    return comp(
        "Blindsense",
        Range={"m_Value": float(range_ft)},
        Blindsight=bool(blindsight),
        Exceptions=None,
        HasExceptions=False,
        m_ExceptionFacts=[],
        m_Flags=0,
    )


def add_spells_per_day(amount, levels):
    return comp("AddSpellsPerDay", Amount=int(amount), Levels=list(levels), m_Flags=0)


def spell_resistance_flat(sr):
    return comp(
        "AddSpellResistance",
        AddCR=False,
        AllSpellResistancePenaltyDoNotUse=False,
        Value=val(int(sr)),
        m_Flags=0,
    )


def spell_resistance_level(base_sr, div2=False):
    sr_comp = comp(
        "AddSpellResistance",
        AddCR=False,
        AllSpellResistancePenaltyDoNotUse=False,
        Value={
            "Property": "None",
            "Value": 0,
            "ValueRank": "Default",
            "ValueShared": "Damage",
            "ValueType": "Rank",
            "m_CustomProperty": None,
            "m_AbilityParameter": "Level",
        },
        m_Flags=0,
    )
    rank_comp = comp(
        "ContextRankConfig",
        m_Type="Default",
        m_BaseValueType="CharacterLevel",
        m_Progression="Div2PlusStep" if div2 else "BonusValue",
        m_StepLevel=int(base_sr),
        m_StartLevel=0,
        m_UseMin=False,
        m_Min=0,
        m_UseMax=False,
        m_Max=20,
        m_Stat="Unknown",
        m_SpecificModifier="None",
        m_BuffRankMultiplier=1,
        m_ExceptClasses=False,
        m_Class=[],
        m_FeatureList=[],
        m_CustomPropertyList=[],
        m_CustomProgression=[],
        m_AdditionalArchetypes=[],
        m_Flags=0,
    )
    return [sr_comp, rank_comp]


def hp_per_character_level(mult=5):
    """Native HitPoints += CharacterLevel * mult using ContextRankConfig + AddContextStatBonus."""
    rank_comp = comp(
        "ContextRankConfig",
        m_Type="Default",
        m_BaseValueType="CharacterLevel",
        m_Progression="AsIs",
        m_StartLevel=0,
        m_StepLevel=1,
        m_UseMin=False,
        m_Min=0,
        m_UseMax=False,
        m_Max=40,
        m_Stat="Unknown",
        m_SpecificModifier="None",
        m_BuffRankMultiplier=1,
        m_ExceptClasses=False,
        m_Class=[],
        m_FeatureList=[],
        m_CustomPropertyList=[],
        m_CustomProgression=[],
        m_AdditionalArchetypes=[],
        m_Flags=0,
    )
    stat_comp = context_stat("HitPoints", multiplier=int(mult), descriptor="UntypedStackable", rank="Default")
    return [rank_comp, stat_comp]


def sneak_dice(value):
    return comp("AccomplishedSneakAttacker", Value=int(value), m_Flags=0)


def unit_health_guard(health_percent=1):
    return comp("UnitHealthGuard", HealthPercent=int(health_percent), m_Flags=0)


def temporary_hp(amount):
    return comp(
        "TemporaryHitPointsFromAbilityValue",
        Descriptor="None",
        Value=val(int(amount)),
        RemoveWhenHitPointsEnd=True,
        m_Flags=0,
    )


def add_mechanics_feature(feature_name):
    return comp(
        "AddMechanicsFeature",
        m_Feature=feature_name,
        m_Flags=0,
        m_Overrides=[],
    )


def modify_d20(rule, rolls=1, take_best=True):
    return comp(
        "ModifyD20",
        Rule=rule,
        Replace=False,
        RollsAmount=int(rolls),
        TakeBest=bool(take_best),
        AddBonus=False,
        WithChance=False,
        RerollOnlyIfFailed=False,
        RerollOnlyIfSuccess=False,
        RollCondition="None",
        m_Flags=0,
    )


def add_outgoing_physical_property(material=None, alignment=None, magic=False):
    return comp(
        "AddOutgoingPhysicalDamageProperty",
        AddAlignment=bool(alignment),
        Alignment=alignment or "Good",
        AddForm=False,
        Form=0,
        AddMagic=bool(magic),
        AddMaterial=bool(material),
        Material=material or "ColdIron",
        AddReality=False,
        Reality="Ghost",
        AffectAnyPhysicalDamage=True,
        AgainstFactOwner=False,
        CheckRange=False,
        CheckWeaponType=False,
        IsRanged=False,
        MyAlignment=False,
        NaturalAttacks=True,
        NotUnarmed=False,
        m_UnitFact=None,
        m_WeaponType=None,
        m_Flags=0,
        m_Overrides=[],
    )


def spell_dice_bonus(bits, bonus):
    return comp(
        "AddSpellDiceBonusTrigger",
        CheckSpellDescriptor=True,
        SpellDescriptorsList={"m_IntValue": int(bits)},
        DiceBonuses=[int(bonus)],
        DiceValues=[],
        m_Flags=0,
    )


def charge_attack_bonus(bonus, descriptor="UntypedStackable"):
    return comp(
        "ChargeAttackBonus",
        Bonus=val(int(bonus)),
        CheckWielder=False,
        Descriptor=descriptor,
        m_Flags=0,
        m_Overrides=[],
    )


def two_weapon_penalty_reduce():
    return comp(
        "TwoWeaponFightingAttackPenalty",
        m_MythicBlueprint="!bp_c6afbb8c1a36a704a8041f35498f41a4",
        m_Flags=0,
        m_Overrides=[],
    )


def increase_weapon_training():
    return comp(
        "IncreaseFeatRankByGroup",
        Group="WeaponTraining",
        m_Flags=0,
        m_Overrides=[],
    )


def increase_resource_amount(resource_guid, value=1):
    return comp(
        "IncreaseResourceAmount",
        m_Resource="!bp_" + resource_guid,
        Value=int(value),
        m_Flags=0,
    )


def buff_rank_config(buff_guid, rank="Default"):
    return comp(
        "ContextRankConfig",
        m_Type=rank,
        m_BaseValueType="TargetBuffRank",
        m_Feature=None,
        m_FeatureList=[],
        m_Stat="Unknown",
        m_SpecificModifier="None",
        m_Buff="!bp_" + buff_guid,
        m_BuffRankMultiplier=1,
        m_Progression="AsIs",
        m_CustomProgression=[],
        m_StartLevel=0,
        m_StepLevel=1,
        m_UseMin=False,
        m_Min=0,
        m_UseMax=False,
        m_Max=20,
        m_ExceptClasses=False,
        m_AdditionalArchetypes=[],
        m_Class=[],
        m_CustomProperty=None,
        m_CustomPropertyList=[],
        m_Flags=0,
    )


def context_stat(stat_name, multiplier=1, descriptor="UntypedStackable", rank="Default"):
    return comp(
        "AddContextStatBonus",
        Descriptor=descriptor,
        HasMinimal=False,
        Minimal=0,
        Multiplier=int(multiplier),
        Stat=stat_name,
        Value={
            "Property": "None",
            "Value": 0,
            "ValueRank": rank,
            "ValueShared": "Damage",
            "ValueType": "Rank",
            "m_CustomProperty": None,
        },
        m_Flags=0,
    )


def add_facts(*guids):
    return comp(
        "AddFacts",
        CasterLevel=0,
        DoNotRestoreMissingFacts=False,
        Dummy=None,
        HasDifficultyRequirements=False,
        InvertDifficultyRequirements=False,
        MinDifficulty="Story",
        m_Facts=["!bp_" + g for g in guids],
    )


def add_feature_if_has_fact(checked_guid, feature_guid=None, not_flag=True):
    feat = feature_guid or checked_guid
    return comp(
        "AddFeatureIfHasFact",
        m_Flags=0,
        m_CheckedFact="!bp_" + checked_guid,
        m_Feature="!bp_" + feat,
        Not=bool(not_flag),
    )


def hide_dc_tooltip():
    return comp(
        "HideDCFromTooltip",
        m_Flags=0,
        PrototypeLink={"guid": "", "name": ""},
        m_Overrides=[],
    )


def add_unit_feature_equipment(feature_guid):
    return comp("AddUnitFeatureEquipment", m_Feature="!bp_" + feature_guid, m_Flags=0)


def enhance_bonus(value):
    return comp("WeaponEnhancementBonus", EnhancementBonus=int(value), Stack=False)


def armor_enh(value):
    return comp("ArmorEnhancementBonus", EnhancementValue=int(value), m_Flags=0)


def advance_armor_stats(asf=0, acp=0, max_dex=0):
    return comp(
        "AdvanceArmorStats",
        ArcaneSpellFailureShift=int(asf),
        ArmorCheckPenaltyShift=int(acp),
        MaxDexBonusShift=int(max_dex),
        m_Flags=0,
    )


def ability_resources(resource_guid, amount=0, restore=True):
    return comp(
        "AddAbilityResources",
        Amount=int(amount),
        RestoreAmount=bool(restore),
        RestoreOnLevelUp=False,
        UseThisAsResource=False,
        m_Resource="!bp_" + resource_guid,
    )


def resource_logic(resource_guid, amount=1):
    return comp(
        "AbilityResourceLogic",
        Amount=int(amount),
        CostIsCustom=False,
        ResourceCostDecreasingFacts=[],
        ResourceCostIncreasingFacts=[],
        m_Flags=0,
        m_IsSpendResource=True,
        m_RequiredResource="!bp_" + resource_guid,
    )


def effect_run(*actions):
    return comp("AbilityEffectRunAction", SavingThrowType="Unknown", Actions={"Actions": list(actions)})


def buff_extra_attack(number=1, haste=False):
    return comp("BuffExtraAttack", Number=int(number), Haste=bool(haste), m_Flags=0)


def weapon_crit_edge_stackable(val_inc=1):
    return comp(
        "WeaponCriticalEdgeIncreaseStackable",
        Value=int(val_inc),
        ExcludeAttackTypes=[],
        ExcludeCategories=[],
        IncludeAttackTypes=[],
        IncludeCategories=[],
        m_Flags=0,
    )


def crit_confirm_bonus(value, descriptor="UntypedStackable"):
    return comp(
        "CriticalConfirmationBonus",
        Bonus=int(value),
        Value=val(0),
        Descriptor=descriptor,
        m_Flags=0,
    )


def ranged_touch_attack_bonus(value, descriptor="UntypedStackable"):
    return comp(
        "AttackTypeAttackBonus",
        Type="RangedTouch",
        AttackBonus=int(value),
        Value=val(1),
        Descriptor=descriptor,
        m_Flags=0,
    )


def melee_attack_bonus(value, descriptor="Insight"):
    return comp(
        "AttackTypeAttackBonus",
        Type="Melee",
        AttackBonus=int(value),
        Value=val(1),
        Descriptor=descriptor,
        m_Flags=0,
    )


BUFF_PATHS = {
    "TrueSeeing": "Spells/Level6/TrueSeeingBuff.jbp",
    "SeeInvisibility": "Spells/Level2/SeeInvisibilitytBuff.jbp",
    "FreedomOfMovement": "Spells/Level4/FreedomOfMovementBuff.jbp",
    "Haste": "Spells/Level3/HasteBuff.jbp",
    "InvisibilityGreater": "Spells/Level4/InvisibilityGreaterBuff.jbp",
}


def buff_fact(name, caster_level=0):
    return comp(
        "AddFacts",
        CasterLevel=int(caster_level),
        DoNotRestoreMissingFacts=False,
        Dummy=None,
        HasDifficultyRequirements=False,
        InvertDifficultyRequirements=False,
        MinDifficulty="Story",
        m_Facts=["!bp_" + guid_by_path(BUFF_PATHS[name])],
    )
