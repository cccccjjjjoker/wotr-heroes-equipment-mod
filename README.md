# Heroes of Might and Magic Equipment

简体中文 | [English](README_EN.md)

《开拓者：正义之怒》（Pathfinder: Wrath of the Righteous）的英雄无敌题材装备模组，内置简体中文与英文。

**[下载 v0.3.6.1 安装包](https://github.com/cccccjjjjoker/wotr-heroes-equipment-mod/releases/download/v0.3.6.1/HeroesEquipmentMod-0.3.6.1.zip)** · [本版更新说明](https://github.com/cccccjjjjoker/wotr-heroes-equipment-mod/releases/tag/v0.3.6.1)

## 共鸣图鉴与武器修复

补齐《蕈木弓》《末日之刃》《泰坦风暴长柄刀》《泰坦之剑》《黑魔剑》和《审判之剑》的手持附魔特效。伤害、重击与触发条件保持不变。

打开 UMM（Ctrl + F10），在本模组设置中展开「英雄无敌共鸣图鉴与装备出处」。按共鸣系、章节或关键字查找装备。选择具体体系可查看各档效果。主菜单可查出处，读档后可查看穿戴者、背包或仓库状态。换装或购买后点击「刷新持有状态」。

本版还修复了 13 把武器的常驻附伤显示和 3 把成长武器的升阶附魔。净疗术改用原版战斗日志，怀尔瑟不再单独出售《天界壁垒》的防具组件。

[最新正式版](https://github.com/cccccjjjjoker/wotr-heroes-equipment-mod/releases/latest) · [全部发布记录](https://github.com/cccccjjjjoker/wotr-heroes-equipment-mod/releases) · [更新日志](CHANGELOG.md) · [新增装备与获取方式](docs/equipment-035.md)

---

## 简介

本模组将《魔法门之英雄无敌》系列中的经典宝物与兵器引入《开拓者：正义之怒》，分布于序章至终局各章节商人处。

- **153 件装备与专属图标**：包含 32 把随使用者等级逐步觉醒的亚山王朝武器，以及覆盖武斗、法系、射手与辅助流派的武器、护甲、盾牌、饰品和快捷栏道具。
- **套装共鸣与面板预览**：10 个共鸣系共含 44 档效果。穿戴同系装备达到指定点数即可解锁额外加成，商店与背包详情页底部可直接预览全部档位（实心菱形为已生效，空心菱形为未生效；备用武器组仅预览不计分）。
- **定制外观与特效**：核心兵器、盾牌、头饰与护甲配有专属图标、模型或染色外观。
- **内置可调选项**：安装后可通过 Unity Mod Manager（`Ctrl + F10`）按需开关「冥法连咏」等机制。

---

## 安装与升级

**前置要求**：[Unity Mod Manager (UMM)](https://www.nexusmods.com/site/mods/21)

### 全新安装

1. 退出游戏，下载 [HeroesEquipmentMod-0.3.6.1.zip](https://github.com/cccccjjjjoker/wotr-heroes-equipment-mod/releases/download/v0.3.6.1/HeroesEquipmentMod-0.3.6.1.zip)。
2. 将压缩包解压到游戏的 `Mods/` 目录。单一主目录 `HeroesEquipmentMod/` 下应有 Info.json、HeroesEquipmentMod.dll、blueprints/、data/ 和 AssetBundles/。
3. 启动游戏，按 `Ctrl + F10` 打开 UMM 面板，确认 `Heroes of Might and Magic Equipment` 版本为 `0.3.6.1` 且处于启用状态。

### 版本升级

- 从 0.3.x 升级时，退出游戏，备份存档和模组目录，再解压到 Mods/ 覆盖原主包，保留 Settings.xml。旧主包中残留的 Expansion/ 会被忽略，无需手动删除。
- **从更早的旧双包版本升级 / 回退**：

<details>
<summary>展开查看旧版本迁移与回退步骤</summary>

- **旧双包迁移**：先备份存档、模组目录与 `Settings.xml`。移出旧主包，在 UMM 中停用独立二期 `HeroesEquipmentExpansion` 并重启游戏（或直接移出其目录），再按全新安装步骤解压当前版本，确保 UMM 中仅启用一个主包。
- **原独立连咏模组**：请停用 `HeroesEquipmentChainCasting` 并重启游戏。两者同时启用时，内置连咏会自动暂停。
- **版本回退**：退出游戏，移走新版目录，恢复升级前备份的旧版模组、配置文件与存档（[v0.3.0](https://github.com/cccccjjjjoker/wotr-heroes-equipment-mod/releases/tag/v0.3.0) / [v0.3.4.1](https://github.com/cccccjjjjoker/wotr-heroes-equipment-mod/releases/tag/v0.3.4.1)）。

</details>

---

## 兼容性

- **存档兼容**：`0.3.x` 系列保持原有装备与蓝图标识不变，升级后可直接读取旧档（仍建议升级前备份存档）。
- **WeaponFocusPlus / FeatTaxStandalone**：套装赠送的武器专长与前置专长会按同组及已有专长做去重处理，可安全共用。
- **TabletopTweaks-Base**：可选联动。《湮灭法杖》的「法师裂解术」需要该模组提供对应资源，其余解除魔法效果不依赖此项。
- **WorldCrawl 等大型规则修改模组**：可同时加载，但涉及法术位回复、自动超魔与额外攻击的结算建议自行核对。

---

## 高级配置与开发

<details>
<summary>性能排查开关（Settings.xml）</summary>

以下优化开关默认均为 `true`。如需定位特定兼容性或显示问题，可退出游戏后在 `Mods/HeroesEquipmentMod/Settings.xml` 中将对应项改为 `false` 后重启（旧配置缺少字段时按 `true` 处理）：

| 设置项 | 设为 `false` 后的行为 |
| --- | --- |
| `IndexTintItems` | 直接比对头盔蓝图标识，保留染色效果 |
| `FilterEquipmentEvents` | 跳过佩戴者预过滤，由各机制自行判定 |
| `ReuseCombatBuffers` | 每次结算新建战斗临时列表，不复用缓冲 |
| `EventDrivenLocalization` | 改由定期装备检查刷新本地化文本 |
| `ReusePreviewScores` | 每次预览详情时单独创建计分对象 |

</details>

<details>
<summary>本地构建与开发文档</summary>

- 文档索引：[开发说明](docs/development.md) · [多 AI 文档整理指导](docs/ai-doc-governance.md) · [0.3.6 需求单](docs/requirements-036.md) · [游戏 API 与蓝图索引](docs/wotr-index.md) · [0.3.0 以前旧版说明](docs/README-before-0.3.0.md)
- 环境要求：Windows、支持 C# 11 的 .NET SDK、.NET Framework 4.8.1 开发包、Python 3.10+，以及已安装 UMM 的游戏本体。
- 构建命令（输出压缩包位于 `dist/`，不会写入游戏目录）：

```powershell
.\build.ps1 -GameManaged "<游戏目录>\Wrath_Data\Managed"
```

</details>
