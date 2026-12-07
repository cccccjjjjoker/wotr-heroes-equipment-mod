"""Generate the mod blueprints (.jbp), localization pack, vendor table and manifest.

Design rules encoded here (see tools/gen/spec.py for the per-item data):

* every new blueprint is cloned from a native one and then edited, so the JSON
  shape, component fields and enum strings always match this game build;
* since 0.1.6 the tiers follow the native equipment shape (CloakOfMorta / SinmageStaff):
  the item blueprint carries the tier-I enchantment, the per-tier enchantment binds the
  weapon-bound effects (enhancement + rider dice) and grants the tier feature via
  AddUnitFeatureEquipment, and the feature carries everything resident on the wielder
  (stats, DC, CL, penetration, resistances, feats, triggers). No buffs anywhere;
* the C# driver swaps the item's tier enchantment per character level (add/remove on the
  item entity) and grants the actives (abilities / resonance / cross-mod clones).
"""
import json
import os
import sys
import uuid
import zipfile

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)

import dsl  # noqa: E402
import rods  # noqa: E402
import specials  # noqa: E402
import spec  # noqa: E402
import text as txt  # noqa: E402
import vanilla_text  # noqa: E402

MOD_ROOT = os.path.dirname(os.path.dirname(HERE))
OUT_BP = os.path.join(MOD_ROOT, "blueprints")
OUT_DATA = os.path.join(MOD_ROOT, "data")

ZIP_PATH = r"D:/Steam/steamapps/common/Pathfinder Second Adventure/blueprints.zip"
NS = uuid.UUID("6f9619ff-8b86-d011-b42d-00c04fc964ff")

# 0.1.13m 手工补入的 23 个蓝图冻结 AssetId，严格保持不漂移
FROZEN_GUIDS = {
    ("angelic-alliance", "AuraArea_1"): "cbd44f8adc5951f38e613460fd7e9d67",
    ("angelic-alliance", "AuraArea_2"): "fa690d613fd05651b8d08dd4df2caf1d",
    ("angelic-alliance", "AuraCarrier_1"): "c36dce41fd7658268db2a18ce7ed1498",
    ("angelic-alliance", "AuraCarrier_2"): "172504e12227510980bf264ae9d705e1",
    ("angelic-alliance", "AuraEffect_1"): "f414bb067c0050f4a79f1d23434acdd9",
    ("angelic-alliance", "AuraEffect_2"): "ef6e196f110b5ee6b24d01cdf0918629",
    ("staff-of-heaven", "AuraArea"): "b924a354be8e5df182c0cf5bda1647a3",
    ("staff-of-heaven", "AuraCarrier"): "58a8bbdeeece501a967b0d1c22b28f88",
    ("staff-of-heaven", "AuraEffect"): "2e89d392eae753c2bc6b4efd59b00e8d",
    ("arachne", "res_T4"): "233821bad08a523c90619a2b3c532dff",
    ("arachne", "res_T5"): "f92cf18be6da5034afeb99d3ef89f1ef",
    ("arachne", "ability4_Web_fixed"): "cdb6fbd183f75cf4864c54a5af3f3f35",
    ("arachne", "ability5_Web_fixed"): "529b703d5c8f5408b84f6dd6b7922f93",
    ("blade-of-binding", "res_T4"): "62ad31ce064a52aeb4240819bcba20f6",
    ("blade-of-binding", "ability4_SummonMonsterVSingle_fixed"): "d0f1ee1ed505521798188a89cbd7a932",
    ("dragon-flame-tongue", "res_T4"): "9f6dc6ef0c3d550196354f4eec049925",
    ("dragon-flame-tongue", "res_T5"): "1a0cce011a8f5d41acd3520e008211b5",
    ("dragon-flame-tongue", "ability4_Fireball_fixed"): "2ad2a873e1e553ec9108b2153fb91be4",
    ("dragon-flame-tongue", "ability5_Fireball_fixed"): "b0ccce012a02564fab28905d57cdce88",
    ("silksword-of-the-kirin", "res_T4"): "b1cccb622ee254d3b88aaabcf2885b01",
    ("silksword-of-the-kirin", "res_T5"): "f44ce27b877459ff8cebbf392df4930d",
    ("silksword-of-the-kirin", "ability4_DimensionDoor_fixed"): "1d00035efc5e5f2d9c7689039b815711",
    ("silksword-of-the-kirin", "ability5_DimensionDoor_fixed"): "e69fb861e6d25711bdae3f0b4049c7e0",
}

_zip = zipfile.ZipFile(ZIP_PATH)
_by_name = {}
for _n in _zip.namelist():
    if _n.endswith(".jbp"):
        _base = os.path.basename(_n)[:-4]
        # Prefer Spells/ over Buffs/ when names collide (e.g. Spells/Level3/Haste.jbp vs Buffs/Haste.jbp)
        if _base not in _by_name or (_n.startswith("Spells/") and not _by_name[_base].startswith("Spells/")):
            _by_name[_base] = _n

_cache = {}


def guid_for(slug, part):
    frozen = FROZEN_GUIDS.get((slug, part))
    if frozen:
        return frozen
    return uuid.uuid5(NS, "heroes-equipment/%s/%s" % (slug, part)).hex


ENCHANT_ALIASES = {
    "FlameBurst": "FlamingBurst",
    "ElderIce": "ElderFrost",
    "Cruel": "CruelEnchantment",
    "ColdIron": "ColdIronWeaponEnchantment",
    "Adamantine": "AdamantineWeaponEnchantment",
    "Good": "GoodAligned",
    "Chaos": "ChaoticAligned",
    "Chaotic": "ChaoticAligned",
    "Law": "LawfulAligned",
    "Lawful": "LawfulAligned",
    "Evil": "EvilAligned",
    "Lethal": "ElderToothEnchantmentLethal",
    "CritMult": "ImprovedCriticalMultiplerEnchantment",
    "Quickblade": "QuickbladeEnchant",
}

# Verified native BlueprintWeaponEnchantment GUIDs for split-layer dynasty weapons.
# Pinned by exact GUID so colliding names (e.g. Speed.jbp) always resolve to the real blueprint.
NATIVE_WEAPON_ENCHANT_GUIDS = {
    "Enhancement1": "d42fc23b92c640846ac137dc26e000d4",
    "Enhancement2": "eb2faccc4c9487d43b3575d7e77ff3f5",
    "Enhancement3": "80bb8a737579e35498177e1e3c75899b",
    "Enhancement4": "783d7d496da6ac44f9511011fc5f1979",
    "Enhancement5": "bdba267e951851449af552aa9f9e3992",
    "Enhancement6": "0326d02d2e24d254a9ef626cc7a3850f",
    "ColdIron": "e5990dc76d2a613409916071c898eee8",
    "Adamantine": "ab39e7d59dd12f4429ffef5dca88dc7b",
    "Good": "326da486cd9077242a0e25df7eb7cd78",
    "Evil": "785f58ae4af37d041a6924634b0f238f",
    "Law": "76c7f6e9f0618a64fa21905687e36133",
    "Lawful": "76c7f6e9f0618a64fa21905687e36133",
    "Chaos": "5781c3a3255f5be4a9f94c6faf0ac0c3",
    "Chaotic": "5781c3a3255f5be4a9f94c6faf0ac0c3",
    "Keen": "102a9c8c9b7a75e4fb5844e79deaf4c0",
    "Lethal": "b28d69b00bbd4e1438a3ca951ab8c860",
    "CritMult": "57b51dd8f352e99409dee709669e164f",
    "Speed": "f1c0c50108025d546b2554674ea1c006",
    "Quickblade": "1e428c24d94987c4cb20e38bfbf4e164",
    "Vorpal": "2f60bfcba52e48a479e4a69868e24ebc",
    "Holy": "28a9964d81fedae44bae3ca45710c140",
    "Unholy": "d05753b8df780fc4bb55b318f06af453",
    "Anarchic": "57315bc1e1f62a741be0efde688087e9",
    "Axiomatic": "0ca43051edefcad4b9b2240aa36dc8d4",
    "GhostTouch": "47857e1a5a3ec1a46adf6491b1423b4f",
    "Cruel": "629c383ffb407224398bb71d1bd95d14",
    "Heartseeker": "e252b26686ab66241afdf33f2adaead6",
    "Bleed": "ac0108944bfaa7e48aa74f407e3944e3",
    "BaneOutsiderEvil": "20ba9055c6ae1e44ca270c03feacc53b",
    "BaneLiving": "e1d6f5e3cd3855b43a0cb42f6c747e1c",
    "Flaming": "30f90becaaac51f41bf56641966c4121",
    "Frost": "421e54078b7719d40915ce0672511d0b",
    "Shock": "7bda5277d36ad114f9f9fd21d0dab658",
    "FlameBurst": "3f032a3cd54e57649a0cdad0434bf221",
    "FlamingBurst": "3f032a3cd54e57649a0cdad0434bf221",
    "ShockingBurst": "914d7ee77fb09d846924ca08bccee0ff",
    "IcyBurst": "564a6924b246d254c920a7c44bf2a58b",
    "ElderFlaming": "1735064e8f614d8ca0a065b5e051dbc1",
    "ElderShock": "27e28279803f4ef58fdd3ab76e68c376",
    "ElderFrost": "c9c2580b9b6c43e992acae157615deb5",
    "ElderFlamingBurst": "9ab28e024ad2448f8c76c9f60b398e6a",
    "ElderShockingBurst": "a30a16ee048e4d1fb186c5cf4a0984b0",
    "ElderIcyBurst": "3011dd343b1b41c4b49734b65ca26c5d",
}


def is_split_native(it):
    """True for the 32 tiered dynasty weapons whose standard enchants are split into native entries."""
    return (not it.get("static")) and bool(it.get("tiers")) and it.get("kind") in ("melee", "staff")


def resolve_tier_native_enchants(it, tier):
    """Ordered, deduplicated native BlueprintWeaponEnchantment GUIDs for one dynasty weapon tier."""
    if not is_split_native(it):
        return []
    names = []
    enh = tier.get("enh") or 0
    if enh:
        names.append("Enhancement%d" % enh)
    for p_name in tier.get("pierce", []):
        names.append(p_name)
    for ench_name in tier.get("ench", []):
        names.append(ench_name)
    out = []
    seen = set()
    for name in names:
        guid = NATIVE_WEAPON_ENCHANT_GUIDS.get(name)
        if not guid:
            guid = load_native(name)["AssetId"]
        if guid not in seen:
            seen.add(guid)
            out.append(guid)
    return out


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


def load_native_path(sub):
    for base, path in _by_name.items():
        if sub.lower() in path.lower():
            if base in _cache:
                return _cache[base]
            raw = json.loads(_zip.read(path).decode("utf-8"))
            _cache[base] = raw
            return raw
    raise dsl.MissingDonor("path " + sub)


def find_ability_with(component_name):
    for name, path in _by_name.items():
        raw = json.loads(_zip.read(path).decode("utf-8"))
        data = raw.get("Data", {})
        if data.get("$type", "").endswith("BlueprintAbility") and any(
            c.get("$type", "").endswith(", " + component_name)
            for c in data.get("Components", [])
        ):
            _cache[name] = raw
            return raw
    raise dsl.MissingDonor("ability with " + component_name)


def tpl(name):
    with open(os.path.join(dsl.TOOLS, "samples", name), encoding="utf-8") as f:
        return json.load(f)


def _strip_owner_strings(node):
    """Ensure every Shared=None LocalizedString clears m_OwnerString and m_OwnerPropertyPath."""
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
    """Assign deterministic, unique '$ClassName$uuid' names to all typed nodes in one blueprint."""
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


# --------------------------------------------------------------------------
# localization
# --------------------------------------------------------------------------
LOC = []
_LOC_SEEN = set()


def loc_key(slug, field):
    return str(uuid.uuid5(NS, "heroes-equipment/loc/%s/%s" % (slug, field)))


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


# --------------------------------------------------------------------------
# donor selection
# --------------------------------------------------------------------------
BASE_DONOR = {
    "Longsword": "LongswordPlus5",
    "Greatsword": "GreatswordPlus5",
    # 原版的 Estoc 没有 +5 版本（Weapons/Items 下只有 Standard/Masterwork/ColdIron），
    # 用 StandardEstoc 当外壳，增强加值由阶位自己写
    "Estoc": "StandardEstoc",
    # the War Mage's staff (DLC6 假面之舞 reward, QuarterstaffOfWarMageItem): its shell is the
    # in-game grip reference the user picked — the +N quarterstaff donors carry a different model
    # that reads as a one-hand club hold
    "Quarterstaff": "QuarterstaffOfWarMageItem",
    "Greataxe": "GreataxePlus5",
    "Scimitar": "ScimitarPlus5",
    "ElvenCurvedBlade": "ElvenCurvedBladePlus5",
    "Dagger": "DaggerPlus5",
    "Trident": "TridentPlus5",
    "HeavyCrossbow": "HeavyCrossbowPlus5",
    "Battleaxe": "BattleaxePlus5",
}


WEARABLE_EQUIP_KINDS = ("shoulders", "belt", "feet", "neck", "ring", "shirt", "wrist", "gloves", "head")
ARMOR_KINDS = ("armor",)
WEARABLE_KINDS = WEARABLE_EQUIP_KINDS + ARMOR_KINDS


def donor_item(it):
    if it["kind"] == "equipment":
        return load_native("CloakOfMorta")
    if it["kind"] in WEARABLE_KINDS:
        return load_native(it["donor"])
    name = BASE_DONOR[it["wtype"]]
    return load_native(name)


# --------------------------------------------------------------------------
# blueprint builders
# --------------------------------------------------------------------------
class _Ctx(object):
    """Bridge handed to specials.py so it can clone/write blueprints itself."""
    guid_for = staticmethod(guid_for)
    write_bp = staticmethod(write_bp)
    load_native = staticmethod(load_native)
    load_native_path = staticmethod(load_native_path)
    @staticmethod
    def build_resource(it, amount, tag):
        return build_resource(it, amount, tag=tag)

    tpl = staticmethod(tpl)
    add_loc = staticmethod(add_loc)
    loc_key = staticmethod(loc_key)
    loc_ref = staticmethod(loc_ref)


CTX = _Ctx()
SPECIAL_LOG = {}
MECHANICS = []
DYNAMIC_ABILITIES = []


def load_native_by_guid(guid):
    """Load a native blueprint by asset guid (via the all_guids index)."""
    cached = _cache.get("guid:" + guid)
    if cached is not None:
        return cached
    path = dsl.guid_path(guid)
    if not path:
        raise dsl.MissingDonor("guid " + guid)
    raw = json.loads(_zip.read(path).decode("utf-8"))
    _cache["guid:" + guid] = raw
    return raw


ELEMENT_CN = {"Fire": "火焰", "Cold": "寒冷", "Electricity": "电击", "Acid": "酸液",
              "Sonic": "音波", "Force": "力场", "Negative": "负能量", "Positive": "正能量"}

# 母本没有 m_Icon 时按 kind 借一件原生图标（穿甲剑只有白板 StandardEstoc 可当外壳）
_FALLBACK_ICON = {"melee": "LongswordPlus5", "staff": "QuarterstaffOfWarMageItem",
                  "equipment": "QuarterstaffOfWarMageItem"}
ENCH_CN = {"Flaming": "灼热", "Frost": "寒霜", "Shock": "电击", "Keen": "锐锋",
           "Corrosive": "酸蚀", "ShockingBurst": "电爆", "FlamingBurst": "火爆",
           "IcyBurst": "冰爆", "Thundering": "轰鸣", "Unholy": "邪恶", "Holy": "神圣",
           "Axiomatic": "秩序", "Anarchic": "混乱", "Bane": "克敌", "GhostTouch": "幽影触碰"}


def build_enchant(it, stage, tier, feature_guid):
    """Weapon/Armor/Equipment enchantment for one tier + equipment-feature grant.

    AddUnitFeatureEquipment is the native SinmageStaff/CloakOfMorta chain — while the item is
    wielded the enchantment grants the tier feature (resident stats/DC/triggers/resources) and
    removes it when the item leaves the slot. No buff is involved anywhere.
    """
    kind = it.get("kind")
    if kind in ARMOR_KINDS:
        tpl_bp = load_native("RobeOfFalseDeathEnchantment")
        bp = json.loads(json.dumps(tpl_bp))
        bp["AssetId"] = guid_for(it["slug"], "enchant%d" % stage)
        bp["Data"]["name"] = "%s_Enchant_T%d" % (it["slug"], stage)
        bp["Data"]["PrototypeLink"] = None
        bp["Data"]["m_Overrides"] = []
        bp["Data"]["Comment"] = ""
        comps = []
        if tier.get("armor_enh"):
            comps.append(dsl.armor_enh(tier["armor_enh"]))
        if tier.get("advance_armor"):
            comps.append(dsl.advance_armor_stats(*tier["advance_armor"]))
        comps.append(dsl.add_unit_feature_equipment(feature_guid))
        bp["Data"]["Components"] = comps
        score = spec.score_of(it, stage)
        if score:
            bp["Data"]["m_EnchantmentCost"] = score
        bp["Data"]["m_EnchantName"] = loc_ref(loc_key(it["slug"], "enchantT%d.name" % stage),
                                              it["slug"], "m_EnchantName")
        bp["Data"]["m_Description"] = loc_ref(loc_key(it["slug"], "enchantT%d.desc" % stage),
                                              it["slug"], "Description")
        bp["Data"]["m_Prefix"] = dsl.empty_loc()
        bp["Data"]["m_Suffix"] = dsl.empty_loc()
        add_loc(it["slug"], "enchantT%d.name" % stage,
                "%s 附魔" % it["cn"], "%s enchantment" % it["en"])
        polished = txt.static_polished_body(it)
        if polished:
            ench_zh = polished
        else:
            clauses = txt.tier_clauses(it, tier, None, stage)
            ench_zh = ("，".join(clauses) + "。") if clauses else it["cn"]
        add_loc(it["slug"], "enchantT%d.desc" % stage,
                ench_zh,
                "Permanent equipment bonuses and resident triggers.")
        return bp
    if kind in WEARABLE_EQUIP_KINDS or kind == "equipment":
        tpl_bp = load_native("RingOfEvasionEnchantment")
        bp = json.loads(json.dumps(tpl_bp))
        bp["AssetId"] = guid_for(it["slug"], "enchant%d" % stage)
        bp["Data"]["name"] = "%s_Enchant_T%d" % (it["slug"], stage)
        bp["Data"]["PrototypeLink"] = None
        bp["Data"]["m_Overrides"] = []
        bp["Data"]["Comment"] = ""
        bp["Data"]["Components"] = [dsl.add_unit_feature_equipment(feature_guid)]
        score = spec.score_of(it, stage)
        if score:
            bp["Data"]["m_EnchantmentCost"] = score
        bp["Data"]["m_EnchantName"] = loc_ref(loc_key(it["slug"], "enchantT%d.name" % stage),
                                              it["slug"], "m_EnchantName")
        bp["Data"]["m_Description"] = loc_ref(loc_key(it["slug"], "enchantT%d.desc" % stage),
                                              it["slug"], "Description")
        bp["Data"]["m_Prefix"] = dsl.empty_loc()
        bp["Data"]["m_Suffix"] = dsl.empty_loc()
        add_loc(it["slug"], "enchantT%d.name" % stage,
                "%s 附魔" % it["cn"], "%s enchantment" % it["en"])
        polished = txt.static_polished_body(it)
        if polished:
            ench_zh = polished
        else:
            clauses = txt.tier_clauses(it, tier, None, stage)
            ench_zh = ("，".join(clauses) + "。") if clauses else it["cn"]
        add_loc(it["slug"], "enchantT%d.desc" % stage,
                ench_zh,
                "Permanent equipment bonuses and resident triggers.")
        return bp

    enh = tier.get("enh") or 0
    tpl_bp = load_native("Enhancement%d" % max(enh, 1))
    bp = json.loads(json.dumps(tpl_bp))
    bp["AssetId"] = guid_for(it["slug"], "enchant%d" % stage)
    bp["Data"]["name"] = "%s_Enchant_T%d" % (it["slug"], stage)
    if is_split_native(it):
        # 0.1.15: Enhancement + pierce + standard weapon enchants are attached as separate native
        # BlueprintWeaponEnchantments (manifest native_enchants); never duplicate them here.
        comps = []
    else:
        comps = [dsl.enhance_bonus(enh)] if enh else []
        for p_name in tier.get("pierce", []):
            native = load_native(p_name)
            comps.extend(json.loads(json.dumps(native["Data"].get("Components", []))))
        for ench_name in tier.get("ench", []):
            native = load_native(ench_name)
            comps.extend(json.loads(json.dumps(native["Data"].get("Components", []))))
    for element, rolls, dice in tier.get("energy", []):
        comps.append(dsl.energy_dice(element, rolls, dice))
    comps.extend(specials.enchant_comps(tier))
    comps.append(dsl.add_unit_feature_equipment(feature_guid))
    bp["Data"]["Components"] = comps
    # 百宝袋读附魔价值定物品分与颜色：逐阶写目标分（spec.SCORES / score_of 已含未实装下调）
    score = spec.score_of(it, stage)
    if score:
        bp["Data"]["m_EnchantmentCost"] = score
    # per-item chip/description instead of the generic cloned native "+N 增强" text, and clear the
    # native EnhancementN suffix ("+2") that GetEnchantmentSuffixes appends to the weapon name
    # (user request: the card name reads 悲歌法杖, not 悲歌法杖 +2)
    bp["Data"]["m_EnchantName"] = loc_ref(loc_key(it["slug"], "enchantT%d.name" % stage),
                                          it["slug"], "m_EnchantName")
    bp["Data"]["m_DisplayName"] = loc_ref(loc_key(it["slug"], "enchantT%d.name" % stage),
                                          it["slug"], "DisplayName")
    bp["Data"]["m_Description"] = loc_ref(loc_key(it["slug"], "enchantT%d.desc" % stage),
                                          it["slug"], "Description")
    bp["Data"]["m_Prefix"] = dsl.empty_loc()
    bp["Data"]["m_Suffix"] = dsl.empty_loc()
    if it.get("static"):
        add_loc(it["slug"], "enchantT%d.name" % stage, it["cn"], it["en"])
    else:
        add_loc(it["slug"], "enchantT%d.name" % stage,
                "%s（%s 阶）" % (it["cn"], spec.TIER_ROMAN[stage - 1]),
                "%s (%s)" % (it["en"], spec.TIER_ROMAN[stage - 1]))
    # the card must carry the FULL current-tier picture: enhancement + resident stats + actives
    add_loc(it["slug"], "enchantT%d.desc" % stage,
            txt.enchant_full_desc(it, tier, stage),
            "Full effects of this tier: enhancement, resident bonuses and actives.")
    return bp


def tier_dice(tier):
    """Per-die spell damage bonus by spell descriptor; `dielec` is the legacy electricity-only key."""
    dice = dict(tier.get("die") or {})
    if tier.get("dielec"):
        dice[spec.ELEC] = dice.get(spec.ELEC, 0) + tier["dielec"]
    return dice


def _make_subfeature(it, stage, tag, comp):
    bp = json.loads(json.dumps(tpl("tpl_BlueprintFeature.json")))
    bp["AssetId"] = guid_for(it["slug"], "subfeat_T%d_%s" % (stage, tag))
    bp["Data"]["name"] = "%s_SubFeature_T%d_%s" % (it["slug"], stage, tag)
    bp["Data"]["Components"] = [comp]
    bp["Data"]["m_DisplayName"] = dsl.empty_loc()
    bp["Data"]["m_Description"] = dsl.empty_loc()
    bp["Data"]["m_DescriptionShort"] = dsl.empty_loc()
    bp["Data"]["m_Icon"] = None
    bp["Data"]["HideInUI"] = True
    bp["Data"]["HideInCharacterSheetAndLevelUp"] = True
    bp["Data"]["Ranks"] = 1
    bp["Data"]["ReapplyOnLevelUp"] = False
    bp["Data"]["IsClassFeature"] = True
    write_bp(bp)
    return bp["AssetId"]


def uid_comps(it, tier, stage=1):
    out = []
    subfeats = []
    for stat, value in tier.get("st", {}).items():
        out.append(dsl.stat(stat, value))
    for stat, val_spec in tier.get("st_desc", {}).items():
        pairs = val_spec if isinstance(val_spec, list) else [val_spec]
        for descr, value in pairs:
            out.append(dsl.stat(stat, value, descr))

    alldc = tier.get("alldc")
    if alldc:
        items = alldc if isinstance(alldc, list) else [alldc]
        for idx, item in enumerate(items):
            comp = dsl.all_spells_dc(item[1], item[0]) if isinstance(item, tuple) else dsl.all_spells_dc(item)
            if idx == 0:
                out.append(comp)
            else:
                subfeats.append(_make_subfeature(it, stage, "alldc_%d" % idx, comp))

    if tier.get("allcl"):
        out.append(dsl.stat("BonusCasterLevel", tier["allcl"]))

    for school, val_spec in tier.get("sdc", {}).items():
        if isinstance(val_spec, tuple):
            out.append(dsl.school_dc(school, val_spec[1], val_spec[0]))
        elif isinstance(val_spec, list):
            for descr, val in val_spec:
                out.append(dsl.school_dc(school, val, descr))
        else:
            out.append(dsl.school_dc(school, val_spec))
    for school, value in tier.get("scl", {}).items():
        out.append(dsl.school_cl(school, value))

    for save_type, value in (tier.get("save_dc") or {}).items():
        out.append(dsl.save_type_dc(save_type, value))

    if tier.get("reach"):
        out.append(dsl.stat("Reach", int(tier["reach"]), "Enhancement"))

    ddc_list = list(tier.get("ddc", {}).items())
    for idx, (bits, val_spec) in enumerate(ddc_list):
        comp = (dsl.descriptor_dc(bits, val_spec[1], val_spec[0])
                if isinstance(val_spec, tuple)
                else dsl.descriptor_dc(bits, val_spec, "UntypedStackable"))
        if idx == 0:
            out.append(comp)
        else:
            subfeats.append(_make_subfeature(it, stage, "ddc_%d" % idx, comp))

    dcl_list = list(tier.get("dcl", {}).items())
    for idx, (bits, value) in enumerate(dcl_list):
        comp = dsl.descriptor_cl(bits, value)
        if idx == 0:
            out.append(comp)
        else:
            subfeats.append(_make_subfeature(it, stage, "dcl_%d" % idx, comp))

    if tier.get("pen"):
        out.append(dsl.spell_penetration(tier["pen"]))
    if tier.get("dispel"):
        out.append(dsl.dispel_bonus(tier["dispel"]))
    if tier.get("dr"):
        out.append(dsl.dr_physical(tier["dr"]))
    for element, value in tier.get("res", {}).items():
        out.append(dsl.resist_energy(element, value))
    if tier.get("fort"):
        out.append(dsl.comp("AddFortification", Bonus=tier["fort"], UseContextValue=False,
                            Value=dsl._val(0), m_Flags=0))
    if tier.get("fastheal"):
        out.append(dsl.fast_healing(tier["fastheal"]))
    if tier.get("crit_imm"):
        out.append(dsl.crit_immunity())
    if tier.get("imm_prec"):
        out.append(dsl.comp("AddImmunityToPrecisionDamage", m_Flags=0))
    if tier.get("imm_drain"):
        out.append(dsl.immunity_energy_drain())
    if tier.get("imm_stat_dmg"):
        out.append(dsl.immunity_ability_damage(True))
    if tier.get("blindsight"):
        out.append(dsl.blindsense(tier["blindsight"], blindsight=True))
    if tier.get("sneak_dice"):
        out.append(dsl.sneak_dice(tier["sneak_dice"]))
    if tier.get("conceal"):
        kind = tier["conceal"]
        out.append(dsl.concealment(kind, "Displacement" if kind == "Total" else "Blur"))
    for bits in (tier.get("desc_imm") or []):
        out.append(dsl.buff_descriptor_immunity(bits))
        out.append(dsl.spell_immunity_to_descriptor(bits))
    if tier.get("sr"):
        sr = tier["sr"]
        if isinstance(sr, tuple) and sr[0] == "level":
            out.extend(dsl.spell_resistance_level(sr[1], div2=False))
        elif isinstance(sr, tuple) and sr[0] == "half":
            out.extend(dsl.spell_resistance_level(sr[1], div2=True))
        else:
            out.append(dsl.spell_resistance_flat(sr))
    for amount, levels in (tier.get("slots") or []):
        out.append(dsl.add_spells_per_day(amount, levels))

    for cond in tier.get("cond", []):
        if cond == "Fear":
            out.extend(dsl.fear_immunity_comps())
        else:
            out.append(dsl.condition_immunity(cond))
    for bits, value in tier_dice(tier).items():
        out.append(specials.spell_dice_bonus(bits, value))
    for spell_name, value in tier.get("listcl", {}).items():
        out.append(dsl.caster_level_for_ability(spell_name, value))
    for buff_name, caster_level in (tier.get("buffs") or {}).items():
        out.append(dsl.buff_fact(buff_name, caster_level))
    for prof in (tier.get("prof") or []):
        out.append(dsl.comp("AddProficiencies", m_Flags=0, m_Overrides=[],
                            m_RaceRestriction=None, ArmorProficiencies=[],
                            WeaponProficiencies=[prof]))
    if tier.get("aoo"):
        out.append(dsl.comp("AttackOfOpportunityAttackBonus", Bonus=dsl._val(tier["aoo"]),
                            Descriptor="Competence", NotAttackOfOpportunity=False, m_Flags=0))
    if subfeats:
        out.append(dsl.add_facts(*subfeats))
    return out


def build_feature(it, stage, tier, weapon_guid, res_guid, extra_resources=None, abilities=None):
    """Equipment feature carrying the tier's resident effects AND the tier's actives."""
    bp = json.loads(json.dumps(tpl("tpl_BlueprintFeature.json")))
    bp["AssetId"] = guid_for(it["slug"], "feature%d" % stage)
    bp["Data"]["name"] = "%s_Feature_T%d" % (it["slug"], stage)
    comps = uid_comps(it, tier, stage=stage)
    for feat_name in tier.get("feats", []):
        feat_guid = dsl.ref(feat_name)
        comps.append(dsl.add_feature_if_has_fact(feat_guid, feat_guid, True))
    extra, done, blocked, mech_recs, sp_res, sp_abils = specials.build(it, stage, tier, weapon_guid, CTX)
    comps.extend(extra)
    MECHANICS.extend(mech_recs)
    log = SPECIAL_LOG.setdefault(it["slug"], {})
    log[str(stage)] = dict(implemented=done, blocked=[list(b) for b in blocked])
    all_abilities = list(abilities or []) + list(sp_abils)
    if all_abilities:
        comps.append(dsl.add_facts(*all_abilities))
    resources = ([res_guid] if res_guid else []) + list(extra_resources or []) + list(sp_res)
    if any(a[0] == "LichSummonAbilityTier9" for a in tier.get("abil", [])):
        comps.append(rods.keep_charges(CTX, it, "ravener_charges_T%d" % stage, resources))
        resources = []
    for res in resources:
        comps.append(dsl.ability_resources(res))
    bp["Data"]["Components"] = comps
    bp["Data"]["m_DisplayName"] = loc_ref(loc_key(it["slug"], "tier%d.name" % stage),
                                         it["slug"], "DisplayName")
    bp["Data"]["m_Description"] = loc_ref(loc_key(it["slug"], "tier%d.desc" % stage),
                                          it["slug"], "Description")
    bp["Data"]["m_DescriptionShort"] = dsl.empty_loc()
    bp["Data"]["m_Icon"] = None
    # players read the effects from the item card — keep the sheet clean
    bp["Data"]["HideInUI"] = True
    bp["Data"]["HideInCharacterSheetAndLevelUp"] = True
    bp["Data"]["Ranks"] = 1
    bp["Data"]["ReapplyOnLevelUp"] = False
    bp["Data"]["IsClassFeature"] = True
    if it.get("static"):
        add_loc(it["slug"], "tier%d.name" % stage, it["cn"], it["en"])
    else:
        add_loc(it["slug"], "tier%d.name" % stage,
                "%s（%s 阶）" % (it["cn"], spec.TIER_ROMAN[stage - 1]),
                "%s (%s)" % (it["en"], spec.TIER_ROMAN[stage - 1]))
    polished = txt.static_polished_body(it) if it.get("static") else None
    add_loc(it["slug"], "tier%d.desc" % stage,
            polished if polished else txt.enchant_full_desc(it, tier, stage),
            tier_desc_en(it, tier, stage))
    return bp


STAT_CN = {"Strength": "力量", "Dexterity": "敏捷", "Constitution": "体质",
           "Intelligence": "智力", "Wisdom": "感知", "Charisma": "魅力"}
DESCRIPTOR_CN = {"Insight": "洞察", "Competence": "表现", "Morale": "士气", "Enhancement": "增强",
                 "Sacred": "崇圣", "Profane": "污邪", "Luck": "幸运", "Deflection": "偏斜",
                 "Resistance": "抗力", "UntypedStackable": "无类型"}
SCHOOL_CN = {"Abjuration": "防护系", "Conjuration": "咒法系", "Divination": "预言系",
             "Enchantment": "惑控系", "Evocation": "塑能系", "Necromancy": "死灵系",
             "Illusion": "幻术系", "Transmutation": "变化系", "Universal": "通用系"}
CONDITION_CN = {"Fatigued": "疲惫", "Exhausted": "力竭", "Sickened": "恶心", "Nauseated": "反胃",
                "Shaken": "惶恐", "Frightened": "惊惧", "Stunned": "眩晕", "Dazed": "恍惚",
                "Cowering": "畏缩", "Blindness": "目盲"}
DIE_CN = {spec.FIRE: "火焰", spec.ACID: "酸液", spec.COLD: "寒冷", spec.ELEC: "电击",
          spec.SONIC: "音波"}


def group_listcl(tier):
    """{bonus: [spell, ...]} for the named-spell caster-level list, order preserved."""
    grouped = {}
    for spell_name, value in tier.get("listcl", {}).items():
        grouped.setdefault(value, []).append(spell_name)
    return grouped


def tier_desc_bits(it, tier, stage):
    bits = ["%s 阶（%d 级）" % (spec.TIER_ROMAN[stage - 1], spec.TIER_LEVELS[stage - 1]),
            "增强加值 +%d" % (tier.get("enh") or 0)]
    for stat, value in tier.get("st", {}).items():
        bits.append("%s %+d（无类型）" % (STAT_CN.get(stat, stat), value))
    for stat, (descr, value) in tier.get("st_desc", {}).items():
        bits.append("%s %+d（%s）" % (STAT_CN.get(stat, stat), value,
                                     DESCRIPTOR_CN.get(descr, descr)))
    if tier.get("alldc"):
        bits.append("全部法术豁免难度 +%d" % tier["alldc"])
    if tier.get("allcl"):
        bits.append("全部法术施法者等级 +%d" % tier["allcl"])
    for school, value in tier.get("sdc", {}).items():
        bits.append("%s法术豁免难度 +%d" % (SCHOOL_CN.get(school, school), value))
    for school, value in tier.get("scl", {}).items():
        bits.append("%s法术施法者等级 +%d" % (SCHOOL_CN.get(school, school), value))
    if tier.get("ddc"):
        bits.append("元素法术豁免难度 +%s" % "/".join(str(v) for v in tier["ddc"].values()))
    if tier.get("pen"):
        bits.append("法术穿透 +%d" % tier["pen"])
    if tier.get("dispel"):
        bits.append("解除检定 +%d" % tier["dispel"])
    if tier.get("dr"):
        bits.append("伤害减免 %d/—" % tier["dr"])
    for element, value in tier.get("res", {}).items():
        bits.append("%s抗性 %d" % (ELEMENT_CN.get(element, element), value))
    if tier.get("fort"):
        bits.append("护命 %d%%" % tier["fort"])
    if tier.get("fastheal"):
        bits.append("快速治疗 %d" % tier["fastheal"])
    for cond in tier.get("cond", []):
        bits.append("免疫%s" % CONDITION_CN.get(cond, cond))
    if tier.get("dielec") or tier.get("die"):
        for mask, value in tier_dice(tier).items():
            bits.append("%s法术伤害每骰 +%d" % (DIE_CN.get(mask, "元素"), value))
    for value, spells in group_listcl(tier).items():
        bits.append("指定法术施法者等级 +%d（%s）"
                    % (value, "、".join(native_ability_cn(s) for s in spells)))
    for prof in (tier.get("prof") or []):
        out.append(dsl.comp("AddProficiencies", m_Flags=0, m_Overrides=[],
                            m_RaceRestriction=None, ArmorProficiencies=[],
                            WeaponProficiencies=[prof]))
    if tier.get("aoo"):
        bits.append("借机攻击命中 +%d" % tier["aoo"])
    for native_name, uses, cl, _dc in tier.get("abil", []):
        bits.append("可用%s（每休息 %d 次，固定施法者等级 %d）"
                    % (native_ability_cn(native_name), uses, cl))
    return bits


def tier_desc(it, tier, stage):
    return "；".join(tier_desc_bits(it, tier, stage))


def tier_desc_en(it, tier, stage):
    return "%s (level %d); enhancement +%d" % (
        spec.TIER_ROMAN[stage - 1], spec.TIER_LEVELS[stage - 1], tier.get("enh") or 0)


def build_resource(it, max_amount, stage=None, tag=None):
    bp = json.loads(json.dumps(tpl("tpl_BlueprintAbilityResource.json")))
    part = tag or (("res_T%d" % stage) if stage else "resource")
    bp["AssetId"] = guid_for(it["slug"], part)
    bp["Data"]["name"] = ("%s_Resource_%s" % (it["slug"], part))
    bp["Data"]["m_MaxAmount"] = dict(bp["Data"]["m_MaxAmount"], BaseValue=max_amount)
    bp["Data"]["m_UseMax"] = False
    bp["Data"]["m_Max"] = max_amount
    bp["Data"]["m_Min"] = 0
    key = part + ".name"
    bp["Data"]["LocalizedName"] = loc_ref(loc_key(it["slug"], key), it["slug"], "ResourceName")
    bp["Data"]["LocalizedDescription"] = dsl.empty_loc()
    add_loc(it["slug"], key,
            ("%s 充能（%s 阶）" % (it["cn"], spec.TIER_ROMAN[stage - 1])) if stage else ("%s 充能" % it["cn"]),
            ("%s charges (%s)" % (it["en"], spec.TIER_ROMAN[stage - 1])) if stage else ("%s charges" % it["en"]))
    return bp


RES_RANKS = ((6, 3), (8, 4), (10, 5))

# oblivion staff per-path resonance: design sheet 道途共鸣次数 A34-A43 (金龙/传奇/虫群 暂缓)
PATH_RESOURCE_PATHS = {
    "AngelSwordResource": "Mythic/Angel/AngelSword/AngelSwordResource.jbp",
    "DemonRageResource": "Mythic/Demon/DemonRage/DemonRageResource.jbp",
    "InquisitorBaneResource": "Classes/Inquisitor/Bane/InquisitorBaneResource.jbp",
    "AzataPerformanceResource": "Mythic/Azata/AzataAbilities/AzataPerformanceResource.jbp",
    "DeadlyMagicResource": "Mythic/Lich/LichUniqueAbilities/DeadlyMagic/DeadlyMagicResource.jbp",
    "TricksterFirstAscensionResource": "Mythic/Trickster/TricksterFirstAscensionResource.jbp",
    "HellsSealResource": "Mythic/Devil/HellsSeal/HellsSealResource.jbp",
}
PATH_CN = {"Angel": "天使", "Demon": "恶魔", "Aeon": "御衡者", "Azata": "灵使",
           "Lich": "巫妖", "Trickster": "诡计大师", "Devil": "魔鬼",
           "GoldDragon": "金龙", "Legend": "传奇", "SwarmThatWalks": "虫群"}
PATH_ABILITY_CN = {"Angel": "天堂宝剑", "Demon": "恶魔狂怒", "Aeon": "御衡破敌",
                   "Azata": "灵使之歌", "Lich": "夺命魔法", "Trickster": "妙趣横生",
                   "Devil": "地狱封印"}


def build_resonance_resource(it, rank_max, tag_suffix=""):
    bp = json.loads(json.dumps(tpl("tpl_BlueprintAbilityResource.json")))
    part = ("resonance_res%d%s" % (rank_max, tag_suffix))
    bp["AssetId"] = guid_for(it["slug"], part)
    bp["Data"]["name"] = "%s_Resonance_Res%d%s" % (it["slug"], rank_max, tag_suffix)
    bp["Data"]["m_MaxAmount"] = dict(bp["Data"]["m_MaxAmount"], BaseValue=rank_max)
    bp["Data"]["m_UseMax"] = False
    bp["Data"]["m_Max"] = rank_max
    bp["Data"]["m_Min"] = 0
    key = "reso%d%s.name" % (rank_max, tag_suffix)
    bp["Data"]["LocalizedName"] = loc_ref(loc_key(it["slug"], key), it["slug"], "ResourceName")
    bp["Data"]["LocalizedDescription"] = dsl.empty_loc()
    add_loc(it["slug"], key,
            "%s 共鸣（%d 次）" % (it["cn"], rank_max), "%s resonance (%d)" % (it["en"], rank_max))
    return bp


def build_resonance_ability(it, native_name, rank_max, res_guid, path=None, tag_suffix=""):
    native = load_native(native_name)
    bp = json.loads(json.dumps(native))
    part = "resonance%d_%s%s" % (rank_max, native_name, tag_suffix)
    bp["AssetId"] = guid_for(it["slug"], part)
    bp["Data"]["name"] = "%s_Resonance_T%d%s" % (it["slug"], rank_max, tag_suffix)
    keep = [c for c in bp["Data"].get("Components", [])
            if "AbilityResourceLogic" not in c.get("$type", "")]
    keep.append(dsl.resource_logic(res_guid, 1))
    if native_name in vanilla_text.NO_SAVE_SPELLS and not any(
        "HideDCFromTooltip" in c.get("$type", "") for c in keep
    ):
        keep.append(dsl.hide_dc_tooltip())
    bp["Data"]["Components"] = keep
    bp["Data"]["ActionType"] = "Free"
    bp["Data"]["m_IsFullRoundAction"] = False
    key = "reso%d%s.abil" % (rank_max, tag_suffix)
    bp["Data"]["m_DisplayName"] = loc_ref(loc_key(it["slug"], key + ".name"), "", "")
    bp["Data"]["m_Description"] = loc_ref(loc_key(it["slug"], key + ".desc"), "", "")
    p_code = path or it["resonance"]["path"]
    _path = txt.PATH_CN.get(p_code, p_code)
    add_loc(it["slug"], key + ".name",
            "%s（%s共鸣）" % (native_ability_cn(native_name), _path),
            "%s (%s resonance)" % (native_name, p_code))
    add_loc(it["slug"], key + ".desc",
            txt.resonance_card_desc(native_name, _path, rank_max),
            "Free action, spends one resonance charge of this item (%d per rest); %s path only."
            % (rank_max, p_code))
    return bp


def build_resonance_feature(it, rank_max, ability_guid, res_guid, tag_suffix=""):
    bp = json.loads(json.dumps(tpl("tpl_BlueprintFeature.json")))
    part = "resonance_feature%d%s" % (rank_max, tag_suffix)
    bp["AssetId"] = guid_for(it["slug"], part)
    bp["Data"]["name"] = "%s_ResonanceFeature_R%d%s" % (it["slug"], rank_max, tag_suffix)
    bp["Data"]["Components"] = [dsl.add_facts(ability_guid), dsl.ability_resources(res_guid)]
    key = "reso%d%s.name" % (rank_max, tag_suffix)
    bp["Data"]["m_DisplayName"] = loc_ref(loc_key(it["slug"], key), it["slug"], "DisplayName")
    bp["Data"]["m_Description"] = dsl.empty_loc()
    bp["Data"]["m_DescriptionShort"] = dsl.empty_loc()
    bp["Data"]["m_Icon"] = None
    bp["Data"]["HideInUI"] = True
    bp["Data"]["HideInCharacterSheetAndLevelUp"] = True
    bp["Data"]["Ranks"] = 1
    bp["Data"]["ReapplyOnLevelUp"] = False
    bp["Data"]["IsClassFeature"] = True
    return bp


def build_resonance_enchant(it, tag, desc_zh, desc_en):
    """Display-only weapon enchantment attached dynamically only when resonance is active."""
    tpl_bp = load_native("Enhancement1")
    bp = json.loads(json.dumps(tpl_bp))
    bp["AssetId"] = guid_for(it["slug"], "reso_ench_" + tag)
    bp["Data"]["name"] = "%s_ResoEnchant_%s" % (it["slug"], tag)
    bp["Data"]["Components"] = []
    bp["Data"]["m_EnchantmentCost"] = 0
    bp["Data"]["m_IdentifyDC"] = 0
    bp["Data"]["m_Prefix"] = dsl.empty_loc()
    bp["Data"]["m_Suffix"] = dsl.empty_loc()
    key = "reso_ench_" + tag
    bp["Data"]["m_EnchantName"] = loc_ref(loc_key(it["slug"], key + ".name"), it["slug"], "m_EnchantName")
    bp["Data"]["m_DisplayName"] = loc_ref(loc_key(it["slug"], key + ".name"), it["slug"], "DisplayName")
    bp["Data"]["m_Description"] = loc_ref(loc_key(it["slug"], key + ".desc"), it["slug"], "Description")
    add_loc(it["slug"], key + ".name", "共鸣", "Resonance")
    add_loc(it["slug"], key + ".desc", desc_zh, desc_en)
    return bp


def build_resonance_one(it, r, problems, idx=0):
    tag_suffix = "" if idx == 0 else ("_" + (r.get("path") or str(idx)).lower())
    entry = dict(path=r.get("path"), tier=r.get("tier", 5), buckets=[], passive=False)
    if r.get("per_path"):
        entry = dict(path=None, tier=r.get("tier", 5), buckets=[], passive=False, kind="path_resource")
        for path, res_name in r["per_path"]:
            try:
                res_guid = dsl.guid_by_path(PATH_RESOURCE_PATHS[res_name])
            except dsl.MissingDonor as exc:
                problems.append("%s resonance %s: %s" % (it["slug"], path, exc))
                entry["kind"] = "skipped"
                entry["reason"] = str(exc)
                break
            for rank in (6, 8, 10):
                plus = r["base_bonus"] + rank // 2
                suffix = "" if rank == 6 else "_r%d" % rank
                key = "pathres.%s%s" % (path.lower(), suffix)
                feat = json.loads(json.dumps(tpl("tpl_BlueprintFeature.json")))
                feat["AssetId"] = guid_for(it["slug"], "res_path_%s%s" % (path.lower(), suffix))
                feat["Data"].update(
                    name="%s_PathResource_%s%s" % (it["slug"], path, suffix),
                    Components=[dsl.increase_resource_amount(res_guid, plus)],
                    m_DisplayName=loc_ref(loc_key(it["slug"], key + ".name"), it["slug"], "DisplayName"),
                    m_Description=loc_ref(loc_key(it["slug"], key + ".desc"), it["slug"], "Description"),
                    m_DescriptionShort=dsl.empty_loc(), m_Icon=None, HideInUI=True,
                    HideInCharacterSheetAndLevelUp=True, Ranks=1, ReapplyOnLevelUp=False, IsClassFeature=True)
                write_bp(feat)
                desc_zh = "%s道途的%s资源上限 +%d。" % (PATH_CN[path], PATH_ABILITY_CN[path], plus)
                desc_en = "%s path %s resource cap +%d." % (path, res_name, plus)
                add_loc(it["slug"], key + ".name",
                        "%s：道途共鸣（%s）" % (it["cn"], PATH_CN[path]),
                        "%s: path resonance (%s)" % (it["en"], path))
                add_loc(it["slug"], key + ".desc", desc_zh, desc_en)
                ench_bp = build_resonance_enchant(it, "path_%s%s" % (path.lower(), suffix), desc_zh, desc_en)
                write_bp(ench_bp)
                entry["buckets"].append(dict(rank=rank, max=0, ability=None, resource=res_guid,
                                             feature=feat["AssetId"], enchant=ench_bp["AssetId"],
                                             path=path, plus=plus))
        return entry
    if r.get("rage_plus"):
        entry["kind"] = "rage_plus"
        entry["rage_plus"] = r["rage_plus"]
        entry["native"] = "DemonRageResource"
        try:
            native_guid = dsl.guid_by_path("Mythic/Demon/DemonRage/DemonRageResource.jbp")
            bp = json.loads(json.dumps(tpl("tpl_BlueprintFeature.json")))
            bp["AssetId"] = guid_for(it["slug"], "resonance_rage")
            bp["Data"]["name"] = "%s_ResonanceRage" % it["slug"]
            bp["Data"]["Components"] = [dsl.increase_resource_amount(native_guid, r["rage_plus"])]
            bp["Data"]["m_DisplayName"] = loc_ref(loc_key(it["slug"], "rage.name"), it["slug"], "DisplayName")
            bp["Data"]["m_Description"] = loc_ref(loc_key(it["slug"], "rage.desc"), it["slug"], "Description")
            bp["Data"]["m_DescriptionShort"] = dsl.empty_loc()
            bp["Data"]["m_Icon"] = None
            bp["Data"]["HideInUI"] = True
            bp["Data"]["HideInCharacterSheetAndLevelUp"] = True
            bp["Data"]["Ranks"] = 1
            bp["Data"]["ReapplyOnLevelUp"] = False
            bp["Data"]["IsClassFeature"] = True
            write_bp(bp)
            entry["feature"] = bp["AssetId"]
            desc_zh = "恶魔狂怒每日次数 +%d。" % r["rage_plus"]
            desc_en = "Demon rage uses per day +%d." % r["rage_plus"]
            add_loc(it["slug"], "rage.name", "%s：恶魔狂怒上限" % it["cn"], "%s: demon rage cap" % it["en"])
            add_loc(it["slug"], "rage.desc", desc_zh, desc_en)
            ench_bp = build_resonance_enchant(it, "rage" + tag_suffix, desc_zh, desc_en)
            write_bp(ench_bp)
            entry["enchant"] = ench_bp["AssetId"]
        except dsl.MissingDonor as exc:
            problems.append("%s resonance rage_plus: %s" % (it["slug"], exc))
            entry["kind"] = "skipped"
            entry["reason"] = str(exc)
        return entry
    if r.get("passive"):
        entry["kind"] = "passive"
        entry["passive"] = True
        try:
            entry["native_guid"] = dsl.ref(r["ability"])
            eff = txt.PASSIVE_RESO_DESC.get(r["ability"]) or ("常驻「%s」" % txt.name_cn(r["ability"]))
            desc_zh = eff + "。"
            desc_en = "Permanent %s." % r["ability"]
            ench_bp = build_resonance_enchant(it, "passive" + tag_suffix, desc_zh, desc_en)
            write_bp(ench_bp)
            entry["enchant"] = ench_bp["AssetId"]
        except dsl.MissingDonor as exc:
            problems.append("%s resonance passive %s: %s" % (it["slug"], r["ability"], exc))
            entry["kind"] = "skipped"
        return entry
    if not r.get("ability"):
        entry["kind"] = "skipped"
        entry["reason"] = "no native donor chosen in design (TBD)"
        return entry
    entry["kind"] = "active"
    for level_gate, rank_max in RES_RANKS:
        try:
            res = build_resonance_resource(it, rank_max, tag_suffix=tag_suffix)
            write_bp(res)
            ab = build_resonance_ability(it, r["ability"], rank_max, res["AssetId"],
                                         path=r.get("path"), tag_suffix=tag_suffix)
            write_bp(ab)
            feat = build_resonance_feature(it, rank_max, ab["AssetId"], res["AssetId"], tag_suffix=tag_suffix)
            write_bp(feat)
            desc_zh = "%s「%s」（每天 %d 次）。" % (txt.FREE, native_ability_cn(r["ability"]), rank_max)
            desc_en = "Free action %s (%d/day)." % (r["ability"], rank_max)
            ench_bp = build_resonance_enchant(it, "r%d%s" % (rank_max, tag_suffix), desc_zh, desc_en)
            write_bp(ench_bp)
            entry["buckets"].append(dict(rank=level_gate, max=rank_max, ability=ab["AssetId"],
                                         resource=res["AssetId"], feature=feat["AssetId"],
                                         enchant=ench_bp["AssetId"]))
        except dsl.MissingDonor as exc:
            problems.append("%s resonance %s r%d: %s" % (it["slug"], r["ability"], rank_max, exc))
            entry["kind"] = "skipped"
            entry["reason"] = str(exc)
            break
    return entry


def build_resonance(it, problems):
    r_list = it.get("resonances") or ([it["resonance"]] if it.get("resonance") else [])
    results = [build_resonance_one(it, r, problems, idx=i) for i, r in enumerate(r_list)]
    return results[0] if results else None


def build_resonances_all(it, problems):
    r_list = it.get("resonances") or ([it["resonance"]] if it.get("resonance") else [])
    return [build_resonance_one(it, r, problems, idx=i) for i, r in enumerate(r_list)]


def _ability_spell_level(native_bp, opts):
    if isinstance(opts, dict) and "spell_level" in opts:
        return int(opts["spell_level"])
    levels = [c["SpellLevel"] for c in native_bp["Data"].get("Components", [])
              if c.get("$type", "").endswith(", SpellListComponent") and isinstance(c.get("SpellLevel"), int)]
    return min(levels) if levels else -1


def _widen_dispel_max_sl(node, max_sl):
    if isinstance(node, dict):
        if "ContextActionDispelMagic" in node.get("$type", ""):
            node["m_MaxSpellLevel"] = dsl._val(int(max_sl))
        for v in node.values():
            _widen_dispel_max_sl(v, max_sl)
    elif isinstance(node, list):
        for v in node:
            _widen_dispel_max_sl(v, max_sl)


def build_ability(it, stage, native_name, uses, fixed_cl, dc, res_guid, special=None, mode="fixed",
                  suffix="", shared_pool=False, opts=None):
    """One item active (fixed params or dynamic scaling via EquipmentMechanics)."""
    opts = dict(opts or {})
    native = load_native(native_name)
    bp = json.loads(json.dumps(native))
    tag = "ability%d_%s_%s%s" % (stage, native_name, mode, suffix)
    bp["AssetId"] = guid_for(it["slug"], tag)
    bp["Data"]["name"] = "%s_%s_T%d_%s%s" % (it["slug"], native_name, stage, mode, suffix)

    is_dyn_cl = (fixed_cl == "dyn") or (opts.get("cl") == "dyn")
    is_dyn_dc = (dc == "dyn") or (opts.get("dc") == "dyn")
    cl_bonus = int(opts.get("cl_bonus", 0))
    dc_bonus = int(opts.get("dc_bonus", 0))
    action_type = opts.get("action")
    if action_type:
        bp["Data"]["ActionType"] = action_type
        if action_type in ("Swift", "Free"):
            bp["Data"]["m_IsFullRoundAction"] = False

    if "dispel_max_sl" in opts:
        _widen_dispel_max_sl(bp["Data"], opts["dispel_max_sl"])
    if opts.get("target_allies"):
        bp["Data"]["CanTargetEnemies"] = False
        bp["Data"]["CanTargetFriends"] = True
        bp["Data"]["CanTargetSelf"] = True

    drop = ["AbilityResourceLogic"] if (mode == "prepared" or (is_dyn_cl and is_dyn_dc)) \
        else ["AbilityResourceLogic", "ContextSetAbilityParams"]
    comps = [c for c in bp["Data"].get("Components", [])
             if not any(x in c.get("$type", "") for x in drop)]
    comps.append(dsl.resource_logic(res_guid, 1))

    is_no_save = (native_name in vanilla_text.NO_SAVE_SPELLS) or (dc in (0, None))
    if mode == "fixed":
        if is_dyn_cl or is_dyn_dc:
            spell_lvl = _ability_spell_level(native, opts)
            DYNAMIC_ABILITIES.append(dict(
                guid=bp["AssetId"],
                slug=it["slug"],
                stage=stage,
                native=native_name,
                cl_mode="dyn" if is_dyn_cl else "fixed",
                cl_value=0 if is_dyn_cl else int(fixed_cl),
                cl_bonus=cl_bonus,
                dc_mode="none" if is_no_save else ("dyn" if is_dyn_dc else "fixed"),
                dc_value=0 if (is_no_save or is_dyn_dc) else int(dc),
                dc_bonus=dc_bonus,
                spell_level=spell_lvl,
            ))
            # Allow ContextRankConfig(CasterLevel) to dynamically read RuleCalculateAbilityParams.CasterLevel
            params = dict(Add10ToDC=False,
                          CasterLevel=dsl._val(-1 if is_dyn_cl else int(fixed_cl)),
                          Concentration=dsl._val(-1),
                          SpellLevel=dsl._val(spell_lvl if spell_lvl >= 0 else -1))
            if not is_no_save and not is_dyn_dc and dc:
                params["DC"] = dsl._val(int(dc))
            comps.append(dsl.comp("ContextSetAbilityParams", **params))
        else:
            has_default_rank = any(
                "ContextRankConfig" in c.get("$type", "") and c.get("m_Type") == "Default"
                for c in comps)
            if not has_default_rank:
                comps.append(dsl.fixed_caster_level(fixed_cl))
            params = dict(Add10ToDC=False, CasterLevel=dsl._val(fixed_cl),
                          Concentration=dsl._val(-1), SpellLevel=dsl._val(-1))
            if dc and not is_no_save:
                params["DC"] = dsl._val(dc)
            comps.append(dsl.comp("ContextSetAbilityParams", **params))

    if opts.get("per_combat"):
        MECHANICS.append(dict(feature=guid_for(it["slug"], "feature%d" % stage),
                              weapon=guid_for(it["slug"], "item"),
                              slug=it["slug"], stage=stage,
                              kind="per_combat_res_only", per_combat_res=res_guid))

    if is_no_save and not any("HideDCFromTooltip" in c.get("$type", "") for c in comps):
        comps.append(dsl.hide_dc_tooltip())
    if native_name == "LichSummonAbilityTier9":
        actions = next(c["Actions"]["Actions"] for c in comps
                       if c["$type"].endswith(", AbilityEffectRunAction"))
        native_pool = actions[0]["m_SummonPool"]
        pool = json.loads(json.dumps(load_native_by_guid(native_pool[4:])))
        pool["AssetId"] = guid_for(it["slug"], "ravener_summon_pool")
        pool["Data"]["name"] = "DragonboneStaffRavenerSummonPool"
        write_bp(pool)
        for action in actions:
            if action.get("m_SummonPool") == native_pool:
                action["m_SummonPool"] = "!bp_" + pool["AssetId"]
    if native_name == "KiExtraAttack":
        bp["Data"]["ActionType"] = "Free"
        for c in bp["Data"]["Components"]:
            if c.get("$type", "").split(",")[-1].strip() != "AbilityEffectRunAction":
                continue
            for act in c.get("Actions", {}).get("Actions", []):
                if act.get("$type", "").split(",")[-1].strip() == "ContextActionApplyBuff":
                    act["AsChild"] = False
                    act["DurationValue"]["Rate"] = "Hours"
                    act["DurationValue"]["BonusValue"] = specials._simple(1)
    bp["Data"]["Components"] = comps
    loc_field = "abil%d_%s_%s%s" % (stage, native_name, mode, suffix)
    bp["Data"]["m_DisplayName"] = loc_ref(
        loc_key(it["slug"], loc_field + ".name"), "", "")
    bp["Data"]["m_Description"] = loc_ref(
        loc_key(it["slug"], loc_field + ".desc"), "", "")
    disp_cn = opts.get("name_cn") or native_ability_cn(native_name)
    add_loc(it["slug"], loc_field + ".name", disp_cn, native_name)
    if mode == "prepared":
        add_loc(it["slug"], loc_field + ".desc",
                "以自身法书的施法者等级与%s施放「%s」。"
                % (txt.DC, txt.name_cn(native_name)),
                "Cast %s using your own prepared spellbook caster level and DC." % native_name)
    else:
        add_loc(it["slug"], loc_field + ".desc",
                txt.ability_card_desc(native_name, uses, fixed_cl, dc,
                                      shared_pool=shared_pool, is_no_save=is_no_save, opts=opts),
                "Cast %s (%d uses)." % (native_name, uses))
    return bp


ABILITY_CN = {
    "RayOfEnfeeblement": "衰弱射线",
    "WavesOfExhaustion": "力竭波",
    "VampiricTouch": "吸血鬼之触",
    "CallLightning": "召雷术",
    "CallLightningStorm": "召唤雷暴",
    "Stormbolts": "风暴束",
    "RemoveFear": "移除恐惧",
    "GreaterHeroism": "高等英雄气概",
    "ThornBody": "荆棘之躯",
    "Fireball": "火球术",
    "FireStorm": "烈焰风暴",
    "HoldMonster": "定身怪物",
    "HoldMonsterMass": "群体定身怪物",
    "SummonMonsterV": "召唤怪物 V",
    "SummonMonsterVSingle": "召唤怪物 V",
    "SummonMonsterVIISingle": "召唤怪物 VII",
    "SummonMonsterVIIISingle": "召唤怪物 VIII",
    "SummonMonsterIXSingle": "召唤怪物 IX",
    "Shout": "咆哮术",
    "ShoutGreater": "高等咆哮术",
    "GreaterShout": "高等咆哮术",
    "IceStorm": "冰风暴",
    "Tsunami": "津波",
    "DispelMagic": "解除魔法",
    "DispelMagicGreater": "高等解除魔法",
    "HeroicInvocation": "英雄祈神",
    "BreathOfLife": "生命之息",
    "BreathOfLifeCast": "生命之息",
    "DeathWard": "防死结界",
    "Web": "蛛网术",
    "Haste": "加速术",
    "DimensionDoor": "次元门",
    "DimensionDoorCasterOnly": "单体任意门",
    "InvisibilityGreater": "高等隐形术",
    "BreakEnchantment": "破除魔咒",
    "HeroesFeast": "英雄祈神",
    "LightningBolt": "闪电束",
    "AngelFortressOfTheFaithful": "信仰堡垒",
    "AngelArmyOfHeaven": "天堂军势",
    "Prayer": "祈祷术",
    "FreedomOfMovement": "行动自如",
    "HeroismGreater": "高等英雄气概",
    "Barkskin": "树肤术",
    "ProtectionFromArrows": "防护箭矢",
    "Stoneskin": "石肤术",
    "Blur": "朦胧术",
    "Displacement": "移位术",
    "SummonDragonI": "召唤巨龙 I",
    "LichSummonAbilityTier9": "召唤掠劫亡龙",
    "GoldenDragonBreathAbility": "金龙吐息",
    "KiExtraAttack": "战斗鼓舞",
    "Slow": "缓慢术",
    "ChaosHammer": "混沌之锤",
    "AnimateDead": "操纵亡者",
    "PhantasmalKiller": "魅影杀手",
    "Weird": "诡影杀手",
    "PowerFromDeath": "死亡之力",
    "DimensionalAnchor": "次元锚",
    "SlayLiving": "杀生术",
    "BestowCurse": "降咒",
    "Doom": "丧志术",
    "Heal": "医疗术",
    "Glitterdust": "闪光尘",
    "FeatherFall": "羽落术",
    "TrueStrike": "克敌机先",
}


def native_ability_cn(name):
    return txt.name_cn(name)


DISPEL_KINDS = {
    "oblivion_dispel": ("DispelMagicTarget", 1, None, "单体解除"),
    "oblivion_greater_dispel": ("DispelMagicGreaterTarget", 8, None, "单体高等解除"),
}

# The real Mage's Disjunction is TTT Base's registered spell; it is referenced, never rebuilt.
# Registrar clones the live blueprint at runtime and appends the patch built here.
TTT_DISJUNCTION = {
    "ttt_guid": "85f616bb-9d05-4f66-9f35-7636c6c06338",  # TTT Base MagesDisjunctionAbility
    "ttt_assemblies": ["TabletopTweaks-Core", "TabletopTweaks-Base"],
}


def build_disjunction_manifest(it, stage, tier, res_guid):
    """Manifest entry for the oblivion staff's Mage's Disjunction active.

    No .jbp is written for this ability. Verified against the decompiled game/TTT code:
    - ContextSetAbilityParams is applied in the RuleCalculateAbilityParams constructor and pins
      the cast params; TTT's own ContextRankConfig reads that pinned CasterLevel for the
      1min/CL suppression duration, so the patch alone fixes it at 35 minutes;
    - ContextActionDisjointEnchantments rolls Will (the pinned DC 38) per magic item;
    - TTT's dispel runs with CheckType.None: spell effects in the radius are removed outright.
    Nothing in the foreign blueprint object is modified.
    """
    guid = guid_for(it["slug"], "disjunction%d" % stage)
    key = "disjunction%d" % stage
    name_key = add_loc(it["slug"], key + ".name",
                       "法师裂解术",
                       "Mage's Disjunction")
    body = vanilla_text.VANILLA_SPELLS.get("MagesDisjunction", {}).get("desc_zh", "").strip()
    footer = ("装备主动（固定施法者等级 35，手选 40 英尺落点，范围内法术效果直接解除、敌方召唤物消灭，"
              "魔法物品逐件意志检定 DC 38 失败压制 35 分钟）：每天 %d 次（共用充能；引用 TabletopTweaks-Base，缺席时不可用）。"
              % (tier.get("pool") or 0))
    desc_zh = (body + "\n\n" + footer) if body else (
        "固定施法者等级 35。手选 40 英尺落点，取消选点不扣次；范围内源自法术的效果直接解除，"
        "敌方召唤物消灭；范围内魔法物品逐件意志检定（DC 38），失败则附魔被压制 35 分钟。"
        "与单体解除、高等解除共用本阶 %d 次充能。引用 TabletopTweaks-Base 的法师裂解术，"
        "该 Mod 缺席时此主动不可用。" % (tier.get("pool") or 0))
    desc_key = add_loc(it["slug"], key + ".desc",
                       desc_zh,
                       "Fixed caster level 35. Pick a point, 40 ft, cancel is free. Spell effects in "
                       "the radius are removed outright and enemy summons die. Magic items roll one "
                       "Will save each (DC 38); on a failure their enchantments are suppressed for "
                       "35 minutes. Shares the tier's %d charges with the two dispels. References "
                       "TabletopTweaks-Base's Mage's Disjunction; unavailable without that mod."
                       % (tier.get("pool") or 0))
    return dict(
        guid=guid,
        ttt_guid=TTT_DISJUNCTION["ttt_guid"],
        ttt_assemblies=list(TTT_DISJUNCTION["ttt_assemblies"]),
        stage=stage,
        resource=res_guid,
        enemy_only=False,
        fixed_cl=35,
        fixed_dc=38,
        name_key=name_key,
        desc_key=desc_key,
        patch=[
            dsl.comp("ContextSetAbilityParams", Add10ToDC=False,
                     CasterLevel=dsl._val(35), Concentration=dsl._val(-1),
                     SpellLevel=dsl._val(-1), DC=dsl._val(38)),
            dsl.resource_logic(res_guid, 1),
        ],
    )


def _patch_dispel_actions(node, count, bonus):
    if isinstance(node, dict):
        if "ContextActionDispelMagic" in node.get("$type", ""):
            node["m_StopAfterCountRemoved"] = True
            node["m_CountToRemove"] = dsl._val(count)
            node["CheckBonus"] = bonus
            node["OnlyTargetEnemyBuffs"] = True
            node["m_BuffType"] = "FromSpells"
            node["m_UseMaxCasterLevel"] = False
        for value in node.values():
            _patch_dispel_actions(value, count, bonus)
    elif isinstance(node, list):
        for value in node:
            _patch_dispel_actions(value, count, bonus)


def _patch_area(node, radius):
    if isinstance(node, dict):
        if "AbilityTargetsAround" in node.get("$type", ""):
            node.setdefault("m_Radius", {})["m_Value"] = radius
            node["m_TargetType"] = "Enemy"
        for value in node.values():
            _patch_area(value, radius)
    elif isinstance(node, list):
        for value in node:
            _patch_area(value, radius)


def build_dispel_ability(it, stage, tag, bonus, res_guid, shown=None, shared=True, uses=1):
    """bonus lands on ContextActionDispelMagic.CheckBonus; shown is the number written to the
    description (defaults to bonus). The oblivion staff passes shown=its resident bonus and
    bonus=0 so the character-level DispelCasterLevelCheckBonus is never counted twice."""
    if shown is None:
        shown = bonus
    native_name, count, radius, cn = DISPEL_KINDS[tag]
    native = load_native(native_name)
    bp = json.loads(json.dumps(native))
    bp["AssetId"] = guid_for(it["slug"], "%s%d" % (tag, stage))
    bp["Data"]["name"] = "%s_%s_T%d" % (it["slug"], tag, stage)
    comps = [c for c in bp["Data"].get("Components", [])
             if not any(x in c.get("$type", "") for x in
                        ("AbilityResourceLogic", "ContextSetAbilityParams"))]
    if radius:
        comps = [c for c in comps
                 if c.get("$type", "").split(",")[-1].strip() != "AbilityEffectRunAction"]
    bp["Data"]["Components"] = comps
    _patch_dispel_actions(bp["Data"], count, bonus)
    if radius:
        _patch_area(bp["Data"], radius)
    comps.append(dsl.resource_logic(res_guid, 1))
    if not any("ContextRankConfig" in c.get("$type", "") and c.get("m_Type") == "Default"
               for c in comps):
        comps.append(dsl.fixed_caster_level(35))
    params = dict(Add10ToDC=False, CasterLevel=dsl._val(35),
                  Concentration=dsl._val(-1), SpellLevel=dsl._val(-1))
    if radius:
        params["DC"] = dsl._val(38)
    comps.append(dsl.comp("ContextSetAbilityParams", **params))
    if not radius and not any("HideDCFromTooltip" in c.get("$type", "") for c in comps):
        comps.append(dsl.hide_dc_tooltip())
    key = "%s%d" % (tag, stage)
    bp["Data"]["m_DisplayName"] = loc_ref(loc_key(it["slug"], key + ".name"), "", "")
    bp["Data"]["m_Description"] = loc_ref(loc_key(it["slug"], key + ".desc"), "", "")
    add_loc(it["slug"], key + ".name", cn, cn)
    vkey = "DispelMagicGreater" if "Greater" in native_name else "DispelMagic"
    vbody = vanilla_text.VANILLA_SPELLS.get(vkey, {}).get("desc_zh", "").strip()
    extra = "手选 40 英尺半径落点，仅作用于敌人，取消选点不消耗次数；意志 DC 38。" if radius else ""
    pool_txt = "共用本阶充能。" if shared else ("每天 %d 次。" % uses)
    footer = ("装备主动（固定施法者等级 35，解除检定 +%d，最多解除 %d 项法术）：%s%s"
              % (shown, count, extra, pool_txt))
    add_loc(it["slug"], key + ".desc",
            (vbody + "\n\n" + footer) if vbody else footer,
            "Fixed caster level 35, dispel check +%d, up to %d spells. %sSpends one charge."
            % (shown, count, "Pick a point, enemies only, 40 ft, cancel is free. Will DC 38. " if radius else ""))
    return bp


def build_disjunction_fallback(it, stage, bonus, res_guid):
    """Fallback when no ground-target ability exists in this build."""
    bp = build_ability(it, stage, "DispelMagicGreater", 1, 35, 38, res_guid)
    bp["AssetId"] = guid_for(it["slug"], "disjunction%d" % stage)
    bp["Data"]["name"] = "%s_Disjunction_T%d" % (it["slug"], stage)
    return bp


# --------------------------------------------------------------------------
# item + manifest
# --------------------------------------------------------------------------
def build_item(it, base_enchant_guid=None):
    """Item shell. The tier-I enchantment goes on the blueprint's m_Enchantments intrinsically
    (native shape — the item spawns with its tier-I enchantment, the driver swaps it per tier)."""
    donor = donor_item(it)
    bp = json.loads(json.dumps(donor))
    bp["AssetId"] = guid_for(it["slug"], "item")
    bp["Data"]["name"] = it["slug"]
    bp["Data"]["m_Cost"] = it["cost"]
    bp["Data"]["m_Weight"] = bp["Data"].get("m_Weight", 0)
    enchs = ["!bp_" + base_enchant_guid] if base_enchant_guid else []
    tier0 = it.get("static") or (it["tiers"][0] if it.get("tiers") else {})
    for ng in resolve_tier_native_enchants(it, tier0):
        ref_str = "!bp_" + ng
        if ref_str not in enchs:
            enchs.append(ref_str)
    for ve in tier0.get("van_ench", []):
        ref_str = "!bp_" + load_native(ve)["AssetId"]
        if ref_str not in enchs:
            enchs.append(ref_str)
    bp["Data"]["m_Enchantments"] = enchs
    if not bp["Data"].get("m_Icon"):
        # 母本是没图标的白板件（例如穿甲剑只有 StandardEstoc 可当外壳）时借一件同类的图标，
        # 免得物品卡空一块；有六代渲染图标的件运行时会由 Icons 覆盖成自定义图。
        fallback = _FALLBACK_ICON.get(it.get("kind") or "", "QuarterstaffOfWarMageItem")
        bp["Data"]["m_Icon"] = json.loads(json.dumps(load_native(fallback)["Data"]["m_Icon"]))
    bp["Data"]["m_Ability"] = None
    bp["Data"]["m_ActivatableAbility"] = None
    bp["Data"]["SpendCharges"] = False
    bp["Data"]["Charges"] = 0
    bp["Data"]["RestoreChargesOnRest"] = False
    if it.get("kind") in WEARABLE_KINDS:
        bp["Data"]["PrototypeLink"] = ""
        bp["Data"]["m_Overrides"] = []
        bp["Data"]["Comment"] = ""
        w_comps = []
        for cls_guid in (it.get("restrict_not_classes") or []):
            w_comps.append(dsl.restrict_class(cls_guid, not_flag=True))
        if it.get("ignore_armor_group"):
            w_comps.append(dsl.ignore_armor_group())
        bp["Data"]["Components"] = w_comps
        if it.get("armor_type"):
            bp["Data"]["m_Type"] = "!bp_" + it["armor_type"]
        if it.get("cr"):
            bp["Data"]["CR"] = int(it["cr"])
    if "ee" in it:
        bp["Data"]["m_EquipmentEntity"] = ("!bp_" + it["ee"]) if it["ee"] else None
        bp["Data"]["m_EquipmentEntityAlternatives"] = []
    if "ramp" in it:
        bp["Data"]["m_ForcedRampColorPresetIndex"] = int(it["ramp"])
    if tier0.get("damage_dice"):
        rolls, die = tier0["damage_dice"]
        bp["Data"]["m_OverrideDamageDice"] = True
        bp["Data"]["m_DamageDice"] = {"m_Rolls": rolls, "m_Dice": "D%d" % die}
    if it.get("model_asset"):
        bp["Data"].setdefault("m_VisualParameters", {})["m_WeaponModel"] = {"AssetId": it["model_asset"]}
    bp["Data"]["m_DisplayNameText"] = loc_ref(loc_key(it["slug"], "name"), "", "")
    bp["Data"]["m_DescriptionText"] = loc_ref(loc_key(it["slug"], "desc"), "", "")
    bp["Data"]["m_FlavorText"] = loc_ref(loc_key(it["slug"], "flavor"), "", "")
    bp["Data"]["m_NonIdentifiedNameText"] = dsl.empty_loc()
    bp["Data"]["m_NonIdentifiedDescriptionText"] = dsl.empty_loc()
    add_loc(it["slug"], "name", it["cn"], it["en"])
    add_loc(it["slug"], "desc", txt.item_desc(it), item_desc_en(it))
    add_loc(it["slug"], "flavor", spec.FLAVOR.get(it["slug"], ""), "")
    return bp


def legacy_item_desc(it):
    lines = []
    if it.get("static"):
        s = it["static"]
        lines.append("增强加值 +%d" % s.get("enh", 0))
        for stat, value in s.get("st", {}).items():
            lines.append("%s %+d" % (STAT_CN.get(stat, stat), value))
        for stat, (descr, value) in s.get("st_desc", {}).items():
            lines.append("%s %+d（%s）" % (STAT_CN.get(stat, stat), value,
                                          DESCRIPTOR_CN.get(descr, descr)))
    else:
        lines.append("随装备者总角色等级成长：1/5/9/13/17 级解锁 I–V 阶。")
        for i, tier in enumerate(it["tiers"], start=1):
            lines.append(tier_desc(it, tier, i))
    if it.get("resonance"):
        r = it["resonance"]
        if r.get("per_path"):
            lines.append("道途共鸣：当前道途的一项原生资源上限提高 %d 加半神话阶（向下取整），"
                         "13 级且神话 6 阶后生效。" % r["base_bonus"])
        else:
            lines.append("道途共鸣：%s（13 级且神话 6 阶后可用，自由动作，次数随神话阶提升）。"
                         % PATH_CN.get(r["path"], r["path"]))
    return "\n".join(lines)


def item_desc_en(it):
    if it.get("static"):
        return "Static item. Enhancement +%d." % it["static"].get("enh", 0)
    return "Tiers I-V at character level 1/5/9/13/17."


def main():
    os.makedirs(OUT_BP, exist_ok=True)
    os.makedirs(OUT_DATA, exist_ok=True)
    for f in os.listdir(OUT_BP):
        os.remove(os.path.join(OUT_BP, f))

    LOC.clear()
    _LOC_SEEN.clear()
    SPECIAL_LOG.clear()
    MECHANICS.clear()
    DYNAMIC_ABILITIES.clear()

    vendors = []
    manifest = []
    problems = []

    for it in spec.ITEMS:
        base_ench = guid_for(it["slug"], "enchant1")
        item_bp = build_item(it, base_ench)
        write_bp(item_bp)
        weapon_guid = item_bp["AssetId"]
        res_guid = None

        entry = dict(slug=it["slug"], name=it["slug"], guid=weapon_guid,
                     cn=it["cn"], en=it["en"], shop=it["shop"], cost=it["cost"],
                     stock=it["stock"], kind=it["kind"],
                     is_static=bool(it.get("static")), tiers=[])
        if it.get("set_tags"):
            entry["set_tags"] = list(it["set_tags"])
        if it.get("weapon_branch"):
            entry["weapon_branch"] = it["weapon_branch"]

        if it.get("tiers"):
            disjunction = None
            for stage, tier in enumerate(it["tiers"], start=1):
                shared = tier.get("pool") is not None
                if shared:
                    res_bp = build_resource(it, tier["pool"], stage=stage)
                    write_bp(res_bp)
                    res_guid = res_bp["AssetId"]
                else:
                    res_guid = None
                per_res = []
                abilities, modes, spells = [], [], []
                abil_rows = tier.get("abil", [])
                names = [a[0] for a in abil_rows]
                for idx, a in enumerate(abil_rows):
                    native_name, uses, cl, dc = a[0], a[1], a[2], a[3]
                    opts = a[4] if len(a) > 4 else None
                    suffix = ("_%s_%d" % (cl, idx)) if names.count(native_name) > 1 else ""
                    if shared:
                        ability_res = res_guid
                    else:
                        res_bp = build_resource(it, uses, stage=stage,
                                               tag="res_T%d_a%d" % (stage, idx + 1))
                        write_bp(res_bp)
                        ability_res = res_bp["AssetId"]
                        per_res.append(ability_res)
                    try:
                        native_guid = load_native(native_name)["AssetId"]
                        ab = build_ability(it, stage, native_name, uses, cl, dc, ability_res,
                                           mode="fixed", suffix=suffix, shared_pool=shared, opts=opts)
                        write_bp(ab)
                        abilities.append(ab["AssetId"])
                        modes.append("fixed")
                        spells.append(native_guid)
                    except dsl.MissingDonor as exc:
                        problems.append("%s T%d ability %s: %s" % (it["slug"], stage, native_name, exc))
                for tag in tier.get("special", []):
                    if tag == "oblivion_disjunction":
                        if res_guid is None:
                            problems.append("%s T%d %s: no shared pool" % (it["slug"], stage, tag))
                            continue
                        disjunction = build_disjunction_manifest(it, stage, tier, res_guid)
                        continue
                    if tag not in DISPEL_KINDS:
                        continue
                    try:
                        dis_uses = tier.get("dispel_uses", 1)
                        dis_shared = shared and ("dispel_uses" not in tier)
                        if dis_shared:
                            dis_res = res_guid
                        else:
                            dres_bp = build_resource(it, dis_uses, stage=stage,
                                                     tag="res_T%d_dispel" % stage)
                            write_bp(dres_bp)
                            dis_res = dres_bp["AssetId"]
                            per_res.append(dis_res)
                        dis = build_dispel_ability(it, stage, tag, 0, dis_res,
                                                   shown=tier.get("dispel_active", 0),
                                                   shared=dis_shared, uses=dis_uses)
                        write_bp(dis)
                        abilities.append(dis["AssetId"])
                        modes.append("fixed")
                        spells.append("")
                    except dsl.MissingDonor as exc:
                        problems.append("%s T%d %s: %s" % (it["slug"], stage, tag, exc))

                feature = build_feature(it, stage, tier, weapon_guid, res_guid, per_res, abilities)
                write_bp(feature)
                ench = build_enchant(it, stage, tier, feature["AssetId"])
                write_bp(ench)
                entry["tiers"].append(dict(stage=stage, level=spec.TIER_LEVELS[stage - 1],
                                           feature=feature["AssetId"],
                                           enchant=ench["AssetId"],
                                           native_enchants=resolve_tier_native_enchants(it, tier),
                                           abilities=abilities,
                                           ability_modes=modes, spell_guids=spells,
                                           pool=tier.get("pool"), resource=res_guid,
                                           ability_resources=per_res))
                if it["slug"] == "thunder-staff":
                    entry["tiers"][-1].update(thunder_cl=tier.get("dcl", {}).get(spec.SONIC, 0),
                                              thunder_dice=tier_dice(tier).get(spec.ELEC, 0))
            if disjunction:
                entry["disjunction"] = disjunction
        else:
            tier = it["static"]
            shared_static = tier.get("pool") is not None
            if shared_static:
                res_bp = build_resource(it, tier["pool"], stage=1)
                write_bp(res_bp)
                res_guid = res_bp["AssetId"]
            per_res = []
            abilities, modes, spells = [], [], []
            for idx, a in enumerate(tier.get("abil", [])):
                native_name, uses, cl, dc = a[0], a[1], a[2], a[3]
                opts = a[4] if len(a) > 4 else None
                if shared_static:
                    ability_res = res_guid
                else:
                    res_bp = build_resource(it, uses, stage=1, tag="res_S_a%d" % (idx + 1))
                    write_bp(res_bp)
                    ability_res = res_bp["AssetId"]
                    per_res.append(ability_res)
                try:
                    native_guid = load_native(native_name)["AssetId"]
                    ab = build_ability(it, 1, native_name, uses, cl, dc, ability_res, mode="fixed",
                                       shared_pool=shared_static, opts=opts)
                    write_bp(ab)
                    abilities.append(ab["AssetId"])
                    modes.append("fixed")
                    spells.append(native_guid)
                except dsl.MissingDonor as exc:
                    problems.append("%s static ability %s: %s" % (it["slug"], native_name, exc))
            feature = build_feature(it, 1, tier, weapon_guid, res_guid, per_res, abilities)
            write_bp(feature)
            ench = build_enchant(it, 1, tier, feature["AssetId"])
            write_bp(ench)
            entry["static"] = dict(feature=feature["AssetId"],
                                   enchant=ench["AssetId"], abilities=abilities,
                                   ability_modes=modes, spell_guids=spells,
                                   resource=res_guid, ability_resources=per_res)

        if SPECIAL_LOG.get(it["slug"]):
            entry["specials"] = SPECIAL_LOG[it["slug"]]
        if it.get("resonances") or it.get("resonance"):
            res_list = build_resonances_all(it, problems)
            if res_list:
                entry["resonance"] = res_list[0]
                entry["resonances"] = res_list
        if it.get("material"):
            entry["material"] = it["material"]
        manifest.append(entry)

        vendors.append(dict(table=it["shop"], item=weapon_guid, count=it["stock"],
                            cost=it["cost"], name=it["slug"]))

    sets_cfg = specials.build_sets(CTX, MECHANICS)
    commander_enduring_cfg = specials.build_commander_enduring(CTX)

    # Emit 0.1.13m save-compatibility stubs (zero-side-effect shells so old saves load cleanly)
    legacy_stub_guids = []
    stubs_path = os.path.join(HERE, "legacy_013m_stubs.json")
    if os.path.isfile(stubs_path):
        existing_guids = {
            f.rsplit(".", 2)[-2] for f in os.listdir(OUT_BP) if f.endswith(".jbp") and f.count(".") >= 2
        }
        with open(stubs_path, encoding="utf-8") as sf:
            for stub in json.load(sf):
                gid = stub.get("AssetId", "")
                if gid and gid not in existing_guids:
                    write_bp(stub)
                    existing_guids.add(gid)
                    legacy_stub_guids.append(gid)

    with open(os.path.join(OUT_DATA, "localization.json"), "w", encoding="utf-8") as f:
        json.dump(dict(LocalizedStrings=LOC), f, ensure_ascii=False, indent=1)
    with open(os.path.join(OUT_DATA, "vendors.json"), "w", encoding="utf-8") as f:
        json.dump(vendors, f, ensure_ascii=False, indent=1)
    with open(os.path.join(OUT_DATA, "manifest.json"), "w", encoding="utf-8") as f:
        json.dump(dict(
            items=manifest,
            items_count=len(manifest),
            shadowsteel_scheme2=bool(spec.SHADOWSTEEL_USE_FALLBACK_SCHEME2),
            sets=sets_cfg,
            commander_enduring=commander_enduring_cfg,
            mechanics=MECHANICS,
            dynamic_abilities=DYNAMIC_ABILITIES,
            legacy_stub_guids=legacy_stub_guids,
        ), f, ensure_ascii=False, indent=1)

    print("items:", len(manifest), "blueprints:", len(os.listdir(OUT_BP)),
          "loc:", len(LOC), "vendors:", len(vendors),
          "mechanics:", len(MECHANICS), "dyn_abils:", len(DYNAMIC_ABILITIES))
    if problems:
        print("PROBLEMS:")
        for p in problems:
            print(" -", p)
    return problems


if __name__ == "__main__":
    main()
