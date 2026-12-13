# 《开拓者：正义之怒》英雄无敌装备 Mod

## 0.3.2 · 共鸣预览与元素武器修复

[下载 0.3.2 安装包](https://github.com/cccccjjjjoker/wotr-heroes-equipment-mod/releases/download/v0.3.2/HeroesEquipmentMod-0.3.2.zip) · [上一版 0.3.1.1](https://github.com/cccccjjjjoker/wotr-heroes-equipment-mod/releases/tag/v0.3.1.1) · [更新日志](CHANGELOG.md) · [开发说明](docs/development.md) · [旧版资料](docs/README-before-0.3.0.md)

共 86 件装备，含 32 把随等级成长的王朝武器。商店和背包可以预览装备所属共鸣系的各档奖励。穿戴后，详情页显示共鸣进度，绿色实心菱形标明已生效的档位，灰色空心菱形标明其余档位。备用武器不计入当前点数。

《潮汐法杖》自 I 阶起可用自由动作将元素法术转为寒冷。《炎龙火舌》自 III 阶起击杀敌人时触发「古炎爆」，对目标周围 20 英尺内的敌人造成 10d6 点火焰伤害，不伤害自身或友军。

### 鬼王 · 亡灵统御（8 点）

「冥法连咏」只对自身鬼王共鸣达到 8 点的装备者生效，队友不共享。每场战斗一次。以标准动作成功施放一道五环及以上的死灵系法术，或一道任意环级的巫妖道途专属法术后，本轮内可用自由动作施放下一道一至四环的任意学派法术。回合制限本人本回合，即时制限 6 秒游戏时间。两道法术均须来自法术书，照常消耗法术位与材料。

主模组的 Unity Mod Manager（UMM）面板默认勾选「启用冥法连咏」。关闭后仍保留友方不死生物强化和法术豁免难度等级加值。0 环戏法不消耗机会。自发施法者为起手法术附加普通超魔不再使其失去资格，原生整轮法术仍不触发。临时切换武器组导致点数不足时，原期限内恢复至 8 点即可继续连咏。关闭开关会结束当前机会。

### 安装、升级与回退

- **全新安装**　退出游戏，将安装包解压到 `Mods`。检查 `Mods/HeroesEquipmentMod/Info.json` 和同目录下的 `Expansion/`，启动后在 UMM 确认版本为 0.3.2。
- **从旧版升级**　先备份存档、模组和设置。将旧主包（含自定义目录）移出 `Mods`。在 UMM 中停用独立二期 `HeroesEquipmentExpansion` 并重启游戏，或移出旧二期目录。已停用且未激活的旧二期目录可以保留。再按上一步安装。保留已有的 `Settings.xml`，只让 UMM 加载一个主包。先用存档副本测试。
- **原独立连咏**　请关闭 `HeroesEquipmentChainCasting` 并重启游戏，已停用的目录可保留。同时启用时内置连咏暂停，独立版 1.0.0 仍依赖旧四件套。
- **回退**　退出游戏，移走新版，恢复原有模组、相关设置和升级前的存档。[0.3.0 正式版](https://github.com/cccccjjjjoker/wotr-heroes-equipment-mod/releases/tag/v0.3.0)

### 兼容与验证

《湮灭法杖》的「法师裂解术」需要 TabletopTweaks-Base 提供相关资源。「解除魔法」和「高等解除魔法」不依赖该资源。

0.3.2 已通过离线构建、配装、连咏规则及安装包检查。旧档迁移、实战结算和与 WorldCrawl 等大型模组共用的效果仍待游戏内验证。

### 本地构建

在 Windows 上准备支持 C# 11 的 .NET SDK、.NET Framework 4.8.1 开发环境、Python 3.10 或更新版本及装有 UMM 的游戏。在仓库根目录运行以下命令。构建只写入项目目录，安装包在 `outputs/`。

```powershell
.\build.ps1 -GameManaged "<游戏目录>\Wrath_Data\Managed"
```
