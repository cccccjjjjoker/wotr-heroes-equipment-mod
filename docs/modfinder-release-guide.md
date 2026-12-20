# 英雄无敌装备 · ModFinder 收录与 GitHub 发版规范

适用项目为 [HeroesEquipmentMod](https://github.com/cccccjjjjoker/wotr-heroes-equipment-mod)，使用 Unity Mod Manager（UMM）。本规范和项目的 `build.ps1` 配套使用。首次归档于 2026-12-14。

**日常发版只需做三件事**，保持主包 ID 不变，发布版本一致且带有安装包的 GitHub Latest 正式版，再核对社区清单和客户端。首次收录由 ModFinder 维护者处理。单独推送源码、标签或仓库里的 ZIP 不会更新 ModFinder 的下载地址。

## 1. 先判断当前进度

| 阶段 | 核验方法 | 下一步 |
|---|---|---|
| 已申请 | 查看 [Issue #177](https://github.com/Pathfinder-WOTR-Modding-Community/ModFinder/issues/177) 的回复和关联提交 | 已有申请时在原帖跟进，避免重复提交 |
| 已收录 | 在 [internal_manifest.json](https://github.com/Pathfinder-WOTR-Modding-Community/ModFinder/blob/main/ManifestUpdater/Resources/internal_manifest.json) 查找 `HeroesEquipmentMod`，核对 `Id.Id` 和仓库 | 已入表后，正常版本更新无需再提 Issue |
| 已同步 | 在 [generated_manifest.json](https://raw.githubusercontent.com/Pathfinder-WOTR-Modding-Community/ModFinder/main/ManifestUpdater/Resources/generated_manifest.json) 查找该 ID，核对 `Version.Latest.Version` 和 `Version.Latest.Url` | 应对应目标版本及其安装 ZIP |
| 客户端已验证 | 重启 ModFinder，搜索中文名或 `Heroes of Might and Magic`，用旧版副本验证更新 | 在 UMM 确认版本、单一主包和原设置。实测后再记录成功 |

**收录进度（2026-12-20）**　原申请 [#177](https://github.com/Pathfinder-WOTR-Modding-Community/ModFinder/issues/177) 已关闭。社区内部清单已收录 `HeroesEquipmentMod`，条目列出 153 件装备、32 把成长武器与 10 个共鸣系。每次发版后仍需单独核对生成清单与客户端。

## 2. 固定项目身份与命名

| 对象 | 项目约定 |
|---|---|
| 唯一主包 | `HeroesEquipmentMod`，类型 `UMM`，作者 `YG`。不要用目录别名或中文显示名作 ID |
| GitHub 来源 | `cccccjjjjoker/wotr-heroes-equipment-mod` |
| 版本号 | `HeroesEquipmentMod/Info.json` 的 `Version` 与 `src/HeroesEquipmentMod.csproj` 的 `Version` 相同，不带 v |
| 标签 | 在版本号前加小写 v，如 `v0.3.2` 或 `v0.3.2.1`。新版本应高于上一正式版 |
| 正式附件 | `HeroesEquipmentMod-<版本号>.zip`，例如 `HeroesEquipmentMod-0.3.2.zip`。只让一个附件匹配过滤器，优先将它作为首个附件 |
| ZIP 结构 | 单一顶层目录 `HeroesEquipmentMod/`，其下有 `Info.json`、`HeroesEquipmentMod.dll`、`data/`、`blueprints/` 和 `AssetBundles/`。从 0.3.6 起不再包含 `Expansion/`。不含个人设置和缓存 |
| 兼容关系 | 旧二期和独立连咏已合并，不分开收录。TabletopTweaks-Base 只为《湮灭法杖》的「法师裂解术」提供可选资源 |

[版本解析器](https://github.com/Pathfinder-WOTR-Modding-Community/ModFinder/blob/main/ModFinderClient/Mod/ModVersion.cs) 支持多段数字并去掉小写 v。[更新程序](https://github.com/Pathfinder-WOTR-Modding-Community/ModFinder/blob/main/ManifestUpdater/Program.cs) 优先读取 GitHub Latest。它会选择第一个匹配 `ReleaseFilter` 的附件，无匹配时回退到首个附件。不要让源码包、补丁包或文档抢占首位，也不要给它们使用相同命名。

## 3. 每次正式发版

### 0.3.6 覆盖升级

发行包只保留一个 HeroesEquipmentMod/ 目录。退出游戏并备份后，将 ZIP 解压到 Mods/，保留原有 Settings.xml 即可。旧主包内残留的 Expansion/ 不会被读取。早期单独安装的 HeroesEquipmentExpansion 仍需停用。覆盖模拟只验证本地加载路径，ModFinder 下载、UMM 加载与库存仍需实测。

### 构建与提交流程

- [ ] 核对上一正式版、远端 `main` 及目标标签。确认工作区没有误带的个人文件、备份和凭据。
- [ ] 同步版本号、README 下载链接、更新日志和升级说明。仅在确有变化时更新收录条目的展示信息。
- [ ] 在仓库根目录运行 `.\build.ps1 -GameManaged "<游戏目录>\Wrath_Data\Managed"`。检查编译、配装、补丁签名、蓝图标识、双语文本、ZIP 目录与 CRC。记录未实测项。
- [ ] 构建脚本会把同一份安装包写入 `outputs/` 和 `dist/`，核对两份哈希并保留历史包。仓库默认忽略 ZIP，必要时仅对本次安装包使用 `git add -f -- dist/<实际文件名>`。
- [ ] 复核暂存差异，从干净源码复建并比对 SHA-256。确认发布授权后提交，给同一提交打版本标签，推送主分支和标签。不得移动旧版标签或覆盖历史附件。

### 发布与回查

- [ ] 在目标标签上创建草稿。写明玩家可见的调整、升级步骤、可选依赖、离线验证和游戏内验证范围。首先上传本次 UMM 安装包。
- [ ] 核对 GitHub 附件名、字节数和 SHA-256。确认无误后公开为正式 Release，关闭 Pre-release 并设为 Latest。测试包不设为 Latest。
- [ ] 核对 [Latest](https://github.com/cccccjjjjoker/wotr-heroes-equipment-mod/releases/latest)、标签、提交和固定版本下载链接。下载链接格式为 `https://github.com/cccccjjjjoker/wotr-heroes-equipment-mod/releases/download/v<版本号>/HeroesEquipmentMod-<版本号>.zip`。
- [ ] 已收录时检查生成清单并重启客户端。尚未收录时记录 GitHub 发布结果与原申请状态，保留直接下载入口。

### 可复用的本地只读检查

在仓库根目录用 PowerShell 运行。自动从主包读取版本，检查两处版本号、两个 ZIP 的一致性和包内清单。此段不会安装、提交或联网，不能代替完整构建和远端核验。

```powershell
$ErrorActionPreference = 'Stop'
$info = Get-Content -LiteralPath 'HeroesEquipmentMod/Info.json' -Raw -Encoding UTF8 | ConvertFrom-Json
[xml]$project = Get-Content -LiteralPath 'src/HeroesEquipmentMod.csproj' -Raw -Encoding UTF8
$v = $info.Version
if ($info.Id -cne 'HeroesEquipmentMod' -or $v -notmatch '^\d+\.\d+\.\d+(\.\d+)?$' -or
    $project.SelectSingleNode('/Project/PropertyGroup/Version').InnerText -ne $v) {
    throw '主包 ID 或版本号不符合项目约定'
}
$name = "HeroesEquipmentMod-$v.zip"
$file = Get-Item -LiteralPath "dist/$name"
$hash = (Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash
if ($hash -ne (Get-FileHash -LiteralPath "outputs/$name" -Algorithm SHA256).Hash) {
    throw 'dist 和 outputs 安装包不一致'
}
Add-Type -AssemblyName System.IO.Compression.FileSystem
$zip = [System.IO.Compression.ZipFile]::OpenRead($file.FullName)
try {
    $entries = @($zip.Entries | Where-Object { $_.Name -eq 'Info.json' })
    if ($entries.Count -ne 1 -or $entries[0].FullName -cne 'HeroesEquipmentMod/Info.json' -or
        !$zip.GetEntry('HeroesEquipmentMod/HeroesEquipmentMod.dll')) {
        throw '请检查安装包目录和主 DLL'
    }
    if (@($zip.Entries | Where-Object { $_.FullName -notlike 'HeroesEquipmentMod/*' -or
        $_.FullName -like 'HeroesEquipmentMod/Expansion/*' }).Count -gt 0 -or
        !$zip.GetEntry('HeroesEquipmentMod/data/blueprints.lst') -or
        !$zip.GetEntry('HeroesEquipmentMod/data/vendors.json')) { throw '请检查单目录包结构' }
    $reader = [System.IO.StreamReader]::new($entries[0].Open())
    try { $packed = $reader.ReadToEnd() | ConvertFrom-Json } finally { $reader.Dispose() }
    if ($packed.Id -cne $info.Id -or $packed.Version -ne $v) { throw '包内 ID 或版本不一致' }
} finally { $zip.Dispose() }
[pscustomobject]@{ Tag = "v$v"; Asset = $name; Bytes = $file.Length; SHA256 = $hash } | Format-List
```

## 4. 首次收录与条目维护

以下为 2026-12-20 核对的社区内部清单条目。后续以社区合入的条目为准。不要把此 JSON 加入 UMM 的 `Info.json`，也无需作为 Release 附件发布。

```json
{
    "Name": "Heroes of Might and Magic Equipment",
    "Author": "YG",
    "Id": {
        "Id": "HeroesEquipmentMod",
        "Type": "UMM"
    },
    "Service": {
        "GitHub": {
            "Owner": "cccccjjjjoker",
            "RepoName": "wotr-heroes-equipment-mod"
        }
    },
    "About": "Adds 153 Heroes of Might and Magic items, including 32 level-scaling dynasty weapons and ten equipment resonance sets. Supports English and Simplified Chinese.",
    "HomepageUrl": "https://github.com/cccccjjjjoker/wotr-heroes-equipment-mod",
    "Tags": [
        "Content",
        "Gameplay",
        "Homebrew",
        "AI_Coded"
    ]
}
```

- `About` 是手工维护的摘要。装备数量、成长武器数量、共鸣系数或语言支持变化时，应复核并按需通过原 Issue 或清单 PR 更新。版本和长描述由更新程序生成，不在此条目里写死。
- 仓库迁移、主包 ID、安装包命名或依赖变化时，先检查社区条目及旧版升级路径。保留真实的作者、类型及[适用标签](https://github.com/Pathfinder-WOTR-Modding-Community/ModFinder/blob/main/ModFinderClient/Mod/Tag.cs)。
- 为其他项目复用时，替换项目名、作者、ID、仓库、正则、摘要、主页和标签。先按项目 ID、仓库名查重，再依照[官方收录说明](https://github.com/Pathfinder-WOTR-Modding-Community/ModFinder#for-mod-devs)申请。

## 5. 更新异常排查

| 现象 | 先查什么 |
|---|---|
| 搜不到 | 确认内部清单和生成清单都已有条目，清除客户端筛选，重启后按名称或作者查找 |
| GitHub 有新版，客户端仍显示旧版 | 确认 Latest 指向正式版并带有 ZIP，再看[同步任务运行记录](https://github.com/Pathfinder-WOTR-Modding-Community/ModFinder/actions/workflows/autoupdate.yml)。归档时[工作流](https://github.com/Pathfinder-WOTR-Modding-Community/ModFinder/blob/main/.github/workflows/autoupdate.yml)计划每两小时的第 7 分钟执行一次，内部清单变更也会触发。实际完成时间可能延迟 |
| 下载到错误文件 | 核对过滤器大小写、匹配数量、首附件及生成清单中的下载 URL |
| 更新后仍提示更新 | 比较标签去掉 v 后的版本、ZIP 内版本和实际加载的版本，检查重复 ID 与多层嵌套目录 |
| 更新后出现两个主包 | [安装器](https://github.com/Pathfinder-WOTR-Modding-Community/ModFinder/blob/main/ModFinderClient/Mod/ModInstaller.cs)按 ID 选择目标目录。先退出游戏和客户端，备份存档、旧模组与设置，再将冲突目录移出 Mods，确认只保留一个可加载的主包 |

**自定义目录迁移示例**　若在用主包是 `Mods/HeroesEquipmentMod030/`，而 `Mods/HeroesEquipmentMod/` 还留有已停用的一期文件，首次交给 ModFinder 更新前先分别备份两份目录，标明哪份在用。将旧目录完整移出 Mods，在干净的标准目录 `Mods/HeroesEquipmentMod/` 安装主包，恢复在用版本的 `Settings.xml`（如有）。旧二期与独立连咏保持停用。重启后在 UMM 检查实际版本，先用存档副本测试。回退时移走新包，恢复升级前的主包、相关设置和存档。

## 6. 每版留档模板

```text
日期 / 负责人 =
版本 / 标签 / 提交 =
Release 页面 / Latest 核验 =
附件名 / 字节数 / SHA-256 =
离线构建 / 干净复建 =
社区收录条目 / Issue 或 PR =
生成清单版本 / 下载地址 / 核对时间 =
客户端旧版 → 新版 / UMM 实际加载版本 =
实机已测 / 待测 / 已知问题 =
备份位置与回退方案（私有记录） =
```

未执行的检查填“未测”，未合入时填“待收录”。公开提交前移除私人路径、存档信息与凭据。
