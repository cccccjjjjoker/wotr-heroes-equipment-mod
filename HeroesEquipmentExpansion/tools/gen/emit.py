# -*- coding: utf-8 -*-
"""Generate HeroesEquipmentExpansion 0.2.0 blueprints (.jbp), localization, vendors, and manifest.

Namespace strictly isolated from Phase-1 HeroesEquipmentMod:
- Blueprint UUID5 prefix: "heroes-equipment-expansion/%s/%s"
- Localization UUID5 prefix: "heroes-equipment-expansion/loc/%s/%s"
"""
import copy
import json
import os
import sys
import uuid
import zipfile

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)

import dsl  # noqa: E402
import specials  # noqa: E402
import spec  # noqa: E402
import text as txt  # noqa: E402

MOD_ROOT = dsl.MOD_ROOT
OUT_BP = os.path.join(MOD_ROOT, "blueprints")
OUT_DATA = os.path.join(MOD_ROOT, "data")
V1_MANIFEST_PATH = os.path.join(dsl.V1_ROOT, "data", "manifest.json")

ZIP_PATH = r"D:/Steam/steamapps/common/Pathfinder Second Adventure/blueprints.zip"
NS = uuid.UUID("7a41b2c9-3d8e-4f10-9c52-8811aabbccdd")

_zip = zipfile.ZipFile(ZIP_PATH)
_by_name = {}
for _n in _zip.namelist():
    if _n.endswith(".jbp"):
        _base = os.path.basename(_n)[:-4]
        if _base not in _by_name or (_n.startswith("Spells/") and not _by_name[_base].startswith("Spells/")):
            _by_name[_base] = _n

_cache = {}


def guid_for(slug, part):
    return uuid.uuid5(NS, "heroes-equipment-expansion/%s/%s" % (slug, part)).hex


ENCHANT_ALIASES = {
    "ColdIron": "ColdIronWeaponEnchantment",
    "Adamantine": "AdamantineWeaponEnchantment",
}


def load_native(name):
    lookup = ENCHANT_ALIASES.get(name, name)
    if lookup in _cache:
        return _cache[lookup]
    for candidate in (lookup, lookup + "Enchantment", lookup + "Enchant", lookup + "Aligned"):
        if candidate in _by_name:
            raw = json.loads(_zip.read(_by_name[candidate]).decode("utf-8"))
            _cache[lookup] = raw
            return raw
    raise dsl.MissingDonor("blueprint " + name)


def tpl(name):
    with open(os.path.join(dsl.SAMPLES, name), encoding="utf-8") as f:
        return json.load(f)


def _strip_owner_strings(node):
    if isinstance(node, dict):
        if "m_Key" in node and node.get("Shared") is None:
            if "m_OwnerString" in node:
                node["m_OwnerString"] = ""
            if "m_OwnerPropertyPath" in node:
                node["m_OwnerPropertyPath"] = ""
        for v in node.values():
            _strip_owner_strings(v)
    elif isinstance(node, list):
        for v in node:
            _strip_owner_strings(v)


def _fix_component_names(bp):
    bp_guid = bp.get("AssetId") or "unknown"
    seen = set()
    counter = [0]

    def walk(node, is_root=False):
        if isinstance(node, dict):
            if not is_root and "$type" in node:
                cls = node["$type"].split(",")[-1].strip()
                cur = node.get("name") or ""
                valid = (
                    cur.startswith("$")
                    and not cur.endswith("$")
                    and "$" in cur[1:]
                    and cur not in seen
                )
                if not valid:
                    while True:
                        counter[0] += 1
                        cand = "$%s$%s" % (cls, uuid.uuid5(NS, "%s#%d#%s" % (bp_guid, counter[0], cls)))
                        if cand not in seen:
                            node["name"] = cand
                            seen.add(cand)
                            break
                else:
                    seen.add(cur)
            for v in node.values():
                walk(v, False)
        elif isinstance(node, list):
            for v in node:
                walk(v, False)

    walk(bp.get("Data"), True)


def write_bp(bp):
    os.makedirs(OUT_BP, exist_ok=True)
    _strip_owner_strings(bp)
    _fix_component_names(bp)
    name = bp["Data"]["name"]
    with open(os.path.join(OUT_BP, name + "." + bp["AssetId"] + ".jbp"), "w", encoding="utf-8") as f:
        json.dump(bp, f, ensure_ascii=False, indent=1)


LOC = []
_LOC_SEEN = set()


def loc_key(slug, field):
    return str(uuid.uuid5(NS, "heroes-equipment-expansion/loc/%s/%s" % (slug, field)))


def add_loc(slug, field, cn, en):
    key = loc_key(slug, field)
    if key not in _LOC_SEEN:
        _LOC_SEEN.add(key)
        LOC.append(dict(Key=key, SimpleName="%s.%s" % (slug, field), enGB=en, zhCN=cn))
    return key


def loc_ref(key, owner="", prop=""):
    return {
        "m_Key": key,
        "m_OwnerString": "",
        "m_OwnerPropertyPath": "",
        "m_JsonPath": "",
        "Shared": None,
    }


def build_resource(it, max_amount, tag="resource"):
    bp = copy.deepcopy(tpl("tpl_BlueprintAbilityResource.json"))
    bp["AssetId"] = guid_for(it["slug"], tag)
    bp["Data"]["name"] = "%s_Resource_%s" % (it["slug"], tag)
    bp["Data"]["m_MaxAmount"] = dict(bp["Data"]["m_MaxAmount"], BaseValue=int(max_amount))
    bp["Data"]["m_UseMax"] = False
    bp["Data"]["m_Max"] = int(max_amount)
    bp["Data"]["m_Min"] = 0
    key = tag + ".name"
    bp["Data"]["LocalizedName"] = loc_ref(loc_key(it["slug"], key))
    bp["Data"]["LocalizedDescription"] = dsl.empty_loc()
    add_loc(it["slug"], key, "%s 充能" % it["cn"], "%s charges" % it["en"])
    return bp


class _Ctx(object):
    guid_for = staticmethod(guid_for)
    write_bp = staticmethod(write_bp)
    load_native = staticmethod(load_native)
    build_resource = staticmethod(build_resource)
    tpl = staticmethod(tpl)
    add_loc = staticmethod(add_loc)
    loc_key = staticmethod(loc_key)
    loc_ref = staticmethod(loc_ref)


CTX = _Ctx()


def build_item_feature(it, extra_comps, extra_abils, extra_res):
    bp = copy.deepcopy(tpl("tpl_BlueprintFeature.json"))
    bp["AssetId"] = guid_for(it["slug"], "feature")
    bp["Data"]["name"] = "%s_Feature" % it["slug"]
    comps = specials.build_feature_components_from_dict(it["static"])
    comps.extend(extra_comps)
    if extra_abils:
        comps.append(dsl.add_facts(*extra_abils))
    for rg in extra_res:
        comps.append(dsl.ability_resources(rg))
    bp["Data"]["Components"] = comps
    bp["Data"]["m_DisplayName"] = loc_ref(loc_key(it["slug"], "feature.name"))
    bp["Data"]["m_Description"] = loc_ref(loc_key(it["slug"], "feature.desc"))
    bp["Data"]["m_DescriptionShort"] = dsl.empty_loc()
    bp["Data"]["m_Icon"] = None
    bp["Data"]["HideInUI"] = True
    bp["Data"]["HideInCharacterSheetAndLevelUp"] = True
    bp["Data"]["Ranks"] = 1
    bp["Data"]["ReapplyOnLevelUp"] = False
    bp["Data"]["IsClassFeature"] = True
    add_loc(it["slug"], "feature.name", it["cn"], it["en"])
    add_loc(it["slug"], "feature.desc", it["desc_zh"], it["desc_en"])
    write_bp(bp)
    return bp["AssetId"]


def build_item_enchant(it, feature_guid):
    kind = it["kind"]
    st = it["static"]
    slug = it["slug"]

    if kind in ("armor", "shield"):
        bp = copy.deepcopy(load_native("RobeOfFalseDeathEnchantment"))
        bp["AssetId"] = guid_for(slug, "enchant")
        bp["Data"]["name"] = "%s_Enchant" % slug
        bp["Data"]["PrototypeLink"] = None
        bp["Data"]["m_Overrides"] = []
        bp["Data"]["Comment"] = ""
        comps = []
        if st.get("armor_enh"):
            comps.append(dsl.armor_enh(st["armor_enh"]))
        if st.get("mithral"):
            comps.extend(copy.deepcopy(load_native("MithralArmorEnchant")["Data"]["Components"]))
        if st.get("adamantine"):
            comps.extend(copy.deepcopy(load_native("AdamantineArmorHeavyEnchant")["Data"]["Components"]))
        if st.get("advance_armor"):
            comps.append(dsl.advance_armor_stats(*st["advance_armor"]))
        comps.append(dsl.add_unit_feature_equipment(feature_guid))
        bp["Data"]["Components"] = comps
    elif kind == "weapon":
        enh = st.get("enh") or 5
        bp = copy.deepcopy(load_native("Enhancement%d" % enh))
        bp["AssetId"] = guid_for(slug, "enchant")
        bp["Data"]["name"] = "%s_Enchant" % slug
        bp["Data"]["PrototypeLink"] = None
        bp["Data"]["m_Overrides"] = []
        bp["Data"]["Comment"] = ""
        comps = [dsl.enhance_bonus(enh)]
        for p_name in st.get("pierce", []):
            native = load_native(p_name)
            comps.extend(copy.deepcopy(native["Data"].get("Components", [])))
        for ench_name in st.get("ench", []):
            native = load_native(ench_name)
            comps.extend(copy.deepcopy(native["Data"].get("Components", [])))
        comps.append(dsl.add_unit_feature_equipment(feature_guid))
        bp["Data"]["Components"] = comps
    else:
        # glasses, usable, feet, gloves, head, shirt, neck, shoulders, belt, wrist, ring
        bp = copy.deepcopy(load_native("RingOfEvasionEnchantment"))
        bp["AssetId"] = guid_for(slug, "enchant")
        bp["Data"]["name"] = "%s_Enchant" % slug
        bp["Data"]["PrototypeLink"] = None
        bp["Data"]["m_Overrides"] = []
        bp["Data"]["Comment"] = ""
        bp["Data"]["Components"] = [dsl.add_unit_feature_equipment(feature_guid)]

    bp["Data"]["m_EnchantmentCost"] = 10
    bp["Data"]["m_EnchantName"] = loc_ref(loc_key(slug, "enchant.name"))
    if "m_DisplayName" in bp["Data"]:
        bp["Data"]["m_DisplayName"] = loc_ref(loc_key(slug, "enchant.name"))
    bp["Data"]["m_Description"] = loc_ref(loc_key(slug, "enchant.desc"))
    bp["Data"]["m_Prefix"] = dsl.empty_loc()
    bp["Data"]["m_Suffix"] = dsl.empty_loc()
    add_loc(slug, "enchant.name", "%s附魔" % it["cn"], "%s Enchantment" % it["en"])
    add_loc(slug, "enchant.desc", txt.enchant_desc_zh(it), txt.enchant_desc_en(it))
    write_bp(bp)
    return bp["AssetId"]


def build_shield_armor_component(it, enchant_guid):
    slug = it["slug"]
    bp = copy.deepcopy(load_native("HeavyShieldArmorItemPlus5"))
    bp["AssetId"] = guid_for(slug, "shield_armor")
    bp["Data"]["name"] = "%s_ArmorComponent" % slug
    bp["Data"]["PrototypeLink"] = ""
    bp["Data"]["m_Overrides"] = []
    bp["Data"]["Comment"] = ""
    bp["Data"]["Components"] = []
    bp["Data"]["m_Type"] = "!bp_" + spec.HEAVY_SHIELD_ARMOR_TYPE
    bp["Data"]["m_Enchantments"] = ["!bp_" + enchant_guid]
    bp["Data"]["m_DisplayNameText"] = loc_ref(loc_key(slug, "name"))
    bp["Data"]["m_DescriptionText"] = loc_ref(loc_key(slug, "desc"))
    bp["Data"]["m_FlavorText"] = dsl.empty_loc()
    bp["Data"]["m_NonIdentifiedNameText"] = dsl.empty_loc()
    bp["Data"]["m_NonIdentifiedDescriptionText"] = dsl.empty_loc()
    write_bp(bp)
    return bp["AssetId"]


def build_adamantine_shield_weapon(it):
    slug = it["slug"]
    bp = copy.deepcopy(load_native("StandardWeaponHeavyShield"))
    bp["AssetId"] = guid_for(slug, "shield_weapon")
    bp["Data"].update(name=slug + "_WeaponComponent", PrototypeLink="", m_Overrides=[])
    bp["Data"]["m_Enchantments"].append("!bp_" + load_native("Adamantine")["AssetId"])
    write_bp(bp)
    return bp["AssetId"]


def build_item(it, enchant_guid):
    slug = it["slug"]
    kind = it["kind"]
    donor = copy.deepcopy(load_native(it["donor"]))
    bp = donor
    bp["AssetId"] = guid_for(slug, "item")
    bp["Data"]["name"] = slug
    bp["Data"]["PrototypeLink"] = ""
    bp["Data"]["m_Overrides"] = []
    bp["Data"]["Comment"] = ""
    bp["Data"]["Components"] = []
    bp["Data"]["m_Cost"] = int(it["cost"])
    bp["Data"]["m_Ability"] = None
    bp["Data"]["m_ActivatableAbility"] = None
    bp["Data"]["SpendCharges"] = False
    bp["Data"]["Charges"] = 0
    bp["Data"]["RestoreChargesOnRest"] = False

    armor_comp_guid = None
    if kind == "shield":
        armor_comp_guid = build_shield_armor_component(it, enchant_guid)
        bp["Data"]["m_ArmorComponent"] = "!bp_" + armor_comp_guid
        weapon_comp_guid = (build_adamantine_shield_weapon(it) if it["static"].get("adamantine")
                            else spec.HEAVY_SHIELD_WEAPON_COMP)
        bp["Data"]["m_WeaponComponent"] = "!bp_" + weapon_comp_guid
        if "m_Enchantments" in bp["Data"]:
            bp["Data"]["m_Enchantments"] = []
    else:
        bp["Data"]["m_Enchantments"] = ["!bp_" + enchant_guid]

    if kind == "armor" and it["static"].get("armor_type"):
        bp["Data"]["m_Type"] = "!bp_" + it["static"]["armor_type"]
    if kind == "armor" and it["static"].get("ignore_armor_proficiency"):
        bp["Data"]["Components"].append(dsl.comp("IgnoreArmorGroupComponent"))

    bp["Data"]["m_DisplayNameText"] = loc_ref(loc_key(slug, "name"))
    bp["Data"]["m_DescriptionText"] = loc_ref(loc_key(slug, "desc"))
    bp["Data"]["m_FlavorText"] = loc_ref(loc_key(slug, "flavor"))
    bp["Data"]["m_NonIdentifiedNameText"] = dsl.empty_loc()
    bp["Data"]["m_NonIdentifiedDescriptionText"] = dsl.empty_loc()
    add_loc(slug, "name", it["cn"], it["en"])
    add_loc(slug, "desc", txt.item_desc_zh(it), txt.item_desc_en(it))
    add_loc(slug, "flavor", it["flavor"], it["en"])
    write_bp(bp)
    return bp["AssetId"], armor_comp_guid


def load_v1_catalog():
    with open(V1_MANIFEST_PATH, encoding="utf-8") as fh:
        v1 = json.load(fh)
    by_slug = {it["slug"]: it["guid"] for it in v1.get("items", [])}
    return v1, by_slug


def main():
    os.makedirs(OUT_BP, exist_ok=True)
    os.makedirs(OUT_DATA, exist_ok=True)
    for f in os.listdir(OUT_BP):
        if f.endswith(".jbp"):
            os.remove(os.path.join(OUT_BP, f))

    LOC.clear()
    _LOC_SEEN.clear()

    v1_doc, v1_by_slug = load_v1_catalog()
    mechanics = []
    dyn_abilities = []
    codex_rods = []
    weapon_ranges = {}
    manifest_items = []
    vendors = []
    item_guid_by_slug = {}

    for it in spec.ITEMS:
        slug = it["slug"]
        extra_comps, extra_abils, extra_res = specials.build_item_specials(
            CTX, it, mechanics, dyn_abilities, codex_rods
        )
        feat_guid = build_item_feature(it, extra_comps, extra_abils, extra_res)
        ench_guid = build_item_enchant(it, feat_guid)
        item_guid, armor_comp_guid = build_item(it, ench_guid)
        item_guid_by_slug[slug] = item_guid

        if it["static"].get("range_feet"):
            weapon_ranges[item_guid] = int(it["static"]["range_feet"])
            mechanics.append({
                "kind": "weapon_range",
                "slug": slug,
                "feature": feat_guid,
                "item": item_guid,
                "weapon": item_guid,
                "range_feet": int(it["static"]["range_feet"]),
            })

        static_info = {
            "feature": feat_guid,
            "enchant": ench_guid,
            "abilities": extra_abils,
            "ability_resources": extra_res,
        }
        if armor_comp_guid:
            static_info["armor_component"] = armor_comp_guid

        entry = {
            "slug": slug,
            "name": slug,
            "guid": item_guid,
            "cn": it["cn"],
            "en": it["en"],
            "shop": it["shop"],
            "cost": int(it["cost"]),
            "stock": int(it["stock"]),
            "kind": it["kind"],
            "slot": it["slot"],
            "is_static": True,
            "set_tags": list(it.get("set_tags") or []),
            "feature": feat_guid,
            "enchant": ench_guid,
            "static": static_info,
        }
        if armor_comp_guid:
            entry["armor_component"] = armor_comp_guid
        manifest_items.append(entry)

        vendors.append({
            "table": it["shop"],
            "item": item_guid,
            "count": int(it["stock"]),
            "cost": int(it["cost"]),
            "name": slug,
        })

    sets_out = specials.build_sets(CTX, item_guid_by_slug, v1_by_slug, mechanics)
    commander_enduring_out = specials.build_commander_enduring(CTX)

    necro_wildcards = [
        {"slug": slug, "guid": item_guid_by_slug[slug]}
        for slug in ("dragon-skull", "tuidhanas-ashes", "mask-of-false-face")
    ]

    bp_files = sorted(f for f in os.listdir(OUT_BP) if f.endswith(".jbp"))
    with open(os.path.join(OUT_DATA, "blueprints.lst"), "w", encoding="utf-8") as fh:
        fh.write("\n".join(bp_files) + "\n")

    with open(os.path.join(OUT_DATA, "localization.json"), "w", encoding="utf-8") as fh:
        json.dump({"LocalizedStrings": LOC}, fh, ensure_ascii=False, indent=1)

    with open(os.path.join(OUT_DATA, "vendors.json"), "w", encoding="utf-8") as fh:
        json.dump(vendors, fh, ensure_ascii=False, indent=1)

    manifest_doc = {
        "mod_id": "HeroesEquipmentExpansion",
        "version": "0.2.1",
        "items_count": len(manifest_items),
        "items": manifest_items,
        "sets": sets_out,
        "commander_enduring": commander_enduring_out,
        "necro_wildcards": necro_wildcards,
        "codex_rods": codex_rods,
        "weapon_ranges": weapon_ranges,
        "dynamic_abilities": dyn_abilities,
        "mechanics": mechanics,
        "v1_sets": v1_doc.get("sets", {}),
    }
    with open(os.path.join(OUT_DATA, "manifest.json"), "w", encoding="utf-8") as fh:
        json.dump(manifest_doc, fh, ensure_ascii=False, indent=1)

    print("generated: items=%d blueprints=%d loc=%d vendors=%d sets=%d mechanics=%d dyn_abils=%d" % (
        len(manifest_items), len(bp_files), len(LOC), len(vendors), len(sets_out), len(mechanics), len(dyn_abilities)
    ))


if __name__ == "__main__":
    main()
