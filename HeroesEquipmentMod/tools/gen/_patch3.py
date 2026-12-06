p = 'tools/validate.py'
s = open(p, encoding='utf-8').read()
anchor = '    # ---- summary'
assert anchor in s
extra = '''    # ---- deeper structural checks -------------------------------------------------
    native_guids = json.load(open(NATIVE, encoding='utf-8'))
    missing_tables = [k for k, g in VENDOR_TABLE_GUIDS.items() if g not in native_guids]
    check("all seven vendor tables exist in the native game", not missing_tables, str(missing_tables))

    level_problems = []
    for it in dynasty:
        got = [t["level"] for t in it["tiers"]]
        if got != TIER_LEVELS:
            level_problems.append((it["slug"], got))
    check("dynasty tier levels are 1/5/9/13/17", not level_problems, str(level_problems[:5]))

    type_problems = []
    for it in items:
        bp = bps[it["guid"]]
        mtype = (bp.get("m_Type") or "").replace("!bp_", "")
        if not mtype or mtype not in native_guids:
            type_problems.append((it["slug"], "m_Type unresolved", mtype))
            continue
        tname = os.path.basename(native_guids[mtype]).replace(".jbp", "")
        expected = it.get("wtype") or ""
        if expected and expected.lower() not in tname.lower():
            type_problems.append((it["slug"], tname, expected))
    check("every item has a resolvable native weapon/equipment type", not type_problems, str(type_problems[:5]))

    visual_problems = []
    for it in items:
        bp = bps[it["guid"]]
        icon = ((bp.get("m_Icon") or {}).get("guid") or "")
        if not icon:
            visual_problems.append((it["slug"], "icon"))
        if it.get("wtype"):
            model = (((bp.get("m_VisualParameters") or {}).get("m_WeaponModel") or {}).get("AssetId") or "")
            if not model:
                visual_problems.append((it["slug"], "model"))
    check("every item points at a native icon/model", not visual_problems, str(visual_problems[:5]))

    pool_problems = []
    for it in items:
        for tier in it["tiers"]:
            if not tier.get("abilities"):
                continue
            res = tier.get("resource")
            pool = tier.get("pool")
            if not res or res not in bps:
                pool_problems.append((it["slug"], tier["stage"], "missing resource"))
                continue
            base = (((bps[res].get("m_MaxAmount") or {}).get("BaseValue")) or 0)
            if pool and base != pool:
                pool_problems.append((it["slug"], tier["stage"], base, pool))
            for ab in tier["abilities"]:
                logics = []
                find_components(bps[ab], "AbilityResourceLogic", logics)
                if not logics or not all((l.get("m_RequiredResource") or "").replace("!bp_", "") == res
                                         for l in logics):
                    pool_problems.append((it["slug"], tier["stage"], "ability not bound to tier resource"))
    check("staff actives spend their own per-tier pool", not pool_problems, str(pool_problems[:5]))

'''
s = s.replace(anchor, extra + anchor, 1)
open(p, 'w', encoding='utf-8').write(s)
print('extended validate.py')