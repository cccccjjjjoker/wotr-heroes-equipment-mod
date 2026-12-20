# HeroesEquipmentMod 本地开发索引

首版对应 0.3.5，代码基线 `cae2224`。本页记录本机游戏元数据和仓库实现，未做游戏内验证。行号供定位，代码更新后以符号名为准。查到 API 签名只能证明该成员存在，实际触发顺序、叠加、存读档及其他模组交互仍需单独验证。

## 下次从这里开始

在仓库根目录执行。优先查主题和当前装备，只有签名不能解释行为时才读单个方法的 IL。

```powershell
python tools/wotr.py status
python tools/wotr.py topic
python tools/wotr.py topic 追击
python tools/wotr.py item 军团战角
python tools/wotr.py mod Ashan_legions-war-horn
python tools/wotr.py bp 追击 Weapons/Enchantments
python tools/wotr.py field f1c0c50108025d546b2554674ea1c006 Components.0.Haste
```

上例沿装备、队伍效果、原版附魔追到 `WeaponExtraAttack.Haste = true`。原版有多个同名 Speed，选中 `Weapons/Enchantments/Speed.jbp` 才是武器附魔。默认最多 16 行，每行 260 字符。`-n 30` 可扩展行数，`--width 0` 关闭单行截断。

| 需要查什么 | 接在 `python tools/wotr.py` 后面的参数 | 返回内容 |
| --- | --- | --- |
| 某次命中该改哪个属性 | `api RuleCalculateWeaponStats Critical` | 成员签名、访问权限和读写器 |
| 组件里找不到 Value | `api AddDamageResistancePhysical Value` | 加关键词时连同基类声明一起查 |
| 从事件名反查接口 | `member HandleHealing IHealingHandler` | 声明类型和形参 |
| 追踪一段原版行为 | `il AddUnitFeatureEquipment OnActivate SetSourceItem` | 只显示包含此调用的方法指令 |
| 原版 GUID、译名、所在路径 | `bp HasteBuff` 或 `bp 追击 Weapons/Enchantments` | 精确命中优先，重名会并列显示 |
| 原版单一字段 | `field MithralArmorEnchant Components.1.MaxDexBonusShift` | 从压缩包按路径读一个字段，数组从 0 开始 |
| 哪些原版蓝图用了某组件 | `component BuffEnchantAnyWeapon -n 3` | 组件 TypeId、宿主 AssetId 和路径 |
| 找官中词条 | `term 法术抗力` 或 `term Encyclopedia:Spell_Resistance` | 中英文链接词和出现次数 |
| 查当前装备 | `item 潮汐法杖 -n 40` 或 `item C1Barkeep` | 商店、价格、共鸣、阶段和关联标识 |
| 查模组蓝图 | `mod Ashan_Summoned AddStatBonus` | 仓库相对路径、组件和简单字段 |
| 查档位 | `set 圣言先知` | 系编号、档位数组下标、点数、GUID 和装备 |
| 查当前行号 | `src SweepDynastyFeatures Driver.cs` | 直接读取源码，含测试和工具 |
| 查已知机制与坑 | `topic 净疗` | 下方相关主题，可按中英文符号检索 |

## 缓存与更新

- `tools/wotr.py` 使用 Python 3.10+ 标准库。`tools/WotrMetadata.cs` 由 Windows 的 .NET Framework 4.8 编译器和本机 UMM 的 dnlib 编译，按文件解析 Assembly-CSharp，不启动游戏。数据库和辅助程序都在 Git 忽略的 `tools/index/`，不进入安装包。
- `status` 快速检查路径、字节数和修改时间。游戏更新、语言包替换或机器迁移后先用 `status --deep` 校验 SHA-256。若过期或首次建库，运行 `python tools/wotr.py rebuild --deep`。换路径时可设置 `WOTR_GAME` 为含 blueprints.zip 的游戏根目录，或对命令传 `--game "游戏根目录"`。
- 数据库记录原版类型、成员、原版蓝图、顶层组件实例及双语百科词条。官中名来自可解析的显示名键，无法解析时用内部名或 GUID。`field` 和 `il` 按需读取原文件。`item`、`set`、`mod`、`src`、`topic` 直接读当前仓库，装备修改后无需重建游戏库。
- `status` 读取可选模组的 Info.json，只反映磁盘版本。对第三方补丁和配置的行为判断应复查实际版本。索引修改后用 `python tests/test_wotr_index.py` 跑离线回归。

## 机制复用笔记

以下路径中的主包目录是 `src/Mod/HeroesEquipmentMod/`，扩展目录是 `src/Expansion/HeroesEquipmentExpansion/`。游戏组件的 TypeId 用于 JSON 的 $type，装备、附魔、能力等实例各有独立的 AssetId。两者不能互换。

### 装备来源、升阶和卸装

原版 `AddUnitFeatureEquipment.OnActivate` 在授予特性后调用 `SetSourceItem`。查失效或残留时同时看 SourceItem、当前手持物和阶段。主包 `Driver.cs` 的 `SyncRoster`、`ReconcileEnchantments`、`SweepDynastyFeatures` 是入口。0.3.5 按 FeatureGuid 对照实际阶段，避免凭内部名误删静态装备。备用武器与备用盾牌只展示预览。

### 共鸣计分和详情预览

`HeroesEquipmentMod/data/resonance.json` 的 items、tiers、effects、party 分别管理计分、档位、运行时标识和队伍效果。`src/Resonance.cs` 的 Scores.Calculate 和 Preview 共用数据，`src/EquipmentRoster.cs` 的 GetBodySlotItem 读活动槽。0.3.5 十系共 44 档，s 从 0 起，Has 的参数是 tiers 数组下标。插入或重排前先查 `src "Has("` 相关调用。武器取高，联动上限 2，通用件需核心解锁。`tests/tests.json` 的装备序号从 1 起，勿与档位下标混用。

### 全队光环、宠物与敌方领域

`src/PartyBenefits.cs` 的 SyncPartyWide 将多个来源合并为同一效果，依据 PartyAndPets 同步并清理离队角色。特性到 Buff 的映射见 party。动物伙伴看 `src/Ashan.cs` 的 SyncCompanion，召唤物看 `src/AshanSpells.cs` 的 RuleSummonUnit。新增限时敌方区域参考 Ashan_Gaze、Ashan_Shackles 的 AddAreaEffect、Enemy 目标、持续轮数和资源。不要给全队常驻奖励再挂空间区域。

### 追击、加速与高等隐形

`BuffEnchantAnyWeapon` 使用 PrimaryHand / SecondaryHand 和 m_EnchantmentBlueprint。追击附魔为 `f1c0c50108025d546b2554674ea1c006`。原版 HasteBuff 为 `03464790f40c3c24aa684b57155f3280`，InvisibilityGreaterBuff 为 `e6b35473a237a6045969253beb09777c`。短时被动复用原版标识有缩短长效增益的风险。参考 Ashan_Blood、Ashan_Veil、shadow-axe_ShadowVeil 的独立标识。`tools/release035.py` 区分玩家主动施法和装备被动引用。

### 弯刀专长、敏捷攻伤与 WeaponFocusPlus

`src/Ashan.cs` 的 Grant 和 SyncAshan 处理参数化专长。已存在的普通专长用 HasFact，武器专长比较 FeatureParam，额外授予的实例由原版 AddParametrizedFeaturesData.AppliedFeatures 托管。`il AddParametrizedFeatures OnDeactivate` 可查清理动作。本机 WeaponFocusPlus 的 groups.json 将 Scimitar 归入 HeavyBlades，更新后需复核分组和 Equals 补丁。FeatTaxStandalone 的已有专长也要参与去重。敏捷攻伤分别见 `src/AshanAttacks.cs` 的 DexBlade 两个调用点。

### 重击范围、倍率与远程命中

`RuleCalculateWeaponStats.get_CriticalRange` 先对基础威胁范围应用 DoubleCriticalEdge，再加 CriticalEdgeBonus。倍率走 AdditionalCriticalMultiplier。`field Scythe m_CriticalModifier` 为 X4，Glaive 为 X3，战争替身战戟单独减 1。`RuleCalculateAttackBonus.IgnoreRangedPenalty` 对应原版射入混战的惩罚，不宜当作所有距离惩罚开关。射程看主包 DwarvenCrossbowRangePatch 与 `src/Ashan.cs` 的 RangeBonus。远程接触、首次射击与重击确认查 `src/AshanAttacks.cs`。

### 护甲材质、最大敏捷与盾击

FullplateType 的 m_MaxDexterityBonus 为 1，MithralArmorEnchant 的 AdvanceArmorStats 提供 +2，三件新秘银重甲再加 17，得到 20。LeatherType 基数 6，海盗护甲再加 24 得到 30。盾牌本体 m_ArmorComponent 和 m_WeaponComponent 分开，盾击增强写在武器组件。参考 `mod dwarven-shield`，原版 Enhancement5 的 GUID 为 `bdba267e951851449af552aa9f9e3992`。

### 伤害、穿透、反震与额外攻击

`src/EquipmentRules.cs` 分派事件，`src/EquipmentIndex.cs` 按参与者和装备筛选。`src/AshanDamage.cs` 在 RulePrepareDamage 追加伤害，RuleCalculateDamage 处理 ReductionPenalty、IgnoreReduction、IgnoreImmunities，RuleDealDamage 之后读取结果。物理减免的 Value、UsePool 和 Pool 继承自 AddDamageResistanceBase。`src/AshanAttacks.cs` 处理命中后的触发。范围遍历用 CombatBuffer.CopyDistinct，嵌套追加伤害和额外攻击分别看 Strike、扩展 ExpansionMechanics.TriggerFreeExtraAttack 的重入保护。

### 每轮、每战、休息与临时生命

`src/CombatBuffers.cs` 的 PerRoundKey 和 RoundFlags 为每轮记录。扩展 ExpansionMechanics 的 ConsumePerRoundFlag、Once、HandlePartyCombatStateChanged、HandleUnitRest 负责不同周期。`src/Ashan.cs` 的 Turn、Increase、ClearStack 展示叠层，RestAshan 展示金币和材料发放。临时生命查 `src/EquipmentRoster.cs` 的 TemporaryHealth.Renew。0.3.5 的运行时计数不保证退出游戏后保留，不要误当成已存档状态。

### 净疗、治疗事件与鬼王回槽

`member HandleHealing IHealingHandler` 可确认入口。`src/Ashan.cs` 的 Purify 从 RuleHealDamage 追溯主动能力，过滤模拟、打断、被动和吸血，HealingRank 区分档位。UnitPartNegativeLevels 的 RemoveTemporary、RemovePermanent 与属性 Damage、Drain 分开处理。扩展 ExpansionMechanics 的 RestoreHighestExpendedSpellSlot 从 10 环降序查找，区分自发和准备施法，RecoveryLimit 控制每环上限，满槽治疗另行结算。

### 潮汐转寒冷、超魔与孤儿开关

主包 StaffMetamagic.cs 在 MetamagicRodMechanics.IsSuitableAbility 后判断 RodKind.TidesCold。原始法术描述符可能仍是火、酸、电或音，需要结合 ColdConversion 实际状态。开关 `6a1b1e31e0f95e0a8084e0964d362bb2`，效果 `7ad83cd9291a56e28d1b8a74fd0070fa`。卸装检查 Driver.SweepOrphanModAbilities。图标是 Unity 资源引用，不能按蓝图 AssetId 查询。

### 圣言、法术扩表和施法时机

`src/AshanSpells.cs` 从 RuleCalculateAbilityParams 调整施法者等级、难度与自动超魔，用 AbilityExecutionContext 关联法术穿透和豁免。SwiftWord 与 `src/ChainCasting.cs` 的动作类型修改有交集。AddSpellKnownTemporary 提供临时已知法术，OnlySpontaneous 控制施法方式。AddSpellsPerDay 的 Levels 和 Amount 改法术位。效果能否进入某本法术书还受原版规则影响。查 `il UnitPartTemporarySpellsKnown RefreshKnownSpells`。

### 武器模型、预制体和网格

`src/Mod/HeroesWeaponVisuals/WeaponBundle.cs` 的 Vault 隔离模板，Recover 回填重定向资源。网格不可读时走 bounds。PatchAttachModel 在手持模型缺失时防重入调用 RecreateModel，PatchGetFxPrefab 处理空返回。编译只能核对目标签名，大地图悬空模型和手持显示需要在游戏里复查。

### 商人、双语、蓝图与构建检查

两棵内容目录分别是 HeroesEquipmentMod 和 HeroesEquipmentExpansion。改 data/manifest.json 中的 shop、cost、stock，两份 Registrar.cs 提供商店表映射。`tools/content.py` 生成 vendors.json 和 blueprints.lst。武器详情看附魔，其他装备看物品正文。`tools/glossary.py` 维护首现链接，`term` 核对原版用词。`tests/legacy035.json` 冻结旧标识，`tests/new-items.json`、`tests/contracts.json`、`tests/Check.cs` 和 `tools/release035.py` 是 0.3.5 的核对入口。旧版的一次性生成脚本不适合覆盖后续数据。

### 尚待实机验证的假设

本机未找到单独的耳聋枚举，PreventDeafness 按有害效果名中的 Deaf 识别。MagicalConcealment 结合来源和 AddConcealment 区分隐蔽。两者对第三方实现的覆盖都有限。切换武器组、读旧档、伙伴离队、首轮与回合制时序、长效增益剩余时间和跨模组专长都要单独验收。
