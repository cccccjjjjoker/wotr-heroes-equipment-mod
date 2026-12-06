import argparse
import json
import os
import zipfile

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))  # work/heroes-equipment-mod
WS = os.path.abspath(os.path.join(ROOT, '..', '..'))
OUT_DIR = os.path.join(WS, 'outputs')
parser = argparse.ArgumentParser()
parser.add_argument('--staff-preview', action='store_true', help='Package the alternate staff lengths')
staff_preview = parser.parse_args().staff_preview
with open(os.path.join(ROOT, 'Info.json'), encoding='utf-8') as fh:
    info = json.load(fh)
if staff_preview:
    info['Version'] = '0.1.13g'
VERSION = info['Version']
ZIP_PATH = os.path.join(OUT_DIR, 'HeroesEquipmentMod-%s.zip' % VERSION)

manifest = json.load(open(os.path.join(ROOT, 'data', 'manifest.json'), encoding='utf-8'))
items = manifest['items'] if isinstance(manifest, dict) else manifest
loc_doc = json.load(open(os.path.join(ROOT, 'data', 'localization.json'), encoding='utf-8'))
loc_count = len(loc_doc['LocalizedStrings'] if isinstance(loc_doc, dict) else loc_doc)
vendors_doc = json.load(open(os.path.join(ROOT, 'data', 'vendors.json'), encoding='utf-8'))
vendors = vendors_doc['vendors'] if isinstance(vendors_doc, dict) else vendors_doc
dll = os.path.join(ROOT, 'src', 'HeroesEquipmentMod', 'bin', 'Release', 'HeroesEquipmentMod.dll')

assert os.path.isfile(dll), 'missing dll, build first: ' + dll
os.makedirs(OUT_DIR, exist_ok=True)
if os.path.exists(ZIP_PATH):
    os.remove(ZIP_PATH)

bp_files = sorted(f for f in os.listdir(os.path.join(ROOT, 'blueprints')) if f.endswith('.jbp'))
# 0.1.12s1: 模型线的六代武器 bundle 并入基线包（WeaponBundle.cs 从 AssetBundles/ 读）
# 0.1.12u: 32 张图标改用六代游戏本体原版 artifacts 原图（128x128 RGBA）
# 0.1.12v: 同上，但把烘在图里的蓝色发光圆盘拆成透明底
# 0.1.12w: 同上，但加了代码挂的原版武器特效（weapon-fx.json，不加附魔）
# 0.1.12x: 特效换成绿色的腐蚀光效（corrosive00_weaponbuff），只改数据
# 0.1.12y: 36 件武器全部配上原版常驻光效（按六代原图配色就近匹配），仍只改数据；非武器装备一律不挂
bundle_dir = os.path.join(ROOT, 'AssetBundles')
bundle = os.path.join(bundle_dir, 'HeroesWeapons_content')
assert os.path.isfile(bundle), 'missing asset bundle: ' + bundle
with open(os.path.join(bundle_dir, 'weapon-transforms.json'), encoding='utf-8') as fh:
    transforms = json.load(fh)
if staff_preview:
    with open(os.path.join(ROOT, 'tools', 'staff-preview-lengths.json'), encoding='utf-8') as fh:
        lengths = json.load(fh)
    for name, meters in lengths.items():
        transforms.setdefault(name, {})['length'] = meters

data_files = ['localization.json', 'manifest.json', 'vendors.json', 'blueprints.lst']
# 0.1.12o: 六代模型渲染的 128x128 图标随包发出，由 Icons.cs 在运行时转成 Sprite
icon_dir = os.path.join(ROOT, 'data', 'icons')
icon_files = sorted(f for f in os.listdir(icon_dir) if f.endswith('.png')) if os.path.isdir(icon_dir) else []
# 0.1.11g: 法术/附魔中文名按本体本地化校正，固定件效果逐条分行
# 0.1.11c: effect text rewritten to the native item-card voice (tools/gen/text.py drives the
#          item / tier / enchantment / active / resonance descriptions); see CHANGELOG
# 0.1.11g: the runtime PNG icons were dropped again — in game they read as a generic staff
#          sprite, so item art waits for the model pass instead.
# overwrite-install ledger: the shipped .jbp file names, one per line. The mod registers only
# these files and deletes anything else in blueprints/ at load, so extracting a new zip over the
# old folder converges instead of accumulating stale blueprints from previous versions.
with open(os.path.join(ROOT, 'data', 'blueprints.lst'), 'w', encoding='utf-8') as lst:
    lst.write('\n'.join(bp_files) + '\n')

CHAPTERS = {
    'PrologueVendor': u'序章',
    'C1Barkeep': u'第一章',
    'C1Jorum': u'第一章',
    'C2Wilcer': u'第二章',
    'C2Scroll': u'第二章',
    'C3Arsinoe': u'第三章',
    'C3Exotic': u'第三章',
}
shop_count = {}
chapter = {}
for v in vendors:
    table = v.get('table') or v.get('name') or 'unknown'
    shop_count[table] = shop_count.get(table, 0) + 1
    ch = v.get('chapter') or CHAPTERS.get(table) or table
    chapter[ch] = chapter.get(ch, 0) + 1

lines = [
    u'英雄无敌装备 Mod %s' % VERSION,
    u'',
    u'一、安装',
    u'1. 解压本压缩包到 Pathfinder Second Adventure/Mods/HeroesEquipmentMod/，'
    u'使 Info.json、HeroesEquipmentMod.dll、data/、blueprints/ 位于同一目录。',
    u'2. 启动游戏，在 Unity Mod Manager 中启用「英雄无敌装备 Mod」。',
    u'3. 首次进入存档后，货物出现在下列既有商人的共享货表中（库存各 1 件）。',
    u'',
    u'二、内容',
    u'· 蓝图 %d 个（物品 / 阶位特性 / 增益 / 附魔 / 法杖主动 / 共鸣），简中条目 %d 条。'
    % (len(bp_files), loc_count),
    u'· 装备 %d 件：一期 37 件（六代王朝武器 32 把 + 泰坦三叉戟、矮人弩、天界法杖、暗影斧头、桑德罗的斗篷）+ 二期死灵套装与散件 14 件。'
    % len(items),
    u'· 商店条目 %d 条（每件库存 1）：%s。'
    % (len(vendors), '，'.join('%s %d' % (k, shop_count[k]) for k in sorted(shop_count))),
    u'· 章节分布：%s。'
    % (' / '.join('%s %d' % (ch, chapter[ch]) for ch in (u'序章', u'第一章', u'第二章', u'第三章') if chapter.get(ch))),
    u'· 死灵套装：大巫妖的法衣（6 件套含半巫妖真身《屹立不倒》免死）、亡灵巫师的法衣（4 件套）、被诅咒的铠甲（4 件套）；含兵器池 + 泛用替补机制（主手优先剑/杖分化，含《影钢护甲》奥法穿戴机制）。',
    u'· 物品图标：47 张 128×128 RGBA 定制图标（32 件六代武器 + 15 件死灵装备含桑德罗的斗篷），运行时写入蓝图；其余 4 件静态武器沿用原生供体图标。',
    u'· 本版停用额外挂载的常驻武器光效。弯刀沿用旧版网格角度，天使联盟单独对齐穿甲剑供体。',
    u'· 法杖比例试用：15 把六代法杖采用 1.938 米目标长度。' if staff_preview
    else u'· 法杖长度沿用 0.1.12y 的设置。',
    u'',
    u'三、阶位与套装规则',
    u'· 王朝武器在装备者总角色等级 1/5/9/13/17 时分别进入 I/II/III/IV/V 阶，只保留当前阶，'
    u'换装、读档、重训后由驱动重新对账，不叠加。',
    u'· 道途共鸣需角色 13 级、对应道途神话阶 ≥6 才授予；主动共鸣次数与部分被动提升按神话阶 '
    u'6/8/10 成长，每次休息恢复。',
    u'· 死灵三大套装（大巫妖的法衣 / 亡灵巫师的法衣 / 被诅咒的铠甲）支持兵器池与泛用替补件凑齐：'
    u'兵器池最多算 1 件，泛用替补最多算 1 件且不可无中生有（0→1）；被诅咒的铠甲 4 件套按主手优先剑/杖分支自动切换。',
    u'· 《影钢护甲》：允许巫妖道途、含巫妖法书或具备合书条件的多系奥法穿戴（禁龙类）；自带 -35% 奥术失败减免。',
    u'',
    u'四、兼容性与已知说明',
    u'· 萨-艾格里忒 IV/V 阶「英雄祈神」直接引用原生九环法术 HeroicInvocation（fixed 分支）。',
    u'· 湮灭法杖道途共鸣：按当前道途提高对应原生资源上限 +5/+6/+7（天使/恶魔/御衡者/灵使/巫妖/诡计大师/魔鬼）。',
    u'· 湮灭法杖 V 阶「法师裂解术」引用 TabletopTweaks-Base 的同名法术（运行时克隆，需该 Mod 在场）；'
    u'TTT 缺席时仅裂解术不挂载，高等解除照常。',
    u'· 龙骨法杖（DragonboneStaff）沿用 0.1.13i 验证的 2.28 网格长度缩放，未修改其他 AssetBundle 模型。',
    u'',
    u'五、卸载',
    u'在 UMM 中关闭本 Mod 或删除 Mods/HeroesEquipmentMod 目录即可；存档内的装备物品会变为未知物品，'
    u'建议先卸下再关闭。',
]
readme = u'\n'.join(lines) + u'\n'

with zipfile.ZipFile(ZIP_PATH, 'w', zipfile.ZIP_DEFLATED, compresslevel=9) as z:
    z.writestr('Info.json', json.dumps(info, ensure_ascii=False, indent=2) + '\n')
    z.write(dll, 'HeroesEquipmentMod.dll')
    for name in data_files:
        z.write(os.path.join(ROOT, 'data', name), 'data/' + name)
    if icon_files:
        z.write(os.path.join(ROOT, 'data', 'icons', 'manifest.json'), 'data/icons/manifest.json')
        for name in icon_files:
            z.write(os.path.join(icon_dir, name), 'data/icons/' + name)
    for name in bp_files:
        z.write(os.path.join(ROOT, 'blueprints', name), 'blueprints/' + name)
    z.write(bundle, 'AssetBundles/HeroesWeapons_content')
    z.writestr('AssetBundles/weapon-transforms.json', json.dumps(transforms, indent=2) + '\n')
    z.writestr('README.txt', readme.encode('utf-8'))

with zipfile.ZipFile(ZIP_PATH) as z:
    names = z.namelist()
    bad = z.testzip()
print('zip:', ZIP_PATH)
print('size:', os.path.getsize(ZIP_PATH))
print('entries:', len(names))
print('top:', sorted({n.split('/')[0] for n in names}))
print('jbp in zip:', sum(1 for n in names if n.endswith('.jbp')))
print('icons in zip:', sum(1 for n in names if n.startswith('data/icons/') and n.endswith('.png')))
print('crc bad:', bad)
