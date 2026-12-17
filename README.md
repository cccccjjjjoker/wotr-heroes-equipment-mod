# Heroes of Might and Magic Equipment

《开拓者：正义之怒》装备模组，支持简体中文和英文。

## 0.3.5 · 十系共鸣

[下载 0.3.5 安装包](https://github.com/cccccjjjjoker/wotr-heroes-equipment-mod/releases/download/v0.3.5/HeroesEquipmentMod-0.3.5.zip) · [上一版 0.3.4.1](https://github.com/cccccjjjjoker/wotr-heroes-equipment-mod/releases/tag/v0.3.4.1) · [新增装备与获取方式](docs/equipment-035.md) · [更新日志](CHANGELOG.md) · [开发说明](docs/development.md) · [旧版资料](docs/README-before-0.3.0.md)

共 153 件装备，含 32 把随等级成长的王朝武器。新增 67 件装备和精灵射手、圣言先知、杉提瑞与泰坦战装三系共鸣，十系共有 44 档奖励。暗影刺客可强化弯刀，龙之祝福可与其他系同时计点。佩戴一件本系核心即可激活该系计分。同系武器只取最高点，跨系部件合计最多提供 2 点。

商店和背包可预览各档奖励。装备详情底部的实心菱形代表已生效，空心菱形代表尚未生效。备用武器和盾牌只供预览。常驻友方光环作用于当前队伍所有友军。第一章可在守护者之心向格米尔购买《净化法杖》，标价 3,800 金币。

### 鬼王 · 亡灵统御（8 点）

「冥法连咏」只对自身鬼王共鸣达到 8 点的装备者生效，队友不共享。每场战斗一次。以标准动作成功施放一道五环及以上的死灵系法术，或一道任意环级的巫妖道途专属法术后，本轮内可用自由动作施放下一道一至四环的任意学派法术。回合制限本人本回合，即时制限 6 秒游戏时间。两道法术均须来自法术书，照常消耗法术位与材料。

主模组的 Unity Mod Manager（UMM）面板默认勾选「启用冥法连咏」。关闭后仍保留友方不死生物强化和法术豁免难度等级加值。0 环戏法不消耗机会。自发施法者为起手法术附加普通超魔不再使其失去资格，原生整轮法术仍不触发。临时切换武器组导致点数不足时，原期限内恢复至 8 点即可继续连咏。关闭开关会结束当前机会。

### 安装、升级与回退

- **全新安装**　退出游戏，将安装包解压到 `Mods`。检查 `Mods/HeroesEquipmentMod/Info.json` 和同目录下的 `Expansion/`，启动后在 UMM 确认版本为 0.3.5。
- **从 0.3.4 或 0.3.4.1 升级**　退出游戏，备份存档及模组目录，解压到原安装位置并覆盖同名文件。保留已有的 `Settings.xml`。
- **从更早版本升级**　先备份存档、模组和设置。将旧主包（含自定义目录）移出 `Mods`。在 UMM 中停用独立二期 `HeroesEquipmentExpansion` 并重启游戏，或移出旧二期目录。已停用且未激活的旧二期目录可以保留。再按上一步安装。保留已有的 `Settings.xml`，只让 UMM 加载一个主包。先用存档副本测试。
- **原独立连咏**　请关闭 `HeroesEquipmentChainCasting` 并重启游戏，已停用的目录可保留。同时启用时内置连咏暂停，独立版 1.0.0 仍依赖旧四件套。
- **回退**　退出游戏，移走新版，恢复原有模组、相关设置和升级前的存档。[0.3.0 正式版](https://github.com/cccccjjjjoker/wotr-heroes-equipment-mod/releases/tag/v0.3.0)

### 兼容与验证

《湮灭法杖》的「法师裂解术」需要 TabletopTweaks-Base 提供相关资源。「解除魔法」和「高等解除魔法」不依赖该资源。

0.3.5 通过离线编译、规则与配装测试、资源和压缩包检查。保留原有装备和蓝图标识。旧存档读入、模型显示、换装及战斗结算仍待实机测试。WeaponFocusPlus 的同组专长与 FeatTaxStandalone 已有专长会参与去重。与 WorldCrawl 同时使用时，建议重点核对法术位恢复、自动超魔与额外攻击。

### 性能排查

以下选项默认开启。需要单独排查时，退出游戏，在模组目录的 `Settings.xml` 中将对应值改为 `false` 后重启。旧配置缺少的选项按默认值处理。原有「冥法连咏」开关不变。

| 设置项 | 关闭后的行为 |
| --- | --- |
| `IndexTintItems` | 直接比较两件头盔的蓝图标识，保留染色 |
| `FilterEquipmentEvents` | 跳过佩戴者过滤，让两期机制自行判断 |
| `ReuseCombatBuffers` | 每次创建独立的战斗列表，不回收复用 |
| `EventDrivenLocalization` | 随定期装备检查刷新本地化 |
| `ReusePreviewScores` | 每次预览单独创建计分对象 |

### 本地构建

在 Windows 上准备支持 C# 11 的 .NET SDK、.NET Framework 4.8.1 开发环境、Python 3.10 或更新版本及装有 UMM 的游戏。在仓库根目录运行以下命令。构建只写入项目目录，校验后的安装包在 `dist/`。

```powershell
.\build.ps1 -GameManaged "<游戏目录>\Wrath_Data\Managed"
```
