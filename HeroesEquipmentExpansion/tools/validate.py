"""Static validation gate for HeroesEquipmentExpansion (0.2.0).

All checks run offline against the expansion workspace and the read-only Phase 1
baseline (heroes-equipment-mod-0.1.14) plus native game GUID index.
"""
import json
import os
import re
import struct
import sys
from collections import Counter, defaultdict

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
WS = os.path.abspath(os.path.join(ROOT, "..", ".."))
PHASE1_ROOT = os.path.join(WS, "work", "heroes-equipment-mod-0.1.14")
BP_DIR = os.path.join(ROOT, "blueprints")
DATA_DIR = os.path.join(ROOT, "data")
SRC_DIR = os.path.join(ROOT, "src")
ICON_DIR = os.path.join(DATA_DIR, "icons")
REPORTS_DIR = os.path.join(ROOT, "reports")

NATIVE_CANDIDATES = [
    os.path.join(ROOT, "tools", "index", "all_guids.json"),
    os.path.join(PHASE1_ROOT, "tools", "index", "all_guids.json"),
]

FORBIDDEN_WORD = "\u547d\u5323"

# Expected 35 items from v0_2_0_expansion_master_plan.md
# slug -> (cn_name, slot, expected_shop, expected_cost)
EXPECTED_ITEMS = {
    # Group 1: MagisterSet (6)
    "crystal-eyeglass": ("水晶目镜", "glasses", "C2Scroll", 48000),
    "sandals-of-the-prophet": ("先知便鞋", "feet", "C2Scroll", 45000),
    "archmage-gauntlets": ("大法师护手", "gloves", "C3Arsinoe", 95000),
    "archmages-codex": ("大法师法典", "usable", "C3Arsinoe", 115000),
    "supreme-crown-magister": ("至高魔导师王冠", "head", "C4Storyteller", 145000),
    "robe-of-sar-issus": ("萨-伊苏斯法袍", "shirt", "C4Storyteller", 150000),
    # Group 2: GuardianAllianceSet (7)
    "crest-of-courage": ("勇气徽章", "neck", "C1Jorum", 24000),
    "lions-shield": ("雄狮盾", "shield", "C2Wilcer", 45000),
    "guardians-helm": ("守护者头盔", "head", "C2Wilcer", 52000),
    "cloak-of-elrath": ("艾尔拉思披风", "shoulders", "C3Arsinoe", 98000),
    "celestial-shield": ("天界壁垒", "shield", "C3Arsinoe", 115000),
    "guardians-breastplate": ("守护者胸甲", "armor", "C4Innkeeper", 155000),
    "sun-cross": ("太阳十字", "usable", "C4Storyteller", 155000),
    # Group 3: WarlordSet (6)
    "amulet-of-the-jaguar": ("美洲豹护符", "neck", "C2Wilcer", 48000),
    "legions-war-banner": ("军团战旗", "usable", "C3Exotic", 105000),
    "crag-hack-helmet": ("克拉格·哈克之盔", "head", "C3Exotic", 108000),
    "primal-rage-belt": ("原始狂怒腰链", "belt", "C4Innkeeper", 140000),
    "gauntlets-of-the-cyclops": ("独眼巨人护手", "gloves", "C4Innkeeper", 148000),
    "pauldrons-of-the-avenger": ("复仇者护腕", "wrist", "C4Innkeeper", 152000),
    # Group 4: ShadowHunterSet (6)
    "vial-of-poison": ("毒液瓶", "usable", "C2Wilcer", 52000),
    "assassins-gloves": ("刺客手套", "gloves", "C2Wilcer", 54000),
    "assassins-boots": ("刺客战靴", "feet", "C3Exotic", 88000),
    "assassins-mask": ("刺客面具", "glasses", "C3Exotic", 96000),
    "unicorn-horn-bow": ("独角兽角弓", "weapon", "C3Exotic", 105000),
    "ring-of-celerity": ("迅捷之戒", "ring", "C4Innkeeper", 135000),
    # Group 5: DragonBlessingSet (5)
    "dragon-eye-pendant": ("龙眼坠饰", "neck", "C4Storyteller", 160000),
    "dragonscale-armor": ("龙鳞甲", "armor", "C4Innkeeper", 165000),
    "cloak-of-shalassa": ("水龙披风", "shoulders", "C4Storyteller", 170000),
    "elemental-ring": ("元素龙戒", "ring", "C4Innkeeper", 172000),
    "cup-of-thunder": ("雷霆圣杯", "usable", "C4Innkeeper", 175000),
    # Group 6: Independent / Necro / Extra Masks (5)
    "tear-of-asha": ("亚莎之泪", "usable", "C4Storyteller", 195000),
    "dragon-skull": ("亡龙颅骨", "usable", "C3Arsinoe", 115000),
    "tuidhanas-ashes": ("图德哈娜之灰", "usable", "C4Storyteller", 158000),
    "madmans-mask": ("疯子面具", "glasses", "C3Exotic", 98000),
    "mask-of-false-face": ("假面面具", "glasses", "C3Arsinoe", 96000),
}

SLOT_TO_BP_TYPE = {
    "glasses": "BlueprintItemEquipmentGlasses",
    "usable": "BlueprintItemEquipmentUsable",
    "shield": "BlueprintItemShield",
    "weapon": "BlueprintItemWeapon",
    "armor": "BlueprintItemArmor",
    "head": "BlueprintItemEquipmentHead",
    "gloves": "BlueprintItemEquipmentGloves",
    "shoulders": "BlueprintItemEquipmentShoulders",
    "neck": "BlueprintItemEquipmentNeck",
    "ring": "BlueprintItemEquipmentRing",
    "belt": "BlueprintItemEquipmentBelt",
    "wrist": "BlueprintItemEquipmentWrist",
    "shirt": "BlueprintItemEquipmentShirt",
    "feet": "BlueprintItemEquipmentFeet",
}

SAFE_VENDOR_TABLES = {
    "C1Barkeep": "fc312b3b4e355a842815b5c519924ef7",
    "C1Jorum": "a7948df9d37efc34e841284cf883370e",
    "C2Wilcer": "5753b6f35e7db234aa44085a358c27af",
    "C2Scroll": "cdd7aa16e900b9146bc6963ca53b8e71",
    "C3Arsinoe": "d33d4c7396fc1d74c9569bc38e887e86",
    "C3Exotic": "9c597a1f92dde2f4f8adb27ee5730188",
    "C4Innkeeper": "7b80ddeaf18d5a740bc12e7325044f29",
    "C4Storyteller": "9edaf8d72271d2e45a5f9a4c7362cc1a",
}

VENDOR_CHAPTER = {
    "C1Barkeep": 1,
    "C1Jorum": 1,
    "C2Wilcer": 2,
    "C2Scroll": 2,
    "C3Arsinoe": 3,
    "C3Exotic": 3,
    "C4Innkeeper": 4,
    "C4Storyteller": 4,
}

# Known Fleshmarket / Act 4 slaver vendor keywords or unsafe tables
UNSAFE_VENDOR_KEYWORDS = ("slaver", "fleshmarket", "blackmask", "sarzaksys", "krebus", "chapter5", "c5")

NECRO_WILDCARD_SLUGS = {"dragon-skull", "tuidhanas-ashes", "mask-of-false-face"}

results = []


def check(name, ok, detail=""):
    results.append((name, bool(ok), str(detail) if detail else ""))
    return bool(ok)


def load_json(path):
    with open(path, encoding="utf-8-sig") as fh:
        return json.load(fh)


def bp_type(data):
    t = data.get("$type") or ""
    return t.split(",")[-1].strip() if "," in t else t.strip()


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


def collect_guids_in_obj(node, out):
    if isinstance(node, dict):
        for v in node.values():
            collect_guids_in_obj(v, out)
    elif isinstance(node, list):
        for v in node:
            collect_guids_in_obj(v, out)
    elif isinstance(node, str):
        s = node[4:] if node.startswith("!bp_") else node
        if re.fullmatch(r"[0-9a-f]{32}", s):
            out.add(s)


def codex_blueprint_errors(manifest, codex_item, blueprints):
    if not codex_item:
        return ["archmages-codex missing from manifest"]

    rods = manifest.get("codex_rods") or []
    modes = {rod.get("mode"): rod for rod in rods}
    if len(rods) != 2 or set(modes) != {"masterpiece", "quicken"}:
        return ["expected exactly one masterpiece rod and one quicken rod"]

    errors = []
    item_static = codex_item.get("static") or {}
    feature = blueprints.get(codex_item.get("feature"), {})
    added_facts = []
    find_components(feature, "AddFacts", added_facts)
    granted_facts = {ref for grant in added_facts for ref in grant.get("m_Facts", [])}
    for mode, flags, ignores_resistance in (
        ("masterpiece", {"Empower", "Maximize"}, True),
        ("quicken", {"Quicken"}, False),
    ):
        rod = modes[mode]
        toggle_guid = rod.get("rod_ability") or ""
        buff_guid = rod.get("buff") or ""
        resource_guid = rod.get("resource") or ""
        toggle = blueprints.get(toggle_guid, {})
        buff = blueprints.get(buff_guid, {})
        resource = blueprints.get(resource_guid, {})
        metamagic = []
        find_components(buff, "MetamagicRodMechanics", metamagic)
        spenders = []
        find_components(toggle, "ActivatableAbilityResourceLogic", spenders)
        if (bp_type(toggle) != "BlueprintActivatableAbility" or toggle.get("Group") != "MetamagicRod"
                or toggle.get("m_Buff") != "!bp_" + buff_guid
                or toggle_guid not in item_static.get("abilities", []) or "!bp_" + toggle_guid not in granted_facts):
            errors.append(f"{mode}: invalid Codex MetamagicRod toggle or buff link")
        if (bp_type(buff) != "BlueprintBuff" or len(metamagic) != 1
                or {flag.strip() for flag in str(metamagic[0].get("Metamagic") or "").split(",")} != flags
                or metamagic[0].get("ForceIgnoreSpellResist") is not ignores_resistance
                or metamagic[0].get("MaxSpellLevel") != 10 or rod.get("max_spell_level") != 10
                or metamagic[0].get("m_RodAbility") != "!bp_" + toggle_guid):
            errors.append(f"{mode}: invalid metamagic, resistance flag, spell limit or rod link")
        if (bp_type(resource) != "BlueprintAbilityResource" or resource_guid not in item_static.get("ability_resources", [])
                or resource.get("m_MaxAmount", {}).get("BaseValue") != 3 or len(spenders) != 1
                or spenders[0].get("m_RequiredResource") != "!bp_" + resource_guid
                or spenders[0].get("SpendType") != "Never"):
            errors.append(f"{mode}: invalid three-charge resource or toggle spend behavior")

    if modes["masterpiece"].get("resource") == modes["quicken"].get("resource"):
        errors.append("the two Codex modes must use independent resources")

    pending = set()
    collect_guids_in_obj(codex_item, pending)
    visited = set()
    while pending:
        guid = pending.pop()
        if guid in visited or guid not in blueprints:
            continue
        visited.add(guid)
        bp = blueprints[guid]
        mechanics = []
        find_components(bp, "AddMechanicsFeature", mechanics)
        if any(component.get("m_Feature") == "PrimalMagicEssence" for component in mechanics):
            errors.append(f"{bp.get('name', guid)}: global PrimalMagicEssence")
        refs = []
        walk_refs(bp, refs)
        pending.update(refs)

    return errors


def equipment_resource_errors(items, blueprints):
    errors = []
    declared = set()
    for item in items:
        refs = (item.get("static") or {}).get("ability_resources") or []
        if not refs:
            continue
        if len(refs) != len(set(refs)) or declared.intersection(refs):
            errors.append(f"{item['slug']}: duplicate equipment resource")
        declared.update(refs)
        grants = []
        find_components(blueprints.get(item.get("feature"), {}), "AddAbilityResources", grants)
        first_equip_grants = {grant.get("m_Resource") for grant in grants
                              if grant.get("RestoreAmount") is True and grant.get("RestoreOnLevelUp") is False}
        if not {"!bp_" + guid for guid in refs}.issubset(first_equip_grants):
            errors.append(f"{item['slug']}: invalid equipment resource grants")

    shipped = {guid for guid, bp in blueprints.items() if bp_type(bp) == "BlueprintAbilityResource"}
    if len(shipped) != 12 or shipped != declared:
        errors.append(f"expected 12 registered equipment resources, shipped={len(shipped)}, declared={len(declared)}, "
                      f"undeclared={sorted(shipped - declared)}, absent={sorted(declared - shipped)}")
    return errors


def norm_key(key):
    return (key or "").replace("-", "").lower()


def is_hidden_buff(data):
    flags = data.get("m_Flags")
    if isinstance(flags, str):
        return "HiddenInUi" in flags
    if isinstance(flags, int):
        # Kingmaker BlueprintBuff.Flags.HiddenInUi = 2
        return bool(flags & 2)
    return False


def has_saving_throw(node):
    if isinstance(node, dict):
        t = node.get("$type") or ""
        if t.split(",")[-1].strip() == "ContextActionSavingThrow":
            return True
        if t.split(",")[-1].strip() == "AbilityEffectRunAction":
            st = node.get("SavingThrowType")
            if isinstance(st, str) and st and st != "Unknown":
                return True
        for k, v in node.items():
            if k == "SavingThrow" and isinstance(v, dict):
                st = v.get("Type")
                if isinstance(st, str) and st and st != "Unknown":
                    return True
            if has_saving_throw(v):
                return True
    elif isinstance(node, list):
        for v in node:
            if has_saving_throw(v):
                return True
    return False


def has_component(data, class_name):
    found = []
    find_components(data.get("Components") or [], class_name, found)
    return bool(found)


def collect_item_enchant_refs(item_data, item_entry, bps):
    """Return list of (source_label, target_bp_type, enchant_guid) for an item."""
    out = []
    itype = bp_type(item_data)
    for ref in (item_data.get("m_Enchantments") or []):
        if isinstance(ref, str) and ref.startswith("!bp_"):
            out.append(("item.m_Enchantments", itype, ref[4:]))

    # Shield sub-components
    if itype == "BlueprintItemShield":
        armor_ref = item_data.get("m_ArmorComponent")
        if isinstance(armor_ref, str) and armor_ref.startswith("!bp_"):
            ag = armor_ref[4:]
            if ag in bps:
                abp = bps[ag]
                for ref in (abp.get("m_Enchantments") or []):
                    if isinstance(ref, str) and ref.startswith("!bp_"):
                        out.append(("shield.m_ArmorComponent.m_Enchantments", bp_type(abp), ref[4:]))
        weapon_ref = item_data.get("m_WeaponComponent")
        if isinstance(weapon_ref, str) and weapon_ref.startswith("!bp_"):
            wg = weapon_ref[4:]
            if wg in bps:
                wbp = bps[wg]
                for ref in (wbp.get("m_Enchantments") or []):
                    if isinstance(ref, str) and ref.startswith("!bp_"):
                        out.append(("shield.m_WeaponComponent.m_Enchantments", bp_type(wbp), ref[4:]))

    # Manifest-recorded enchant(s)
    static = item_entry.get("static") if isinstance(item_entry.get("static"), dict) else None
    enchant_target = "BlueprintItemArmor" if itype == "BlueprintItemShield" else itype
    if static and static.get("enchant"):
        out.append(("manifest.static.enchant", enchant_target, static["enchant"]))
    if item_entry.get("enchant"):
        out.append(("manifest.enchant", enchant_target, item_entry["enchant"]))
    for t in (item_entry.get("tiers") or []):
        if isinstance(t, dict) and t.get("enchant"):
            out.append((f"manifest.tier{t.get('stage')}.enchant", enchant_target, t["enchant"]))
    return out


def extract_set_features(sets_obj):
    """Support both dict-of-dicts (phase-1 style) and list/rich dict schema."""
    found = []
    if isinstance(sets_obj, dict):
        for sname, sdata in sets_obj.items():
            if not isinstance(sdata, dict):
                continue
            # Case A: tiers / bonuses list or dict
            if isinstance(sdata.get("tiers"), list):
                for idx, t in enumerate(sdata["tiers"]):
                    fg = t.get("feature") or t.get("guid") if isinstance(t, dict) else None
                    if fg:
                        found.append((sname, f"tier[{idx}]", fg))
            elif isinstance(sdata.get("tiers"), dict):
                for tk, tv in sdata["tiers"].items():
                    fg = tv.get("feature") if isinstance(tv, dict) else (tv if isinstance(tv, str) else None)
                    if fg:
                        found.append((sname, str(tk), fg))
            elif isinstance(sdata.get("bonuses"), (list, dict)):
                bonuses = sdata["bonuses"]
                if isinstance(bonuses, list):
                    for idx, b in enumerate(bonuses):
                        fg = b.get("feature") or b.get("guid") if isinstance(b, dict) else None
                        if fg:
                            found.append((sname, f"bonus[{idx}]", fg))
                else:
                    for bk, bv in bonuses.items():
                        fg = bv.get("feature") if isinstance(bv, dict) else (bv if isinstance(bv, str) else None)
                        if fg:
                            found.append((sname, str(bk), fg))
            elif isinstance(sdata.get("features"), dict):
                for fk, fv in sdata["features"].items():
                    if isinstance(fv, str):
                        found.append((sname, str(fk), fv))
            else:
                for k, v in sdata.items():
                    if re.fullmatch(r"f\d+.*", str(k)) and isinstance(v, str):
                        found.append((sname, str(k), v))
    elif isinstance(sets_obj, list):
        for sdata in sets_obj:
            if not isinstance(sdata, dict):
                continue
            sname = sdata.get("id") or sdata.get("name") or "unnamed"
            for t in (sdata.get("tiers") or sdata.get("bonuses") or []):
                if isinstance(t, dict) and (t.get("feature") or t.get("guid")):
                    found.append((sname, str(t.get("count") or t.get("pieces") or ""), t.get("feature") or t.get("guid")))
    return found


def find_native_index():
    for path in NATIVE_CANDIDATES:
        if os.path.isfile(path):
            return path
    return None


def main():
    # ---- 0. Prerequisites
    native_path = find_native_index()
    if not check("原生游戏 GUID 索引存在 (all_guids.json)", native_path is not None, native_path or "missing"):
        return finish(0, 0, 0, 0)
    native = load_json(native_path)

    info_path = os.path.join(ROOT, "Info.json")
    if not check("Info.json 存在", os.path.isfile(info_path), info_path):
        return finish(0, 0, 0, 0)
    info = load_json(info_path)
    check(
        "Info.json 独立扩展 Mod 身份字段正确",
        info.get("Id") == "HeroesEquipmentExpansion"
        and info.get("DisplayName") == "英雄无敌装备扩展 Mod"
        and info.get("Version") == "0.2.0"
        and info.get("AssemblyName") == "HeroesEquipmentExpansion.dll"
        and info.get("EntryMethod") == "HeroesEquipmentExpansion.Main.Load",
        json.dumps(info, ensure_ascii=False),
    )

    manifest_path = os.path.join(DATA_DIR, "manifest.json")
    loc_path = os.path.join(DATA_DIR, "localization.json")
    vendors_path = os.path.join(DATA_DIR, "vendors.json")
    prereq_ok = all(
        os.path.isfile(p) for p in (manifest_path, loc_path, vendors_path)
    ) and os.path.isdir(BP_DIR)
    if not check("核心数据目录与清单文件齐全 (manifest/localization/vendors/blueprints)", prereq_ok,
                 f"bp_dir={os.path.isdir(BP_DIR)}"):
        return finish(0, 0, 0, 0)

    manifest = load_json(manifest_path)
    loc_doc = load_json(loc_path)
    loc = loc_doc["LocalizedStrings"] if isinstance(loc_doc, dict) else loc_doc
    vendors_doc = load_json(vendors_path)
    vendors = vendors_doc["vendors"] if isinstance(vendors_doc, dict) else vendors_doc
    items = manifest["items"] if isinstance(manifest, dict) else manifest

    # ---- 1. Blueprints on disk
    jbp_files = sorted(f for f in os.listdir(BP_DIR) if f.endswith(".jbp"))
    bps = {}
    bp_files_by_guid = {}
    parse_errors = []
    dup_guids = []
    bad_hex = []
    comp_name_bad = []
    enum_bad = []

    for fn in jbp_files:
        fp = os.path.join(BP_DIR, fn)
        try:
            doc = load_json(fp)
            guid = doc["AssetId"]
            data = doc["Data"]
        except Exception as exc:
            parse_errors.append((fn, str(exc)))
            continue
        if not isinstance(guid, str) or not re.fullmatch(r"[0-9a-f]{32}", guid):
            bad_hex.append((fn, guid))
        if guid in bps:
            dup_guids.append((guid, bp_files_by_guid[guid], fn))
        bps[guid] = data
        bp_files_by_guid[guid] = fn

        # Component names unique & non-empty
        comps = data.get("Components") or []
        seen_cnames = set()
        for idx, c in enumerate(comps):
            if not isinstance(c, dict):
                continue
            cn = c.get("name")
            if not isinstance(cn, str) or not cn.strip():
                comp_name_bad.append((fn, idx, "empty component name"))
            elif cn in seen_cnames:
                comp_name_bad.append((fn, cn, "duplicate component name"))
            else:
                seen_cnames.add(cn)

        # Enum sanity (Force must not be DamageEnergyType, Negative must be NegativeEnergy)
        raw_text = json.dumps(data, ensure_ascii=False)
        if '"DamageEnergyType": "Force"' in raw_text or '"Energy": "Force"' in raw_text:
            enum_bad.append((fn, "Force inside EnergyType"))
        if '"Energy": "Negative"' in raw_text or '"DamageEnergyType": "Negative"' in raw_text:
            enum_bad.append((fn, "Negative instead of NegativeEnergy"))

    check("所有 .jbp 蓝图解析成功", not parse_errors and len(bps) == len(jbp_files),
          f"parsed={len(bps)}/{len(jbp_files)} err={parse_errors[:3]}")
    check("所有蓝图 GUID 唯一且为 32 位小写十六进制", not dup_guids and not bad_hex,
          f"dup={dup_guids[:3]} bad_hex={bad_hex[:3]}")
    check("单蓝图内所有组件 name 非空且唯一", not comp_name_bad, str(comp_name_bad[:5]))
    check("蓝图伤害枚举合法（无 Force 混入 Energy / 无 Negative 简称）", not enum_bad, str(enum_bad[:5]))

    # Blueprints.lst consistency if present
    lst_path = os.path.join(DATA_DIR, "blueprints.lst")
    if os.path.isfile(lst_path):
        with open(lst_path, encoding="utf-8-sig") as fh:
            lst_names = {line.strip() for line in fh if line.strip()}
        disk_names = set(jbp_files)
        check("data/blueprints.lst 与 blueprints/*.jbp 集合完全一致", lst_names == disk_names,
              f"missing={sorted(disk_names - lst_names)[:3]} extra={sorted(lst_names - disk_names)[:3]}")
    else:
        check("data/blueprints.lst 已生成", False, "missing data/blueprints.lst")

    # ---- 2. All !bp_ references resolve (internal or native all_guids.json)
    unresolved = defaultdict(list)
    for guid, data in bps.items():
        refs = []
        walk_refs(data, refs)
        for r in refs:
            if r not in bps and r not in native:
                unresolved[r].append(bp_files_by_guid.get(guid, guid))
    check("全部 !bp_ 引用可解析（内部或原生 all_guids.json）", not unresolved,
          f"unresolved={len(unresolved)} sample={list(unresolved.items())[:5]}")

    # ---- 3. Cross-Mod zero-collision gate against Phase 1 (0.1.14)
    p1_bp_dir = os.path.join(PHASE1_ROOT, "blueprints")
    p1_loc_path = os.path.join(PHASE1_ROOT, "data", "localization.json")
    p1_guids = set()
    p1_bp_count = 0
    if os.path.isdir(p1_bp_dir):
        for fn in os.listdir(p1_bp_dir):
            if not fn.endswith(".jbp"):
                continue
            p1_bp_count += 1
            try:
                p1_doc = load_json(os.path.join(p1_bp_dir, fn))
                if p1_doc.get("AssetId"):
                    p1_guids.add(p1_doc["AssetId"].lower())
            except Exception:
                pass
    p1_loc_keys = set()
    if os.path.isfile(p1_loc_path):
        p1_loc_doc = load_json(p1_loc_path)
        p1_loc_list = p1_loc_doc["LocalizedStrings"] if isinstance(p1_loc_doc, dict) else p1_loc_doc
        p1_loc_keys = {norm_key(e.get("Key")) for e in p1_loc_list if e.get("Key")}

    check("一期基线扫描完整（1191 蓝图与本地化表）", p1_bp_count == 1191 and len(p1_loc_keys) > 0,
          f"phase1_bps={p1_bp_count} phase1_loc={len(p1_loc_keys)}")

    exp_guids = {g.lower() for g in bps}
    guid_collisions = sorted(exp_guids & p1_guids)
    check("跨 Mod 零碰撞：与一期 1191 个蓝图 GUID 0 冲突", not guid_collisions,
          f"collisions={guid_collisions[:5]}")

    exp_loc_keys = [norm_key(e.get("Key")) for e in loc if e.get("Key")]
    loc_key_collisions = sorted(set(exp_loc_keys) & p1_loc_keys)
    check("跨 Mod 零碰撞：与一期全部本地化 Key 0 冲突", not loc_key_collisions,
          f"collisions={loc_key_collisions[:5]}")

    # ---- 4. 35 items integrity
    slugs = [i.get("slug") for i in items]
    guids = [i.get("guid") for i in items]
    check("恰好 35 件新装备且 slug 唯一、集合与设计总表一致",
          len(items) == 35 and len(set(slugs)) == 35 and set(slugs) == set(EXPECTED_ITEMS),
          f"count={len(items)} missing={sorted(set(EXPECTED_ITEMS) - set(slugs))[:5]} extra={sorted(set(slugs) - set(EXPECTED_ITEMS))[:5]}")
    check("35 件物品 GUID 唯一且全部存在于 blueprints/",
          len(set(guids)) == len(items) and all(g in bps for g in guids),
          f"missing={[g for g in guids if g not in bps][:5]}")

    by_slug = {i["slug"]: i for i in items if i.get("slug")}

    # Slot blueprint $type match
    slot_bad = []
    for slug, (exp_cn, exp_slot, _exp_shop, _exp_cost) in EXPECTED_ITEMS.items():
        it = by_slug.get(slug)
        if not it or it.get("guid") not in bps:
            continue
        actual_t = bp_type(bps[it["guid"]])
        want_t = SLOT_TO_BP_TYPE[exp_slot]
        if actual_t != want_t:
            slot_bad.append((slug, actual_t, want_t))
    check("35 件物品蓝图 $type 与设计槽位 100% 匹配", not slot_bad, str(slot_bad[:5]))

    # ---- 5. Item type x Enchantment blueprint type hard gate (prevent vendor NRE)
    ench_type_bad = []
    shield_comp_bad = []
    ench_feature_chain_bad = []
    for it in items:
        slug = it.get("slug", "?")
        ig = it.get("guid")
        if ig not in bps:
            continue
        idata = bps[ig]
        itype = bp_type(idata)

        if itype == "BlueprintItemShield":
            armor_ref = idata.get("m_ArmorComponent")
            weapon_ref = idata.get("m_WeaponComponent")
            if not (isinstance(armor_ref, str) and armor_ref.startswith("!bp_")):
                shield_comp_bad.append((slug, "missing m_ArmorComponent"))
            else:
                ag = armor_ref[4:]
                if ag in bps:
                    if bp_type(bps[ag]) != "BlueprintItemArmor":
                        shield_comp_bad.append((slug, f"m_ArmorComponent is {bp_type(bps[ag])}"))
                elif ag not in native:
                    shield_comp_bad.append((slug, f"m_ArmorComponent unresolved {ag}"))
            if not (isinstance(weapon_ref, str) and weapon_ref.startswith("!bp_")):
                shield_comp_bad.append((slug, "missing m_WeaponComponent"))
            else:
                wg = weapon_ref[4:]
                if wg in bps:
                    if bp_type(bps[wg]) != "BlueprintItemWeapon":
                        shield_comp_bad.append((slug, f"m_WeaponComponent is {bp_type(bps[wg])}"))
                elif wg not in native:
                    shield_comp_bad.append((slug, f"m_WeaponComponent unresolved {wg}"))
            # Direct m_Enchantments on BlueprintItemShield itself must not contain wrong types
            if idata.get("m_Enchantments"):
                shield_comp_bad.append((slug, f"shield root has m_Enchantments={idata.get('m_Enchantments')} (should be on m_ArmorComponent)"))

        for src, target_type, eg in collect_item_enchant_refs(idata, it, bps):
            if eg not in bps:
                continue
            et = bp_type(bps[eg])
            if target_type == "BlueprintItemWeapon":
                allowed = {"BlueprintWeaponEnchantment"}
            elif target_type == "BlueprintItemArmor":
                allowed = {"BlueprintArmorEnchantment", "BlueprintEquipmentEnchantment"}
            else:
                allowed = {"BlueprintEquipmentEnchantment"}
            if et not in allowed:
                ench_type_bad.append((slug, src, target_type, eg, et))

        # Check enchant -> AddUnitFeatureEquipment -> feature link when static/enchant is declared
        st = it.get("static") if isinstance(it.get("static"), dict) else it
        eg = st.get("enchant")
        fg = st.get("feature")
        if eg and fg:
            if eg not in bps or fg not in bps:
                ench_feature_chain_bad.append((slug, "missing enchant or feature bp"))
            else:
                grants = []
                find_components(bps[eg], "AddUnitFeatureEquipment", grants)
                granted_ids = {(c.get("m_Feature") or "").replace("!bp_", "") for c in grants}
                if fg not in granted_ids:
                    ench_feature_chain_bad.append((slug, f"enchant {eg} does not grant feature {fg}"))
                # Verify item (or shield armor component) carries this enchant
                if itype == "BlueprintItemShield":
                    ag = (idata.get("m_ArmorComponent") or "").replace("!bp_", "")
                    carrier_enchs = (bps.get(ag) or {}).get("m_Enchantments") or []
                else:
                    carrier_enchs = idata.get("m_Enchantments") or []
                if f"!bp_{eg}" not in carrier_enchs:
                    ench_feature_chain_bad.append((slug, f"carrier missing !bp_{eg}"))

    check("盾牌 m_ArmorComponent / m_WeaponComponent 结构合法（防商店 NRE）",
          not shield_comp_bad, str(shield_comp_bad[:5]))
    check("物品类型 × 附魔蓝图类型硬门禁（Weapon/Armor/Shield/Glasses/Usable 全覆盖）",
          not ench_type_bad, str(ench_type_bad[:6]))
    check("每件物品附魔→装备特性(AddUnitFeatureEquipment)链路完整",
          not ench_feature_chain_bad, str(ench_feature_chain_bad[:6]))

    # ---- 6. Archmage's Codex modes and equipment resource ownership
    codex_bad = codex_blueprint_errors(manifest, by_slug.get("archmages-codex"), bps)
    check("《大法师法典》宗师和瞬发蓝图契约（1–10 环、独立资源、宗师逐次施法穿透）",
          not codex_bad, str(codex_bad[:4]))
    resource_bad = equipment_resource_errors(items, bps)
    check("12 项装备资源与扩展蓝图及首次装备的初始化配置匹配",
          not resource_bad, str(resource_bad[:4]))

    # ---- 7. Chapter 1-4 safe vendor checks
    vendor_bad = []
    unsafe_vendors = []
    missing_native_tables = [k for k, g in SAFE_VENDOR_TABLES.items() if g not in native]
    check("第 1–4 章安全商店货表 GUID 全部存在于原生游戏数据", not missing_native_tables, str(missing_native_tables))

    v_by_item = defaultdict(list)
    table_counts = Counter()
    chapter_counts = Counter()
    for v in vendors:
        ig = v.get("item")
        tb = v.get("table") or ""
        v_by_item[ig].append(v)
        table_counts[tb] += 1
        low_tb = tb.lower()
        if tb not in SAFE_VENDOR_TABLES or any(kw in low_tb for kw in UNSAFE_VENDOR_KEYWORDS):
            unsafe_vendors.append((v.get("name") or ig, tb))
        else:
            chapter_counts[VENDOR_CHAPTER[tb]] += 1
        if v.get("count") != 1:
            vendor_bad.append((ig, f"count={v.get('count')}"))
        if not isinstance(v.get("cost"), int) or v["cost"] <= 0:
            vendor_bad.append((ig, f"cost={v.get('cost')}"))
        if ig in bps and bps[ig].get("m_Cost") != v.get("cost"):
            vendor_bad.append((ig, f"bp m_Cost={bps[ig].get('m_Cost')} != vendor cost={v.get('cost')}"))

    # Match manifest shop & cost
    shop_design_diff = []
    for it in items:
        slug = it.get("slug")
        ig = it.get("guid")
        vlist = v_by_item.get(ig) or []
        if len(vlist) != 1:
            vendor_bad.append((slug, f"vendor entries={len(vlist)}"))
            continue
        v = vlist[0]
        if it.get("shop") and v.get("table") != it.get("shop"):
            vendor_bad.append((slug, f"vendor table {v.get('table')} != manifest shop {it.get('shop')}"))
        # Shop distribution check against master plan (allows C2Wilcer=4 or 5, C4Storyteller=7 or 8)
        # Keep design exact table from master plan:
        # C1Jorum=1, C2Scroll=2, C2Wilcer=4, C3Arsinoe=6, C3Exotic=6, C4Innkeeper=8, C4Storyteller=8
        if slug in EXPECTED_ITEMS:
            _cn, _slot, exp_shop, exp_cost = EXPECTED_ITEMS[slug]
            if v.get("table") != exp_shop:
                shop_design_diff.append((slug, v.get("table"), exp_shop))
            if v.get("cost") != exp_cost:
                vendor_bad.append((slug, f"cost {v.get('cost')} != design {exp_cost}"))

    check("第 1–4 章安全商店核验：35 件唯一绑定、库存 1、价格一致、0 第 5 章、0 血肉市场",
          len(vendors) == 35 and set(v_by_item.keys()) == set(guids) and not unsafe_vendors and not vendor_bad,
          f"total={len(vendors)} unsafe={unsafe_vendors[:3]} bad={vendor_bad[:4]} ch={dict(sorted(chapter_counts.items()))}")
    check("35 件装备商店分配与设计明细表逐件一致", not shop_design_diff,
          f"diffs={shop_design_diff[:5]} tables={dict(sorted(table_counts.items()))}")

    # ---- 8. 35 icons hard check (128x128 8-bit RGBA PNG, 1:1 with data/icons/manifest.json)
    icon_manifest_path = os.path.join(ICON_DIR, "manifest.json")
    icon_problems = []
    icon_map = {}
    if not os.path.isfile(icon_manifest_path):
        icon_problems.append("missing data/icons/manifest.json")
    else:
        icon_doc = load_json(icon_manifest_path)
        icon_map = icon_doc.get("icons") if isinstance(icon_doc, dict) else {}
        if not isinstance(icon_map, dict):
            icon_problems.append("invalid data/icons/manifest.json format")
            icon_map = {}

    disk_pngs = set()
    if os.path.isdir(ICON_DIR):
        disk_pngs = {fn[:-4] for fn in os.listdir(ICON_DIR) if fn.endswith(".png")}
    else:
        icon_problems.append("missing data/icons directory")

    expected_slugs = set(EXPECTED_ITEMS.keys())
    missing_in_manifest = sorted(expected_slugs - set(icon_map.keys()))
    extra_in_manifest = sorted(set(icon_map.keys()) - expected_slugs)
    orphan_pngs = sorted(disk_pngs - set(icon_map.keys()))
    missing_pngs = sorted(set(icon_map.keys()) - disk_pngs)
    if missing_in_manifest:
        icon_problems.append(f"manifest missing={missing_in_manifest[:5]}")
    if extra_in_manifest:
        icon_problems.append(f"manifest extra={extra_in_manifest[:5]}")
    if orphan_pngs:
        icon_problems.append(f"orphan pngs={orphan_pngs[:5]}")
    if missing_pngs:
        icon_problems.append(f"missing pngs={missing_pngs[:5]}")

    for slug, rel_path in sorted(icon_map.items()):
        p = os.path.join(ROOT, rel_path.replace("/", os.sep))
        if not os.path.isfile(p):
            icon_problems.append((slug, f"missing file {rel_path}"))
            continue
        with open(p, "rb") as fh:
            hdr = fh.read(26)
        if len(hdr) < 26 or hdr[:8] != b"\x89PNG\r\n\x1a\n":
            icon_problems.append((slug, "invalid PNG header"))
            continue
        w, h = struct.unpack(">II", hdr[16:24])
        bit_depth, color_type = hdr[24], hdr[25]
        if (w, h, bit_depth, color_type) != (128, 128, 8, 6):
            icon_problems.append((slug, f"{w}x{h} depth={bit_depth} color={color_type}"))

    check("35 张图标硬核验（128×128 8-bit RGBA PNG，与 data/icons/manifest.json 一一对应，0 缺失 0 孤儿）",
          len(icon_map) == 35 and len(disk_pngs) == 35 and not icon_problems,
          str(icon_problems[:5]))

    # ---- 9. Sets, necro wildcards & mechanics contract
    sets_obj = manifest.get("sets")
    set_feats = extract_set_features(sets_obj)
    set_bad = []
    if len(set_feats) != 12:
        set_bad.append(f"expected 12 set features (5 sets: 3+3+2+2+2), got {len(set_feats)}")
    for sname, tier_k, fg in set_feats:
        if fg not in bps:
            set_bad.append((sname, tier_k, f"missing bp {fg}"))
    check("5 大新套装共 12 个可见套装 Feature 完整存在", not set_bad, str(set_bad[:5]))

    wildcards = manifest.get("necro_wildcards") or []
    wc_slugs = set()
    wc_guids = set()
    if isinstance(wildcards, list):
        for w in wildcards:
            if isinstance(w, str):
                if w in by_slug:
                    wc_slugs.add(w)
                else:
                    wc_guids.add(w)
            elif isinstance(w, dict):
                if w.get("slug"):
                    wc_slugs.add(w["slug"])
                elif w.get("guid"):
                    wc_guids.add(w["guid"])
    elif isinstance(wildcards, dict):
        if isinstance(wildcards.get("expansion_wildcard_guids"), list):
            wc_guids.update(wildcards["expansion_wildcard_guids"])
        else:
            wc_slugs = set(wildcards.keys())
    for wg in wc_guids:
        for it in items:
            if it.get("guid") == wg:
                wc_slugs.add(it["slug"])
    check("死灵泛用替补 necro_wildcards 覆盖 N1/N2/E2（3 件）",
          NECRO_WILDCARD_SLUGS.issubset(wc_slugs),
          f"got={sorted(wc_slugs)}")

    # ---- 10. Localization & Text Purity Gate
    loc_keys_raw = [e.get("Key") for e in loc]
    loc_by_norm = {}
    dup_loc_keys = []
    empty_zh = []
    for e in loc:
        nk = norm_key(e.get("Key"))
        if nk in loc_by_norm:
            dup_loc_keys.append(e.get("Key"))
        loc_by_norm[nk] = e
        if not (e.get("zhCN") or "").strip():
            empty_zh.append(e.get("SimpleName") or e.get("Key"))

    check("本地化 Key 唯一且全量含非空 zhCN",
          len(loc) > 0 and not dup_loc_keys and not empty_zh,
          f"count={len(loc)} dup={dup_loc_keys[:3]} empty_zh={empty_zh[:5]}")

    # Every text m_Key in blueprints resolves in localization.json
    missing_loc_keys = []
    for guid, data in bps.items():
        for field, val in data.items():
            if not isinstance(val, dict):
                continue
            if field in ("m_DisplayName", "m_Description", "m_DisplayNameText", "m_DescriptionText", "m_FlavorText"):
                mk = val.get("m_Key")
                if mk and norm_key(mk) not in loc_by_norm:
                    missing_loc_keys.append((bp_files_by_guid.get(guid, guid), field, mk))
    check("蓝图全部本地化 m_Key 均在 localization.json 中可解析", not missing_loc_keys, str(missing_loc_keys[:5]))

    # Item zhCN names match design table
    name_mismatch = []
    item_cn_names = set()
    for slug, (exp_cn, _slot, _shop, _cost) in EXPECTED_ITEMS.items():
        item_cn_names.add(exp_cn)
        it = by_slug.get(slug)
        if not it or it.get("guid") not in bps:
            continue
        mk = ((bps[it["guid"]].get("m_DisplayNameText") or {}).get("m_Key") or "")
        entry = loc_by_norm.get(norm_key(mk))
        got_cn = (entry or {}).get("zhCN")
        if got_cn != exp_cn:
            name_mismatch.append((slug, got_cn, exp_cn))
    check("35 件装备本地化中文名与设计总表 100% 一致", not name_mismatch, str(name_mismatch[:5]))

    # Visible Buff checks: icon, display name, clean short description, no bare item name, no awakening walls
    visible_buff_bad = []
    awakening_bad = []
    visible_buff_icons = defaultdict(list)
    for guid, data in bps.items():
        if bp_type(data) != "BlueprintBuff":
            continue
        if is_hidden_buff(data):
            continue
        fn = bp_files_by_guid.get(guid, guid)
        icon_guid = ((data.get("m_Icon") or {}).get("guid") or "")
        if not icon_guid:
            visible_buff_bad.append((fn, "missing m_Icon"))
        else:
            visible_buff_icons[icon_guid].append(fn)
        dn_obj = data.get("m_DisplayName") or {}
        ds_obj = data.get("m_Description") or {}
        dn_key = dn_obj.get("m_Key") or ""
        ds_key = ds_obj.get("m_Key") or ""
        if dn_obj.get("Shared") or ds_obj.get("Shared"):
            visible_buff_bad.append((fn, "uses external Shared text"))
        dn_txt = ((loc_by_norm.get(norm_key(dn_key)) or {}).get("zhCN") or "").strip()
        ds_txt = ((loc_by_norm.get(norm_key(ds_key)) or {}).get("zhCN") or "").strip()
        if not dn_txt:
            visible_buff_bad.append((fn, "empty m_DisplayName zhCN"))
        if not ds_txt:
            visible_buff_bad.append((fn, "empty m_Description zhCN"))
        if dn_txt in item_cn_names:
            visible_buff_bad.append((fn, f"buff title equals bare item name '{dn_txt}'"))
        if any(w in ds_txt for w in ("首次觉醒", "二次觉醒", "三次觉醒", "四次觉醒", "五次觉醒", "【I阶】", "【V阶】")):
            awakening_bad.append((fn, "awakening text leaked into buff"))
        if len(ds_txt) > 350:
            awakening_bad.append((fn, f"buff desc too long ({len(ds_txt)} chars)"))
    dup_buff_icons = [(ig, fns) for ig, fns in visible_buff_icons.items() if len(fns) > 1]
    check("所有非隐藏 Buff 具备独立图标、有效名称与干净短描述（无裸装备名/无觉醒长文）",
          not visible_buff_bad and not awakening_bad and not dup_buff_icons,
          str((visible_buff_bad[:4], awakening_bad[:4], dup_buff_icons[:3])))

    # Ability prefix check & HideDCFromTooltip check
    prefix_bad = []
    hide_dc_bad = []
    spell_comp_bad = []
    for guid, data in bps.items():
        bt = bp_type(data)
        if bt not in ("BlueprintAbility", "BlueprintActivatableAbility"):
            continue
        fn = bp_files_by_guid.get(guid, guid)
        dn_key = ((data.get("m_DisplayName") or {}).get("m_Key") or "")
        dn_txt = ((loc_by_norm.get(norm_key(dn_key)) or {}).get("zhCN") or "").strip()
        if "：" in dn_txt or any(dn_txt.startswith(cn + ":") or dn_txt.startswith(cn + "：") or dn_txt.startswith(cn + "·") for cn in item_cn_names):
            prefix_bad.append((fn, dn_txt))

        if bt == "BlueprintAbility":
            # Check SpellComponent if Type == Spell
            if data.get("Type") == "Spell":
                sc = []
                find_components(data, "SpellComponent", sc)
                if not sc:
                    spell_comp_bad.append((fn, "Type=Spell missing SpellComponent"))
            # Any ability with no saving throw must carry HideDCFromTooltip
            if not has_saving_throw(data):
                if not has_component(data, "HideDCFromTooltip"):
                    hide_dc_bad.append((fn, dn_txt))

    check("所有主动/开关能力无装备名前缀（无 '：' 前缀污染）", not prefix_bad, str(prefix_bad[:5]))
    check("所有无豁免主动能力均挂载 HideDCFromTooltip（防虚假 DC 11）", not hide_dc_bad, str(hide_dc_bad[:6]))
    check("所有 Type=Spell 主动均携带有效 SpellComponent", not spell_comp_bad, str(spell_comp_bad[:5]))

    # Duplicate DC/CL component check inside single BlueprintFeature
    dup_dc_feats = []
    for guid, data in bps.items():
        if bp_type(data) != "BlueprintFeature":
            continue
        comps = data.get("Components") or []
        c_all = sum(1 for c in comps if "IncreaseAllSpellsDC" in (c.get("$type") or ""))
        if c_all > 1:
            dup_dc_feats.append((bp_files_by_guid.get(guid, guid), f"IncreaseAllSpellsDC={c_all}"))
    check("单 BlueprintFeature 内无重复挂载 IncreaseAllSpellsDC", not dup_dc_feats, str(dup_dc_feats[:5]))

    # ---- 11. Forbidden word scan across entire workspace & C# Delegate persistence gate
    forbidden_hits = []
    scan_targets = [
        (BP_DIR, (".jbp",)),
        (DATA_DIR, (".json",)),
        (SRC_DIR, (".cs", ".csproj")),
        (os.path.join(ROOT, "tools"), (".py",)),
    ]
    for sdir, exts in scan_targets:
        if not os.path.isdir(sdir):
            continue
        for r, _, fs in os.walk(sdir):
            for fn in fs:
                if fn.endswith(exts):
                    p = os.path.join(r, fn)
                    txt = open(p, encoding="utf-8", errors="ignore").read()
                    if FORBIDDEN_WORD in txt:
                        forbidden_hits.append(os.path.relpath(p, ROOT))
    if FORBIDDEN_WORD in open(info_path, encoding="utf-8", errors="ignore").read():
        forbidden_hits.append("Info.json")
    check("全工程 0 禁词（blueprints / data / src / tools / Info.json）",
          not forbidden_hits, str(forbidden_hits[:5]))

    cs_files = []
    cs_delegates = []
    if os.path.isdir(SRC_DIR):
        for r, _, fs in os.walk(SRC_DIR):
            for fn in fs:
                if fn.endswith(".cs"):
                    p = os.path.join(r, fn)
                    cs_files.append(p)
                    txt = open(p, encoding="utf-8", errors="ignore").read()
                    if "UnitFactComponentDelegate" in txt:
                        cs_delegates.append(os.path.relpath(p, ROOT))
    check("C# 运行时源码存在且 0 自定义 UnitFactComponentDelegate 持久化",
          len(cs_files) > 0 and not cs_delegates,
          f"cs_files={len(cs_files)} delegates={cs_delegates[:5]}")

    return finish(len(bps), len(loc), len(vendors), len(items))


def finish(bp_cnt, loc_cnt, vendor_cnt, item_cnt):
    ok_all = all(ok for _, ok, _ in results)
    lines = []
    for name, ok, detail in results:
        tag = "PASS" if ok else "FAIL"
        if detail:
            sep = " :: " if not ok else " ("
            end = "" if not ok else ")"
            lines.append(f"{tag} {name}{sep}{detail}{end}")
        else:
            lines.append(f"{tag} {name}")
    passed = sum(1 for _, ok, _ in results if ok)
    total = len(results)
    lines.append("")
    lines.append(f"summary: {passed}/{total} checks passed")
    lines.append(f"blueprints={bp_cnt} loc={loc_cnt} vendors={vendor_cnt} items={item_cnt}")
    lines.append(f"RESULT: {'OK' if ok_all else 'FAIL'}")
    report = "\n".join(lines) + "\n"
    os.makedirs(REPORTS_DIR, exist_ok=True)
    with open(os.path.join(REPORTS_DIR, "validation.txt"), "w", encoding="utf-8") as fh:
        fh.write(report)
    print(report)
    return 0 if ok_all else 1


if __name__ == "__main__":
    sys.exit(main())
