# 英雄无敌装备 Mod 合集 · 完整更新日志（CHANGELOG）

本文件按时间从新到旧完整记录 **一期主 Mod（`HeroesEquipmentMod`）** 与 **二期独立扩展 Mod（`HeroesEquipmentExpansion`）** 的全部版本迭代、数值与机制调整，以及发布前二进制终审修复记录。

---

## [一期主 Mod] HeroesEquipmentMod 0.1.14j（2026-12-07）

> **成长型王朝武器物品卡大幅减负：隐藏未激活档位、当阶完整累计展示、道途共鸣按条件动态显隐**（零 Tooltip UI 补丁、零额外性能开销、零第三方 UI Mod 冲突，100% 兼容 `0.1.13m`～`0.1.14i` 存档与二期 `0.2.1`）。

- **32 把成长型王朝武器本体介绍极简化**：
  - 隐藏未达到等级的后续档位与未触发的道途共鸣预告，本体仅保留 `亚山王朝武器，随使用者等级觉醒。`；
  - 5 把死灵兵器池武器（《冥界手杖》《桑德罗法杖》《摄魂法杖》《龙骨法杖》《噬魂剑》）在最前加注 `[死灵兵器]` 简洁标识。
- **当前激活档位附魔改为完整累计效果**：
  - 标题精简为 `武器名（I–V 阶）`（去除多余「附魔」字样），正文改为当前档位实际生效的完整累计面板、被动、主动与超魔（包含武器增强加值，彻底消除「升至 / 扩至 / 阶起」等增量或提前剧透表述）。
- **道途共鸣按条件动态显示（原生展示附魔机制）**：
  - 为 20 把带共鸣武器生成 78 个纯展示型 `BlueprintWeaponEnchantment`（`Components = []`、`Cost = 0`，标题 `共鸣`，正文直述当前档位生效效果）；
  - `Driver.cs` 仅在持用者同时满足 `13 级 + 神话 6 阶 + 对应道途` 时挂载匹配档位的共鸣附魔，切换武器组、换人或脱手放回背包时立即剥离不残留。
- **《水晶玫瑰法杖》辅助定位重构（废除两段式蓄能 Buff 与 4d6 力场反震）**：
  - 废除原先需要“先放一发蓄能、下一发不同学派才消耗”的 `rose_stack` Buff 与 15 尺 4d6 反震；
  - 改为直接作用于防护、变化、幻术学派的顺滑常驻/直效曲线：I–III 阶原生三学派 DC +1（IV–V 阶 +2、CL +3），I–II 阶三学派法穿 +1，III–V 阶三学派法穿 +6；
  - III–V 阶同步提供防护、变化、幻术与治疗法术自动强效（原生 `Metamagic.Empower`），并在施放治疗或增益法术时清除目标恐惧、疲惫、力竭、恶心与恍惚状态（每目标每轮至多 1 次）。
- **终验门禁全绿**：`dotnet build -c Release --no-restore` **0 警告 0 错误**（`HeroesEquipmentMod.dll` `176,128 B`）、`validate.py` 与 `validate_fields.py`（3,868 组件 0 问题）全项 PASS（1,266 蓝图 / 1,914 本地化 / 47 图标 / 与二期 `0.2.1` 0 冲突 / 0 禁词）、`verify_package.py` 全项 PASS（`HeroesEquipmentMod-0.1.14j.zip` `18,748,952 B`，1,323 条目，SHA-256 `AADFF68F5F7B85A1973A9AE5B3EF86207D1B81C8DC3858406121A5DEF7388F1B`）。

---

## [二期扩展] HeroesEquipmentExpansion 0.2.1（2026-12-07）

> **主角全套装双持久共鸣 + 文案全面精简对齐原版**（与 `0.2.0` 存档 100% 无缝兼容，仅新增 2 份主角共鸣 Feature 蓝图、精简描述文本与扩展套装运行时）。

- **主角专属「指挥官套装共鸣·神话双持久」（覆盖全 5 大新套装）**：
  - 仅主角（`unit.IsMainCharacter`）生效，队友不触发；不挑神话道途，第 1–2 章未选道途或传奇洗神话后亦精准生效。
  - 激活任意本 Mod 套装 **2 件档** → 授予原版 **「持久法术」**（`EnduringSpells`）；激活 **4 件档** → 升级授予原版 **「高等持久法术」**（`EnduringSpellsGreater`）。
  - 蓝图通过 `AddFeatureIfHasFact(Not: true)` 挂载，100% 兼容 BubbleBuffs 等外部 Mod，且绝不误删主角自身已点选的原生神话能力；内置 `ReconcileCommanderEnduringSync` 兜底消除与一期双 Mod 交替穿脱时的短暂竞态。
- **装备、套装与超魔文案全面精简**：
  - 精简《大法师法典》《大法师护手》《亚莎之泪》《亡龙颅骨》《图德哈娜之灰》《假面面具》及 5 大套装摘要文案，去除冗余口语与重复括号说明；
  - 《大法师法典》宗师/瞬发开关描述严格对齐原版超魔权杖风格：不写「不升环 / 免升环 / 原环位不变」，不限环位不写「1–10 环 / 最高 10 环」；
  - 5 大套装摘要统一附注「（主角共鸣：2 件持久法术，4 件高等持久法术）」。
- **终验门禁全绿**：`dotnet build -c Release --no-restore` **0 警告 0 错误**（`HeroesEquipmentExpansion.dll` `134,656 B`）、`validate.py` **37/37 PASS**（185 蓝图 / 349 本地化 / 35 图标 / 跨 Mod 0 冲突 / 0 禁词）、`verify_package.py` **25/25 PASS**（`HeroesEquipmentExpansion-0.2.1.zip` `1,035,305 B`，228 条目，SHA-256 `313D53A05B973368B91B8CE88DC38C47B00679B4C4962F5D92D6FD4576C34344`）。

---

## [一期主 Mod] HeroesEquipmentMod 0.1.14i（2026-12-07）

> **主角全套装双持久共鸣 + 全库 51 件武器与装备文案全面精简对齐原版**（保留 `EvaluateSets(UnitBody)` 原始方法签名与全部既有蓝图 GUID，与 `0.1.13m`～`0.1.14h` 存档及二期 `0.2.1` 100% 无缝兼容）。

- **主角专属「指挥官套装共鸣·神话双持久」（覆盖全 3 组死灵套装）**：
  - 仅主角（`unit.IsMainCharacter`）生效，激活任意死灵套装 **2 件档** 授予原版 **「持久法术」**，激活 **3 件/4 件档** 升级授予原版 **「高等持久法术」**；
  - 经 `AddFeatureIfHasFact(Not: true)` 授予（兼容 BubbleBuffs 且不误删原生能力），保留 `Driver.EvaluateSets(UnitBody)` 原始签名供二期 Harmony 钩子稳定接入，新增独立 `EvaluateCommanderEnduring` 与双 Mod 交替穿脱兜底同步。
- **全库 51 件装备文案全面精简与原版对齐**：
  - 效果介绍正文彻底移除背景/剧情开场白（如「这件圣物遗落自亚山世界，会随着持用者等级逐级觉醒…」「此杖是一件遗落自亚山世界的圣物」），背景故事全部归位斜体小传 `m_FlavorText`；
  - 消除机械「使持用者」排比、重复括号展开及「每次消耗 1 点本装备充能」冗余表述；
  - **超魔开关与装备描述严格对齐原版超魔权杖口吻**：不写「不升环 / 免升环 / 原环位不变」，不限环位（1–10 环）不写环位上限，仅限环超魔（如 ≤8 / ≤7 / ≤5 环）注明「仅适用于不超过 X 环的法术」；
  - 3 组死灵套装摘要统一附注主角双持久共鸣阶位（鬼王斗篷与诅咒铠甲为 2 件/3 件，大巫妖为 2 件/4 件）。
- **终验门禁全绿**：`dotnet build -c Release --no-restore` **0 警告 0 错误**（`HeroesEquipmentMod.dll` `172,544 B`）、`validate.py` 与 `validate_fields.py`（3,859 组件 0 问题）全项 PASS（1,193 蓝图 / 1,768 本地化 / 47 图标 / 0 禁词）、`verify_package.py` 全项 PASS（`HeroesEquipmentMod-0.1.14i.zip` `18,692,196 B`，1,250 条目，SHA-256 `121A507051D78CF85978FCD13A6159DD6D0720C7FC336EFC0121A57024C6041F`）。

---

## [二期扩展] HeroesEquipmentExpansion 0.2.0（2026-12-06）

> **多阵营大扩展首版独立发布**：以独立 Mod 形态（`Id="HeroesEquipmentExpansion"`，全新 UUID5 命名空间 `heroes-equipment-expansion/...`）交付 **35 件新装备**（全库合并达 **86 件**）、**5 大新套装（12 个可见套装 Feature）**、独立至尊圣物《亚莎之泪》与 **3 件跨 Mod 死灵泛用替补**；与一期 `0.1.14h` 零 GUID / 本地化冲突共存，支持 UMM 任意加载顺序与自动跨 Mod 联动。

### 一、新增装备、槽位与商店体系
- **补齐全部新槽位底座**：原生支持眼部（`BlueprintItemEquipmentGlasses` × 4）、快捷栏圣物（`BlueprintItemEquipmentUsable` × 8，对标原版《阿罗登的盾牌碎片》规格）、盾牌（`BlueprintItemShield` + 独立 `m_ArmorComponent` × 2）、复合长弓（`CompositeLongbow` × 1）及衬衫槽法袍（`Shirt`）。
- **5 大流派新套装 + 独立至尊圣物 + 3 件跨 Mod 死灵替补**：
  - **魔导师与先知套装（6 件 + 一期 12 把法杖共鸣，2/4/6 件档）**：《水晶目镜》《先知便鞋》《大法师护手》《大法师法典》《至高魔导师王冠》《萨-伊苏斯法袍（衬衫槽）》，其中《大法师法典》配备宗师权杖同款开关（全 1–10 环强效 + 极效 + 无视法抗 + `PrimalMagicEssence` 无视魔法免疫）、1–10 环免升环瞬发开关与迅捷主动「魔力回溯」。
  - **圣堂守护与天使联盟套装（6 件 + 过渡盾 + 一期圣光兵器共鸣，2/4/6 件档）**：《勇气徽章》《雄狮盾》《守护者头盔》《艾尔拉思披风》《天界壁垒》《守护者胸甲》《太阳十字》。
  - **军阀战神套装（6 件 + 一期近战兵器共鸣，2/4 件档）**：《美洲豹护符》《军团战旗》《克拉格·哈克之盔》《原始狂怒腰链》《独眼巨人护手》《复仇者护腕》。
  - **暗影猎手套装（6 件 + 一期黑暗斗篷与刺客兵器共鸣，2/4 件档）**：《毒液瓶》《刺客手套》《刺客战靴》《刺客面具》《独角兽角弓》《迅捷之戒》。
  - **龙之祝福套装（5 件 + 一期龙系兵器共鸣，2/4 件档）**：《龙眼坠饰》《龙鳞甲》《水龙披风》《元素龙戒》《雷霆圣杯》。
  - **独立全阵营至尊圣物**：《亚莎之泪》（独立出套装，回归全阵营通用圣物定位）。
  - **跨 Mod 死灵补强与扩展眼部**：《亡龙颅骨》《图德哈娜之灰》《假面面具》（均带 `UniversalNecroWildcard`，自动跨 Mod 替补一期三大死灵套装并严格遵守单角色 `+1` 上限）及近战/狂暴眼部《疯子面具》。
- **第 1–4 章全道途安全商店（第 5 章 0 件、绝不挂血肉市场奴隶商）**：`C1Jorum`（1）、`C2Scroll`（2）、`C2Wilcer`（5）、`C3Arsinoe`（6）、`C3Exotic`（6）、`C4Innkeeper` 邪恶之梦旅店老板（8）、`C4Storyteller` 第 4 章说书人（7），合计 35 件。
- **35 张 H6 原画精修图标**：全部基于 H6 正式高清原图去底与 2×2 AI 精修纯白底 + 1px 反混合处理，严格统一为 `128×128` 8-bit RGBA 透明底 PNG（0 占位图、0 紫/棕圆盘残留）。

### 二、运行时引擎与跨 Mod 协同
- **泛用表驱动套装与跨 Mod 协同（`Driver.cs`）**：扫描 `UnitBody` 全 20 槽位（含 `SecondaryHand.MaybeShield`、`Glasses`、`QuickSlots[0..4]`）；通过延迟重试机制（支持二期先于一期加载的 UMM 字母序场景）与 Harmony 钩子 `TryConnectPhase1` 在一期 `HeroesEquipmentMod.Driver.EvaluateSets` 期间安全注入死灵替补虚拟项并在 `Finalizer` 清除，杜绝双 Mod 反复删加冲突。
- **0 自定义持久化 Delegate 架构（`EquipmentMechanics.cs` / `AshesAndMagister.cs` / `EquipmentResourcePatches.cs` / `MetamagicPatches.cs`）**：全部 8 大轻量运行时机制均由 EventBus 与 Harmony 运行期挂载，绝不向存档写入自定义 `UnitFactComponentDelegate`；包含重放本机 `Assembly-CSharp.dll` 244 条 IL 实测验证栈平衡的 `DamageCommitPatch` 致死锁血/救援 Transpiler。

### 三、发布前二进制深度终审与 18 项闭环修复（13 P1 + 5 P2）
- **法典与资源防刷（P1-01 / P1-02）**：将《大法师法典》宗师模式的破法抗/破魔法免疫严格绑定至逐次合格施法资格与次数扣费，耗尽即失效；新增 `EquipmentResourcePatches.cs` 与资源配置校正，彻底根治卸装重穿刷满 12 项限次装备资源。
- **蓝图枚举与组件实效修复（P1-03 / P1-04 / P1-09 / P1-12 / P1-13）**：
  - 修正《毒液瓶》蚀骨之毒蓝图非法枚举 `BuffRank`，改为按真实叠层数计算 AC `-2/-4/-6/-8/-10` 与强韧/反射 `-1~-5`；
  - 补齐《元素龙戒》四系法术每骰 `+2` 附伤生效条件；
  - 修正《刺客战靴》反射闪避为基于穿戴前状态的单分支判定，避免自发自升精通反射闪避；
  - 修正《独眼巨人护手》武器训练完整提供 `+2`，并为《原始狂怒腰链》「狂战血涌」补齐无原生狂暴/血怒职业限制；
  - 修正《天界壁垒》对邪恶偏斜 AC 有效叠至 `+6`、《守护者胸甲》接入秘银判定与最大敏捷校准、《龙鳞甲》物品级护甲熟练豁免（法师等无轻甲熟练职业可正常穿戴）。
- **战斗与施法机制精度加固（P1-05 / P1-06 / P1-07 / P1-08 / P1-10 / P1-11）**：
  - 新增 `AshesAndMagister.cs`：将《图德哈娜之灰》每轮 `8d6` 负能量伤接入即时制与回合制通用按轮驱动，破隐蔽与镜像改为按目标身上光环判定，被动按实际施加控制/击杀触发；同步修正《至高魔导师王冠》持续时间按真实 `CL+4` 计算（不误拉固定时长 Buff）及魔导师 4 件套在实际施法事件记录每战首个 ≥6 环法术；
  - 《独角兽角弓》实装带防递归守卫的每轮真追加箭矢射击；《美洲豹护符》移除常驻 `BuffExtraAttack`，仅保留冲锋追加攻击；
  - 为《先知便鞋》接通 `cast_no_interrupt` 施法免借机处理器；
  - 修正圣堂 6 件套全队救援解除对持有者 `IsConscious` 过度限制并消费 `heal_dice/heal_flat`，覆盖满血被秒与倒地补刀两种场景；
  - 暗影套去重先攻重掷（保留单次两骰取高）、偷袭骰改为突破半角色等级上限的有效加值来源、隔离隐蔽无视来源避免与独角兽角弓互相覆盖。
- **边界与健壮性收口（P2-01 ~ P2-05）**：去除《雷霆龙息》《冥龙吐息》每目标双豁免并校验亡龙哀啸击杀的死灵学派来源；补齐两面盾精金规则；消费配置化阈值字段并取消《复仇者护腕》对敌方借机命中的额外排除；加固 `Registrar.cs`、`Icons.cs` 与 `Driver.cs` 的失败重试边界。
- **终验门禁全绿**：`dotnet build -c Release --no-restore` **0 警告 0 错误**（`HeroesEquipmentExpansion.dll` `133,120 B`）、`validate.py` **37/37 PASS**（183 蓝图 / 345 本地化 / 35 图标 / 跨 Mod 0 冲突 / 0 禁词）、`verify_package.py` **25/25 PASS**（`HeroesEquipmentExpansion-0.2.0.zip` `1,032,917 B`，226 条目，SHA-256 `AAB5A02233D5B112D4DBC8036044706FA33697E2E78E26C6A1CCCF6E6EC9538D`）。

---

## [一期主 Mod] HeroesEquipmentMod 0.1.14h（2026-12-06）

> 本版为外观与图标微调小版本（零数值变动，仅变更 2 份斗篷蓝图与 1 张图标，100% 兼容 `0.1.13m`～`0.1.14g` 存档）。

- **《桑德罗的斗篷》专属图标与 3D 披风模型上线**：
  - 导入专属 `128×128` 8-bit RGBA 透明底兜帽亡灵王斗篷图标至 `data/icons/cloak-of-sandro.png` 并登记入 `data/icons/manifest.json`（定制图标由 46 张增至 **47 张**）；
  - 将 3D 模型 `m_EquipmentEntity` 替换为原版 D1 样式（`KEE_CapeDemonicCultistCasterDeskari`，`!bp_b1a58056f1fd4ffb8249a61cac9dbb71`）。
- **《尸巫斗篷》3D 披风模型更新**：
  - 将 3D 模型 `m_EquipmentEntity` 替换为原版 D3 样式（`KEE_CapeDemonicCultistCaster_Colored`，`!bp_e1aca21e1207461195f4f6e7f9d5f413`，`ramp: 0`）。
- **生成器修复与门禁同步**：
  - 修正 `tools/gen/emit.py` 将 `ee`/`ramp` 字段应用逻辑移出 `WEARABLE_KINDS` 限制，使其支持 `kind == "equipment"` 的静态装备；
  - 同步 `validate.py`、`package.py`、`verify_package.py` 定制图标门禁至 47 张；全项校验 PASS，产出 `HeroesEquipmentMod-0.1.14h.zip`（`18,694,507 B`）。

---

## [一期主 Mod] HeroesEquipmentMod 0.1.14g（2026-12-06）

> 本版为纯中文文本润色小版本（**1,191 个 `.jbp` 字节级 0 差异**，`manifest.json` 与 `vendors.json` 0 差异，100% 兼容 `0.1.13m`～`0.1.14f` 存档）。

- **全 15 件静态死灵防具/饰品与 3 组死灵套装文案精修**：
  - 在 `tools/gen/text.py` 新增 `static_polished_body()` 与 `_SET_SUMMARY_POLISHED`，按 PF1e 官中文风统一重润色鬼王斗篷 5 件、大巫妖 6 件、诅咒铠甲 3 件、黑暗斗篷 1 件及关联光环、套装摘要与 3 个装备超魔开关描述，消除机械排比句式；
  - 精准更新 `data/localization.json` 共 61 条文本；顺手修复《影钢护甲》描述中的一处 `0%%` 转义残留。
- **验证通过**：`dotnet build -c Release --no-restore` 0 警告 0 错误，`validate.py` 与 `verify_package.py` 全项 PASS，产出 `HeroesEquipmentMod-0.1.14g.zip`。

---

## 0.1.14f（2026-12-03）

> 本版新增老存档孤立/重复装备主动能力自动清扫机制（零蓝图变更、100% 兼容 `0.1.13m`～`0.1.14e` 存档），在读档、切图或换装时自动清理旧版本遗留在角色身上的无宿主重复技能图标。

- **旧版本遗留孤立/重复装备主动能力自动清扫（`Driver.cs`）**：
  - 修复从早期版本延续的老存档在重新装备同类装备（如《龙骨法杖》III 阶「召唤掠劫亡龙」）后，技能栏「属性」弹窗并排出现两个相同图标的问题；
  - `Driver.SweepOrphanModAbilities()` 在每次单位同步时校验 `unit.Facts` 中属于本 Mod 且处于激活态的 `Ability` / `ActivatableAbility`，凡未挂靠在当前任何活跃 `AddFactsData.AppliedFacts`（亦非 `Driver` 自身直管）的孤立/重复实例自动移除，同时保留游戏为快捷栏占位的 `TemporarilyDisabled` 灰色槽位。

## 0.1.14e（2026-12-03）

> 本版紧急修复第一章防御者之心酒馆老板商店（`C1Barkeep`）打不开的致命 Bug，保持全部蓝图 GUID 不变（与 `0.1.13m`～`0.1.14d` 存档 100% 兼容）。

- **修复第一章酒馆老板商店（`C1Barkeep`）打开报错/打不开的致命 Bug**：
  - **根因**：全库 51 件装备中，唯独摆放在第一章酒馆老板商店的《桑德罗的斗篷》（`cloak-of-sandro`，`BlueprintItemEquipmentShoulders`）在 `emit.py` 中的 `kind == "equipment"` 未列入可穿戴附魔分支，导致其附魔蓝图 `cloak-of-sandro_Enchant_T1`（`29024ee53ca757f9a1e7e909e06ac3ec`）被错生成为 `BlueprintWeaponEnchantment` 而非 `BlueprintEquipmentEnchantment`；打开酒馆老板商店实例化商品时，`BlueprintEquipmentEnchantmentReference.Get()` 对武器附魔返回 `null`，传入 `ItemEntity.ApplyEnchantments()` 触发 `NullReferenceException` 直接中断开店流程。
  - **修复**：修正 `tools/gen/emit.py` 附魔模板分派逻辑（保留原 GUID 不变），将 `cloak-of-sandro_Enchant_T1` 重新生成为正确的 `BlueprintEquipmentEnchantment`。
- **商店货包元数据规范化（`Registrar.cs`）**：
  - `Registrar.MakePack` 为动态注入的每个 `LootItemsPackFixed` 补齐唯一 `name` 与 `OwnerBlueprint`，与原版货表结构保持完全一致。
- **离线校验新增永久门禁（`tools/validate.py`）**：
  - 新增全量 51 件装备的「物品蓝图类型 × 附魔蓝图类型」严格匹配校验，彻底杜绝同类附魔类型错配再次引入。

## 0.1.14d（2026-12-03）

> 本版为纯运行时与加载性能优化小版本，**不修改任何蓝图、GUID 或装备数值/效果**（与 `0.1.13m`～`0.1.14c` 100% 存档无缝兼容），重点消除大场面战斗热路径 CPU/GC 开销与长时间游玩切图/读档内存累积。

- **战斗事件总线 O(1) 单位级机制缓存与全队光环短路索引（`EquipmentMechanics.cs`）**：
  - 为玩家阵营单位建立 `UnitMechCache`（通过单遍遍历 `Facts` 匹配 `MechanicsByFeatureGuid` 一次建表，装备/切武器/升级瞬间标脏刷新），将原先每次攻击/受击/伤害/AC/豁免中反复执行的 `O(机制数 × Facts数)` 遍历与 `new List<MechanicDef>()` 全部降为 **O(1) 零分配查表**；
  - 敌方及中立单位在单向攻击者入口直接短路跳过，彻底消除敌方大群互殴/群攻时的无效遍历；
  - 建立 `PartyAuraIndex` 全队聚合索引，当全队未装备对应装备时直接 O(1) 跳过《复仇之刃》《挽歌》《天界法杖》的 32 尺 `GameHelper.GetTargetsAround` 空间碰撞扫描，以及《哨骨剑》《混沌之刃》《召唤光环》《亡灵王》等全队/全场景轮询；
  - 消除伤害与命中热路径中的 `LINQ`（`.Any` / `.Where` / `.Sum` / `.FirstOrDefault`）与局部函数闭包堆分配，修复 `AllPerCombatResourceGuids` 与 `AllCooldownBuffGuids` 预缓存复用。
- **`MechanicDef` 参数加载期预解析（`ModData.cs`）**：
  - 在 `ModData.Load()` 阶段将全部机制参数（`int / float / bool / string / BlueprintGuid / DamageEnergyType / SpellSchool`）一次性预解析进只读字典与字段，彻底消除战斗热路径中的 `JObject` 索引拆箱、`Guid.TryParse` 与 `Enum.TryParse`。
- **切图 / 读档防内存泄漏与批处理同步（`Driver.cs` / `EquipmentMechanics.cs`）**：
  - `Driver.OnAreaBeginUnloading()` 调用 `EquipmentMechanics.OnAreaUnload()` 清空场景级瞬态字典，并在 `SyncPartyWide()` 自动裁剪已销毁单位的僵尸引用（同时保留同存档切图的每日次数状态），防止长局与反复 S/L 导致旧单位/规则对象滞留堆内存；
  - 将 `SyncAllFriendlySummons` / `SyncAllFriendlyUndeadUnits` / `SyncCleansingAuraSr` 从每队友循环内挪至循环外统一批处理（全队 8 人换装从 8 次全场景扫描降为最多 1 次，无对应光环时 0 次），顺手补全《净化灵光》脱装/离距后的法抗回收；
  - `SweepLegacyStubFacts` 改为单遍扫描 + `HashSet<BlueprintGuid>` O(1) 查表（不再逐个反查 117 个旧存根蓝图）；复用 `_seenSlugsBuffer` 并缓存附魔蓝图。
- **商店加载、背包判定与法术栏高频钩子优化（`Registrar.cs` / `ShadowsteelArmorPatch.cs` / `StaffMetamagic.cs`）**：
  - `Registrar.InjectVendors` 改为按商店分组批量追加并缓存反射 `FieldInfo`，消除逐件拷贝数组开销；
  - `ShadowsteelArmorPatch` 预解析 20 个合书法书 `BlueprintGuid` 并静态缓存巫妖职业与合书特性蓝图，消除背包刷新时的字符串分配；
  - `StaffMetamagic` 缓存法杖超魔类型与资源引用，消除法术栏悬停/刷新时重复 `GetComponent<ActivatableAbilityResourceLogic>()`。

## 0.1.14c（2026-12-03）

> 本版依据实机战斗日志与模型实测反馈，精准修正《海盗王之宝剑》刀刃朝向、补强 17 把王朝近战命中与破甲启动、为 15 把王朝法杖新增带延迟反噬的「亚山秘能过载」10 轮团队光环，并为《天使联盟》新增一天一次的「守护炉台」（完全兼容 `0.1.13m`～`0.1.14b` 存档）。

- **海盗王之宝剑（`Sword_of_the_pirate_king`）刀刃方向精准修正**：
  - 经 3D 顶点坐标实测，该模型网格弧度指向 `-Z`（与其它弯刀反 `180°`）；仅在 `AssetBundles/weapon-transforms.json` 为 `Sword_of_the_pirate_king` 单独配置 `euler: [0, 180, 0]`，将副手刃口从 12 点翻回 6 点（主手同步归正），不影响任何其它武器。
- **17 把王朝近战全面补命中与破甲启动**：
  - 全部 17 把王朝近战武器增强档位统一前移至 **`+2 / +3 / +4 / +5 / +6`**（I–V 阶）；
  - 按阶补充常驻可叠加 **无类型攻击加值（AB）`+1 / +3 / +4 / +6`**（II–V 阶）与 **力量/敏捷洞察加值 `+2 / +3 / +4`**（III–V 阶）；
  - 新增 III–V 阶 **「兵刃破势」**：近战攻击即便未命中，余威也会令目标防御等级降低 **`-2 / -3 / -4`（持续 2 轮）**，打破高难高 AC 首刀摸不到就全程哑火的问题。
- **15 把王朝法杖新增「亚山秘能过载」团队爆发光环 + 延迟反噬机制（III–V 阶）**：
  - 全王朝法杖共用 **`1 次/休息`** 独立充能池（防切换法杖刷爆发），**迅捷动作**展开固定持续 **5 分钟的 30 尺团队爆发光环**（同步根治了 `apply_buff_action` 在 `DiceType=Zero` 下误将时长填入 `DiceCountValue` 导致变 0/1 轮的底层 Bug）；
  - 增益期间 30 尺内全队友军获得：III 阶攻击 `+3` / 全 DC `+3` / 全 CL `+2` / 法穿 `+20` / 全六维 `+4`；IV 阶 `+4/+4/+3/+25/+4`；V 阶 `+5/+5/+4/+30/+6`（无类型可叠加）；
  - **严格延迟反噬（只要享受过此光环的友军都会记账，光环 5 分钟消失后统一结算，防中途走位逃避）**：III 阶结束后陷入 10 分钟「力竭」+ 2 个临时负向等级（10 分钟）；IV 阶减轻为仅 5 分钟「疲劳」；V 阶完全驾驭零反噬。
- **《天使联盟》新增「守护炉台」（1 次/休息）**：
  - 克隆原版社群领域「守护炉台」结界（30 尺半径、持续 10 分钟、标准动作、保留原版圣光结界特效），不依赖感知属性，I–V 阶分别赋予区域内全体友军 **`+4 / +5 / +6 / +8 / +10` 表现攻击加值与抗力全豁免**（与《天使联盟》和《天界壁垒灵光》的崇圣加值完全叠加）。
- **日志细节顺手优化**：静态圣物特征名称去除多余的 `（I 阶）` 后缀（如战斗日志中直接显示 `天界法杖`）。

## 0.1.14b（2026-12-03）

> 本版专门修复从 `0.1.13m` 热升级至 `0.1.14 / 0.1.14a` 时读取已有存档报 `JsonSerializationException: Failed to load blueprint by guid ...` 的问题。

- **老存档零副作用兼容存根（117 个历史子蓝图 GUID 补齐）**：
  - 针对 `0.1.14` 重构期间退役的 117 个 `0.1.13m` 子蓝图（含 `angelic-alliance_AuraEffect_1/2`、旧版共享充能池资源、旧版主动克隆、旧版 `dwarven-crossbow_WeaponType` 等），生成 `tools/gen/legacy_013m_stubs.json` 并由 `emit.py` 自动输出零副作用兼容占位蓝图（`Legacy013m_*`，空 `Components`、Buff 全设 `HiddenInUi`、不挂在任何新物品上、不进商店），使老存档反序列化 100% 顺利通过。
- **读档首帧自动清扫残留旧状态（`ModData.cs` / `Driver.cs`）**：
  - 在 `manifest.json` 中记录 `legacy_stub_guids`，`Driver.Reconcile()` 对每个角色仅在首次对账时自动卸除身上可能残留的旧版 Buff、Feature、Ability 与 ActivatableAbility，随后零性能开销；存一次新档后即彻底洁净。

## 0.1.14a（2026-12-03）

> 本版为 `0.1.14` 独立验收后的平衡微调、高难边界修复与共鸣文案补全小版本（与 `0.1.14` 100% 存档兼容，GUID 零变化）。

- **《大巫妖套装》4 件套「噬魂污邪」伤害与护盾增强（方案一）**：
  - 施放死灵或咒法系攻击/控场法术时的附加污邪伤害由 `6d6 + CL` 升级为 **每施法者等级 `1d6` 点污邪伤害（无上限，按 `(Context, Target)` 去重不重复触发）**；
  - 同步触发的临时生命护盾由 `30 + 角色等级 × 2` 上调至 **`40 + 角色等级 × 3`**；
  - 同步更新 `LichSet_4pc_Feature` 蓝图参数（`dice_per_cl=1, temp_base=40, temp_per_lv=3`）与卡片简中/英文描述。
- **独立验收修复 2 处 C# 实战边界隐患（`EquipmentMechanics.cs`）**：
  - **大巫妖 4 件控场分支防误伤队友**：在 `RuleSavingThrow` 分支补齐 `caster.IsEnemy(target)` 敌我校验（与伤害分支对齐），避免施放敌我不分的死灵/咒法控场法术时将 `CL d6` 污邪伤炸到友军身上；
  - **大巫妖 6 件《屹立不倒》免死防不公平难度击穿**：原版 `RuleDealDamage` 会先按 `MinHPAfterDamage` 截断、再乘以难度倍率 `ApplyDifficultyModifiers`，在 `2.0x` 不公平难度下可能导致扣血瞬间击穿致死；现改为在 `RuleCalculateDamage` 确认致命时**当场提前挂载原生 `UnitHealthGuard` 护盾 Buff（立即启用 `Infallible` 锁血 1 HP）与每战冷却 Buff**，待 `RuleDealDamage` 结算后再执行 `100 HP` 治疗。
- **全 20 把带道途共鸣武器卡片文案补全与英文泄露修复（`tools/gen/text.py`）**：
  - 修复《狮鹫之剑》《恶狼之剑》末尾泄露内部 Buff 英文名（`AngelSwordEffectBuff` / `DemonRageBuff`）的问题，清晰写明 13 级且神话 6 阶后被动常驻「天堂之剑」/「恶魔狂怒」及联动效果（无需开启、不耗次数）；
  - 补齐《复仇之刃》此前漏写的共鸣实际效果（恶魔狂怒每日可用次数上限 `+2`）；
  - 将《湮灭法杖》共鸣描述改写为直观的“神话 6/8/10 阶原生道途资源上限分别提高 `+5/+6/+7`（覆盖七大道途）”；
  - 为其余 16 把主动共鸣武器与 2 条兼容共鸣统一补齐“独立自由动作主动、不消耗法术位、神话 6/8/10 阶每次休息可用 `3/4/5` 次”说明。
- **打包交付**：发布包 `HeroesEquipmentMod-0.1.14a.zip`（`18,491,367 B`），版本号同步至 `Info.json: 0.1.14a` / `.csproj: 0.1.14.1`，`validate.py`、`validate_fields.py`（`3,664` 组件 0 问题）、`dotnet build -c Release`（0 警告 0 错误）与 `verify_package.py` 全项通过。

## 0.1.14（2026-12-03）

> 本版为大型里程碑更新，合并交付**一期 37 件底层根治与全量重塑** + **二期死灵套装与散件 14 件**（总计 **51 件装备**、`1,042` 个蓝图、`1,718` 条中文条目、`46` 张 `128×128 RGBA` 定制图标）；一期 37 件既有 `slug` 与 `AssetId` 对照 `0.1.13m` 保持 **100% 零漂移**，旧存档可无缝升级，游戏运行期维持 100% 纯 C# + 原生 JSON 蓝图。

- **一期底层缺陷根治（T1–T5）与架构重构**：
  - **Buff 视觉与描述规范化（T1）**：内部载体 Buff 统一添加 `HiddenInUi`；拆离 10 个套壳原版《流血》的可见 Buff（摄魂再生、复仇怒火、深渊骨蚀）并配独立语义图标与中文描述；为《天使联盟》《天界法杖》灵光配不撞车图标并剔除越界武器长卡文案；为各超魔开关配置差异化原版权杖图标。
  - **主动技能纯净化（T2）**：清除全部主动名称中的武器名前缀；为《龙骨法杖》召唤掠劫亡龙（保留 `Supernatural`）及无豁免能力统一挂载 `HideDCFromTooltip`，消除界面虚假 `难度等级 11`。
  - **解决 `ModTagEx` 显示 `未知 Mod`（T3）**：新增 `ModTagExCompat.cs`，运行期零强依赖自动向 `ModTagEx.Main.GuidModDict` 登记本 Mod 全部蓝图 GUID，卡片左上角稳定显示 `英雄无敌装备 Mod`。
  - **矮人弩底材修复与自动门禁升级（T4）**：修复 `#35 矮人弩` 的 `m_Type` 正确指向原版 `HeavyCrossbow`（保留 `2d10` 重型伤害骰），确保重弩专攻/快装/精准正常生效；扩充 `validate.py` / `verify_package.py` 自动化门禁（含单 Feature DC 去重、禁区描述符与禁词扫描、图标 RGBA、GUID 零漂移、影钢方案三与套装特征校验）。
  - **原生组件优先与运行期重整（T5）**：重构 `EquipmentMechanics.cs` 统一 EventBus 调度，全面淘汰旧版 15% 通用 `ModifyD20` 双骰、`prepared/fixed` 双分支与早期阶位 Buff 链，优先使用原生 `AddSpellsPerDay`、`MetamagicRodMechanics`、`IncreaseSpellDescriptorCasterLevel`。
- **一期 37 件装备强度重塑与外观/特效升级**：
  - 按 `v5.xlsx` 冻结参数全面重塑 17 把王朝近战、15 把王朝法杖与 5 件静态圣物；
  - **`#19 水晶玫瑰法杖`**：所有阶位感知/魅力/体质加值统一改为 `Insight`（洞察加值），避开腰带头冠增强与污邪冲突；
  - **全线输出/控场法杖法穿普调 `+2`**：`#20 雷鸣` III–V 阶 `+6/+7/+8`、`#22 潮汐` `+7/+8/+9`、`#24 冥界` `+8/+9/+10`（双骰取高），同类法杖 `#21/#23/#25/#26/#28/#30/#31/#32` 同步上调；
  - **`#26 灵魂掠夺法杖` 重构**：由单走惑控重构为「死灵 + 幻术/惑控」双学派灵魂收割法杖（含 `MindAffecting` DC、灵魂震撼降敌全豁免与 AC、灵魂回响返法位与 V 阶宗师超魔），并纳入一期死灵兵器万能计件池；
  - **`#27 龙骨法杖` 重构**：由召唤主轴重构为「咒法 + 死灵」双学派高 CL/DC 核心杖（召唤光环退为边角料附赠），道途共鸣改为巫妖为主、兼容金龙本体吐息，移除“金龙召亡灵龙”违和设定；
  - **`#33 泰坦三叉戟`**：加挂原版 `Shock2d6` 附魔（`b1de8528121b80844bd7cf09d9e1cf00`），自带原版闪电缠绕武器特效与 2d6 雷伤；
  - **`#34 桑德罗的斗篷`**：原生三重 `AddSpellsPerDay` 提供 `3/2/1` 全环阶梯法术位，作为《鬼王斗篷套装》母件；
  - **`#37 天界法杖`**：替换原朴素木棍模型为原版 **S08 魅影圣翼杖**（`b7d841855b0c7e84abcc317644abdb4b`，5,330 顶点，1:1 原生尺寸不进 `ModelMap`）；
  - **其余核心强化**：`#30 湮灭法杖` III–V 阶升级高等解除（特征加值 `+6/+8/+10`，独立高驱池 + V 阶裂解共用池，七道途共鸣资源上限 `+5/+6/+7`）；`#17 复仇之刃` 重做 EventBus 战友印记与复仇怒火；`#11 摄魂者` 击杀快疗升至 8；`#13 惠索朋之剑` V 阶流血升至 `5d6`；`#28 萨-艾格里忒` IV/V 阶直接引用原生九环 `HeroicInvocation`。
- **新增二期死灵套装与散件 14 件（N01–N14）及三大套装系统**：
  - 全部 14 件配备 V4 精修 `128×128 RGBA` 透明图标，外观采用原版 1:1 防具换色（M1）+ 轻粒子点缀（M4），基础面板全面对标或超越 DLC《无瑕》散搭且槽位零冲突；
  - 依据 `Wotr-AofS` 与原版蓝图实测（巫妖 24/28 专属神话法术无描述符），彻底淘汰空转描述符，重构为 **全法术通用 DC + 死灵/咒法/幻术/变化/塑能/惑控多学派无冲突叠加 DC**（通过 `UntypedStackable` / `Profane` / `Insight` 错开叠加；仅鬼王线保留高价值 `MindAffecting=16`）；
  - **《大巫妖套装》（6 件，零槽位冲突）**：N01《尸巫斗篷》（披风）、N02《临终祈祷圣契》（**锁定 `Belt` 腰带主槽**，单件补齐力/敏/体全 `+8` 增强，不占药水快捷格）、N03《僵尸靴》（靴）、N04《命令砂漏》（项链）、N05《死灵法师十字褡》（布甲法袍）、N06《无悔之戒》（戒指）；2/4/6 件解锁「墓园威权」、「噬魂污邪」与「半巫妖真身（《屹立不倒》免死）」；
  - **《鬼王斗篷套装》（母件 #34 + 4 饰品 + 一期 5 兵器弹性 10 选 4）**：N07《巫术护符》（项链）、N08《黑暗之心》（`Shirt` 内衬位）、N09《鲜血围巾》（`Wrist` 护腕位）、N10《骷髅头戒指》（戒指，兼任泛用死灵替补）；2 件补满 #34 至 `+7` 抗力与免吸取并赋死灵/心智 DC，3 件追加全 1–10 环 `+1` 法位升格至 **4/3/2**，4 件强化全队不死并自动唤醒强化掠劫亡龙；
  - **《诅咒铠甲》（3 重装防具 + 死灵兵器 4 件枢纽）**：N11《白骨肩甲》（`Gloves` 护手位免撞披风）、N12《蜘蛛头盔》（头盔，+8 精神增强 + 60 尺盲视 + 心智/毒/麻免）、N13《影钢护甲》（`Heavy` 重甲）；2/3 件提供高生存与 30 尺原生「迟缓+虚弱+诅咒+厄运」四合一减益灵光；4 件按主手优先零帧分化「魔杖共鸣」与「冥刃共鸣」；
  - **独立散件 N14《黑暗斗篷》**：潜行刺客毕业披风（+7 抗力、灵巧/诡计/隐匿 +10、偷袭 +3d6、25% 暗影隐蔽、隐蔽/首轮击打措手不及 AC），并兼任全死灵泛用替补；
  - **`N13 影钢护甲` 双方案穿戴与双 `0%` 奥败**：保留 `FullplateType` 重甲身份 + `AdvanceArmorStats(-35/+8/+6)` 实现卡牌与实战双 `0%` 奥败；默认启用主方案三（`ShadowsteelArmorPatch.cs` 拦截 `ItemEntityArmor.CanBeEquippedInternal`，放行重甲熟练者、巫妖道途与可合书奥法职业并严格保留龙类禁穿），内置纯蓝图兜底方案二（`IgnoreArmorGroupComponent`）一键开关；
  - **驱动扩展与跨期兵器池（`Driver.cs`）**：快照与对账扩展至 `UnitBody` 全 14 槽位并解除静态物品漏计；一期 5 件死灵兵器（`#11 摄魂者`、`#24 冥界手杖`、`#25 桑德罗法杖`、`#26 灵魂掠夺法杖`、`#27 龙骨法杖`）挂载 `NecroWeaponToken` 计件封顶 `+1`，泛用替补（N10/N14）封顶 `+1` 且不可从 `0→1` 激活；
  - **商店分布（5 / 12 / 16 / 18 = 51）**：序章 `PrologueVendor` 5；第一章 `C1Barkeep` 6 / `C1Jorum` 6；第二章 `C2Wilcer` 7 / `C2Scroll` 9；第三章 `C3Arsinoe` 9 / `C3Exotic` 9。

## 0.1.13m（2026-11-28）

- **9 把法杖施法词条与精神属性重整**：
  - **潮汐法杖（`staff-of-the-tides`）**：移除 II–V 阶近战「寒霜」与「古霜爆」武器附魔；新增寒冷描述符施法者等级 `+1/+2/+2/+3`（II–V 阶）与通用法术穿透 `+2/+3`（IV–V 阶），保留寒冷 DC `+1/+2/+3/+3/+4`、寒冷每骰 `+1/+2`、寒冷抗性 `20/40`、主动法术与灵使共鸣。
  - **鄂加斯的意愿（`will-of-urgash`）**：移除 III–V 阶近战「炽焰」与「焰爆」武器附魔；新增通用法术穿透 `+2/+3/+4`（III–V 阶），保留火焰 CL `+1/+2/+3/+3/+4`、火焰 DC `+1/+2/+2`、火焰每骰 `+1/+2`、主动法术与恶魔共鸣。
  - **6 把精神属性法杖扩展为智/感/魅同步加值**（保持各自原有加值类型、峰值 `+6` 及其他词条不变）：桑德罗法杖（无类型，III–V 阶 `+2/+4/+6`）、悲歌法杖与水晶玫瑰法杖（洞察，I–II 阶 `+2` / III–IV 阶 `+4` / V 阶 `+6`）、龙骨法杖与萨-艾格里忒法杖（洞察，II–III 阶 `+2` / IV 阶 `+4` / V 阶 `+6`）、无名法杖（洞察，V 阶 `+6`）。
  - **亚莎八蛇杖（`staff-of-ashas-eightfold`）**：IV 阶智/感/魅洞察加值由 `+2` 提高至 `+4`，V 阶由 `+4` 提高至 `+8`，其余词条不变。
- **全库文本同步与缺字全角标点清理**：
  - 同步更新上述 9 把法杖的全部物品描述、阶位描述与附魔描述，保持卡片文案与蓝图数值一致。
  - 全库清理 3 个游戏简中字库缺字的全角标点：`／` → `/`、`－` → `-`（含 `萨-艾格里忒法杖`）、`～` → `–`（如灵魂掠夺法杖 `1–4 环`、`5–7 环`、`8–10 环`、`1–7 环`）。
- 保持 `HeroesEquipmentMod.dll`（88,064 B）与 0.1.13l 一致，保留弯刀副手滚转与矮人弩修复。

## 0.1.13l（2026-11-28）

- 按实测反转弯刀副手滚转。原来的 +90° 从 3 点转向 12 点，改为 −90°，目标为 6 点。

## 0.1.13k（2026-11-28）

- 本 Mod 的弯刀按持握槽位校正刃口。主手绕刀身轴转 180°，副手转 90°，收起时恢复模型原朝向。
- 加载时先注册自定义武器类型。矮人弩在初始化时可从自己的武器类型继承原版重弩模型和动作。

## 0.1.13j（2026-11-26，基于 0.1.13i 模型基线合并）

> 本版为文本全量润色、机制修复、未实装词条补全与 0.1.13i 龙骨法杖模型基线合流版本（由本次会话主控 + 执行器工作流完成并离线全检通过）。

- **模型资产合流（0.1.13i → 0.1.13j）**：
  - 将 `0.1.13i-DragonboneTrial` 的 `AssetBundles/HeroesWeapons_content`（17,781,166 B）与 `AssetBundles/weapon-transforms.json`（含 `DragonboneStaff` 长度 `2.28` 及 `LivingArtifact_AngelicAlliance` `euler [0,90,0]`）合入主目录并随包发布。
- **文本全量润色与官方图鉴小传补全（合并写入 `data/localization.json`，1,204 条）**：
  - 统一 37 件装备卡片文本：`enchantTN.desc` 全部改写为当前阶完整累计效果；充能口径统一为「每次休息可用 X 次」；准确标注 10 件装备的双主动共用充能池与雷鸣法杖的独立充能池；修正 4 件非自由动作共鸣装备（狮鹫之剑、恶狼之剑、复仇之刃、湮灭法杖）的共鸣描述，使其与蓝图实装一致。
  - 汉化全部 56 条含英文 ID 的主动/共鸣按钮名，并修正冥界手杖「衰弱射线」误作「力竭射线」的按钮名。
  - 依据六代官方 `staff-lore.json` 中英原文（并修正官中版恶狼之剑错贴狮鹫之剑、海盗王宝剑误译「落锤城的血匠」等硬伤）精编补全全部 21 条原空白的近战与斗篷 `.flavor` 小传（现代纯书面亚山编年史体），实现 37/37 全覆盖。
- **天使联盟（`angelic-alliance`）重做与增强**：
  - 保持纯异种武器（穿甲剑 18–20 暴击底子）定位，移除原 T1 死循环的无效 `AddProficiencies(Estoc)`。
  - 全阶（I–V 阶）恢复并升级 10 尺内至多 2 敌波及为**神圣伤害**，成长为 `1d6 / 1d6 / 2d6 / 2d6 / 3d6`。
  - 新增致敬三代的常驻 30 尺友军战意灵光（原生 `AuraFeatureComponent` 链路，6 份蓝图）：范围内友军（含持用者）攻击检定与所有豁免检定获得 `+1`（I–III 阶）／`+2`（IV–V 阶）士气加值。
- **海盗王之宝剑（`sword-of-the-pirate-king`）加速术修复**：
  - 修复原 T3/T4/T5 加速术蓝图误克隆废弃 `Buffs/Haste.jbp`（`ShadowDeleted BlueprintBuff`）的 Bug，改为克隆原版三环法术 `Spells/Level3/Haste.jbp`（固定 CL 12，标准动作近距 30 尺友军，3 次/休息），并同步修正 `manifest.json` 的 `spell_guids` 及 `tools/gen/emit.py` 选供体逻辑。
- **全量修复五阶武器升阶丢失低阶词条与 Bug**：
  - 补全 14 把近战武器在 T2–T5 丢失的 T1 常驻属性/抗性、`束缚之刃` / `马拉苏阿切肉刀` 的 T1 横扫、`铁羽宝剑` T4/T5 强韧豁免 `+1`、`马拉苏阿切肉刀` T2/T3 重击倍率 `+1`。
  - 补全 T4/T5 丢失的 T3 主动法术与资源池：`束缚之刃` T4（召唤怪物 V）、`阿拉克尼宝剑` T4/T5（蛛网术）、`麒麟软剑` T4/T5（次元门）、`炎龙火舌` T4/T5（火球术）；按用户要求保留 `炎龙火舌` V 阶 `4d6+6d6` 双首击火焰触发作为良性彩蛋。
  - 修复 `平衡利刃` V 阶 `OnlyNatural20: true` 导致相对 IV 阶倒退的 Bug，改为任意确认重击可解除至多 2 项敌方效果。
  - 从全部 15 把五阶法杖的 `Feature_T5` 移除 15% 攻击重骰（`ModifyD20`），仅保留于 17 把五阶近战武器。
- **补全遗留机制与解封百宝袋评分**：
  - **桑德罗的斗篷（`cloak-of-sandro`）**：由单一惑控 DC +2 改为**心智描述符法术 DC +2**（`IncreaseSpellDescriptorDC(16)`）、**心智描述符法术穿透 +3**（新增 `SandroCloakBonuses.cs` 钩住 `RuleSpellResistanceCheck`）、以及原生亡灵血承奥秘 **`UndeadMindAffection`**（心智法术可影响原本免疫心智的不死生物）。
  - **天界法杖（`staff-of-heaven`）**：实装常驻 30 尺友军灵光（`AuraFeatureComponent` 链路，3 份蓝图），范围内友军 AC 与所有豁免 `+3` 崇圣加值。
  - **狮鹫之剑（IV/V 阶）**：补齐借机攻击命中额外造成 `2d6` 挥砍伤害触发器。
  - **束缚之刃 / 麒麟软剑（IV/V 阶）**：在原冲锋增伤触发器之外补齐对应借机攻击命中触发器，与卡片描述完全一致。
  - **湮灭法杖（V 阶）**：保持 TTT「法师裂解术」敌我通吃设计（固定 CL 35 / 装备压制 DC 38）。
  - **解封 `SCORE_TODO`**：解除 5 件装备（雷鸣法杖 120、亚莎八蛇杖 120、灵魂掠夺法杖 110、天界法杖 110、桑德罗的斗篷 100）的百宝袋附魔分压档。
- **独立对抗式代码与蓝图审计专项修复（Gemini 4 Hydrogen XHigh 复审检出）**：
  - **全库组件唯一 `name` 补齐（Blocker 级修复）**：修复全库 254 份蓝图存在多个无 `"name"` 运行时组件导致 `EntityFact.Setup` 跳过 `AddUnitFeatureEquipment` 的致命隐患，现全库 737 份 `.jbp` 100% 具备唯一非空组件名。
  - **全库 15 处无效枚举清零（Blocker 级修复）**：
    - `狮鹫之剑` T3–T5：`AddConditionImmunity("Fear")` 误退化为致盲免疫 → 改用原生 `BuffDescriptorImmunity(32)` + `SpellImmunityToSpellDescriptor(32)` 真恐惧免疫；
    - `束缚之刃` T5、`混沌利刃` T5、`暗影斧头`、`摄魂者` T5：`DamageEnergyType` 无 `"Force"` 误退化为火焰伤害 → 改用 `DamageType.Type = "Force"` 真力场伤害；
    - `摄魂者` T2–T5：`"Negative"` → 合法枚举 `"NegativeEnergy"`；
    - `铁羽宝剑` T3–T5：`PhysicalDamageMaterial` 无 `"None"` → `"Adamantite"`（保持 `BypassedByMaterial: false` 消噪）。
  - **防卸装误删原生专长（真实 Bug 修复）**：桑德罗斗篷改由 `SandroCloakBonuses.cs` 钩住 `BuffDescriptorImmunity.IsImmune` 与 `UnitPartSpellResistance.CanApply` 零冲突实现亡灵血承奥秘（不再触碰共享 `Ranks: 1` 的 `UndeadMindAffection`）；全库 `AddFacts` 授予的 8 种原生单阶专长（战斗反射/武器娴熟/扰乱施法/破法者/狂暴/包抄/飞升元素电/精通重击）全部改用 `AddFeatureIfHasFact(Not: true)` 保护。
  - **其他引擎边界修复**：`平衡利刃` T4/T5 补设 `OnlyHit: true` 防止镜像/招架误触发解除魔法；全库 `ContextSetAbilityParams` 补设 `Concentration: -1` 与 `SpellLevel: -1` 避免固定 CL 法术被当作 0 环及防御施法专注清零。

## 0.1.13h

- 按用户选中的透明底抠图试样制作整套 32 张六代武器图标，保留武器主体与辨识用配色。法杖长度沿用 0.1.12y。

## 0.1.13f

- 恢复 0.1.13d 的法杖长度设置。
- 恢复 0.1.12n／0.1.12y 的弯刀网格角度，取消后来追加的八个 180° 覆盖。天使联盟单独绕刃轴 +90°，补偿原版巨剑和穿甲剑供体的网格朝向差。
- 32 张六代原画重新清理去蓝底后的边缘。用同类底盘的裸露像素估计底色，去除可确认的残底并反混合半透明边缘。保留武器原有画风与裁切位置。

## 0.1.13e（法杖试用包）

- 基于 0.1.13d，仅将 15 把六代法杖的轴向目标长度设为 1.938 米，以原版「不屈生命／癫狂灾瘟」共用的网格为参照。沿用原有握点、横向尺寸和持握姿态。

## 0.1.13d

- 32 张物品图标改回 0.1.12v 的六代原画去蓝底版。沿用 0.1.13c 的刀刃校正和常驻光效停用设置。

## 0.1.13c

- 停用 36 件武器由 Mod 额外挂载的常驻光效。恢复 0.1.12t 定版的 32 张透明底模型渲染图标。
- 逐把以现用原版供体的刃轴和实际网格对照。刺客之刃、束缚之刃、平衡利刃、马拉苏阿切肉刀、完美软剑、麒麟软剑、摄魂者、复仇之刃在原持握轴上翻转 180°。其余模型继续用现有姿态。法杖尺寸和握点仅核对。

## 0.1.13b

- 龙骨法杖 III 阶即解锁召唤掠劫亡龙，III／IV／V 阶每次休息可用 1／2／3 次。每次召唤沿用原版的 1 分钟持续时间。

## 0.1.13a

- 龙骨法杖 IV 阶将召唤巨龙 I 升级成召唤掠劫亡龙，每次休息 1 次。V 阶提高到每次休息 3 次。两阶均手选落点，每次持续 1 分钟，法杖使用单独的充能和召唤池。

## 0.1.13

- 桑德罗法杖 I 阶死灵 CL／DC 各 +1，II 阶各 +2，III、IV 阶沿用 +2，V 阶为 +4／+3。III 至 V 阶均保留吸血鬼之触。V 阶提供极效＋瞬发、顽强＋瞬发两个互斥按钮，独立充能，各 3 次／休息。
- 冥界手杖、悲歌法杖、萨－艾格里忒法杖和亚莎八蛇杖改用装备超魔，最高 10 环，不提高所耗法术位。亚莎同发强效、极效、增效，共 4 次／休息。
- 灵魂掠夺法杖 IV 阶保留定身怪物，龙骨法杖 IV、V 阶保留召唤龙 I。水晶玫瑰法杖 IV 阶保留 25% 护命，净化法杖 IV、V 阶保留 +2 洞察意志豁免。

## 0.1.12z（2026-11-25）

- 雷鸣法杖的音波 CL 同档获得加成，音波塑能仍只计算一次原塑能 CL。电击和音波共用一个 DC 描述符条件。每骰附伤在原生转换后对电击／音波伤害结算一次，替换本杖原先不完整的每骰组件配置。
- 湮灭法杖沿当前道途给予原生资源上限：神话 6～10 阶 +5／+5／+6／+6／+7。修复逐道途资源被预筛选跳过的问题，加载时清除旧阶位的本 Mod 共鸣特性。第 6 阶保留旧版隐藏特性的 GUID。
- 马拉苏阿切肉刀 IV／V 阶的本武器重击倍率由 ×3 改为 ×4。I 阶保留 ×3。
- 灵魂掠夺：有高档空槽时先攒回响，战斗结束后按剩余点数和仍可返还的最高档结算。只计实伤或符合条件的敌方控制，每敌每战一次。免费施放仍待验证，不写成当前生效效果。
- 桑德罗斗篷等待用户定案。安装目录保留 0.1.12y，0.1.12z 为候选。

## 0.1.12y（2026-11-24）

- **36 件武器全部挂上原版常驻光效**。上一版只有龙骨法杖一件挂绿光，其余 35 件是裸的；
  本版按每件六代原图的配色就近匹配一层原版 `*_weaponbuff` / `*bladewhip`，仍是装备时由代码挂、
  卸下即销毁，物品上不加任何附魔、不显示任何词条。
- **非武器装备一律不挂光效**：桑德罗的斗篷（衣服槽）本版明确不做，挂载钩子只覆盖手槽武器。
- 匹配规则：先看六代原图的主色（拆底后 32 张图标逐张统计色相/饱和度），再用武器的语义校正
  （炎龙→火、雷鸣/麒麟→雷、蛛网/尸绿→腐蚀、亡灵三件→邪恶/幽光、圣光系→神圣/光能）。
  完整对照表（含每件的取舍理由）写在包根 `weapon-fx.json` 的 `_mapping` 段。
- 全部是游戏自带特效预制体（`Bundles/*.fx`），零新增美术资源；包体积与上一版基本持平。
- 只改数据与文案，C# 未改动，所以 dll 与上一版逐字节相同。
- 校验：emit items 37 / blueprints 663 / loc 1143 / vendors 37；validate OK；validate_fields 0；
  package entries 705 / icons 32；verify_package RESULT: OK。

## 0.1.12x（2026-11-24）

- 龙骨法杖的武器光效从「邪恶武器」（紫黑，`unholy00_weaponbuff`）换成绿色的「腐蚀」
  （`corrosive00_weaponbuff`，七层粒子，粒子色阶 rgb≈(0.50,0.78,0.56)）——原版腐蚀附魔用的就是这一支，
  是 2195 个原版特效里唯一的绿色武器光效。
- 只改数据：`weapon-fx.json` 与 README 文案，代码与蓝图零改动，游戏里按 F10 即可切换。
- `_presets` 里补了绿色备选（`corrosive00_weaponbuff` / `acidmaw00`），换 guid 就能试别的绿。


## 0.1.12w（2026-11-24）

- **武器特效改由代码挂，不再走附魔**。原版唯一的武器光效入口是 `BlueprintWeaponEnchantment.WeaponFxPrefab`，
  挂上去必然在物品卡上多一行附魔（隐藏了也会影响附魔值/史诗判定）。这一版绕开数据层：
  `src/HeroesEquipmentMod/WeaponFx.cs` 在 `UnitViewHandSlotData.ShowItem` / `AttachModel` 之后自己 spawn，
  卸下或收起武器时销毁，物品上一个附魔都不加。
- 特效直接用原版预制体（`Bundles/*.fx`，2195 个，container key 就是 `PrefabLink.AssetId`），不新增美术资源。
  哪件挂哪个写在包根的 `weapon-fx.json`，游戏里按 **F10** 重载，改参数不用重启。
- 样板：`dragonbone-staff`（龙骨法杖）挂 `unholy00_weaponbuff`（邪恶武器光效，六层粒子）。
  同一份 json 里预置了另外 5 个死灵系候选（commonnecromancybuff00 / creature_unholynimbus00 /
  boneshaker00 / mythic7lvllich_embraceofdeath00 / mythicself5lich_soulstrail00），换 guid 即可。
- 已知限制：FX 挂在武器 prefab 的 `WeaponParticlesSnapMap` 上；我们的 prefab 若没有（bare wrapper 那几件）
  会在模型根上补一个，粒子的空间分布会比原版武器粗一档。

## 0.1.12v（2026-11-24）

- **拆掉六代原图上烘死的蓝色发光圆盘，32 张图标改为透明底**。上一版直接搬六代原图，蓝底也跟着搬了进来，
  在物品槽里像贴了一张圆盘贴纸。六代的圆盘不是独立图层（alpha 满、颜色烧在 RGB 里），只能逐张反解背景：
  `tools/h6_unplate7.py` 用 9×9 中值滤波估局部底色，色差 + 高频纹理双判据定前景，滞后生长把低对比部位
  （暗紫法杖压在亮盘、青白法杖压在亮盘）连回来，再从核心像素往外推色，最后切掉 r>58 的圆盘亮环。
- 4 件低对比图标（dragonbone-staff / edge-of-balance / nameless-staff / staff-of-crystal-roses / sword-of-nemesis）
  走自动抬阈值重试，覆盖率与其余各件齐平（0.15–0.49），形状未缺块。
- 拆底脚本可复现：`tools/h6_unplate7.py <带底图标目录> <输出目录>`。

## 0.1.12u（2026-11-24）

- **图标改用《英雄无敌六代》游戏本体里的原版物品图标**。此前所有版本都是拿六代武器模型现渲，
  无论怎么调（描边、色阶、压扁、调色）都只是"像"，不是六代那套画。这一版直接回到源文件：
  从游戏本体 `Data*.orc` 归档的 `SourceAssets/Textures/General/Icons/artifacts/` 抽出 32 张原图，
  128×128 RGBA，与旧图标同尺寸同文件名，`data/icons/manifest.json` 与蓝图零改动。
- 29 件一一对应（六代同名神器）；3 件六代没有同一件物品，用同系列代替：
  `heartrending-song`（悲歌之杖）→ 奥术法杖（六代的暮光杖是文字占位图，用不了）、
  `sandro-staff`（桑德罗法杖）→ 巫妖杖、`malathua-cleaver`（马拉苏阿切肉刀）→ 兽人砍刀
  （六代该物品的模型就叫 `LivingArtifact_OrcCleaver`，是同一把）。
- 附：六代原图自带那层蓝色发光圆盘（烘在 RGB 里，alpha 满），所以本版图标带蓝底；
  要透明底得逐张拆底，工具已备（`tools/h6_icon_unplate.py`），效果仍需人工修边。
- 抽取脚本：`tools/extract_h6_icons.py`（可复现，读本机游戏目录）。

## 0.1.12t（2026-11-24）

- 图标沿用 12t 这批重渲（`icons-render4`：沿刃长压扁 0.80、3 px 描边、对比度 1.15、占幅 pad 0.02），
  32 张全部按这一版出；此前两次试法（裁到握把、整根不压扁）都作废。
- 只修正 3 把法杖的朝向：`nameless-staff`、`netherworld-staff`、`soulreaver-staff` 在这一轮里
  被判成杖头朝左下，现按 0.1.12s1 的朝向翻正（冥界手杖杖头回到右上）。判据用 alpha 重心沿"右上"
  方向的有符号偏移，与 s1 逐件同号，32 件全部一致（脚本 `patch_012t_icons_final.py`，不一致会 assert）。
- 其余 29 张的构图、朝向、色调与 12t 首批完全一致，没有再做别的调整。

## 0.1.12s1（2026-11-24）

- 基线合并：把 0.1.12n 的 `AssetBundles/HeroesWeapons_content`（17,751,049 B，37 个六代武器 prefab）并入本线。此前 0.1.12o–s 只带数据与图标，`WeaponBundle.cs` 找不到 bundle 时会跳过模型注入；现在模型与数据在同一包里，之后的版本都以此为基线。
- 打包脚本 `tools/package.py` 增加 bundle 打包与断言，`tools/verify_package.py` 增加 bundle 存在性与体积校验。

## 0.1.12s（2026-11-24）

- 只翻正两件图标：`sword-of-whistlebone`（惠索朋）、`malathua-cleaver`（马拉苏阿切肉刀）。这两把此前刀柄在左下，现与其他近战统一为刀柄右上、刃尖左下。
- 其余 30 件图标与 0.1.12r 完全一致，未做任何额外改动。

## 0.1.12r（2026-11-24）

- 物品卡标题不再显示 `+N`。`ItemTooltipData.GetText(Name)` 加一层 postfix：只对本品 GUID 的名字做一次"去掉结尾 +数字"，同时保留 0.1.11d 那条把 `Enhancement` 文本清空的补丁。两条都按 GUID 判定，原版武器不受影响；法杖的 +5 底子与逐阶成长都在，只是不再在标题上显示。
- 图标按指令只改点名的 5 把：刺客之刃、束缚之刃、龙焰之舌、麒麟软剑、完美软剑 —— 用"离模型原点最近的一端＝握把"重渲，刀柄朝右上、刃尖朝左下。**其余 27 件（含 15 把法杖）一律回退到 0.1.12p 的图**，未做任何放大改动。

## 0.1.12q（2026-11-24）

- 图标朝向修正。上一版用"最宽横截面"猜刀柄/杖头，遇到护手很长或杖头不对称的件会翻反；现在近战改用**离模型原点最近的一端 = 握把**（六代导出时握把压在原点，17 件里 13 件端头距原点仅 0.05–0.13 m，是硬证据），法杖仍按粗端判定，另有 4 把杖（无名、冥界、灵魂掠夺、雷鸣）手工翻正。32 件统一为刀柄/杖头朝右上、刃尖/杖尾朝左下。
- 仅换 `data/icons/` 下 32 张 PNG，蓝图与文本零改动。

## 0.1.12p（2026-11-24）

- 一阶补偿弯刀化的数值代价：完美软剑、麒麟软剑（1d10 → 1d6，平均掉 2）在一阶各加「武器伤害 +2」；马拉苏阿切肉刀（1d12×3 → 1d6×2）在一阶补回「重击倍率 +1」，与本来的 ×3 持平。
- 法杖增强加值固定为 +5，不再随觉醒增长（近战仍是 1→5）。起因是物品卡标题里的 `+N` 由 UI 在运行期按 `GameHelper.GetItemEnhancementBonus(weapon)` 算出，数据层改不掉；既然除不掉，就让法杖恒为 +5。
- 图标重渲（32 件）：改成逐像素采样 diffuse／normal／spec／emis 四张图，8× 超采样 + Lanczos + unsharp，比上一版锐利；构图统一为**刀柄／杖头朝右上、刃尖／杖尾朝左下**（长短轴用最远顶点对定，端头用「最宽横截面落在哪一侧」判定，7 件几何判反的逐件手动校正）。图标源在 `work/heroes-vi-model-reference/icons-render2/`，渲染器 `work/tools/render_icons2.py` + 批量脚本 `render_all_icons2.py`。
- 校验：validate 65 项全 PASS、validate_fields 2454 组件 0 问题、build 0 警告 0 错误、包 1,335,232 B／703 条目／663 蓝图／32 图标／`crc bad: None`。

## 0.1.12o（2026-11-23）

- 六代模型渲染的物品图标上线：32 件（17 近战 + 15 法杖）128×128 透明底 PNG 随包发出，运行时转 Sprite 写进蓝图实例的 `m_Icon`。上次没生效的原因是把蓝图当成带 `Data` 属性的对象去反射（`Data` 只存在于 JSON 读取期），现在直接写实例字段。其余 5 件（泰坦三叉戟／矮人弩／暗影斧头／桑德罗的斗篷／天界法杖）六代没有对应模型，继续用原生图标。
- 近战类型按六代模型重定：天使联盟 → 穿甲剑（异种单手 2d4／18–20 ×2／4 磅，母本 `StandardEstoc`，一阶附带「穿甲剑」擅长免专长税）；束缚之刃、马拉苏阿切肉刀、刺客之刃、完美软剑、麒麟软剑 → 弯刀（1d6／18–20 ×2／4 磅，母本 `ScimitarPlus5`）。长剑 7 件与三件固定档不变。
- 母本没有 `m_Icon` 的白板件（穿甲剑只能借 `StandardEstoc`）借同类原生图标兜底，避免物品卡空图。
- 校验：validate 65 项全 PASS、validate_fields 2454 组件 0 问题、build 0 警告 0 错误。

## 0.1.12n（2026-11-23）

武器外观（六代 37 把）并入主线，随包发布：
- AssetBundle `HeroesWeapons_content`（17,751,049 B，37 prefab / 37 材质 / 75 地址），head 与本体一致：UnityFS / 2020.3.48f1 / flags 0x243。
- 蓝图 `m_VisualParameters.m_WeaponModel` 指向包内 prefab（GUID 寻址），运行时由游戏自身 `ResourcesLibrary` 路径实例化，不再依赖手工挂骨。
- 网格级朝向/握把修正已烘进 OBJ（`mesh-rolls.json` 记录）：22 把近战净 +90°，15 把法杖 0°，龙骨/无名者握把累计 -0.20 m、亚莎八蛇 -0.10 m。
- 收刀态鞘/腰带 override 显式清空，避免"只装备一把却背着一把"。
- 修存档崩溃：663 个 jbp 的 1151 处组件 `name` 已补齐，另有 `PatchFactComponents` 在 `EntityFact.ComponentsDictionary` 上兜底。
- 外观比例：近战 `max(donor×1.15, 1.15 m)`、法杖 `max(2.4 m, donor×1.4)`，只沿刃轴拉伸不放大截面。

## 0.1.12c（2026-11-23）

- 修 **存档失败（saving error）**：生成器漏给 497 个蓝图的 1151 个组件写 `name`，导致
  `EntityFact.ComponentsDictionary` 的 `ToDictionary(i => i.SourceBlueprintComponentName, …)`
  在 Newtonsoft 序列化 `ItemEnchantment` 时抛 `Value cannot be null. Parameter name: key`，
  存档线程整单失败。已用 `work/tools/fix_component_names.py` 按原生约定
  `$<TypeName>$<guid>` 补齐，并拆开 4 处同名组件；新增 `PatchFactComponents` 作为运行期兜底。
- 武器长度：`MeshExtent` 改用 `mesh.bounds × lossyScale` 量长度（`renderer.bounds` 在渲染器
  未激活/已剥几何时不可靠，导致近战武器 fit 普遍低估），clamp 上限 1.25→4。
- 热重载键 F9 → **F11**（F9 是游戏快速读档，之前按下去会直接 reload 存档）。

## 0.1.11h（2026-11-23）

- 近战武器一阶（首次觉醒）不再是"只有 +1 增强加值"的空阶：按武器类别给可感知的早期收益。
  - 长剑／单手武器（狮鹫之剑、铁羽宝剑、阿拉克尼宝剑、海盗王之宝剑→防御等级 +1；恶狼之剑、摄魂者、混沌利刃、惠索朋之剑、复仇之刃、炎龙火舌、刺客之刃、完美软剑→攻击检定 +1；平衡利刃→基础攻击加值 +1）。
  - 双手重武器（天使联盟、束缚之刃、马拉苏阿切肉刀）→ 横扫：以本武器命中时，目标周围 10 尺内至多两名敌人各受到 1d6 点挥砍伤害。
  - 麒麟软剑→寒冷抗性 5（古冻寒路线的早期铺垫）。
- 与既有裁决的关系：豁免类早期词条全部取消（用户判断"豁免鸡肋"）；一阶不再复述 +N 增强加值。
- 文本侧：新增 `AC`／`BaseAttackBonus` 的措辞；代词补齐（弯刀→此刀、匕首→此匕、三叉戟→此戟）；一阶首句去掉重复的"锋芒初显"。
- 实现：`tools/gen/specials.py` 新增 `physical_action()` 与 `sweep` tag（`ContextActionOnRandomTargetsAround` + `ContextActionDealDamage`，物理／挥砍 1d6，命中触发绑定本武器蓝图）。
- 校验：蓝图为 663、本地化 1143、条目 670；`validate.py` RESULT OK、`validate_fields.py` problems 0、构建 0 警告 0 错误、`verify_package.py` RESULT OK。

## 0.1.11g（2026-11-23）

- 五件近战的招牌机制全部落地，评分不再降档（铁羽 V 100、摄魂者 V 110、切肉刀 V 110）。
- 铁羽宝剑 V：本剑重击倍率 +1，落在**武器附魔**作用域（`WeaponCriticalMultiplierIncrease`），因此天然只作用于这一把剑；`specials.WEAPON_SCOPE` 标记该词条由 `build_enchant` 负责，特性侧不再重复实现。
- 摄魂者 IV/V：每轮首次命中任意目标即治疗持用者 2d6/4d6（原生 `AddInitiatorAttackWithWeaponTrigger` + `ActionsOnInitiator` + `ContextActionHealTarget`，形状取自 `FlailOfHopeEnchantment`）。原先「必须命中活物」的过滤条件在原生触发器里没有对应字段，按裁决放宽为任意目标。
- 麒麟软剑 IV/V：常驻段由 `Frost + ElderIcyBurst` 换成原版 **ElderIce2d6**（古冻寒本体，自带 `IgnoreResistanceForDamageFromEnchantment`），冲锋/借机段的 2d6→4d6 寒冷保持原生附伤。
- 马拉苏阿切肉刀：III 阶与 IV 阶的顺势斩/强力顺势斩换成重击威胁 +1 与重击倍率 +1（大力哥人手一个顺势斩，送它等于没送）；V 阶「战斗鼓舞」改成每日 2 次的固定主动（克隆 `KiExtraAttack`，改成**自由动作**、持续 1 小时、吃本阶 2 点充能池），与加速术/追击等额外攻击来源叠加按裁决接受。
- 完美软剑 V「破绽」：克隆神话能力**引领打击**的三件套形状——本剑每轮首次命中给目标挂「破绽」标记（3 轮）→ 标记在「攻击者不是我方持剑者」时给攻击者挂 6d6 附伤并立刻自毁（`ContextActionRemoveSelf`），因此一次标记只被一名队友消耗。
- 新增 `specials.heal_action`、`specials.enchant_comps`、`specials.break_defect`；`tools/index/component_keys.json` 因新增 3 个组件类重扫（2436 个组件、0 问题）。

## 0.1.11f（2026-11-23）

- 悲歌法杖 IV/V 阶的「名单 CL」改成「学派 CL」：II/III 阶仍对祈祷术、防死结界、行动自如、高等英雄气概四条各 +1；IV 阶起改为施展惑控系、死灵系与防护系法术时施法者等级 +1，V 阶 +2。
- 动机：名单在 IV/V 阶只是把四条法术再叠一层，读起来长且收益偏窄；换成学派后同阶的其它惑控/死灵/防护法术一起吃，词条也更短。

## 0.1.11e（2026-11-23）

- 灵魂掠夺法杖 V 阶「回响」接上实际结算：以此杖命中或压制（施加眩晕/麻痹/无助/睡眠/困惑/恐惧/反胃/目盲）一名敌人各积累一次回响，同一名敌人每场战斗只计一次，脱战清空计数。
  - 回响按档位从高到低兑换：三次回响返还一个八/九/十环法术位，两次返还一个五/六/七环，一次返还一至四环；兑换时先试高环。
  - 每日上限：八环三次、九环两次、十环一次、其余环位各四次；休息（`Spellbook.Rest`）重置。
  - 准备施法者直接恢复法术位（`SpellSlot.Available`），自发施法者恢复自发次数（`RestoreSpontaneousSlots`）。
  - 实现：`src/HeroesEquipmentMod/SoulreaverRefund.cs`（Harmony postfix 挂在 `RuleDealDamage.OnTrigger` / `BuffCollection.AddBuff` / `Spellbook.Rest`），V 阶特性蓝图懒解析，未注册完成前不生效。
- 悲歌法杖每个阶位都有施法属性：I 感知 +2、II 魅力 +2、III 感知 +4、IV 魅力 +4、V 感知 +6（均为洞察加值，累计快照）。
- 水晶玫瑰法杖体质改为感知/魅力错开（I 感知 +2、II 魅力 +2、III 感知 +4、IV 魅力 +4、V 感知 +6），学派 CL 从 III 阶起给，常驻朦胧术/荆棘之躯/移位术取代 DR。
- 事故修复：`patch_text_round26.py` 以写模式打开 `tools/gen/spec.py` 后断言失败，导致源码被截断为 0 字节；已用 `recover_spec.py` 从 `__pycache__/spec.cpython-313.pyc` 重建 `spec.py`（37 件、FLAVOR 16 条、SCORES 全等），并改为「临时文件 + 原子替换」的写法。
- 校验：emit 659 蓝图 / 1136 本地化 / 37 商品行；validate RESULT OK；validate_fields 0 问题；dotnet build 0 警告 0 错误。

## 0.1.11d（2026-11-23）

- **移除运行时图标**（用户判断游戏内没有实感）：删掉 15 张六代 PNG、`Icons.cs`、csproj 里的 `UnityEngine.ImageConversionModule` 引用、`ModData.IconFile`/`AttachIcons`、驱动里的装载调用，以及校验与打包里的图标条目。物品沿用原生供体图标，等模型接入再统一处理。
- **隐藏物品卡标题后的“+N”增强数字**。先说结论：这不是名字拼接的问题，改数据没有落点——
  - 扫了 `blueprints.zip` 里 3013 个 `BlueprintItemWeapon`，本地化名以“+N”结尾的**零命中**；`TooltipElement.Name` 只取 `item.Name`（`UIUtilityItem.cs:249`），标题模板 `TooltipTemplateItem` 也只用名字字符串。所以“悲歌法杖 +2”里的 +2 不是名字的一部分。
  - 真正的来源是 `UIUtilityItem.GetEnhancementBonus(ItemEntity)`（`UIUtilityItem.cs:886`，返回 `UIUtility.AddSign(...)`），条目卡把它作为独立的 Enhancement 元素排在名字后面；`FillWeaponQualities` 里只要 `GameHelper.GetItemEnhancementBonus(weapon) > 0` 就会填这个元素，原版所有附魔武器都一样。
  - 因此改为 UI 侧过滤：新增 `src/HeroesEquipmentMod/UiTweaks.cs`，用 Harmony 2 前缀挂 `GetEnhancementBonus(ItemEntity)`，命中本 mod 的 37 件蓝图 GUID 时把结果置空，原版武器不受影响。`ModData.ItemGuids` 在加载时按 manifest 的 item guid 填好，`Main.Load` 里调用 `UiTweaks.Apply(data)`。
- 校验：validate RESULT OK、validate_fields 0 问题、`dotnet build` 0 警告 0 错误、ZIP 668 条目（661 蓝图 / 1139 本地化 / 无图标）`crc bad: None`、verify_package RESULT OK。
- 注：若之后想恢复原版那样的“名字 +N”，把 `Main.Load` 里的 `UiTweaks.Apply(data);` 去掉即可。

## 0.1.11c1（2026-11-23）

- **法术/附魔中文名按本体校正**（此前是我按印象写的，游戏里没有这些叫法）。对账方式：`zhCN.json` 与 `enGB.json` 是同一批 GUID 的双语表，用英文名反查 GUID 再取中文（脚本 `resolve_by_en.py`），共校正 23 处：
  - 法术：Stormbolts 雷暴之矢 → **风暴束**；RayOfEnfeeblement 力竭射线 → **衰弱射线**；CallLightning 召唤闪电 → **召雷**；CallLightningStorm 闪电风暴 → **召唤雷暴**；Tsunami 海啸 → **津波**；FireStorm 火焰风暴 → **烈焰风暴**；BreakEnchantment 破除结界 → **破除魔咒**；HoldMonster 怪物定身术 → **定身怪物**；Barkskin 树肤术 → **树肤**；Stoneskin 石肤术 → **石肤**；DimensionDoor 任意门 → **次元门**；CleaveFeature 顺劈斩 → **顺势斩**；GreatCleaveFeature → **强力顺势斩**；Disruptive 扰法 → **扰乱施法**。
  - 附魔：ElderShock 高等电击 → **古震电**；Shock 电击 → **震电**；ElderFlaming 高等炽焰 → **古炽焰**；FlamingBurst 炽焰爆 → **焰爆**；ElderIcyBurst 高等冰爆 → **古霜爆**；Axiomatic 守序 → **公正**；Anarchic 混乱 → **无序**；Heartseeker 追心 → **觅心**；GhostTouch 灵体 → **幽冥**。
- **固定件效果逐条分行**：天界法杖/泰坦三叉戟/矮人弩/暗影斧头/桑德罗的斗篷原本把多条效果挤在一句里，改为一句一条（用户 m02221 同意）。
- 校验：validate 全 PASS、validate_fields 0 问题、ZIP 661 蓝图 / 1139 本地化 / 15 图标 `crc bad: None`、verify_package RESULT: OK。
- 版本号规则确定：纯文本级小改动用四段号（0.1.11c → 0.1.11c1）。

## 0.1.11c（2026-11-23）

- **效果文本整体改版**：新增 `tools/gen/text.py`（零依赖渲染器）并接进 `tools/gen/emit.py`，五类槽全部换成原生物品卡口吻——物品 `desc`、阶位 `tierN.desc`、附魔 `enchantTN.desc`、主动 `abil*.desc`、共鸣 `reso*/pathres.*.desc`。此前是"增强加值 +2；全部法术施法者等级 +1"这类分号平铺，读不出递进。
  - 首行交代来历：`这件圣物遗落自亚山世界，会随着持用者等级逐级觉醒；后一阶包含前一阶的益处。`（固定件写`此杖是一件遗落自亚山世界的圣物。`）
  - 阶位改成本体式的觉醒句：`首次觉醒：1 级时，…`／`五次觉醒：17 级时，…`，且**逐阶只写本阶新增**（对上一阶做差分），累计型数值一律"提高至/提升为"（DR、护命、抗性、快速治疗不叠加，写增量会误导）。
  - 术语按本体 glossary 包标签（`{g|Encyclopedia:DC}`、`{g|Encyclopedia:Bonus}` 等 23 个标签均在本体正文出现过；`Spell_Penetration`、`Persistent` 本体没有标签，写纯文本）。
  - 描述符增幅参照本体"电描述符/力场描述符"那几件的写法：同一描述符的 DC、每伤害骰、穿透并进一句只留一个前提，CL 另起一句（`使持用者计算具有火焰描述符的法术时，其施法者等级提高 4`）。
  - 主动能力统一"每天可施放 N 次「X」（施法者等级固定为 CL，豁免难度等级为 DC），每次消耗 1 点本装备充能"；共鸣统一"能以自由动作唤起…每天 N 次"。
  - 修正旧错：`Intelligence` 旧译"智能"→**智力**（本体 422 次用"智力"）；`Competence` 能力→**表现**、`Sacred` 神圣→**崇圣**。
  - 特意不写增强加值（成长件二阶起），因为武器名右侧已由附魔显示 +N；法杖一阶改"此杖开始回应持用者"。
- **版本**：`Info.json` / `tools/package.py` / `tools/verify_package.py` / `tools/export_items_csv.py` 四处同步 0.1.11c（0.1.11b 已带旧文本交付，避免同号不同内容）。
- 校验：validate 全 PASS、validate_fields 0 问题、构建 0 警告 0 错误、ZIP 683 条目（661 蓝图 / 1139 本地化 / 15 图标）`crc bad: None`、verify_package RESULT: OK。
- **未做**：近战 5 件缺项（铁羽重击倍率、摄魂者首击治疗、麒麟寒冷穿透、切肉刀战斗鼓舞、完美软剑破绽）仍未实装，文本先按设计写入并在改稿末尾标注。

## 0.1.11b（2026-11-23）

- **法杖背景故事写入 flavor**：16 把法杖的 `m_FlavorText` 全部接上中文传说（15 条取自英雄无敌六代官方设定原文改写，见 `work/weapon-intake/04-法杖文本润色稿.md`；天界法杖六代无对应条目，按用户要求自写一段）。此前 `emit.py` 的 flavor 槽固定写空串，面板只有机制行；现在以本体传说武器的浅色斜体样式显示。
- **译名纠正**：天堂法杖 → **天界法杖**（Celestial Staff），`spec.py` 的 cn/en 双语同步，README 同步；六代无此件美术，图标仍用原生供体。
- **物品图标（运行时装载）**：从六代 `SourceAssets/Textures/General/Icons/artifacts/*.png` 抽出 15 张 128×128 RGBA 图标放入 `data/icons/`，新增 `src/HeroesEquipmentMod/Icons.cs` 在注册完成后反射写 `BlueprintItem.Data.m_Icon`（`ImageConversion.LoadImage` + `Sprite.Create`，按文件路径缓存、按 `heroes-equipment/<slug>` 幂等）。蓝图 JSON 的 `m_Icon` 是 Unity 对象引用，只能指向 bundle 内 Sprite；本机没有 Unity 2020.3.48f1 编辑器，故走运行时而不是打包 AssetBundle。
  - 六代没有桑德罗法杖与悲歌法杖的图标，分别以巫妖杖 `Staff_of_the_Lich.png`、暮光杖 `Staff_Of_Twilight.png` 代替（已在 `data/icons/manifest.json` 记明）；天界法杖保留原生供体图标。
  - csproj 增加 `UnityEngine.ImageConversionModule` 引用。
- **校验**：validate 新增「法杖 flavor 全覆盖」「图标 PNG 尺寸与法杖覆盖」「图标 manifest 与文件一致」三条；verify_package 新增「图标随包发布」「法杖 flavor 存在」两条。
- 数字：37 件 / 661 蓝图 / 1139 本地化 / 15 张图标；validate 63 项全 PASS、validate_fields 0 问题、构建 0 警告 0 错误、ZIP 683 条目 CRC 无坏项。
- **未做**：六代 GOBJ 模型导入（需 GOBJ→FBX 转换 + Unity 编辑器打 bundle + 骨骼挂点，属独立研究项）；近战 5 件缺项（铁羽重击倍率、摄魂者首击治疗、麒麟寒冷穿透、切肉刀战斗鼓舞、完美软剑破绽）仍未实装。

## 0.1.11（2026-11-23）

- **主动授予改回原生形状**：阶位特性经 `AddFacts` 携带本阶全部主动（fixed 克隆），驱动不再授予任何主动；prepared/fixed 双分支退役（本体法杖无此机制，参照 StaffOfFireballItem / Ring of Aroden 的引用方式）。蓝图 713 → 661，prepared 克隆不再生成。
- validate 同步：主动必须由特性 AddFacts 携带、modes 全 fixed、fixed 克隆钉参数断言；移除双分支断言。

## 0.1.10（2026-11-23）

- **覆盖安装自清理**：打包随附 `data/blueprints.lst`（本版本蓝图清单）；装载只注册清单内文件，注册成功后自动删除目录内其余 .jbp（覆盖安装收敛，0.1.4–0.1.9 的旧文件不再混跑）。清单缺失时跳过该机制。
- **物品名 "+2" 后缀移除**：阶位附魔 `m_Prefix/m_Suffix` 置空（原生 EnhancementN 自带 "+2" 后缀文本，被 `GetEnchantmentSuffixes` 拼进物品名）。
- **裂解术克隆崩溃修复**：`Json.Serializer` 写 `JTokenWriter` 抛 "Can not add JObject to JObject"，改走与游戏 `Save()` 相同的 TextWriter 路径（StringWriter → `JObject.Parse`）。
- verify 新增：blueprints.lst 与 .jbp 集合一致性检查。

## 0.1.9（2026-11-23）

- **持握姿势根因修复**：注册时序早于原生蓝图缓存就绪 → `OnEnableWithLibrary` 里 `Type.Get()` 为 null → 物品视觉参数 `Prototype` 链断裂 → 动画样式回落失效（竖握）。注册增加第二道门控（探测原生货表蓝图已进缓存才注册）。回滚 0.1.7 的模型清空（恢复供体模型外观）。
- 注：0.1.9 与并行的 0.1.8（法杖收益重排，10.11）叠加在同一工作树，0.1.9 = 0.1.8 全部内容 + 本修复。

## 0.1.8（2026-11-22，并行会话）

- 法杖常驻施法收益重排（新机制：指定法术施法者等级 `AddCasterLevelForAbility`、通用元素每骰增伤 `tier["die"]`）；百宝袋逐阶评分（`m_EnchantmentCost` 逐阶写入）；湮灭解除检定改为特性单算（主动 CheckBonus 恒 0）。详见 ACCEPTANCE 10.11。

## 0.1.7（2026-11-22）

- 法杖清空 `m_WeaponModel` 尝试修持握——实验失败（模型消失），暴露真正的根因（见 0.1.9），0.1.7 已被 0.1.8/0.1.9 取代。

## 0.1.6（2026-11-22）

- **架构重构为原生装备形状**（莫塔披肩/战争法师之棍逻辑）：物品自带 I 阶附魔 → 阶位附魔 `AddUnitFeatureEquipment` 授予装备特性（常驻效果+充能池+主动）→ 驱动对账阶位附魔。165 个阶位 buff 载体蓝图删除，驱动不再授予 buff。
- 英雄祈神改回直接引用原生九环 `HeroicInvocation`（此前误判无供体，教训：按本机简中名检索）。
- 供体 RankConfig 保留（固定 CL 钉住后其 CasterLevel 基准读到钉住值），吸血鬼之触/荆棘之躯缩放恢复。
- 湮灭逐道途资源共鸣落地（7 道途各 +3）。

## 0.1.5（2026-11-22）

- 阶位 buff 打 `HiddenInUi`（任务栏不再显示无名永久条目）。
- 阶位附魔 `m_EnchantName/m_DisplayName/m_Description` 改为每件自己的条目（不再复用原生 "+N 增强" 通用文本）。

## 0.1.4（2026-11-22）

- **装载生命周期修复**：注册改为逐 tick 探针重试（游戏类型绑定缓存晚于 UMM 加载就绪，此前 876 个蓝图全部解析失败）；TTT 类型缓存注册改 `FirstOrDefault`（动态程序集重名崩溃）；克隆/Bootstrap 全程异常隔离；货表注入日志去重。
- 0.1.3 局内首测暴露：蓝图 876 全败 + 每 tick 崩溃叠加，本版为热修。

## 0.1.3（2026-11-22）

- 萨－艾格里忒 IV 阶英雄祈神直接引用原生九环 `HeroicInvocation`（用户以游戏内检查器指认；此前按英文检索误判无供体并临时自建，已撤）。
- 湮灭法杖道途共鸣落地：7 道途各 +3 原生资源上限（设计表逐道途核对页；金龙/传奇/虫群暂缓）。
- 供体 RankConfig 不再剥离（钉住 CL 后原生缩放恢复）；validate 的钉住断言改用 ContextSetAbilityParams。

## 0.1.2（2026-11-22）

- **技能分组修复**：空原法术 ID 的固定主动独立授予（此前 IV/V 阶高等解除被当作同一法术的分支吞掉）；`Driver.Fact` 不再缓存 null。
- **裂解术接入**：TTT Base `MagesDisjunctionAbility` 清单引用 + 运行时克隆（`AddToCache` 类型注册 + `Json.Serializer` 往返 + 固定 CL35/DC38/共用池补丁）；TTT 缺失降级。`enemy_only` 开关保留原术目标方式待实测。
- **固定 CL 真正钉住**：`ContextSetAbilityParams` 为实际钉参数机制（`RuleCalculateAbilityParams` 构造器替换）；全 Mod 73 个固定主动补齐；`fixed_caster_level` 枚举名合法化（原 "Fixed"/"CasterLevel" 均为无效枚举名 + DivStep 除零隐患）。

## 0.1.1（2026-11-22）

- 湮灭技能分组修复（`PickAbilities` 空原法术 ID 独立授予）+ 裂解术接入准备，见 0.1.2 合并交付说明。

