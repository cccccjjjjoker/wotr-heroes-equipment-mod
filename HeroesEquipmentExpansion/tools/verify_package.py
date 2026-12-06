"""Package-level verification for HeroesEquipmentExpansion (0.2.0).

Reads ONLY the produced release ZIP (plus read-only Phase 1 baseline & native
all_guids.json) to simulate what a player installs into Mods/HeroesEquipmentExpansion/.
"""
import json
import os
import struct
import sys
import zipfile
from collections import Counter, defaultdict

sys.dont_write_bytecode = True
from validate import codex_blueprint_errors, equipment_resource_errors

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
WS = os.path.abspath(os.path.join(ROOT, "..", ".."))
PHASE1_ROOT = os.path.join(WS, "work", "heroes-equipment-mod-0.1.14")
REPORTS_DIR = os.path.join(ROOT, "reports")

NATIVE_CANDIDATES = [
    os.path.join(ROOT, "tools", "index", "all_guids.json"),
    os.path.join(PHASE1_ROOT, "tools", "index", "all_guids.json"),
]

FORBIDDEN_WORD = "\u547d\u5323"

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

UNSAFE_VENDOR_KEYWORDS = ("slaver", "fleshmarket", "blackmask", "sarzaksys", "krebus", "chapter5", "c5")

EXPECTED_SLUGS = {
    "crystal-eyeglass", "sandals-of-the-prophet", "archmage-gauntlets",
    "archmages-codex", "supreme-crown-magister", "robe-of-sar-issus",
    "crest-of-courage", "lions-shield", "guardians-helm", "cloak-of-elrath",
    "celestial-shield", "guardians-breastplate", "sun-cross",
    "amulet-of-the-jaguar", "legions-war-banner", "crag-hack-helmet",
    "primal-rage-belt", "gauntlets-of-the-cyclops", "pauldrons-of-the-avenger",
    "vial-of-poison", "assassins-gloves", "assassins-boots", "assassins-mask",
    "unicorn-horn-bow", "ring-of-celerity",
    "dragon-eye-pendant", "dragonscale-armor", "cloak-of-shalassa",
    "elemental-ring", "cup-of-thunder",
    "tear-of-asha", "dragon-skull", "tuidhanas-ashes",
    "madmans-mask", "mask-of-false-face",
}

results = []


def check(name, ok, detail=""):
    results.append((name, bool(ok), str(detail) if detail else ""))
    return bool(ok)


def bp_type(data):
    t = data.get("$type") or ""
    return t.split(",")[-1].strip() if "," in t else t.strip()


def norm_key(key):
    return (key or "").replace("-", "").lower()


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


def is_hidden_buff(data):
    flags = data.get("m_Flags")
    if isinstance(flags, str):
        return "HiddenInUi" in flags
    if isinstance(flags, int):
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


def find_native_index():
    for path in NATIVE_CANDIDATES:
        if os.path.isfile(path):
            return path
    return None


def default_zip_path():
    info_path = os.path.join(ROOT, "Info.json")
    ver = "0.2.0"
    if os.path.isfile(info_path):
        with open(info_path, encoding="utf-8-sig") as fh:
            ver = json.load(fh).get("Version") or ver
    return os.path.join(ROOT, "outputs", f"HeroesEquipmentExpansion-{ver}.zip")


def main():
    zip_path = sys.argv[1] if len(sys.argv) > 1 else default_zip_path()
    if not check("发布包文件存在", os.path.isfile(zip_path), zip_path):
        return finish(zip_path, 0, 0, 0, 0)

    native_path = find_native_index()
    if not check("原生游戏 GUID 索引存在", native_path is not None, native_path or "missing"):
        return finish(zip_path, 0, 0, 0, 0)
    with open(native_path, encoding="utf-8-sig") as fh:
        native = json.load(fh)

    with zipfile.ZipFile(zip_path, "r") as z:
        bad_crc = z.testzip()
        check("ZIP 归档 CRC 完整无损坏", bad_crc is None, str(bad_crc or "ok"))

        raw_names = z.namelist()
        names = set(raw_names)
        top_entries = sorted({n.split("/")[0] for n in raw_names if n})
        # Flat top-level structure (no single wrapper folder)
        check(
            "顶层平铺结构（Info.json / DLL / data/ / blueprints/ 直接位于根目录，无嵌套外层文件夹）",
            "Info.json" in names and "HeroesEquipmentExpansion.dll" in names
            and any(n.startswith("data/") for n in names)
            and any(n.startswith("blueprints/") for n in names),
            f"top={top_entries}",
        )
        check("包内不含开发脚本或源码 (.py/.cs)",
              not any(n.endswith((".py", ".cs", ".csproj")) for n in names),
              str([n for n in names if n.endswith((".py", ".cs", ".csproj"))][:5]))

        info = json.loads(z.read("Info.json").decode("utf-8-sig"))
        check(
            "Info.json 独立扩展 Mod 元数据正确",
            info.get("Id") == "HeroesEquipmentExpansion"
            and info.get("DisplayName") == "英雄无敌装备扩展 Mod"
            and info.get("Version") == "0.2.0"
            and info.get("AssemblyName") == "HeroesEquipmentExpansion.dll"
            and info.get("EntryMethod") == "HeroesEquipmentExpansion.Main.Load",
            json.dumps(info, ensure_ascii=False),
        )

        dll_bytes = z.read("HeroesEquipmentExpansion.dll")
        check("HeroesEquipmentExpansion.dll 存在且非空", len(dll_bytes) > 4096, f"{len(dll_bytes)} bytes")
        required_hooks = (
            "CodexMasterpieceCastPatch", "CodexMasterpieceNativeSpendPatch",
            "PreserveEquipmentResourceOnAddPatch", "PreserveEquipmentResourceOnRemovePatch",
        )
        missing_hooks = [hook for hook in required_hooks if hook.encode("ascii") + b"\0" not in dll_bytes]
        check("包内 DLL 含宗师施法和装备资源保留补丁", not missing_hooks, missing_hooks)
        check("README.txt 存在", "README.txt" in names, "")

        # Data files
        required_data = ("data/manifest.json", "data/localization.json", "data/vendors.json", "data/blueprints.lst")
        missing_data = [p for p in required_data if p not in names]
        if not check("data/ 核心文件齐全", not missing_data, str(missing_data)):
            return finish(zip_path, 0, 0, 0, 0)

        manifest = json.loads(z.read("data/manifest.json").decode("utf-8-sig"))
        items = manifest["items"] if isinstance(manifest, dict) else manifest
        loc_doc = json.loads(z.read("data/localization.json").decode("utf-8-sig"))
        loc_entries = loc_doc["LocalizedStrings"] if isinstance(loc_doc, dict) else loc_doc
        vendors_doc = json.loads(z.read("data/vendors.json").decode("utf-8-sig"))
        vendors = vendors_doc["vendors"] if isinstance(vendors_doc, dict) else vendors_doc

        # Blueprints & blueprints.lst
        jbp_entries = sorted(n for n in names if n.startswith("blueprints/") and n.endswith(".jbp"))
        lst_lines = {
            line.strip()
            for line in z.read("data/blueprints.lst").decode("utf-8-sig").splitlines()
            if line.strip()
        }
        zipped_jbp_basenames = {n.split("/")[-1] for n in jbp_entries}
        check("data/blueprints.lst 与包内 blueprints/*.jbp 100% 匹配",
              lst_lines == zipped_jbp_basenames,
              f"missing={sorted(zipped_jbp_basenames - lst_lines)[:3]} extra={sorted(lst_lines - zipped_jbp_basenames)[:3]}")

        bps = {}
        bp_name_by_guid = {}
        parse_bad = []
        dup_guids = []
        for n in jbp_entries:
            try:
                doc = json.loads(z.read(n).decode("utf-8-sig"))
                guid = doc["AssetId"]
                data = doc["Data"]
            except Exception as exc:
                parse_bad.append((n, str(exc)))
                continue
            if guid in bps:
                dup_guids.append((guid, n))
            bps[guid] = data
            bp_name_by_guid[guid] = n

        check("包内全部 .jbp 解析为合法 BlueprintJsonWrapper 且 GUID 唯一",
              not parse_bad and not dup_guids and len(bps) == len(jbp_entries),
              f"count={len(bps)} parse_bad={parse_bad[:3]} dup={dup_guids[:3]}")

        # All !bp_ refs resolve
        unresolved = set()
        for guid, data in bps.items():
            refs = []
            walk_refs(data, refs)
            for r in refs:
                if r not in bps and r not in native:
                    unresolved.add(r)
        check("包内全部 !bp_ 引用可解析（内部或原生 all_guids.json）",
              not unresolved, str(sorted(unresolved)[:5]))

        # Cross-mod zero-collision vs Phase 1
        p1_guids = set()
        p1_bp_dir = os.path.join(PHASE1_ROOT, "blueprints")
        if os.path.isdir(p1_bp_dir):
            for fn in os.listdir(p1_bp_dir):
                if fn.endswith(".jbp"):
                    with open(os.path.join(p1_bp_dir, fn), encoding="utf-8-sig") as fh:
                        g = json.load(fh).get("AssetId")
                        if g:
                            p1_guids.add(g.lower())
        p1_loc_keys = set()
        p1_loc_path = os.path.join(PHASE1_ROOT, "data", "localization.json")
        if os.path.isfile(p1_loc_path):
            with open(p1_loc_path, encoding="utf-8-sig") as fh:
                d = json.load(fh)
                arr = d["LocalizedStrings"] if isinstance(d, dict) else d
                p1_loc_keys = {norm_key(e.get("Key")) for e in arr if e.get("Key")}

        guid_col = sorted({g.lower() for g in bps} & p1_guids)
        loc_col = sorted({norm_key(e.get("Key")) for e in loc_entries if e.get("Key")} & p1_loc_keys)
        check("跨 Mod 零碰撞（包内 GUID 与一期 1191 蓝图 0 冲突）",
              len(p1_guids) == 1191 and not guid_col, str(guid_col[:5]))
        check("跨 Mod 零碰撞（包内本地化 Key 与一期 0 冲突）",
              len(p1_loc_keys) > 0 and not loc_col, str(loc_col[:5]))

        # 35 items & vendors
        slugs = [it.get("slug") for it in items]
        guids = [it.get("guid") for it in items]
        check("包内恰好 35 件装备且 slug/GUID 唯一、全部随包发货",
              len(items) == 35 and set(slugs) == EXPECTED_SLUGS and len(set(guids)) == 35
              and all(g in bps for g in guids),
              f"items={len(items)}")

        vendor_bad = []
        unsafe_v = []
        for v in vendors:
            tb = v.get("table") or ""
            ig = v.get("item")
            if tb not in SAFE_VENDOR_TABLES or any(kw in tb.lower() for kw in UNSAFE_VENDOR_KEYWORDS):
                unsafe_v.append((ig, tb))
            if v.get("count") != 1:
                vendor_bad.append((ig, f"count={v.get('count')}"))
            if ig not in bps:
                vendor_bad.append((ig, "missing bp"))
            elif bps[ig].get("m_Cost") != v.get("cost"):
                vendor_bad.append((ig, f"m_Cost={bps[ig].get('m_Cost')} != {v.get('cost')}"))
        check("包内第 1–4 章安全商店 35 条完整（库存 1 / 价格对齐 / 0 第 5 章 / 0 血肉市场）",
              len(vendors) == 35 and {v.get("item") for v in vendors} == set(guids)
              and not unsafe_v and not vendor_bad,
              f"unsafe={unsafe_v[:3]} bad={vendor_bad[:4]}")

        # Item x Enchantment type check inside ZIP
        ench_bad = []
        for it in items:
            ig = it.get("guid")
            if ig not in bps:
                continue
            idata = bps[ig]
            itype = bp_type(idata)
            pairs = []
            for ref in (idata.get("m_Enchantments") or []):
                if isinstance(ref, str) and ref.startswith("!bp_"):
                    pairs.append((itype, ref[4:]))
            if itype == "BlueprintItemShield":
                if idata.get("m_Enchantments"):
                    ench_bad.append((it["slug"], "shield root has m_Enchantments"))
                aref = (idata.get("m_ArmorComponent") or "").replace("!bp_", "")
                if aref not in bps or bp_type(bps[aref]) != "BlueprintItemArmor":
                    ench_bad.append((it["slug"], f"bad m_ArmorComponent {aref}"))
                else:
                    for ref in (bps[aref].get("m_Enchantments") or []):
                        if isinstance(ref, str) and ref.startswith("!bp_"):
                            pairs.append(("BlueprintItemArmor", ref[4:]))
            for target_t, eg in pairs:
                if eg not in bps:
                    continue
                et = bp_type(bps[eg])
                if target_t == "BlueprintItemWeapon":
                    allowed = {"BlueprintWeaponEnchantment"}
                elif target_t == "BlueprintItemArmor":
                    allowed = {"BlueprintArmorEnchantment", "BlueprintEquipmentEnchantment"}
                else:
                    allowed = {"BlueprintEquipmentEnchantment"}
                if et not in allowed:
                    ench_bad.append((it["slug"], target_t, eg, et))
        check("包内物品类型 × 附魔蓝图类型硬核验通过（含盾牌护甲组件）", not ench_bad, str(ench_bad[:5]))

        # Archmage's Codex and equipment resource checks use the same contract as static validation.
        by_slug = {it["slug"]: it for it in items if it.get("slug")}
        codex_bad = codex_blueprint_errors(manifest, by_slug.get("archmages-codex"), bps)
        check("包内《大法师法典》宗师和瞬发蓝图契约", not codex_bad, str(codex_bad[:4]))
        resource_bad = equipment_resource_errors(items, bps)
        check("包内 12 项装备资源与扩展蓝图及初始化配置匹配", not resource_bad, str(resource_bad[:4]))

        # Icons inside ZIP
        icon_bad = []
        icon_pngs = sorted(n for n in names if n.startswith("data/icons/") and n.endswith(".png"))
        if "data/icons/manifest.json" not in names:
            icon_bad.append("missing data/icons/manifest.json")
        else:
            im = json.loads(z.read("data/icons/manifest.json").decode("utf-8-sig")).get("icons") or {}
            if set(im.keys()) != EXPECTED_SLUGS:
                icon_bad.append(f"slug mismatch count={len(im)}")
            expected_paths = {p.replace("\\", "/") for p in im.values()}
            if set(icon_pngs) != expected_paths:
                icon_bad.append(f"png set mismatch got={len(icon_pngs)} want={len(expected_paths)}")
            for p in icon_pngs:
                raw = z.read(p)
                if len(raw) < 26 or raw[:8] != b"\x89PNG\r\n\x1a\n":
                    icon_bad.append((p, "bad png header"))
                    continue
                w, h = struct.unpack(">II", raw[16:24])
                if (w, h, raw[24], raw[25]) != (128, 128, 8, 6):
                    icon_bad.append((p, f"{w}x{h} d={raw[24]} c={raw[25]}"))
        check("包内 35 张图标完整且全部为 128×128 8-bit RGBA PNG",
              len(icon_pngs) == 35 and not icon_bad, str(icon_bad[:5]))

        # Localization resolution & purity inside ZIP
        loc_by_norm = {norm_key(e.get("Key")): e for e in loc_entries if e.get("Key")}
        missing_loc = []
        prefix_bad = []
        hide_dc_bad = []
        vis_buff_bad = []
        item_cn_names = {it.get("cn") for it in items if it.get("cn")}
        for guid, data in bps.items():
            bt = bp_type(data)
            for f in ("m_DisplayName", "m_Description", "m_DisplayNameText", "m_DescriptionText", "m_FlavorText"):
                v = data.get(f)
                if isinstance(v, dict) and v.get("m_Key") and norm_key(v["m_Key"]) not in loc_by_norm:
                    missing_loc.append((bp_name_by_guid[guid], f, v["m_Key"]))
            if bt in ("BlueprintAbility", "BlueprintActivatableAbility"):
                mk = ((data.get("m_DisplayName") or {}).get("m_Key") or "")
                txt = ((loc_by_norm.get(norm_key(mk)) or {}).get("zhCN") or "").strip()
                if "：" in txt:
                    prefix_bad.append((bp_name_by_guid[guid], txt))
                if bt == "BlueprintAbility" and not has_saving_throw(data) and not has_component(data, "HideDCFromTooltip"):
                    hide_dc_bad.append((bp_name_by_guid[guid], txt))
            if bt == "BlueprintBuff" and not is_hidden_buff(data):
                icon_g = ((data.get("m_Icon") or {}).get("guid") or "")
                dn_txt = ((loc_by_norm.get(norm_key(((data.get("m_DisplayName") or {}).get("m_Key") or ""))) or {}).get("zhCN") or "").strip()
                ds_txt = ((loc_by_norm.get(norm_key(((data.get("m_Description") or {}).get("m_Key") or ""))) or {}).get("zhCN") or "").strip()
                if not icon_g or not dn_txt or not ds_txt or dn_txt in item_cn_names:
                    vis_buff_bad.append((bp_name_by_guid[guid], bool(icon_g), dn_txt))

        check("包内全部蓝图本地化 Key 可解析", not missing_loc, str(missing_loc[:5]))
        check("包内主动能力无装备名前缀且无豁免主动均挂 HideDCFromTooltip",
              not prefix_bad and not hide_dc_bad, str((prefix_bad[:3], hide_dc_bad[:3])))
        check("包内所有可见 Buff 有独立图标与干净描述", not vis_buff_bad, str(vis_buff_bad[:4]))

        # Forbidden word inside ZIP payload
        zip_forbidden = [
            n for n in names
            if n.endswith((".jbp", ".json", ".txt", ".lst"))
            and FORBIDDEN_WORD in z.read(n).decode("utf-8", errors="ignore")
        ]
        check("包内载荷 0 禁词", not zip_forbidden, str(zip_forbidden[:5]))

        return finish(zip_path, len(bps), len(loc_entries), len(vendors), len(items))


def finish(zip_path, bp_cnt, loc_cnt, vendor_cnt, item_cnt):
    ok_all = all(ok for _, ok, _ in results)
    lines = [f"package: {zip_path}"]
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
    lines.append(f"RESULT: {'OK' if ok_all else 'PROBLEMS'}")
    report = "\n".join(lines) + "\n"
    os.makedirs(REPORTS_DIR, exist_ok=True)
    with open(os.path.join(REPORTS_DIR, "verify_package.txt"), "w", encoding="utf-8") as fh:
        fh.write(report)
    print(report)
    return 0 if ok_all else 1


if __name__ == "__main__":
    sys.exit(main())
