# 0.3.7 版本需求单（视觉光效专题）

> **配套规范**：[多 AI 文档整理与需求单编写指导](ai-doc-governance.md) · [发版规范](modfinder-release-guide.md)  
> **前置版本**：`0.3.6`（完成双源目录收口、净疗术规则日志、`HEM-035-09/10` 修复与 UMM 共鸣图鉴后启动本版）  
> **总原则**：严格沿用 `0.3.5.4` 的 `EquipmentDye / DyeZones` 分区体系与 `0.3.5.5` 的 `StaffEffects / StaffLight` 零轮询事件驱动架构；纯视觉呈现，绝不向装备写入真实游戏附魔或持久化存档状态；性能优先，穿戴装备只给克制的局部自发光、不挂常驻粒子。

---

## HEM-037-01　复用 `DyeZones` 分区表为 46 件染色装备点亮局部自发光

- **状态**：待实现
- **归属版本**：`0.3.7`
- **关联源码**：`src/EquipmentLooks.cs`、`src/EquipmentDye.cs`、`src/EquipmentAppearance.cs`、`src/StaffLight.cs`

### 现状与证据
- `0.3.5.4` 已为 46 件装备（21 件手持模型 + 25 件穿戴模型）生成分区掩码 `src/DyeZones/1.gz`–`46.gz`，并在 `EquipmentDye.Recipe` 中将每个像素归入 4 组色块，其中 `key == 3` 对应各装备的第 4 组点缀/符文/宝石/刃纹色（`swatches[3]`）。
- 当前 `EquipmentAppearance.ColorMaterial` 仅替换漫反射槽（`_BaseMap` / `_MainTex`），未启用材质自发光，导致游戏内整体观感偏平面“涂漆染色”。

### 实现方案与边界
1. **零重画遮罩，直接从 `Map` 提取自发光掩码**：
   - 在 `EquipmentAppearance.ColorMaterial` 首次读取 `Map` 构建染色贴图时，同步扫描 `Map.Cells` 中 `Recipe.key == 3`（且混合权重高于阈值）的区域，生成一张轻量 `Alpha8` 纹理作为 `_EmissionMap` 并随 `EquipmentLook` 缓存复用（仅构建一次，零每帧开销）。
   - 若某件偏写实/低魔装备（如《探险家之靴》《海盗护甲》《矮人盾》《神射手之弩》等）不适合发光，在 `EquipmentLook` 配置表中显式标记 `GlowScale = 0f` 跳过，保持克制，不搞全员发光。
2. **材质自发光参数与克制光强**：
   - 沿用 `StaffLight.Glow()` 已验证的原版 Shader 属性（`_EmissionMap`、`_EmissionMapUsage = 1`、`_Emission = 1`、`_EmissionColorFactor = 1`、`_EmissionColor = swatches[3].linear`、启用 `_EMISSIONMAP` 与 `_EMISSION`）。
   - 控制 `_EmissionColorScale` 范围：手持兵器/盾牌 `0.9–1.5`，穿戴头盔/披风/护甲 `0.6–1.1`，只点亮宝石、符文、纹章与刃纹，绝不让大面积金属或布料发白刺眼。
3. **穿戴渲染通道兼容**：
   - `PaintHeld`（21 件手持模型）与 `OutfitParts`（独立材质的披风、头盔、部分护甲）直接操作对应 `Material`；
   - `BodyParts`（合批进角色身体纹理的部位）须先核验原版 `CharacterTextureChannel.Emission` 支持情况：若原生通道可用则走对应通道，若不支持则优雅回退仅保留漫反射染色，严禁强制替换角色皮肤/身体整张材质或触发异常日志。

### 验收清单
- [ ] 离线测试覆盖 46 件配置表：核验白名单装备成功生成 `_EmissionMap`，`GlowScale == 0` 装备不修改材质自发光属性，所有 `Material` / `Texture2D` 在 `Release()` 时完整销毁无泄漏。
- [ ] 游戏内对照背包预览与实景：确认《月刃》《末日之刃》《泰坦之剑》《焰金护盾》《杉提瑞泰坦秘银甲》《胸腔盔甲》《先知法袍》《阿尔卡斯/马拉萨披风》等仅点缀/符文区泛微光，主体金属与布料质感正常。
- [ ] 开关 UMM 护甲微光设置后即时生效/还原，与 `VisualAdjustments2` 共存无异常报错。

---

## HEM-037-02　泛化 `StaffLight` 为 `WeaponLight`，补齐招牌兵器与盾牌光效

- **状态**：待实现
- **归属版本**：`0.3.7`
- **关联源码**：`src/StaffEffects.cs`、`src/StaffLight.cs`、`src/EquipmentAppearance.cs`、`HeroesEquipmentMod/weapon-fx.json`

### 现状与证据
- `0.3.5.5` 的 `StaffEffects` / `StaffLight` 架构已验证稳健：单模型单控制器、零 `Update()`、通过 `UnitViewHandSlotData.ShowItem` 精确控制仅手持且可见时播放、复用 8 套原版叶子粒子（`Shadow / Storm / Frost / Fire / Plasma / Sun / Acid / Spirit`）、收刀与切换武器组自动停止并清空粒子。
- 但该系统目前仅按 `Names` 字典绑定 15 把自定义法杖，且仅支持顶端单点球形发射器（`ParticleSystemShapeType.Sphere`），未覆盖 0.3.5 新增招牌武器/盾牌、原版模型法杖（《天界法杖》《萨-伊苏斯法杖》）及一期 17 把自定义王朝刀剑。

### 实现方案与边界
1. **控制器泛化与发射器几何扩展**：
   - 将 `StaffEffects` / `StaffLight` 泛化为通用手持光效管线（或抽离共享基础控制器），保留既有 15 把法杖的精确握点坐标、遮罩与行为不变。
   - 扩展 3 种 Unity 原生 `ParticleSystemShapeType` 发射形状（均在初始化时依据 `Renderer.bounds` 或配置参数一次性设定，无每帧计算）：
     - **`Sphere`（顶核球型）**：15 把自定义法杖 + 补齐原版模型的《天界法杖》（`Sun`）与《萨-伊苏斯法杖》（`Plasma / Sun`）。
     - **`Box`（沿刃线型）**：沿武器长轴拉细长条（覆盖刃部约 55%–75% 长度），适配《末日之刃》（`Fire`）、《月刃》（`Shadow/Plasma`）、《泰坦之剑》&《泰坦风暴长柄刀》（`Storm`）、《无心死神的镰刀》（`Spirit`）、《绯红镰刀》（`Fire`）、《骑士荣耀长枪》&《审判之剑》（`Sun`）、《黑魔剑》（`Shadow`），以及一期 17 把王朝刀剑按元素/阵营映射（如《天使联盟》`Sun`、《炎龙火舌》`Fire`、《麒麟软剑》`Frost`、《摄魂者》/《刺客之刃》`Shadow` 等）。
     - **`Circle / Donut`（环缘/弧面型）**：适配盾牌（《焰金护盾》`Fire`、《天界壁垒》&《雄狮盾》`Sun`）与元素/精灵弓（《翡翠和弓》`Spirit`、《蕈木弓》`Acid`）。
2. **严格的性能与观感克制红线**：
   - 单件手持武器在「轻量」档上限 ≤ 10 粒子、「完整」档上限 ≤ 16 粒子，沿用 `ShadowCastingMode.Off` 与 `Local` 空间模拟；
   - 穿戴护甲/披风/头盔**严禁**接入粒子发射器，防止 6 人小队同屏粒子过载拖垮帧率；
   - 继续坚持只在 `Main.Enabled && Held && Visible` 时播放，背负、收刀、切换至备用武器组及关闭模组时立即停播清粒；
   - 若某把武器原版已有重型附魔粒子（如原版古焰爆/圣光特效），注意控制叠加密度，避免白茫茫糊成一团。

### 验收清单
- [ ] 离线测试验证全部绑定武器/盾牌的预设表、8 套原版叶子粒子资源路径、4 档模式切换和 32+ 种显隐组合无异常。
- [ ] 15 把既有自定义法杖的握点、接地、遮罩与 4 档光效行为与 `0.3.5.5` 完全一致，0 回归。
- [ ] 游戏内验证双持（如主副手《月刃》/《泰坦之剑》）、双手长柄（《骑士荣耀长枪》《无心死神的镰刀》《泰坦风暴长柄刀》）、剑盾（《天界壁垒》《焰金护盾》）及弓弩的粒子贴合度：无漂移错位、收刀与切武器组立即熄灭回收。
- [ ] 6 人全队满配同屏在眷泽城与战斗中复测帧率，确认「轻量」与「完整」档无明显卡顿或粒子泄漏。

---

## HEM-037-03　UMM 光效设置面板统一收口与旧配置兼容

- **状态**：待实现
- **归属版本**：`0.3.7`
- **关联源码**：`src/ChainCasting.cs`、`src/StaffEffects.cs`、`src/Mod/HeroesEquipmentMod/Main.cs`

### 实现方案与边界
1. **统一设置项（简洁清晰，不堆砌微调滑条）**：
   - **兵器与盾牌光效（仅手持可见时）**：沿用四档单选栏——`关闭` / `极简（仅自发光）` / `轻量（默认，自发光 + 少量星屑）` / `完整（追加专属元素粒子）`。
   - **护甲与披风符文微光**：独立布尔开关——`开`（默认）/ `关`（仅控制穿戴件局部 `_EmissionMap` 自发光，无粒子）。
2. **旧 `Settings.xml` 无损兼容**：
   - 复用或自动迁移原有 `StaffEffects` 整型字段（`0–3`，缺省默认 `2`），新增布尔字段（如 `ArmorGlow = true`），确保从 `0.3.5.5` / `0.3.6` 升级保留 `Settings.xml` 时玩家原有选择不丢失、不报反序列化错。
   - 切换任一选项后立即刷新当前场景与角色面板中的活跃实例，无需重启游戏。

### 验收清单
- [ ] 使用 `0.3.5.5` 旧 `Settings.xml` 直接启动：正常继承原有光效档位，新增 `ArmorGlow` 默认为 `true`。
- [ ] 在 UMM 面板实时切换四档兵器光效与护甲微光开关，角色模型与背包预览立即同步变化，中英文文案准确。

---

## AI 交接执行提示词（0.3.7）

```text
请先确认 0.3.6 已完成合入，然后阅读以下文档并严格遵守：
1. docs/ai-doc-governance.md（多 AI 协作文档与状态同步规范）
2. docs/requirements-037.md（本 0.3.7 视觉光效专题需求单）
3. src/EquipmentDye.cs、src/EquipmentLooks.cs、src/EquipmentAppearance.cs、src/StaffEffects.cs、src/StaffLight.cs

设计红线：
- 纯视觉表现，严禁向装备添加真实战斗附魔，严禁向存档写入自定义持久化组件，严禁在 Update() 中轮询扫描角色或模型。
- 必须沿用 0.3.5.4 的 DyeZones 分区体系与 0.3.5.5 的 ShowItem 事件驱动架构；既有 15 把自定义法杖的握点、接地比例、遮罩与四档光效必须 0 回归。
- 穿戴装备（护甲、披风、头盔等）只做克制的局部自发光，严禁挂常驻粒子系统；手持兵器/盾牌在收刀、背负或切入备用武器组时必须立即停播并清空粒子。
- 所有改动同步更新 docs/requirements-037.md 状态与 CHANGELOG.md 顶部的「## 未发布」段落；构建仅输出到 dist/，不擅自安装或发版。

请按顺序实现 0.3.7 的三项需求：
1. HEM-037-01：在 EquipmentAppearance.ColorMaterial 构建漫反射贴图时，复用同一份 DyeZones Map 中 key == 3 的区域生成轻量 Alpha8 _EmissionMap 并以 swatches[3] 点亮局部符文/宝石/刃纹（低魔/写实装备显式设 GlowScale = 0 跳过，手持光强 0.9–1.5、穿戴 0.6–1.1）。核验 BodyParts 的 CharacterTextureChannel.Emission 支持情况，不支持则安全回退不报错；确保 Release() 完整回收所有新建材质与纹理。
2. HEM-037-02：将 StaffEffects / StaffLight 泛化为通用手持光效控制器，支持 Sphere（顶核）、Box（沿刃线型，按 Renderer.bounds 长轴 55%–75% 适配）、Circle（盾缘/弓臂环型）三种原生发射形状，复用已验证的 8 套原版叶子粒子，覆盖 0.3.5 招牌兵器与盾牌、一期 17 把王朝刀剑及原版模型法杖（天界法杖、萨-伊苏斯法杖）。严格控制粒子上限（轻量 ≤ 10、完整 ≤ 16，关闭阴影投射）。
3. HEM-037-03：将 UMM 面板光效设置收口为「兵器与盾牌光效（关闭/极简/轻量/完整）」与「护甲与披风符文微光（开/关）」，无缝兼容旧 Settings.xml 的 StaffEffects 字段，切换立即刷新当前活跃模型并同步中英文文案。

完成后运行 .\build.ps1 与扩展后的 tests/Check.cs（覆盖自发光配置、8 套粒子资源路径、4 档模式切换与旧设置兼容），汇报时明确区分离线已验证项与游戏内待测项。
```
