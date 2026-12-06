import sys

p = 'tools/gen/emit.py'
s = open(p, encoding='utf-8').read()

old = '''    bp["Data"]["m_DisplayName"] = loc_ref(
        loc_key(it["slug"], "abil%d_%s.name" % (stage, native_name)), it["slug"], "AbilityName")
    bp["Data"]["m_Description"] = loc_ref(
        loc_key(it["slug"], "abil%d_%s.desc" % (stage, native_name)), it["slug"], "AbilityDesc")
    add_loc(it["slug"], "abil%d_%s.name" % (stage, native_name),'''
new = '''    loc_field = ("abil%d_%s" % (stage, native_name)) if variant == 0 \\
        else ("abil%d_%s_v%d" % (stage, native_name, variant))
    bp["Data"]["m_DisplayName"] = loc_ref(
        loc_key(it["slug"], loc_field + ".name"), it["slug"], "AbilityName")
    bp["Data"]["m_Description"] = loc_ref(
        loc_key(it["slug"], loc_field + ".desc"), it["slug"], "AbilityDesc")
    add_loc(it["slug"], loc_field + ".name",'''
assert old in s, "loc block not found"
s = s.replace(old, new)

old2 = '''    add_loc(it["slug"], "abil%d_%s.desc" % (stage, native_name),'''
assert old2 in s, "desc loc not found"
s = s.replace(old2, '''    add_loc(it["slug"], loc_field + ".desc",''')

old3 = '''                for native_name, uses, cl, dc in tier.get("abil", []):
                    try:
                        ab = build_ability(it, stage, native_name, uses, cl, dc, res_guid)'''
new3 = '''                for ab_index, (native_name, uses, cl, dc) in enumerate(tier.get("abil", [])):
                    try:
                        ab = build_ability(it, stage, native_name, uses, cl, dc, res_guid, variant=ab_index)'''
assert old3 in s, "caller not found"
s = s.replace(old3, new3)

old4 = '''    comps.extend(uid_comps(tier))'''
new4 = '''    comps.extend(uid_comps(tier))
    # design sheet A39: every dynasty weapon at V rolls the attack roll twice and keeps the better result, 15% of the time
    if stage == 5 and it.get("kind") in ("melee", "staff") and len(it.get("tiers", [])) == 5:
        comps.append(dsl.double_roll_attack(15))'''
assert old4 in s, "buff comps not found"
s = s.replace(old4, new4, 1)

open(p, 'w', encoding='utf-8').write(s)
print('patched emit.py ok')