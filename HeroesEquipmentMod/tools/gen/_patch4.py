p = 'tools/gen/emit.py'
s = open(p, encoding='utf-8').read()

# ---------------------------------------------------------------- build_ability
start = s.index('def build_ability(')
end = s.index('ABILITY_CN = {')
new_fn = '''def build_ability(it, stage, native_name, uses, fixed_cl, dc, res_guid, special=None, mode="fixed"):
    """One staff active.

    mode="prepared": the caster already has this spell in a prepared spellbook, so the spell keeps its
    native scaling and runs on the caster's own caster level / DC (design sheet A3); only the charge cost
    is replaced by this item's pool.
    mode="fixed": item-only branch with the fixed caster level and DC from the design sheet (A4).
    """
    native = load_native(native_name)
    bp = json.loads(json.dumps(native))
    tag = "ability%d_%s_%s" % (stage, native_name, mode)
    bp["AssetId"] = guid_for(it["slug"], tag)
    bp["Data"]["name"] = "%s_%s_T%d_%s" % (it["slug"], native_name, stage, mode)
    drop = ["AbilityResourceLogic"] if mode == "prepared" \\
        else ["AbilityResourceLogic", "ContextRankConfig", "ContextSetAbilityParams"]
    comps = [c for c in bp["Data"].get("Components", [])
             if not any(x in c.get("$type", "") for x in drop)]
    comps.append(dsl.resource_logic(res_guid, uses))
    if mode == "fixed":
        comps.append(dsl.fixed_caster_level(fixed_cl))
        if dc:
            comps.append(dsl.comp("ContextSetAbilityParams", Add10ToDC=False,
                                  CasterLevel=dsl._val(fixed_cl), Concentration=dsl._val(0),
                                  DC=dsl._val(dc)))
    bp["Data"]["Components"] = comps
    loc_field = "abil%d_%s_%s" % (stage, native_name, mode)
    bp["Data"]["m_DisplayName"] = loc_ref(
        loc_key(it["slug"], loc_field + ".name"), it["slug"], "AbilityName")
    bp["Data"]["m_Description"] = loc_ref(
        loc_key(it["slug"], loc_field + ".desc"), it["slug"], "AbilityDesc")
    add_loc(it["slug"], loc_field + ".name",
            "%s：%s" % (it["cn"], native_ability_cn(native_name)),
            "%s: %s" % (it["en"], native_name))
    if mode == "prepared":
        add_loc(it["slug"], loc_field + ".desc",
                "以自身准备法书的施法者等级与豁免 DC 施放%s，消耗 1 次本装备充能。"
                % native_ability_cn(native_name),
                "Cast %s using your own prepared spellbook caster level and DC, spending one charge "
                "of this item." % native_name)
    else:
        add_loc(it["slug"], loc_field + ".desc",
                "以固定施法者等级 %d 施放%s，消耗 1 次本装备充能。"
                % (fixed_cl, native_ability_cn(native_name)),
                "Cast %s at fixed caster level %d, spending one charge of this item."
                % (native_name, fixed_cl))
    return bp


'''
s = s[:start] + new_fn + s[end:]

# ---------------------------------------------------------------- dynasty tier loop
old = '''                abilities = []
                for ab_index, (native_name, uses, cl, dc) in enumerate(tier.get("abil", [])):
                    try:
                        ab = build_ability(it, stage, native_name, uses, cl, dc, res_guid, variant=ab_index)
                        write_bp(ab)
                        abilities.append(ab["AssetId"])
                    except dsl.MissingDonor as exc:
                        problems.append("%s T%d ability %s: %s" % (it["slug"], stage, native_name, exc))'''
new = '''                abilities, modes, spells = [], [], []
                dual = len(it["tiers"]) == 5  # dynasty weapons: prepared-book branch + fixed-item branch
                for native_name, uses, cl, dc in tier.get("abil", []):
                    try:
                        native_guid = load_native(native_name)["AssetId"]
                        for mode in (("prepared", "fixed") if dual else ("fixed",)):
                            ab = build_ability(it, stage, native_name, uses, cl, dc, res_guid, mode=mode)
                            write_bp(ab)
                            abilities.append(ab["AssetId"])
                            modes.append(mode)
                            spells.append(native_guid)
                    except dsl.MissingDonor as exc:
                        problems.append("%s T%d ability %s: %s" % (it["slug"], stage, native_name, exc))'''
assert old in s
s = s.replace(old, new, 1)

old = '''                        dis = build_dispel_ability(it, stage, tag, tier.get("dispel", 0), res_guid)
                        write_bp(dis)
                        abilities.append(dis["AssetId"])'''
new = '''                        dis = build_dispel_ability(it, stage, tag, tier.get("dispel", 0), res_guid)
                        write_bp(dis)
                        abilities.append(dis["AssetId"])
                        modes.append("fixed")  # the oblivion staff is the explicit fixed-item exception
                        spells.append("")'''
assert old in s
s = s.replace(old, new, 1)

old = '''                entry["tiers"].append(dict(stage=stage, level=spec.TIER_LEVELS[stage - 1],
                                           feature=feature["AssetId"], buff=buff["AssetId"],
                                           enchant=ench["AssetId"], abilities=abilities,
                                           pool=tier.get("pool"), resource=res_guid))'''
new = '''                entry["tiers"].append(dict(stage=stage, level=spec.TIER_LEVELS[stage - 1],
                                           feature=feature["AssetId"], buff=buff["AssetId"],
                                           enchant=ench["AssetId"], abilities=abilities,
                                           ability_modes=modes, spell_guids=spells,
                                           pool=tier.get("pool"), resource=res_guid))'''
assert old in s
s = s.replace(old, new, 1)

# ---------------------------------------------------------------- static items
old = '''            abilities = []
            for native_name, uses, cl, dc in tier.get("abil", []):
                try:
                    ab = build_ability(it, 1, native_name, uses, cl, dc, res_guid)
                    write_bp(ab)
                    abilities.append(ab["AssetId"])
                except dsl.MissingDonor as exc:
                    problems.append("%s static ability %s: %s" % (it["slug"], native_name, exc))'''
new = '''            abilities, modes, spells = [], [], []
            for native_name, uses, cl, dc in tier.get("abil", []):
                try:
                    native_guid = load_native(native_name)["AssetId"]
                    ab = build_ability(it, 1, native_name, uses, cl, dc, res_guid, mode="fixed")
                    write_bp(ab)
                    abilities.append(ab["AssetId"])
                    modes.append("fixed")
                    spells.append(native_guid)
                except dsl.MissingDonor as exc:
                    problems.append("%s static ability %s: %s" % (it["slug"], native_name, exc))'''
assert old in s
s = s.replace(old, new, 1)

old = '''            entry["static"] = dict(feature=feature["AssetId"], buff=buff["AssetId"],
                                   enchant=ench["AssetId"], abilities=abilities,
                                   resource=res_guid)'''
new = '''            entry["static"] = dict(feature=feature["AssetId"], buff=buff["AssetId"],
                                   enchant=ench["AssetId"], abilities=abilities,
                                   ability_modes=modes, spell_guids=spells,
                                   resource=res_guid)'''
assert old in s
s = s.replace(old, new, 1)

open(p, 'w', encoding='utf-8').write(s)
print('emit.py: dual staff branches wired')