p = 'tools/validate.py'
s = open(p, encoding='utf-8').read()
anchor = '    # ---- summary'
assert anchor in s
extra = '''    # ---- staff branch policy ------------------------------------------------------
    dual_problems = []
    for it in dynasty:
        for tier in it["tiers"]:
            modes = tier.get("ability_modes") or []
            if it["slug"] == "the-oblivion":
                if any(m != "fixed" for m in modes):
                    dual_problems.append((it["slug"], tier["stage"], modes))
                continue
            if not tier.get("abilities"):
                continue
            # one prepared branch plus one fixed branch per native spell
            if modes.count("prepared") != modes.count("fixed") or not modes:
                dual_problems.append((it["slug"], tier["stage"], modes))
    check("staff actives carry prepared-book + fixed-item branches", not dual_problems,
          str(dual_problems[:5]))

    branch_problems = []
    for it in dynasty:
        for tier in it["tiers"]:
            for guid, mode in zip(tier.get("abilities") or [], tier.get("ability_modes") or []):
                ranks, params = [], []
                find_components(bps[guid], "ContextRankConfig", ranks)
                find_components(bps[guid], "ContextSetAbilityParams", params)
                if mode == "prepared" and (ranks or params):
                    branch_problems.append((it["slug"], tier["stage"], mode, "fixed CL leaked"))
                if mode == "fixed" and not ranks:
                    branch_problems.append((it["slug"], tier["stage"], mode, "no fixed CL"))
    check("prepared branch keeps caster CL, fixed branch pins its own CL", not branch_problems,
          str(branch_problems[:5]))

    spell_problems = []
    for it in items:
        groups = list(it["tiers"]) if it["tiers"] else ([it["static"]] if it.get("static") else [])
        for tier in groups:
            abil = tier.get("abilities") or []
            spells = tier.get("spell_guids") or []
            if len(abil) != len(spells):
                spell_problems.append((it["slug"], tier.get("stage"), "len mismatch"))
            for sg in spells:
                if sg and sg not in native_guids:
                    spell_problems.append((it["slug"], tier.get("stage"), "unknown native spell", sg))
    check("every branch records its native spell id", not spell_problems, str(spell_problems[:5]))

'''
s = s.replace(anchor, extra + anchor, 1)
open(p, 'w', encoding='utf-8').write(s)
print('validator: staff branch checks added')