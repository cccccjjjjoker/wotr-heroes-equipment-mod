p = 'tools/validate.py'
s = open(p, encoding='utf-8').read()

old = '''    kinds = Counter(i["kind"] for i in items)
    check("32 dynasty weapons + 5 static", kinds.get("melee", 0) + kinds.get("staff", 0) == 32 and
          kinds.get("equipment", 0) >= 1, str(dict(kinds)))'''
new = '''    kinds = Counter(i["kind"] for i in items)
    dynasty = [i for i in items if len(i["tiers"]) == 5]
    statics = [i for i in items if i.get("static")]
    check("32 dynasty weapons + 5 static items", len(dynasty) == 32 and len(statics) == 5,
          f"dynasty={len(dynasty)} static={len(statics)} kinds={dict(kinds)}")'''
assert old in s
s = s.replace(old, new)

old = '''    empty_zh = [l["SimpleName"] for l in loc if not (l.get("zhCN") or "").strip()]'''
new = '''    empty_zh = [l["SimpleName"] for l in loc
                if not (l.get("zhCN") or "").strip() and not l["SimpleName"].endswith(".flavor")]'''
assert old in s
s = s.replace(old, new)

start = s.index('    ob = next(i for i in items if i["slug"] == "the-oblivion")')
end = s.index('    # ---- summary')
oblivion = '''    ob = next(i for i in items if i["slug"] == "the-oblivion")
    stages = {t["stage"]: t for t in ob["tiers"]}

    def abilities_of(stage):
        return [(a, bps[a]) for a in stages[stage]["abilities"]]

    def dispel_actions(bp):
        out = []
        find_components(bp, "ContextActionDispelMagic", out)
        return out

    def by_name(stage, needle):
        for guid, bp in abilities_of(stage):
            if needle in (bp.get("name") or ""):
                return bp
        return None

    disp3 = by_name(3, "oblivion_dispel_T3")
    a3 = dispel_actions(disp3) if disp3 else []
    check("oblivion III: single dispel, 1 effect, +2",
          len(a3) == 1 and a3[0].get("m_CountToRemove", {}).get("Value") == 1 and a3[0].get("CheckBonus") == 2,
          str([(a.get("m_CountToRemove", {}).get("Value"), a.get("CheckBonus")) for a in a3]))

    gd4 = by_name(4, "oblivion_greater_dispel_T4")
    a4 = dispel_actions(gd4) if gd4 else []
    check("oblivion IV: greater dispel, 8 effects, +4",
          len(a4) == 1 and a4[0].get("m_CountToRemove", {}).get("Value") == 8 and a4[0].get("CheckBonus") == 4,
          str([(a.get("m_CountToRemove", {}).get("Value"), a.get("CheckBonus")) for a in a4]))

    gd5 = by_name(5, "oblivion_greater_dispel_T5")
    a5 = dispel_actions(gd5) if gd5 else []
    check("oblivion V greater dispel: 8 effects, +6 (d20+41 at CL35)",
          len(a5) == 1 and a5[0].get("m_CountToRemove", {}).get("Value") == 8 and a5[0].get("CheckBonus") == 6,
          str([(a.get("m_CountToRemove", {}).get("Value"), a.get("CheckBonus")) for a in a5]))

    all_dispel = a3 + a4 + a5
    check("oblivion: dispels only strip enemy buffs", all(a.get("OnlyTargetEnemyBuffs") is True for a in all_dispel), "")

    ok_cl = True
    for stage in (3, 4, 5):
        for _guid, ab in abilities_of(stage):
            ranks = []
            find_components(ab, "ContextRankConfig", ranks)
            if not any(r.get("m_StartLevel") == 35 and r.get("m_Max") == 35 for r in ranks):
                ok_cl = False
    check("oblivion: fixed caster level 35 on all three actives", ok_cl, "")

    disj = by_name(5, "oblivion_disjunction_T5")
    around, params = [], []
    if disj:
        find_components(disj, "AbilityTargetsAround", around)
        find_components(disj, "ContextSetAbilityParams", params)
    area_ok = bool(disj) and any(a.get("m_Radius", {}).get("m_Value") == 40.0 and a.get("m_TargetType") == "Enemy"
                                 for a in around) and any(p.get("DC", {}).get("Value") == 38 for p in params) \\
        and disj.get("CanTargetPoint") is True
    check("oblivion V disjunction: 40ft enemy-only ground area, Will DC 38", area_ok,
          f"around={around} params={[p.get('DC') for p in params]}")

    instant = []
    if disj:
        find_components(disj, "AbilityEffectRunAction", instant)
    check("oblivion V disjunction: no instant (non-ground) dispel branch", not instant, str(len(instant)))

    pools = [stages[s].get("pool") for s in (3, 4, 5)]
    check("oblivion shared pool 2/3/3 per rest", pools == [2, 3, 3], str(pools))

'''
s = s[:start] + oblivion + s[end:]

open(p, 'w', encoding='utf-8').write(s)
print('patched validate.py')