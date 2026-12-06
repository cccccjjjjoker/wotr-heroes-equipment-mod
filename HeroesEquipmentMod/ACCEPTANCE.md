# 英雄无敌装备 Mod（第一期）验收说明

> **变更记录约定（2026-11-23 起）**：每次改动必须同时在根目录 `CHANGELOG.md` 追加条目
> （版本号 + 动机），本文件的 10.x 节保留详细验收口径，简史以 CHANGELOG 为准。

> 0.1.2 候选包说明见第 9 节（变更记录）；第 1–8 节保留 0.1.1 时的状态作对照，
> 其中产物路径/计数以第 9 节为准。

## 1. 产物

| 内容 | 绝对路径 |
|---|---|
| 安装包（ZIP） | `E:/CodexWorkspaces/2026-11-14/new-chat-3/outputs/HeroesEquipmentMod-0.1.1.zip` |
| 源码与工具 | `E:/CodexWorkspaces/2026-11-14/new-chat-3/work/heroes-equipment-mod/` |
| 37 件清单 CSV | `E:/CodexWorkspaces/2026-11-14/new-chat-3/outputs/HeroesEquipmentMod-0.1.1-items.csv` |
| 静态校验报告 | `E:/CodexWorkspaces/2026-11-14/new-chat-3/work/heroes-equipment-mod/reports/validation.txt` |
| 本说明的 outputs 副本 | `E:/CodexWorkspaces/2026-11-14/new-chat-3/outputs/HeroesEquipmentMod-0.1.1-验收说明.md` |

ZIP 内容：`Info.json`、`HeroesEquipmentMod.dll`、`README.txt`、`data/{localization,manifest,vendors}.json`、
`blueprints/*.jbp` 869 个；解压体积 1295125 字节（1.24 MB）。
不依赖 TabletopTweaks / BlueprintCore / SparsSorcerousSundries，与其他 Mod 无硬依赖。

## 2. 构建与校验（均已实际执行）

```bash
cd work/heroes-equipment-mod
python tools/gen/emit.py            # 生成蓝图/本地化/商店
cd src/HeroesEquipmentMod && dotnet build -c Release   # net481，引用本机 Managed 程序集
cd ../..
python tools/validate.py            # 设计口径静态校验
python tools/validate_fields.py     # 组件字段名/类型逐一对原生实例校验
python tools/package.py             # 打 ZIP
python tools/verify_package.py      # 只读 ZIP 的独立校验（模拟玩家安装）
python tools/export_items_csv.py
```

最近一次结果：

- `emit.py` → `items: 37 blueprints: 869 loc: 893 vendors: 37`
- `dotnet build -c Release` → 0 warning / 0 error，`HeroesEquipmentMod.dll` 26,112 字节
- `validate.py` → `RESULT: OK`
- `validate_fields.py` → `problems: 0` / `RESULT: OK`
- `package.py` → ZIP 875 entries，CRC 自检通过
- `verify_package.py`（只读 ZIP）→ `RESULT: OK`

## 3. 37 件清单

| # | 简中名 | 类型 | 商店（章） | ID | 售价 | 阶位 | 共鸣 |
|---|---|---|---|---|---|---|---|
| 1 | 刺客之刃 | 近战武器 | 序章/PrologueVendor | `de8b4c90bc205ee7b603e23da1ac6bba` | 1000 | 1/5/9/13/17 | — |
| 2 | 悲歌法杖 | 法杖 | 序章/PrologueVendor | `c6e1f260f4a15ee881632c4e32ee788c` | 900 | 1/5/9/13/17 | Angel |
| 3 | 水晶玫瑰法杖 | 法杖 | 序章/PrologueVendor | `db4e4651df0e56508b3c7670d3abbcbf` | 1100 | 1/5/9/13/17 | Azata |
| 4 | 狮鹫之剑 | 近战武器 | 序章/PrologueVendor | `85639cfb746756c2ae1ea3dc12a37a97` | 950 | 1/5/9/13/17 | Angel（被动） |
| 5 | 恶狼之剑 | 近战武器 | 序章/PrologueVendor | `3a0913fb6e785bc49b58ee204da6a559` | 900 | 1/5/9/13/17 | Demon（被动） |
| 6 | 拔都的图腾 | 法杖 | 一章/C1Barkeep | `09c667e0838b52b8bbf9244add52d837` | 20000 | 1/5/9/13/17 | Aeon |
| 7 | 桑德罗的斗篷 | 披风 | 一章/C1Barkeep | `8a8c8694ba605b51931099a16db665a8` | 32000 | 静态 | — |
| 8 | 冥界手杖 | 法杖 | 一章/C1Barkeep | `9963b70ce3a057a7b8d147e3f2c2ca50` | 26000 | 1/5/9/13/17 | Lich |
| 9 | 桑德罗法杖 | 法杖 | 一章/C1Barkeep | `d96dc5f42ebe5d2b9e76c07ed544fc13` | 30000 | 1/5/9/13/17 | Lich |
| 10 | 潮汐法杖 | 法杖 | 一章/C1Barkeep | `b2cfbc25d7e656db9501372edb350ce8` | 22000 | 1/5/9/13/17 | Azata |
| 11 | 雷鸣法杖 | 法杖 | 一章/C1Barkeep | `08413993c4bf5dd7952bce7761e1f160` | 24000 | 1/5/9/13/17 | Azata |
| 12 | 阿拉克尼宝剑 | 近战武器 | 一章/C1Jorum | `33e0182edbb058a2849af7bb3cd06aef` | 19000 | 1/5/9/13/17 | — |
| 13 | 炎龙火舌 | 近战武器 | 一章/C1Jorum | `2fab2f3bb089590582f4056fecc8676b` | 22000 | 1/5/9/13/17 | — |
| 14 | 平衡利刃 | 近战武器 | 一章/C1Jorum | `24107428f9d85593b43746ef377a50d2` | 21000 | 1/5/9/13/17 | Aeon |
| 15 | 混沌利刃 | 近战武器 | 一章/C1Jorum | `8bf121dad7435190ab0142f54fb1b418` | 20000 | 1/5/9/13/17 | — |
| 16 | 铁羽宝剑 | 近战武器 | 一章/C1Jorum | `97823967b2df5e8caacade5e594f4937` | 18000 | 1/5/9/13/17 | — |
| 17 | 惠索朋之剑 | 近战武器 | 一章/C1Jorum | `9e88be5801ce579798fcf99c15d9a598` | 17000 | 1/5/9/13/17 | — |
| 18 | 束缚之刃 | 近战武器 | 二章/C2Wilcer | `8409366de9325d89ab494f7de5ded4c0` | 48000 | 1/5/9/13/17 | — |
| 19 | 马拉苏阿切肉刀 | 近战武器 | 二章/C2Wilcer | `5ec26e0f4fe153dc8814c065defb1ab5` | 50000 | 1/5/9/13/17 | — |
| 20 | 摄魂者 | 近战武器 | 二章/C2Wilcer | `65df8a5df9015c2cbaa122e92f899eab` | 52000 | 1/5/9/13/17 | Lich |
| 21 | 复仇之刃 | 近战武器 | 二章/C2Wilcer | `3712f5d43a885ccb81e415a1dc21d157` | 54000 | 1/5/9/13/17 | Demon（狂怒上限 +2） |
| 22 | 海盗王之宝剑 | 近战武器 | 二章/C2Wilcer | `6fb9c16c5614537eb7c697fd7a46312e` | 46000 | 1/5/9/13/17 | — |
| 23 | 泰坦三叉戟 | 近战武器 | 二章/C2Wilcer | `0031acc2eb4e5ad29e1f7bb64098a180` | 38000 | 静态 | — |
| 24 | 龙骨法杖 | 法杖 | 二章/C2Scroll | `0bcefa933f20511bb4173284cc28aa2a` | 44000 | 1/5/9/13/17 | GoldDragon |
| 25 | 无名法杖 | 法杖 | 二章/C2Scroll | `f474705c381b5c149cc6cf193204c171` | 40000 | 1/5/9/13/17 | Trickster |
| 26 | 灵魂掠夺法杖 | 法杖 | 二章/C2Scroll | `498aa40e17195aa2bdf2877df9589ff4` | 46000 | 1/5/9/13/17 | Aeon |
| 27 | 净化法杖 | 法杖 | 二章/C2Scroll | `70627866e1d553618b046fa42b49dea9` | 41000 | 1/5/9/13/17 | Angel |
| 28 | 萨－艾格里忒法杖 | 法杖 | 二章/C2Scroll | `913de4119a935f96b52d816a6d6e916b` | 43000 | 1/5/9/13/17 | — |
| 29 | 鄂加斯的意愿 | 法杖 | 二章/C2Scroll | `0f218e5482e65ade96fdf8b53aa4ea30` | 42000 | 1/5/9/13/17 | Demon |
| 30 | 天使联盟 | 近战武器 | 三章/C3Arsinoe | `39f6414c886c57c48c249f3746da0055` | 110000 | 1/5/9/13/17 | Angel |
| 31 | 亚莎八蛇杖 | 法杖 | 三章/C3Arsinoe | `e3599597ee705ca5b2acbbfd69646572` | 108000 | 1/5/9/13/17 | Aeon |
| 32 | 天堂法杖 | 法杖 | 三章/C3Arsinoe | `860038fabb3c5be6baa88e92c2fc94a6` | 105000 | 静态 | — |
| 33 | 湮灭法杖 | 法杖 | 三章/C3Arsinoe | `f94f8254e7b850748d6a0258f3ae41be` | 120000 | 1/5/9/13/17 | — |
| 34 | 矮人弩 | 近战武器 | 三章/C3Exotic | `1493644d77cb52bd9e31e8d12b5444ea` | 90000 | 静态 | — |
| 35 | 完美软剑 | 近战武器 | 三章/C3Exotic | `ed5257c5600150888e57c55fc98c9a02` | 98000 | 1/5/9/13/17 | — |
| 36 | 暗影斧头 | 近战武器 | 三章/C3Exotic | `8db148b598e6590dad7bf695a386956c` | 92000 | 静态 | — |
| 37 | 麒麟软剑 | 近战武器 | 三章/C3Exotic | `5ffcee527b595371adcc42df09b5981b` | 95000 | 1/5/9/13/17 | — |

商店分布：序章 5、第一章 12、第二章 12、第三章 8；每件库存 1；共 37 条，绑定 7 张原生共享货表。
法杖主动、共鸣分档、主动能力等逐个蓝图的 GUID 见 `data/manifest.json`。

## 4. 关键实现

1. **蓝图注册**：运行期用 `BlueprintJsonWrapper.Load` 读取 `blueprints/*.jbp`，经
   `ResourcesLibrary.BlueprintsCache.AddCachedBlueprint` + `OnEnable()` 注册；若同 GUID 已存在则跳过，
   因此重复初始化、旧档重进不会重复注册。
2. **阶位驱动**：`Driver`（MonoBehaviour，0.5 s 对账队伍与宠物）按装备者
   `Progression.CharacterLevel` 选 1/5/9/13/17 对应阶，**只保留当前阶特性**，多余的 `RemoveFact`；
   换装、读档、重训、队友与宠物各自独立结算，不会叠加。
3. **V 阶 15% 双骰**：V 阶特性内 `ModifyD20`（`Rule=AttackRoll, RollsAmount=1, TakeBest=true,
   Chance=15`），32 把王朝武器全覆盖。作用域差异见第 7 节。
4. **道途共鸣**：条件为角色 ≥13 级、神话阶 ≥6、道途与本件匹配。次数按神话阶 6/7→3、8/9→4、10→5，
   每次休息恢复；共鸣是独立于法书增次的**装备自由动作**（`ActionType=Free`），消耗本件自己的资源池。
   狮鹫之剑、恶狼之剑为被动（授予原生增益）；复仇之刃用原生 `IncreaseResourceAmount` 提升
   恶魔狂怒上限 +2。
5. **法杖主动**：同一法术生成两份——`prepared`（不钉 CL/DC，用施法者自身法书数值）与 `fixed`
   （固定 CL/DC）。驱动在授予时判定：角色有**非自发**法书且已备该法术 → 用 prepared，否则用 fixed；
   两者共用本阶资源池。近战武器的主动按设计只有固定版本。
6. **湮灭法杖**：三主动固定 CL 35（`ContextRankConfig` Fixed 35），III 单体解除 1 项（+2）、
   IV 单体高解 8 项（+4）、V 法师裂解术 8 项（+6，即 d20+41，最多 8 项）；共享池 III 2 次、IV/V 3 次。
   裂解术为地面手选 40 英尺半径、`m_TargetType=Enemy`、意志 DC 38、无即时解除分支，
   取消选点不扣次（由引擎 `AbilityEffectRunActionOnClickedPoint` 保证）。
   解除检定只叠本杖阶位加值，不继承装备者的解除专长。
7. **商店注入**：向 7 张原生共享货表追加 `LootItemsPackFixed`（库存 1，价格即物品蓝图 `m_Cost`）。
   注入前按 item GUID 去重，重复初始化不会重复上架。`PrologueVendorTable` 同时被序章黛拉与第三章
   地底村商人引用，因此这两处共享同一条库存（设计表 A58 的预期行为）。
8. **本地化**：`LocalizationManager.CurrentPack.PutString` 注入简中/英文，切语言时重注入；
   37 件简中名与设计表「六代官方名称」一致，另有阶位、法杖主动、共鸣条目共 893 条。

## 5. 序章定价依据

实测原生 `PrologueVendorTable` 的价格阶梯：消耗品 50 一档（治疗轻伤/法师护甲/防护邪恶）、
卷轴 150–375、精制品寒铁巨斧 800、+1 护腕 1000、ThickPadsItem 2300；
全局基准 +1 武器 2015（LongswordPlus1）、+2 武器 8300。

本期 I 阶约等于 +1 武器强度并带一条小词条，故序章 5 件定 **900–1100 金**：与序章货架最高的
永久装备同档（1000 的 +1 护腕），正常跑图、变卖战利品后可以购入，但开局买不起。
其余售价为可调整初值：一章 17000–32000、二章 38000–54000、三章 90000–120000
（对照 LongswordOfRightItem 7500、CloakOfMorta 20000、SinmageStaff 75000 的量级递增）。

## 6. 验证覆盖

**已做（静态/离线，可复跑）**

- 37 件全覆盖：slug/ID 唯一、五阶齐全、类型与武器类别可解析、简中名与设计表一致。
- 7 张原生货表 GUID 在本机 `blueprints.zip` 中存在；条目分布 5/12/12/8、每件库存 1、售价=蓝图 `m_Cost`。
- 所有 `!bp_` 引用（含组件内部）都能在本机游戏数据或 ZIP 内解析，0 个悬空引用。
- 组件字段名与 `$type` 对 3,000+ 组件实例逐一比对原生出现过的最全字段集，0 问题。
- 法杖分支策略、固定 CL/DC、资源上限与池绑定、V 阶双骰、湮灭法杖三项参数、恶魔狂怒上限组件。
- ZIP 层面独立复核：Info.json 入口、DLL 存在、清单与蓝图一一对应、简中名、货表分布、价格与库存。

**尚未做（必须进游戏）**

- 实际启动游戏、加载存档、商店是否如期出现商品。
- 换装/卸装/读档/重训/换道途/等级跨越边界时的阶位刷新。
- 共鸣次数在休息后的恢复、跨休息的残留。
- 裂解术手选地面、取消选点、只作用于敌人的实际表现。
- 与已装 27 个 Mod（尤其 TTT、DarkCodex）同时在场的兼容性。

## 7. 实现差异（与设计表的偏差，均已在代码/数据中体现）

1. **英雄祈神**：本机原生无 `HeroesFeast` 蓝图，萨－艾格里忒该条目以 `HeroismGreater`（CL 17）替代。
2. **V 阶 15% 双骰作用域**：引擎 `ModifyD20` 没有「按武器过滤」字段，现实现为「装备该武器期间所有攻击检定
   共享 15% 双骰」，无法严格限定到本武器；其余王朝武器同款近似。
3. **湮灭法杖 V 法师裂解术：本期未实现**。0.1.0 用原生 `DispelMagicGreaterArea` 组装的范围高解
   并非真正的裂解术（无「消灭敌方召唤物」「固定意志 DC 38 压制」语义），0.1.1 已移除该主动，不再以近似
   冒充；当前 V 阶保留单体解除与单体高等解除，两者共用 3 次池。补齐需要 TTT Base 的
   `MagesDisjunction`（GUID 85f616bb-9d05-4f66-9f35-7636c6c06338）作为可选依赖，或自建等价实现。
4. **湮灭法杖道途共鸣**：设计表该行为「待定」，实现按保守默认跳过（无共鸣），可后续按定稿补齐。
5. **fixed 分支**：为钉死 CL/DC 剥离了原生 `ContextRankConfig`，个别法术若原本靠它缩放（如按等级增加飞弹数）
   会固定为单体效果；prepared 分支保留原生缩放。
6. **prepared 分支判定时机**：在授予能力时判断一次；战斗中更换准备法书不会实时切换，重新装备或升降阶后更新。
7. **图标与模型**：全部复用本机原生装备资源（图标 / 武器模型 / 特效），未打包任何其他游戏的美术资源。
8. 近战武器主动按设计只有固定 CL 版本；只有法杖生成 prepared/fixed 双分支。

## 7.1 0.1.1 变更记录

- **主动次数改为按法术独立计次**：每个主动各挂一个 `BlueprintAbilityResource`，每次施放扣 1 次（0.1.0 把
  「次数」当成单次消耗，风暴束 2 次/休息会变成一发扣 2）；湮灭法杖仍按设计用共享池（III 2 次、IV/V 3 次）。
  本版共 40 个 special 词条接线生效，7 个明确记为未实现（见下表）。
- **惠索朋之剑**：III/IV/V 改为本剑命中触发流血，克隆原生 `Bleed2d6Buff` 改骰数（1d6→2d6→4d6），
  同一 Buff 覆盖施加，重复命中只刷新；治疗与脱战按原生规则解除。
- **雷鸣法杖**：17 级新增自由动作「切换为电击伤害」开关（克隆原生 StormlordsResolve 的可激活能力 +
  ChangeSpellElementalDamage），电伤每骰 +1（13 级）/ +3（17 级）用 `AddSpellDiceBonusTrigger` 施加，
  巅峰元素（电击）直接授予原生 `AscendantElementElectricity`；召雷/雷暴/风暴束各 2 次独立池。
- **矮人弩**：新建独立武器类型 `dwarven-crossbow_WeaponType`（射程 70 英尺、基础 2d10），物品 `m_Type`
  指向该克隆体，其它重弩不受影响；首射双矢用原生 `BuffExtraAttackWeaponSpecific(Ranged)`。
- **复仇之刃**：击杀触发（`ReduceHPToZero` + `ActionsOnInitiator`，仅本剑）给自身 +2/+4 表现命中 3 轮；
  该增益期间再用本剑命中另加 2d6/4d6 电击（13 级 2d6、17 级 4d6），增益由同一 Buff 覆盖刷新。
- **摄魂者**：击杀触发（仅本剑）给自身快速治疗 5，持续 3 轮（克隆 Buff + `AddEffectFastHealing`）。
- **泰坦三叉戟**：补上电系 CL +2（`IncreaseSpellDescriptorCasterLevel`）与每个电伤骰 +2。
- **湮灭法杖解除加值去重**：0.1.0 同时给了阶位 Buff `DispelCasterLevelCheckBonus` 和主动 `CheckBonus`，
  实际是 +4/+8/+12；0.1.1 只保留主动 `CheckBonus`（+2/+4/+6），V 高等解除回到设计值 d20+35+6=+41。
- **V 阶 15% 双骰取高**：按用户 2026-11-22 的决定维持 0.1.0 行为——`ModifyD20(AttackRoll, 15%)` 在装备
  期间对所有攻击检定生效，不按实际武器过滤、不做双持去重。
- 0.1.0 安装包与说明保留在 outputs 作对照。

### 7.1.1 本版仍明确未实现的词条

| 装备 | 阶 | 词条 | 原因 |
|---|---|---|---|
| 灵魂掠夺法杖 | 5 | spell_slot_refund | 无对应原生实现，见验收说明 |
| 铁羽宝剑 | 5 | crit_multiplier_plus_one | 无对应原生实现，见验收说明 |
| 摄魂者 | 4 | first_hit_heal_2d6 | 首击治疗需目标为自身，未接 |
| 摄魂者 | 5 | first_hit_heal_4d6 | 首击治疗需目标为自身，未接 |
| 马拉苏阿切肉刀 | 5 | battle_inspiration | 无对应原生实现，见验收说明 |
| 天堂法杖 | 1 | ally_aura_ac_saves | 无对应原生实现，见验收说明 |
| 桑德罗的斗篷 | 1 | undead_bloodline_range | 无对应原生实现，见验收说明 |

## 8. 剩余实测点

1. 序章黛拉货架是否出现 5 件、价格与库存是否正确。
2. 一章 12 件（格米尔 6 / 乔兰 6）、二章 12 件（怀尔瑟 6 / 拉西姆斯 6）、三章 8 件（阿尔西诺伊 4 / 异种商 4）。
3. 第三章地底村商人是否继承序章货表的同一库存（跨章共享）。
4. 旧档（未装本 Mod 的存档）读入后是否正常注入、是否重复上架。
5. 反复进出场景/重载 Mod 是否重复注册或重复加条目。
6. 角色 1/4/5/8/9/12/13/16/17 级边界：是否只保留一阶、升级即时刷新。
7. 卸下武器、换到副手/双手、给队友与宠物装备后的阶位与共鸣判定。
8. 重训、转道途、改动神话阶后共鸣与次数是否同步。
9. 法杖：有准备法书与无法书两种角色的分支选择、共用次数、休息恢复。
10. 湮灭法杖：III/IV/V 次数 2/3/3、V 高解 d20+41 上限 8 项、裂解术手选 40 英尺仅敌、取消不扣次。
11. 与 TTT / DarkCodex 等同时启用时无蓝图冲突、无报错日志。

## 9. 0.1.2 变更记录（本轮返工：湮灭法杖技能分组 + 法师裂解术）

### 9.1 返工第一步：技能分组修复（高等解除能发到装备者）

- **缺陷根因**：`tools/gen/emit.py` 给解除类主动写入空原法术 ID（`spell_guids` 全 `""`），而
  `ModData.cs` 的 `TierDef.PickAbilities` 把「连续相同的法术 ID」当作同一法术的 prepared/fixed
  两版，空 ID 连续相遇时只授予第一个 → IV/V 阶高等解除从未被授予，V 阶只剩单体解除一个按钮。
- **修复**：`PickAbilities` 中「空原法术 ID 的条目永远自成一组、独立授予，不参与分组」；非空 ID
  的 prepared/fixed 分组行为保持不变。未改清单格式（返工文档给出的小范围修法）。
- **回归口径（静态已验）**：III 阶 1 个主动、IV 阶 2 个、V 阶 2 个 .jbp + 1 个运行时裂解术 = 3 个；
  同阶三键资源引用相同（III 池 2 次、IV/V 池 3 次，每发扣 1）。
- **连带修复**：`Driver.Fact` 不再把「解析失败」缓存为 null——否则裂解术克隆在首次解析失败后
  永远不会再被授予。

### 9.2 返工第二步：按原版装备方式引用 TTT Base 法师裂解术

- **引用方式**：与原版魔杖 `m_Ability` 引用原法术同理，清单记录 TTT Base 的
  `MagesDisjunctionAbility`（GUID `85f616bb-9d05-4f66-9f35-7636c6c06338`，本机
  `TabletopTweaks-Base/UserSettings/Blueprints.json` 可核）。**不重建法术、不改 TTT 任何蓝图**。
- **运行时克隆**（`Registrar.EnsureDisjunctionClones`）：
  1. 游戏只为 Assembly-CSharp 扫描 TypeId（`StartGameLoader.PrepareTypeCache`，已反编译核实），
     Mod 组件类型不在 `GuidClassBinder` 缓存里；本 Mod 按 TTT 程序集清单
     （`TabletopTweaks-Core`、`TabletopTweaks-Base`）补做同样的 TypeId 注册，才可反序列化 TTT
     自定义动作 `ContextActionDisjointEnchantments`。
  2. 用游戏自带 `Json.Serializer` + `BlueprintJsonWrapper`（公有 API，即 .jbp 同款序列化器）
     把 TTT 活蓝图序列化 → JObject 打补丁 → 反序列化成全新对象图（与 TTT 蓝图零共享实例），
     注册到我们自己的 GUID `guid_for("the-oblivion", "disjunction5")`。
  3. 补丁内容（`manifest.json` the-oblivion 条目 `disjunction.patch`，由 emit.py 生成）：
     `ContextSetAbilityParams(CL 35 / DC 38 / Conc 0)` + `AbilityResourceLogic(V 阶共用池，扣 1)`。
     命名与描述换成我们的本地化键（图标、特效、动作、目标方式全部保留 TTT 原件）。
  4. 时机：`Registrar.Bootstrap` 每 tick 重试直到 TTT 就绪（UMM 加载顺序在下也能追上）；
     进游戏后仍找不到 TTT 蓝图（未装/TTT 设置里禁用了 MagesDisjunction）则告警一次并保持降级。
- **参数依据（反编译核实，非猜测）**：
  - `RuleCalculateAbilityParams` 构造器里 `ContextSetAbilityParams` 无条件替换 CL/DC →
    固定 CL 35 / DC 38 真正生效；
  - TTT 裂解术解除为 `CheckType.None`（范围法术效果无检定直接消失，即设计表 A139
    「免 CL 检定解除」）；召唤物按 `SummonedCreatureVisual` 事实直接击杀；
  - 物品压制 `ContextActionDisjointEnchantments`：逐件意志豁免（DC 取 `Params.DC` = 38），
    失败压制附魔；时长取 Rank（TTT 的 ContextRankConfig 按施法者等级取值）→ 参数钉 35 后
    自动为 35 分钟，TTT 组件无需改动。
- **次数池**：裂解术的 `AbilityResourceLogic` 指向 V 阶共用池（3 次/休息），与单体解除、高等解除
  同池扣 1——原版装备的单件充能模式按返工文档要求未采用。
- **取消选点不扣次**：TTT 裂解术为 `CanTargetPoint` + `AbilityTargetsAround`（与火球术同款
  地面点选），取消选点时施放不执行、不扣次数；局内仍需实测确认。
- **敌方目标适配（本轮不改，留开关）**：TTT 原术 `AbilityTargetsAround.m_TargetType=Any`
  （敌我通吃，仅豁免施法者自身，符合原术文）。设计表 A44 写「仅敌方」；返工文档第二步明确
  「先用敌我混站场景核对，确需护友方才加最薄适配」。清单 `enemy_only` 默认 `false` 保留原术；
  实测后若需改为仅敌方，在 `emit.py` 把该字段翻成 `true` 即可（克隆侧只改这一个字段）。
- **依赖与缺失表现（已记录）**：硬性运行时依赖 = TabletopTweaks-Base（+其 Core 前置）已启用且
  未在其设置中禁用 MagesDisjunction。缺失/禁用时：裂解术按钮不出现（日志一条 warn，去重），
  普通解除、高等解除及全部其他内容不受影响；无崩溃路径（克隆异常按件捕获并标记 Failed 停止重试）。
- **静态已验**：validate.py 新增 3 项——裂解术无 .jbp 冒充品；清单引用字段齐全（ttt_guid/stage 5/
  resource=V 池/enemy_only=false/CL35+DC38 补丁/共用池扣 1/本地化键存在/程序集清单已记录）；
  V 阶 .jbp 主动恰为两个解除。

### 9.3 连带发现并修复：固定 CL 从未真正钉上（0.1.0 遗留）

- **机制真相**（反编译核实）：固定 CL 的实际承载者是 `ContextSetAbilityParams`（在
  `RuleCalculateAbilityParams` 构造器里替换 CL/DC/专注/法术环位）；`ContextRankConfig` 只服务
  Rank 消费者（时长等），不参与参数结算。
- **缺陷 1**：0.1.0–0.1.1 的固定主动走 `dsl.fixed_caster_level`（只写 RankConfig），且
  单体解除/高等解除从不挂 `ContextSetAbilityParams` → 解除检定实际用装备者自身 CL，
  「d20+35+6=+41」从未成立。
- **缺陷 2**：`dsl.fixed_caster_level` 写了两个不存在的枚举名（`ContextRankBaseValueType` 无
  `Fixed`、`AbilityRankType` 无 `CasterLevel`），靠游戏转换器容错回落到 0 才没炸；且
  `DivStep + m_StepLevel=0` 是潜伏除零。游戏 `PrepareTypeCache` 只扫主程序集，Mod 类型的
  TypeId 不在缓存（这也是必须做 9.2 第 1 步的原因）。
- **修复**：`fixed_caster_level` 改为合法形状（`CasterLevel/AsIs`，镜像钉住的 CL）；全部固定
  分支（含无豁免法术）一律挂 `ContextSetAbilityParams` 钉 CL；validate.py 的分支检查改用
  ContextSetAbilityParams 作为钉住标记。全 Mod 73 个固定主动 0 个漏钉（validate 输出可复核）。
- 无豁免固定法术现在 `SpellLevel=0`（ContextSetAbilityParams 未写字段时默认 0），与 0.1.1 已有
  dc>0 固定主动的口径一致；持续时间按 CL 35 缩放的法术仍保留设计口径。

### 9.4 本轮实际执行过的验证（可复跑）

```bash
python tools/gen/emit.py        # items: 37 blueprints: 869 loc: 895 vendors: 37，无 PROBLEMS
dotnet build src/HeroesEquipmentMod/HeroesEquipmentMod.csproj -c Release --no-restore
                                # 0 警告 / 0 错误
python tools/validate.py        # 53 项全 PASS，RESULT: OK
python tools/validate_fields.py # 3176 组件，0 未知类型；仍是已知的 3 条摄魂者
                                # AddEffectFastHealing 缺原生样本 PROBLEMS（与 0.1.1 相同，
                                # 按返工文档口径保留并在第四步处理）
python tools/package.py         # ZIP 打包 + CRC 自检通过
python tools/verify_package.py  # 只读 ZIP 复核 RESULT: OK
```

### 9.5 0.1.2 交付物

- 安装包：`E:/CodexWorkspaces/2026-11-14/new-chat-3/outputs/HeroesEquipmentMod-0.1.2.zip`
- 37 件清单 CSV：`E:/CodexWorkspaces/2026-11-14/new-chat-3/outputs/HeroesEquipmentMod-0.1.2-items.csv`

### 9.6 0.1.2 未验证 / 遗留

- **全部局内项**（承接第 6/8 节）：装载、货架、换装成长、读档、共鸣、双骰、以及本轮的
  湮灭法杖三键共享池、取消选点不扣次、裂解术手选落点与压制时长 35 分钟、TTT 缺席降级。
- 裂解术敌我目标：本轮保留 TTT 原术（敌我通吃）；敌我混站实测后决定是否翻 `enemy_only`。
- 摄魂者快速治疗 3 条字段 PROBLEMS（第四步范围）。
- 其余 7 条未实装词条不变（见 7.1.1 表）。
- 局内冒烟前，需要用户明确授权测试环境与测试存档（沿用第 5 节口径）。

## 10. 0.1.3 变更记录（返工续：英雄祈神改原生引用 + 湮灭法杖逐道途共鸣）

### 10.1 萨－艾格里忒 IV 阶：英雄祈神改回直接引用原生法术

- **用户指正（2026-11-22，游戏内检查器）**：本体存在「英雄祈神」= 原生九环法术
  `HeroicInvocation`（`Spells/Level9/HeroicInvocation.jbp`，GUID
  `43740dab07286fe4aa00a6ee104ce7c1`；牧师/德鲁伊/吟游诗人 9 环；30 英尺友军 AoE：
  攻击与伤害检定 +4 士气、2d8+4 临时生命、恐惧/魅惑免疫，持续 10 分钟/CL）。
- **前一轮检索失误记录**：按英文 "HeroesFeast/feast/heroes" 检索全部错过——该法术英文名不含
  这些词，而设计表用的是本机简中名。教训（给后续 AI）：设计表条目必须以**本机简中名**为检索
  锚点核对，英文猜测名不可靠；之前因此误判"无供体"并临时自建，本轮已全部撤除。
- **现实现**：spec 以 `("HeroicInvocation", 1, 17, 0)` 走标准法杖双分支（prepared 用施法者
  法书数值 / fixed 钉 CL 17，设计表 G46），共用本阶池；单体的高等英雄气概替代已移除
  （用户决定），III 阶高等英雄气概按设计表保留（A45）。
- **生成器配套修复**：build_ability/build_dispel_ability 在供体自带 Default 型
  ContextRankConfig 时不再叠加我们的 AsIs 镜像（避免同型双注册，HeroicInvocation 自带的
  10 分钟/CL 时长缩放必须以供体配置为准）。

### 10.2 湮灭法杖道途共鸣：逐道途原生资源上限 +3（返工第 4 条落地）

- 依据设计表「道途共鸣次数」A34–A43 的逐道途核对（此前记为"待定/跳过"）：
  天使=AngelSwordResource、恶魔=DemonRageResource、御衡者=InquisitorBaneResource、
  灵使=AzataPerformanceResource、巫妖=DeadlyMagicResource、诡计大师=TricksterFirstAscensionResource、
  魔鬼=HellsSealResource；金龙/传奇/行走虫群按表暂缓（A41/A42/A43）。
- **增量**：表中未定稿，按表内引用的原版先例（或然之缚给地狱封印 +3，A8）取 **+3**，
  与复仇之刃的恶魔狂怒同池自然叠加（IncreaseResourceAmount 语义）。如需调整改 spec 的 plus 即可。
- **实现**：每道途一个隐藏特性（原生 `IncreaseResourceAmount`），驱动按 13 级 + 神话 6 阶 +
  当前道途授予对应特性（`path_resource` 共鸣类型，新增到 Driver/清单解析）。
- **给后续 AI 的检索教训同上**：本次逐道途资源名全部来自设计表 D 列的原生蓝图名，直接按名
  核对本机 blueprints.zip 即命中，无需任何猜测。

### 10.3 实现差异第 5 条（fixed 分支剥离供体 RankConfig）关闭

- 反编译核实：`ContextRankConfig(BaseValueType=CasterLevel)` 读的是 `context.Params.CasterLevel`，
  固定分支已被 `ContextSetAbilityParams` 钉住 → **保留供体 RankConfig 即可让原生缩放按钉住的 CL
  运作**。0.1.0 起的"剥离导致个别法术失缩放"不再存在。
- 受影响清单（0.1.1 差异第 5 条对应的完整核对）：34 个固定主动的供体带 RankConfig，其中 32 个
  为 Default 型（时长/骰数缩放，一直由我们的镜像接管，行为不变）；真正曾丢失缩放的 2 个——
  桑德罗法杖 T3 吸血鬼之触（DamageDice/Div2）与水晶玫瑰法杖 T3 荆棘之躯（DamageBonus）——
  本轮起保留供体配置后恢复满缩放。
- 差异清单第 3 条（裂解术）已于 0.1.2 直接引用 TTT 法术实现（见 9.2），第 2 条（双骰作用域）
  按用户决定保持为良性差异不动。

### 10.4 本轮实际执行过的验证（可复跑）

```bash
python tools/gen/emit.py        # items: 37 blueprints: 876 loc: 909 vendors: 37，无 PROBLEMS
dotnet build ... -c Release     # 0 警告 / 0 错误
python tools/validate.py        # 全部 PASS，RESULT: OK（含英雄祈神引用检查、逐道途共鸣检查）
python tools/package.py         # ZIP 882 条目，CRC 自检通过
python tools/verify_package.py  # 只读 ZIP 复核 RESULT: OK
python tools/export_items_csv.py
```

### 10.5 0.1.3 交付物

- 安装包：`E:/CodexWorkspaces/2026-11-14/new-chat-3/outputs/HeroesEquipmentMod-0.1.3.zip`
- 37 件清单 CSV：`E:/CodexWorkspaces/2026-11-14/new-chat-3/outputs/HeroesEquipmentMod-0.1.3-items.csv`

### 10.6 0.1.3 未验证 / 遗留

- 全部局内项（承接第 6/8/9.6 节）：含英雄祈神双分支实发、湮灭共鸣在 7 个道途下的实际加成、
  裂解术手选与共享池、TTT 缺席降级。
- 湮灭共鸣 +3 为实现方按原版先例定的初值（设计表"待定"），可按强度实测调整。
- 裂解术敌我目标开关（enemy_only）待敌我混站实测后决定。
- 摄魂者快速治疗 3 条字段 PROBLEMS（第四步范围）；其余 7 条未实装词条不变。

### 10.7 0.1.4 运行时热修（0.1.3 局内首测暴露的装载生命周期缺陷）

用户首次局内实测（Player.log）暴露三个串联 bug，导致**全部 876 个蓝图注册失败**、
商店/装备/百宝袋（ToyBox）什么都搜不到：

1. **注册时机**：游戏的 `GuidClassBinder` 类型缓存由 `StartGameLoader.PrepareTypeCache` 在
   UMM 全部 Mod 加载完之后才填充；本 Mod 在加载期（early pass）和首 tick（second pass）注册时
   缓存还是空的，876 个 `.jbp` 全部报 "Error resolving type"（`blueprints registered: 0,
   failed 876`，日志两遍）。原设计"第二遍补注册"只有一次机会，之后永久跳过 → 蓝图永远缺失。
   **修复**：注册改为逐 tick 重试 + 单文件探针（探针解析成功才跑全量遍），成功即停，
   连续 10 轮失败则告警放弃（防止坏文件拖垮每 tick 性能）。
2. **TTT 类型缓存注册崩溃**：`EnsureTttTypeCache` 用 `ToDictionary` 按简单名索引 AppDomain
   程序集，动态程序集重名（`Microsoft.GeneratedCode`）抛 `ArgumentException`——TTT 就绪后
   **每 tick 崩一次**（日志 1 万余行堆栈），并连带炸掉 Bootstrap 后半段（本地化、货表注入全部
   不再执行）。**修复**：改 `FirstOrDefault` 按名取用 + 单类型异常隔离。
3. **异常隔离缺失**：克隆步骤在 try 外的失败会向上穿透。**修复**：`EnsureDisjunctionClones`
   全程 try 包裹（失败标记 Failed 停止重试），`Driver.Update` 对 Bootstrap 再加一层防护；
   货表注入改在蓝图注册就绪后进行，完成日志只打一次（原 77 行/次重复）。
4. TTT 设置中 MagesDisjunction=Enabled（已核实），降级路径仅在其被禁用/未装时触发。

**0.1.4 变更仅运行时 C#，无蓝图/清单变化**（与 0.1.3 内容一致）。局内验证时看日志确认：
`blueprints registered: 876 (files 876, failed 0)` → `vendor entries injected: 37` →
`disjunction clone registered: …`；三行齐了之后百宝袋按 slug（如 `the-oblivion`）或 GUID
即可搜到。

### 10.8 0.1.5 显示修正（局内反馈：无名 buff / 附魔文本 / 持握姿势）

1. **任务栏无名 buff（全部 37 件）**：阶位效果此前由驱动授予一个单位 buff 作内部载体
   （`BuffEnchantSpecificWeaponWorn` 把附魔绑到所持武器——该组件是 Buff 专用
   `UnitBuffComponentDelegate`，无法挂到特性上），buff 默认显示在任务栏且无文本。
   **修复**：阶位 buff 打上原生 `BlueprintBuff.Flags.HiddenInUi`（=2，反编译核实），
   任务栏不再显示；内部载体功能不变。莫塔披肩式（物品→附魔→AddUnitFeatureEquipment、
   全程无 buff）的完整重构记为后续项：需要驱动直接对物品实体做附魔增删，风险更大，待这轮
   显示验收通过后再做。
2. **附魔芯片/描述文本（全部 37 件）**：每阶附魔的 `m_EnchantName/m_DisplayName/m_Description`
   改为本件自己的条目（如「悲歌法杖 附魔（II 阶）」，描述列出增强与骑乘骰），不再逐字复用
   原生 "+N 增强" 通用文本；`m_Prefix/m_Suffix` 保持原生（空），武器名 "+N" 后缀由引擎
   按增强值自动生成，不受影响。
3. **持握姿势**：普查本机全部 127 根原生木棍/短杖物品——**每一根的物品级参数都是
   `m_WeaponAnimationStyle: "None"` + 各自模型**（含 QuarterstaffPlus1–5 与战争法师之棍
   QuarterstaffOfWarMageItem），"None" 即原生"无覆盖、按武器类型默认动画"，武器类型层
   （木棍）才是 `Double` 双手持握。0.1.4 的悲歌参数与原生 +5 木棍逐字段一致，故上一轮
   "抄类型参数"的尝试已回退；0.1.5 恢复与原生供体逐字段一致。若持握观感仍与原生不符，
   需要一张角色手持截图定位（蓝图层面已与原生无差别，疑似与职业姿态或其他 Mod 有关）。
4. 流水线：emit（876 蓝图 / 1239 本地化）、构建 0 警告 0 错误、validate 全 PASS（新增
   阶位 buff HiddenInUi 检查）、ZIP CRC 与只读复核 OK。

### 10.9 0.1.6 架构重构（莫塔披肩链落地）+ 持握供体 + 卡面文本补全

1. **架构改为原生装备形状（用户指认的莫塔披肩/SinmageStaff 逻辑），buff 彻底删除**：
   - 物品蓝图自带 I 阶附魔（`m_Enchantments`，原生形状）；每阶附魔持有武器绑定效果
     （增强、骑乘骰）并经 `AddUnitFeatureEquipment` 授予本阶装备特性；特性承载全部常驻
     效果（属性/全法术 DC/CL/学派加成/专长/武器触发/双骰/充能池）。
   - 驱动不再授予特性/buff：改为对账**物品实体上的阶位附魔**——扫描所持物品的附魔列表，
     剥离非当前阶的本 Mod 附魔、缺当前阶则补加（按扫描去重，天然满足"卸下失效、换人跟随
     新装备者、读档不叠加"，ItemEntity API 已反编译核实）。旧档残留的运行时附魔/特性由同一
     对账收敛。
   - 蓝图数 876 → 711（删 165 个阶位 buff 蓝图）；validate 改为校验附魔→特性链完整性、
     物品自带 I 阶附魔、特性不再捆绑 buff facts；双骰/击杀触发/摄魂者/雷鸣/泰坦检查全部
     移到特性载体。
2. **持握姿势**：全部法杖供体换为**战争法师之棍**（`QuarterstaffOfWarMageItem`，用户指认的
   握法参照；其模型 7276f2bb 与 +N 法杖供体模型 998227d1 不同）。验收口径按用户要求：同一
   角色、同一存档，战斗姿态下来回换持原生木棍与本品，对比持握与攻击动作。
3. **×4 重击**：静态排查——物品/附魔/武器类型与原生 +5 木棍逐字段一致，类型层无重击组件，
   重击倍率只能来自运行时结算。0.1.6 提供了新的对照矩阵：I 阶附魔是内生蓝图（非运行时），
   II 阶起才是驱动换装——若 I 阶显示 ×2 而 II+ 显示 ×4，即锁定运行时附魔路径，沿
   `AddEnchantment` 追；若 I 阶也 ×4，再查角色/其他 Mod。
4. **卡面文本**：tier_desc 全中文化（属性/描述符/学派/施法者等级/豁免难度/条件/共鸣道途名），
   每阶列出主动（"可用移除恐惧（每休息 2 次，固定施法者等级 5）"式）；附魔描述改为当前阶
   全量效果（增强 + 常驻 + 主动），不再只有"增强加值 +2"。
5. 流水线：emit（37 件 / **711** 蓝图 / 1239 本地化）、构建 0 警告 0 错误、validate 全 PASS、
   ZIP CRC 与只读复核 OK。
6. 交付：`outputs/HeroesEquipmentMod-0.1.6.zip`（717 条目）+ `HeroesEquipmentMod-0.1.6-items.csv`。
   局内验收点新增：附魔换装在升级/换人/读档三个场景的收敛；旧 0.1.4/0.1.5 测试存档读入时
   的旧 buff 事实清理（蓝图已删，引擎按缺失蓝图丢弃该事实，驱动对账收敛）。

### 10.10 0.1.7 持握姿势修正（模型覆盖字段）

- **根因定位**：物品蓝图与原生战争法师之棍穷举 diff = 0 差异；与原生普通木棍/+2 木棍 diff
  命中实质差异——**原生 +N 法杖物品不带物品级模型覆盖**（QuarterstaffPlus2 无
  `m_WeaponModel`，回落武器类型的标准双手木棍模型 8420337c），而我们克隆的 +5/战争法师
  供体壳带着"施法杖"皮模型（998227d1/7276f2bb），其绑定点是竖握单手姿态——三轮供体轮换
  姿势不变与此吻合。
- **修复**：法杖类物品清空 `m_VisualParameters.m_WeaponModel`（=原生 +N 形状），回落类型
  标准模型；供体换回无所谓了（壳字段已与原生对齐）。旧供体 WarMage 的 CR=10 等非显示字段
  保留（无 gameplay 影响）。
- **×4 重击/1d8 伤害**：静态排查无法解释（物品/附魔/类型字段与原生一致，全游戏无 1d8 或
  ×4 的武器类型，附魔组件只写 Enhancement）。已构造对照矩阵：0.1.7 的 I 阶附魔是内生蓝图、
  II+ 阶是驱动运行时换装——同一阿蒙升到 I 阶（1 级）和 II 阶（5 级）各看一次卡面，并与
  原生 +2 木棍同屏对比；若 I 阶 ×2、II 阶 ×4 即锁定运行时附魔路径继续追，若 I 阶也 ×4
  则需排查环境（TTT 等对双头武器显示的补丁）。
- 流水线：emit（711 蓝图 / 1239 本地化）、validate 全 PASS、ZIP CRC 与只读复核 OK。
  交付：`outputs/HeroesEquipmentMod-0.1.7.zip` + `HeroesEquipmentMod-0.1.7-items.csv`。

### 10.11 0.1.8 法杖常驻施法收益重排 + 百宝袋逐阶评分

- 设计依据：`work/weapon-intake/02-最新逐件设计.md`（2026-11-22）。核心问题是 0.1.5 实测
  15 把成长法杖 I 阶只有 +1 武器增强，没有任何施法收益，二期才出现 DC/CL——本次按新表把
  I–III 阶的常驻施法收益整体重排，每阶都必须是累计值。
- **新机制一：指定法术名单 CL**。`dsl.caster_level_for_ability()` 发原生
  `AddCasterLevelForAbility`（字段与 ShadowPlaneMagicBuff 等原生实例逐键一致：
  `m_Spell` / `Bonus` / `Descriptor=UntypedStackable` / `m_Flags`）。选它而不是学派 CL 或
  描述符 CL，是因为悲歌的辅助名单（祈祷术/防死/行动自如/高等英雄气概）与水晶玫瑰的防护
  名单（树肤/防箭/石肤/荆棘之躯/朦胧/移位）都跨学派跨描述符。该组件只匹配法术蓝图本体，
  所以物品版克隆（独立 guid）与他人的同名法术天然不受影响，正好等于设计要的"固定物品版
  跳过常驻 CL"。
- **新机制二：通用元素每骰增伤**。`tier["die"] = {描述符位: N}`，`emit.tier_dice()` 把旧的
  `dielec` 视作 `{ELEC: N}` 别名合并进来，走 `specials.spell_dice_bonus`。雷鸣/鄂加斯/
  潮汐/拔都/亚莎现在都有"每骰 +N"，不再只有电系一种。
- 15 把法杖逐阶落点见 `reports/staff_audit.txt`（每件 5 阶的 scl/sdc/ddc/dcl/allcl/alldc/
  pen/dispel/die/listcl 一览）。I 阶覆盖：冥界法穿+2、桑德罗死灵CL1、雷鸣塑能CL1、
  悲歌/水晶玫瑰名单CL1、鄂加斯火CL1、灵魂掠夺惑控DC1、龙骨咒法CL1、拔都塑能CL1、
  潮汐寒DC1、无名幻DC1、湮灭防护CL1、萨－艾格里忒通用CL1、亚莎法穿2、净化防护CL1。
- **湮灭解除检定只算一次**：加值挂在装备者身上（`DispelCasterLevelCheckBonus`，法术书解除
  也吃），装备自带的三个解除主动只把同一数值写进描述，动作内 `CheckBonus` 恒为 0，避免
  d20+CL 里同一加值算两遍。validate 新增两侧断言（特性 +2/+4/+6、主动 CheckBonus == 0）。
- **百宝袋逐阶评分**：`spec.SCORES` 收 37 件目标分，`emit.build_enchant` 把
  `m_EnchantmentCost` 写到每阶附魔（原来是供体带过来的 1..5）。表尾规则已编码：
  `SCORE_CAP_100`（雷鸣转电、亚莎同发复合超魔未实装 → V 阶压到 100）、`SCORE_TODO`
  （其余核心满阶词条缺失 → V 阶 -10 且不低于 80）。逐件目标分/实测分/颜色见
  `reports/scores.csv`（165 行 = 32 件×5 阶 + 5 件单档）。
- 校验：components 3157 / 0 问题（重建 `component_keys.json` 后新增
  `AddCasterLevelForAbility` 的字段比对也生效）；validate 全 PASS；713 蓝图 / 1243 本地化；
  构建 0 警告 0 错误；ZIP CRC 与只读复核 OK。
- 交付：`outputs/HeroesEquipmentMod-0.1.8.zip`（719 条目）+ `HeroesEquipmentMod-0.1.8-items.csv`。
  0.1.7 的候选包被本轮打包覆盖过，已移到 `outputs/_superseded/`，以 0.1.8 为准。
- 局内验收点（背包装备颜色/切阶刷新）：悲歌 I 橙 50→V 粉 90、雷鸣 I 橙 50→III 粉 80→V 粉
  100（转电未实装按规则压到 100）、完美软剑 I 橙 50→V 粉 110、矮人弩单档 110 粉；
  同屏对照原生 +2 木棍确认 ×4 重击是否仍复现。

### 10.12 0.1.9 持握姿势根因修复（注册时序 → Prototype 链断裂）

- **0.1.7 的模型清空实验反而定位了根因**：清空 `m_WeaponModel` 后模型完全消失——证明
  `WeaponVisualParameters` 的回落（`m_WeaponModel` 空 → `Prototype.Model`）在我们注册的物品上
  **从未生效**，即 `Prototype == null`。而 `AnimStyle` 的同一回落正是持握动画的来源：
  `Prototype == null → AnimStyle = None → 无有效持握动画 → 竖握单手`。0.1.4–0.1.7 的姿势问题
  与 0.1.7 的无模型问题是同一根因的两个表现。
- **根因**：`BlueprintItemWeapon.OnEnableWithLibrary`（反编译）里
  `if (Type != null) { m_VisualParameters.Prototype = Type.VisualParameters; }`——我们注册蓝图时
  （early pass / 首 tick）原生蓝图缓存尚未就绪，`Type.Get()` 返回 null，整段跳过，Prototype 永远
  为 null。原生物品由游戏在缓存就绪后自行 OnEnable，无此问题。
- **修复**：`RegisterBlueprintsWhenReady` 增加第二道门控——除文件解析探针外，再探测一个原生
  蓝图（首个货表 guid）已进缓存才执行全量注册；这样每张物品的 `OnEnableWithLibrary` 都能解析
  `Type` 并建立视觉参数原型链。**回滚 0.1.7 的模型清空**（恢复供体模型，外观回到战争法师之棍
  金杖）。
- 验证口径：0.1.9 局内应同时看到①法杖模型为战争法师之棍外观且**双手持握**（进战斗姿态）；
  ②卡面数据与 0.1.8 相同（1d8+6/×4 是否为原生显示口径，仍按 10.11 末条矩阵对照）。
- 流水线：emit（713 蓝图 / 1243 本地化）、构建 0 警告 0 错误、validate 全 PASS、ZIP CRC 与
  只读复核 OK。交付：`outputs/HeroesEquipmentMod-0.1.9.zip` + `…-items.csv`。
- **版本说明**：本节工作与 10.11 的 0.1.8 并行改动叠加在同一工作树；0.1.9 = 0.1.8 全部内容
  + 本节注册门控修复（之前误打包覆盖过 0.1.8.zip，以 0.1.9 为准）。

### 10.13 0.1.10 覆盖安装兼容 + 名字后缀 + 裂解术克隆修复

1. **覆盖安装自清理（用户要求：修 bug 必须适应覆盖安装方式）**：0.1.4–0.1.9 的版本迭代会
   删除/改名蓝图，但覆盖安装只进不出——用户安装目录实测堆积 888 个 .jbp（现行 713 + 175 个
   旧版残留），旧 buff/旧特性蓝图照常注册，与当前版本混跑。**修复**：打包随附
   `data/blueprints.lst`（本版本蓝图文件清单）；装载只注册清单内文件；注册成功后自动删除
   目录内其余 .jbp（"stale blueprint files removed: N"日志）。覆盖安装自此收敛到当前版本；
   旧存档引用被删蓝图的事实由引擎丢弃（有告警，0.1.6 已验证可接受）。`blueprints.lst` 缺失
   （极旧安装）时跳过过滤与清扫，行为同 0.1.9。
2. **名字 "+2" 后缀移除（用户要求）**：卡片名 "悲歌法杖 +2" 的 +2 来自
   `GetEnchantmentSuffixes()` 拼接附魔的 `m_Suffix`——我们克隆的原生 Enhancement2 自带
   "+2" 后缀文本。全部 37 件的阶位附魔 `m_Prefix/m_Suffix` 置空，名字显示为 "悲歌法杖"。
3. **裂解术克隆崩溃修复**：0.1.9 日志 `disjunction clone failed :: Can not add JObject to
   JObject`——`Json.Serializer` 写入 `JTokenWriter` 在该蓝图上抛错。改走与游戏自身 `Save()`
   相同的 TextWriter 路径（StringWriter → `JObject.Parse`），裂解术克隆恢复可用（TTT 在场时）。
4. **主动不可用（休息后仍无法施放）**：与安装目录混跑高度相关（旧版能力/资源蓝图与现行
   链混跑，日志 888 文件佐证）。0.1.10 自清理后请在**同一存档**重测：卸装→休息→再装观察
   资源池；若仍不可用，ToyBox 里看阿蒙的资源列表有无 `悲歌法杖 充能` 项及其数值，发我继续追。
5. 流水线：emit（713 蓝图 / 1243 本地化）、构建 0 警告 0 错误、validate 全 PASS、ZIP CRC 与
   只读复核 OK（verify 新增 blueprints.lst 与 .jbp 集合一致性检查）。
6. 交付：`outputs/HeroesEquipmentMod-0.1.10.zip`（720 条目，含 blueprints.lst）+
   `HeroesEquipmentMod-0.1.10-items.csv`。

### 10.14 0.1.11 原生授予形状（能力事实入特性）+ 本体参照审计

**用户指令**：主动用不了的问题，参照原版赠送法术的法杖的引用方式；全面检查自造轮子，能用品
体原生机制的不重复造轮子。

**本体参照**（反编译 + 蓝图拆解）：
- `StaffOfFireballItem`（火球法杖）：物品 `m_Ability` 直接引**原生法术蓝图本体**（零克隆），
  `CasterLevel=8`/`DC=16`/`SpellLevel=3`/`Charges=3`/`SpendCharges=true`/
  `RestoreChargesOnRest=true` 全在物品字段——引擎原生处理动作栏、扣充、休息恢复与参数
  （`AbilityData.CalculateParams → GetParamsFromItem`）。
- 多能力物品（Ring of Aroden / SinmageStaff）：附魔 → `AddUnitFeatureEquipment` → 特性
  `AddFacts(能力)` + `AddAbilityResources(资源池)`。

**0.1.11 采用原生授予形状**：
1. 阶位特性经 `AddFacts` 携带本阶全部主动（fixed 克隆）；驱动不再授予任何主动——`Driver`
   只剩附魔对账、裂解术（跨 Mod 引用，保留显式降级日志）与共鸣。
2. prepared/fixed 双分支退役：所有主动都是 fixed 克隆（固定施法参数来自设计表 G/H 列，经
   `ContextSetAbilityParams` 钉住）。`Spellbook.Check`/`PickAbilities` 双分支机制随之退役。
   设计表 A3–A5 的"准备法书分支"按本体形状简化掉（本体法杖无此机制）；指令文书里的
   `listcl` 指定法术施法者等级照旧在特性上，供持杖者的法书施法吃常驻加成。
3. validate 同步：主动必须由特性 AddFacts 携带；所有 modes=fixed；fixed 克隆钉参数断言；
   移除双分支相关断言。蓝图数 713 → **661**（prepared 克隆不再生成），本地化 1243 → 1139。
4. 流水线：构建 0 警告 0 错误、validate 全 PASS、ZIP CRC 与只读复核 OK。
5. 交付：`outputs/HeroesEquipmentMod-0.1.11.zip`（668 条目）+
   `HeroesEquipmentMod-0.1.11-items.csv`。

**自造轮子审计（其余各项）**：

| 自造机制 | 本体原生等价 | 处置 |
|---|---|---|
| 法杖主动授予/充能/休息恢复 | ①物品 m_Ability+Charges（火球法杖）②特性 AddFacts+资源（Aroden/SinmageStaff） | ✅ 已换 ②（多能力+共用池必需；①单能力无法表达逐阶成长的多法术） |
| 阶位附魔换装 | 无本体等价（本体靠整件换蓝图） | 保留驱动对账；附魔本身原生形状 |
| 阶位附魔内的武器增强/骑乘骰 | 原生 BlueprintWeaponEnchantment 组件 | ✅ 已是原生 |
| 共鸣资源上限 | 原生 IncreaseResourceAmount | ✅ 已是原生 |
| 恶魔狂怒上限+2 | 原生 IncreaseResourceAmount | ✅ 已是原生 |
| 双骰取高 | 原生 ModifyD20 | ✅ 已是原生 |
| 裂解术 | TTT 原生法术引用 + 运行时克隆 | 保留（跨 Mod 引用，缺失降级） |
| 解除检定加值 | 原生 DispelCasterLevelCheckBonus | ✅ 已是原生 |
| 无名永久 buff 载体 | 已于 0.1.6 删除（buff 载体 165 个） | ✅ 已删 |
| 物品名 +N 后缀 | 原生 GetEnchantmentSuffixes 拼附魔 m_Suffix | ✅ 0.1.10 置空 |


### 10.15 0.1.11b 法杖背景故事 + 六代图标（运行时）

1. 文本：16 把法杖写入 `m_FlavorText`（`spec.FLAVOR` → `emit.add_loc(<slug>.flavor)`）。
   其中 15 条改写自英雄无敌六代官方设定（`work/heroes-vi-orc-read/staff-lore.json` 为提取原文），
   天界法杖（原译"天堂法杖"，HoMM7 圣堂 Celestial Staff，六代无条目）自写一段。
   显示样式沿用本体传说武器：flavor 本来就在物品面板底部以浅色斜体渲染，只需非空。
2. 图标：`data/icons/<slug>.png` 15 张（六代 artifacts 图标，128×128 RGBA，悲歌 90×90）；
   `Icons.cs` 在 `Registrar.Bootstrap` 之后反射写入 `BlueprintItem.Data.m_Icon`
   （`ImageConversion.LoadImage` → `Sprite.Create`），按文件路径缓存，按
   `heroes-equipment/<slug>` 判断已装，读档重建蓝图库后自动重装。
   桑德罗法杖 ← 六代巫妖杖、悲歌法杖 ← 六代暮光杖（六代无原件），天界法杖用供体图标。
3. 校验：validate 63 项全 PASS（新增 flavor 覆盖 / 图标尺寸 / manifest 一致三条）；
   validate_fields 2446 组件 0 问题；verify_package 全部 PASS（新增图标随包、法杖 flavor 两条）。
4. 数字：37 件 / 661 蓝图 / 1139 本地化 / 15 图标；ZIP 683 条目，`crc bad: None`。
5. 交付：`outputs/HeroesEquipmentMod-0.1.11b.zip`。
6. 局内验收点：①任取一把法杖，物品面板底部出现中文传说段（浅色斜体、无 [机制] 框）；
   ②背包与商店里 15 把法杖显示六代原版图标，桑德罗/悲歌为巫妖杖/暮光杖图标；
   ③换装、读档、重进游戏后图标仍在（幂等重装）；④日志出现
   `item icons installed: 15 (from ...data/icons)` 一次。

### 10.16 0.1.11c 效果文本改版（原生口吻）

1. 渲染器：`tools/gen/text.py`；由 `emit.py` 调用（`import text as txt`），替换 `tier_desc_bits` 平铺、
   `item_desc`、附魔 desc、主动 desc、共鸣 desc 五处；英文槽（`enGB`）保持旧文不动。
2. 结构：首行来历 → 逐阶"第 N 次觉醒：X 级时，…"（差分只写新增）→ 道途共鸣单独一句。
   固定件：`此X是一件遗落自亚山世界的圣物。` + 一句效果。
3. 口径：累计量写"提高至/提升为"；不写增强加值（武器名右侧已有 +N）；未实装机制照设计写入文本。
4. 术语：23 个 glossary 标签均在本体正文出现；`Spell_Penetration`/`Persistent` 无标签 → 纯文本。
5. 校验：validate 全 PASS（含"每条字符串都有 zhCN""无空 tier desc"）；validate_fields 0 问题；
   构建 0/0；ZIP 683 条目 `crc bad: None`；verify_package RESULT: OK。
6. 数字：37 件 / 661 蓝图 / 1139 本地化 / 15 图标；改稿预览 `work/weapon-intake/05-效果文本改稿.md`。
7. 局内验收点：①法杖物品卡自上而下为"来历→首次觉醒→…→道途共鸣"，每阶只讲本阶新增；
   ②附魔 tooltip 与物品卡同源不重复；③描述符语句是"…具有电描述符的法术时，其豁免难度等级提高至 3，
   该法术的每个伤害骰额外造成 3 点伤害"这种一句话，不是分号平铺；④术语悬停提示正常。

### 10.17 0.1.11d 移除运行时图标 + 隐藏标题增强数字

- 图标：`data/icons/` 整个移除，包内不再有 PNG；物品卡沿用各件原生供体图标（法杖是六代前就用的那几把）。
- 标题：装备界面的物品卡标题应只有“悲歌法杖”，后面不再跟“+2”；同屏对照原版附魔武器（如任意长剑 +1）仍正常显示“+1”，说明过滤只作用于本 mod 的 37 件。
- 增强加值仍然生效：攻击检定、伤害、克服 DR 的数值不受影响（只隐藏展示，不动蓝图）。
- 若想把“+N”显示回来：删掉 `Main.Load` 里的 `UiTweaks.Apply(data);` 后重编译。


### 10.18 0.1.11e 灵魂掠夺回槽接线 + 两件法杖属性曲线

**改动**
- `src/HeroesEquipmentMod/SoulreaverRefund.cs`：Harmony postfix 挂在 `RuleDealDamage.OnTrigger`、`BuffCollection.AddBuff(BlueprintBuff, MechanicsContext, TimeSpan?)`、`Spellbook.Rest`；`Main.Load` 里 `new Harmony("HeroesEquipmentMod.hooks").PatchAll(...)` 统一应用；V 阶特性蓝图懒解析（注册 tick 完成前不生效）。
- 回响规则：命中或压制（眩晕/麻痹/无助/睡眠/困惑/恐惧/反胃/目盲）各积一次，同敌人每场一次，脱战清零；三档兑换先高环；每日上限八环 3、九环 2、十环 1、其余 4；休息重置。
- `spec.py`：悲歌 I 感知 2 / II 魅力 2 / III 感知 4 / IV 魅力 4 / V 感知 6；水晶玫瑰 I 感知 2 / II 魅力 2 / III 感知 4 / IV 魅力 4 / V 感知 6（体质删除）。

**局内验收点**
1. 装备灵魂掠夺法杖并升到 V 阶，对同一名敌人连续命中两次只积一次回响；换一个敌人再命中有第二次。
2. 打空一个八环法术位后，攒够三次回响应自动返还该八环法术位；同一天内八环最多返还三次。
3. 准备施法者与自发施法者各验一次（前者法术位恢复、后者自发次数恢复）。
4. 睡一觉后每日上限重置。
5. 悲歌法杖 II 阶物品卡应出现「魅力获得 +2 洞察加值」，IV 阶显示「提升为 +4」；水晶玫瑰 I 阶即显示感知 +2。

**校验**
- emit：659 蓝图 / 1136 本地化 / 37 商品行
- validate：RESULT OK；validate_fields：0 问题
- package：666 条目 / 659 jbp / crc bad None；verify：RESULT OK

### 10.19 0.1.11f 悲歌 IV/V 学派 CL

- II/III 阶保留名单 CL +1（祈祷术、防死结界、行动自如、高等英雄气概）。
- IV 阶改为「施展惑控系、死灵系与防护系法术时施法者等级提高 1」，V 阶提高到 2；名单 CL 在 IV/V 不再叠加。
- 验收：IV 阶物品卡出现三系学派 CL 句、且不再出现四条法术名单句；对任一新学的惑控/死灵/防护法术（如恐惧术、吸血鬼之触）实际施法者等级 +1。

### 10.20 0.1.11g 五件近战收尾

- 铁羽宝剑 V：装剑后重击倍率为 3 倍（长剑基础 2 倍 +1）；换成别的武器时该加成随附魔一起消失。
- 摄魂者 IV/V：同一轮内第一次命中（任何目标，含构装体/亡灵）即回 2d6/4d6 生命；同轮第二次命中不回。
- 麒麟软剑 IV：面板附魔显示「古冻寒」，命中寒冷伤害穿透寒冷抗性与免疫；冲锋/借机额外 2d6（V 阶 4d6）。
- 切肉刀 V：主动栏出现「战斗鼓舞」，自由动作、每日 2 次、持续 1 小时；用时扣 1 点本装备充能。
- 完美软剑 V：本剑每轮首次命中后目标身上出现「破绽」图标；队友（非持剑者）以武器命中该目标时吃到 6d6 额外伤害且破绽消失；持剑者自己再命中不消耗。

### 10.21 0.1.11h 近战一阶词条重排

1. 任意长剑在 1 级装备时，物品面板的首次觉醒不再只有"+1 增强加值"，应能看到"防御等级提高 1"或"攻击检定获得 +1"。
2. 天使联盟／束缚之刃／马拉苏阿切肉刀在 1 级时，以本武器命中一群相邻敌人，目标周围 10 尺内至多两名敌人各掉 1d6 点挥砍伤害（不是能量伤害，受伤害减免影响）。
3. 平衡利刃在 1 级时，角色面板的基础攻击加值 +1（升级时多打节奏应提前）。
4. 麒麟软剑 1 级显示"寒冷抗性 5"，与 V 阶古冻寒路线呼应。

### 10.22 0.1.12o 六代图标 + 近战类型重定

1. 物品卡：37 件里 32 件（17 近战 + 15 法杖）显示六代模型渲出的透明底图标；泰坦三叉戟、矮人弩、暗影斧头、桑德罗的斗篷、天界法杖仍是原生图标（六代无对应模型），不应出现空白图标。
2. 图标方向：握把朝左下、斜置 45°，与本体武器图一致；贴图为漫反射采样，不应出现纯色块或全黑。
3. 天使联盟：物品类型应为「穿甲剑」（2d4，18–20/×2，4 磅，异种单手），装备后**无需异种武器专长**即可无罚使用（一阶特性带 `AddProficiencies: Estoc`），且一阶文本为「此剑初醒，使持用者擅长使用穿甲剑，以此武器命中时…」。
4. 束缚之刃／马拉苏阿切肉刀／刺客之刃／完美软剑／麒麟软剑：类型为弯刀（1d6，18–20/×2，4 磅，军用单手），文本代词统一为「此刀」；刺客之刃不再是轻型武器（不能双持无罚）。
5. 万智牌式对照：先把 0.1.12o 解压覆盖到 `Mods/HeroesEquipmentMod`，进游戏看第一章商店的「悲歌法杖」与「狮鹫之剑」两张卡——标题不带 `+N`、图标为模型渲染图、flavor 段在。

### 10.23 0.1.12p 一阶补偿 + 法杖固定 +5 + 图标重渲

1. 完美软剑／麒麟软剑 1 级文本应含「武器伤害获得 +2」（抵消 1d10→1d6 的损失）；马拉苏阿切肉刀 1 级文本应含「重击倍率提高 1」，砍出暴击时应是 ×3 而不是 ×2。
2. 全部 16 把法杖在 1 级时物品卡标题就是 `+5`（增强加值固定），升级觉醒到 V 阶仍是 `+5`；近战武器仍是 1→5 逐阶增长。
3. 图标朝向：所有近战武器的刀柄都在**右上角**、刃尖在左下；法杖的杖头同样朝右上。32 件方向一致，不应出现反手的那几张。
4. 图标清晰度：金属高光成条状、刃口有亮边，不应是一层糊掉的渐变块。
5. 图标与类型仍对应：天使联盟是双刃、切肉刀是厚背单刃、刺客之刃是深弧单刃，但数值上分别按穿甲剑／弯刀／弯刀走。

### 10.24 0.1.12q 图标朝向修正

1. 全部 32 件图标朝向一致：近战刀柄在右上、刃尖在左下；法杖杖头在右上、杖尾在左下。
2. 上一版翻反的 9 件（刺客之刃、束缚之刃、龙焰之舌、麒麟软剑、完美软剑、切肉刀、惠索朋、混沌利刃、无名法杖）应已翻正。
3. 图标仍是透明底、无蓝底圆盘，与本体其它武器图标并排摆放不突兀。

### 10.25 0.1.12r 标题去 +N + 5 件图标朝向

1. 打开任意本 mod 的物品卡，标题只有名字（如「悲歌法杖」），后面不再有 `+2`／`+5`。
2. 原版武器（如 +1 长剑）标题保持原样，不受影响。
3. 刺客之刃、束缚之刃、龙焰之舌、麒麟软剑、完美软剑 这 5 把的图标刀柄在右上。
4. 其余近战与 15 把法杖的图标与 0.1.12p 完全一致（未被改动）。

### 10.26 0.1.12s 两件图标朝向

1. 惠索朋（sword-of-whistlebone）与马拉苏阿切肉刀（malathua-cleaver）的图标刀柄在右上。
2. 其它 30 件图标与 0.1.12r 逐字节一致。

### 10.27 0.1.12s1 基线（含模型 bundle）

1. 解压后 mod 目录下应有 `AssetBundles/HeroesWeapons_content`（约 17.7 MB）。
2. 进游戏后 32 把六代武器应使用六代模型（不再是原版武器模型）；日志里 `WeaponBundle` 不应报 "bundle not found"。
3. 图标、标题、数值与 0.1.12s 完全一致。

### 10.28 0.1.12t 图标定版

1. 32 件图标风格统一（12t 重渲那版）：描边明显、占幅大，在 44–64 px 槽位里不再是一条细线。
2. 法杖 15 把杖头一律朝右上：重点看冥界手杖、无名法杖、摄魂者法杖这三把（本轮翻正的三把）。
3. 近战 17 件刀柄仍在右上、刃尖朝左下，与 s1 一致。
4. 物品卡正文的「增强: +5」行仍在（只去掉了标题里的 +N）。
5. 背包格（未鉴定粉色遮罩）里同样能分出杖头/刀柄的方向。
