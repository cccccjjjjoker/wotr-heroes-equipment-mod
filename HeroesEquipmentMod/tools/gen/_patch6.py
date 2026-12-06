p = 'tools/gen/emit.py'
s = open(p, encoding='utf-8').read()

old = 'def build_ability(it, stage, native_name, uses, fixed_cl, dc, res_guid, special=None, mode="fixed"):'
new = ('def build_ability(it, stage, native_name, uses, fixed_cl, dc, res_guid, special=None, mode="fixed",\n'
       '                  suffix=""):')
assert old in s
s = s.replace(old, new, 1)

old = '''    tag = "ability%d_%s_%s" % (stage, native_name, mode)
    bp["AssetId"] = guid_for(it["slug"], tag)
    bp["Data"]["name"] = "%s_%s_T%d_%s" % (it["slug"], native_name, stage, mode)'''
new = '''    tag = "ability%d_%s_%s%s" % (stage, native_name, mode, suffix)
    bp["AssetId"] = guid_for(it["slug"], tag)
    bp["Data"]["name"] = "%s_%s_T%d_%s%s" % (it["slug"], native_name, stage, mode, suffix)'''
assert old in s
s = s.replace(old, new, 1)

old = '''    loc_field = "abil%d_%s_%s" % (stage, native_name, mode)'''
new = '''    loc_field = "abil%d_%s_%s%s" % (stage, native_name, mode, suffix)'''
assert old in s
s = s.replace(old, new, 1)

# pass a suffix when one tier lists the same native spell twice (two design rows mapped to one donor)
old = '''                for native_name, uses, cl, dc in tier.get("abil", []):
                    try:
                        native_guid = load_native(native_name)["AssetId"]
                        for mode in (("prepared", "fixed") if dual else ("fixed",)):
                            ab = build_ability(it, stage, native_name, uses, cl, dc, res_guid, mode=mode)'''
new = '''                names = [n for n, _u, _c, _d in tier.get("abil", [])]
                for native_name, uses, cl, dc in tier.get("abil", []):
                    suffix = "_c%d" % cl if names.count(native_name) > 1 else ""
                    try:
                        native_guid = load_native(native_name)["AssetId"]
                        for mode in (("prepared", "fixed") if dual else ("fixed",)):
                            ab = build_ability(it, stage, native_name, uses, cl, dc, res_guid,
                                               mode=mode, suffix=suffix)'''
assert old in s
s = s.replace(old, new, 1)

open(p, 'w', encoding='utf-8').write(s)
print('emit.py: duplicate-spell suffix wired')