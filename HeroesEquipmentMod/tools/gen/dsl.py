"""Blueprint DSL for the Heroes Equipment mod.

Every value that points at a native blueprint is resolved by *name* from
tools/index/*.json, which was generated from the installed game data.  Nothing
here invents a GUID by hand: `ref("CombatReflexes")` looks the blueprint up and
fails loudly when the name is unknown, so the generated .jbp files can only
reference things that really exist in this game build.

The generated JSON mirrors the shape of the native blueprints (see
tools/samples/*.json) so that every emitted file can be diffed field by field
against a native donor.
"""
import json
import os
import re

HERE = os.path.dirname(os.path.abspath(__file__))
TOOLS = os.path.dirname(HERE)
INDEX = os.path.join(TOOLS, "index")

_GUID_SLUGS = {}


def _load(name):
    with open(os.path.join(INDEX, name + ".json"), encoding="utf-8") as f:
        return json.load(f)


ITEMS = _load("items")
FEATURES = _load("features")
ENCHANTS = _load("enchant")
TYPES = _load("types")
EXAMPLES = _load("component_examples")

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
    """Resolve a native blueprint by its path inside blueprints.zip.

    Needed for blueprint categories that the name indexes do not cover
    (for example ability resources such as Mythic/Demon/DemonRage/DemonRageResource).
    """
    global _ALL_GUIDS
    if _ALL_GUIDS is None:
        _ALL_GUIDS = _load("all_guids")
    hits = [g for g, p in _ALL_GUIDS.items() if p.lower().endswith(path_suffix.lower())]
    if len(hits) != 1:
        raise MissingDonor("%s (%d matches)" % (path_suffix, len(hits)))
    return hits[0]


def guid_path(guid):
    """Reverse lookup: native blueprint guid -> its path inside blueprints.zip."""
    global _ALL_GUIDS
    if _ALL_GUIDS is None:
        _ALL_GUIDS = _load("all_guids")
    return _ALL_GUIDS.get(guid)


def find(pattern, pool=None):
    """Return [(guid, meta)] whose blueprint name matches the regex."""
    rx = re.compile(pattern, re.I)
    out = []
    for guid, meta in (pool or FEATURES).items():
        if rx.search(meta["name"]):
            out.append((guid, meta))
    return out


def meta_of(guid):
    for src in (ITEMS, FEATURES, ENCHANTS):
        if guid in src:
            return src[guid]
    return None


def type_guid(cls):
    if cls not in _TYPE_BY_CLASS:
        raise MissingDonor("component type " + cls)
    return _TYPE_BY_CLASS[cls]


def comp(cls, **fields):
    d = {"$type": "%s, %s" % (type_guid(cls), cls)}
    d.update(fields)
    return d


def _val(v):
    """Wrap a plain int in the ContextValue shape used by the game."""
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


# --------------------------------------------------------------------------
# unit-fact components
# --------------------------------------------------------------------------
def stat(stat_name, value, descriptor="UntypedStackable"):
    return comp(
        "AddStatBonus",
        Descriptor=descriptor,
        ScaleByBasicAttackBonus=False,
        Stat=stat_name,
        Value=value,
        m_Flags=0,
    )


def all_spells_dc(value, descriptor="UntypedStackable"):
    return comp(
        "IncreaseAllSpellsDC",
        Descriptor=descriptor,
        SpellsOnly=False,
        Value=dict(_val(value), m_AbilityParameter="Level"),
        m_Flags=0,
    )


def school_dc(school, value, descriptor="UntypedStackable"):
    return comp(
        "IncreaseSpellSchoolDC",
        BonusDC=value,
        Descriptor=descriptor,
        School=school,
        m_Flags=0,
    )


def school_cl(school, value):
    # field name verified against every native IncreaseSpellSchoolCasterLevel instance: BonusLevel
    return comp("IncreaseSpellSchoolCasterLevel", School=school, BonusLevel=value, m_Flags=0)


def descriptor_dc(descriptor_bits, value, modifier="UntypedStackable"):
    return comp(
        "IncreaseSpellDescriptorDC",
        BonusDC=value,
        Descriptor={"m_IntValue": descriptor_bits},
        ModifierDescriptor=modifier,
        SpellsOnly=False,
        m_Flags=0,
    )


def descriptor_cl(descriptor_bits, value):
    # decompiled Kingmaker.Designers.Mechanics.Facts.IncreaseSpellDescriptorCasterLevel:
    # fields are Descriptor / BonusCasterLevel / ModifierDescriptor / SpellsOnly
    return comp(
        "IncreaseSpellDescriptorCasterLevel",
        Descriptor={"m_IntValue": descriptor_bits},
        BonusCasterLevel=value,
        ModifierDescriptor="UntypedStackable",
        SpellsOnly=False,
        m_Flags=0,
    )


def save_type_dc(save_type, value):
    # native QuarterstaffOfStrongwilledFeature shape: IncreaseCastersSavingThrowTypeDC
    return comp(
        "IncreaseCastersSavingThrowTypeDC",
        BonusDC=int(value),
        Type=save_type,
        m_Flags=0,
        m_Overrides=[],
    )


def caster_level_for_ability(spell_name, bonus):
    """+N caster level for one concrete spell blueprint (native Spell Specialization shape).

    AddCasterLevelForAbility matches the ability blueprint itself, so the named-spell lists the
    design sheet asks for (悲歌的辅助法术、水晶玫瑰的防护法术) work across schools and descriptors,
    while item-version clones (own guids) and every other spell never see the bonus.
    """
    return comp(
        "AddCasterLevelForAbility",
        Bonus=bonus,
        Descriptor="UntypedStackable",
        m_Spell="!bp_" + ref(spell_name),
        m_Flags=0,
    )


def spell_penetration(value, descriptor="UntypedStackable"):
    return comp(
        "SpellPenetrationBonus",
        CheckFact=False,
        Descriptor=descriptor,
        Value=dict(_val(value), m_AbilityParameter="Level"),
        m_Flags=0,
        m_RequiredFact=None,
    )


def dispel_bonus(value):
    return comp("DispelCasterLevelCheckBonus", Value=_val(value))


def dr_physical(value, material=None):
    bypass = bool(material and material != "None")
    return comp(
        "AddDamageResistancePhysical",
        BypassedByMaterial=bypass,
        Material=material if bypass else "Adamantite",
        Value=_val(value),
        Pool=_val(0),
        m_Flags=0,
    )


def resist_energy(element, value):
    return comp(
        "AddDamageResistanceEnergy",
        Type=element,
        Value=_val(value),
        Pool=_val(0),
        UsePool=False,
        UseValueMultiplier=False,
        ValueMultiplier=_val(0),
        m_Flags=0,
    )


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


def fear_immunity_comps():
    """Fear immunity (descriptor bit 32) matching native 0.1.13m standard."""
    return [buff_descriptor_immunity(32), spell_immunity_to_descriptor(32)]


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


def fast_healing(value):
    return comp("AddEffectFastHealing", Bonus=_val(0), Heal=value, m_Flags=0)


def crit_immunity():
    return comp("AddImmunityToCriticalHits", m_Flags=0)


BUFF_PATHS = {
    "Blur": "Spells/Level2/BlurBuff.jbp",
    "Displacement": "Spells/Level3/DisplacementBuff.jbp",
    "ThornBody": "Spells/Level4/ThornBodyBuff.jbp",
    "FreedomOfMovement": "Spells/Level4/FreedomOfMovementBuff.jbp",
    "HeroismGreater": "Spells/Level6/HeroismGreaterBuff.jbp",
}


def buff_fact(name, caster_level=0):
    """Grant a native spell buff as a permanent fact while the item is wielded.

    Native shape: Equipment/Rings/LateChapters/RingOfBlurFeature.jbp — a BlueprintFeature whose
    AddFacts carries the Blur buff guid, so the wearer is permanently under the spell's effect.
    """
    return comp(
        "AddFacts",
        CasterLevel=caster_level,
        DoNotRestoreMissingFacts=False,
        Dummy=None,
        HasDifficultyRequirements=False,
        InvertDifficultyRequirements=False,
        MinDifficulty="Story",
        m_Facts=["!bp_" + guid_by_path(BUFF_PATHS[name])],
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
    """Add feature conditionally (default: grant only when wearer lacks the fact)."""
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


def enchant_worn_weapon(enchant_guid, weapon_guid):
    return comp(
        "BuffEnchantSpecificWeaponWorn",
        m_EnchantmentBlueprint="!bp_" + enchant_guid,
        m_WeaponBlueprint="!bp_" + weapon_guid,
        m_Flags=0,
    )


def energy_dice(element, rolls, dice="D6"):
    elem = "NegativeEnergy" if element == "Negative" else element
    return comp(
        "WeaponEnergyDamageDice",
        Element=elem,
        EnergyDamageDice={"m_Dice": dice, "m_Rolls": rolls},
        m_Flags=0,
    )


def enhance_bonus(value):
    return comp("WeaponEnhancementBonus", EnhancementBonus=value, Stack=False)


def double_roll_attack(chance=15):
    return comp(
        "ModifyD20",
        Rule="AttackRoll",
        RollsAmount=1,
        TakeBest=True,
        WithChance=True,
        Chance=_val(chance),
        RollCondition="None",
        Replace=True,
        m_Flags=0,
    )


def ability_resources(resource_guid, amount=0, restore=True):
    return comp(
        "AddAbilityResources",
        Amount=amount,
        RestoreAmount=restore,
        RestoreOnLevelUp=False,
        UseThisAsResource=False,
        m_Resource="!bp_" + resource_guid,
    )


def increase_resource_amount(resource_guid, value=1):
    """Raise the *maximum* of a native resource while the fact is active.

    Verified against Kingmaker.UnitLogic.FactLogic.IncreaseResourceAmount:
    CalculateMaxResourceAmount adds Value * Fact.GetRank() to the resource cap.
    """
    return comp(
        "IncreaseResourceAmount",
        m_Resource="!bp_" + resource_guid,
        Value=value,
    )


# --------------------------------------------------------------------------
# ability building blocks
# --------------------------------------------------------------------------
def resource_logic(resource_guid, amount=1):
    return comp(
        "AbilityResourceLogic",
        Amount=amount,
        CostIsCustom=False,
        ResourceCostDecreasingFacts=[],
        ResourceCostIncreasingFacts=[],
        m_Flags=0,
        m_IsSpendResource=True,
        m_RequiredResource="!bp_" + resource_guid,
    )


def show_if_has_fact(fact_guid):
    return comp("AbilityShowIfCasterHasFact", m_Fact="!bp_" + fact_guid, m_Flags=0)


def fixed_caster_level(level):
    """Rank config mirroring the ability's (pinned) caster level.

    Verified against the game's ContextRankConfig: ContextRankBaseValueType has no "Fixed"
    member and AbilityRankType has no "CasterLevel" member, so the previous m_Type/m_BaseValueType
    strings silently fell back to 0 and the DivStep progression with m_StepLevel=0 was a latent
    divide-by-zero. The params themselves are pinned by ContextSetAbilityParams
    (RuleCalculateAbilityParams replaces CL/DC from it); this rank config just mirrors that
    pinned value for Rank consumers such as duration scaling.
    """
    return comp(
        "ContextRankConfig",
        m_Type="Default",
        m_BaseValueType="CasterLevel",
        m_Feature=None,
        m_FeatureList=[],
        m_Stat="Unknown",
        m_SpecificModifier="None",
        m_Buff=None,
        m_BuffRankMultiplier=1,
        m_Progression="AsIs",
        m_CustomProgression=[],
        m_StartLevel=0,
        m_StepLevel=1,
        m_UseMin=False,
        m_Min=0,
        m_UseMax=False,
        m_Max=0,
        m_ExceptClasses=False,
        Archetype=None,
        m_AdditionalArchetypes=[],
        m_Class=[],
        m_CustomProperty=None,
        m_CustomPropertyList=[],
    )


def dispel_action(count=1, bonus=0, only_enemy_buffs=True, max_spell_level=0, check="CasterLevel",
                  clone=False, on_success=None, on_fail=None):
    return comp(
        "ContextActionDispelMagic",
        m_StopAfterCountRemoved=True,
        m_CountToRemove=_val(count),
        m_BuffType="FromSpells",
        m_MaxSpellLevel=_val(max_spell_level),
        m_UseMaxCasterLevel=False,
        m_MaxCasterLevel=_val(0),
        m_CheckType=check,
        m_Skill="Unknown",
        CheckBonus=bonus,
        ContextBonus=_val(0),
        Schools=[],
        Descriptor={"m_IntValue": 0},
        OnSuccess={"Actions": list(on_success or [])},
        OnFail={"Actions": list(on_fail or [])},
        OnlyTargetEnemyBuffs=only_enemy_buffs,
        OnlyEnemyAreaEffects=False,
        CheckSchoolOrDescriptor=False,
        OneRollForAll=False if clone else True,
        m_CloneBuffsToCaster=bool(clone),
    )


def buff_rank_config(step_level=1, rank="Default"):
    return comp(
        "ContextRankConfig",
        m_Type=rank,
        m_BaseValueType="BuffRank",
        m_Feature=None,
        m_FeatureList=[],
        m_Stat="Unknown",
        m_SpecificModifier="None",
        m_Buff=None,
        m_BuffRankMultiplier=int(step_level),
        m_Progression="AsIs",
        m_CustomProgression=[],
        m_StartLevel=0,
        m_StepLevel=int(step_level),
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


def effect_run(*actions):
    return comp("AbilityEffectRunAction", SavingThrowType="Unknown", Actions={"Actions": list(actions)})


def spell_component(school):
    return comp("SpellComponent", School=school, m_Flags=0)


def craft_info(spell_type="Other", saving="None", aoe="None"):
    return comp(
        "CraftInfoComponent",
        SpellType=spell_type,
        SavingThrow=saving,
        AOEType=aoe,
        m_Flags=0,
    )


def loc(key_guid, owner="", prop=""):
    return {
        "m_Key": key_guid,
        "m_OwnerString": "",
        "m_OwnerPropertyPath": "",
        "m_JsonPath": "",
        "Shared": None,
    }


def empty_loc():
    return {"m_Key": "", "m_OwnerString": "", "m_OwnerPropertyPath": "", "m_JsonPath": "", "Shared": None}


def icon(guid):
    if not guid:
        return None
    return {"guid": guid, "fileid": 21300000}


# --------------------------------------------------------------------------
# blueprint wrappers
# --------------------------------------------------------------------------
def blueprint(cls, guid, name, **fields):
    data = {"$type": "%s, %s" % (type_guid(cls), cls)}
    data.update(fields)
    data["name"] = name
    return {"AssetId": guid, "Data": data}


KNOWN_STATS = set()
KNOWN_SCHOOLS = set()
for _e in EXAMPLES.get("AddStatBonus", []):
    KNOWN_STATS.add(_e.get("Stat"))
for _e in EXAMPLES.get("IncreaseSpellSchoolDC", []):
    KNOWN_SCHOOLS.add(_e.get("School"))
for _e in EXAMPLES.get("EnhanceWeapon", []):
    pass
KNOWN_STATS.discard(None)


def reroll_sr_take_best():
    """Reroll spell resistance checks once and take best (Mythic / Netherworld III+)."""
    return comp(
        "ModifyD20",
        Rule="SpellResistance",
        Replace=False,
        RollsAmount=1,
        TakeBest=True,
        AddBonus=False,
        WithChance=False,
        RerollOnlyIfFailed=False,
        RerollOnlyIfSuccess=False,
        RollCondition="None",
        m_Flags=0,
    )


def weapon_type_damage_dex(category):
    """Use Dexterity instead of Strength for damage rolls with the specified weapon category."""
    return comp(
        "WeaponTypeDamageStatReplacement",
        Category=category,
        Stat="Dexterity",
        OnlyOneHanded=False,
        TwoHandedBonus=True,
        m_Flags=0,
    )


def ascendant_element(element):
    return comp("AscendantElement", Element=element, m_Flags=0)


def evasion():
    return comp("Evasion", SavingThrow="Reflex", m_Flags=0)


def blindsense(range_ft=60.0, blindsight=True):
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


def immunity_energy_drain():
    return comp("AddImmunityToEnergyDrain", m_Flags=0)


def immunity_ability_damage(drain=True):
    return comp("AddImmunityToAbilityScoreDamage", Drain=bool(drain), StatTypes=[], m_Flags=0)


def energy_vulnerability(element):
    return comp("AddEnergyVulnerability", Type=element)


def spell_resistance_flat(sr):
    return comp(
        "AddSpellResistance",
        AddCR=False,
        AllSpellResistancePenaltyDoNotUse=False,
        Value=_val(int(sr)),
        m_Flags=0,
    )


def spell_resistance_level(base_sr, div2=False):
    """AddSpellResistance scaling as base_sr + CharacterLevel (or // 2 when div2=True)."""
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


def weapon_crit_edge_stackable(val=1):
    return comp(
        "WeaponCriticalEdgeIncreaseStackable",
        Value=int(val),
        ExcludeAttackTypes=[],
        ExcludeCategories=[],
        IncludeAttackTypes=[],
        IncludeCategories=[],
        m_Flags=0,
    )


def weapon_crit_mult_plus(add=1):
    return comp("WeaponCriticalMultiplierIncrease", AdditionalMultiplier=int(add), m_Flags=0)


def add_dispel_success_trigger(actions):
    return comp(
        "AddDispelMagicSuccessTrigger",
        TriggerOnAreaEffectsDispell=False,
        ActionOnTarget={"Actions": actions},
        m_Flags=0,
    )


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


def ignore_armor_group():
    return comp("IgnoreArmorGroupComponent", m_Flags=0)


def restrict_class(class_guid, not_flag=True):
    return comp(
        "EquipmentRestrictionClass",
        m_Class="!bp_" + class_guid,
        Not=bool(not_flag),
        m_Flags=0,
    )


def sneak_dice(value):
    return comp("AccomplishedSneakAttacker", Value=int(value), m_Flags=0)


def unit_health_guard(health_percent=1):
    return comp("UnitHealthGuard", HealthPercent=int(health_percent), m_Flags=0)


def recalculate_on_facts_change(*fact_guids):
    return comp(
        "RecalculateOnFactsChange",
        m_CheckedFacts=["!bp_" + g for g in fact_guids],
        m_Flags=0,
    )
