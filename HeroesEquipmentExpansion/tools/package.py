# -*- coding: utf-8 -*-
"""Package HeroesEquipmentExpansion 0.2.0 into outputs/HeroesEquipmentExpansion-0.2.0.zip."""
import json
import os
import tempfile
import zipfile

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT_DIR = os.path.join(ROOT, "outputs")

with open(os.path.join(ROOT, "Info.json"), encoding="utf-8") as fh:
    info = json.load(fh)

VERSION = info["Version"]
ZIP_PATH = os.path.join(OUT_DIR, "HeroesEquipmentExpansion-%s.zip" % VERSION)

manifest = json.load(open(os.path.join(ROOT, "data", "manifest.json"), encoding="utf-8"))
items = manifest["items"]
loc_doc = json.load(open(os.path.join(ROOT, "data", "localization.json"), encoding="utf-8"))
loc_count = len(loc_doc["LocalizedStrings"])
vendors = json.load(open(os.path.join(ROOT, "data", "vendors.json"), encoding="utf-8"))
dll = os.path.join(ROOT, "src", "HeroesEquipmentExpansion", "bin", "Release", "HeroesEquipmentExpansion.dll")

assert os.path.isfile(dll), "missing dll, build first: " + dll

bp_files = sorted(f for f in os.listdir(os.path.join(ROOT, "blueprints")) if f.endswith(".jbp"))
with open(os.path.join(ROOT, "data", "blueprints.lst"), encoding="utf-8-sig") as lst:
    listed_blueprints = sorted(line.strip() for line in lst if line.strip())
if listed_blueprints != bp_files:
    raise ValueError("data/blueprints.lst does not match blueprints/*.jbp")

data_files = ["localization.json", "manifest.json", "vendors.json", "blueprints.lst"]
icon_dir = os.path.join(ROOT, "data", "icons")
icon_files = sorted(f for f in os.listdir(icon_dir) if f.endswith(".png"))

CHAPTERS = {
    "C1Jorum": "第一章",
    "C2Scroll": "第二章",
    "C2Wilcer": "第二章",
    "C3Arsinoe": "第三章",
    "C3Exotic": "第三章",
    "C4Innkeeper": "第四章",
    "C4Storyteller": "第四章",
}
shop_count = {}
chapter = {}
for v in vendors:
    table = v.get("table") or "unknown"
    shop_count[table] = shop_count.get(table, 0) + 1
    ch = CHAPTERS.get(table, table)
    chapter[ch] = chapter.get(ch, 0) + 1

lines = [
    "英雄无敌装备扩展 Mod（HeroesEquipmentExpansion）%s" % VERSION,
    "",
    "一、安装",
    "1. 解压本压缩包到 Pathfinder Second Adventure/Mods/HeroesEquipmentExpansion/，",
    "   使 Info.json、HeroesEquipmentExpansion.dll、data/、blueprints/ 位于同一目录。",
    "2. 本 Mod 为独立扩展 Mod，可单独安装，亦可与《英雄无敌装备 Mod》（0.1.14+）同时启用以触发跨 Mod 套装共鸣与死灵替补。",
    "3. 启动游戏，在 Unity Mod Manager 中启用「英雄无敌装备扩展 Mod」。",
    "",
    "二、内容概览",
    "· 新增装备 %d 件：覆盖眼部（+4）、快捷栏圣物（+8）、盾牌（+2）、头盔/头环（+3）、手套（+3）、护甲（+2）、披风（+2）、项链（+3）、戒指（+2）、腰带（+1）、护腕（+1）、衬衫（+1）、靴子（+2）与长弓（+1）。" % len(items),
    "· 蓝图 %d 个，本地化条目 %d 条，35 张 128×128 RGBA 定制图标。" % (len(bp_files), loc_count),
    "· 5 大套装（12 个可见套装特性）：魔导师与先知、圣堂守护与天使联盟、军阀战神、暗影刺客与精灵射手、龙之祝福。",
    "· 独立至尊圣物《亚莎之泪》，以及 3 件跨 Mod 死灵泛用替补（《亡龙颅骨》《图德哈娜之灰》《假面面具》）。",
    "· 商店分布（全第 1–4 章安全商人，每件库存 1）：%s。" % "，".join("%s %d" % (k, shop_count[k]) for k in sorted(shop_count)),
    "· 章节分布：%s。" % " / ".join("%s %d" % (ch, chapter[ch]) for ch in ("第一章", "第二章", "第三章", "第四章") if chapter.get(ch)),
]
readme = "\n".join(lines) + "\n"

os.makedirs(OUT_DIR, exist_ok=True)
with tempfile.TemporaryDirectory(dir=OUT_DIR) as staging:
    staged_zip = os.path.join(staging, os.path.basename(ZIP_PATH))
    with zipfile.ZipFile(staged_zip, "w", zipfile.ZIP_DEFLATED, compresslevel=9) as z:
        z.writestr("Info.json", json.dumps(info, ensure_ascii=False, indent=2) + "\n")
        z.write(dll, "HeroesEquipmentExpansion.dll")
        for name in data_files:
            z.write(os.path.join(ROOT, "data", name), "data/" + name)
        if os.path.isfile(os.path.join(icon_dir, "manifest.json")):
            z.write(os.path.join(icon_dir, "manifest.json"), "data/icons/manifest.json")
        for name in icon_files:
            z.write(os.path.join(icon_dir, name), "data/icons/" + name)
        for name in bp_files:
            z.write(os.path.join(ROOT, "blueprints", name), "blueprints/" + name)
        z.writestr("README.txt", readme.encode("utf-8"))

    with zipfile.ZipFile(staged_zip) as z:
        names = z.namelist()
        bad = z.testzip()
    if bad is not None:
        raise ValueError("ZIP CRC check failed: " + bad)
    os.replace(staged_zip, ZIP_PATH)
print("zip:", ZIP_PATH)
print("size:", os.path.getsize(ZIP_PATH))
print("entries:", len(names))
print("top:", sorted({n.split("/")[0] for n in names}))
print("jbp in zip:", sum(1 for n in names if n.endswith(".jbp")))
print("icons in zip:", sum(1 for n in names if n.startswith("data/icons/") and n.endswith(".png")))
print("crc bad:", bad)
