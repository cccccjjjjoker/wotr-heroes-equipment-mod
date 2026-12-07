# 《开拓者：正义之怒》英雄无敌装备 Mod

将《魔法门之英雄无敌》系列（以 VI 代王朝武器与宝物为主，补充部分 III/V 代圣物）移植到《开拓者：正义之怒（Pathfinder: Wrath of the Righteous）》。

目前拆成两个独立 Mod，可以单独安装，也可以一起装：

| 模块 | Mod ID | 版本 | 内容 |
| :--- | :--- | :---: | :--- |
| [HeroesEquipmentMod](HeroesEquipmentMod/) | `HeroesEquipmentMod` | `0.1.15a` | 51 件装备：32 把随等级成长的王朝武器（含独立 3D 模型）、4 件静态武器、15 件死灵防具/饰品与 3 套死灵套装（大巫妖 / 鬼王斗篷 / 诅咒铠甲） |
| [HeroesEquipmentExpansion](HeroesEquipmentExpansion/) | `HeroesEquipmentExpansion` | `0.2.1` | 35 件装备：补齐眼部、快捷栏圣物、盾牌、长弓与衬衫法袍等槽位；新增 5 套套装（魔导师与先知 / 圣堂守护与天使联盟 / 军阀战神 / 暗影猎手 / 龙之祝福）、《亚莎之泪》及 3 件死灵套装通用替补 |

---

## 安装

1. 在右侧 **[Releases](https://github.com/cccccjjjjoker/wotr-heroes-equipment-mod/releases)** 下载安装包：
   - 一期：`HeroesEquipmentMod-0.1.15a.zip`
   - 二期：`HeroesEquipmentExpansion-0.2.1.zip`
2. 拖入 Unity Mod Manager（UMM）安装即可。两期可任选其一或同时启用，不限加载顺序。

### 联动说明
- **跨期联动**：同时启用两期后，一期兵器可参与二期对应套装计件，二期的《亡龙颅骨》《图德哈娜之灰》《假面面具》可作为一期三大死灵套装的通用替补（单角色上限 +1）。
- **主角套装共鸣**：主角穿齐任意本 Mod 套装 2 件获得「持久法术」，3/4 件升级获得「高等持久法术」（仅主角生效）。
- **ModTagEx**：内置支持，物品卡左上角会正常显示所属 Mod 名称。
- **Tabletop Tweaks（TTT）**：如果装了 TTT，一期《湮灭法杖》V 阶会附带「法师裂解术」；没装 TTT 也不影响正常使用。

---

## 商店分布

全部 86 件装备都在序章至第 4 章的常驻商人处出售（第 5 章不放新货，方便中后期尽早凑齐）：

| 章节 | 商人 | 一期 | 二期 | 合计 |
| :--- | :--- | :---: | :---: | :---: |
| 序章 | 地底村落·黛拉 | 5 | 0 | 5 |
| 第 1 章 | 格米尔 / 乔兰 | 12 | 1 | 13 |
| 第 2 章 | 拉西姆斯 / 怀尔瑟 | 16 | 7 | 23 |
| 第 3 章 | 阿尔西诺伊 / 异种商 | 18 | 12 | 30 |
| 第 4 章 | 邪恶之梦旅店老板 / 说书人 | 0 | 15 | 15 |
| **合计** | | **51** | **35** | **86** |

---

## 目录说明

```text
wotr-heroes-equipment-mod/
├── README.md
├── CHANGELOG.md
├── docs/                       # 设计表与开发记录
├── HeroesEquipmentMod/         # 一期主 Mod 源码、蓝图与图标
└── HeroesEquipmentExpansion/   # 二期扩展 Mod 源码、蓝图与图标
```

---

## 从源码编译

需要 .NET SDK（`net481`）和游戏本地目录：

```powershell
# 一期
dotnet build HeroesEquipmentMod/src/HeroesEquipmentMod/HeroesEquipmentMod.csproj -c Release -p:GameManaged="<游戏目录>\Wrath_Data\Managed"

# 二期
dotnet build HeroesEquipmentExpansion/src/HeroesEquipmentExpansion/HeroesEquipmentExpansion.csproj -c Release -p:GameManaged="<游戏目录>\Wrath_Data\Managed"
```

---

## 更新记录

见 [CHANGELOG.md](CHANGELOG.md)。
