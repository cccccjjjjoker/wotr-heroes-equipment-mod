# -*- coding: utf-8 -*-
"""Special item effects: native components, aura trios, debuff/buff clones, and event-bus specs."""

import json

import dsl
import rods

ELEC = 8
COLD = 4
FIRE = 1
SONIC = 1 << 30
MIND = 16

# Distinct native icons (no bleed-droplet reuse, no co-occurring aura collisions)
ICONS = {
    "sacred_1": "11e18dc33de41764e879365344869f8f",      # ShieldOfFaith
    "sacred_3": "109e63c1855cf67419097c0cbca68adc",      # HolyAura
    "celestial": "de12a23036a3a954793c106c9062b9f9",     # BreathOfLife
    "cold_aura": "d82abb0dfe5ada145b9a6c560fbc1efb",     # ResistCold
    "cleansing": "d5e85a162b38be047a4fcc78f9e98446",     # DeathWard
    "griffin_mark": "5a438a12c8e515e46a4e29cac29dbac3",  # TrueStrike
    "griffin_sunder": "b1111b6c0c5885542b1fb26a5c899294",# CrushingDespair
    "iron_stun": "97f3658a72847324c8f7d4e2b1c52594",     # Slow
    "silk_opening": "d640d7e8c2b9ed94d8df7eacf2c28949",  # Glitterdust
    "cleaver_shatter": "689ebc55b898d90439889e23ee9872a2",# Grease
    "chaos_unbalance": "a1a654bc55a576f40805eb746bb31dfd",# StinkingCloud
    "flame_mark": "8044829fbaea2654ea08d7fa0f9fd98a",    # ResistFire
    "kirin_chill": "d82abb0dfe5ada145b9a6c560fbc1efb",   # ResistCold
    "soul_neg": "dd90e0fb297eed046aaec58c34ea13cc",      # Enervation
    "soul_fh": "440cf8182b39845449d50e450b3ab4e8",       # FalseLifeGreater
    "nemesis_fury": "358561b7897708a48be6658ac34498d4",  # Stormbolts (lightning!)
    "whistle_bleed": "244b5685402b2ee4cb91afcac69b5ca5", # Boneshatter
    "touch_mode": "e1166369a1fd8184c8622aba232bec13",    # Blindness/Precision
    "frenzy": "5895704fc09cae446b64117e3c52e06b",        # DivinePower
    "shield_hp": "4a71a16e91497664190bad8b3a3ff256",     # Heal
    "rose_res": "d4960a0f7e7cc6843bf6d675985fd381",      # Barkskin
    "soul_shock": "b1111b6c0c5885542b1fb26a5c899294",    # CrushingDespair
    "scorch": "8044829fbaea2654ea08d7fa0f9fd98a",        # ResistFire
    "brittle": "d82abb0dfe5ada145b9a6c560fbc1efb",       # ResistCold
    "summon": "02ad3d21009f15b4090c62f7cc0f3ce0",        # BullsStrength
    "dragon_storm": "536bc7698500b4240abfd27f4d2aa7a9",  # GoldenDragonBreath
    "chain_arc": "d22d729c1abd51d479a5571c69e7597e",     # ChainLightning
    "web": "b1bd7a084edd8f846b52345044ad9192",           # Web
    "haste": "ebe994d42b2a6ac4297a8cc36c010295",         # Haste
}


def _simple(v):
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


def damage_action(dice, element="Force", dice_type="D6", direct=False, ignore_critical=True, bonus=0):
    if element in ("Slashing", "Piercing", "Bludgeoning"):
        return physical_action(dice, element, dice_type)
    if element == "Force":
        dmg_kind, energy_field = "Force", "Fire"
    elif direct:
        dmg_kind, energy_field = "Direct", "Fire"
    else:
        dmg_kind, energy_field = "Energy", element
    dt = {
        "Type": dmg_kind,
        "Common": {"Reality": 0, "Alignment": 0, "Precision": False},
        "Physical": {"Material": 0, "Form": "Slashing", "Enhancement": 0, "EnhancementTotal": 0},
        "Energy": energy_field,
    }
    return dsl.comp(
        "ContextActionDealDamage",
        name="$ContextActionDealDamage$",
        m_Type="Damage",
        DamageType=dt,
        Drain=False,
        AbilityType="Unknown",
        EnergyDrainType="Temporary",
        Duration={},
        ReadPreRolledFromSharedValue=False,
        PreRolledSharedValue="Damage",
        Value={"DiceType": dice_type, "DiceCountValue": _simple(dice), "BonusValue": _simple(bonus)},
        Half=False,
        DisableSneakDamage=False,
        AlreadyHalved=False,
        IsAoE=False,
        HalfIfSaved=False,
        IgnoreCritical=ignore_critical,
        IgnoreUnitModifiers=False,
    )


def physical_action(dice, form="Slashing", dice_type="D6"):
    dt = {
        "Type": "Physical",
        "Common": {"Reality": 0, "Alignment": 0, "Precision": False},
        "Physical": {"Material": 0, "Form": form, "Enhancement": 0, "EnhancementTotal": 0},
        "Energy": "Fire",
    }
    return dsl.comp(
        "ContextActionDealDamage",
        name="$ContextActionDealDamage$",
        m_Type="Damage",
        DamageType=dt,
        Drain=False,
        AbilityType="Unknown",
        EnergyDrainType="Temporary",
        Duration={},
        ReadPreRolledFromSharedValue=False,
        PreRolledSharedValue="Damage",
        Value={"DiceType": dice_type, "DiceCountValue": _simple(dice), "BonusValue": _simple(0)},
        Half=False,
        DisableSneakDamage=False,
        AlreadyHalved=False,
        IsAoE=False,
        HalfIfSaved=False,
        IgnoreCritical=True,
        IgnoreUnitModifiers=False,
    )


def apply_buff_action(buff_guid, rounds=10, permanent=False, to_caster=False, rate="Rounds"):
    return dsl.comp(
        "ContextActionApplyBuff",
        name="$ContextActionApplyBuff$",
        m_Buff="!bp_" + buff_guid,
        Permanent=permanent,
        UseDurationSeconds=False,
        DurationValue={
            "Rate": rate,
            "DiceType": "Zero",
            "DiceCountValue": _simple(0),
            "BonusValue": _simple(rounds),
            "m_IsExtendable": False,
        },
        DurationSeconds=0.0,
        IsFromSpell=False,
        IsNotDispelable=True,
        ToCaster=to_caster,
        AsChild=False,
        SameDuration=False,
    )


def weapon_trigger(weapon_guid, actions, **flags):
    fields = dict(
        name="$AddInitiatorAttackWithWeaponTrigger$",
        WaitForAttackResolve=False,
        OnlyHit=True,
        OnMiss=False,
        OnlyOnFullAttack=False,
        OnlyOnFirstAttack=False,
        OnlyOnFirstHit=False,
        CriticalHit=False,
        OnlyNatural20=False,
        OnAttackOfOpportunity=False,
        NotCriticalHit=False,
        OnlySneakAttack=False,
        NotSneakAttack=False,
        CheckWeaponBlueprint=True,
        m_WeaponBlueprint="!bp_" + weapon_guid,
        CheckWeaponCategory=False,
        Category="UnarmedStrike",
        CheckWeaponGroup=False,
        Group="None",
        CheckWeaponRangeType=False,
        RangeType="Melee",
        ReduceHPToZero=False,
        DamageMoreTargetMaxHP=False,
        CheckDistance=False,
        AllNaturalAndUnarmed=False,
        DuelistWeapon=False,
        NotExtraAttack=False,
        OnCharge=False,
        ActionsOnInitiator=False,
        Action={"Actions": actions},
    )
    fields.update(flags)
    return dsl.comp("AddInitiatorAttackWithWeaponTrigger", **fields)


def heal_action(dice, dice_type="D6"):
    return dsl.comp(
        "ContextActionHealTarget",
        name="$ContextActionHealTarget$",
        Value={
            "DiceType": dice_type,
            "DiceCountValue": _simple(dice),
            "BonusValue": _simple(0),
        },
    )


WEAPON_CRITICAL_BONUSES = {"crit_multiplier_plus_one": 1, "crit_multiplier_plus_two": 2}
WEAPON_SCOPE = tuple(WEAPON_CRITICAL_BONUSES) + (
    "crit_range_plus_one",
)


def enchant_comps(tier):
    out = []
    for tag in tier.get("special") or []:
        if tag in WEAPON_CRITICAL_BONUSES:
            out.append(dsl.comp("WeaponCriticalMultiplierIncrease",
                                AdditionalMultiplier=WEAPON_CRITICAL_BONUSES[tag], m_Flags=0))
    return out


def spell_dice_bonus(bits, bonus):
    return dsl.comp(
        "AddSpellDiceBonusTrigger",
        CheckSpellDescriptor=True,
        SpellDescriptorsList={"m_IntValue": bits},
        DiceBonuses=[bonus],
        DiceValues=[],
    )


def evil_damage(dice=2, dice_type="D6"):
    return dsl.comp(
        "WeaponDamageAgainstAlignment",
        DamageType="Magic",
        EnemyAlignment="Evil",
        Value={
            "BonusValue": _simple(0),
            "DiceCountValue": _simple(dice),
            "DiceType": dice_type,
        },
        WeaponAlignment=0,
    )


# ---------------------------------------------------------------- clean buff / aura / self-ability builders
def make_clean_buff(ctx, it, part, name_cn, name_en, desc_cn, desc_en, icon_guid,
                    comps=None, stacking="Replace", ranks=0, flags=0):
    bp = json.loads(json.dumps(ctx.tpl("tpl_BlueprintBuff.json")))
    bp["AssetId"] = ctx.guid_for(it["slug"], part)
    bp["Data"]["name"] = "%s_%s" % (it["slug"], part)
    bp["Data"]["Components"] = list(comps or [])
    bp["Data"]["Stacking"] = stacking
    bp["Data"]["Ranks"] = int(ranks)
    bp["Data"]["m_Flags"] = flags
    bp["Data"]["IsClassFeature"] = True
    bp["Data"]["m_Icon"] = dsl.icon(icon_guid) if icon_guid else None
    if name_cn is not None:
        ctx.add_loc(it["slug"], part + ".name", name_cn, name_en or name_cn)
        bp["Data"]["m_DisplayName"] = ctx.loc_ref(ctx.loc_key(it["slug"], part + ".name"), "", "")
    else:
        bp["Data"]["m_DisplayName"] = dsl.empty_loc()
    if desc_cn is not None:
        ctx.add_loc(it["slug"], part + ".desc", desc_cn, desc_en or desc_cn)
        bp["Data"]["m_Description"] = ctx.loc_ref(ctx.loc_key(it["slug"], part + ".desc"), "", "")
    else:
        bp["Data"]["m_Description"] = dsl.empty_loc()
    bp["Data"]["m_DescriptionShort"] = dsl.empty_loc()
    ctx.write_bp(bp)
    return bp["AssetId"]


def _clone_buff(ctx, it, stage, source_name, part, patch,
                name_cn=None, name_en="", desc_cn=None, desc_en="", icon_guid=None, flags=None):
    bp = ctx.load_native(source_name)
    if bp is None:
        return None
    bp = json.loads(json.dumps(bp))
    bp["AssetId"] = ctx.guid_for(it["slug"], part)
    bp["Data"]["name"] = "%s_%s" % (it["slug"], part)
    patch(bp["Data"])
    if flags is not None:
        bp["Data"]["m_Flags"] = flags
    if icon_guid:
        bp["Data"]["m_Icon"] = dsl.icon(icon_guid)
    if name_cn is not None:
        ctx.add_loc(it["slug"], part + ".name", name_cn, name_en or name_cn)
        bp["Data"]["m_DisplayName"] = ctx.loc_ref(ctx.loc_key(it["slug"], part + ".name"), "", "")
    if desc_cn is not None:
        ctx.add_loc(it["slug"], part + ".desc", desc_cn, desc_en or desc_cn)
        bp["Data"]["m_Description"] = ctx.loc_ref(ctx.loc_key(it["slug"], part + ".desc"), "", "")
    bp["Data"]["m_DescriptionShort"] = dsl.empty_loc()
    ctx.write_bp(bp)
    return bp["AssetId"]


def make_self_active(ctx, it, stage, part, name_cn, name_en, desc_cn, desc_en, icon_guid,
                     action_type, uses, buff_guid, rounds):
    """Build a swift/free self-buff ability using a KiExtraAttack clone + per-combat resource."""
    slug = it["slug"]
    res_bp = ctx.build_resource(it, uses, tag="res_%s_T%d" % (part, stage))
    ctx.write_bp(res_bp)
    res_guid = res_bp["AssetId"]

    ab = json.loads(json.dumps(ctx.load_native("KiExtraAttack")))
    ab["AssetId"] = ctx.guid_for(slug, "abil_%s_T%d" % (part, stage))
    ab["Data"]["name"] = "%s_%s_T%d" % (slug, part, stage)
    ab["Data"]["ActionType"] = action_type
    ab["Data"]["Range"] = "Personal"
    ab["Data"]["CanTargetEnemies"] = False
    ab["Data"]["CanTargetFriends"] = False
    ab["Data"]["CanTargetPoint"] = False
    ab["Data"]["CanTargetSelf"] = True
    ab["Data"]["m_Icon"] = dsl.icon(icon_guid)
    ab["Data"]["Components"] = [
        dsl.resource_logic(res_guid, 1),
        dsl.effect_run(apply_buff_action(buff_guid, rounds=rounds, to_caster=True)),
        dsl.hide_dc_tooltip(),
    ]
    key = "abil_%s_%d" % (part, stage)
    ctx.add_loc(slug, key + ".name", name_cn, name_en or name_cn)
    ctx.add_loc(slug, key + ".desc", desc_cn, desc_en or desc_cn)
    ab["Data"]["m_DisplayName"] = ctx.loc_ref(ctx.loc_key(slug, key + ".name"), "", "")
    ab["Data"]["m_Description"] = ctx.loc_ref(ctx.loc_key(slug, key + ".desc"), "", "")
    ctx.write_bp(ab)
    return ab["AssetId"], res_guid


def make_aura_with_comps(ctx, it, area_part, carrier_part, effect_part, radius, icon_guid,
                         title_cn, desc_cn, effect_comps, target="Ally", fx=None):
    """Build AreaEffect + Hidden Carrier Buff + Visible Effect Buff trio."""
    slug = it["slug"]
    effect_bp = json.loads(json.dumps(ctx.tpl("tpl_BlueprintBuff.json")))
    effect_bp["AssetId"] = ctx.guid_for(slug, effect_part)
    effect_bp["Data"]["name"] = "%s_%s" % (slug, effect_part)
    effect_bp["Data"]["Components"] = list(effect_comps)
    effect_bp["Data"]["m_Flags"] = 0
    effect_bp["Data"]["IsClassFeature"] = True
    effect_bp["Data"]["m_Icon"] = dsl.icon(icon_guid)
    ctx.add_loc(slug, effect_part + ".name", title_cn, title_cn)
    ctx.add_loc(slug, effect_part + ".desc", desc_cn, desc_cn)
    effect_bp["Data"]["m_DisplayName"] = ctx.loc_ref(ctx.loc_key(slug, effect_part + ".name"), "", "")
    effect_bp["Data"]["m_Description"] = ctx.loc_ref(ctx.loc_key(slug, effect_part + ".desc"), "", "")
    effect_bp["Data"]["m_DescriptionShort"] = dsl.empty_loc()
    ctx.write_bp(effect_bp)

    cond_type = "c5b3b6002404ca249add2943e99f366a, ContextConditionIsAlly" if target == "Ally" else "b0c4370c781db0142b035f14ca13a6a5, ContextConditionIsEnemy"
    cond_name = "$ContextConditionIsAlly$" if target == "Ally" else "$ContextConditionIsEnemy$"
    area_bp = {
        "AssetId": ctx.guid_for(slug, area_part),
        "Data": {
            "$type": "4e19ee98b71c98b40ba235cfa715b760, BlueprintAbilityAreaEffect",
            "PrototypeLink": "",
            "m_Overrides": [],
            "Components": [
                {
                    "$type": "ebc9e186f0894144d9c1327dab36124a, AbilityAreaEffectBuff",
                    "m_Flags": 0,
                    "name": "$AbilityAreaEffectBuff$",
                    "PrototypeLink": {"guid": "", "name": ""},
                    "m_Overrides": [],
                    "Condition": {
                        "Operation": "And",
                        "Conditions": [{"$type": cond_type, "name": cond_name, "Not": False}],
                    },
                    "CheckConditionEveryRound": True if target == "Enemy" else False,
                    "m_Buff": "!bp_" + effect_bp["AssetId"],
                }
            ],
            "Comment": "",
            "m_AllowNonContextActions": False,
            "m_TargetType": target,
            "m_Tags": "None",
            "SpellResistance": False,
            "AffectEnemies": target == "Enemy",
            "AggroEnemies": False,
            "AffectDead": False,
            "IgnoreSleepingUnits": False,
            "Shape": "Cylinder",
            "Size": {"m_Value": float(radius)},
            "Fx": {"AssetId": fx} if fx else None,
            "CanBeUsedInTacticalCombat": False,
            "m_SizeInCells": 0,
            "m_TickRoundAfterSpawn": False,
            "name": "%s_%s" % (slug, area_part),
        },
        "Meta": {"ShadowDeleted": False},
    }
    ctx.write_bp(area_bp)

    carrier_bp = json.loads(json.dumps(ctx.tpl("tpl_BlueprintBuff.json")))
    carrier_bp["AssetId"] = ctx.guid_for(slug, carrier_part)
    carrier_bp["Data"]["name"] = "%s_%s" % (slug, carrier_part)
    carrier_bp["Data"]["Components"] = [
        dsl.comp("AddAreaEffect", m_Overrides=[], m_AreaEffect="!bp_" + area_bp["AssetId"])
    ]
    carrier_bp["Data"]["m_DisplayName"] = dsl.empty_loc()
    carrier_bp["Data"]["m_Description"] = dsl.empty_loc()
    carrier_bp["Data"]["m_DescriptionShort"] = dsl.empty_loc()
    carrier_bp["Data"]["m_Icon"] = None
    carrier_bp["Data"]["IsClassFeature"] = True
    carrier_bp["Data"]["m_Flags"] = "HiddenInUi"
    ctx.write_bp(carrier_bp)

    return dsl.comp("AuraFeatureComponent", m_Overrides=[], m_Buff="!bp_" + carrier_bp["AssetId"]), effect_bp["AssetId"]


def ally_aura(ctx, it, area_part, carrier_part, effect_part, radius, icon_guid,
              title_cn, desc_cn, bonuses, descriptor):
    comps = [dsl.stat(st, val, descriptor) for st, val in bonuses]
    comp, _ = make_aura_with_comps(ctx, it, area_part, carrier_part, effect_part, radius,
                                   icon_guid, title_cn, desc_cn, comps, target="Ally")
    return comp


# ---------------------------------------------------------------- specific native special helpers
def bleed_buff(ctx, it, stage, dice, weapon_guid):
    def patch(data):
        for c in data["Components"]:
            if c.get("$type", "").split(",")[-1].strip() == "AddFactContextActions":
                for act in c.get("NewRound", {}).get("Actions", []):
                    if act.get("$type", "").split(",")[-1].strip() == "ContextActionDealDamage":
                        act["Value"]["DiceCountValue"] = _simple(dice)
                        act["DamageType"]["Type"] = "Direct"

    return _clone_buff(
        ctx, it, stage, "Bleed2d6Buff", "bleed%d" % stage, patch,
        name_cn="深渊骨蚀", name_en="Whistlebone Bleed",
        desc_cn="每轮开始受到 {g|Encyclopedia:Dice}%dd6{/g} 点骨蚀直伤，可被治疗效果或战斗结束移除。" % dice,
        desc_en="Deals %dd6 direct bone-rot bleed damage at the start of each round." % dice,
        icon_guid=ICONS["whistle_bleed"],
        flags=0,
    )


def element_toggle(ctx, it, stage):
    buff = _clone_buff(
        ctx, it, stage, "StormlordsResolveBuff", "eleswitch%d" % stage,
        lambda d: None,
        name_cn="元素电化", name_en="Electrical Conversion",
        desc_cn="启用后，所施放法术造成的火焰、寒冷、酸液与音波伤害转为电击伤害。",
        desc_en="Converts elemental spell damage from fire, cold, acid, and sonic to electricity.",
        icon_guid="ebc76c28d5c378c4d81d15cf47b111a2",
        flags="HiddenInUi, StayOnDeath",
    )
    if buff is None:
        return None
    act = json.loads(json.dumps(ctx.load_native("StormlordsResolveActivatableAbility")))
    act["AssetId"] = ctx.guid_for(it["slug"], "eleact%d" % stage)
    act["Data"]["name"] = "%s_ElementSwitch_T%d" % (it["slug"], stage)
    act["Data"]["m_Buff"] = "!bp_" + buff
    act["Data"]["m_ActivateWithUnitCommand"] = "Free"
    act["Data"]["m_Icon"] = dsl.icon("ebc76c28d5c378c4d81d15cf47b111a2")
    nkey = ctx.loc_key(it["slug"], "eleswitch%d.name" % stage)
    dkey = ctx.loc_key(it["slug"], "eleswitch%d.act.desc" % stage)
    act["Data"]["m_DisplayName"] = ctx.loc_ref(nkey, "", "")
    act["Data"]["m_Description"] = ctx.loc_ref(dkey, "", "")
    ctx.add_loc(it["slug"], "eleswitch%d.act.desc" % stage,
                "开启后，将持用者施放的火焰、寒冷、酸液与音波法术伤害转为电击伤害。",
                "Toggle to convert fire, cold, acid, and sonic spell damage to electricity.")
    ctx.write_bp(act)
    return act["AssetId"]


def kill_bonus_buff(ctx, it, stage, attack, energy_dice, weapon_guid):
    def patch(data):
        comps = [dsl.stat("AdditionalAttackBonus", attack, "Competence")]
        if energy_dice:
            comps.append(weapon_trigger(weapon_guid, [damage_action(energy_dice, "Electricity")]))
        data["Components"] = comps

    desc = "攻击检定获得 +%d 表现加值" % attack
    if energy_dice:
        desc += "，武器命中额外造成 {g|Encyclopedia:Dice}%dd6{/g} 点电击伤害" % energy_dice
    desc += "，持续 3 轮。"

    return _clone_buff(
        ctx, it, stage, "Bleed2d6Buff", "killbuff%d" % stage, patch,
        name_cn="复仇怒火", name_en="Nemesis Fury",
        desc_cn=desc,
        desc_en="Grants +%d competence attack bonus for 3 rounds." % attack,
        icon_guid=ICONS["nemesis_fury"],
        flags=0,
    )


def break_defect(ctx, it, stage, weapon_guid, owner_guid, dice=6):
    def patch_damage(data):
        for c in data.get("Components", []):
            if c.get("$type", "").split(",")[-1].strip() == "AdditionalDiceOnAttack":
                c["OnHit"] = True
                c["Value"]["DiceType"] = "D6"
                c["Value"]["DiceCountValue"] = _simple(dice)
                c["Value"]["BonusValue"] = _simple(0)

    def clone(source_name, part, patch):
        bp = json.loads(json.dumps(ctx.load_native(source_name)))
        bp["AssetId"] = ctx.guid_for(it["slug"], part)
        bp["Data"]["name"] = "%s_%s" % (it["slug"], part)
        patch(bp["Data"])
        bp["Data"]["m_DescriptionShort"] = dsl.empty_loc()
        return bp

    dmg = clone("LeadingStrikeDamageBuff", "defect_dmg%d" % stage, patch_damage)
    dmg["Data"]["m_Flags"] = "HiddenInUi"
    ctx.write_bp(dmg)

    def patch_mark(data):
        for c in data.get("Components", []):
            if c.get("$type", "").split(",")[-1].strip() == "AddTargetAttackWithWeaponTrigger":
                for act in c.get("ActionsOnAttacker", {}).get("Actions", []):
                    if act.get("$type", "").split(",")[-1].strip() != "Conditional":
                        continue
                    for cond in act.get("ConditionsChecker", {}).get("Conditions", []):
                        if cond.get("$type", "").split(",")[-1].strip() == "ContextConditionCasterHasFact":
                            cond["m_Fact"] = "!bp_" + owner_guid
                    for sub in act.get("IfTrue", {}).get("Actions", []):
                        if sub.get("$type", "").split(",")[-1].strip() == "ContextActionApplyBuff":
                            sub["m_Buff"] = "!bp_" + dmg["AssetId"]
        data["m_Icon"] = dsl.icon(ICONS["silk_opening"])
        ctx.add_loc(it["slug"], "defect_mark%d.name" % stage, "大破绽", "Major Opening")
        ctx.add_loc(it["slug"], "defect_mark%d.desc" % stage,
                    "下一名盟友以武器命中此目标时将额外造成 {g|Encyclopedia:Dice}%dd6{/g} 点无视伤害减免真实伤害。" % dice,
                    "The next ally weapon hit deals +%dd6 unmitigated damage." % dice)
        data["m_DisplayName"] = ctx.loc_ref(ctx.loc_key(it["slug"], "defect_mark%d.name" % stage), "", "")
        data["m_Description"] = ctx.loc_ref(ctx.loc_key(it["slug"], "defect_mark%d.desc" % stage), "", "")

    mark = clone("LeadingStrikeBuff", "defect_mark%d" % stage, patch_mark)
    mark["Data"]["m_Flags"] = 0
    ctx.write_bp(mark)
    return mark["AssetId"]


# ---------------------------------------------------------------- event-driven auxiliary buff registry
# Every mechanic tag maps to a dict describing its C# EventBus handler + any clean visual buff/ability
def _build_aux_buffs_and_mechanics(ctx, it, stage, tier, weapon_guid, tags, mechanics_out, extra_res, extra_abils):
    """Build visual debuffs/buffs and per-combat actives needed by Phase 2 event-driven tags."""
    slug = it["slug"]
    feat_guid = ctx.guid_for(slug, "feature%d" % stage)

    def reg(kind, **params):
        rec = dict(feature=feat_guid, weapon=weapon_guid, slug=slug, stage=stage, kind=kind)
        rec.update(params)
        mechanics_out.append(rec)

    def stack_stat_buff(part, name_cn, name_en, desc_cn, desc_en, icon_key, stats_and_mults,
                        descriptor="UntypedStackable", max_ranks=1):
        comps = [dsl.buff_rank_config(1)]
        for st_name, mult in stats_and_mults:
            comps.append(dsl.context_stat(st_name, mult, descriptor))
        return make_clean_buff(
            ctx, it, "%s_T%d" % (part, stage), name_cn, name_en, desc_cn, desc_en,
            ICONS[icon_key], comps=comps,
            stacking="Stack" if max_ranks > 1 else "Replace",
            ranks=max_ranks if max_ranks > 1 else 0,
        )

    for tag in tags:
        # #1 天使联盟
        if tag == "ally_aura_sacred_5_init":
            # Built inside ally_aura_sacred_5 directly; nothing extra needed
            pass
        elif tag == "breath_of_life_rescue":
            reg("breath_of_life_rescue", spell=dsl.ref("BreathOfLifeCast"), cl=18)
        elif tag == "crit_smiting_dispel_25":
            reg("crit_smiting", mult=2, dispel_cl=25, dispel_count=3)
        elif tag == "active_smiting_2":
            # 切肉刀 V 阶：每场战斗 2 次开启必杀噬敌（持续1击触发总伤x2）
            b = make_clean_buff(ctx, it, "smiting_ready%d" % stage, "噬敌蓄势", "Smiting Surge",
                                "下一次近战命中总物理伤害翻倍。", "Your next melee hit deals double physical damage.",
                                ICONS["frenzy"], flags=0)
            ab, res = make_self_active(ctx, it, stage, "smiting", "噬敌爆发", "Smiting Surge",
                                       "每场战斗可用 2 次（迅捷动作）：使你下一次命中触发《噬敌》（总物理伤害 ×2）。",
                                       "Twice per combat (Swift): your next melee hit deals double physical damage.",
                                       ICONS["frenzy"], "Swift", 2, b, 3)
            extra_res.append(res)
            extra_abils.append(ab)
            reg("consume_buff_double_phys", buff=b, per_combat_res=res)
        elif tag == "crit_smiting_phys_2":
            reg("crit_smiting_phys", mult=2)

        # #2 狮鹫之剑
        elif tag == "griffin_mark":
            b = make_clean_buff(ctx, it, "griffin_mark_b%d" % stage, "狮鹫标记", "Griffin Mark",
                                "受到佩带《狮鹫之剑》者的锁定，遭其攻击或借机时将承受额外精准追击。",
                                "Marked by Sword of the Griffin.", ICONS["griffin_mark"])
            reg("griffin_mark", buff=b, rounds=3, bonus_atk=2 if stage >= 2 else 0,
                bonus_dice=1 if stage == 2 else (3 if stage >= 4 else 0))
        elif tag == "griffin_counter":
            sunder = stack_stat_buff(
                "griffin_sunder", "狮鹫破甲", "Griffin Sunder",
                "防御等级每层降低 2 点（最多叠加 2 层），持续 2 轮。",
                "AC -2 per stack (up to 2 stacks) for 2 rounds.",
                "griffin_sunder", [("AC", -2)], max_ranks=2,
            )
            reg("griffin_counter", sunder_buff=sunder, rounds=2,
                ally_aoo_followup=(stage >= 4))
        elif tag == "griffin_aoo_touch_trip":
            reg("griffin_aoo_touch_trip", extra_aoo=2)

        # #3 铁羽宝剑
        elif tag == "iron_feather_stun":
            b = make_clean_buff(
                ctx, it, "iron_stun%d" % stage, "铁羽震慑", "Iron Feather Shock",
                "攻击检定 -2" + ("，防御等级 -2。" if stage >= 3 else "。"),
                "Attack rolls -2.",
                ICONS["iron_stun"],
                comps=[dsl.stat("AdditionalAttackBonus", -2, "UntypedStackable")]
                + ([dsl.stat("AC", -2, "UntypedStackable")] if stage >= 3 else []),
            )
            reg("iron_feather_stun", buff=b, rounds=1)
        elif tag == "iron_feather_downgrade":
            staggered = dsl.guid_by_path("Buffs/Staggered.jbp")
            reg("iron_feather_downgrade", staggered_buff=staggered, max_per_combat=2)
        elif tag == "iron_feather_parry":
            reg("iron_feather_parry")
        elif tag == "iron_feather_reflect_lethal":
            b = make_clean_buff(ctx, it, "iron_ward%d" % stage, "直觉偏斜护壁", "Intuitive Deflection Ward",
                                "已激发本场一次致死能量防御与折半反弹。",
                                "Already triggered lethal spell deflection this combat.",
                                ICONS["sacred_3"], flags="HiddenInUi")
            reg("iron_feather_reflect_lethal", cd_buff=b)

        # #4 完美软剑
        elif tag in ("flawless_opening_2", "flawless_opening_3"):
            ranks = 2 if tag == "flawless_opening_2" else 3
            b = stack_stat_buff(
                "flawless_open", "无瑕破绽", "Flawless Opening",
                "防御等级每层降低 2 点（最多叠加 %d 层，全队共享），持续 3 轮。" % ranks,
                "AC -2 per stack (up to %d stacks)." % ranks,
                "silk_opening", [("AC", -2)], max_ranks=ranks,
            )
            reg("apply_stack_on_hit", buff=b, max_ranks=ranks, rounds=3)
        elif tag in ("seeing_gap_touch_1", "seeing_gap_touch_2"):
            uses = 1 if tag == "seeing_gap_touch_1" else 2
            b = make_clean_buff(ctx, it, "gap_touch%d" % stage, "见隙刺击", "Gap-Piercing Strike",
                                "以《完美软剑》进行的近战攻击全部按目标的接触防御等级结算。",
                                "Weapon attacks resolve against target's Touch AC.",
                                ICONS["touch_mode"])
            ab, res = make_self_active(
                ctx, it, stage, "gap_touch", "见隙刺击", "Gap-Piercing Strike",
                "每场战斗可用 %d 次（迅捷动作，持续 3 轮）：以《完美软剑》攻击全部按接触防御等级结算%s。"
                % (uses, "，且确认重击自动续杯 3 轮" if stage >= 5 else ""),
                "Resolve weapon attacks against Touch AC for 3 rounds.",
                ICONS["touch_mode"], "Swift", uses, b, 3,
            )
            extra_res.append(res)
            extra_abils.append(ab)
            reg("touch_attack_buff", buff=b, per_combat_res=res, extend_on_crit=(stage >= 5), rounds=3)
        elif tag == "weakness_sense":
            reg("reroll_damage_take_best")

        # #5 切肉刀
        elif tag in ("cleaver_shatter_6", "cleaver_shatter_8"):
            ranks = 6 if tag == "cleaver_shatter_6" else 8
            b = stack_stat_buff(
                "cleaver_shatter", "碎甲剥离", "Shattered Armor",
                "天生护甲加值每层降低 1 点（最多叠加 %d 层），持续 4 轮。" % ranks,
                "Natural armor AC -1 per stack (up to %d stacks)." % ranks,
                "cleaver_shatter", [("AC", -1)], max_ranks=ranks,
            )
            reg("apply_stack_on_hit", buff=b, max_ranks=ranks, rounds=4)
        elif tag == "cleaver_combo":
            reg("cleaver_combo", atk=2, dice=2)
        elif tag == "cleaver_frenzy_2":
            b = make_clean_buff(
                ctx, it, "frenzy%d" % stage, "狂斩沸腾", "Frenzied Cleave",
                "每次全回合攻击获得额外 1 次全基础攻击加值主手攻击。",
                "Gain 1 extra full-BAB main-hand attack per full attack.",
                ICONS["frenzy"],
                comps=[dsl.comp("BuffExtraAttack", Number=1, Haste=False, m_Flags=0)],
            )
            ab, res = make_self_active(
                ctx, it, stage, "cleaver_frenzy", "狂斩沸腾", "Frenzied Cleave",
                "每场战斗可用 2 次（自由动作，持续 5 轮）：额外获得 1 次完整全基础攻击加值主手攻击。",
                "Twice per combat (Free, 5 rounds): gain +1 extra full-BAB attack.",
                ICONS["frenzy"], "Free", 2, b, 5,
            )
            extra_res.append(res)
            extra_abils.append(ab)
            reg("per_combat_res_only", per_combat_res=res)

        # #6 刺客之刃
        elif tag == "assassin_pierce_imm":
            reg("assassin_pierce_imm")
        elif tag == "assassin_force_3d6":
            reg("sneak_force_bonus", dice=3)
        elif tag == "assassin_force_5d6":
            reg("sneak_force_bonus", dice=5)
        elif tag == "assassin_auto_crit_opener":
            reg("assassin_auto_crit_opener")

        # #7 混沌利刃
        elif tag == "chaos_1d4":
            reg("hit_direct_dice", dice=1, sides=4)
        elif tag == "chaos_unbalance":
            b = make_clean_buff(
                ctx, it, "chaos_flat%d" % stage, "失敏烙印", "Unbalanced Flat-Footed",
                "陷入失敏（失去敏捷防御加值）且全豁免检定 -2，持续 1 轮。",
                "Flat-footed and -2 to all saving throws for 1 round.",
                ICONS["chaos_unbalance"],
                comps=[dsl.stat("SaveFortitude", -2), dsl.stat("SaveReflex", -2), dsl.stat("SaveWill", -2)],
            )
            reg("chaos_unbalance", buff=b, rounds=1)
        elif tag == "chaos_crit_hammer_steal":
            b = make_clean_buff(
                ctx, it, "chaos_surge%d" % stage, "熵变窃能", "Entropy Siphon",
                "攻击附带 3d6 全伤额外打击，持续 3 轮。",
                "Weapon attacks deal +3d6 bonus damage for 3 rounds.",
                ICONS["chaos_unbalance"],
                comps=[weapon_trigger(weapon_guid, [damage_action(3, "Force")])],
            )
            reg("chaos_crit_hammer_steal", spell=dsl.ref("ChaosHammer"), buff=b, cl=20, dc=30, rounds=3)

        # #8 海盗王之宝剑
        elif tag == "pirate_opening_1d6":
            reg("pirate_opening_1d6")
        elif tag == "pirate_r1_atk_3":
            reg("pirate_r1_atk_3")
        elif tag == "pirate_haste_strip_2":
            reg("pirate_haste_strip_2")
        elif tag == "pirate_r1_extra_atk":
            reg("pirate_r1_extra_atk")
        elif tag == "pirate_crit_team_buff":
            b = make_clean_buff(
                ctx, it, "pirate_cheer%d" % stage, "海盗王鼓舞", "Pirate King's Rally",
                "攻击检定与武器伤害获得 +2 士气加值，持续 1 轮。",
                "+2 morale bonus to attack and damage rolls for 1 round.",
                ICONS["haste"],
                comps=[dsl.stat("AdditionalAttackBonus", 2, "Morale"), dsl.stat("AdditionalDamage", 2, "Morale")],
            )
            reg("crit_team_buff", buff=b, rounds=1, radius=30)

        # #9 炎龙火舌
        elif tag == "flame_mark_3":
            b = make_clean_buff(
                ctx, it, "flame_mark%d" % stage, "龙炎印记", "Dragonflame Brand",
                "火焰抗性每层降低 5 点（最多 3 层共 -15），持续 3 轮。",
                "Fire resistance reduced by 5 per stack (up to 3).",
                ICONS["flame_mark"],
                stacking="Stack", ranks=3,
            )
            reg("flame_mark_3", buff=b, rounds=3, pierce_base_15=(stage >= 2))
        elif tag == "flame_crit_kill_fireball":
            reg("flame_crit_kill_fireball", spell=dsl.ref("Fireball"), cl=15, dc=26)
        elif tag in ("flame_pierce_res_vuln25", "flame_imm_ignore_vuln25"):
            reg("flame_pierce_damage", burn_dice=2, ignore_imm=(tag == "flame_imm_ignore_vuln25"), vuln=1.25)
        elif tag == "flame_first_hit_4d6":
            reg("flame_first_hit_4d6")
        elif tag == "flame_ash_storm_1":
            # 灰烬龙息风暴（每场 1 次迅捷不伤友军，CL 20 / DC 32 致盲 + 50% 火易伤）
            vuln_b = make_clean_buff(
                ctx, it, "ash_vuln%d" % stage, "灰烬灼痕", "Ashfire Vulnerability",
                "目盲且额外承受 50% 火焰伤害，持续 3 轮。",
                "Blinded and 50% vulnerable to Fire for 3 rounds.",
                ICONS["dragon_storm"],
                comps=[dsl.energy_vulnerability("Fire")],
            )
            b_ready = make_clean_buff(ctx, it, "ash_self%d" % stage, "龙息积蓄", "Ashfire Breath",
                                      "释放灰烬龙息风暴。", "Cast Ashfire Breath.", ICONS["dragon_storm"], flags="HiddenInUi")
            ab, res = make_self_active(
                ctx, it, stage, "ash_storm", "灰烬龙息风暴", "Ashfire Dragon Storm",
                "每场战斗可用 1 次（迅捷动作，不伤友军）：以 30 尺锥形喷吐炙热灰烬（固定 CL 20 / 反射 DC 32），"
                "造成 15d6 无视免疫火焰伤害并附加目盲与 50% 火焰易伤 3 轮。",
                "Once per combat (Swift, party-friendly): 30ft cone 15d6 irresistible Fire, blind & 50% Fire vulnerability (CL 20 / DC 32).",
                ICONS["dragon_storm"], "Swift", 1, b_ready, 1,
            )
            extra_res.append(res)
            extra_abils.append(ab)
            reg("ash_dragon_storm", abil=ab, per_combat_res=res, vuln_buff=vuln_b,
                blind_buff=dsl.guid_by_path("Spells/Level2/BlindnessBuff.jbp"), cl=20, dc=32)

        # #10 麒麟软剑
        elif tag == "kirin_chill":
            b = make_clean_buff(
                ctx, it, "kirin_chill%d" % stage, "麒麟冰缓", "Kirin Chill",
                "移动速度减半且反射豁免 -2，持续 2 轮。",
                "Movement speed halved and Reflex saves -2 for 2 rounds.",
                ICONS["kirin_chill"],
                comps=[dsl.stat("SaveReflex", -2)],
            )
            reg("kirin_chill", buff=b, rounds=2)
        elif tag == "kirin_cold_2d6_4d6":
            reg("kirin_cold_strike", base_dice=2, surge_dice=4)
        elif tag == "kirin_cold_2d6_6d6":
            reg("kirin_cold_strike", base_dice=2, surge_dice=6)
        elif tag == "kirin_ice_prison_burst":
            b_pen = make_clean_buff(
                ctx, it, "kirin_pen%d" % stage, "寒狱冻僵", "Ice Prison Frostbite",
                "全防御等级与全属性 -2，持续 2 轮。",
                "-2 AC and -2 to all ability scores for 2 rounds.",
                ICONS["brittle"],
                comps=[dsl.stat("AC", -2), dsl.stat("Strength", -2), dsl.stat("Dexterity", -2),
                       dsl.stat("Constitution", -2), dsl.stat("Intelligence", -2),
                       dsl.stat("Wisdom", -2), dsl.stat("Charisma", -2)],
            )
            b_cd = make_clean_buff(ctx, it, "kirin_cd%d" % stage, "冰狱震爆冷却", "Ice Burst Cooldown",
                                   "本场战斗已触发冰狱震爆。", "Triggered this combat.", ICONS["brittle"], flags="HiddenInUi")
            reg("kirin_ice_prison_burst", pen_buff=b_pen, cd_buff=b_cd,
                para_buff=dsl.guid_by_path("Root/SystemMechanics/Conditions/StunnedBuff.jbp"), dc=32)

        # #11 摄魂者
        elif tag == "soul_neg_1d4":
            reg("hit_neg_dice", dice=1, sides=4)
        elif tag == "soul_shield_drain":
            reg("soul_shield_drain", per_hit=(stage >= 4), heal_dice=3 if stage >= 4 else 0)
        elif tag in ("soul_neg_level_3", "soul_neg_level_5"):
            max_r = 3 if tag == "soul_neg_level_3" else 5
            b = stack_stat_buff(
                "soul_neg", "临时负向等级", "Temporary Negative Level",
                "攻击检定与全豁免每层 -1、最大生命值每层 -5（最多 %d 层），持续 5 轮。" % max_r,
                "-1 attack/saves and -5 max HP per stack.",
                "soul_neg", [("AdditionalAttackBonus", -1), ("SaveFortitude", -1), ("SaveReflex", -1),
                             ("SaveWill", -1), ("HitPoints", -5)], max_ranks=max_r,
            )
            reg("soul_neg_level", buff=b, max_ranks=max_r, rounds=5)
        elif tag == "soul_steal_shield_4d6":
            reg("soul_steal_shield", dice=4)

        # #12 复仇之刃
        elif tag == "nemesis_ally_mark":
            reg("nemesis_ally_mark")
        elif tag in ("nemesis_fury_4", "nemesis_fury_5"):
            max_r = 4 if tag == "nemesis_fury_4" else 5
            b = make_clean_buff(
                ctx, it, "nem_fury%d" % stage, "复仇怒火", "Nemesis Fury",
                "因受击积蓄复仇雷电怒火（最多 %d 层）：提供攻击检定加成与额外破免电伤，持续 4 轮。" % max_r,
                "Grants attack bonus and extra electricity damage per stack.",
                ICONS["nemesis_fury"],
                comps=[dsl.buff_rank_config(1),
                       dsl.context_stat("AdditionalAttackBonus", 1, "Competence")],
                stacking="Stack", ranks=max_r,
            )
            reg("nemesis_fury", buff=b, max_ranks=max_r, rounds=4,
                d4_per_stack=(1 if max_r == 4 else 0),
                flat_max=(max_r == 5),
                retaliate_arc=(stage >= 4),
                finish_stun=(stage >= 5),
                stun_buff=dsl.guid_by_path("Root/SystemMechanics/Conditions/StunnedBuff.jbp"))

        # #13 平衡利刃
        elif tag == "balance_dispel_18":
            reg("balance_dispel", cl=18, count=1, only_crit=False)
        elif tag == "balance_unbalance_1":
            b = make_clean_buff(
                ctx, it, "bal_brand%d" % stage, "失衡烙印", "Brand of Imbalance",
                "全豁免检定 -1，持续 2 轮。", "-1 to all saving throws for 2 rounds.",
                ICONS["chaos_unbalance"],
                comps=[dsl.stat("SaveFortitude", -1), dsl.stat("SaveReflex", -1), dsl.stat("SaveWill", -1)],
            )
            reg("apply_buff_on_hit", buff=b, rounds=2)
        elif tag == "balance_crit_dispel_23":
            reg("balance_dispel", cl=23, count=2, only_crit=True)
        elif tag == "balance_crit_steal_28":
            reg("balance_dispel", cl=28, count=2, only_crit=True, clone=True)

        # #14 阿拉克尼宝剑
        elif tag == "arachne_silk_2":
            b = make_clean_buff(
                ctx, it, "arach_silk%d" % stage, "蛛毒丝络", "Venomous Webbing",
                "敏捷 -%d%s，持续 3 轮。" % (4 if stage >= 3 else 2, "、闪避 AC -2" if stage >= 3 else ""),
                "Dexterity reduced by spider silk.",
                ICONS["web"],
                comps=[dsl.stat("Dexterity", -4 if stage >= 3 else -2), dsl.stat("Speed", -10)]
                + ([dsl.stat("AC", -2, "Dodge")] if stage >= 3 else []),
            )
            reg("apply_buff_on_hit", buff=b, rounds=3)
        elif tag == "arachne_debuff_atk_2":
            reg("arachne_debuff_atk_2")
        elif tag == "arachne_web_swift":
            b_ent = dsl.guid_by_path("Root/SystemMechanics/Conditions/EntangledBuff.jbp")
            b_self = make_clean_buff(ctx, it, "web_cast%d" % stage, "发射黏网", "Web Shot",
                                     "向目标发射高粘性蛛网。", "Shoot sticky web.", ICONS["web"], flags="HiddenInUi")
            ab = json.loads(json.dumps(ctx.load_native("Web")))
            res_bp = ctx.build_resource(it, 3, tag="res_web_T%d" % stage)
            ctx.write_bp(res_bp)
            ab["AssetId"] = ctx.guid_for(slug, "abil_web_T%d" % stage)
            ab["Data"]["name"] = "%s_StickyWeb_T%d" % (slug, stage)
            ab["Data"]["ActionType"] = "Swift"
            ab["Data"]["m_Icon"] = dsl.icon(ICONS["web"])
            ab["Data"]["Components"] = [
                c for c in ab["Data"].get("Components", [])
                if "AbilityResourceLogic" not in c.get("$type", "") and "ContextSetAbilityParams" not in c.get("$type", "")
            ] + [
                dsl.resource_logic(res_bp["AssetId"], 1),
                dsl.comp("ContextSetAbilityParams", Add10ToDC=False, CasterLevel=dsl._val(15),
                         Concentration=dsl._val(-1), SpellLevel=dsl._val(-1), DC=dsl._val(26)),
            ]
            ctx.add_loc(slug, "web%d.name" % stage, "黏网束缚", "Sticky Web")
            ctx.add_loc(slug, "web%d.desc" % stage,
                        "装备主动（迅捷动作，固定 DC 26）：向目标点发射高粘性黏网纠缠敌人，即使部分豁免失敏亦持续 2 轮；每次休息 3 次，同时本剑确认重击时自动对目标触发。",
                        "Swift Action (DC 26): fire sticky webbing at area; also triggers automatically on critical hits.")
            ab["Data"]["m_DisplayName"] = ctx.loc_ref(ctx.loc_key(slug, "web%d.name" % stage), "", "")
            ab["Data"]["m_Description"] = ctx.loc_ref(ctx.loc_key(slug, "web%d.desc" % stage), "", "")
            ctx.write_bp(ab)
            extra_res.append(res_bp["AssetId"])
            extra_abils.append(ab["AssetId"])
            reg("arachne_crit_web", entangle=b_ent, dc=26)
        elif tag == "arachne_crit_slow_28":
            reg("arachne_crit_slow_28", slow_buff=dsl.guid_by_path("Spells/Level3/SlowBuff.jbp"), dc=28)
        elif tag == "arachne_crit_paralyze":
            reg("arachne_crit_paralyze",
                para_buff=dsl.guid_by_path("Root/SystemMechanics/Conditions/StunnedBuff.jbp"),
                stag_buff=dsl.guid_by_path("Buffs/Staggered.jbp"))

        # #15 束缚之刃
        elif tag == "binding_anchor_slow5":
            b = make_clean_buff(ctx, it, "bind_slow%d" % stage, "空间锚定", "Spatial Tether",
                                "移动速度降低 5 尺，持续 2 轮。", "Movement speed -5 ft for 2 rounds.",
                                ICONS["web"], comps=[dsl.stat("Speed", -5)])
            reg("apply_buff_on_hit", buff=b, rounds=2)
        elif tag == "binding_shackle_anchor":
            anchor = dsl.guid_by_path("Spells/DLC4NewSpells/DimensionalAnchorBuff.jbp")
            b_sh = make_clean_buff(ctx, it, "bind_shackle%d" % stage, "异界锁链", "Dimensional Shackle",
                                   "偏斜与闪避防御等级 -2，持续 2 轮。", "-2 AC for 2 rounds.",
                                   ICONS["chain_arc"], comps=[dsl.stat("AC", -2)])
            reg("binding_shackle", anchor=anchor, shackle=b_sh, rounds=2)
        elif tag == "binding_first_3d6_force":
            reg("binding_first_force", dice=3)
        elif tag == "binding_team_res_2d6":
            b = make_clean_buff(ctx, it, "bind_res%d" % stage, "锁链共鸣", "Bound Resonance",
                                "下一次承受任何我方队友攻击时额外引爆 2d6 力场伤。",
                                "Takes +2d6 bonus Force damage from the next ally attack.",
                                ICONS["chain_arc"])
            reg("binding_team_res_2d6", buff=b, dice=2)

        # #16 惠索朋之剑
        elif tag == "whistle_regen_half":
            reg("whistle_regen_half")
        elif tag == "whistle_fort_ac_drain":
            b = stack_stat_buff(
                "whistle_drain", "骨蚀虚弱", "Bone-Rot Erosion",
                "每次跳伤剥除 1 点强韧豁免与 2 点天生护甲（最多叠加 2 层共 -2 强韧 / -4 AC）。",
                "-1 Fortitude and -2 AC per stack (up to 2 stacks).",
                "whistle_bleed", [("SaveFortitude", -1), ("AC", -2)], max_ranks=2,
            )
            reg("whistle_fort_ac_drain", buff=b, rounds=4, max_ranks=2)
        elif tag == "whistle_crit_detonate":
            reg("whistle_crit_detonate", dice_per_round=5)

        # #17 恶狼之剑
        elif tag == "wolf_flank_atk_1":
            reg("wolf_flank", bonus_atk=1, tear_ac=0, first_dice=0, team_dice=0, trip=False, crit_bite=False)
        elif tag == "wolf_flank_first_2d6":
            reg("wolf_flank_first", dice=2)
        elif tag == "wolf_flank_first_4d6":
            reg("wolf_flank_first", dice=4)
        elif tag == "wolf_flank_3":
            b = make_clean_buff(ctx, it, "wolf_tear%d" % stage, "狼群撕扯", "Pack Tear",
                                "防御等级 -4，持续 2 轮。", "AC -4 for 2 rounds.",
                                ICONS["griffin_sunder"], comps=[dsl.stat("AC", -4)])
            reg("wolf_flank", bonus_atk=2, tear_ac=4, tear_buff=b, trip=True, rounds=2)
        elif tag == "wolf_flank_5":
            reg("wolf_flank_5", team_dice=2, crit_bite=True)

        # #18 悲歌法杖
        elif tag in ("dirge_hymn_t1", "dirge_hymn_t2", "dirge_hymn_t4", "dirge_hymn_t5"):
            save_b = 1 if tag == "dirge_hymn_t1" else (2 if tag == "dirge_hymn_t2" else 3)
            temp_hp = 0 if tag == "dirge_hymn_t1" else (5 if tag == "dirge_hymn_t2" else 15)
            enemy_save_pen = -2 if tag in ("dirge_hymn_t4", "dirge_hymn_t5") else 0
            ally_b = make_clean_buff(
                ctx, it, "dirge_ally%d" % stage, "战地圣咏", "Battlefield Dirge",
                "全豁免获得 +%d 崇圣加值%s。" % (save_b, "与 %d 点临时生命" % temp_hp if temp_hp else ""),
                "+%d sacred bonus to all saves." % save_b,
                ICONS["sacred_1"],
                comps=[dsl.stat("SaveFortitude", save_b, "Sacred"),
                       dsl.stat("SaveReflex", save_b, "Sacred"),
                       dsl.stat("SaveWill", save_b, "Sacred")],
            )
            enemy_b = make_clean_buff(
                ctx, it, "dirge_enm%d" % stage, "悲歌震慑", "Dirge Dread",
                "攻击检定 -1%s。" % ("、全豁免 -2" if enemy_save_pen else ""),
                "Attack -1.",
                ICONS["griffin_sunder"],
                comps=[dsl.stat("AdditionalAttackBonus", -1)] + (
                    [dsl.stat("SaveFortitude", -2), dsl.stat("SaveReflex", -2), dsl.stat("SaveWill", -2)]
                    if enemy_save_pen else []
                ),
            )
            reg("dirge_hymn", ally_buff=ally_b, enemy_buff=enemy_b, temp_hp=temp_hp, rounds=3, radius=30)
        elif tag == "dirge_guard_t3":
            reg("dirge_guard_t3", max_per_combat=3, shield=15, radius=30)

        # #19 水晶玫瑰法杖
        elif tag in ("rose_res_t1", "rose_res_t3"):
            high = (tag == "rose_res_t3")
            b = make_clean_buff(
                ctx, it, "rose_stack%d" % stage, "玫瑰共鸣", "Crystal Rose Resonance",
                "下一次攻击或控制法术获得 %s。" % ("+6 法穿或免费强效" if high else "+1 法穿与 +1 DC"),
                "Empowers your next spell cast.",
                ICONS["rose_res"], stacking="Stack", ranks=3,
            )
            reg("rose_resonance", buff=b, high=high, thorn_dice=4 if high else 0)
        elif tag == "rose_death_ward_t5":
            b_cd = make_clean_buff(ctx, it, "rose_cd%d" % stage, "玫瑰绝壁冷却", "Rose Ward Cooldown",
                                   "本场战斗玫瑰绝壁保命已触发。", "Triggered this combat.", ICONS["rose_res"], flags="HiddenInUi")
            reg("rose_death_ward", cd_buff=b_cd, radius=15, thorn_dice=10)

        # #20 雷鸣法杖
        elif tag == "thunder_dual_stack":
            reg("thunder_dual_stack", cl=tier.get("dcl", {}).get(SONIC, 0),
                dice=tier.get("die", {}).get(ELEC, 0))
        elif tag == "thunder_pierce_res":
            reg("element_pierce_res", element="Electricity", ignore_res=True, ignore_imm=False)
        elif tag == "thunder_arc_bounce":
            reg("thunder_arc_bounce", dice=4)

        # #21 鄂加斯的意愿
        elif tag in ("urgash_scorch_10", "urgash_scorch_vuln25"):
            vuln25 = (tag == "urgash_scorch_vuln25")
            b = make_clean_buff(
                ctx, it, "urgash_scorch%d" % stage, "恶魔焦痕", "Abyssal Scorch",
                "火焰抗性降低 10 点" + ("，且额外承受 25% 火焰伤害。" if vuln25 else "。"),
                "Fire resistance -10.",
                ICONS["scorch"],
            )
            reg("urgash_scorch", buff=b, rounds=3, vuln=1.25 if vuln25 else 1.0)
        elif tag == "urgash_fire_meta_cost":
            reg("urgash_fire_meta_cost")
        elif tag == "urgash_fire_pierce_res":
            reg("element_pierce_res", element="Fire", ignore_res=True, ignore_imm=False)

        # #22 潮汐法杖
        elif tag == "tides_pierce_cold_50":
            reg("element_pierce_res", element="Cold", ignore_res=True, ignore_imm=False, imm_half=True)
        elif tag == "tides_pierce_cold_100":
            reg("element_pierce_res", element="Cold", ignore_res=True, ignore_imm=True)
        elif tag == "tides_ice_brittle":
            b = make_clean_buff(
                ctx, it, "tides_brittle%d" % stage, "冰脆破甲", "Brittle Ice",
                "防御等级 -3，持续 2 轮。", "AC -3 for 2 rounds.",
                ICONS["brittle"], comps=[dsl.stat("AC", -3)],
            )
            reg("apply_buff_on_cold_spell", buff=b, rounds=2)

        # #23 拔都的图腾
        elif tag == "batu_sonic_pierce":
            reg("element_pierce_res", element="Sonic", ignore_res=True, ignore_imm=True)
        elif tag == "batu_shockwave":
            b = make_clean_buff(
                ctx, it, "batu_shock%d" % stage, "震波碎防", "Sonic Shatter",
                "强韧豁免 -2、专注检定 -6，持续 2 轮。", "Fortitude saves -2 and Concentration -6.",
                ICONS["nemesis_fury"],
                comps=[dsl.stat("SaveFortitude", -2),
                       dsl.comp("ConcentrationBonus", CheckFact=False, Value=_simple(-6), m_RequiredFact=None, m_Flags=0)],
            )
            reg("apply_buff_on_sonic_spell", buff=b, rounds=2)
        elif tag == "batu_sonic_stun_50":
            stun = dsl.guid_by_path("Root/SystemMechanics/Conditions/StunnedBuff.jbp")
            unbal = make_clean_buff(
                ctx, it, "batu_unbal%d" % stage, "声波失衡", "Sonic Imbalance",
                "陷入混乱失衡：防御等级 -4，持续 1 轮。", "AC -4 for 1 round.",
                ICONS["chaos_unbalance"], comps=[dsl.stat("AC", -4)],
            )
            reg("batu_sonic_stun_50", threshold=50, stun_buff=stun, fallback_buff=unbal)

        # #24 冥界手杖
        elif tag == "nether_ray_no_save_2":
            b = make_clean_buff(
                ctx, it, "nether_weak%d" % stage, "冥界衰弱", "Netherworld Enfeeblement",
                "力量与敏捷承受 2 点无豁免惩罚，持续 3 轮。", "-2 Strength and Dexterity (no save).",
                ICONS["soul_neg"],
                comps=[dsl.stat("Strength", -2), dsl.stat("Dexterity", -2)],
            )
            reg("nether_ray_no_save", ray_guid=dsl.ref("RayOfEnfeeblement"), buff=b, rounds=3)

        # #25 桑德罗法杖
        elif tag == "sandro_vamp_shield":
            reg("sandro_vamp_shield", vamp_guid=dsl.ref("VampiricTouch"), necro_shield_pct=(25 if stage >= 4 else 0))

        # #26 灵魂掠夺法杖
        elif tag == "soulreaver_shock":
            b = make_clean_buff(
                ctx, it, "sr_shock%d" % stage, "灵魂震撼", "Soul Shock",
                "防御等级与全豁免 -2，持续 2 轮。", "AC and all saves -2 for 2 rounds.",
                ICONS["soul_shock"],
                comps=[dsl.stat("AC", -2), dsl.stat("SaveFortitude", -2), dsl.stat("SaveReflex", -2), dsl.stat("SaveWill", -2)],
            )
            reg("soulreaver_shock", buff=b, rounds=2)
        elif tag in ("soul_slot_refund_4", "soul_slot_refund_6", "spell_slot_refund"):
            max_lvl = 4 if tag == "soul_slot_refund_4" else (6 if tag == "soul_slot_refund_6" else 10)
            max_slots = 2 if tag == "soul_slot_refund_4" else (3 if tag == "soul_slot_refund_6" else 99)
            reg("soul_slot_refund", max_level=max_lvl, max_combat_refunds=max_slots)

        # #28 无名法杖
        elif tag == "nameless_illusion_backlash":
            reg("nameless_illusion_backlash", dice=4)
        elif tag == "nameless_dispel_dyn_dc":
            reg("nameless_dispel_dyn_dc")

        # #29 净化法杖
        elif tag == "cleansing_break_wide":
            # C# 实时提高 BreakEnchantment 的 CL 到 18/22/25
            cl_v = {3: 18, 4: 22, 5: 25}.get(stage, 18)
            reg("cleansing_break_cl", cl=cl_v)
        elif tag == "cleansing_aura_sr":
            reg("cleansing_aura_sr")

        # #30 萨-艾格里忒法杖
        elif tag == "sar_double_duration":
            reg("sar_double_duration")
        elif tag == "sar_team_shield_15":
            reg("sar_team_shield_15", amount=15, radius=30)

        # #32 湮灭法杖
        elif tag == "oblivion_fail_ac_2":
            b = make_clean_buff(
                ctx, it, "ob_fail%d" % stage, "魔网余震", "Arcane Fracture",
                "天生护甲 -2，持续 3 轮。", "Natural armor -2 for 3 rounds.",
                ICONS["cleaver_shatter"], comps=[dsl.stat("AC", -2)],
            )
            reg("oblivion_fail_ac_2", buff=b, rounds=3)

        # #33 泰坦三叉戟
        elif tag == "titan_lightning_2d6_bounce":
            reg("titan_lightning_2d6_bounce", dice=2)

        # #34 桑德罗的斗篷
        elif tag == "sandro_cloak_undead_mind":
            reg("sandro_cloak_undead_mind", mind_pen=4)
        elif tag == "sandro_cloak_drain":
            reg("sandro_cloak_drain", mult=4)

        # #35 矮人弩
        elif tag == "dwarven_ignore_armor_5":
            reg("dwarven_ignore_armor_5", ignore_ac=5)
        elif tag == "dwarven_touch_sniper":
            b = make_clean_buff(ctx, it, "dw_touch%d" % stage, "破甲狙击", "Armor-Piercing Sniper",
                                "以《矮人弩》进行的远程攻击完全按目标接触防御等级结算。",
                                "Crossbow attacks resolve against Touch AC.",
                                ICONS["touch_mode"])
            ab, res = make_self_active(
                ctx, it, stage, "dw_sniper", "破甲狙击", "Armor-Piercing Sniper",
                "每场战斗可用 1 次（迅捷动作，持续 2 轮）：《矮人弩》射击完全按接触防御等级结算。",
                "Once per combat (Swift, 2 rounds): resolve attacks against Touch AC.",
                ICONS["touch_mode"], "Swift", 1, b, 2,
            )
            extra_res.append(res)
            extra_abils.append(ab)
            reg("touch_attack_buff", buff=b, per_combat_res=res, rounds=2)

        # #36 暗影斧头
        elif tag == "shadow_axe_crit_invis_touch":
            invis = dsl.guid_by_path("Spells/Level4/InvisibilityGreaterBuff.jbp")
            b_t = make_clean_buff(ctx, it, "sh_touch%d" % stage, "暗影虚实斩", "Shadow Touch Strike",
                                  "下一次《暗影斧头》近战攻击直接按目标接触防御等级结算。",
                                  "Your next attack resolves against Touch AC.",
                                  ICONS["touch_mode"])
            reg("shadow_axe_crit_invis_touch", invis_buff=invis, touch_buff=b_t)

        # #37 天界法杖
        elif tag == "celestial_save_ally":
            b_cd = make_clean_buff(ctx, it, "cel_cd%d" % stage, "神佑救主已激发", "Celestial Rescue Cooldown",
                                   "本场战斗已触发神佑救主。", "Triggered this combat.", ICONS["celestial"], flags="HiddenInUi")
            reg("celestial_save_ally", cd_buff=b_cd, radius=30, heal_pct=50)

        # #27 龙骨法杖 召唤物光环与法术豁免
        elif tag == "dragonbone_spell_save_2":
            reg("spell_save_bonus", bonus=2, descriptor="Insight")
        elif tag in ("summon_aura_1", "summon_aura_3", "summon_aura_4", "summon_max_3"):
            if tag == "summon_max_3":
                reg("summon_max_3", max_casts=3)
            else:
                bonus_val = 4 if tag == "summon_aura_3" else (6 if tag == "summon_aura_4" else 1)
                dr_val = 10 if tag == "summon_aura_4" else 0
                reg("summon_aura_buff", bonus=bonus_val, str_con=(4 if stage >= 3 else 0),
                    dr=dr_val, cold_iron=(stage >= 3))

        # Phase 3 死灵 14 件运行期机制
        elif tag == "cast_no_interrupt":
            reg("cast_no_interrupt")
        elif tag == "unrepentant_necro_die_profane_2":
            reg("school_die_bonus", school="Necromancy", bonus=2)
        elif tag == "amulet_necro_summon_undead":
            reg("undead_summon_aura", hp_base=30, hp_per_lv=2, bonus=4, descriptor="Profane")
        elif tag == "neg_energy_absorb_50":
            reg("neg_energy_absorb", pct=50)
        elif tag == "blood_scarf_temp_hp_20":
            reg("necro_melee_temp_hp_pct", pct=20)
        elif tag == "bone_spaulders_thorns":
            b = make_clean_buff(
                ctx, it, "bone_fort%d" % stage, "白骨反刺破甲", "Bone Riposte Fracture",
                "强韧豁免 -2，持续 2 轮。", "Fortitude saves -2 for 2 rounds.",
                ICONS["whistle_bleed"], comps=[dsl.stat("SaveFortitude", -2)],
            )
            reg("melee_thorns_unholy", dice=4, debuff=b, rounds=2)
        elif tag == "cloak_darkness_flatfooted":
            reg("attack_target_flatfooted_conceal", conceal_pct=25)


# Registry of tags exclusively handled via EventBus auxiliary mechanics
MECHANIC_TAGS = {
    "breath_of_life_rescue", "crit_smiting_dispel_25", "active_smiting_2", "crit_smiting_phys_2",
    "griffin_mark", "griffin_counter", "griffin_aoo_touch_trip",
    "iron_feather_stun", "iron_feather_downgrade", "iron_feather_parry", "iron_feather_reflect_lethal",
    "flawless_opening_2", "flawless_opening_3", "seeing_gap_touch_1", "seeing_gap_touch_2", "weakness_sense",
    "cleaver_shatter_6", "cleaver_shatter_8", "cleaver_combo", "cleaver_frenzy_2",
    "assassin_pierce_imm", "assassin_force_3d6", "assassin_force_5d6", "assassin_auto_crit_opener",
    "chaos_1d4", "chaos_unbalance", "chaos_crit_hammer_steal",
    "pirate_opening_1d6", "pirate_r1_atk_3", "pirate_haste_strip_2", "pirate_r1_extra_atk", "pirate_crit_team_buff",
    "flame_mark_3", "flame_crit_kill_fireball", "flame_pierce_res_vuln25", "flame_imm_ignore_vuln25",
    "flame_first_hit_4d6", "flame_ash_storm_1",
    "kirin_chill", "kirin_cold_2d6_4d6", "kirin_cold_2d6_6d6", "kirin_ice_prison_burst",
    "soul_neg_1d4", "soul_shield_drain", "soul_neg_level_3", "soul_neg_level_5", "soul_steal_shield_4d6",
    "nemesis_ally_mark", "nemesis_fury_4", "nemesis_fury_5",
    "balance_dispel_18", "balance_unbalance_1", "balance_crit_dispel_23", "balance_crit_steal_28",
    "arachne_silk_2", "arachne_debuff_atk_2", "arachne_web_swift", "arachne_crit_slow_28", "arachne_crit_paralyze",
    "binding_anchor_slow5", "binding_shackle_anchor", "binding_first_3d6_force", "binding_team_res_2d6",
    "whistle_regen_half", "whistle_fort_ac_drain", "whistle_crit_detonate",
    "wolf_flank_atk_1", "wolf_flank_first_2d6", "wolf_flank_first_4d6", "wolf_flank_3", "wolf_flank_5",
    "dirge_hymn_t1", "dirge_hymn_t2", "dirge_guard_t3", "dirge_hymn_t4", "dirge_hymn_t5",
    "rose_res_t1", "rose_res_t3", "rose_death_ward_t5",
    "thunder_dual_stack", "thunder_pierce_res", "thunder_arc_bounce",
    "urgash_scorch_10", "urgash_fire_meta_cost", "urgash_fire_pierce_res", "urgash_scorch_vuln25",
    "tides_pierce_cold_50", "tides_pierce_cold_100", "tides_ice_brittle",
    "batu_sonic_pierce", "batu_shockwave", "batu_sonic_stun_50",
    "nether_ray_no_save_2", "sandro_vamp_shield",
    "soulreaver_shock", "soul_slot_refund_4", "soul_slot_refund_6", "spell_slot_refund",
    "nameless_illusion_backlash", "nameless_dispel_dyn_dc",
    "cleansing_break_wide", "cleansing_aura_sr",
    "sar_double_duration", "sar_team_shield_15",
    "oblivion_fail_ac_2",
    "titan_lightning_2d6_bounce",
    "sandro_cloak_undead_mind", "sandro_cloak_drain",
    "dwarven_ignore_armor_5", "dwarven_touch_sniper",
    "shadow_axe_crit_invis_touch",
    "celestial_save_ally",
    "dragonbone_spell_save_2",
    "summon_aura_1", "summon_aura_3", "summon_aura_4", "summon_max_3",
    "cast_no_interrupt", "unrepentant_necro_die_profane_2", "amulet_necro_summon_undead",
    "neg_energy_absorb_50", "blood_scarf_temp_hp_20", "bone_spaulders_thorns", "cloak_darkness_flatfooted",
}


def build(it, stage, tier, weapon_guid, ctx):
    """Return (components, implemented_tags, blocked[(tag, reason)], mechanics_out, extra_res, extra_abils)."""
    tags = list(tier.get("special") or [])
    comps, done, blocked = [], [], []
    mechanics_out, extra_res, extra_abils = [], [], []
    built = set()

    def hit(actions, **flags):
        comps.append(weapon_trigger(weapon_guid, actions, **flags))

    # 1. Batch-build all metamagic rods on this tier so keep_charges holder is unique
    rod_tags = [t for t in tags if t in rods.TAGS]
    if rod_tags:
        r_comps, _r_res = rods.build_tier(ctx, it, stage, rod_tags)
        comps.extend(r_comps)
        done.extend(rod_tags)

    # 2. EventBus auxiliary buffs/abilities/mechanics
    mech_tags = [t for t in tags if t in MECHANIC_TAGS]
    if mech_tags:
        _build_aux_buffs_and_mechanics(ctx, it, stage, tier, weapon_guid, mech_tags,
                                       mechanics_out, extra_res, extra_abils)
        done.extend(mech_tags)

    # 3. Remaining native blueprint components
    for tag in tags:
        if tag in rod_tags or tag in MECHANIC_TAGS:
            continue
        if tag in WEAPON_SCOPE:
            if tag == "crit_range_plus_one":
                comps.append(dsl.weapon_crit_edge_stackable(1))
            done.append(tag)
            continue
        if tag.startswith("oblivion_"):
            continue
        try:
            if tag == "reroll_sr":
                comps.append(dsl.reroll_sr_take_best())
                done.append(tag)
            elif tag == "dex_damage_scimitar":
                comps.append(dsl.weapon_type_damage_dex("Scimitar"))
                done.append(tag)
            elif tag == "evasion":
                comps.append(dsl.evasion())
                done.append(tag)
            elif tag == "ascendant_element_electricity":
                comps.append(dsl.ascendant_element("Electricity"))
                done.append(tag)
            elif tag == "ascendant_element_fire":
                comps.append(dsl.ascendant_element("Fire"))
                done.append(tag)
            elif tag == "ascendant_element_cold":
                comps.append(dsl.ascendant_element("Cold"))
                done.append(tag)
            elif tag == "sweep" or tag.startswith("holy_sweep_"):
                if tag.startswith("holy_sweep_"):
                    dice = int(tag.split("_")[-1].replace("d6", ""))
                    splash_act = damage_action(dice, "Holy")
                else:
                    splash_act = physical_action(1)
                around = dsl.comp(
                    "ContextActionOnRandomTargetsAround",
                    name="$ContextActionOnRandomTargetsAround$",
                    OnEnemies=True,
                    NumberOfTargets=2,
                    Radius={"m_Value": 10.0},
                    Actions={"Actions": [splash_act]},
                )
                hit([around])
                done.append(tag)
            elif tag.startswith("first_hit_"):
                dice = {"first_hit_2d6": 2, "first_hit_4d6_fire": 4, "first_hit_6d6_fire": 6,
                        "first_hit_heal_2d6": 2, "first_hit_heal_4d6": 4}.get(tag)
                if not dice:
                    blocked.append((tag, "无法映射的骰数"))
                    continue
                if "heal" in tag:
                    comps.append(weapon_trigger(weapon_guid, [heal_action(dice)],
                                                OnlyOnFirstHit=True, ActionsOnInitiator=True))
                else:
                    comps.append(weapon_trigger(weapon_guid, [damage_action(dice, "Fire" if "fire" in tag else "Slashing")],
                                                OnlyOnFirstHit=True))
                done.append(tag)
            elif tag.startswith("charge_"):
                if tag == "charge_extra_attack":
                    done.append(tag)
                    mechanics_out.append(dict(feature=ctx.guid_for(it["slug"], "feature%d" % stage),
                                              weapon=weapon_guid, slug=it["slug"], stage=stage,
                                              kind="charge_extra_attack"))
                    continue
                dice = 2 if "_2d6_" in tag else 4
                elem = "Cold" if "cold" in tag else ("Force" if "force" in tag else "Slashing")
                comps.append(weapon_trigger(weapon_guid, [damage_action(dice, elem)], OnCharge=True))
                done.append(tag)
            elif tag.startswith("sneak_extra_"):
                dice = 2 if "2d6" in tag else 4
                comps.append(weapon_trigger(weapon_guid, [damage_action(dice, "Slashing")], OnlySneakAttack=True))
                done.append(tag)
            elif tag in ("crit_dispel_15", "crit_dispel_20"):
                comps.append(weapon_trigger(weapon_guid, [dsl.dispel_action(count=1, bonus=0, only_enemy_buffs=True)],
                                            CriticalHit=True))
                done.append(tag)
            elif tag == "crit_slow":
                slow = dsl.ref("SlowBuff")
                comps.append(weapon_trigger(weapon_guid, [apply_buff_action(slow, rounds=5)], CriticalHit=True))
                done.append(tag)
            elif tag == "break_defect":
                mark = break_defect(ctx, it, stage, weapon_guid, ctx.guid_for(it["slug"], "feature%d" % stage))
                if mark:
                    comps.append(weapon_trigger(weapon_guid, [apply_buff_action(mark, rounds=3)], OnlyOnFirstHit=True))
                    done.append(tag)
                else:
                    blocked.append((tag, "缺 LeadingStrike 供体"))
            elif tag == "evil_target_bonus":
                comps.append(evil_damage(2))
                done.append(tag)
            elif tag.startswith("bleed_"):
                dice = int(tag.split("_")[1].replace("d6", ""))
                g = bleed_buff(ctx, it, stage, dice, weapon_guid)
                if g:
                    comps.append(weapon_trigger(weapon_guid, [apply_buff_action(g, rounds=10)]))
                    done.append(tag)
                else:
                    blocked.append((tag, "缺 Bleed2d6Buff 供体"))
            elif tag == "element_toggle_electric":
                ability = element_toggle(ctx, it, stage)
                if ability:
                    comps.append(dsl.add_facts(ability))
                    done.append(tag)
                else:
                    blocked.append((tag, "缺 StormlordsResolve 供体"))
            elif tag in ("kill_fast_healing", "kill_fast_healing_8"):
                fh = 8 if tag == "kill_fast_healing_8" else 5
                g = make_clean_buff(
                    ctx, it, "fh%d" % stage, "摄魂再生", "Souldrinker Regeneration",
                    "每轮恢复 %d 点生命值，持续 3 轮。" % fh,
                    "Grants fast healing %d for 3 rounds." % fh,
                    ICONS["soul_fh"],
                    comps=[dsl.fast_healing(fh)],
                )
                comps.append(weapon_trigger(weapon_guid, [apply_buff_action(g, rounds=3, to_caster=True)],
                                            ReduceHPToZero=True, OnlyHit=True, ActionsOnInitiator=True))
                done.append(tag)
            elif tag in ("kill_bonus_2", "kill_bonus_4", "kill_energy_2d6", "kill_energy_4d6"):
                if "killbuff" in built:
                    done.append(tag)
                    continue
                attack = 4 if ("kill_bonus_4" in tags or stage >= 4) else 2
                energy = 4 if "kill_energy_4d6" in tags else (2 if "kill_energy_2d6" in tags else 0)
                g = kill_bonus_buff(ctx, it, stage, attack, energy, weapon_guid)
                if g:
                    comps.append(weapon_trigger(weapon_guid, [apply_buff_action(g, rounds=3, to_caster=True)],
                                                ReduceHPToZero=True, OnlyHit=True, ActionsOnInitiator=True))
                    built.add("killbuff")
                    done.append(tag)
            elif tag == "hit_force_2d6":
                hit([damage_action(2, "Force", ignore_critical=False)])
                done.append(tag)
            elif tag == "hit_force_4d6":
                hit([damage_action(4, "Force", ignore_critical=False)])
                done.append(tag)
            elif tag == "hit_force_1d8":
                hit([damage_action(1, "Force", dice_type="D8", ignore_critical=False)])
                done.append(tag)
            elif tag == "aoo_2d6":
                comps.append(weapon_trigger(weapon_guid, [physical_action(2)], OnAttackOfOpportunity=True))
                done.append(tag)
            elif tag == "aoo_4d6":
                comps.append(weapon_trigger(weapon_guid, [physical_action(4)], OnAttackOfOpportunity=True))
                done.append(tag)
            elif tag == "aoo_2d6_force":
                comps.append(weapon_trigger(weapon_guid, [damage_action(2, "Force")], OnAttackOfOpportunity=True))
                done.append(tag)
            elif tag == "aoo_4d6_force":
                comps.append(weapon_trigger(weapon_guid, [damage_action(4, "Force")], OnAttackOfOpportunity=True))
                done.append(tag)
            elif tag == "aoo_2d6_cold":
                comps.append(weapon_trigger(weapon_guid, [damage_action(2, "Cold")], OnAttackOfOpportunity=True))
                done.append(tag)
            elif tag == "aoo_4d6_cold":
                comps.append(weapon_trigger(weapon_guid, [damage_action(4, "Cold")], OnAttackOfOpportunity=True))
                done.append(tag)
            elif tag == "ally_aura_sacred_1":
                comps.append(ally_aura(
                    ctx, it, "AuraArea_S1", "AuraCarrier_S1", "AuraEffect_S1", 30, ICONS["sacred_1"],
                    "天使联盟灵光（I）", "30 尺内友军防御等级与所有豁免获得 +1 崇圣加值。",
                    [("AC", 1), ("SaveFortitude", 1), ("SaveReflex", 1), ("SaveWill", 1)], "Sacred"))
                done.append(tag)
            elif tag == "ally_aura_sacred_2":
                comps.append(ally_aura(
                    ctx, it, "AuraArea_S2", "AuraCarrier_S2", "AuraEffect_S2", 30, ICONS["sacred_1"],
                    "天使联盟灵光（II）", "30 尺内友军攻击 +1、防御等级与所有豁免 +2（崇圣加值）。",
                    [("AdditionalAttackBonus", 1), ("AC", 2), ("SaveFortitude", 2), ("SaveReflex", 2), ("SaveWill", 2)],
                    "Sacred"))
                done.append(tag)
            elif tag == "ally_aura_sacred_3":
                c_list = [dsl.stat(st, val, "Sacred") for st, val in
                          [("AdditionalAttackBonus", 2), ("AC", 3), ("SaveFortitude", 3), ("SaveReflex", 3), ("SaveWill", 3)]]
                c_list.extend(dsl.fear_immunity_comps())
                aura_c, _ = make_aura_with_comps(
                    ctx, it, "AuraArea_S3", "AuraCarrier_S3", "AuraEffect_S3", 30, ICONS["sacred_3"],
                    "天使联盟灵光（III）", "30 尺内友军攻击 +2、防御等级与全豁免 +3（崇圣），并免疫恐惧效应。", c_list)
                comps.append(aura_c)
                done.append(tag)
            elif tag == "ally_aura_sacred_4":
                c_list = [dsl.stat(st, val, "Sacred") for st, val in
                          [("AdditionalAttackBonus", 3), ("AC", 4), ("SaveFortitude", 4), ("SaveReflex", 4), ("SaveWill", 4)]]
                c_list.extend(dsl.fear_immunity_comps())
                aura_c, _ = make_aura_with_comps(
                    ctx, it, "AuraArea_S4", "AuraCarrier_S4", "AuraEffect_S4", 30, ICONS["sacred_3"],
                    "天使联盟灵光（IV）", "30 尺内友军攻击 +3、防御等级与全豁免 +4（崇圣），并免疫恐惧效应。", c_list)
                comps.append(aura_c)
                done.append(tag)
            elif tag == "ally_aura_sacred_5":
                good_g = dsl.guid_by_path("Weapons/Enchantments/GoodAligned.jbp")
                holy_g = dsl.guid_by_path("Weapons/Enchantments/Holy.jbp")
                c_list = [dsl.stat(st, val, "Sacred") for st, val in
                          [("AdditionalAttackBonus", 3), ("AC", 4), ("SaveFortitude", 4), ("SaveReflex", 4), ("SaveWill", 4)]]
                c_list.append(dsl.stat("Initiative", 5, "UntypedStackable"))
                c_list.extend(dsl.fear_immunity_comps())
                c_list.append(dsl.buff_descriptor_immunity(16 | 64 | 536870912))  # MindAffecting | Compulsion | Death
                c_list.append(dsl.spell_immunity_to_descriptor(16 | 64 | 536870912))
                for slot in ("PrimaryHand", "SecondaryHand"):
                    c_list.append(dsl.comp("BuffEnchantAnyWeapon", Slot=slot, m_EnchantmentBlueprint="!bp_" + good_g))
                    c_list.append(dsl.comp("BuffEnchantAnyWeapon", Slot=slot, m_EnchantmentBlueprint="!bp_" + holy_g))
                aura_c, _ = make_aura_with_comps(
                    ctx, it, "AuraArea_S5", "AuraCarrier_S5", "AuraEffect_S5", 30, ICONS["sacred_3"],
                    "天使联盟圣域灵光",
                    "30 尺内友军攻击 +3、防御等级与全豁免 +4（崇圣），先攻 +5（无类型可叠加），武器视为善良与神圣，并免疫恐惧、即死与心智控制。",
                    c_list)
                comps.append(aura_c)
                done.append(tag)
            elif tag == "ally_aura_cold_20":
                c_list = [dsl.resist_energy("Cold", 20)]
                aura_c, _ = make_aura_with_comps(
                    ctx, it, "AuraArea_Cold20", "AuraCarrier_Cold20", "AuraEffect_Cold20", 15, ICONS["cold_aura"],
                    "潮汐寒壁灵光", "15 尺内友军获得 20 点寒冷抗性。", c_list)
                comps.append(aura_c)
                done.append(tag)
            elif tag == "ally_aura_cleansing_v":
                c_list = dsl.spell_resistance_level(15, div2=True) + [
                    dsl.immunity_energy_drain(),
                    dsl.buff_descriptor_immunity(256 | 16384),  # Poison | Disease
                    dsl.spell_immunity_to_descriptor(256 | 16384),
                ]
                aura_c, _ = make_aura_with_comps(
                    ctx, it, "AuraArea_Clean", "AuraCarrier_Clean", "AuraEffect_Clean", 30, ICONS["cleansing"],
                    "净化守护灵光", "30 尺内友军获得法术抗力 15 + 等级/2，并免疫疾病、毒素与能量吸取。", c_list)
                comps.append(aura_c)
                done.append(tag)
            elif tag == "ally_aura_celestial":
                # Keep frozen GUIDs AuraArea/AuraCarrier/AuraEffect with upgraded Celestial Staff effects + unique icon
                c_list = [dsl.stat(st, 4, "Sacred") for st in ("AC", "SaveFortitude", "SaveReflex", "SaveWill")]
                for el in ("Fire", "Cold", "Electricity", "Acid", "Sonic"):
                    c_list.append(dsl.resist_energy(el, 20))
                c_list.extend(dsl.fear_immunity_comps())
                c_list.append(dsl.buff_descriptor_immunity(64))  # Compulsion (domination)
                c_list.append(dsl.spell_immunity_to_descriptor(64))
                aura_c, _ = make_aura_with_comps(
                    ctx, it, "AuraArea", "AuraCarrier", "AuraEffect", 30, ICONS["celestial"],
                    "天界壁垒灵光",
                    "30 尺内友军获得 +4 崇圣防御等级与所有豁免、全五系元素抗性 20，并免疫恐惧与支配。",
                    c_list)
                comps.append(aura_c)
                done.append(tag)
            elif tag == "ally_aura_morale_1":
                comps.append(ally_aura(
                    ctx, it, "AuraArea_1", "AuraCarrier_1", "AuraEffect_1", 30,
                    "76eef684d45d9dd41bacdc3ecdbec179", "大天使灵光（+1）",
                    "处于 30 尺灵光范围内的友军（含持用者），攻击检定与强韧、反射、意志豁免检定获得 +1 士气加值。",
                    [("AdditionalAttackBonus", 1), ("SaveFortitude", 1), ("SaveReflex", 1), ("SaveWill", 1)],
                    "Morale"))
                done.append(tag)
            elif tag == "ally_aura_morale_2":
                comps.append(ally_aura(
                    ctx, it, "AuraArea_2", "AuraCarrier_2", "AuraEffect_2", 30,
                    "5a1f562104a0ed549a5fcff1321fffbc", "大天使灵光（+2）",
                    "处于 30 尺灵光范围内的友军（含持用者），攻击检定与强韧、反射、意志豁免检定获得 +2 士气加值。",
                    [("AdditionalAttackBonus", 2), ("SaveFortitude", 2), ("SaveReflex", 2), ("SaveWill", 2)],
                    "Morale"))
                done.append(tag)
            elif tag == "ally_aura_ac_saves":
                comps.append(ally_aura(
                    ctx, it, "AuraArea", "AuraCarrier", "AuraEffect", 30, ICONS["celestial"],
                    "天界壁垒灵光", "30 尺内友军防御等级与强韧、反射、意志豁免检定获得 +3 崇圣加值。",
                    [("AC", 3), ("SaveFortitude", 3), ("SaveReflex", 3), ("SaveWill", 3)], "Sacred"))
                done.append(tag)
            elif tag == "first_shot_double_bolt":
                comps.append(dsl.comp("BuffExtraAttackWeaponSpecific", RangeType="Ranged"))
                done.append(tag)
            elif tag == "nameless_dispel_blast":
                # Native AddDispelMagicSuccessTrigger -> Will save (DC overridden dynamically in EquipmentMechanics) + 8d6 Force + Blindness
                blind_g = dsl.guid_by_path("Spells/Level2/BlindnessBuff.jbp")
                blast_act = dsl.comp(
                    "ContextActionSavingThrow",
                    Type="Will",
                    FromBuff=False,
                    HasCustomDC=True,
                    CustomDC=_simple(25),
                    Actions={"Actions": [
                        dsl.comp("ContextActionConditionalSaved",
                                 Succeed={"Actions": [damage_action(4, "Force")]},
                                 Failed={"Actions": [damage_action(8, "Force"), apply_buff_action(blind_g, rounds=2)]}),
                    ]},
                )
                cond_enemy = dsl.comp(
                    "Conditional",
                    Comment="Only on enemies",
                    ConditionsChecker={
                        "Operation": "And",
                        "Conditions": [{"$type": "b0c4370c781db0142b035f14ca13a6a5, ContextConditionIsEnemy",
                                        "name": "$ContextConditionIsEnemy$", "Not": False}],
                    },
                    IfFalse={"Actions": []},
                    IfTrue={"Actions": [blast_act]},
                )
                comps.append(dsl.add_dispel_success_trigger([cond_enemy]))
                # Register with EquipmentMechanics so Will DC uses character level + highest mental mod
                mechanics_out.append(dict(feature=ctx.guid_for(it["slug"], "feature%d" % stage),
                                          weapon=weapon_guid, slug=it["slug"], stage=stage,
                                          kind="nameless_dispel_dyn_dc"))
                done.append(tag)
            elif tag in ("undead_bloodline_range", "battle_inspiration"):
                done.append(tag)
            elif tag == "lich_cloak_enemy_save_aura":
                c_list = [dsl.stat(st, -2, "UntypedStackable")
                          for st in ("SaveFortitude", "SaveReflex", "SaveWill")]
                aura_c, _ = make_aura_with_comps(
                    ctx, it, "AuraArea_LichCloak", "AuraCarrier_LichCloak", "AuraEffect_LichCloak",
                    30, ICONS["soul_neg"], "尸巫枯萎灵光",
                    "30 尺内敌人的所有豁免检定承受 -2 减值。",
                    c_list, target="Enemy")
                comps.append(aura_c)
                done.append(tag)
            elif tag == "hourglass_enemy_fort_will_aura":
                c_list = [dsl.stat(st, -2, "UntypedStackable")
                          for st in ("SaveFortitude", "SaveWill")]
                aura_c, _ = make_aura_with_comps(
                    ctx, it, "AuraArea_Hourglass", "AuraCarrier_Hourglass", "AuraEffect_Hourglass",
                    30, ICONS["iron_stun"], "时序凋零灵光",
                    "30 尺内敌人的强韧与意志豁免检定承受 -2 减值。",
                    c_list, target="Enemy")
                comps.append(aura_c)
                done.append(tag)
            elif tag in ("melee_miss_sunder_3", "melee_miss_sunder_4", "melee_miss_sunder_5"):
                s_st = int(tag.rsplit("_", 1)[-1])
                s_buff, s_pen = _ensure_melee_miss_sunder(ctx, s_st)
                mechanics_out.append(dict(
                    feature=ctx.guid_for(it["slug"], "feature%d" % stage),
                    weapon=weapon_guid, slug=it["slug"], stage=stage,
                    kind="melee_miss_sunder", buff=s_buff, ac_pen=s_pen, rounds=2,
                ))
                done.append(tag)
            elif tag in ("staff_overcharge_3", "staff_overcharge_4", "staff_overcharge_5"):
                o_st = int(tag.rsplit("_", 1)[-1])
                ab_g, res_g, car_g, eff_g = _ensure_staff_overcharge(ctx, o_st)
                extra_abils.append(ab_g)
                extra_res.append(res_g)
                mechanics_out.append(dict(
                    feature=ctx.guid_for(it["slug"], "feature%d" % stage),
                    weapon=weapon_guid, slug=it["slug"], stage=stage,
                    kind="staff_overcharge", tier=o_st,
                    carrier_buff=car_g, effect_buff=eff_g,
                    exhaust_buff="46d1b9cc3d0fd36469a471b047d773a2",
                    fatigue_buff="e6f2fc5d73d88064583cb828801212f4",
                    neg_levels=(2 if o_st == 3 else 0),
                ))
                done.append(tag)
            elif tag in ("angelic_hearth_1", "angelic_hearth_2", "angelic_hearth_3", "angelic_hearth_4", "angelic_hearth_5"):
                h_st = int(tag.rsplit("_", 1)[-1])
                ab_g, res_g = _build_angelic_hearth(ctx, it, h_st)
                extra_abils.append(ab_g)
                extra_res.append(res_g)
                done.append(tag)
            else:
                blocked.append((tag, "无对应原生或事件实现"))
        except dsl.MissingDonor as exc:
            blocked.append((tag, "缺供体: %s" % exc))

    return comps, done, blocked, mechanics_out, extra_res, extra_abils


_SHARED_014C_CACHE = {}


def _ensure_melee_miss_sunder(ctx, stage):
    """Shared miss-sunder debuff for dynasty melee III/IV/V (-2/-3/-4 AC for 2 rounds)."""
    key = ("melee_miss_sunder", stage)
    if key in _SHARED_014C_CACHE:
        return _SHARED_014C_CACHE[key]
    pen = {3: 2, 4: 3, 5: 4}[stage]
    fake_it = {"slug": "dynasty-melee", "cn": "王朝近战", "en": "Dynasty Melee"}
    buff_g = make_clean_buff(
        ctx, fake_it, "MissSunder_T%d" % stage,
        "兵刃破势", "Weapon Sunder",
        "遭王朝近战兵刃逼压破势，防御等级降低 %d 点（持续 2 轮）。" % pen,
        "Armor Class reduced by %d for 2 rounds from overwhelming weapon pressure." % pen,
        ICONS["griffin_sunder"],
        comps=[dsl.stat("AC", -pen, "UntypedStackable")],
        stacking="Replace",
    )
    _SHARED_014C_CACHE[key] = (buff_g, pen)
    return buff_g, pen


def _ensure_staff_overcharge(ctx, stage):
    """Shared 1/rest team aura 'Arcane Overcharge' for all 15 dynasty staffs (T3/T4/T5).

    10-round 30ft ally aura; every ally who benefits is recorded in EquipmentMechanics
    and receives delayed backlash ONLY after the 10-round aura expires:
      T3: Exhausted (10 min) + 2 temporary negative levels (10 min)
      T4: Fatigued (5 min)
      T5: No backlash
    """
    fake_it = {"slug": "dynasty-staff", "cn": "王朝法杖", "en": "Dynasty Staff"}
    if "overcharge_res" not in _SHARED_014C_CACHE:
        res_bp = ctx.build_resource(fake_it, 1, tag="overcharge_res")
        ctx.write_bp(res_bp)
        _SHARED_014C_CACHE["overcharge_res"] = res_bp["AssetId"]
    res_guid = _SHARED_014C_CACHE["overcharge_res"]

    key = ("staff_overcharge", stage)
    if key in _SHARED_014C_CACHE:
        return _SHARED_014C_CACHE[key]

    cfg = {
        3: dict(ab=3, dc=3, cl=2, pen=20, stat=4,
                backlash_cn="光环 5 分钟结束后，所有曾享受过此增益的友军陷入 10 分钟「力竭」并承受 2 个临时负向等级（持续 10 分钟）。",
                backlash_en="After the 5-minute aura ends, all allies who benefited become Exhausted and take 2 temporary negative levels for 10 minutes."),
        4: dict(ab=4, dc=4, cl=3, pen=25, stat=4,
                backlash_cn="光环 5 分钟结束后，所有曾享受过此增益的友军仅陷入 5 分钟「疲劳」（无负向等级）。",
                backlash_en="After the 5-minute aura ends, all allies who benefited become Fatigued for 5 minutes."),
        5: dict(ab=5, dc=5, cl=4, pen=30, stat=6,
                backlash_cn="已完全驾驭亚山秘能，光环结束后无任何反噬。",
                backlash_en="Fully mastered: no backlash when the aura expires."),
    }[stage]

    eff_comps = [
        dsl.stat("AdditionalAttackBonus", cfg["ab"]),
        dsl.all_spells_dc(cfg["dc"]),
        dsl.stat("BonusCasterLevel", cfg["cl"]),
        dsl.spell_penetration(cfg["pen"]),
    ]
    for st_name in ("Strength", "Dexterity", "Constitution", "Intelligence", "Wisdom", "Charisma"):
        eff_comps.append(dsl.stat(st_name, cfg["stat"]))

    eff_desc = (
        "沐浴于亚山秘能过载光环：攻击检定 +%d、全法术通用 DC +%d、全法术 CL +%d、法术穿透 +%d、全六维属性 +%d（无类型）。%s"
        % (cfg["ab"], cfg["dc"], cfg["cl"], cfg["pen"], cfg["stat"], cfg["backlash_cn"])
    )
    eff_guid = make_clean_buff(
        ctx, fake_it, "OverchargeEffect_T%d" % stage,
        "亚山秘能过载", "Arcane Overcharge",
        eff_desc,
        "Attack +%d, All Spell DC +%d, CL +%d, Spell Pen +%d, All Stats +%d. %s"
        % (cfg["ab"], cfg["dc"], cfg["cl"], cfg["pen"], cfg["stat"], cfg["backlash_en"]),
        ICONS["frenzy"],
        comps=eff_comps,
        stacking="Replace",
    )

    area_part = "OverchargeArea_T%d" % stage
    area_bp = {
        "AssetId": ctx.guid_for(fake_it["slug"], area_part),
        "Data": {
            "$type": "4e19ee98b71c98b40ba235cfa715b760, BlueprintAbilityAreaEffect",
            "PrototypeLink": "",
            "m_Overrides": [],
            "Components": [
                {
                    "$type": "ebc9e186f0894144d9c1327dab36124a, AbilityAreaEffectBuff",
                    "m_Flags": 0,
                    "name": "$AbilityAreaEffectBuff$",
                    "PrototypeLink": {"guid": "", "name": ""},
                    "m_Overrides": [],
                    "Condition": {
                        "Operation": "And",
                        "Conditions": [{
                            "$type": "c5b3b6002404ca249add2943e99f366a, ContextConditionIsAlly",
                            "name": "$ContextConditionIsAlly$",
                            "Not": False,
                        }],
                    },
                    "CheckConditionEveryRound": False,
                    "m_Buff": "!bp_" + eff_guid,
                }
            ],
            "Comment": "",
            "m_AllowNonContextActions": False,
            "m_TargetType": "Ally",
            "m_Tags": "None",
            "SpellResistance": False,
            "AffectEnemies": False,
            "AggroEnemies": False,
            "AffectDead": False,
            "IgnoreSleepingUnits": False,
            "Shape": "Cylinder",
            "Size": {"m_Value": 30.0},
            "Fx": {"AssetId": "3eaac4c26129c2848ab8482706a420b2"},
            "CanBeUsedInTacticalCombat": False,
            "m_SizeInCells": 0,
            "m_TickRoundAfterSpawn": False,
            "name": "%s_%s" % (fake_it["slug"], area_part),
        },
        "Meta": {"ShadowDeleted": False},
    }
    ctx.write_bp(area_bp)

    carrier_guid = make_clean_buff(
        ctx, fake_it, "OverchargeCarrier_T%d" % stage,
        "亚山秘能过载光环", "Arcane Overcharge Aura",
        "持续 5 分钟展开 30 尺团队爆发光环。%s" % cfg["backlash_cn"],
        "5-minute 30ft team surge aura. %s" % cfg["backlash_en"],
        ICONS["frenzy"],
        comps=[dsl.comp("AddAreaEffect", m_Overrides=[], m_AreaEffect="!bp_" + area_bp["AssetId"])],
        stacking="Replace",
        flags="HiddenInUi",
    )

    ab = json.loads(json.dumps(ctx.load_native("KiExtraAttack")))
    ab_part = "OverchargeAbil_T%d" % stage
    ab["AssetId"] = ctx.guid_for(fake_it["slug"], ab_part)
    ab["Data"]["name"] = "%s_%s" % (fake_it["slug"], ab_part)
    ab["Data"]["ActionType"] = "Swift"
    ab["Data"]["Range"] = "Personal"
    ab["Data"]["CanTargetEnemies"] = False
    ab["Data"]["CanTargetFriends"] = False
    ab["Data"]["CanTargetPoint"] = False
    ab["Data"]["CanTargetSelf"] = True
    ab["Data"]["m_Icon"] = dsl.icon(ICONS["frenzy"])
    ab["Data"]["Components"] = [
        dsl.resource_logic(res_guid, 1),
        dsl.effect_run(apply_buff_action(carrier_guid, rounds=5, to_caster=True, rate="Minutes")),
        dsl.hide_dc_tooltip(),
    ]
    ctx.add_loc(fake_it["slug"], ab_part + ".name", "亚山秘能过载", "Arcane Overcharge")
    ctx.add_loc(
        fake_it["slug"], ab_part + ".desc",
        "每次休息 1 次（全王朝法杖共用），以迅捷动作展开固定持续 5 分钟的 30 尺团队秘能光环：范围内友军获得攻击 +%d、全法术通用 DC +%d、全法术 CL +%d、法术穿透 +%d 与全六维属性 +%d（无类型）。%s"
        % (cfg["ab"], cfg["dc"], cfg["cl"], cfg["pen"], cfg["stat"], cfg["backlash_cn"]),
        "1/rest (shared across dynasty staffs), swift action: emit a fixed 5-minute 30ft ally aura granting +%d Attack, +%d All Spell DC, +%d CL, +%d Spell Penetration and +%d All Stats. %s"
        % (cfg["ab"], cfg["dc"], cfg["cl"], cfg["pen"], cfg["stat"], cfg["backlash_en"]),
    )
    ab["Data"]["m_DisplayName"] = ctx.loc_ref(ctx.loc_key(fake_it["slug"], ab_part + ".name"), "", "")
    ab["Data"]["m_Description"] = ctx.loc_ref(ctx.loc_key(fake_it["slug"], ab_part + ".desc"), "", "")
    ab["Data"]["m_DescriptionShort"] = dsl.empty_loc()
    ctx.write_bp(ab)

    res = (ab["AssetId"], res_guid, carrier_guid, eff_guid)
    _SHARED_014C_CACHE[key] = res
    return res


def _build_angelic_hearth(ctx, it, stage):
    """Angelic Alliance 1/rest Guarded Hearth (cloned native CommunityDomainGreater, fixed tier bonus)."""
    slug = it["slug"]
    if "angelic_hearth_res" not in _SHARED_014C_CACHE:
        res_bp = ctx.build_resource(it, 1, tag="hearth_res")
        ctx.write_bp(res_bp)
        _SHARED_014C_CACHE["angelic_hearth_res"] = res_bp["AssetId"]
    res_guid = _SHARED_014C_CACHE["angelic_hearth_res"]

    bonus = {1: 4, 2: 5, 3: 6, 4: 8, 5: 10}[stage]
    buff_guid = make_clean_buff(
        ctx, it, "HearthBuff_T%d" % stage,
        "守护炉台", "Guarded Hearth",
        "处于天使守护炉台结界内：攻击检定获得 +%d 表现加值，所有豁免检定获得 +%d 抗力加值（可与崇圣灵光完全叠加）。" % (bonus, bonus),
        "Within Angelic Guarded Hearth: +%d Competence bonus on attack rolls and +%d Resistance bonus on all saving throws." % (bonus, bonus),
        "af5df55819255b54fb3491bbd67a569e",
        comps=[
            dsl.stat("AdditionalAttackBonus", bonus, "Competence"),
            dsl.stat("SaveFortitude", bonus, "Resistance"),
            dsl.stat("SaveReflex", bonus, "Resistance"),
            dsl.stat("SaveWill", bonus, "Resistance"),
        ],
        stacking="Replace",
    )

    area_bp = json.loads(json.dumps(ctx.load_native("CommunityDomainGreaterArea")))
    area_part = "HearthArea_T%d" % stage
    area_bp["AssetId"] = ctx.guid_for(slug, area_part)
    area_bp["Data"]["name"] = "%s_%s" % (slug, area_part)
    area_bp["Data"]["PrototypeLink"] = ""
    area_bp["Data"]["m_Overrides"] = []
    area_bp["Data"]["Size"] = {"m_Value": 30.0}
    area_bp["Data"]["AggroEnemies"] = False
    area_bp["Data"]["Components"] = [
        {
            "$type": "ebc9e186f0894144d9c1327dab36124a, AbilityAreaEffectBuff",
            "m_Flags": 0,
            "name": "$AbilityAreaEffectBuff$",
            "PrototypeLink": {"guid": "", "name": ""},
            "m_Overrides": [],
            "Condition": {
                "Operation": "And",
                "Conditions": [{
                    "$type": "c5b3b6002404ca249add2943e99f366a, ContextConditionIsAlly",
                    "name": "$ContextConditionIsAlly$",
                    "Not": False,
                }],
            },
            "CheckConditionEveryRound": False,
            "m_Buff": "!bp_" + buff_guid,
        }
    ]
    ctx.write_bp(area_bp)

    ab = json.loads(json.dumps(ctx.load_native("CommunityDomainGreaterAbility")))
    ab_part = "HearthAbil_T%d" % stage
    ab["AssetId"] = ctx.guid_for(slug, ab_part)
    ab["Data"]["name"] = "%s_%s" % (slug, ab_part)
    ab["Data"]["PrototypeLink"] = ""
    ab["Data"]["m_Overrides"] = []
    ab["Data"]["ActionType"] = "Standard"
    ab["Data"]["m_IsFullRoundAction"] = False
    ab["Data"]["IsDomainAbility"] = False
    ab["Data"]["NotOffensive"] = True
    ab["Data"]["EffectOnAlly"] = "Helpful"
    ab["Data"]["EffectOnEnemy"] = "None"
    ab["Data"]["LocalizedDuration"] = dsl.empty_loc()
    ab["Data"]["LocalizedSavingThrow"] = dsl.empty_loc()
    ab["Data"]["Components"] = [
        dsl.effect_run(
            dsl.comp(
                "ContextActionSpawnAreaEffect",
                name="$ContextActionSpawnAreaEffect$",
                m_AreaEffect="!bp_" + area_bp["AssetId"],
                DurationValue={
                    "Rate": "Minutes",
                    "DiceType": "Zero",
                    "DiceCountValue": _simple(0),
                    "BonusValue": _simple(10),
                    "m_IsExtendable": True,
                },
                OnUnit=False,
            )
        ),
        {
            "$type": "c788cf748ec86bc45b986ac4de28cf45, AbilitySpawnFx",
            "m_Flags": 0,
            "name": "$AbilitySpawnFx$",
            "PrototypeLink": {"guid": "", "name": ""},
            "m_Overrides": [],
            "PrefabLink": {"AssetId": "09f795c3900b21b47a1254bcb3f263c8"},
            "Time": "OnApplyEffect",
            "Anchor": "ClickedTarget",
            "WeaponTarget": "None",
            "DestroyOnCast": False,
            "Delay": 0.0,
            "PositionAnchor": "None",
            "OrientationAnchor": "None",
            "OrientationMode": "Copy",
        },
        dsl.resource_logic(res_guid, 1),
        dsl.hide_dc_tooltip(),
    ]
    ctx.add_loc(slug, ab_part + ".name", "守护炉台", "Guarded Hearth")
    ctx.add_loc(
        slug, ab_part + ".desc",
        "每次休息 1 次，以标准动作在目标区域布下半径 30 尺、持续 10 分钟的圣光守护炉台：区域内所有友军获得 +%d 表现攻击加值与 +%d 抗力全豁免（不依赖感知，可与崇圣灵光完全叠加）。"
        % (bonus, bonus),
        "1/rest, standard action: create a 30ft Guarded Hearth for 10 minutes granting all allies within +%d Competence attack bonus and +%d Resistance to all saves."
        % (bonus, bonus),
    )
    ab["Data"]["m_DisplayName"] = ctx.loc_ref(ctx.loc_key(slug, ab_part + ".name"), "", "")
    ab["Data"]["m_Description"] = ctx.loc_ref(ctx.loc_key(slug, ab_part + ".desc"), "", "")
    ab["Data"]["m_DescriptionShort"] = dsl.empty_loc()
    ctx.write_bp(ab)
    return ab["AssetId"], res_guid


def _set_feature_bp(ctx, slug, part, name_str, title_cn, title_en, desc_cn, desc_en, icon_guid, comps):
    bp = json.loads(json.dumps(ctx.tpl("tpl_BlueprintFeature.json")))
    bp["AssetId"] = ctx.guid_for(slug, part)
    bp["Data"]["name"] = name_str
    bp["Data"]["Components"] = list(comps)
    ctx.add_loc(slug, part + ".name", title_cn, title_en)
    ctx.add_loc(slug, part + ".desc", desc_cn, desc_en)
    bp["Data"]["m_DisplayName"] = ctx.loc_ref(ctx.loc_key(slug, part + ".name"), "", "")
    bp["Data"]["m_Description"] = ctx.loc_ref(ctx.loc_key(slug, part + ".desc"), "", "")
    bp["Data"]["m_DescriptionShort"] = dsl.empty_loc()
    bp["Data"]["m_Icon"] = dsl.icon(icon_guid) if icon_guid else None
    bp["Data"]["HideInUI"] = False
    bp["Data"]["HideInCharacterSheetAndLevelUp"] = True
    bp["Data"]["Ranks"] = 1
    bp["Data"]["ReapplyOnLevelUp"] = False
    bp["Data"]["IsClassFeature"] = True
    ctx.write_bp(bp)
    return bp["AssetId"]


def build_sets(ctx, mechanics_out):
    """Emit all Phase 5 Necromancy set features, aura/debuff/guard buffs, and manifest index."""
    # 1. Grand Lich Set (大巫妖套装: 2 / 4 / 6)
    lich_slug = "set-lich"
    lich_it = {"slug": lich_slug, "cn": "大巫妖套装", "en": "Grand Lich Set"}
    lich_2 = _set_feature_bp(
        ctx, lich_slug, "2pc", "LichSet_2pc_Feature",
        "大巫妖套装（2 件）", "Grand Lich Set (2/6)",
        "所有法术的施法者等级提高 2、法术穿透提高 4；死灵系与咒法系法术的豁免难度等级各提高 1（无类型可叠加）；承受负能量伤害时吸收 50%。",
        "All spells CL +2, Spell Penetration +4, Necromancy/Conjuration DC +1, 50% Negative Energy absorption.",
        ICONS["soul_neg"],
        [
            dsl.stat("BonusCasterLevel", 2),
            dsl.spell_penetration(4),
            dsl.school_dc("Necromancy", 1),
            dsl.school_dc("Conjuration", 1),
        ],
    )
    mechanics_out.append(dict(feature=lich_2, weapon="", slug=lich_slug, stage=2, kind="neg_energy_absorb", pct=50))

    lich_4 = _set_feature_bp(
        ctx, lich_slug, "4pc", "LichSet_4pc_Feature",
        "大巫妖套装（4 件）", "Grand Lich Set (4/6)",
        "所有法术的豁免难度等级提高 1（无类型可叠加）；施放死灵系或咒法系攻击/控场法术时，附加每施法者等级 1d6 点污邪伤害（无上限），并获得 40 + 角色等级 × 3 点临时生命值。",
        "All spells DC +1; Necromancy/Conjuration offensive or control spells deal 1d6 Unholy damage per caster level (uncapped) and grant 40 + 3*Level temp HP.",
        ICONS["dragon_storm"],
        [dsl.all_spells_dc(1)],
    )
    mechanics_out.append(dict(
        feature=lich_4, weapon="", slug=lich_slug, stage=4,
        kind="lich_4pc_spell_surge", dice_per_cl=1, temp_base=40, temp_per_lv=3,
    ))

    lich_ls_active = make_clean_buff(
        ctx, lich_it, "laststand_active",
        "半巫妖真身（《屹立不倒》）", "Demi-Lich Perfection (Last Stand)",
        "受半巫妖真身庇佑：1 轮内生命值不会跌破 1 点。",
        "Demi-Lich Perfection: HP cannot be reduced below 1 for 1 round.",
        ICONS["cleansing"],
        comps=[dsl.unit_health_guard(1)],
        flags="StayOnDeath",
    )
    lich_ls_cd = make_clean_buff(
        ctx, lich_it, "laststand_cd",
        "半巫妖真身已触发", "Demi-Lich Perfection Cooldown",
        "本场战斗已触发过「半巫妖真身（《屹立不倒》免死）」。",
        "Already triggered Demi-Lich Perfection this combat.",
        ICONS["cleansing"],
        comps=[],
        flags="HiddenInUi",
    )
    lich_6_desc_imm = 2199023255552 | 256 | 16384 | 16777216
    lich_6 = _set_feature_bp(
        ctx, lich_slug, "6pc", "LichSet_6pc_Feature",
        "大巫妖套装（6 件）· 半巫妖真身", "Grand Lich Set (6/6) - Demi-Lich Perfection",
        "智力、感知与魅力各获得 +4 污邪加值，所有法术的豁免难度等级提高 2（无类型可叠加），并免疫流血、毒素、疾病与震慑。\n半巫妖真身（《屹立不倒》免死）：每场战斗 1 次，承受致命伤害时锁定生命值至少为 1 点持续 1 轮，并立即回复 100 点生命值。",
        "Int/Wis/Cha +4 Profane, All spells DC +2, immunity to Bleed/Poison/Disease/Stun, and once per combat Last Stand guard (1 HP floor for 1 round + 100 HP heal).",
        ICONS["cleansing"],
        [
            dsl.stat("Intelligence", 4, "Profane"),
            dsl.stat("Wisdom", 4, "Profane"),
            dsl.stat("Charisma", 4, "Profane"),
            dsl.all_spells_dc(2),
            dsl.buff_descriptor_immunity(lich_6_desc_imm),
            dsl.spell_immunity_to_descriptor(lich_6_desc_imm),
            dsl.condition_immunity("Stunned"),
        ],
    )
    mechanics_out.append(dict(
        feature=lich_6, weapon="", slug=lich_slug, stage=6,
        kind="lich_last_stand", guard_buff=lich_ls_active, cd_buff=lich_ls_cd, heal=100, rounds=1,
    ))

    # 2. Cloak of the Undead King Set (鬼王斗篷套装: 2 / 3 / 4)
    uk_slug = "set-undead-king"
    uk_2 = _set_feature_bp(
        ctx, uk_slug, "2pc", "UndeadKing_2pc_Feature",
        "鬼王斗篷套装（2 件）", "Cloak of the Undead King (2/4)",
        "所有豁免检定获得 +7 抗力加值，并免疫能量与等级吸取；死灵系法术的豁免难度等级提高 2，心智影响法术的豁免难度等级提高 3（均为无类型可叠加）。",
        "All saves +7 Resistance, Energy/Level Drain immunity, Necromancy DC +2, Mind-Affecting DC +3.",
        ICONS["soul_fh"],
        [
            dsl.stat("SaveFortitude", 7, "Resistance"),
            dsl.stat("SaveReflex", 7, "Resistance"),
            dsl.stat("SaveWill", 7, "Resistance"),
            dsl.immunity_energy_drain(),
            dsl.school_dc("Necromancy", 2),
            dsl.descriptor_dc(MIND, 3, "UntypedStackable"),
        ],
    )
    uk_3 = _set_feature_bp(
        ctx, uk_slug, "3pc", "UndeadKing_3pc_Feature",
        "鬼王斗篷套装（3 件）", "Cloak of the Undead King (3/4)",
        "每日 1–10 环法术位各额外增加 1 个（与《桑德罗的斗篷》叠加后为 1–3 环 +4、4–6 环 +3、7–10 环 +2）；所有法术的豁免难度等级提高 2（无类型可叠加）。",
        "+1 spell slot per day for spell levels 1-10 (upgrading Cloak of Sandro to 4/3/2); All spells DC +2.",
        ICONS["sacred_3"],
        [
            dsl.add_spells_per_day(1, [1, 2, 3, 4, 5, 6, 7, 8, 9, 10]),
            dsl.all_spells_dc(2),
        ],
    )
    uk_4 = _set_feature_bp(
        ctx, uk_slug, "4pc", "UndeadKing_4pc_Feature",
        "鬼王斗篷套装（4 件）", "Cloak of the Undead King (4/4)",
        "智力、感知与魅力各获得 +4 洞察加值；友方全部不死生物（含召唤不死、不死队友与亡龙）全属性获得 +6 污邪加值并获得伤害减免 10/善良；施放 6 环及以上死灵系法术或击杀敌人时，自动唤起一条强化掠劫亡龙助战。",
        "Int/Wis/Cha +4 Insight; all allied undead gain +6 Profane to all ability scores and DR 10/Good; casting 6th+ Necromancy or killing enemies summons an empowered Ravener.",
        ICONS["dragon_storm"],
        [
            dsl.stat("Intelligence", 4, "Insight"),
            dsl.stat("Wisdom", 4, "Insight"),
            dsl.stat("Charisma", 4, "Insight"),
        ],
    )
    mechanics_out.append(dict(
        feature=uk_4, weapon="", slug=uk_slug, stage=4,
        kind="undead_king_4pc_lord",
        ravener_bp="4aee3aa342404ad089f73998e02322f9",
        undead_fact="734a29b693e9ec346ba2951b27987e33",
    ))

    # 3. Cursed Armor Set (诅咒铠甲: 2 / 3 / 4_staff / 4_sword)
    cu_slug = "set-cursed"
    cu_it = {"slug": cu_slug, "cn": "诅咒铠甲", "en": "Armor of the Damned"}
    cu_2 = _set_feature_bp(
        ctx, cu_slug, "2pc", "CursedArmor_2pc_Feature",
        "诅咒铠甲（2 件）", "Armor of the Damned (2/4)",
        "所有豁免检定获得 +4 抗力加值，防御等级获得 +5 偏斜加值；所有法术的施法者等级与豁免难度等级各提高 1，死灵系与咒法系法术的豁免难度等级额外各提高 1（无类型可叠加）。",
        "All saves +4 Resistance, +5 Deflection AC, All CL +1, All DC +1, Necromancy/Conjuration DC +1.",
        ICONS["sacred_1"],
        [
            dsl.stat("SaveFortitude", 4, "Resistance"),
            dsl.stat("SaveReflex", 4, "Resistance"),
            dsl.stat("SaveWill", 4, "Resistance"),
            dsl.stat("AC", 5, "Deflection"),
            dsl.stat("BonusCasterLevel", 1),
            dsl.all_spells_dc(1),
            dsl.school_dc("Necromancy", 1),
            dsl.school_dc("Conjuration", 1),
        ],
    )
    cu_aura_comps = [
        dsl.comp("AddCondition", Condition="Slowed", Exceptions=None, m_Flags=0),
        dsl.comp("AddCondition", Condition="Shaken", Exceptions=None, m_Flags=0),
        dsl.stat("Strength", -4, "UntypedStackable"),
        dsl.stat("Dexterity", -4, "UntypedStackable"),
        dsl.stat("AdditionalAttackBonus", -2, "UntypedStackable"),
        dsl.stat("SaveFortitude", -2, "UntypedStackable"),
        dsl.stat("SaveReflex", -2, "UntypedStackable"),
        dsl.stat("SaveWill", -2, "UntypedStackable"),
    ]
    cu_aura_comp, _ = make_aura_with_comps(
        ctx, cu_it, "AuraArea_Cursed", "AuraCarrier_Cursed", "AuraEffect_Cursed",
        30, "f8028cb96b0a31841a936417e6d3198b",
        "诅咒铠甲·四重灾厄",
        "受诅咒铠甲 30 尺四重灾厄灵光侵蚀：陷入迟缓与战栗状态，力量与敏捷承受 -4 减值，攻击检定与所有豁免检定承受 -2 减值。",
        cu_aura_comps, target="Enemy",
    )
    cu_3 = _set_feature_bp(
        ctx, cu_slug, "3pc", "CursedArmor_3pc_Feature",
        "诅咒铠甲（3 件）· 四重灾厄灵光", "Armor of the Damned (3/4)",
        "常驻 30 尺四重灾厄减益灵光（迟缓、虚弱、诅咒与厄运合一）：范围内敌人陷入迟缓与战栗状态，力量与敏捷承受 -4 减值，攻击检定与所有豁免检定承受 -2 减值。",
        "30-ft native Slow + Exhaustion/Weakness + Curse + Doom aura on enemies.",
        "f8028cb96b0a31841a936417e6d3198b",
        [cu_aura_comp],
    )

    cu_4_staff = _set_feature_bp(
        ctx, cu_slug, "4pc_staff", "CursedArmor_4pc_Staff_Feature",
        "诅咒铠甲（4 件 · 魔杖共鸣）", "Armor of the Damned (4/4 - Staff)",
        "齐穿三件重装并手持死灵法杖时触发：所有法术的豁免难度等级再提高 2，死灵、咒法与幻术系法术的豁免难度等级各提高 2，法术穿透提高 5；所有死灵系伤害法术的每个伤害骰额外造成 2 点污邪伤害；每日 1–5 环法术位各额外增加 1 个。",
        "All DC +2; Necromancy/Conjuration/Illusion DC +2; Spell Pen +5; +2 Unholy dmg per Necromancy die; +1 daily slot lvl 1-5.",
        ICONS["chain_arc"],
        [
            dsl.all_spells_dc(2),
            dsl.school_dc("Necromancy", 2),
            dsl.school_dc("Conjuration", 2),
            dsl.school_dc("Illusion", 2),
            dsl.spell_penetration(5),
            dsl.add_spells_per_day(1, [1, 2, 3, 4, 5]),
        ],
    )
    mechanics_out.append(dict(
        feature=cu_4_staff, weapon="", slug=cu_slug, stage=4,
        kind="school_die_bonus", school="Necromancy", bonus=2,
    ))

    cu_sword_debuff = make_clean_buff(
        ctx, cu_it, "sword_debuff",
        "诅咒蚀甲", "Cursed Armor Corrosion",
        "防御等级与有效法术抗力各承受 -4 减值，持续 2 轮。",
        "-4 AC and -4 effective Spell Resistance for 2 rounds.",
        ICONS["soul_shock"],
        comps=[dsl.stat("AC", -4, "UntypedStackable")],
    )
    cu_4_sword = _set_feature_bp(
        ctx, cu_slug, "4pc_sword", "CursedArmor_4pc_Sword_Feature",
        "诅咒铠甲（4 件 · 冥刃共鸣）", "Armor of the Damned (4/4 - Sword)",
        "齐穿三件重装并手持死灵魔剑时触发：死灵系法术的豁免难度等级提高 2；武器攻击检定获得 +4 污邪加值，重击威胁范围扩大 1；近战命中附加 4d6 点污邪伤害，并削弱目标 4 点防御等级与 4 点法术抗力，持续 2 轮。",
        "Necromancy DC +2; +4 Profane attack; +1 crit range; melee hits deal +4d6 Unholy damage and inflict -4 AC and -4 SR for 2 rounds.",
        ICONS["whistle_bleed"],
        [
            dsl.school_dc("Necromancy", 2),
            dsl.stat("AdditionalAttackBonus", 4, "Profane"),
            dsl.weapon_crit_edge_stackable(1),
        ],
    )
    mechanics_out.append(dict(
        feature=cu_4_sword, weapon="", slug=cu_slug, stage=4,
        kind="cursed_sword_strike", dice=4, sr_penalty=4, debuff=cu_sword_debuff, rounds=2,
    ))

    return {
        "lich": {"f2": lich_2, "f4": lich_4, "f6": lich_6},
        "undead_king": {"f2": uk_2, "f3": uk_3, "f4": uk_4},
        "cursed_armor": {"f2": cu_2, "f3": cu_3, "f4_staff": cu_4_staff, "f4_sword": cu_4_sword},
    }


ENDURING_SPELLS_GUID = "2f206e6d292bdfb4d981e99dcf08153f"
ENDURING_SPELLS_GREATER_GUID = "13f9269b3b48ae94c896f0371ce5e23c"


def build_commander_enduring(ctx):
    """Build protagonist-only staged Mythic Enduring Spells set resonance features (2pc -> Enduring, 3/4pc -> Greater)."""
    slug = "set-commander-enduring"
    t1 = _set_feature_bp(
        ctx, slug, "t1", "CommanderSetEnduring_T1_Feature",
        "指挥官套装共鸣·持久法术", "Commander Set Resonance: Enduring Spells",
        "仅主角生效：激活任意 2 件及以上本 Mod 套装时，获得「持久法术」（持续 1 小时及以上的法术延长至 24 小时）。",
        "Main character only: activating any 2-piece set grants Enduring Spells.",
        ICONS["sacred_1"],
        [
            dsl.add_feature_if_has_fact(ENDURING_SPELLS_GUID, ENDURING_SPELLS_GUID, not_flag=True),
        ],
    )
    t2 = _set_feature_bp(
        ctx, slug, "t2", "CommanderSetEnduring_T2_Feature",
        "指挥官套装共鸣·高等持久法术", "Commander Set Resonance: Greater Enduring Spells",
        "仅主角生效：激活任意 3 件及以上本 Mod 套装时，获得「高等持久法术」（持续 5 分钟及以上的法术延长至 24 小时）。",
        "Main character only: activating any 3+ piece set grants Greater Enduring Spells.",
        ICONS["sacred_3"],
        [
            dsl.add_feature_if_has_fact(ENDURING_SPELLS_GUID, ENDURING_SPELLS_GUID, not_flag=True),
            dsl.add_feature_if_has_fact(ENDURING_SPELLS_GREATER_GUID, ENDURING_SPELLS_GREATER_GUID, not_flag=True),
        ],
    )
    return {"t1": t1, "t2": t2}
