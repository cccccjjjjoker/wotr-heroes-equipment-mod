"""Equipment metamagic built from the base game's metamagic rod blueprints."""

from copy import deepcopy

import dsl


SANDRO = "greater_maximize_metamagic"
NETHERWORLD = "greater_persistent_metamagic"
EXTEND = "greater_extend_metamagic"
ASHA = "empower_maximize_metamagic"

# Phase 2 & Phase 3 extended metamagic tags
MASTERPIECE = "masterpiece_metamagic"
SANDRO_T3 = "sandro_lesser_metamagic"
HEARTREND_HYMN = "heartrend_hymn_metamagic"
URGASH_T5 = "urgash_fire_metamagic"
TIDES_T5 = "tides_cold_metamagic"
EXTEND_3 = "lesser_extend_metamagic"
EXTEND_5 = "greater_extend_metamagic_5"
ASHA_T3 = "lesser_asha_metamagic"
PERSISTENT_8 = "persistent_sl8_metamagic"
MAXIMIZE_7 = "maximize_sl7_metamagic"
QUICKEN_5 = "quicken_sl5_metamagic"

TAGS = {
    SANDRO, NETHERWORLD, EXTEND, ASHA,
    MASTERPIECE, SANDRO_T3, HEARTREND_HYMN, URGASH_T5, TIDES_T5,
    EXTEND_3, EXTEND_5, ASHA_T3, PERSISTENT_8, MAXIMIZE_7, QUICKEN_5,
}

# The seven entries in the design whitelist with native Persistent eligibility.
FREE_PERSISTENT = (
    "BoneExplosion", "DoomOfServitude", "Exsanguinate", "PitOfDespair",
    "Fear", "FingerOfDeath", "WailOfBanshee",
)
SUPPORT_SPELLS = (
    "Prayer", "DeathWard", "FreedomOfMovement", "HeroismGreater",
    "RemoveFear", "Aid", "FalseLife", "FalseLifeGreater", "Barkskin", "Stoneskin",
    "Heal", "BreathOfLifeCast", "CureLightWoundsMass",
)


def spell_refs(ctx, names):
    refs = []
    for name in names:
        try:
            refs.append("!bp_" + ctx.load_native(name)["AssetId"])
        except Exception:
            pass
    return refs


MODE_ICONS = {
    "MaximizeQuicken": "ee077ba5f8174f148a74c4543e58fac9",     # MaximizeSpellFeat
    "PersistentQuicken": "ed900c6a7b1c40341b9aa325c6068e37",   # QuickenSpellFeat
    "Persistent": "4f9b12a296f30a54b810db86c58e75a3",          # PersistentSpellFeat
    "Persistent8": "4f9b12a296f30a54b810db86c58e75a3",
    "Extend": "b59448ad34101a749af4417750c3aa79",              # ExtendSpellFeat
    "ExtendT3": "b59448ad34101a749af4417750c3aa79",
    "Asha": "ff3f1789267e77f4e83d5e6c3add5de4",                # BolsteredSpellFeat
    "AshaT3": "ff3f1789267e77f4e83d5e6c3add5de4",
    "Support": "65eabd49f60e1db489d49db509235be1",             # ReachSpellFeat
    "SupportHymn": "65eabd49f60e1db489d49db509235be1",
    "Grandmaster": "55fe7baceabf04c4ca1e392b9090c291",         # MetamagicRodMasterpiece
    "EmpowerMaximize": "3c7ea7228ae2fdb4a9a87d7fdf3465cc",     # EmpowerSpellFeat
    "UrgashFire": "3c7ea7228ae2fdb4a9a87d7fdf3465cc",
    "TidesCold": "ee077ba5f8174f148a74c4543e58fac9",
    "SandroT3Max": "ee077ba5f8174f148a74c4543e58fac9",
    "SandroT3Quicken": "ed900c6a7b1c40341b9aa325c6068e37",
    "Maximize7": "ee077ba5f8174f148a74c4543e58fac9",
    "Quicken5": "ed900c6a7b1c40341b9aa325c6068e37",
}


def rod_toggle(ctx, item, mode, flags, cn, en, uses, spell_filter,
               max_sl=10, force_ignore_sr=False, shared_resource=None, per_combat=False):
    slug = item["slug"]
    stem = "StaffRod_" + mode
    if shared_resource is None:
        resource = ctx.build_resource(item, uses, tag=stem + "_Charges")
        ctx.write_bp(resource)
        res_guid = resource["AssetId"]
    else:
        res_guid = shared_resource

    toggle = deepcopy(ctx.load_native("MetamagicRodMasterpieceToggleAbility"))
    toggle["AssetId"] = ctx.guid_for(slug, stem)
    buff = deepcopy(ctx.load_native("MetamagicRodMasterpieceBuff"))
    buff["AssetId"] = ctx.guid_for(slug, stem + "_Buff")

    title_cn = item["cn"] + " · " + cn
    title_en = item["en"] + " · " + en
    restriction_cn = {
        "Support": "仅适用于防死结界、行动自如和高等英雄气概。",
        "SupportHymn": "仅适用于支援增益与治疗法术。",
        "Persistent": "已常驻顽强的白名单法术不消耗次数。",
        "UrgashFire": "仅适用于火焰法术。",
        "TidesCold": "仅适用于寒冷法术。",
        "Grandmaster": "并无视目标法术抗力。",
    }.get(mode, "")
    restriction_en = {
        "Support": "Applies only to Death Ward, Freedom of Movement, and Greater Heroism.",
        "SupportHymn": "Applies only to support and healing spells.",
        "Persistent": "Does not consume uses for passively persistent spells.",
        "UrgashFire": "Applies only to fire spells.",
        "TidesCold": "Applies only to cold spells.",
        "Grandmaster": "Also ignores Spell Resistance.",
    }.get(mode, "")

    period_cn = "每场战斗" if per_combat else "每天"
    period_en = "per combat" if per_combat else "per day"
    ctx.add_loc(slug, stem + ".name", title_cn, title_en)

    if mode == "Grandmaster":
        desc_zh = "赋予持用者%s施放 %d 个强效且极效法术的能力，并无视目标法术抗力。" % (period_cn, uses)
        desc_en = "Grants the ability to cast %d Empowered and Maximized spells %s, ignoring Spell Resistance." % (uses, period_en)
    else:
        mode_short_cn = {
            "MaximizeQuicken": "极效且瞬发",
            "PersistentQuicken": "顽强且瞬发",
            "SandroT3Max": "极效",
            "SandroT3Quicken": "瞬发",
            "Asha": "强效、极效且增效",
            "AshaT3": "强效且增效",
            "Persistent": "顽强",
            "Persistent8": "顽强",
            "Maximize7": "极效",
            "Quicken5": "瞬发",
            "SupportHymn": "延时且极效",
            "UrgashFire": "强效且极效",
            "TidesCold": "极效且顽强",
            "ExtendT3": "延时",
            "Extend": "延时",
            "Support": "延时",
        }.get(mode, cn)
        desc_zh = "赋予持用者%s施放 %d 个%s法术的能力。" % (period_cn, uses, mode_short_cn)
        if max_sl < 10:
            desc_zh += "\n仅适用于不超过 %d 环的法术。" % max_sl
        if restriction_cn:
            desc_zh += "\n" + restriction_cn

        desc_en = "Grants the ability to cast %d %s spells %s." % (uses, en, period_en)
        if max_sl < 10:
            desc_en += "\nApplies to spells of level %d or lower." % max_sl
        if restriction_en:
            desc_en += "\n" + restriction_en

    ctx.add_loc(slug, stem + ".desc", desc_zh, desc_en)
    name = ctx.loc_ref(ctx.loc_key(slug, stem + ".name"), "", "")
    description = ctx.loc_ref(ctx.loc_key(slug, stem + ".desc"), "", "")
    mode_icon = dsl.icon(MODE_ICONS.get(mode))
    for obj, suffix in ((toggle, ""), (buff, "_Buff")):
        obj["Data"].update(
            name=stem + "_" + slug + suffix, m_DisplayName=name, m_Description=description,
        )
        if mode_icon is not None:
            obj["Data"]["m_Icon"] = mode_icon
    toggle["Data"].update(m_Buff="!bp_" + buff["AssetId"], IsOnByDefault=False)
    toggle["Data"]["Components"][0].update(
        SpendType="Never", m_RequiredResource="!bp_" + res_guid,
        m_ResourceCostIncreasingFacts=[], m_ResourceCostDecreasingFacts=[],
    )
    buff["Data"]["m_Flags"] = "HiddenInUi"
    buff["Data"]["Components"][0].update(
        Metamagic=flags, ForceIgnoreSpellResist=bool(force_ignore_sr), MaxSpellLevel=int(max_sl),
        m_RodAbility="!bp_" + toggle["AssetId"], m_AbilitiesWhiteList=spell_filter,
    )
    for blueprint in (buff, toggle):
        ctx.write_bp(blueprint)
    return toggle["AssetId"], res_guid


def keep_charges(ctx, item, key, resources):
    """Persist spent charges through equipment swaps via a hidden native feature."""
    slug = item["slug"]
    holder = deepcopy(ctx.tpl("tpl_BlueprintFeature.json"))
    holder["AssetId"] = ctx.guid_for(slug, key)
    # Deduplicate resource GUIDs while preserving order
    seen, uniq = set(), []
    for guid in resources:
        if guid not in seen:
            seen.add(guid)
            uniq.append(guid)
    holder["Data"].update(
        name=slug + ("_RodCharges" if key == "rod_charges" else "_" + key),
        HideInUI=True, HideInCharacterSheetAndLevelUp=True,
        IsClassFeature=True, ReapplyOnLevelUp=False, Ranks=1,
        m_DisplayName=dsl.empty_loc(), m_Description=dsl.empty_loc(), m_Icon=None,
        Components=[dsl.ability_resources(guid) for guid in uniq],
    )
    ctx.write_bp(holder)
    component_name = "$StaffRodCharges$" if key == "rod_charges" else "$EquipmentCharges$"
    return dsl.comp("AddFeatureOnApply", name=component_name, m_Feature="!bp_" + holder["AssetId"])


def build_tier(ctx, item, stage, tags):
    """Build all metamagic toggles & charges for one item tier, keeping unique holders."""
    toggles = []
    resources = []
    components = []
    free_persistent = []
    has_old_t5_rod = any(t in (SANDRO, NETHERWORLD, EXTEND, ASHA) for t in tags)

    for tag in tags:
        if tag == SANDRO:
            for m in (
                ("MaximizeQuicken", "Maximize, Quicken", "极效＋瞬发", "Maximize + Quicken", 3, []),
                ("PersistentQuicken", "Persistent, Quicken", "顽强＋瞬发", "Persistent + Quicken", 3, []),
            ):
                tg, rs = rod_toggle(ctx, item, *m)
                toggles.append(tg)
                resources.append(rs)
        elif tag == SANDRO_T3:
            # Shared 1/rest pool for Maximize OR Quicken at Tier III
            shared_bp = ctx.build_resource(item, 1, tag="StaffRod_SandroT3_Charges")
            ctx.write_bp(shared_bp)
            s_guid = shared_bp["AssetId"]
            for mode, flags, cn, en in (
                ("SandroT3Max", "Maximize", "极效（小充能池）", "Maximize (Lesser Pool)"),
                ("SandroT3Quicken", "Quicken", "瞬发（小充能池）", "Quicken (Lesser Pool)"),
            ):
                tg, rs = rod_toggle(ctx, item, mode, flags, cn, en, 1, [], shared_resource=s_guid)
                toggles.append(tg)
                resources.append(rs)
        elif tag == ASHA:
            tg, rs = rod_toggle(ctx, item, "Asha", "Empower, Maximize, Bolstered", "强效＋极效＋增效",
                                "Empower + Maximize + Bolster", 4, [])
            toggles.append(tg)
            resources.append(rs)
        elif tag == ASHA_T3:
            tg, rs = rod_toggle(ctx, item, "AshaT3", "Empower, Bolstered", "小八蛇（强效＋增效）",
                                "Lesser Eightfold (Empower + Bolster)", 2, [])
            toggles.append(tg)
            resources.append(rs)
        elif tag == NETHERWORLD:
            free_persistent = spell_refs(ctx, FREE_PERSISTENT)
            tg, rs = rod_toggle(ctx, item, "Persistent", "Persistent", "顽强", "Persistent", 3, free_persistent)
            toggles.append(tg)
            resources.append(rs)
        elif tag == MASTERPIECE:
            tg, rs = rod_toggle(ctx, item, "Grandmaster", "Empower, Maximize",
                                "宗师权杖（强效＋极效＋无视法抗）", "Grandmaster (Empower + Maximize + Ignore SR)",
                                3, [], max_sl=10, force_ignore_sr=True)
            toggles.append(tg)
            resources.append(rs)
        elif tag == HEARTREND_HYMN:
            sup = spell_refs(ctx, SUPPORT_SPELLS)
            tg, rs = rod_toggle(ctx, item, "SupportHymn", "Extend, Maximize", "悲歌大赞美诗（延时＋极效）",
                                "Heartrending Hymn (Extend + Maximize)", 4, sup)
            toggles.append(tg)
            resources.append(rs)
        elif tag == URGASH_T5:
            tg, rs = rod_toggle(ctx, item, "UrgashFire", "Empower, Maximize", "深渊火焰（强效＋极效）",
                                "Abyssal Fire (Empower + Maximize)", 2, [], per_combat=True)
            toggles.append(tg)
            resources.append(rs)
        elif tag == TIDES_T5:
            tg, rs = rod_toggle(ctx, item, "TidesCold", "Maximize, Persistent", "寒潮极效（极效＋顽强）",
                                "Tidal Cold (Maximize + Persistent)", 2, [], per_combat=True)
            toggles.append(tg)
            resources.append(rs)
        elif tag == EXTEND_3:
            tg, rs = rod_toggle(ctx, item, "ExtendT3", "Extend", "长效延时", "Lesser Extend", 3, [])
            toggles.append(tg)
            resources.append(rs)
        elif tag in (EXTEND, EXTEND_5):
            if item["slug"] == "heartrending-song":
                tg, rs = rod_toggle(ctx, item, "Support", "Extend", "名单延时", "Extend Support Spells",
                                    3, spell_refs(ctx, SUPPORT_SPELLS))
            else:
                uses = 5 if tag == EXTEND_5 else 3
                tg, rs = rod_toggle(ctx, item, "Extend", "Extend", "延时", "Extend", uses, [])
            toggles.append(tg)
            resources.append(rs)
        elif tag == PERSISTENT_8:
            tg, rs = rod_toggle(ctx, item, "Persistent8", "Persistent", "顽强（≤8环）",
                                "Persistent (<=8th)", 3, [], max_sl=8)
            toggles.append(tg)
            resources.append(rs)
        elif tag == MAXIMIZE_7:
            tg, rs = rod_toggle(ctx, item, "Maximize7", "Maximize", "极效（≤7环）",
                                "Maximize (<=7th)", 3, [], max_sl=7)
            toggles.append(tg)
            resources.append(rs)
        elif tag == QUICKEN_5:
            tg, rs = rod_toggle(ctx, item, "Quicken5", "Quicken", "瞬发（≤5环）",
                                "Quicken (<=5th)", 2, [], max_sl=5)
            toggles.append(tg)
            resources.append(rs)

    holder_key = "rod_charges" if (stage == 5 and has_old_t5_rod) else ("rod_charges_T%d" % stage)
    if resources:
        components.append(keep_charges(ctx, item, holder_key, resources))
    if toggles:
        components.append(dsl.add_facts(*toggles))
    if free_persistent:
        components.append(dsl.comp(
            "AutoMetamagic", name="$StaffRodFreePersistent$", m_AllowedAbilities="SpellOnly",
            Metamagic="Persistent", Abilities=free_persistent, Once=False, MaxSpellLevel=10,
            School="None", Descriptor={"m_IntValue": 0}, CheckSpellbook=False, m_Spellbook=None,
            m_IncludeClasses=[], m_ExcludeClasses=[],
        ))
    return components, resources


def build(ctx, item, tag, stage=5):
    comps, _res = build_tier(ctx, item, stage, [tag])
    return comps
