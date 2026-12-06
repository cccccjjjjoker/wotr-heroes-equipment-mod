# 《英雄无敌装备移植 Mod（HeroesEquipmentMod）》后续多期规划交接文档

- **交接日期**：2026-12-06
- **适用目标**：开启新会话，专门讨论与规划 `HeroesEquipmentMod` 三期及后续各期的内容路线（新套装/阵营主题、空缺槽位补齐、章节与商店节奏、与配套 Mod 的生态协同）
- **上一会话已完结状态**：当前版本 `0.1.14f` 稳定运行、无遗留半成品修改；配套独立 Mod `LichArchmageRework 2.0.0` 已验收通过

---

## 一、工作区与本机环境基线

### 1. 主工程目录与最新发布状态
- **主工程目录**：`E:\CodexWorkspaces\2026-11-14\new-chat-3\work\heroes-equipment-mod-0.1.14`
- **当前最新稳定版本**：**`0.1.14f`**（共 51 件装备）
  - 发布包：`E:\CodexWorkspaces\2026-11-14\new-chat-3\outputs\HeroesEquipmentMod-0.1.14f.zip`
  - 游戏已安装目录：`D:\Steam\steamapps\common\Pathfinder Second Adventure\Mods\HeroesEquipmentMod`（DLL MD5：`d39c7fc6ab7bb1eb970e5d73f76a9b8d`）
- **严禁触碰的历史基线（只读勿改）**：
  - `E:\CodexWorkspaces\2026-11-14\new-chat-3\work\heroes-equipment-mod-0.1.13m`
  - `E:\CodexWorkspaces\2026-11-14\new-chat-3\outputs\*v2/v3/v4/v5.xlsx`

### 2. 游戏与工具路径（只读查证用）
- **游戏目录**：`D:\Steam\steamapps\common\Pathfinder Second Adventure`
- **原版蓝图库**：`D:\Steam\steamapps\common\Pathfinder Second Adventure\blueprints.zip`
- **官中文本**：`D:\Steam\steamapps\common\Pathfinder Second Adventure\Wrath_Data\StreamingAssets\Localization\zhCN.json`
- **游戏程序集**：`D:\Steam\steamapps\common\Pathfinder Second Adventure\Wrath_Data\Managed\Assembly-CSharp.dll`（本机已安装 `ilspycmd`，可直接只读反编译核查组件与签名）
- **存档与日志目录**：`C:\Users\Administrator\AppData\LocalLow\Owlcat Games\Pathfinder Wrath Of The Righteous\`

### 3. 本机已共存的关键配套 Mod（规划时需考虑协同与避重）
- **独立配套 Mod `LichArchmageRework 2.0.0`**（本会话新建并验收通过）：
  - 工程目录：`E:\CodexWorkspaces\2026-11-14\new-chat-3\work\lich-archmage-rework`
  - 规格文档：`E:\CodexWorkspaces\2026-11-14\new-chat-3\work\lich-archmage-rework\SPEC.md`
  - 发布包：`dist\LichArchmageRework-2.0.0.zip`（DLL MD5：`bf945b2ab5b68bc49e8fe663f6f7cfdf`）
  - 覆盖范围：巫妖固有底盘（黑暗仪式破法双骰与成长 DC、墓穴之主补智力、无材施法）+ 6 大整合巫妖之力（夺命魔法/魔法吞噬者/大法师秘典/元素之死/操纵恐惧/不朽之骨）+ 默认 5 选点。**与 `HeroesEquipmentMod` 和 `WorldCrawl` 均兼容。**
  - **规划注意**：巫妖/大法师核心施法循环已由该道途 Mod 承接，后续装备 Mod 规划法系/死灵装时避免与道途机制简单重复，应侧重亚山圣物风味、空缺槽位补齐与流派构筑。
- **其他本机常驻大 Mod**：`WorldCrawl`（含扩展合书与高难魔改）、`TabletopTweaks-Base/Core`、`FeatTaxStandalone 0.2.2`（减专长税 + 21 精选扩展）、`ExpandedContent`、`CharacterOptionsPlus`、`PrestigePlus`、`MysticalMayhem`、`0ToyBox0` 等。

---

## 二、当前 `0.1.14f`（51 件装备）完整现状盘点

### 1. 构成总览
- **成长王朝武器（32 件，`is_static=false`，5 阶觉醒）**：近战兵器 + 法杖（其中 5 件带 `NecroWeaponToken` 可参与死灵套装共鸣：冥界手杖、桑德罗法杖、灵魂掠夺法杖、龙骨法杖、摄魂者）。
- **静态武器（4 件，`is_static=true`）**：泰坦三叉戟、矮人弩、暗影斧头、天界法杖。
- **静态防具与饰品（15 件，`is_static=true`，目前 100% 集中在死灵三套装）**：
  - **大巫妖套装（`LichSet`，6 件）**：尸巫斗篷（披风）、临终祈祷圣契（腰带）、僵尸靴（靴子）、命令砂漏（项链）、死灵法师十字褡（护甲）、无悔之戒（戒指）。
  - **鬼王斗篷套装（`UndeadKingSet`，5 件含泛用替补）**：桑德罗的斗篷（披风）、巫术护符（项链）、黑暗之心（衬衫）、鲜血围巾（护腕）、骷髅头戒指（戒指，兼 `UniversalNecroWildcard`）。
  - **诅咒铠甲套装（`CursedArmorSet`，3 件重装 + 兵器共鸣）**：白骨肩甲（手套）、蜘蛛头盔（头盔）、影钢护甲（护甲）。
  - **死灵泛用替补（`UniversalNecroWildcard`）**：黑暗斗篷（披风）、骷髅头戒指（戒指）。

### 2. 全 14 个 WotR 装备槽位分布与空缺诊断

| WotR 装备槽位 | 当前数量 | 已有物品 | 后续规划优先级 |
| --- | :---: | --- | --- |
| 武器（Weapon） | 36 | 32 王朝成长 + 4 静态 | 已饱和（除非新套装刚需配套武器） |
| 披风（Shoulders） | 3 | 桑德罗、尸巫、黑暗（全死灵） | 死灵向饱和；**非死灵向空白** |
| 护甲（Armor） | 2 | 十字褡、影钢（全死灵） | **非死灵轻/中/重甲与法袍空白** |
| 项链（Neck） | 2 | 命令砂漏、巫术护符（全死灵） | **非死灵向空白** |
| 戒指（Ring） | 2 | 无悔之戒、骷髅头戒指（全死灵） | **非死灵向空白**（且角色有双戒槽） |
| 头盔/头环（Head） | **1** | 蜘蛛头盔（重甲死灵套） | **高优先**：缺纯法系头环与各阵营头盔 |
| 手套（Gloves） | **1** | 白骨肩甲（重甲近战反刺） | **高优先**：缺纯法系/远程/输出手套 |
| 护腕（Wrist） | **1** | 鲜血围巾（鬼王套） | **注意**：巫妖原版《你的命匣》占护腕位，死灵向刻意留白；非死灵职业有空缺 |
| 衬衫（Shirt） | **1** | 黑暗之心（鬼王套） | **中高优先**：大巫妖套及非死灵全线空白 |
| 腰带（Belt） | **1** | 临终祈祷圣契（大巫妖套） | **中高优先**：缺物理/敏捷/非死灵腰带 |
| 靴子（Feet） | **1** | 僵尸靴（大巫妖套） | **中高优先**：缺机动/菜刀/非死灵靴子 |
| **眼部（Glasses）** | **0** | 无 | **最高优先（纯空槽，全职业零冲突）** |
| **快捷栏圣物（UsableSlot）** | **0** | 无 | **最高优先（纯空槽，5 槽零冲突）** |
| **盾牌（Shield）** | **0** | 无 | **高优先（纯空槽，圣堂/坦克/牧师核心位）** |

### 3. 商店与章节投放现状
当前 51 件装备分布在 7 张第 0–3 章商店表，**第 4 章与第 5 章目前为 0 件**：
- `PrologueVendor`：5 件
- `C1Barkeep`：6 件
- `C1Jorum`：6 件
- `C2Scroll`：9 件
- `C2Wilcer`：7 件
- `C3Arsinoe`：9 件
- `C3Exotic`：9 件

---

## 三、前期已踩坑点与现有工程硬门禁（新会话必读）

1. **物品类型 × 附魔蓝图类型硬约束（`0.1.14e` 修复教训）**
   - 此前 `tools/gen/emit.py` 漏处理 `kind == "equipment"`，导致《桑德罗的斗篷》生成了 `BlueprintWeaponEnchantment`，打开第一章酒馆老板商店（`C1Barkeep`）直接抛 NRE 打不开。
   - 现已修复 `emit.py`、`Registrar.cs`（`MakePack` 补齐 `name` 与 `OwnerBlueprint`），并在 `tools/validate.py` 中加入了全库「物品类型 × 附魔蓝图类型」硬门禁；**后续新增盾牌、眼部、快捷栏（`BlueprintItemEquipmentUsable`）等新 `kind` 时，必须同步扩展 `emit.py` 与 `validate.py` 的类型映射**。
2. **旧存档孤立能力清理机制（`0.1.14f` 修复）**
   - `src/HeroesEquipmentMod/Driver.cs` 已内置 `SweepOrphanModAbilities()`，自动清理因旧存档/重装导致的无父级 `AddFacts` 孤立活跃能力（同时保留游戏快捷栏占位用的 `TemporarilyDisabled` 槽位），彻底杜绝主动技能双图标。
3. **打包与校验标准流程**
   - 修改工程后必须按顺序通过三关：`dotnet build -c Release --no-restore`（0 警告 0 错误）→ `python tools/validate.py`（全项 PASS）→ `python tools/verify_package.py`（全项 PASS）。
   - 注意本 Mod 的发布 ZIP 顶层是**平铺结构**（直接放 `HeroesEquipmentMod.dll`、`Info.json`、`blueprints/` 等，无外层 `HeroesEquipmentMod/` 嵌套文件夹）。
4. **严格不触碰 NPC / Etude / Spawner**
   - 本 Mod 只通过标准货表挂载商品，绝不修改任何原版 NPC 或区域 Spawner。

---

## 四、短期优先待办与后续多期规划主线

### 0. 近期优先修缮待办：桑德罗套装（除王朝法杖外）文本润色 + 接入《桑德罗的斗篷》新图标
- **文本润色**：二期落地后，桑德罗相关套装（鬼王斗篷套装：`桑德罗的斗篷`、`巫术护符`、`黑暗之心`、`鲜血围巾`、`骷髅头戒指`，以及可顺带一起统查的大巫妖 6 件套、诅咒铠甲 3 件重装、`黑暗斗篷` 等除王朝法杖以外的静态防具/饰品及套装说明）的中文描述偏机械罗列、句式长且可读性偏差。需在严格不改任何数值、加值类型、触发条件和套装计数的前提下，按《正义之怒》官中 PF1e 文风统一润色并落盘至 `data/localization.json`。
- **接入《桑德罗的斗篷》已定稿新图标（Plan A）**：
  - 定稿 PNG（`128×128 RGBA` 透明成品）：`E:\CodexWorkspaces\2026-11-14\new-chat-3\outputs\桑德罗斗篷图标候选\cloak-of-sandro_A_undead_king_hooded.png`
  - 接入方式：复制为 `data/icons/cloak-of-sandro.png` 并在 `data/icons/manifest.json` 中登记 `"cloak-of-sandro": "data/icons/cloak-of-sandro.png"`，连同文本润色一起走完整编译、校验与打包流程。

### 1. 已有初步构想文档（可直接查阅）
- [archmage-lich-expansion-plan.md](file:///E:/CodexWorkspaces/2026-11-14/new-chat-3/work/heroes-equipment-mod-0.1.14/docs/archmage-lich-expansion-plan.md)
  - 已初步盘点了《英雄无敌 6》现成法系/大法师宝物如何填补本 Mod 眼部、快捷栏、手套、头环等空缺槽位：
    - 眼部（Glasses）：《水晶眼镜（`Crystal Eyeglass`）》或面具类（《刺客面具》/《疯子面具》）
    - 快捷栏（UsableSlot）：《大法师法典（`Archmage's Codex`）》/《沙尤里的日志（`Sayuri's Journal`）》/《珊提瑞月盘（`Shantiri Moon Disc`）》
    - 手套（Gloves）：《大法师护手（H6 原名 `Bracers of the Archmage`，在 H6 原为手套位）》
    - 头环（Head）：《至高魔导师王冠（`Supreme Crown of the Magister`）》/《阴影头梳（`Shadow Comb`）》
    - 衬衫/靴子备选：《魔导师长袍》《魔导师便鞋》《先知便鞋》
  - **注意**：由于《巫妖大法师道途重做（`LichArchmageRework`）》已独立落地，新会话规划三期时，可以把这部分法系/魔导师圣物调整定位为**全奥术/神术通用或 H6 魔导师/先知套装**，与道途 Mod 形成互补而非重复。

### 2. 新会话推荐按“多期路线图”推进的 5 个核心议题
1. **分期主题与阵营排期（三期 / 四期 / 五期……）**：
   - 一期已完成：32 王朝成长兵器 + 5 一期静态；
   - 二期已完成：墓园/死灵三套装（大巫妖、鬼王、诅咒铠甲，14 件）；
   - **三期起规划什么阵营/流派？** 例如：
     - **方案候选 1（H6 经典套装线）**：圣堂/天使守护（`Guardian Set` 含盾牌/重甲/头盔）、魔导师/先知（`Magister / Prophet Set` 补纯法系头环/眼部/法典快捷栏/衬衫/靴子）、战神/蛮族（`Warlord Set` 补力量菜刀腰带/手套/靴子/头盔）、刺客/暗影（`Assassin / Trickster Set` 补敏捷/面具眼部/匕首/轻甲）、漂泊者/探险家（`Vagrant Set` 补前期过渡与快捷栏口袋圣物）、龙族圣物系列（龙眼/龙鳞/龙牙等散件）。
     - **方案候选 2（按游戏角色槽位与流派缺口分期）**：先补“全职业高需求空槽包（眼部 + 快捷栏 + 盾牌 + 物理/法系手套与头环）”，再按阵营推完整套装。
2. **套装体系设计规范**：
   - 借鉴二期死灵三套装成功的“泛用替补 + 兵器共鸣”机制，还是为新套装设计各自专属的阵营共鸣（如圣堂神圣/坦克共鸣、学院超魔/元素共鸣、刺客隐匿/偷袭共鸣）？
   - 明确**单件强度与套装强度预算**，避免与 `WorldCrawl`、`LichArchmageRework` 叠层过度膨胀。
3. **第 3–5 章投放节奏与获取方式**：
   - 目前第 4 章（阿鲁什尼拉）和第 5 章商店完全空着，三期起的顶级圣物是否延伸至第 4 章商人（如血肉市场/恶魔城商贩、第 4 章骨商）与第 5 章，拉开整局成长曲线？
4. **美术与图标工作流**：
   - H6 现成宝物图标的提取、去底与 `data/icons/manifest.json` 规范；
   - 是否沿用现有 `tools/gen/emit.py` 声明式配置管线，新增 `shield`、`glasses`、`usable` 等 `kind` 支持。
5. **文本与本地化标准**：
   - 全部中文描述保持《开拓者：正义之怒》官方简体中文 PF1e 文风（清晰、克制、零 AI 套话、无更新日志腔）。

---

## 五、前期整理资料索引（供新会话按需直接查阅）

以下资料均位于 `E:\CodexWorkspaces\2026-11-14\new-chat-3\outputs\`，规划后续几期与润色文本时可直接按需读取（**注意：所有历史 `v2/v3/v4/v5.xlsx` 仅只读参考，严禁修改**）：

### 1. 总体路线图与开发对齐规范
- `E:\CodexWorkspaces\2026-11-14\new-chat-3\outputs\01a1da54-74b3-7341-8329-a04c555d7ff5\正义之怒-英雄无敌装备Mod-设计与路线图.xlsx`（整体设计与多期路线图总表）
- `E:\CodexWorkspaces\2026-11-14\new-chat-3\outputs\HeroesEquipmentMod-阶段交接与施工路线文档.md`（前序阶段交接与施工路线）
- `E:\CodexWorkspaces\2026-11-14\new-chat-3\outputs\HeroesEquipmentMod开发与原版对齐规范.md`（原版对齐规范与构建约束）

### 2. PF1e 特效库与强度标尺（规划新套装的核心参考）
- `E:\CodexWorkspaces\2026-11-14\new-chat-3\outputs\PF1e装备神器特效全览与本Mod强度重塑指导.md`（PF1e 装备/神器机制灵感库与强度基准）
- `E:\CodexWorkspaces\2026-11-14\new-chat-3\outputs\Wotr-AofS施法机制与本Mod装备DC强度指导总结.md`（施法机制与 DC 强度标尺）

### 3. 一期 / 二期施工方案、数据清单与踩坑档案
- `E:\CodexWorkspaces\2026-11-14\new-chat-3\outputs\HeroesEquipmentMod-0.1.14-items.csv`（当前 51 件物品参数速查表）
- `E:\CodexWorkspaces\2026-11-14\new-chat-3\outputs\HeroesEquipmentMod-0.1.14-任务施工执行方案手册.md`
- `E:\CodexWorkspaces\2026-11-14\new-chat-3\outputs\HeroesEquipmentMod-死灵套装设计与建模施工规范.md`
- `E:\CodexWorkspaces\2026-11-14\new-chat-3\outputs\HeroesEquipmentMod-0.1.14-工程实现与验收总结.md`
- `E:\CodexWorkspaces\2026-11-14\new-chat-3\outputs\HeroesEquipmentMod-0.1.14定稿执行参数表-v5.xlsx`（只读参考，勿改）
- `E:\CodexWorkspaces\2026-11-14\new-chat-3\outputs\正义之怒-英雄无敌装备Mod-踩坑与故障档案-0.1.12t.md`

### 4. 文本润色与图标素材参考
- `E:\CodexWorkspaces\2026-11-14\new-chat-3\outputs\正义之怒-英雄无敌Mod-效果文本校对交付包.md`（及 `正义之怒-英雄无敌装备Mod-Gemini文本交接.md`）
- `E:\CodexWorkspaces\2026-11-14\new-chat-3\work\h6-icons-all\`（**本地已备齐 230 张《英雄无敌 6》全套原版宝物带盘原图**，三期/四期新套装可直接从中取图并走 Banana 精修去底）
- `E:\CodexWorkspaces\2026-11-14\new-chat-3\outputs\死灵套装图标提取预览\`（v3/v4 图标提取与去底规范示例；另记：《桑德罗的斗篷》为 H3 鬼王斗篷原型，H6 图中无同名原图，目前用 WotR 原版披风图标，后续可基于 H3 原图精修补专属图标）

---

## 六、新会话可直接复制的开场提示词

```markdown
请先阅读以下交接文档，了解我们《英雄无敌装备移植 Mod（HeroesEquipmentMod）》的当前基线（0.1.14f，51 件装备）、近期文本润色待办以及前期整理的资料索引：
1. E:\CodexWorkspaces\2026-11-14\new-chat-3\work\heroes-equipment-mod-0.1.14\docs\HANDOFF_NEXT_PHASE.md
2. E:\CodexWorkspaces\2026-11-14\new-chat-3\work\heroes-equipment-mod-0.1.14\docs\archmage-lich-expansion-plan.md

另外，规划强度与特效时可按需查阅交接文档第五节列出的前期资料（重点是 `outputs\01a1da54-74b3-7341-8329-a04c555d7ff5\正义之怒-英雄无敌装备Mod-设计与路线图.xlsx`、`outputs\PF1e装备神器特效全览与本Mod强度重塑指导.md`、`outputs\Wotr-AofS施法机制与本Mod装备DC强度指导总结.md`、`outputs\HeroesEquipmentMod开发与原版对齐规范.md`）。

先不要修改任何代码或文件。读完后，我们按两件事推进：
1. 先把桑德罗相关套装（除王朝法杖外）的装备文本可读性润色一下；
2. 再一起把三期以及后面几期的整体规划（阵营/套装主题、空缺槽位填补顺序、第 1–5 章获取节奏、以及英雄无敌 6/3 现成圣物选型）系统梳理出来。
```
