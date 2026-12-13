# 《开拓者：正义之怒》英雄无敌装备 Mod

## 0.3.1.1 · 冥法连咏

[下载 0.3.1.1 安装包](https://github.com/cccccjjjjoker/wotr-heroes-equipment-mod/releases/download/v0.3.1.1/HeroesEquipmentMod-0.3.1.1.zip) · [更新日志](CHANGELOG.md) · [开发说明](docs/development.md) · [旧版资料](docs/README-before-0.3.0.md)

共 86 件装备，含 32 把随等级成长的王朝武器。装备详情显示七系共鸣的点数与奖励，已激活的效果也可在角色特性中查看。

### 鬼王 · 亡灵统御（8点）

「冥法连咏」只对自身鬼王共鸣达到 8 点的装备者生效，队友不共享。每场战斗一次。以标准动作成功施放一道五环及以上的死灵系法术，或一道任意环级的巫妖道途专属法术后，本轮内可用自由动作施放下一道四环及以下的任意学派法术。回合制限本人本回合，即时制限 6 秒游戏时间。两道法术均须来自法术书，照常消耗法术位与材料。

主模组的 Unity Mod Manager（UMM）面板默认勾选「启用冥法连咏」。关闭后仍保留友方不死生物强化和法术豁免难度等级加值。切换设置或换装不会重置本场次数。

### 安装、升级与回退

- **全新安装**　退出游戏，将安装包解压到 `Mods`。检查 `Mods/HeroesEquipmentMod/Info.json` 和同目录下的 `Expansion/`，启动后在 UMM 确认版本为 0.3.1.1。
- **从旧版升级**　先备份存档、模组和设置。将旧主包（含自定义目录）及独立二期 `HeroesEquipmentExpansion` 移出 `Mods`，再按上一步安装。保留已有的 `Settings.xml`，只让 UMM 加载一个主包。先用存档副本测试。
- **原独立连咏**　请关闭 `HeroesEquipmentChainCasting` 并重启游戏，已停用的目录可保留。同时启用时内置连咏暂停，独立版 1.0.0 仍依赖旧四件套。
- **回退**　退出游戏，移走新版，恢复原有模组、相关设置和升级前的存档。[0.3.0 正式版](https://github.com/cccccjjjjoker/wotr-heroes-equipment-mod/releases/tag/v0.3.0)

### 兼容与验证

《湮灭法杖》的「法师裂解术」需要 TabletopTweaks-Base 提供相关资源。「解除魔法」和「高等解除魔法」不依赖该资源。

0.3.1.1 已通过离线构建、配装、连咏规则及安装包检查。旧档迁移、实战结算和与 WorldCrawl 等大型模组共用的效果仍待游戏内验证。

### 本地构建

在 Windows 上准备支持 C# 11 的 .NET SDK、.NET Framework 4.8.1 开发环境、Python 3.10 或更新版本及装有 UMM 的游戏。在仓库根目录运行以下命令。构建只写入项目目录，安装包在 `outputs/`。

```powershell
.\build.ps1 -GameManaged "<游戏目录>\Wrath_Data\Managed"
```
