# 《开拓者：正义之怒》英雄无敌装备 Mod 合集（WotR Heroes Equipment Mod）

将《魔法门之英雄无敌》系列（以 VI 代王朝兵器与宝物为主，融合经典 III/V 代圣物设定）深度本土化移植至《开拓者：正义之怒（Pathfinder: Wrath of the Righteous）》。全系列坚持 **PF1e 官中文风、原生蓝图组件优先、零存档自定义序列化污染、全道途安全商店投放**，可直接通过 Unity Mod Manager（UMM）安装使用。

目前采用**双 Mod 零冲突共存架构**（后续实测稳定后视情况合并）：

| 模块 | Mod ID | 当前版本 | 装备数量 | 核心内容 |
| :--- | :--- | :---: | :---: | :--- |
| **一期主 Mod**（[HeroesEquipmentMod/](HeroesEquipmentMod/)） | `HeroesEquipmentMod` | `0.1.14i` | **51 件** | 32 把五阶成长王朝武器（17 近战 + 15 法杖，附 37 把 3D 独立模型）、4 件静态神器、15 件死灵防具/饰品与 3 组死灵套装（大巫妖 6 件 / 鬼王斗篷 5 件 / 诅咒铠甲 3 件 + 黑暗斗篷），47 张 128×128 RGBA 定制图标，支持主角套装双持久共鸣 |
| **二期独立扩展**（[HeroesEquipmentExpansion/](HeroesEquipmentExpansion/)） | `HeroesEquipmentExpansion` | `0.2.1` | **35 件** | 填补眼部（4 件）、快捷栏圣物（8 件）、盾牌（2 件）、复合长弓等全部槽位；新增 5 大流派套装（魔导师与先知 / 圣堂守护与天使联盟 / 军阀战神 / 暗影猎手 / 龙之祝福）+ 独立至尊圣物《亚莎之泪》+ 3 件跨 Mod 死灵泛用替补，35 张精修 128×128 RGBA 透明底图标，支持主角套装双持久共鸣 |
| **合计** | 零 GUID 冲突、自动跨 Mod 联动 | — | **86 件** | 覆盖全部装备与快捷栏槽位、8 大套装体系（主角任意套装 2 件持久法术 / 3–4 件高等持久法术）、全第 1–4 章安全商店（第 5 章 0 件） |

---

## 安装与共存说明

1. 前往本仓库右侧 **[Releases](https://github.com/cccccjjjjoker/wotr-heroes-equipment-mod/releases)** 下载对应压缩包：
   - 一期主 Mod：`HeroesEquipmentMod-0.1.14i.zip`
   - 二期独立扩展：`HeroesEquipmentExpansion-0.2.1.zip`
2. 打开 **Unity Mod Manager（UMM）**，将两个 `.zip` 分别拖入安装即可（支持仅装其中任意一个，也支持同时安装并自动启用跨 Mod 套装与死灵替补联动，**不依赖加载先后顺序**）。
3. 兼容 **ModTagEx**：两期 Mod 均内置零强依赖自注册，物品卡左上角分别清晰标注「英雄无敌装备 Mod」与「英雄无敌装备扩展 Mod」。
4. 兼容 **Tabletop Tweaks（TTT）**：若已安装 TTT，一期《湮灭法杖》V 阶自动解锁「法师裂解术」；未安装则优雅降级无报错。

---

## 全 86 件装备商店分布速查（全道途安全常驻商人）

所有装备均只挂在各章全道途安全常驻货表（绝不修改原版 NPC/剧情脚本，绝不挂到可能敌对消失的血肉市场奴隶商，第 5 章不放新货以便第 4–5 章全程爽用）：

| 章节 | 商店货表 | 游戏内商人 | 一期 `0.1.14i` | 二期 `0.2.1` | 合计 |
| :--- | :--- | :--- | :---: | :---: | :---: |
| 序章 | `PrologueVendor` | 地底村落·黛拉 | 5 | 0 | **5** |
| 第 1 章 | `C1Barkeep` / `C1Jorum` | 格米尔 / 乔兰 | 12 | 1 | **13** |
| 第 2 章 | `C2Scroll` / `C2Wilcer` | 拉西姆斯 / 怀尔瑟 | 16 | 7 | **23** |
| 第 3 章 | `C3Arsinoe` / `C3Exotic` | 阿尔西诺伊 / 异种商 | 18 | 12 | **30** |
| 第 4 章 | `C4Innkeeper` / `C4Storyteller` | 邪恶之梦旅店老板 / 第 4 章说书人 | 0 | 15 | **15** |
| **总计** | — | — | **51** | **35** | **86** |

---

## 仓库目录结构

```text
wotr-heroes-equipment-mod/
├── README.md                              # 项目总览与安装构建指南
├── CHANGELOG.md                           # 完整版本变更日志（0.1.1 → 0.1.14i + 0.2.1）
├── docs/                                  # 设计定稿总表与架构交接文档
│   ├── v0_2_0_expansion_master_plan.md    # 0.2.0 35 件装备与 5 大套装定稿总表
│   ├── HANDOFF_NEXT_PHASE.md              # 一期技术架构与规范交接
│   └── archmage-lich-expansion-plan.md    # 法系与死灵装备设计文档
├── HeroesEquipmentMod/                    # 一期主 Mod（v0.1.14i）源码、蓝图、模型与图标
└── HeroesEquipmentExpansion/              # 二期扩展 Mod（v0.2.1）源码、蓝图、图标与门禁
```

---

## 从源码构建与验证

前置环境：.NET SDK（支持 `net481`）、Python 3.10+、`Pathfinder: Wrath of the Righteous` 本体安装目录。

### 构建一期主 Mod（`HeroesEquipmentMod`）
```powershell
dotnet build HeroesEquipmentMod/src/HeroesEquipmentMod/HeroesEquipmentMod.csproj -c Release -p:GameManaged="<游戏目录>\Wrath_Data\Managed"
```

### 构建二期独立扩展（`HeroesEquipmentExpansion`）
```powershell
dotnet build HeroesEquipmentExpansion/src/HeroesEquipmentExpansion/HeroesEquipmentExpansion.csproj -c Release -p:GameManaged="<游戏目录>\Wrath_Data\Managed"
```

> 注：蓝图离线校验脚本 `tools/validate.py` 与 `tools/verify_package.py` 需要本地原版蓝图 GUID 索引 `all_guids.json`（由 `tools/build_all_guids.py` 从游戏本体 `blueprints.zip` 离线生成，因体积较大未纳入 Git 仓库）。

---

## 更新日志

详细改动请见完整版 [CHANGELOG.md](CHANGELOG.md)。
