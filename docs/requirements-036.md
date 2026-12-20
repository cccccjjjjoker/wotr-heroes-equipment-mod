# 0.3.6 版本需求单

> **配套规范**：[多 AI 文档整理与需求单编写指导](ai-doc-governance.md) · [发版规范](modfinder-release-guide.md)  
> **说明**：本需求单定义 `0.3.6` 版本的正式开发范围。既有的 `docs/requirements-035-equipment.md` 保持历史归档原状不做修改，跨版本承接的修复项在本文第 3 节以编号索引方式纳入本版跟踪。

---

## HEM-036-01　「净疗术」迁移至原版规则管线并输出战斗日志

- **状态**：待实现
- **归属版本**：`0.3.6`
- **关联装备**：《净化法杖》（`staff-of-cleansing`）、《先知圣典护腕》（`libram-of-the-prophet`）

### 现状与证据
- 当前实现位于 `src/Ashan.cs` 的 `Purify(RuleHealDamage evt)`（约 L224–L249）。
- 触发边界已按宽松口径覆盖治疗法术、群体治疗、引导正能量（AOE）、圣疗以及治疗卷轴/魔杖（仅过滤被动再生、快速治疗与吸血），使用手感符合预期。
- **问题所在**：实际解除负向等级和属性伤害/吸取时，代码直接调用了 `UnitPartNegativeLevels.RemoveTemporary/RemovePermanent` 以及直接改写 `stat.Damage` / `stat.Drain` 字段，**绕过了游戏原版规则事件管线**，导致：
  1. 战斗日志中不显示任何“解除负向等级 / 恢复属性伤害或吸取”的提示，玩家实战时容易误判为未生效；
  2. 依赖 `RuleHealEnergyDrain` / `RuleHealStatDamage` 事件监听的联动物品或其他 Mod 无法感知本次净化。

### 实现方案与边界
1. **保持既有宽松触发边界不变**：继续覆盖治疗法术、群体治疗、引导正能量、圣疗、治疗卷轴与魔杖，继续排除被动再生/快速治疗/吸血与 `IsFake` / `Interrupted` 事件。
2. **替换为原版规则触发**：
   - **负向等级解除**：通过 `Rulebook.Trigger(new RuleHealEnergyDrain(initiator, target, ...))` 执行。
     - 1–3 档（轻/中/重伤及引导正能量）：按目标当前剩余临时与永久负向等级，优先逐层以 `EnergyDrainHealType.One` 触发至多 `rank` 次（避免单次 `All` 越界全清）；
     - 4 档（致命伤/医疗术）：临时负向等级传 `EnergyDrainHealType.All`，永久负向等级按档位触发（致命伤至多 4 层，医疗术全清）。
   - **属性伤害与吸取恢复**：遍历受疗目标所有存在 `Damage > 0` 或 `Drain > 0` 的属性，分别构造并触发 `RuleHealStatDamage(initiator, target, stat.Type, healAmount)`（其中属性吸取设置 `ShouldHealDrain = true`），保持 1–3 档 `rank * 2` 伤害 / `rank` 吸取、4 档全清的原有数值。
   - 仅当目标确实存在对应负向等级或属性损失时才触发规则，避免满状态治疗时刷出无意义的 0 点日志。
3. **防重入与兼容性**：
   - 确认触发 `RuleHealEnergyDrain` / `RuleHealStatDamage` 不会反过来再次触发 `RuleHealDamage` 造成递归（仍建议在调用外层加轻量的重入守卫以防第三方 Mod 钩子回调）。
   - 不新增自定义持久化组件，沿用纯运行时 `IHealingHandler` 架构。

### 验收清单
- [ ] 第 1 章手持《净化法杖》施放治疗轻/中/重/致命伤法术与对应卷轴，战斗日志均明确打印解除负向等级与属性恢复记录，且解除层数与 1–4 档口径一致。
- [ ] 牧师/先知引导正能量（AOE）与群体治疗轻/中/重伤命中多名带负级/属性伤的队友时，日志逐人记录净化结果，不误伤或净化敌军。
- [ ] 换下《净化法杖》仅佩戴《先知圣典护腕》时，上述全部场景表现一致。
- [ ] 满状态无负级、无属性伤队友接受治疗时，不产生冗余空日志；被动快速治疗与吸血不触发净疗术。
- [ ] 连续读档、换装、切武器组后，无重复触发与异常日志。

---

## HEM-036-02　仓库双源目录收口为单一真源

- **状态**：待实现
- **归属版本**：`0.3.6`
- **目标**：消除 `HeroesEquipmentMod/` 与 `HeroesEquipmentExpansion/` 双目录并存带来的维护割裂，收口为单一真源结构。

### 现状与问题
- 当前仓库同时维护两套平行的资产与数据目录：
  - `HeroesEquipmentMod/`（一期蓝图、数据表、`localization.json`、`vendors.json`、`icons/`）
  - `HeroesEquipmentExpansion/`（二期及 0.3.5 扩展蓝图、数据表、`localization.json`、`vendors.json`、`icons/`）
- 编译虽已合并为单个 `HeroesEquipmentMod.dll`，但每次改动文本、商店或核验资产都必须维护两份 `manifest.json`、两份 `localization.json` 和两套 `Registrar` 路径，且容易出现两期注册顺序、图标覆盖与校验脚本遗漏。

### 实现方案与边界
1. **GUID 100% 零漂移红线**：
   - 合并前后，全部 **153 件装备** 及全部关联蓝图（Feature、Buff、Ability、Enchantment、Resource、Area 等）的 `AssetGuid` 必须与 `0.3.5.5` 保持逐一完全一致。
   - 迁移前先导出 `0.3.5.5` 的全量 `(BlueprintGuid, BlueprintType, FileName)` 快照作为契约基线，合并后做 100% 集合比对。
2. **统一数据与资产目录**：
   - 将 `HeroesEquipmentExpansion/` 下的 `blueprints/`、`data/icons/`、`data/vendors.json`、`data/manifest.json`、`data/localization.json` 归并入 `HeroesEquipmentMod/` 下的统一目录（如按逻辑子目录或统一扁平清单管理，确保无重名覆盖、无 `LocalizedStrings` Key 冲突）。
   - 收口 `src/` 中两套 `Registrar` / `ModData` 的重复加载代码，合并为单一加载管线，保留必要的兼容别名防止旧配置解析报错。
3. **打包与 ModFinder 升级兼容性**：
   - 核查 `README.md`、`docs/modfinder-release-guide.md` 与 `build.ps1` 中对安装包结构的约束（当前约定包含 `HeroesEquipmentMod/` 顶层目录与 `Expansion/` 子目录）；
   - 合并后同步更新 `build.ps1`、`tests/Check.cs`、`tools/release035.py` 及 `docs/development.md`；并在升级说明中明确覆盖安装时清理旧遗留 `Expansion/` 目录或确保主包不再重复读取残留旧文件（防止老用户直接解压覆盖后因残留 `Expansion/` 引发蓝图重复注册！）。

### 验收清单
- [ ] 全量蓝图 GUID 契约校验：与 `0.3.5.5` 基线 100% 一致，0 缺失、0 重复、0 漂移。
- [ ] 覆盖安装模拟测试：在保留旧 `0.3.5.5` `Expansion/` 残留文件的目录上解压 `0.3.6` 覆盖，启动游戏 0 重复蓝图报错、商店无重复商品。
- [ ] 读取 `0.3.5.5` 旧存档：队伍穿戴的 153 件装备、共鸣点数、商店库存、双持力敏路线与阿尔西诺伊补货记录全部完好。
- [ ] `.\build.ps1` 构建 0 警告 0 错误，离线测试全部通过，文本与图标数量与 `0.3.5.5` 对齐。

---

## 承接自 0.3.5 排查的待修复项（索引跟踪）

以下两项已完成调查并归档于历史文档 [docs/requirements-035-equipment.md](requirements-035-equipment.md)，原文档冻结不改，统一纳入 `0.3.6` 版本排期修复与验收：

| 原编号 | 主题 | 当前状态 | 0.3.6 目标动作 |
| :--- | :--- | :--- | :--- |
| **`HEM-035-09`** | 怀尔瑟商店误售《天界壁垒》内部防具组件（`76a1f07a520e5f5296f4a9cbad455426`） | 待实现 | 查明独立条目写入来源；为旧档提供安全精准清理（仅移除怀尔瑟表中孤立组件，绝不波及玩家整盾与阿尔西诺伊库存）。 |
| **`HEM-035-10`** | 《蕈木弓》及 12 件武器脚本附伤在面板不可见 + 三把成长武器（麒麟软剑/复仇之刃/炎龙火舌）IV/V 阶丢失 III 阶常驻元素附魔 | 待实现 | 为三把成长武器 IV/V 阶补回常驻元素附魔（保留常驻 1d6 + 古爆重击骰）；为《蕈木弓》及 12 件脚本加伤武器补齐面板常规伤害显示且保证总伤害不重复结算。 |
