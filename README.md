# 《开拓者：正义之怒》英雄无敌装备 Mod

## 0.3.0 共鸣测试版

[下载安装包](https://github.com/cccccjjjjoker/wotr-heroes-equipment-mod/raw/refs/heads/main/dist/HeroesEquipmentMod-0.3.0.zip) · [更新日志](CHANGELOG.md) · [旧版资料](docs/README-before-0.3.0.md)

一期与二期共 86 件装备合并为一个 Unity Mod Manager 模组。装备详情显示共鸣信息，已激活的奖励可在角色特性中查看。此版通过离线检查，旧档迁移和战斗效果仍待游戏内验证。

### 从旧版升级

1. 退出游戏，备份存档和原有模组目录。
2. 将 Mods 中的 HeroesEquipmentMod 和 HeroesEquipmentExpansion 整个移到 Mods 以外。请勿保留独立二期目录，避免重复加载。独立的连锁施法模组未合并。
3. 将安装包解压到 Mods，确认目录为 Mods/HeroesEquipmentMod/Info.json，二期数据位于同一模组内的 Expansion 子目录。
4. 在 Unity Mod Manager 确认版本为 0.3.0，用旧档副本核对装备、特性和换装后的点数。回退时移走新版，恢复原有目录及升级前的存档。

### 本地构建

Windows 下需要支持 C# 11 的 .NET SDK、.NET Framework 4.8.1 开发环境、Python 3 和已安装 Unity Mod Manager 的游戏。用 PowerShell 在仓库根目录执行以下命令，将游戏目录替换为本机路径。

```powershell
.\build.ps1 -GameManaged "<游戏目录>\Wrath_Data\Managed"
```

根目录 src 为合并版源码，基于一期 0.1.19 和二期 0.2.5 的本地程序集还原并修改。两个旧项目目录提供数据和资源，其中的旧版源码不参与合并版编译。构建脚本会检查压缩包、蓝图引用、文本与配装测试，成功后将安装包写入 outputs。
