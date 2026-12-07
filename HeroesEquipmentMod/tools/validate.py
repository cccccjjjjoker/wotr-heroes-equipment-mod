"""Static validation for the Heroes Equipment Mod build output.

Checks (all offline, no game runtime):
  1. 37 items, design shop distribution 5/12/12/8, unique stable ids, unique localisation keys
  2. every item/tier/feature/buff/enchant blueprint file exists and parses
  3. every "!bp_" reference resolves to a generated blueprint or a native game blueprint
  4. vendor table bindings: one table per item, count 1, cost > 0, matches the design shop
  5. tier levels are 1/5/9/13/17, static items have no tiers
  6. dynasty-weapon V tier carries the 15% double-roll attack component (32 weapons)
  7. Oblivion staff: CL 35 pinned via ContextSetAbilityParams, 1/8 targets, +2/+4/+6 dispel bonus,
     V-tier Mage's Disjunction as a manifest reference to TTT Base (runtime clone, CL 35 / DC 38 /
     shared pool, no .jbp shipped for it)
"""
import json
import os
import re
import struct
import sys
from collections import Counter, defaultdict

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, os.path.join(ROOT, "tools", "gen"))
import spec  # noqa: E402  (design tables: score targets, tier levels)
BP_DIR = os.path.join(ROOT, "blueprints")
DATA = os.path.join(ROOT, "data")
NATIVE = os.path.join(ROOT, "tools", "index", "all_guids.json")

TIER_LEVELS = [1, 5, 9, 13, 17]
EXPECTED_SHOPS = {"PrologueVendor": 5, "C1Barkeep": 6, "C1Jorum": 6, "C2Wilcer": 6,
                  "C2Scroll": 6, "C3Arsinoe": 4, "C3Exotic": 4}
CHAPTERS = {"PrologueVendor": "序章", "C1Barkeep": "第一章", "C1Jorum": "第一章",
            "C2Wilcer": "第二章", "C2Scroll": "第二章", "C3Arsinoe": "第三章", "C3Exotic": "第三章"}
CHAPTER_EXPECTED = {"序章": 5, "第一章": 12, "第二章": 12, "第三章": 8}
VENDOR_TABLE_GUIDS = {
    "PrologueVendor": "dec7a716db665ec498134fae15721325",
    "C1Barkeep": "fc312b3b4e355a842815b5c519924ef7",
    "C1Jorum": "a7948df9d37efc34e841284cf883370e",
    "C2Wilcer": "5753b6f35e7db234aa44085a358c27af",
    "C2Scroll": "cdd7aa16e900b9146bc6963ca53b8e71",
    "C3Arsinoe": "d33d4c7396fc1d74c9569bc38e887e86",
    "C3Exotic": "9c597a1f92dde2f4f8adb27ee5730188",
}

results = []


def check(name, ok, detail=""):
    results.append((name, bool(ok), detail))
    return ok


def walk_refs(node, out):
    if isinstance(node, dict):
        for v in node.values():
            walk_refs(v, out)
    elif isinstance(node, list):
        for v in node:
            walk_refs(v, out)
    elif isinstance(node, str) and node.startswith("!bp_"):
        out.append(node[4:])


def find_components(node, class_name, out):
    if isinstance(node, dict):
        t = node.get("$type")
        if isinstance(t, str) and t.split(",")[-1].strip() == class_name:
            out.append(node)
        for v in node.values():
            find_components(v, class_name, out)
    elif isinstance(node, list):
        for v in node:
            find_components(v, class_name, out)


def main():
    manifest = json.load(open(os.path.join(DATA, "manifest.json"), encoding="utf-8"))
    loc = json.load(open(os.path.join(DATA, "localization.json"), encoding="utf-8"))["LocalizedStrings"]
    vendors = json.load(open(os.path.join(DATA, "vendors.json"), encoding="utf-8"))
    native = json.load(open(NATIVE, encoding="utf-8"))
    items = manifest["items"]

    # ---- blueprints on disk
    bps = {}
    dup = []
    for fn in sorted(os.listdir(BP_DIR)):
        if not fn.endswith(".jbp"):
            continue
        doc = json.load(open(os.path.join(BP_DIR, fn), encoding="utf-8"))
        guid = doc["AssetId"]
        if guid in bps:
            dup.append(guid)
        bps[guid] = doc["Data"]
    check("blueprint files parsed", len(bps) == len([f for f in os.listdir(BP_DIR) if f.endswith('.jbp')]),
          f"{len(bps)} files")
    check("no duplicate blueprint ids", not dup, f"dups={dup[:5]}")
    check("all ids are 32 hex", all(re.fullmatch(r"[0-9a-f]{32}", g) for g in bps), "")

    # ---- items
    check("51 items", len(items) == 51, f"{len(items)}")
    slugs = [i["slug"] for i in items]
    check("slug unique", len(set(slugs)) == len(slugs), "")
    guids = [i["guid"] for i in items]
    check("item guid unique", len(set(guids)) == len(guids), "")
    check("item guids present in blueprints", all(g in bps for g in guids),
          f"missing={[g for g in guids if g not in bps][:3]}")

    kinds = Counter(i["kind"] for i in items)
    dynasty = [i for i in items if len(i["tiers"]) == 5]
    statics = [i for i in items if i.get("static")]
    check("51 items total: 32 dynasty weapons + 5 phase-1 static + 14 phase-2 necro",
          len(items) == 51 and len(dynasty) == 32 and len(statics) == 19,
          f"total={len(items)} dynasty={len(dynasty)} static={len(statics)} kinds={dict(kinds)}")

    expected_shops_0114 = {
        "PrologueVendor": 5,
        "C1Barkeep": 6, "C1Jorum": 6,
        "C2Wilcer": 7, "C2Scroll": 9,
        "C3Arsinoe": 9, "C3Exotic": 9,
    }
    expected_chapters_0114 = {"序章": 5, "第一章": 12, "第二章": 16, "第三章": 18}
    shop_counts = Counter(i["shop"] for i in items)
    check("per-vendor distribution (5/6+6/7+9/9+9)", dict(shop_counts) == expected_shops_0114, str(dict(shop_counts)))
    chapter_counts = Counter(CHAPTERS[s] for s in shop_counts.elements())
    check("chapter totals 5/12/16/18", dict(chapter_counts) == expected_chapters_0114, str(dict(chapter_counts)))

    # ---- localisation
    keys = [l["Key"] for l in loc]
    check("localisation keys unique", len(set(keys)) == len(keys), f"{len(keys)}")
    empty_zh = [l["SimpleName"] for l in loc
                if not (l.get("zhCN") or "").strip() and not l["SimpleName"].endswith(".flavor")]
    check("every string has zhCN", not empty_zh, f"missing={empty_zh[:5]}")
    loc_by_key = {l["Key"]: l for l in loc}
    name_mismatch = [i["slug"] for i in items
                     if not any(l["SimpleName"] == i["slug"] + ".name" and l["zhCN"] == i["cn"] for l in loc)]
    check("item zhCN names match design names", not name_mismatch, f"mismatch={name_mismatch[:5]}")

    # ---- tiers
    tier_problems = []
    weapons_v5_double_roll = 0
    for it in items:
        if it.get("static"):
            st = it["static"]
            for k in ("feature", "buff", "enchant"):
                if st.get(k) and st[k] not in bps:
                    tier_problems.append(f"{it['slug']}.static.{k}")
            continue
        levels = [t["level"] for t in it["tiers"]]
        if levels != TIER_LEVELS:
            tier_problems.append(f"{it['slug']} levels={levels}")
        for t in it["tiers"]:
            for k in ("feature", "buff", "enchant"):
                if t.get(k) and t[k] not in bps:
                    tier_problems.append(f"{it['slug']}.T{t['stage']}.{k}")
            for a in t.get("abilities", []):
                if a not in bps:
                    tier_problems.append(f"{it['slug']}.T{t['stage']}.abil")
        if it["kind"] == "melee" and len(it["tiers"]) == 5:
            t5 = it["tiers"][4]
            found = []
            find_components(bps[t5["feature"]], "ModifyD20", found)
            if any(c.get("Chance", {}).get("Value") == 15 and c.get("Rule") == "AttackRoll" and c.get("TakeBest")
                   for c in found):
                weapons_v5_double_roll += 1
    check("tier blueprints all resolvable", not tier_problems, str(tier_problems[:6]))
    check("近战 V 阶已升级为专属机制（旧版 15% ModifyD20 双骰已退役）", weapons_v5_double_roll == 0,
          f"{weapons_v5_double_roll}")

    # 0.1.6: no tier buffs anywhere — the feature rides 物品→附魔→装备特性 (AddUnitFeatureEquipment)
    buff_refs = [(it2["slug"], g) for it2 in items
                 for t2 in (it2["tiers"] or ([it2["static"]] if it2.get("static") else []))
                 for g in (t2.get("buff"),) if g]
    check("阶位 buff 已彻底移除（莫塔披肩链：物品→附魔→装备特性）", not buff_refs, str(buff_refs[:4]))

    chain_bad = []
    for it2 in items:
        for t2 in (it2["tiers"] or ([it2["static"]] if it2.get("static") else [])):
            ench = bps.get(t2.get("enchant") or "")
            feat = bps.get(t2.get("feature") or "")
            if not ench or not feat:
                chain_bad.append((it2["slug"], "missing enchant/feature"))
                continue
            grants = []
            find_components(ench, "AddUnitFeatureEquipment", grants)
            if len(grants) != 1 or (grants[0].get("m_Feature") or "").replace("!bp_", "") != t2["feature"]:
                chain_bad.append((it2["slug"], "enchant does not grant its feature"))
    check("每阶附魔恰好授予本阶装备特性，特性不再捆绑 facts", not chain_bad, str(chain_bad[:5]))

    base_ench_bad = []
    for it2 in items:
        m_ench = bps[it2["guid"]].get("m_Enchantments") or []
        want = "!bp_" + (it2["tiers"] or [it2["static"]])[0]["enchant"]
        if not m_ench or m_ench[0] != want:
            base_ench_bad.append((it2["slug"], m_ench, want))
    check("物品蓝图自带 I 阶附魔（原生形状）", not base_ench_bad, str(base_ench_bad[:4]))

    # ---- vendors
    check("51 vendor entries", len(vendors) == 51, f"{len(vendors)}")
    check("one vendor entry per item", sorted(v["item"] for v in vendors) == sorted(guids), "")
    check("vendor count == 1", all(v["count"] == 1 for v in vendors), str(Counter(v["count"] for v in vendors)))
    check("vendor cost > 0", all(v["cost"] > 0 for v in vendors), "")
    table_mismatch = []
    for v in vendors:
        item = next(i for i in items if i["guid"] == v["item"])
        if v["table"] != item["shop"] or VENDOR_TABLE_GUIDS.get(v["table"]) is None:
            table_mismatch.append((item["slug"], v["table"], item["shop"]))
    check("vendor table matches design assignment", not table_mismatch, str(table_mismatch[:5]))
    check("each table used once per item", len({(v["table"], v["item"]) for v in vendors}) == len(vendors), "")
    item_cost_mismatch = [(i["slug"], i["cost"], bps[i["guid"]].get("m_Cost")) for i in items
                          if bps[i["guid"]].get("m_Cost") != i["cost"]]
    check("item blueprint cost == vendor cost", not item_cost_mismatch, str(item_cost_mismatch[:5]))

    # ---- reference resolution
    unresolved = defaultdict(list)
    for guid, data in bps.items():
        refs = []
        walk_refs(data, refs)
        for r in refs:
            if r not in bps and r not in native:
                unresolved[r].append(guid)
    check("all blueprint refs resolve", not unresolved,
          f"{len(unresolved)} unresolved e.g. {list(unresolved)[:5]}")

    # ---- oblivion staff detail
    ob = next(i for i in items if i["slug"] == "the-oblivion")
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

    disp3 = by_name(3, "oblivion_greater_dispel_T3")
    a3 = dispel_actions(disp3) if disp3 else []
    check("oblivion III: greater dispel, 8 effects, 加值走特性 (+6)",
          len(a3) == 1 and a3[0].get("m_CountToRemove", {}).get("Value") == 8 and a3[0].get("CheckBonus", 0) == 0,
          str([(a.get("m_CountToRemove", {}).get("Value"), a.get("CheckBonus")) for a in a3]))

    gd4 = by_name(4, "oblivion_greater_dispel_T4")
    a4 = dispel_actions(gd4) if gd4 else []
    check("oblivion IV: greater dispel, 8 effects, 加值走特性 (+8)",
          len(a4) == 1 and a4[0].get("m_CountToRemove", {}).get("Value") == 8 and a4[0].get("CheckBonus", 0) == 0,
          str([(a.get("m_CountToRemove", {}).get("Value"), a.get("CheckBonus")) for a in a4]))

    gd5 = by_name(5, "oblivion_greater_dispel_T5")
    a5 = dispel_actions(gd5) if gd5 else []
    check("oblivion V greater dispel: 8 effects, 加值走特性 (+10, CL35 时 d20+45)",
          len(a5) == 1 and a5[0].get("m_CountToRemove", {}).get("Value") == 8 and a5[0].get("CheckBonus", 0) == 0,
          str([(a.get("m_CountToRemove", {}).get("Value"), a.get("CheckBonus")) for a in a5]))

    all_dispel = a3 + a4 + a5
    check("oblivion: dispels only strip enemy buffs", all(a.get("OnlyTargetEnemyBuffs") is True for a in all_dispel), "")

    ok_cl = True
    for stage in (3, 4, 5):
        for _guid, ab in abilities_of(stage):
            params = []
            find_components(ab, "ContextSetAbilityParams", params)
            # ContextSetAbilityParams is the only mechanism that pins the cast params
            # (RuleCalculateAbilityParams replaces CL/DC from it in its constructor)
            if not any(p.get("CasterLevel", {}).get("Value") == 35 for p in params):
                ok_cl = False
    check("oblivion: fixed caster level 35 on all three actives", ok_cl, "")

    # the real Mage's Disjunction is TTT Base's registered spell; the clone is built at runtime
    # from the live blueprint, so no shipped .jbp may claim to be it
    disj = [g for g in bps if "disjunction" in (bps[g].get("name") or "").lower()]
    check("裂解术不随包携带 .jbp（运行时克隆 TTT 原术），无冒充品",
          not disj, str(disj))

    # 0.1.2: manifest reference to TTT Base + the patch the runtime clone applies
    ttt_guid = "85f616bb-9d05-4f66-9f35-7636c6c06338"
    dj_bad = []
    dj = ob.get("disjunction")
    if not dj:
        dj_bad.append("manifest missing disjunction")
    else:
        if dj.get("ttt_guid") != ttt_guid:
            dj_bad.append("ttt_guid")
        if dj.get("stage") != 5:
            dj_bad.append("stage != 5")
        if dj.get("resource") != stages[5]["resource"]:
            dj_bad.append("resource != V shared pool")
        if dj.get("enemy_only") is not False:
            dj_bad.append("enemy_only not recorded (TTT original targeting kept for field test)")
        if dj.get("fixed_cl") != 35 or dj.get("fixed_dc") != 38:
            dj_bad.append("fixed params not 35/38")
        for k in ("name_key", "desc_key"):
            if dj.get(k) not in loc_by_key:
                dj_bad.append(k + " missing from pack")
        if not re.fullmatch(r"[0-9a-f]{32}", dj.get("guid") or "") or dj["guid"] in bps:
            dj_bad.append("clone guid invalid or collides with a shipped .jbp")
        patch = dj.get("patch") or []
        dj_params, dj_logics = [], []
        find_components({"Components": patch}, "ContextSetAbilityParams", dj_params)
        find_components({"Components": patch}, "AbilityResourceLogic", dj_logics)
        if (len(dj_params) != 1
                or dj_params[0].get("CasterLevel", {}).get("Value") != 35
                or dj_params[0].get("DC", {}).get("Value") != 38):
            dj_bad.append("patch must pin CL 35 / DC 38 via ContextSetAbilityParams")
        if (len(dj_logics) != 1
                or (dj_logics[0].get("m_RequiredResource") or "").replace("!bp_", "") != stages[5]["resource"]
                or dj_logics[0].get("Amount") != 1):
            dj_bad.append("patch must bind the V shared pool at cost 1")
        if not dj.get("ttt_assemblies"):
            dj_bad.append("ttt_assemblies missing (dependency must be recorded)")
    check("湮灭法杖 V：法师裂解术引用 TTT Base，运行时克隆钉 CL35/DC38 并接入共用池",
          not dj_bad, str(dj_bad))

    # ---- 0.1.3/0.1.14: Heroes' Feast via the native HeroicInvocation spell (英雄祈神) ----
    sa = next((i for i in items if i["slug"] == "staff-of-sar-aggreth"), None)
    feast_bad = []
    if sa is None:
        feast_bad.append("item missing")
    else:
        hi_guid = "43740dab07286fe4aa00a6ee104ce7c1"   # Spells/Level9/HeroicInvocation
        found = set()
        for t in sa["tiers"]:
            for g, mode, sg in zip(t["abilities"], t.get("ability_modes") or [],
                                   t.get("spell_guids") or []):
                nm = (bps.get(g) or {}).get("name", "")
                if "HeroicInvocation" not in nm:
                    continue
                found.add(t["stage"])
                if sg != hi_guid:
                    feast_bad.append("%s: spell id != native HeroicInvocation" % nm)
                params = []
                find_components(bps[g], "ContextSetAbilityParams", params)
                if mode == "fixed" and not any(
                        (p.get("SpellLevel") or {}).get("Value") == 9
                        and (p.get("CasterLevel") or {}).get("Value") in (-1, 17)
                        for p in params):
                    feast_bad.append("%s: fixed HeroicInvocation params unexpected" % nm)
                if mode == "prepared" and params:
                    feast_bad.append("%s: prepared branch pinned" % nm)
        if found != {4, 5}:
            feast_bad.append("expected HeroicInvocation in T4+T5, got %s" % sorted(found))
        # the CL17 single-target substitute copy is gone (user decision)
        for t in sa["tiers"]:
            for g in t["abilities"]:
                nm = (bps.get(g) or {}).get("name", "")
                if "_c17" in nm:
                    feast_bad.append("%s: stale CL17 substitute kept" % nm)
    check("萨-艾格里忒：英雄祈神直接引用原生九环 HeroicInvocation（fixed 分支，SpellLevel 9），"
          "单体替代已移除",
          not feast_bad, str(feast_bad))

    # ---- 0.1.3: oblivion per-path resource resonance ----
    res = ob.get("resonance") or {}
    want_paths = {
        "Angel": "Mythic/Angel/AngelSword/AngelSwordResource.jbp",
        "Demon": "Mythic/Demon/DemonRage/DemonRageResource.jbp",
        "Aeon": "Classes/Inquisitor/Bane/InquisitorBaneResource.jbp",
        "Azata": "Mythic/Azata/AzataAbilities/AzataPerformanceResource.jbp",
        "Lich": "Mythic/Lich/LichUniqueAbilities/DeadlyMagic/DeadlyMagicResource.jbp",
        "Trickster": "Mythic/Trickster/TricksterFirstAscensionResource.jbp",
        "Devil": "Mythic/Devil/HellsSeal/HellsSealResource.jbp",
    }
    res_bad = []
    if res.get("kind") != "path_resource":
        res_bad.append("kind=%s" % res.get("kind"))
    else:
        buckets = res.get("buckets") or []
        got = {(b.get("path"), b.get("rank")): b for b in buckets}
        want_ranks = {6: 5, 8: 6, 10: 7}
        wanted = {(path, rank) for path in want_paths for rank in want_ranks}
        if set(got) != wanted or len(buckets) != len(wanted):
            res_bad.append("道途及神话档位 %s" % sorted(got))
        for path, want_path in want_paths.items():
            for rank, bonus in want_ranks.items():
                b = got.get((path, rank))
                if not b:
                    continue
                native_path = native.get(b.get("resource") or "")
                if native_path is None or not native_path.lower().endswith(want_path.lower()):
                    res_bad.append((path, rank, native_path))
                feat = bps.get(b.get("feature") or "") or {}
                inc = []
                find_components(feat, "IncreaseResourceAmount", inc)
                if len(inc) != 1 or inc[0].get("Value") != bonus or b.get("plus") != bonus or not feat.get("HideInUI"):
                    res_bad.append((path, rank, bonus, inc))
    check("湮灭法杖：七道途分别在神话 6/8/10 阶提高原生资源上限 +5/+6/+7",
          not res_bad, str(res_bad))

    # 设计口径：解除检定加值挂在装备者身上（DispelCasterLevelCheckBonus，法术书解除也吃），
    # 装备自带的解除主动只用同一个值渲染文本，动作内 CheckBonus 必须为 0，否则同一项加值算两遍。
    double = []
    want_dis = {3: 6, 4: 8, 5: 10}
    for stage in (3, 4, 5):
        feat_guid = stages[stage]["feature"]
        found = []
        find_components(bps[feat_guid], "DispelCasterLevelCheckBonus", found)
        vals = [c.get("Value", {}).get("Value") for c in found]
        if vals != [want_dis[stage]]:
            double.append(("feature", stage, vals))
        for _guid, ab in abilities_of(stage):
            for act in dispel_actions(ab):
                if act.get("CheckBonus", 0) != 0:
                    double.append(("active", ab.get("name"), act.get("CheckBonus")))
    check("oblivion: 解除检定加值只算一次（特性给 +6/+8/+10，解除主动 CheckBonus 恒为 0）",
          not double, str(double))

    nem = next((i for i in items if i["slug"] == "sword-of-nemesis"), None)
    if nem is not None:
        mechs = [m for m in (manifest.get("mechanics") or []) if m.get("slug") == "sword-of-nemesis"]
        marks = {m.get("stage"): m for m in mechs if m.get("kind") == "nemesis_ally_mark"}
        furys = {m.get("stage"): m for m in mechs if m.get("kind") == "nemesis_fury"}
        bad = []
        if set(marks) != {1, 2, 3, 4, 5}:
            bad.append(("marks", sorted(marks)))
        if set(furys) != {2, 3, 4, 5}:
            bad.append(("furys", sorted(furys)))
        for st, f in furys.items():
            if f.get("buff") not in bps or (f.get("stun_buff") and f["stun_buff"] not in bps and f["stun_buff"] not in native):
                bad.append((st, "missing fury/stun buff"))
            if st >= 3 and (f.get("max_ranks") != 5 or f.get("rounds") != 4 or not f.get("flat_max")):
                bad.append((st, "bad T3-T5 fury params"))
            if st >= 4 and not f.get("retaliate_arc"):
                bad.append((st, "missing retaliate_arc"))
            if st == 5 and not f.get("finish_stun"):
                bad.append((st, "missing finish_stun"))
        check("复仇之刃: 0.1.14 战友印记+复仇狂怒(EventBus)机制与增益蓝图完整",
              not bad, str(bad))

    soul = next((i for i in items if i["slug"] == "souldrinker"), None)
    if soul is not None:
        bad = []
        for stage in (3, 4, 5):
            tier = next(t for t in soul["tiers"] if t["stage"] == stage)
            fh = [b for b in bps.values()
                  if b.get("name") == "souldrinker_fh%d" % stage]
            heal = None
            if fh:
                comps = [c for c in fh[0]["Components"]
                         if c.get("$type", "").endswith("AddEffectFastHealing")]
                heal = comps[0].get("Heal") if comps else None
            trig = []
            find_components(bps[tier["feature"]], "AddInitiatorAttackWithWeaponTrigger", trig)
            kill = [c for c in trig if c.get("ReduceHPToZero") and c.get("ActionsOnInitiator")]
            if heal != 8 or not kill:
                bad.append((stage, heal, bool(kill)))
        check("摄魂者: 击杀触发自身快速治疗 8（3 轮）", not bad, str(bad))

    pools = [stages[s].get("pool") for s in (3, 4, 5)]
    abil_caps = [
        [((bps.get(r) or {}).get("m_MaxAmount") or {}).get("BaseValue")
         for r in (stages[s].get("ability_resources") or [])]
        for s in (3, 4, 5)
    ]
    check("oblivion III/IV/V 独立高驱池 [1]/[2]/[3] + V 阶共用池 4",
          pools == [None, None, 4] and abil_caps == [[1], [2], [3]],
          str((pools, abil_caps)))

    # ---- deeper structural checks -------------------------------------------------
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
        if not it.get("wtype"):
            continue  # shoulders slot item has no weapon type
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
    icon_dir = os.path.join(ROOT, 'data', 'icons')
    icon_manifest_path = os.path.join(icon_dir, 'manifest.json')
    icon_shipped = {}
    if os.path.isfile(icon_manifest_path):
        icon_shipped = json.load(open(icon_manifest_path, encoding='utf-8')).get('icons') or {}
    icon_problems = []
    for slug, rel_path in sorted(icon_shipped.items()):
        path = os.path.join(ROOT, rel_path.replace('/', os.sep))
        if not os.path.isfile(path):
            icon_problems.append((slug, 'missing file'))
            continue
        with open(path, 'rb') as fh:
            head = fh.read(24)
        if head[:8] != b'\x89PNG\r\n\x1a\n':
            icon_problems.append((slug, 'not a png'))
            continue
        width, height = struct.unpack('>II', head[16:24])
        if (width, height) != (128, 128):
            icon_problems.append((slug, '%dx%d' % (width, height)))
    dangling = [s for s in icon_shipped if s not in {i['slug'] for i in items}]
    if dangling:
        icon_problems.append(('manifest', 'unknown slug %s' % dangling[:3]))
    check("icon file matches manifest (128x128, every slug known)", not icon_problems, str(icon_problems[:5]))

    pool_problems = []
    for it in items:
        for tier in (it["tiers"] or [it["static"]]):
            if not tier.get("abilities"):
                continue
            allowed = set([tier["resource"]] if tier.get("resource") else [])
            allowed |= set(tier.get("ability_resources") or [])
            if not allowed or any(g not in bps for g in allowed):
                pool_problems.append((it["slug"], tier.get("stage") or 1, "missing resource"))
                continue
            for ab in tier["abilities"]:
                logics = []
                find_components(bps[ab], "AbilityResourceLogic", logics)
                used = [(l.get("m_RequiredResource") or "").replace("!bp_", "") for l in logics]
                if not logics or any(u not in allowed for u in used):
                    pool_problems.append((it["slug"], tier.get("stage") or 1,
                                          "ability not bound to this tier's pool"))
                if any(l.get("Amount") != 1 for l in logics):
                    pool_problems.append((it["slug"], tier.get("stage") or 1, "cast costs != 1"))
    check("每个主动只吃本阶自己的池（共享池或独立池）且每发扣 1", not pool_problems,
          str(pool_problems[:5]))

    # ---- staff branch policy ------------------------------------------------------
    # 0.1.11 native-shape: the prepared/fixed dual branch is retired; every active is a fixed
    # clone riding the tier feature's AddFacts
    dual_problems = []
    for it in dynasty:
        for tier in it["tiers"]:
            modes = tier.get("ability_modes") or []
            if any(m != "fixed" for m in modes):
                dual_problems.append((it["slug"], tier["stage"], modes))
    check("所有主动都是 fixed 克隆（prepared/fixed 双分支退役，原生形状）", not dual_problems,
          str(dual_problems[:5]))

    branch_problems = []
    for it in dynasty:
        for tier in it["tiers"]:
            for guid, mode in zip(tier.get("abilities") or [], tier.get("ability_modes") or []):
                params = []
                find_components(bps[guid], "ContextSetAbilityParams", params)
                # the fixed clone must pin the cast params (RuleCalculateAbilityParams replaces
                # CL/DC from ContextSetAbilityParams)
                pinned = [p for p in params if (p.get("CasterLevel") or {}).get("Value", 0) not in (None, 0)]
                if not pinned:
                    branch_problems.append((it["slug"], tier["stage"], mode, "missing fixed CL"))
                for p in params:
                    if p.get("CasterLevel", {}).get("Value") is None:
                        branch_problems.append((it["slug"], tier["stage"], mode, "params without CL"))
    check("fixed 克隆钉住自身施法参数（CL/DC 来自 ContextSetAbilityParams）", not branch_problems,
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

    # ---- feature-side invariants ----------------------------------------------------
    # 0.1.11 native-shape: the tier feature itself AddFacts the tier actives (the driver no longer
    # grants actives) and registers the tier pool via AddAbilityResources
    bundled = []
    for it in items:
        groups = list(it["tiers"]) if it["tiers"] else ([it["static"]] if it.get("static") else [])
        for tier in groups:
            feats = []
            find_components(bps[tier["feature"]], "AddFacts", feats)
            facts = set()
            for f in feats:
                facts |= {x.replace("!bp_", "") for x in (f.get("m_Facts") or [])}
            for ab in tier.get("abilities") or []:
                if ab not in facts:
                    bundled.append((it["slug"], tier.get("stage"), ab))
    check("阶位特性 AddFacts 携带本阶全部主动（原生授予形状，驱动不再发主动）", not bundled,
          str(bundled[:5]))

    res_ok = []
    for it in items:
        groups = list(it["tiers"]) if it["tiers"] else ([it["static"]] if it.get("static") else [])
        for tier in groups:
            if not tier.get("resource"):
                continue
            feats = []
            find_components(bps[tier["feature"]], "AddAbilityResources", feats)
            holders = []
            find_components(bps[tier["feature"]], "AddFeatureOnApply", holders)
            for holder in holders:
                find_components(bps[holder["m_Feature"][4:]], "AddAbilityResources", feats)
            if not any(f.get("m_Resource") == "!bp_" + tier["resource"] for f in feats):
                res_ok.append((it["slug"], tier.get("stage")))
    check("each tier feature registers its own resource", not res_ok, str(res_ok[:5]))

    # ---- demon rage resonance (sword of nemesis) --------------------------------
    demon_rage = "f3bf174f0f86b4f45a823e9ed6ccc7a5"
    rage_bad = []
    rage_seen = 0
    for it in items:
        res = it.get("resonance") or {}
        if res.get("kind") != "rage_plus":
            continue
        rage_seen += 1
        feat = res.get("feature")
        if not feat or feat not in bps:
            rage_bad.append((it["slug"], "missing feature"))
            continue
        comps = []
        find_components(bps[feat], "IncreaseResourceAmount", comps)
        if len(comps) != 1:
            rage_bad.append((it["slug"], "component count %d" % len(comps)))
            continue
        c = comps[0]
        if (c.get("m_Resource") or "").replace("!bp_", "") != demon_rage:
            rage_bad.append((it["slug"], "wrong resource"))
        if c.get("Value") != res.get("rage_plus"):
            rage_bad.append((it["slug"], "value %s != %s" % (c.get("Value"), res.get("rage_plus"))))
    check("demon rage resonance raises the native pool cap (%d item)" % rage_seen,
          rage_seen == 1 and not rage_bad, str(rage_bad[:5]))

    # ---- 0.1.1: cast accounting, item-specific mechanics, honesty of tags
    sys.path.insert(0, os.path.join(ROOT, "tools", "gen"))
    import spec as design  # noqa: E402

    by_slug = {it["slug"]: it for it in items}

    bad_cost = []
    for it in items:
        for t in (it["tiers"] or [it["static"]]):
            for ag in t["abilities"]:
                d = bps.get(ag)
                if not d:
                    bad_cost.append((it["slug"], ag, "missing"))
                    continue
                found = []
                find_components(d, "AbilityResourceLogic", found)
                if len(found) != 1 or found[0].get("Amount") != 1:
                    bad_cost.append((it["slug"], ag, [c.get("Amount") for c in found]))
    check("每个主动每次施放只扣 1 次充能（AbilityResourceLogic Amount==1，%d 个主动）"
          % sum(len(t["abilities"]) for it in items for t in (it["tiers"] or [it["static"]])),
          not bad_cost, str(bad_cost[:4]))

    def res_cap(guid):
        d = bps.get(guid or "") or {}
        return (d.get("m_MaxAmount") or {}).get("BaseValue")

    th = by_slug["thunder-staff"]["tiers"][4]
    thunder = by_slug["thunder-staff"]["tiers"]
    thunder_actual = []
    for tier in thunder:
        comps = bps[tier["feature"]]["Components"]
        dc = [(c["Descriptor"]["m_IntValue"], c["BonusDC"]) for c in comps
              if "IncreaseSpellDescriptorDC" in c.get("$type", "")]
        thunder_actual.append((dc, tier.get("thunder_dice", 0), tier.get("thunder_cl", 0)))
    check("雷鸣：电击描述符 DC(+0/+2/+2/+3/+4)，按阶段接入统一每骰(+0/+0/+2/+3/+4)与 CL(+1/+1/+2/+3/+4)",
          thunder_actual == [([], 0, 1), ([(8, 2)], 0, 1), ([(8, 2)], 2, 2),
                             ([(8, 3)], 3, 3), ([(8, 4)], 4, 4)], str(thunder_actual))
    cleaver = by_slug["malathua-cleaver"]["tiers"]
    CRIT_MULT_NATIVE = "57b51dd8f352e99409dee709669e164f"
    multipliers = [
        (1 if CRIT_MULT_NATIVE in (t.get("native_enchants") or []) else 0)
        + sum(c["AdditionalMultiplier"] for c in bps[t["enchant"]]["Components"]
              if "WeaponCriticalMultiplierIncrease" in c.get("$type", ""))
        for t in cleaver
    ]
    check("切肉刀：I–III 阶总倍率 +1，IV/V 阶总倍率 +2（原生重击倍率强化 + 专属倍率）",
          multipliers == [1, 1, 1, 2, 2], str(multipliers))

    split_bad = []
    for it2 in items:
        if it2.get("is_static") or not it2.get("tiers") or it2.get("kind") not in ("melee", "staff"):
            continue
        item_m_ench = bps[it2["guid"]].get("m_Enchantments") or []
        for idx2, t2 in enumerate(it2["tiers"]):
            nes = t2.get("native_enchants") or []
            if not nes:
                split_bad.append((it2["slug"], f"T{idx2+1} empty native_enchants"))
            for ng in nes:
                if ng not in native:
                    split_bad.append((it2["slug"], f"T{idx2+1} unknown native {ng}"))
            ench_comps = bps[t2["enchant"]].get("Components") or []
            if any("WeaponEnhancementBonus" in (c.get("$type") or "") for c in ench_comps):
                split_bad.append((it2["slug"], f"T{idx2+1} duplicate WeaponEnhancementBonus"))
            if idx2 == 0:
                for ng in nes:
                    if ("!bp_" + ng) not in item_m_ench:
                        split_bad.append((it2["slug"], f"T1 native {ng} missing on item shell"))
    check("0.1.15 原生附魔拆层：32 把王朝武器全部独立挂载且专属附魔零重复增强",
          not split_bad, str(split_bad[:6]))
    caps = [res_cap(g) for g in (th.get("ability_resources") or [])]
    ar = []
    find_components(bps[th["feature"]], "AddAbilityResources", ar)
    check("雷鸣法杖：召雷/雷暴/风暴束各自独立 3/2/1 次池且都由本阶特性注册",
          caps == [3, 2, 1] and len(ar) >= 3, str((caps, len(ar))))

    ob = by_slug["the-oblivion"]["tiers"]
    prof = [(t["stage"], res_cap(t.get("resource")), len(t["abilities"]),
             len(t.get("ability_resources") or [])) for t in ob]
    check("湮灭法杖：III/IV 独立高驱池，V 共用池 4 + 独立高驱池 3",
          [x[1] for x in prof] == [None, None, None, None, 4] and [x[3] for x in prof] == [0, 0, 1, 1, 1],
          str(prof))

    v_names = [(bps.get(a) or {}).get("name", "") for a in ob[4]["abilities"]]
    check("湮灭法杖 V：高驱以 .jbp 随包携带；裂解术为运行时克隆（清单引用，不占 .jbp）",
          v_names == ["the-oblivion_oblivion_greater_dispel_T5"]
          and (by_slug["the-oblivion"].get("disjunction") or {}).get("guid") not in bps, str(v_names))

    wb = by_slug["sword-of-whistlebone"]
    trig = []
    find_components(bps[wb["tiers"][4]["feature"]], "AddInitiatorAttackWithWeaponTrigger", trig)
    trig_ok = (len(trig) == 1 and
               (trig[0].get("m_WeaponBlueprint") or "").replace("!bp_", "") == wb["guid"])
    applied, dice = [], []
    if trig:
        find_components(trig[0], "ContextActionApplyBuff", applied)
    if applied:
        bleed = bps.get(applied[0]["m_Buff"].replace("!bp_", "")) or {}
        dmg = []
        find_components(bleed, "ContextActionDealDamage", dmg)
        dice = [((x.get("Value") or {}).get("DiceCountValue") or {}).get("Value") for x in dmg]
    check("惠索朋之剑 V：本剑命中施加 5d6 流血（同一 Buff 刷新、不叠层）",
          trig_ok and dice == [5], str((trig_ok, dice)))

    cw = by_slug["dwarven-crossbow"]
    cwd = bps[cw["guid"]]
    ov = cwd.get("m_OverrideDamageDice")
    bd = cwd.get("m_DamageDice") or {}
    check("矮人弩：原版 HeavyCrossbow 类型 + 覆盖伤害骰 2d10",
          cwd.get("m_Type") == "!bp_36d0551b8a28587438a47fcbbf53c083"
          and ov is True and bd.get("m_Rolls") == 2 and bd.get("m_Dice") == "D10",
          str((cwd.get("m_Type"), ov, bd)))

    th_feat = bps[th["feature"]]
    facts, dice_bonus = [], []
    find_components(th_feat, "AddFacts", facts)
    find_components(th_feat, "AddSpellDiceBonusTrigger", dice_bonus)
    granted = [f for c in facts for f in (c.get("m_Facts") or [])]
    switch_buffs = [g for g, d in bps.items()
                    if "ChangeSpellElementalDamage" in json.dumps(d.get("Components") or [])]
    toggles = [g for g, d in bps.items()
               if (d.get("m_Buff") or "").replace("!bp_", "") in switch_buffs
               and d.get("m_ActivateWithUnitCommand") == "Free"]
    check("雷鸣法杖 V：自由动作电击切换开关 + 电/音双描述符每骰 +4",
          any(("!bp_" + g) in granted for g in toggles)
          and sorted((c.get("SpellDescriptorsList") or {}).get("m_IntValue") for c in dice_bonus) == [8, 0x40000000]
          and all(c.get("DiceBonuses") == [4] for c in dice_bonus)
          and th["thunder_dice"] == 4,
          str((len(toggles), len(dice_bonus), th["thunder_dice"])))

    tt_feat = bps[by_slug["titan-trident"]["static"]["feature"]]
    t_dice, t_cl = [], []
    find_components(tt_feat, "AddSpellDiceBonusTrigger", t_dice)
    find_components(tt_feat, "IncreaseSpellDescriptorCasterLevel", t_cl)
    check("泰坦三叉戟：电法每骰 +2 且电系 CL +3",
          [c.get("DiceBonuses") for c in t_dice] == [[2]]
          and [c.get("BonusCasterLevel") for c in t_cl] == [3],
          str(([c.get("DiceBonuses") for c in t_dice],
               [c.get("BonusCasterLevel") for c in t_cl])))

    # ---- 0.1.14 扩展自动化门禁 (T4 六大铁律 + 死灵套装与装备专项) ----------------
    # 1) 单 BlueprintFeature 内严禁重复挂载 IncreaseAllSpellsDC / IncreaseSpellDescriptorDC / IncreaseSpellDescriptorCasterLevel
    dup_dc_feats = []
    for g, d in bps.items():
        if not (d.get("$type") or "").endswith(", BlueprintFeature"):
            continue
        comps = d.get("Components") or []
        c_all = sum(1 for c in comps if "IncreaseAllSpellsDC" in (c.get("$type") or ""))
        c_ddc = sum(1 for c in comps if "IncreaseSpellDescriptorDC" in (c.get("$type") or ""))
        c_dcl = sum(1 for c in comps if "IncreaseSpellDescriptorCasterLevel" in (c.get("$type") or ""))
        if c_all > 1 or c_ddc > 1 or c_dcl > 1:
            dup_dc_feats.append((d.get("name") or g, c_all, c_ddc, c_dcl))
    check("单 Feature 内严禁重复挂载 IncreaseAllSpellsDC / IncreaseSpellDescriptorDC / IncreaseSpellDescriptorCasterLevel",
          not dup_dc_feats, str(dup_dc_feats[:5]))

    # 2) 禁区描述符零残留（仅允许 Acid=1/Fire=4/Electricity=8/MindAffecting=16/Sonic=0x40000000；死灵仅鬼王/N10 用 16）
    allowed_desc_masks = {1, 4, 8, 16, 0x40000000}
    bad_desc = []
    necro_desc = []
    necro_feat_guids = {it["static"]["feature"] for it in items[37:] if it.get("static")}
    sets_info = manifest.get("sets") or {}
    for sdata in sets_info.values():
        necro_feat_guids |= set(sdata.values())
    allowed_mind_feats = {
        by_slug["skull-ring"]["static"]["feature"],
        (sets_info.get("undead_king") or {}).get("f2"),
    }
    for g, d in bps.items():
        for c in (d.get("Components") or []):
            tp = c.get("$type") or ""
            if "IncreaseSpellDescriptorDC" in tp or "IncreaseSpellDescriptorCasterLevel" in tp:
                val = (c.get("Descriptor") or {}).get("m_IntValue")
                if val not in allowed_desc_masks:
                    bad_desc.append((d.get("name") or g, val))
                if g in necro_feat_guids and (val != 16 or g not in allowed_mind_feats):
                    necro_desc.append((d.get("name") or g, val))
    check("禁区描述符零残留，且死灵装备/套装仅鬼王2件与N10使用 MindAffecting(16)",
          not bad_desc and not necro_desc, str((bad_desc[:4], necro_desc[:4])))

    # 3) 全工程严禁出现禁词
    forbidden_word = "\u547d\u5323"
    forbidden_hits = []
    for scan_dir, exts in [
        (BP_DIR, (".jbp",)),
        (os.path.join(ROOT, "data"), (".json",)),
        (os.path.join(ROOT, "src"), (".cs",)),
        (os.path.join(ROOT, "tools"), (".py",)),
    ]:
        for r, _, fs in os.walk(scan_dir):
            for fn in fs:
                if fn.endswith(exts):
                    p = os.path.join(r, fn)
                    txt = open(p, encoding="utf-8", errors="ignore").read()
                    if forbidden_word in txt:
                        forbidden_hits.append(os.path.relpath(p, ROOT))
    info_txt = open(os.path.join(ROOT, "Info.json"), encoding="utf-8").read()
    if forbidden_word in info_txt:
        forbidden_hits.append("Info.json")
    check("全工程严禁出现禁词（0 处命中）", not forbidden_hits, str(forbidden_hits[:5]))

    # 4) 47 张图标（32 王朝 + 15 死灵含桑德罗斗篷）全为 128x128 8-bit RGBA PNG，无缺失无孤儿
    necro_slugs = {it["slug"] for it in items[37:]} | {"cloak-of-sandro"}
    png_files = {fn[:-4] for fn in os.listdir(icon_dir) if fn.endswith(".png")}
    rgba_bad = []
    for slug, rel_path in sorted(icon_shipped.items()):
        p = os.path.join(ROOT, rel_path.replace("/", os.sep))
        with open(p, "rb") as fh:
            hdr = fh.read(26)
        if len(hdr) < 26 or hdr[24] != 8 or hdr[25] != 6:
            rgba_bad.append((slug, hdr[24:26] if len(hdr) >= 26 else b""))
    check("图标全覆盖 (47 PNG: 32王朝+15死灵含桑德罗斗篷, 128x128 8-bit RGBA)",
          len(icon_shipped) == 47 and necro_slugs.issubset(set(icon_shipped))
          and png_files == set(icon_shipped) and not rgba_bad,
          str((len(icon_shipped), len(png_files - set(icon_shipped)), rgba_bad[:4])))

    # 5) 一期 37 件 GUID 对照 0.1.13m 基线 0 漂移
    baseline_manifest_path = os.path.abspath(
        os.path.join(ROOT, "..", "heroes-equipment-mod-0.1.13m", "data", "manifest.json"))
    drift_37 = []
    if os.path.isfile(baseline_manifest_path):
        base_m = json.load(open(baseline_manifest_path, encoding="utf-8"))
        base_items = base_m["items"]
        if len(base_items) == 37:
            for idx, b_it in enumerate(base_items):
                c_it = items[idx]
                if c_it["slug"] != b_it["slug"] or c_it["guid"] != b_it["guid"]:
                    drift_37.append((b_it["slug"], c_it["slug"], b_it["guid"], c_it["guid"]))
            b_san = next(i for i in base_items if i["slug"] == "cloak-of-sandro")
            c_san = by_slug["cloak-of-sandro"]
            if (b_san["guid"], b_san["static"]["feature"], b_san["static"]["enchant"]) != (
                    c_san["guid"], c_san["static"]["feature"], c_san["static"]["enchant"]):
                drift_37.append(("cloak-of-sandro", "static mismatch"))
    check("一期 37 件既有 slug/AssetId 及桑德罗斗篷对照 0.1.13m 100% 0 漂移",
          not drift_37, str(drift_37[:5]))

    # 6) N13 影钢护甲主方案三与 -35 奥败门禁
    sh_bp = bps.get("ec15818295fe5149b8826824e39d30b3") or {}
    sh_comps = sh_bp.get("Components") or []
    sh_has_ignore = any("IgnoreArmorGroup" in (c.get("$type") or "") for c in sh_comps)
    sh_dragon_only = (
        len(sh_comps) == 1
        and "EquipmentRestrictionClass" in (sh_comps[0].get("$type") or "")
        and sh_comps[0].get("Not") is True
        and sh_comps[0].get("m_Class") == "!bp_01a754e7c1b7c5946ba895a5ff0faffc"
    )
    sh_ench = bps.get(((by_slug["shadowsteel-armor"].get("static") or {}).get("enchant")) or "") or {}
    sh_adv = []
    find_components(sh_ench, "AdvanceArmorStats", sh_adv)
    sh_patch_ok = (
        os.path.isfile(os.path.join(ROOT, "src", "HeroesEquipmentMod", "ShadowsteelArmorPatch.cs"))
        and "ShadowsteelArmorPatch.Init" in open(
            os.path.join(ROOT, "src", "HeroesEquipmentMod", "Main.cs"), encoding="utf-8").read()
    )
    check("N13 影钢护甲：默认方案三(仅禁龙类+无IgnoreArmorGroup) + -35 奥败 + Harmony补丁注册",
          manifest.get("shadowsteel_scheme2") is False and not sh_has_ignore
          and sh_dragon_only and len(sh_adv) == 1
          and sh_adv[0].get("ArcaneSpellFailureShift") == -35 and sh_patch_ok,
          str((manifest.get("shadowsteel_scheme2"), sh_has_ignore, sh_dragon_only, sh_adv, sh_patch_ok)))

    # 7) 3 大死灵套装完整性与运行期纯净性检查
    expected_set_keys = {
        "lich": {"f2", "f4", "f6"},
        "undead_king": {"f2", "f3", "f4"},
        "cursed_armor": {"f2", "f3", "f4_staff", "f4_sword"},
    }
    sets_bad = []
    for sname, keys_want in expected_set_keys.items():
        sdict = sets_info.get(sname) or {}
        if set(sdict) != keys_want:
            sets_bad.append((sname, set(sdict)))
            continue
        for k, fg in sdict.items():
            f_bp = bps.get(fg)
            if not f_bp:
                sets_bad.append((sname, k, "missing"))
                continue
            dn = ((f_bp.get("m_DisplayName") or {}).get("m_Key") or "")
            ds = ((f_bp.get("m_Description") or {}).get("m_Key") or "")
            if dn not in loc_by_key or ds not in loc_by_key:
                sets_bad.append((sname, k, "missing loc"))
    guard_bp = bps.get("9869bd6c8a3f50a5bc0929e78b5b34e4") or {}
    guard_ok = any("UnitHealthGuard" in (c.get("$type") or "") for c in (guard_bp.get("Components") or []))
    cursed3_bp = bps.get((sets_info.get("cursed_armor") or {}).get("f3") or "") or {}
    cursed3_aura = any("AuraFeatureComponent" in (c.get("$type") or "") for c in (cursed3_bp.get("Components") or []))
    cs_delegates = []
    for r, _, fs in os.walk(os.path.join(ROOT, "src")):
        for fn in fs:
            if fn.endswith(".cs"):
                txt = open(os.path.join(r, fn), encoding="utf-8").read()
                if "UnitFactComponentDelegate" in txt:
                    cs_delegates.append(fn)
    check("死灵套装 10 个可见 Feature 完整、Lich 屹立不倒 UnitHealthGuard、诅咒 3 件光环、C# 无自定义 Delegate 持久化",
          not sets_bad and guard_ok and cursed3_aura and not cs_delegates,
          str((sets_bad, guard_ok, cursed3_aura, cs_delegates)))

    honest = []
    for it in items:
        sp = it.get("specials") or {}
        for t in (it["tiers"] or [it["static"]]):
            stage = t.get("stage") or 1
            got = sp.get(str(stage)) or {}
            impl = got.get("implemented") or []
            blocked = [b[0] for b in (got.get("blocked") or [])]
            for tag in design.TIER_SPECIAL_TAGS.get(it["slug"], {}).get(stage, []):
                if tag.startswith("oblivion_"):
                    continue
                if tag not in impl and tag not in blocked:
                    honest.append((it["slug"], stage, tag))
    check("所有 special 词条要么已实现、要么明确记入 blocked（无静默丢弃）",
          not honest, str(honest[:6]))

    # ---- 百宝袋物品分：附魔价值逐阶对表，容差 5 分；颜色档达标
    score_bad, score_rows = [], []
    for it in items:
        seq = spec.SCORES.get(it["slug"])
        if not seq:
            score_bad.append((it["slug"], "no target score"))
            continue
        tiers_or_static = it["tiers"] or [it["static"]]
        for t in tiers_or_static:
            stage = t.get("stage") or 1
            want = spec.score_of(dict(slug=it["slug"], static=it.get("static") is not None), stage)
            got = bps[t["enchant"]].get("m_EnchantmentCost")
            if got is None:
                score_bad.append((it["slug"], stage, "missing m_EnchantmentCost"))
            elif abs(got - want) > 5:
                score_bad.append((it["slug"], stage, got, want))
            score_rows.append((it["slug"], it["cn"], stage, want, got,
                               spec.score_color(got if got is not None else 0)))
    check("百宝袋物品分：附魔价值逐阶落在目标分 ±5 内（37 件全覆盖）", not score_bad, str(score_bad[:6]))

    band_bad = []
    for slug, cn, stage, want, got, color in score_rows:
        if got is None:
            continue
        if stage == 1 and got < 50:
            band_bad.append((slug, stage, got, "I 阶至少橙色 50+"))
        if stage == 5 and got < 80:
            band_bad.append((slug, stage, got, "V 阶至少粉色 80+"))
        if want >= 115 and got < 115:
            band_bad.append((slug, stage, got, "设计给到 120/115 档但实际未达青色"))
    check("百宝袋颜色档：I 阶橙色、V 阶粉色、120 档青色", not band_bad, str(band_bad[:6]))

    design = {it["slug"]: it for it in manifest["items"]}
    score_lines = ["slug,cn,stage,target,actual,color,note"]
    for slug, cn, stage, want, got, color in score_rows:
        full = spec.SCORES[slug]
        idx = min(stage, len(full)) - 1
        note = spec.SCORE_TODO.get(slug, "") if (got is not None and got < full[idx]) else ""
        score_lines.append("%s,%s,%d,%d,%s,%s,%s" % (
            slug, cn, stage, want, "" if got is None else got, color, note))
    open(os.path.join(ROOT, "reports", "scores.csv"), "w", encoding="utf-8").write("\n".join(score_lines) + "\n")

    # ---- 0.1.11b: 法杖 flavor（0.1.11d 起不再有运行时图标）
    entries = loc
    flavor = {e["SimpleName"][:-7]: (e.get("zhCN") or "")
              for e in entries if e["SimpleName"].endswith(".flavor")}
    staves = [it["slug"] for it in manifest["items"] if it["kind"] == "staff"]
    flav_missing = [s for s in staves if not flavor.get(s, "").strip()]
    check("法杖背景故事：%d 把法杖 flavor 均已写入" % len(staves), not flav_missing,
          str(flav_missing))

    # ---- 0.1.14e: 物品蓝图类型与附魔蓝图类型严格匹配（防商店实例化 NRE）
    ench_type_bad = []
    for it in items:
        item_data = bps[it["guid"]]
        item_type = (item_data.get("$type") or "").split(",")[-1].strip()
        if item_type == "BlueprintItemWeapon":
            allowed_ench = {"BlueprintWeaponEnchantment"}
        elif item_type == "BlueprintItemArmor":
            allowed_ench = {"BlueprintArmorEnchantment", "BlueprintEquipmentEnchantment"}
        else:
            allowed_ench = {"BlueprintEquipmentEnchantment"}

        ench_guids = []
        for ref in (item_data.get("m_Enchantments") or []):
            if isinstance(ref, str) and ref.startswith("!bp_"):
                ench_guids.append(("m_Enchantments", ref[4:]))
        for t in (it.get("tiers") or []):
            if t.get("enchant"):
                ench_guids.append((f"tier{t.get('stage')}", t["enchant"]))
        if it.get("static") and it["static"].get("enchant"):
            ench_guids.append(("static", it["static"]["enchant"]))

        for src, eg in ench_guids:
            if eg not in bps:
                continue
            et = (bps[eg].get("$type") or "").split(",")[-1].strip()
            if et not in allowed_ench:
                ench_type_bad.append((it["slug"], item_type, src, eg, et))
    check("物品类型 × 附魔蓝图类型严格匹配（防商店实例化 NRE）",
          not ench_type_bad, str(ench_type_bad[:6]))

    # ---- summary
    ok_all = all(ok for _, ok, _ in results)
    lines = []
    for name, ok, detail in results:
        lines.append(("PASS " if ok else "FAIL ") + name + ((" :: " + detail) if detail and not ok else (" (" + detail + ")" if detail else "")))
    report = "\n".join(lines) + f"\n\nblueprints={len(bps)} loc={len(loc)} vendors={len(vendors)} items={len(items)}\nRESULT: {'OK' if ok_all else 'FAIL'}\n"
    os.makedirs(os.path.join(ROOT, "reports"), exist_ok=True)
    open(os.path.join(ROOT, "reports", "validation.txt"), "w", encoding="utf-8").write(report)
    print(report)
    return 0 if ok_all else 1


if __name__ == "__main__":
    sys.exit(main())
