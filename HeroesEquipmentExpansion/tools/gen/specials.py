# -*- coding: utf-8 -*-
"""Special blueprints, metamagic toggles, auras, actives, sets, and C# mechanics specs."""

import copy

import dsl
import spec


def _make_buff(ctx, slug, part, name_cn, name_en, desc_cn, desc_en, icon_guid,
               comps=None, stacking="Replace", ranks=0, flags=0):
    bp = copy.deepcopy(ctx.tpl("tpl_BlueprintBuff.json"))
    bp["AssetId"] = ctx.guid_for(slug, part)
    bp["Data"]["name"] = "%s_%s" % (slug, part)
    bp["Data"]["Components"] = list(comps or [])
    bp["Data"]["Stacking"] = stacking
    bp["Data"]["Ranks"] = int(ranks)
    bp["Data"]["m_Flags"] = flags
    bp["Data"]["IsClassFeature"] = True
    bp["Data"]["m_Icon"] = dsl.icon(icon_guid) if icon_guid else None
    if name_cn is not None:
        ctx.add_loc(slug, part + ".name", name_cn, name_en or name_cn)
        bp["Data"]["m_DisplayName"] = ctx.loc_ref(ctx.loc_key(slug, part + ".name"))
    else:
        bp["Data"]["m_DisplayName"] = dsl.empty_loc()
    if desc_cn is not None:
        ctx.add_loc(slug, part + ".desc", desc_cn, desc_en or desc_cn)
        bp["Data"]["m_Description"] = ctx.loc_ref(ctx.loc_key(slug, part + ".desc"))
    else:
        bp["Data"]["m_Description"] = dsl.empty_loc()
    bp["Data"]["m_DescriptionShort"] = dsl.empty_loc()
    ctx.write_bp(bp)
    return bp["AssetId"]


def _make_aura(ctx, slug, area_part, carrier_part, effect_part, radius, icon_guid,
               title_cn, title_en, desc_cn, desc_en, effect_comps,
               target="Ally", evil_only=False):
    eff_guid = _make_buff(
        ctx, slug, effect_part, title_cn, title_en, desc_cn, desc_en, icon_guid,
        comps=effect_comps, stacking="Replace", flags=0,
    )
    conditions = []
    if target == "Ally":
        conditions.append(dsl.comp("ContextConditionIsAlly", Not=False))
    else:
        conditions.append(dsl.comp("ContextConditionIsEnemy", Not=False))
        if evil_only:
            conditions.append(dsl.comp("ContextConditionAlignment", Alignment="Evil", CheckCaster=False, Not=False))

    area_bp = {
        "AssetId": ctx.guid_for(slug, area_part),
        "Data": {
            "$type": "%s, BlueprintAbilityAreaEffect" % dsl.type_guid("BlueprintAbilityAreaEffect"),
            "PrototypeLink": "",
            "m_Overrides": [],
            "Components": [
                dsl.comp(
                    "AbilityAreaEffectBuff",
                    m_Flags=0,
                    PrototypeLink={"guid": "", "name": ""},
                    m_Overrides=[],
                    Condition={"Operation": "And", "Conditions": conditions},
                    CheckConditionEveryRound=(target == "Enemy"),
                    m_Buff="!bp_" + eff_guid,
                )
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
            "Fx": None,
            "CanBeUsedInTacticalCombat": False,
            "m_SizeInCells": 0,
            "m_TickRoundAfterSpawn": False,
            "name": "%s_%s" % (slug, area_part),
        },
        "Meta": {"ShadowDeleted": False},
    }
    ctx.write_bp(area_bp)

    carrier_guid = _make_buff(
        ctx, slug, carrier_part, None, None, None, None, None,
        comps=[dsl.comp("AddAreaEffect", m_Overrides=[], m_AreaEffect="!bp_" + area_bp["AssetId"])],
        flags="HiddenInUi",
    )
    return dsl.comp("AuraFeatureComponent", m_Overrides=[], m_Buff="!bp_" + carrier_guid), eff_guid


def _make_self_active(ctx, it, part, name_cn, name_en, desc_cn, desc_en, icon_guid,
                      action_type, uses, actions, per_combat=True, mechanics_out=None,
                      caster_restrictions=()):
    slug = it["slug"]
    res_bp = ctx.build_resource(it, uses, tag="res_" + part)
    ctx.write_bp(res_bp)
    res_guid = res_bp["AssetId"]

    ab = copy.deepcopy(ctx.load_native("KiExtraAttack"))
    ab["AssetId"] = ctx.guid_for(slug, "abil_" + part)
    ab["Data"]["name"] = "%s_%s" % (slug, part)
    ab["Data"]["ActionType"] = action_type
    ab["Data"]["m_IsFullRoundAction"] = False
    ab["Data"]["Range"] = "Personal"
    ab["Data"]["CanTargetEnemies"] = False
    ab["Data"]["CanTargetFriends"] = False
    ab["Data"]["CanTargetPoint"] = False
    ab["Data"]["CanTargetSelf"] = True
    ab["Data"]["m_Icon"] = dsl.icon(icon_guid)
    ab["Data"]["Components"] = [
        dsl.resource_logic(res_guid, 1),
        dsl.effect_run(*actions),
        dsl.hide_dc_tooltip(),
    ] + list(caster_restrictions)
    key = "abil_" + part
    ctx.add_loc(slug, key + ".name", name_cn, name_en)
    ctx.add_loc(slug, key + ".desc", desc_cn, desc_en)
    ab["Data"]["m_DisplayName"] = ctx.loc_ref(ctx.loc_key(slug, key + ".name"))
    ab["Data"]["m_Description"] = ctx.loc_ref(ctx.loc_key(slug, key + ".desc"))
    ctx.write_bp(ab)

    if per_combat and mechanics_out is not None:
        mechanics_out.append({
            "kind": "per_combat_resource",
            "slug": slug,
            "feature": ctx.guid_for(slug, "feature"),
            "item": ctx.guid_for(slug, "item"),
            "resource": res_guid,
            "per_combat_res": res_guid,
            "ability": ab["AssetId"],
        })
    return ab["AssetId"], res_guid


def _apply_buff_action(buff_guid, rounds=1, permanent=False, to_caster=False, rate="Rounds"):
    return dsl.comp(
        "ContextActionApplyBuff",
        m_Buff="!bp_" + buff_guid,
        Permanent=bool(permanent),
        UseDurationSeconds=False,
        DurationValue={
            "Rate": rate,
            "DiceType": "Zero",
            "DiceCountValue": dsl.simple_val(0),
            "BonusValue": dsl.simple_val(int(rounds)),
            "m_IsExtendable": False,
        },
        DurationSeconds=0.0,
        IsFromSpell=False,
        IsNotDispelable=True,
        ToCaster=bool(to_caster),
        AsChild=False,
        SameDuration=False,
    )


def _damage_action(dice, element="Force", dice_type="D6", half_if_saved=False):
    if element == "Force":
        dmg_kind, energy_field = "Force", "Fire"
    elif element == "Direct":
        dmg_kind, energy_field = "Direct", "Fire"
    else:
        dmg_kind, energy_field = "Energy", element
    return dsl.comp(
        "ContextActionDealDamage",
        m_Type="Damage",
        DamageType={
            "Type": dmg_kind,
            "Common": {"Reality": 0, "Alignment": 0, "Precision": False},
            "Physical": {"Material": 0, "Form": "Slashing", "Enhancement": 0, "EnhancementTotal": 0},
            "Energy": energy_field,
        },
        Drain=False,
        AbilityType="Unknown",
        EnergyDrainType="Temporary",
        Duration={},
        ReadPreRolledFromSharedValue=False,
        PreRolledSharedValue="Damage",
        Value={"DiceType": dice_type, "DiceCountValue": dsl.simple_val(int(dice)), "BonusValue": dsl.simple_val(0)},
        Half=False,
        DisableSneakDamage=False,
        AlreadyHalved=False,
        IsAoE=True,
        HalfIfSaved=bool(half_if_saved),
        IgnoreCritical=True,
        IgnoreUnitModifiers=False,
    )


def _make_codex_rod(ctx, it, part, mode_name, metamagic_flags, cn, en, desc_cn, desc_en,
                    icon_guid, uses, force_ignore_sr=False, max_sl=10):
    slug = it["slug"]
    res_bp = ctx.build_resource(it, uses, tag="res_" + part)
    ctx.write_bp(res_bp)
    res_guid = res_bp["AssetId"]

    toggle = copy.deepcopy(ctx.load_native("MetamagicRodMasterpieceToggleAbility"))
    toggle["AssetId"] = ctx.guid_for(slug, "toggle_" + part)
    buff = copy.deepcopy(ctx.load_native("MetamagicRodMasterpieceBuff"))
    buff["AssetId"] = ctx.guid_for(slug, "buff_" + part)

    ctx.add_loc(slug, part + ".name", cn, en)
    ctx.add_loc(slug, part + ".desc", desc_cn, desc_en)
    nref = ctx.loc_ref(ctx.loc_key(slug, part + ".name"))
    dref = ctx.loc_ref(ctx.loc_key(slug, part + ".desc"))

    bp_prefix = "HEE_CodexRod_" + mode_name
    toggle["Data"].update(
        name=bp_prefix + "_Toggle",
        m_DisplayName=nref,
        m_Description=dref,
        m_Icon=dsl.icon(icon_guid),
        m_Buff="!bp_" + buff["AssetId"],
        IsOnByDefault=False,
        Group="MetamagicRod",
    )
    toggle["Data"]["Components"][0].update(
        SpendType="Never",
        m_RequiredResource="!bp_" + res_guid,
        m_ResourceCostIncreasingFacts=[],
        m_ResourceCostDecreasingFacts=[],
    )

    buff_comps = [
        dsl.comp(
            "MetamagicRodMechanics",
            Metamagic=metamagic_flags,
            DontSpendResource=False,
            ForceIgnoreSpellResist=bool(force_ignore_sr),
            MaxSpellLevel=int(max_sl),
            m_RodAbility="!bp_" + toggle["AssetId"],
            m_AbilitiesWhiteList=[],
        )
    ]
    buff["Data"].update(
        name=bp_prefix + "_Buff",
        m_DisplayName=nref,
        m_Description=dref,
        m_Icon=dsl.icon(icon_guid),
        m_Flags="HiddenInUi",
        Components=buff_comps,
    )

    ctx.write_bp(buff)
    ctx.write_bp(toggle)
    return toggle["AssetId"], buff["AssetId"], res_guid


def _make_cone_spell_active(ctx, it, part, name_cn, name_en, desc_cn, desc_en, icon_guid,
                            uses, school, save_type, actions, length_ft=40.0, spell_level=8):
    slug = it["slug"]
    res_bp = ctx.build_resource(it, uses, tag="res_" + part)
    ctx.write_bp(res_bp)
    res_guid = res_bp["AssetId"]

    ab = copy.deepcopy(ctx.load_native("ConeOfCold"))
    ab["AssetId"] = ctx.guid_for(slug, "abil_" + part)
    ab["Data"]["name"] = "%s_%s" % (slug, part)
    ab["Data"]["ActionType"] = "Swift"
    ab["Data"]["m_IsFullRoundAction"] = False
    ab["Data"]["Type"] = "Spell"
    ab["Data"]["SpellResistance"] = False
    ab["Data"]["CanTargetEnemies"] = True
    ab["Data"]["CanTargetFriends"] = False
    ab["Data"]["CanTargetPoint"] = True
    ab["Data"]["CanTargetSelf"] = False
    ab["Data"]["m_Icon"] = dsl.icon(icon_guid)

    deliver = None
    for c in ab["Data"].get("Components", []):
        if c.get("$type", "").endswith(", AbilityDeliverProjectile"):
            deliver = copy.deepcopy(c)
            deliver["m_Length"] = {"m_Value": float(length_ft)}
            break

    comps = [
        dsl.comp("SpellComponent", School=school, m_Flags=0),
        dsl.resource_logic(res_guid, 1),
        dsl.comp("AbilityEffectRunAction", SavingThrowType=save_type, Actions={"Actions": list(actions)}),
        dsl.comp(
            "ContextSetAbilityParams",
            Add10ToDC=False,
            CasterLevel=dsl.val(-1),
            Concentration=dsl.val(-1),
            SpellLevel=dsl.val(int(spell_level)),
        ),
    ]
    if deliver:
        comps.append(deliver)

    ab["Data"]["Components"] = comps
    key = "abil_" + part
    ctx.add_loc(slug, key + ".name", name_cn, name_en)
    ctx.add_loc(slug, key + ".desc", desc_cn, desc_en)
    ab["Data"]["m_DisplayName"] = ctx.loc_ref(ctx.loc_key(slug, key + ".name"))
    ab["Data"]["m_Description"] = ctx.loc_ref(ctx.loc_key(slug, key + ".desc"))
    ctx.write_bp(ab)
    return ab["AssetId"], res_guid


def build_item_specials(ctx, it, mechanics_out, dyn_out, codex_rods_out):
    """Build custom buffs, auras, actives, toggles, and mechanics records for one item."""
    slug = it["slug"]
    item_guid = ctx.guid_for(slug, "item")
    feat_guid = ctx.guid_for(slug, "feature")

    extra_comps = []
    extra_abils = []
    extra_res = []

    def add_mech(kind, **params):
        rec = dict(kind=kind, slug=slug, feature=feat_guid, item=item_guid, weapon=item_guid)
        rec.update(params)
        mechanics_out.append(rec)

    for m in (it["static"].get("mechanics") or []):
        add_mech(**m)

    for sp in (it["static"].get("special_parts") or []):
        if sp == "m3_archmage_gauntlets":
            # SR feedback free Empower buff (visible)
            sr_emp_buff = _make_buff(
                ctx, slug, "sr_emp_buff",
                "法抗反哺", "Spell Resistance Feedback",
                "下一次施放的法术附加「法术强效」。",
                "Your next spell is Empowered for free.",
                spec.ICONS["m3_sr_emp"],
                comps=[],
            )
            add_mech("sr_feedback_empower", buff=sr_emp_buff, rounds=2, per_round=1)

            # Swift active: Magic Conduit (+35% spell damage for 2 rounds, 1/combat)
            surge_buff = _make_buff(
                ctx, slug, "conduit_buff",
                "魔力导流", "Arcane Conduit",
                "所有法术伤害提高 35%，持续 2 轮。",
                "All spell damage increased by 35% for 2 rounds.",
                spec.ICONS["m3_surge"],
                comps=[],
            )
            add_mech("spell_damage_pct_buff", buff=surge_buff, dmg_pct=35)
            ab, res = _make_self_active(
                ctx, it, "conduit",
                "魔力导流", "Arcane Conduit",
                "每场战斗可用 1 次（迅捷动作，持续 2 轮）：激活奥术导流，使所有法术伤害提高 35%。",
                "Once per combat (Swift, 2 rounds): +35% spell damage.",
                spec.ICONS["m3_surge"], "Swift", 1,
                [_apply_buff_action(surge_buff, rounds=2, to_caster=True)],
                per_combat=True, mechanics_out=mechanics_out,
            )
            extra_abils.append(ab)
            extra_res.append(res)

        elif sp == "m4_archmages_codex":
            gm_toggle, gm_buff, gm_res = _make_codex_rod(
                ctx, it, "grandmaster", "Masterpiece", "Empower, Maximize",
                "宗师秘法", "Grandmaster Metamagic",
                "赋予持用者每天施放 3 个强效且极效法术的能力，并无视目标法术抗力与魔法免疫。",
                "Grants the ability to cast 3 Empowered and Maximized spells per day, ignoring Spell Resistance and Magic Immunity.",
                spec.ICONS["codex_master"], uses=3,
                force_ignore_sr=True, max_sl=10,
            )
            qk_toggle, qk_buff, qk_res = _make_codex_rod(
                ctx, it, "quicken", "Quicken", "Quicken",
                "瞬发秘法", "Quicken Metamagic",
                "赋予持用者每天施放 3 个瞬发法术的能力（击杀敌人回充 1 次，每场战斗至多回充 2 次）。",
                "Grants the ability to cast 3 Quickened spells per day (+1 charge on kill, up to 2 per combat).",
                spec.ICONS["codex_quicken"], uses=3,
                force_ignore_sr=False, max_sl=10,
            )
            codex_rods_out.append({
                "mode": "masterpiece",
                "rod_ability": gm_toggle,
                "buff": gm_buff,
                "resource": gm_res,
                "max_spell_level": 10,
            })
            codex_rods_out.append({
                "mode": "quicken",
                "rod_ability": qk_toggle,
                "buff": qk_buff,
                "resource": qk_res,
                "max_spell_level": 10,
            })
            extra_abils.extend([gm_toggle, qk_toggle])
            extra_res.extend([gm_res, qk_res])
            add_mech("kill_recharge_resource", resource=qk_res, max_per_combat=2, amount=1)

            recall_ab, recall_res = _make_self_active(
                ctx, it, "mana_recall",
                "魔力回溯", "Mana Recall",
                "每天 3 次（迅捷动作）：恢复 1 个最高 9 环的已消耗法术位。",
                "3/day (Swift): restores 1 spent spell slot up to 9th level.",
                spec.ICONS["mana_recall"], "Swift", 3, [],
                per_combat=False,
            )
            extra_abils.append(recall_ab)
            extra_res.append(recall_res)
            add_mech("mana_recall", ability=recall_ab, resource=recall_res, max_level=9)

        elif sp == "g1_crest_of_courage":
            aura_comps = [dsl.stat("AdditionalAttackBonus", 2, "Sacred")] + dsl.fear_immunity_comps()
            aura_c, _ = _make_aura(
                ctx, slug, "AuraArea", "AuraCarrier", "AuraEffect", 30, spec.ICONS["g1_aura"],
                "无畏勇气灵光", "Aura of Courageous Valor",
                "30 尺内友军免疫恐惧效应，并获得 +2 崇圣攻击加值。",
                "Allies within 30 ft are immune to Fear and gain +2 Sacred attack bonus.",
                aura_comps, target="Ally",
            )
            extra_comps.append(aura_c)

        elif sp == "g2_lions_shield":
            dread_buff = _make_buff(
                ctx, slug, "dread_debuff",
                "震慑压迫", "Crushing Presence",
                "攻击检定承受 -2 减值，持续 2 轮。",
                "-2 penalty on attack rolls for 2 rounds.",
                spec.ICONS["g2_dread"],
                comps=[dsl.stat("AdditionalAttackBonus", -2, "UntypedStackable")],
            )
            add_mech("on_being_hit_retaliate", attacker_buff=dread_buff, rounds=2, melee_only=True)

        elif sp == "g5_celestial_shield":
            aura_comps = [
                dsl.stat("AC", 4, "Deflection"),
                dsl.comp("ArmorClassBonusAgainstAlignment", alignment="Evil", Value=6, Bonus=dsl.val(0), Descriptor="Deflection", m_Flags=0),
            ]
            aura_c, _ = _make_aura(
                ctx, slug, "AuraArea", "AuraCarrier", "AuraEffect", 30, spec.ICONS["g5_aura"],
                "天界圣盾灵光", "Celestial Bulwark Aura",
                "防御等级获得 +4 偏斜加值（对抗邪恶敌人时额外 +2）。",
                "+4 Deflection AC (+2 extra against Evil foes).",
                aura_comps, target="Ally",
            )
            extra_comps.append(aura_c)

            shield_buff = _make_buff(
                ctx, slug, "aegis_buff",
                "圣盾护体", "Sacred Aegis",
                "获得 100 点临时生命值保护。",
                "Protected by 100 temporary hit points.",
                spec.ICONS["g5_shield"],
                comps=[dsl.temporary_hp(100)],
            )
            ab, res = _make_self_active(
                ctx, it, "sacred_aegis",
                "圣盾护体", "Sacred Aegis",
                "每场战斗可用 1 次（迅捷动作）：立即获得 100 点临时生命值，持续 10 轮。",
                "Once per combat (Swift): gain 100 temporary HP for 10 rounds.",
                spec.ICONS["g5_shield"], "Swift", 1,
                [_apply_buff_action(shield_buff, rounds=10, to_caster=True)],
                per_combat=True, mechanics_out=mechanics_out,
            )
            extra_abils.append(ab)
            extra_res.append(res)

        elif sp == "g7_sun_cross":
            aura_comps = [dsl.add_outgoing_physical_property(material="ColdIron", alignment="Good")]
            aura_c, eff_g = _make_aura(
                ctx, slug, "AuraArea", "AuraCarrier", "AuraEffect", 30, spec.ICONS["g7_aura"],
                "太阳圣徽灵光", "Sun Cross Radiance",
                "武器攻击视同善良阵营与寒铁材质，并对邪恶或不死生物额外造成 2d6 点神圣伤害。",
                "Weapon attacks count as Good and Cold Iron, dealing +2d6 Holy vs Evil or Undead.",
                aura_comps, target="Ally",
            )
            extra_comps.append(aura_c)
            add_mech("aura_holy_vs_evil_undead", buff=eff_g, dice=2)

            sun_res = ctx.build_resource(it, 7, tag="res_sun_judgment")
            ctx.write_bp(sun_res)
            extra_res.append(sun_res["AssetId"])
            blind_buff = _make_buff(
                ctx, slug, "sun_blind",
                "烈日致盲", "Blinding Radiance",
                "受烈日强光灼目：陷入目盲状态，持续 2 轮。",
                "Blinded by radiant judgment for 2 rounds.",
                spec.ICONS["g7_blind"],
                comps=[dsl.comp("AddCondition", Condition="Blindness", Exceptions=None, m_Flags=0)],
            )
            add_mech(
                "aoe_burst_trigger",
                trigger="crit_or_divine_spell",
                on_crit=True,
                spell_min_level=6,
                holy_or_divine_only=True,
                resource=sun_res["AssetId"],
                per_round=True,
                radius=30,
                dice=20,
                damage_type="Holy",
                save_type="Reflex",
                half_on_save=True,
                evil_only=True,
                dc_mode="dyn",
                dc_stat="mental",
                enemy_buff=blind_buff,
                enemy_rounds=2,
                debuff_even_on_save=True,
            )

        elif sp == "w2_legions_war_banner":
            ally_buff = _make_buff(
                ctx, slug, "banner_ally",
                "军团战意", "Legion's Zeal",
                "攻击检定与武器伤害获得 +4 表现加值，持续 2 轮。",
                "+4 Competence bonus to attack and damage rolls for 2 rounds.",
                spec.ICONS["w2_ally"],
                comps=[
                    dsl.stat("AdditionalAttackBonus", 4, "Competence"),
                    dsl.stat("AdditionalDamage", 4, "Competence"),
                ],
            )
            add_mech(
                "aoe_burst_trigger",
                trigger="crit_or_kill",
                on_crit=True,
                on_kill=True,
                max_per_combat=5,
                per_round=True,
                radius=30,
                dice=15,
                damage_type="Sonic",
                save_type="Fortitude",
                half_on_save=False,
                evil_only=False,
                prone_on_fail=True,
                ally_buff=ally_buff,
                ally_rounds=2,
            )

            rally_comps = [
                dsl.stat("Speed", 20),
                dsl.buff_extra_attack(1, haste=False),
            ] + dsl.fear_immunity_comps()
            rally_aura_c, _ = _make_aura(
                ctx, slug, "RallyArea", "RallyCarrier", "RallyEffect", 30, spec.ICONS["w2_rally"],
                "军团总攻", "Legion's Grand Assault",
                "免疫恐惧效应，移动速度 +20 尺，且全回合攻击每轮额外获得 1 次全基础攻击加值攻击。",
                "Fear immunity, +20 ft speed, and +1 extra full-BAB attack per round.",
                rally_comps, target="Ally",
            )
            rally_carrier = rally_aura_c["m_Buff"][4:]
            ab, res = _make_self_active(
                ctx, it, "grand_assault",
                "军团总攻", "Legion's Grand Assault",
                "每场战斗可用 1 次（迅捷动作，持续 3 轮）：展开 30 尺统帅战旗，范围内友军免疫恐惧、移速 +20 尺，且每轮额外获得 1 次全 BAB 攻击。",
                "Once per combat (Swift, 3 rounds): 30-ft allies gain Fear immunity, +20 ft speed, and +1 extra full-BAB attack.",
                spec.ICONS["w2_banner"], "Swift", 1,
                [_apply_buff_action(rally_carrier, rounds=3, to_caster=True)],
                per_combat=True, mechanics_out=mechanics_out,
            )
            extra_abils.append(ab)
            extra_res.append(res)

        elif sp == "w4_primal_rage_belt":
            native_rage = [
                "!bp_" + ctx.load_native(name)["AssetId"]
                for name in ("RageFeature", "StandartRageActivateableAbility",
                             "ResourcelessRageActivateableAbility", "BloodragerRageFeature",
                             "BloodragerStandartRageActivateableAbility")
            ]
            surge_buff = _make_buff(
                ctx, slug, "bloodsurge_buff",
                "狂战血涌", "Primal Bloodsurge",
                "力量与体质 +4 士气加值，意志豁免 +2 士气加值，移动速度 +10 尺，且全回合攻击额外获得 1 次全基础攻击加值攻击。",
                "+4 Morale Str/Con, +2 Morale Will, +10 ft speed, +1 extra full-BAB attack.",
                spec.ICONS["w4_surge"],
                comps=[
                    dsl.stat("Strength", 4, "Morale"),
                    dsl.stat("Constitution", 4, "Morale"),
                    dsl.stat("SaveWill", 2, "Morale"),
                    dsl.stat("Speed", 10),
                    dsl.buff_extra_attack(1, haste=False),
                ],
            )
            ab, res = _make_self_active(
                ctx, it, "bloodsurge",
                "狂战血涌", "Primal Bloodsurge",
                "每场战斗可用 1 次（迅捷动作，持续 3 轮；专为非狂战士提供）：力量与体质 +4 士气、意志 +2 士气、移速 +10 尺且额外获得 1 次全 BAB 攻击。",
                "Once per combat (Swift, 3 rounds): +4 Morale Str/Con, +2 Morale Will, +10 ft speed, +1 extra full-BAB attack.",
                spec.ICONS["w4_surge"], "Swift", 1,
                [_apply_buff_action(surge_buff, rounds=3, to_caster=True)],
                per_combat=True, mechanics_out=mechanics_out,
                caster_restrictions=[dsl.comp("AbilityCasterHasNoFacts", m_Facts=native_rage, m_FactsPets=[])],
            )
            extra_abils.append(ab)
            extra_res.append(res)

        elif sp == "s1_vial_of_poison":
            poison_buff = _make_buff(
                ctx, slug, "corrosive_venom",
                "蚀骨之毒", "Bone-Corroding Venom",
                "防御等级每层降低 2 点、强韧与反射豁免每层降低 1 点（最多叠加 5 层），持续 3 轮。",
                "AC -2 and Fort/Ref -1 per stack (up to 5 stacks) for 3 rounds.",
                spec.ICONS["s1_poison"],
                comps=[
                    dsl.buff_rank_config(ctx.guid_for(slug, "corrosive_venom")),
                    dsl.context_stat("AC", -2, "UntypedStackable"),
                    dsl.context_stat("SaveFortitude", -1, "UntypedStackable"),
                    dsl.context_stat("SaveReflex", -1, "UntypedStackable"),
                ],
                stacking="Stack", ranks=5,
            )
            add_mech(
                "corrosive_poison_stack",
                buff=poison_buff,
                max_stacks=5,
                rounds=3,
                hit_dice=3,
            )
            add_mech(
                "aoe_burst_trigger",
                trigger="crit_or_poison_max",
                on_crit=True,
                on_poison_max=True,
                per_round=True,
                radius=15,
                dice=12,
                damage_type="Direct",
                ignore_res=True,
                ignore_imm=True,
                enemy_buff=spec.NATIVE_BUFFS["Sickened"],
                enemy_rounds=1,
                debuff_even_on_save=True,
            )

        elif sp == "d5_cup_of_thunder":
            add_mech("on_hit_extra_damage", scope="weapon_or_spell", weapon="", dice=3, damage_type="Electricity", ignore_res=True)
            add_mech(
                "aoe_burst_trigger",
                trigger="crit_or_kill",
                on_crit=True,
                on_kill=True,
                per_round=True,
                radius=30,
                max_targets=3,
                dice=12,
                damage_type="Electricity",
                ignore_res=True,
            )
            self_buff = _make_buff(
                ctx, slug, "thunder_god_buff",
                "雷霆降神", "Thunder Dragon Surge",
                "全六维属性获得 +6 无类型加值，持续 3 轮。",
                "+6 untyped bonus to all ability scores for 3 rounds.",
                spec.ICONS["d5_self"],
                comps=[
                    dsl.stat(st, 6)
                    for st in ("Strength", "Dexterity", "Constitution", "Intelligence", "Wisdom", "Charisma")
                ],
            )
            breath_ab, breath_res = _make_cone_spell_active(
                ctx, it, "thunder_breath",
                "雷霆龙息", "Thunder Dragon Breath",
                "每次休息可用 3 次（迅捷动作，动态施法者等级与反射难度等级）：喷吐 40 尺锥形 25d6 点破免雷霆电伤（反射减半），并赋予自身 3 轮全属性 +6。",
                "3/rest (Swift, dynamic CL/DC): 40-ft cone 25d6 unmitigated Thunder damage (Reflex half) and +6 all stats for 3 rounds.",
                spec.ICONS["d5_breath"], uses=3, school="Evocation", save_type="Reflex",
                actions=[
                    _damage_action(25, "Direct", half_if_saved=True),
                    _apply_buff_action(self_buff, rounds=3, to_caster=True),
                ],
                length_ft=40.0, spell_level=8,
            )
            extra_abils.append(breath_ab)
            extra_res.append(breath_res)
            dyn_out.append({
                "guid": breath_ab,
                "slug": slug,
                "native": "ConeOfCold",
                "cl_mode": "dyn",
                "cl_value": 0,
                "cl_bonus": 0,
                "dc_mode": "dyn",
                "dc_value": 0,
                "dc_bonus": 0,
                "spell_level": 8,
            })

        elif sp == "u1_tear_of_asha":
            aura_comps = [
                dsl.stat(st, 2, "Sacred")
                for st in ("Strength", "Dexterity", "Constitution", "Intelligence", "Wisdom", "Charisma",
                           "SaveFortitude", "SaveReflex", "SaveWill")
            ] + [dsl.fast_healing(5)]
            aura_c, _ = _make_aura(
                ctx, slug, "AuraArea", "AuraCarrier", "AuraEffect", 30, spec.ICONS["u1_aura"],
                "亚莎神恩灵光", "Grace of Asha",
                "全六维属性与所有豁免检定获得 +2 崇圣加值，并获得快速治疗 5。",
                "+2 Sacred to all ability scores and saves; Fast Healing 5.",
                aura_comps, target="Ally",
            )
            extra_comps.append(aura_c)

            bless_ab, bless_res = _make_self_active(
                ctx, it, "asha_blessing",
                "亚莎圣佑", "Blessing of Asha",
                "每次休息可用 3 次（迅捷动作）：为 30 尺内全队净化全部减益与负向等级、回复 150 点生命值并赋予 120 点临时生命值，同时为施法者恢复 1 个最高 8 环的已消耗法术位。",
                "3/rest (Swift): cleanse all debuffs and negative levels, heal 150 HP + 120 temp HP to allies within 30 ft, and restore 1 spent spell slot up to 8th level.",
                spec.ICONS["u1_active"], "Swift", 3, [],
                per_combat=False,
            )
            extra_abils.append(bless_ab)
            extra_res.append(bless_res)
            add_mech("custom_active_effect", effect="asha_blessing", ability=bless_ab, resource=bless_res,
                     radius=30, heal=150, temp_hp=120, max_spell_level=8)

        elif sp == "n1_dragon_skull":
            howl_buff = _make_buff(
                ctx, slug, "dragon_howl",
                "亡龙哀啸", "Wail of the Fallen Dragon",
                "强韧与意志豁免检定承受 -2 减值，持续 2 轮。",
                "-2 penalty to Fortitude and Will saves for 2 rounds.",
                spec.ICONS["n1_howl"],
                comps=[dsl.stat("SaveFortitude", -2), dsl.stat("SaveWill", -2)],
            )
            add_mech(
                "aoe_burst_trigger",
                trigger="necro_dmg_or_kill",
                on_necro_damage=True,
                on_kill=True,
                per_round=True,
                radius=20,
                dice=6,
                damage_type="Direct",
                enemy_buff=howl_buff,
                enemy_rounds=2,
                debuff_even_on_save=True,
            )
            breath_ab, breath_res = _make_cone_spell_active(
                ctx, it, "nether_breath",
                "冥龙吐息", "Nether Dragon Breath",
                "每次休息可用 3 次（迅捷动作，动态施法者等级与强韧难度等级）：喷吐 40 尺锥形 20d6 点负能量污邪吐息（强韧减半），豁免失败则承受 2 个负向等级。",
                "3/rest (Swift, dynamic CL/DC): 40-ft cone 20d6 Negative/Unholy breath (Fort half), +2 negative levels on failed save.",
                spec.ICONS["n1_breath"], uses=3, school="Necromancy", save_type="Fortitude",
                actions=[
                    _damage_action(20, "NegativeEnergy", half_if_saved=True),
                    dsl.comp("ContextActionConditionalSaved",
                        Succeed={"Actions": []},
                        Failed={"Actions": [
                            dsl.comp("ContextActionDealDamage",
                                m_Type="EnergyDrain",
                                DamageType={"Type": "Physical", "Common": {"Reality": 0, "Alignment": 0, "Precision": False},
                                            "Physical": {"Material": 0, "Form": "Slashing", "Enhancement": 0, "EnhancementTotal": 0},
                                            "Energy": "Fire"},
                                Drain=False, AbilityType="Unknown", EnergyDrainType="Temporary",
                                Duration={"Rate": "Hours", "DiceType": "Zero", "DiceCountValue": dsl.simple_val(0),
                                          "BonusValue": dsl.simple_val(1), "m_IsExtendable": False},
                                ReadPreRolledFromSharedValue=False, PreRolledSharedValue="Damage",
                                Value={"DiceType": "Zero", "DiceCountValue": dsl.simple_val(0), "BonusValue": dsl.simple_val(2)},
                                Half=False, DisableSneakDamage=False, AlreadyHalved=False, IsAoE=True,
                                HalfIfSaved=False, IgnoreCritical=True, IgnoreUnitModifiers=False),
                        ]}),
                ],
                length_ft=40.0, spell_level=8,
            )
            extra_abils.append(breath_ab)
            extra_res.append(breath_res)
            dyn_out.append({
                "guid": breath_ab,
                "slug": slug,
                "native": "ConeOfCold",
                "cl_mode": "dyn",
                "cl_value": 0,
                "cl_bonus": 0,
                "dc_mode": "dyn",
                "dc_value": 0,
                "dc_bonus": 0,
                "spell_level": 8,
            })

        elif sp == "n2_tuidhanas_ashes":
            pierce_buff = _make_buff(
                ctx, slug, "ash_pierce",
                "暗影破抗", "Shadow Spell Piercing",
                "下一次施放的法术自动无视目标的法术抗力。",
                "Your next spell automatically ignores Spell Resistance.",
                spec.ICONS["n2_pierce"],
                comps=[],
            )
            add_mech("necro_control_kill_temp_hp_pierce", temp_hp=30, pierce_sr_buff=pierce_buff, rounds=2)

            ash_aura_c, ash_effect_guid = _make_aura(
                ctx, slug, "AshArea", "AshCarrier", "AshEffect", 30, spec.ICONS["n2_ashes"],
                "亡魂灰烬侵蚀", "Ashes of the Damned",
                "所有豁免检定 -3，隐蔽与镜像失效，每轮承受 8d6 点负能量伤害。",
                "-3 all saves, concealment and mirror images suppressed, 8d6 negative energy damage each round.",
                [dsl.stat("SaveFortitude", -3), dsl.stat("SaveReflex", -3), dsl.stat("SaveWill", -3),
                 dsl.comp("AddFactContextActions", NewRound={"Actions": [_damage_action(8, "NegativeEnergy")]})],
                target="Enemy",
            )
            ash_carrier = ash_aura_c["m_Buff"][4:]
            ab, res = _make_self_active(
                ctx, it, "ashes_storm",
                "亡魂灰烬", "Ashes of Tuidhana",
                "每场战斗可用 1 次（迅捷动作，持续 3 轮）：以 30 尺冥灰笼罩战阵，使敌方破除隐蔽与镜像、全豁免 -3 且每轮承受 8d6 点负能量伤害。",
                "Once per combat (Swift, 3 rounds): 30-ft enemies lose concealment/mirror image, take -3 saves and 8d6 negative energy damage per round.",
                spec.ICONS["n2_ashes"], "Swift", 1,
                [_apply_buff_action(ash_carrier, rounds=3, to_caster=True)],
                per_combat=True, mechanics_out=mechanics_out,
            )
            extra_abils.append(ab)
            extra_res.append(res)
            add_mech("custom_active_effect", effect="tuidhana_ashes_aura", ability=ab,
                     enemy_buff=ash_effect_guid)

        elif sp == "e1_madmans_mask":
            add_mech(
                "aoe_burst_trigger",
                trigger="crit",
                on_crit=True,
                per_round=True,
                radius=20,
                dice=10,
                damage_type="Sonic",
                enemy_buff=spec.NATIVE_BUFFS["Shaken"],
                enemy_rounds=2,
                debuff_even_on_save=True,
            )

    return extra_comps, extra_abils, extra_res


def build_feature_components_from_dict(cfg):
    """Shared helper building native components from item static or set tier config dict."""
    comps = []
    for st, val in (cfg.get("st") or {}).items():
        comps.append(dsl.stat(st, val))
    for st, val_spec in (cfg.get("st_desc") or {}).items():
        pairs = val_spec if isinstance(val_spec, list) else [val_spec]
        for descr, val in pairs:
            comps.append(dsl.stat(st, val, descr))
    for st, (descr, val) in [("SaveFortitude", cfg["saves"]), ("SaveReflex", cfg["saves"]), ("SaveWill", cfg["saves"])] if cfg.get("saves") else []:
        comps.append(dsl.stat(st, val, descr))

    if cfg.get("hp_per_level"):
        comps.extend(dsl.hp_per_character_level(cfg["hp_per_level"]))

    if cfg.get("allcl"):
        comps.append(dsl.stat("BonusCasterLevel", cfg["allcl"]))

    alldc = cfg.get("alldc")
    if alldc:
        if isinstance(alldc, tuple):
            comps.append(dsl.all_spells_dc(alldc[1], alldc[0]))
        else:
            comps.append(dsl.all_spells_dc(alldc))

    for sch, val in (cfg.get("sdc") or {}).items():
        comps.append(dsl.school_dc(sch, val))
    for sch, val in (cfg.get("scl") or {}).items():
        comps.append(dsl.school_cl(sch, val))

    if cfg.get("pen"):
        comps.append(dsl.spell_penetration(cfg["pen"]))
    if cfg.get("dispel"):
        comps.append(dsl.dispel_bonus(cfg["dispel"]))
    if cfg.get("conc"):
        comps.append(dsl.concentration_bonus(cfg["conc"]))
    if cfg.get("dr"):
        comps.append(dsl.dr_physical(cfg["dr"]))
    if cfg.get("dr_align"):
        val, align = cfg["dr_align"]
        comps.append(dsl.dr_physical(val, alignment=align))
    for elem, val in (cfg.get("res") or {}).items():
        comps.append(dsl.resist_energy(elem, val))
    if cfg.get("fort"):
        comps.append(dsl.fortification(cfg["fort"]))
    if cfg.get("fastheal"):
        comps.append(dsl.fast_healing(cfg["fastheal"]))
    if cfg.get("imm_drain"):
        comps.append(dsl.immunity_energy_drain())
    if cfg.get("imm_stat_dmg"):
        comps.append(dsl.immunity_ability_damage(True))
    if cfg.get("blindsight"):
        comps.append(dsl.blindsense(cfg["blindsight"], blindsight=True))
    if cfg.get("sneak_dice"):
        comps.append(dsl.stat("SneakAttack", cfg["sneak_dice"]))
    if cfg.get("conceal"):
        kind = cfg["conceal"]
        comps.append(dsl.concealment(kind, "Displacement" if kind == "Total" else "Blur"))
    if cfg.get("sr"):
        sr = cfg["sr"]
        if isinstance(sr, tuple) and sr[0] == "level":
            comps.extend(dsl.spell_resistance_level(sr[1], div2=False))
        else:
            comps.append(dsl.spell_resistance_flat(sr))
    for amount, levels in (cfg.get("slots") or []):
        comps.append(dsl.add_spells_per_day(amount, levels))

    for bits in (cfg.get("desc_imm") or []):
        comps.extend(dsl.descriptor_immunity_pair(bits))
    for cond in (cfg.get("cond") or []):
        if cond == "Fear":
            comps.extend(dsl.fear_immunity_comps())
        else:
            comps.append(dsl.condition_immunity(cond))

    for bits, val in (cfg.get("die") or {}).items():
        comps.append(dsl.spell_dice_bonus(bits, val))
    for buff_name, cl in (cfg.get("buffs") or {}).items():
        comps.append(dsl.buff_fact(buff_name, cl))
    for rule in (cfg.get("d20_rules") or []):
        comps.append(dsl.modify_d20(rule, rolls=1, take_best=True))
    for mf in (cfg.get("mech_feats") or []):
        comps.append(dsl.add_mechanics_feature(mf))

    if cfg.get("weapon_props"):
        wp = cfg["weapon_props"]
        comps.append(dsl.add_outgoing_physical_property(material=wp.get("material"), alignment=wp.get("alignment")))

    if cfg.get("ranged_touch_atk"):
        descr, val = cfg["ranged_touch_atk"]
        comps.append(dsl.ranged_touch_attack_bonus(val, descr))
    if cfg.get("melee_atk"):
        descr, val = cfg["melee_atk"]
        comps.append(dsl.melee_attack_bonus(val, descr))
    if cfg.get("charge_atk"):
        comps.append(dsl.charge_attack_bonus(cfg["charge_atk"]))
    if cfg.get("extra_attack"):
        comps.append(dsl.buff_extra_attack(cfg["extra_attack"], haste=False))
    if cfg.get("crit_confirm"):
        comps.append(dsl.crit_confirm_bonus(cfg["crit_confirm"]))
    if cfg.get("reduce_twf"):
        comps.append(dsl.two_weapon_penalty_reduce())
    for res_guid, inc_val in (cfg.get("inc_resources") or []):
        comps.append(dsl.increase_resource_amount(res_guid, inc_val))

    for feat_name in (cfg.get("feats") or []):
        fg = spec.NATIVE_FEATS[feat_name]
        comps.append(dsl.add_feature_if_has_fact(fg, fg, not_flag=True))

    return comps


def build_sets(ctx, item_guid_by_slug, v1_guid_by_slug, mechanics_out):
    """Build 5 expansion sets (12 visible set BlueprintFeatures) and return manifest sets list."""
    sets_out = []
    for s in spec.SETS:
        sid = s["id"]
        slug = "set-" + sid.lower()
        tiers_out = []
        for t in s["tiers"]:
            part = t["part"]
            feat_bp = copy.deepcopy(ctx.tpl("tpl_BlueprintFeature.json"))
            feat_bp["AssetId"] = ctx.guid_for(slug, part)
            feat_bp["Data"]["name"] = "%s_%s_Feature" % (sid, part)
            comps = build_feature_components_from_dict(t)

            for aura_cfg in (t.get("auras") or []):
                ac = list(dsl.stat(st, val, descr) for st, val, descr in aura_cfg.get("stats", []))
                if aura_cfg.get("weapon_props"):
                    wp = aura_cfg["weapon_props"]
                    ac.append(dsl.add_outgoing_physical_property(material=wp.get("material"), alignment=wp.get("alignment")))
                aura_c, _ = _make_aura(
                    ctx, slug,
                    "Area_" + aura_cfg["part"],
                    "Carrier_" + aura_cfg["part"],
                    "Effect_" + aura_cfg["part"],
                    aura_cfg["radius"],
                    aura_cfg["icon"],
                    aura_cfg["title_cn"],
                    aura_cfg["title_en"],
                    aura_cfg["desc_zh"],
                    aura_cfg["desc_en"],
                    ac,
                    target=aura_cfg["target"],
                    evil_only=aura_cfg.get("evil_only", False),
                )
                comps.append(aura_c)

            for m in (t.get("mechanics") or []):
                rec = dict(m)
                rec["feature"] = feat_bp["AssetId"]
                rec["slug"] = slug
                rec["item"] = ""
                rec["weapon"] = ""
                if rec.get("kind") == "last_stand_guard" and "guard_buff_cfg" in rec:
                    gc = rec.pop("guard_buff_cfg")
                    g_guid = _make_buff(
                        ctx, slug, gc["part"],
                        gc["name_cn"], gc["name_en"], gc["desc_zh"], gc["desc_en"],
                        gc["icon"],
                        comps=[dsl.unit_health_guard(1)],
                        flags="StayOnDeath",
                    )
                    cd_guid = _make_buff(
                        ctx, slug, gc["part"] + "_cd",
                        gc["name_cn"] + "冷却", gc["name_en"] + " Cooldown",
                        "本场战斗已触发龙鳞护体免死保护。",
                        "Already triggered Dragonscale Ward this combat.",
                        gc["icon"],
                        comps=[],
                        flags="HiddenInUi",
                    )
                    rec["buff"] = g_guid
                    rec["cd_buff"] = cd_guid
                mechanics_out.append(rec)

            ctx.add_loc(slug, part + ".name", t["name_cn"], t["name_en"])
            ctx.add_loc(slug, part + ".desc", t["desc_zh"], t["desc_en"])
            feat_bp["Data"]["Components"] = comps
            feat_bp["Data"]["m_DisplayName"] = ctx.loc_ref(ctx.loc_key(slug, part + ".name"))
            feat_bp["Data"]["m_Description"] = ctx.loc_ref(ctx.loc_key(slug, part + ".desc"))
            feat_bp["Data"]["m_DescriptionShort"] = dsl.empty_loc()
            feat_bp["Data"]["m_Icon"] = dsl.icon(t["icon"])
            feat_bp["Data"]["HideInUI"] = False
            feat_bp["Data"]["HideInCharacterSheetAndLevelUp"] = True
            feat_bp["Data"]["Ranks"] = 1
            feat_bp["Data"]["ReapplyOnLevelUp"] = False
            feat_bp["Data"]["IsClassFeature"] = True
            ctx.write_bp(feat_bp)

            tiers_out.append({
                "count": t["count"],
                "feature": feat_bp["AssetId"],
                "name": t["name_cn"],
            })

        member_guids = [item_guid_by_slug[ms] for ms in s["member_slugs"]]
        wp_guids = [v1_guid_by_slug[ws] for ws in s["weapon_pool_slugs"]]
        sets_out.append({
            "id": sid,
            "name": s["cn"],
            "cn": s["cn"],
            "en": s["en"],
            "member_slugs": list(s["member_slugs"]),
            "member_guids": member_guids,
            "extra_member_guids": [],
            "weapon_pool_slugs": list(s["weapon_pool_slugs"]),
            "weapon_pool_guids": wp_guids,
            "resonance_guids": wp_guids,
            "weapon_pool_cap": s["weapon_pool_cap"],
            "resonance_cap": s["weapon_pool_cap"],
            "require_base_member": s["require_base_member"],
            "tiers": tiers_out,
        })
    return sets_out


ENDURING_SPELLS_GUID = "2f206e6d292bdfb4d981e99dcf08153f"
ENDURING_SPELLS_GREATER_GUID = "13f9269b3b48ae94c896f0371ce5e23c"


def build_commander_enduring(ctx):
    """Build protagonist-only staged Mythic Enduring Spells set resonance features (2pc -> Enduring, 3/4pc -> Greater)."""
    slug = "set-commander-enduring"
    out = {}
    specs = (
        (
            "t1",
            "HEE_CommanderSetEnduring_T1_Feature",
            "指挥官套装共鸣·持久法术",
            "Commander Set Resonance: Enduring Spells",
            "仅主角生效：激活任意 2 件及以上本 Mod 套装时，获得「持久法术」（持续 1 小时及以上的法术延长至 24 小时）。",
            "Main character only: activating any 2-piece set grants Enduring Spells.",
            spec.ICONS["set_grd_2"],
            [dsl.add_feature_if_has_fact(ENDURING_SPELLS_GUID, ENDURING_SPELLS_GUID, not_flag=True)],
        ),
        (
            "t2",
            "HEE_CommanderSetEnduring_T2_Feature",
            "指挥官套装共鸣·高等持久法术",
            "Commander Set Resonance: Greater Enduring Spells",
            "仅主角生效：激活任意 3 件及以上本 Mod 套装时，获得「高等持久法术」（持续 5 分钟及以上的法术延长至 24 小时）。",
            "Main character only: activating any 3+ piece set grants Greater Enduring Spells.",
            spec.ICONS["set_grd_4"],
            [
                dsl.add_feature_if_has_fact(ENDURING_SPELLS_GUID, ENDURING_SPELLS_GUID, not_flag=True),
                dsl.add_feature_if_has_fact(ENDURING_SPELLS_GREATER_GUID, ENDURING_SPELLS_GREATER_GUID, not_flag=True),
            ],
        ),
    )
    for part, name_str, cn, en, dcn, den, icon_guid, comps in specs:
        bp = copy.deepcopy(ctx.tpl("tpl_BlueprintFeature.json"))
        bp["AssetId"] = ctx.guid_for(slug, part)
        bp["Data"]["name"] = name_str
        bp["Data"]["Components"] = list(comps)
        ctx.add_loc(slug, part + ".name", cn, en)
        ctx.add_loc(slug, part + ".desc", dcn, den)
        bp["Data"]["m_DisplayName"] = ctx.loc_ref(ctx.loc_key(slug, part + ".name"))
        bp["Data"]["m_Description"] = ctx.loc_ref(ctx.loc_key(slug, part + ".desc"))
        bp["Data"]["m_DescriptionShort"] = dsl.empty_loc()
        bp["Data"]["m_Icon"] = dsl.icon(icon_guid)
        bp["Data"]["HideInUI"] = False
        bp["Data"]["HideInCharacterSheetAndLevelUp"] = True
        bp["Data"]["Ranks"] = 1
        bp["Data"]["ReapplyOnLevelUp"] = False
        bp["Data"]["IsClassFeature"] = True
        ctx.write_bp(bp)
        out[part] = bp["AssetId"]
    return out
