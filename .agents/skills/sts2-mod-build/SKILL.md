---
name: sts2-mod-build
description: 杀戮尖塔 2 Mod 的工程骨架与落地闭环：Godot.NET.Sdk 与 Microsoft.NET.Sdk 两条路线怎么选、csproj 引用与自动部署、mod 清单 JSON、一条命令构建/启动/抓日志（tools/build.ps1、tools/dev.ps1）、控制台与日志定位、IDE 热重载边界。当任务是「建工程」「编译不过」「mod 不出现」「怎么装进游戏」「看日志」「改清单」时使用。
whenToUse: 需要新建/修改 DeckOverview 的 .csproj、DeckOverview.json、refs 引用、部署路径，或游戏里看不到 mod、启动报错、需要看 godot.log 时。
---

# STS2 Mod 工程骨架与落地

目标：**改一行代码 → 30 秒内在游戏里看到它**。这条链断在哪，先修哪，不要跳去写业务。

---

## 0. 本机事实（2026-12-08 实测，勿猜）

| 项 | 值 |
|---|---|
| 游戏根 | `D:/steam/steamapps/common/Slay the Spire 2` |
| 版本 | v0.114.0（`release_info.json`，commit `a7b9a9c0`） |
| 引擎 | MegaDot v4.5.1.m.14.mono.custom_build（`godot.log:1`） |
| 托管 DLL | `<游戏根>/data_sts2_windows_x86_64/{sts2.dll, 0Harmony.dll, GodotSharp.dll}` |
| mods | `<游戏根>/mods/<ModId>/`（**可执行文件旁**，引擎自己找；`sts2.xml:95429`） |
| `user://` | `C:/Users/xuwenjie/AppData/Roaming/SlayTheSpire2/`（`logs/`、`mod_configs/`、`localization_override/`、`steam/<id>/settings.save`） |
| 游戏日志 | `C:/Users/xuwenjie/AppData/Roaming/SlayTheSpire2/logs/godot.log`（+ 按时间轮转的同目录文件） |
| 工坊内容（只读参考） | `D:/steam/steamapps/workshop/content/2868840/`（BaseLib 3737335127、RitsuLib 3747602295、QuickRestart 3737322022、CombatSolver 3790899961、ModLaunchManager 3788556097 …） |
| SDK | `dotnet` 10.0.303（也有 9.0.321）；`net9.0` 是游戏目标框架，别写 net10 |
| Steam 根（注册表） | `HKCU/Software/Valve/Steam` 的 `SteamPath` = `d:/steam`；卸载项 `InstallLocation` 是**空的**，别只靠它探测 |

> **Godot 编辑器有**：`D:/Godot_v4.5.1-stable_mono_win64/Godot_v4.5.1-stable_mono_win64.exe`（4.5.1.stable.mono.official，另有 `_console.exe`）。
> NuGet 已缓存 `godot.net.sdk` / `godot.sourcegenerators` / `godotsharp` / `godotsharpeditor` 4.5.1，可离线构建。
> 但本机仍**没有**任何 `project.godot` / `export_presets.cfg` / `*.pck` 模板，所以默认仍走单 DLL（`has_pck: false`）；PCK 只在真的要带自定义资源时才做。

### 0.1 构建前必做（否则 100% 失败）

本机 `MSBuildExtensionsPath` 被设成 VS2022 BuildTools 的路径，会让**任何** `dotnet` 项目 restore 失败：

```
error : Invalid restore input. Missing required property 'OutputPath' for project type 'PackageReference'.
```

```powershell
Remove-Item env:MSBuildExtensionsPath -ErrorAction SilentlyContinue   # 只影响当前进程
# 或者直接用仓库的 tools/build.ps1，它已经处理了
```

> 这不是本项目的 bug：在 `%TEMP%` 里 `dotnet new console` 也一样失败（已实测）。IDE 里构建同样中招，建议把系统环境变量删掉。

---

## 1. 工程骨架（可照抄）

### 1.1 目录

```
mod/
  DeckOverview.csproj
  DeckOverview.json          # 清单，文件名 = AssemblyName
  local.props                # 本机路径，不提交
  refs/                      # 3 个 dll，不提交（.gitignore）
  src/Entry.cs
  src/Data/  src/Ui/  src/Interop/
```

### 1.2 csproj

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <Import Project="./local.props" Condition="Exists('./local.props')" />
  <PropertyGroup>
    <TargetFramework>net9.0</TargetFramework>
    <AssemblyName>DeckOverview</AssemblyName>
    <RootNamespace>DeckOverview</RootNamespace>
    <Nullable>enable</Nullable>
    <LangVersion>latest</LangVersion>
    <ImplicitUsings>disable</ImplicitUsings>
    <EnableDefaultCompileItems>false</EnableDefaultCompileItems>
    <CopyLocalLockFileAssemblies>false</CopyLocalLockFileAssemblies>
    <NoWarn>$(NoWarn);MSB3270;CS8632</NoWarn>
    <Sts2RefsDir Condition="'$(Sts2RefsDir)' == ''">refs</Sts2RefsDir>
  </PropertyGroup>

  <ItemGroup>
    <Compile Include="src/**/*.cs" />
  </ItemGroup>

  <ItemGroup>
    <Reference Include="sts2"><HintPath>$(Sts2RefsDir)/sts2.dll</HintPath><Private>false</Private></Reference>
    <Reference Include="GodotSharp"><HintPath>$(Sts2RefsDir)/GodotSharp.dll</HintPath><Private>false</Private></Reference>
    <Reference Include="0Harmony"><HintPath>$(Sts2RefsDir)/0Harmony.dll</HintPath><Private>false</Private></Reference>
  </ItemGroup>

  <!-- 编译后自动部署：refs 缺失时不要报 MSB3243 崩掉，用 Condition 兜住 -->
  <Target Name="DeployMod" AfterTargets="Build" Condition="Exists('$(Sts2ModsDir)')">
    <MakeDir Directories="$(Sts2ModsDir)/DeckOverview" />
    <Copy SourceFiles="$(TargetPath)" DestinationFolder="$(Sts2ModsDir)/DeckOverview/" />
    <Copy SourceFiles="$(MSBuildProjectDirectory)/DeckOverview.json" DestinationFolder="$(Sts2ModsDir)/DeckOverview/" />
    <Copy SourceFiles="$(TargetDir)$(TargetName).pdb" DestinationFolder="$(Sts2ModsDir)/DeckOverview/" Condition="Exists('$(TargetDir)$(TargetName).pdb')" />
  </Target>
</Project>
```

### 1.3 `mod/local.props`（本机专用，进 .gitignore）

```xml
<Project>
  <PropertyGroup>
    <Sts2Dir>D:/steam/steamapps/common/Slay the Spire 2</Sts2Dir>
    <Sts2DataDir>$(Sts2Dir)/data_sts2_windows_x86_64</Sts2DataDir>
    <Sts2ModsDir>$(Sts2Dir)/mods</Sts2ModsDir>
  </PropertyGroup>
</Project>
```

> 换机器 / CI：`dotnet build -p:Sts2RefsDir=<dir> -p:Sts2ModsDir=<dir>` 覆盖，不改 csproj。
> 不要用 `sts2.publicized.dll`（参考工程用的是它，但那是他们自己 publicize 过的产物；本机只有原版 dll）。

### 1.4 把 3 个 dll 拷进 `refs/`

```powershell
$data = "D:/steam/steamapps/common/Slay the Spire 2/data_sts2_windows_x86_64"
New-Item -ItemType Directory -Force mod/refs | Out-Null
Copy-Item "$data/sts2.dll","$data/0Harmony.dll","$data/GodotSharp.dll" mod/refs/
```

### 1.5 用哪个 SDK（2026-12-08 实测，别再纠结）

| | `Godot.NET.Sdk/4.5.1`（**默认**） | `Microsoft.NET.Sdk`（回退） |
|---|---|---|
| 源生成器 | **跑** → 可子类化 `Node`/`Control`，`_Ready`/`_Process`/`_GuiInput`/`_Draw` 都能用 | 不跑 → 只能内置节点 + `Callable.From` |
| 需要 `project.godot` | **不需要**（实测 `dotnet build` 直接出 dll） | 不需要 |
| GodotSharp 引用 | 由 SDK 的 NuGet 包提供 | 手动 `HintPath` 引游戏目录里的 |
| 输出目录 | `.godot/mono/temp/bin/<Config>/` | `bin/<Config>/net9.0/` |
| 运行期风险 | 脚本登记未在游戏内验证（Spike 0） | 无（SpireAdvisor 已实证） |

`Godot.NET.Sdk` 版 csproj（**当前默认**，已用它编译过真实游戏 API）：

```xml
<Project Sdk="Godot.NET.Sdk/4.5.1">
  <PropertyGroup>
    <TargetFramework>net9.0</TargetFramework>
    <AssemblyName>DeckOverview</AssemblyName>
    <Nullable>enable</Nullable>
    <EnableDefaultCompileItems>false</EnableDefaultCompileItems>
    <GodotDisabledSourceGenerators>GodotPluginsInitializer</GodotDisabledSourceGenerators>
    <CopyLocalLockFileAssemblies>false</CopyLocalLockFileAssemblies>
    <Sts2DataDir>D:/steam/steamapps/common/Slay the Spire 2/data_sts2_windows_x86_64</Sts2DataDir>
  </PropertyGroup>
  <ItemGroup>
    <Compile Include="src/**/*.cs" />
  </ItemGroup>
  <ItemGroup>
    <Reference Include="sts2"><HintPath>$(Sts2DataDir)/sts2.dll</HintPath><Private>false</Private></Reference>
    <Reference Include="0Harmony"><HintPath>$(Sts2DataDir)/0Harmony.dll</HintPath><Private>false</Private></Reference>
  </ItemGroup>
  <Target Name="DeployMod" AfterTargets="Build" Condition="Exists('$(Sts2ModsDir)')">
    <MakeDir Directories="$(Sts2ModsDir)/DeckOverview" />
    <Copy SourceFiles="$(TargetPath)" DestinationFolder="$(Sts2ModsDir)/DeckOverview/" />
    <Copy SourceFiles="$(MSBuildProjectDirectory)/DeckOverview.json" DestinationFolder="$(Sts2ModsDir)/DeckOverview/" />
  </Target>
</Project>
```

要点：

- **不要再引 `GodotSharp.dll`**（SDK 已带 4.5.1，双引会撞类型）；游戏目录那份只在回退方案里用。
- `GodotDisabledSourceGenerators=GodotPluginsInitializer`：不生成「引擎启动时注册程序集」的初始化器（我们不是在跑一个 Godot 游戏）。
- 想看看生成器到底产出了什么：临时加 `<EmitCompilerGeneratedFiles>true</EmitCompilerGeneratedFiles>` + `<CompilerGeneratedFilesOutputPath>generated</CompilerGeneratedFilesOutputPath>`，看 `generated/Godot.SourceGenerators/`（`tools/spike-godot-sdk/` 就是这么取证的）。
- 若要带自定义资源（图标/`.tscn`/本地化 JSON 当资源）：才需要 `project.godot` + `export_presets.cfg` + 编辑器导出，见 `sts2-release`。

---

## 2. 清单 JSON（`DeckOverview.json`）

```json
{
  "id": "DeckOverview",
  "name": "Deck Overview",
  "author": "<作者>",
  "description": "Read-only in-game preview of the current deck.",
  "version": "0.1.0",
  "has_pck": false,
  "has_dll": true,
  "dependencies": [],
  "affects_gameplay": false,
  "min_game_version": "0.114.0"
}
```

字段规则（`references/setup/mod-manifest.md` + 本机 8 份实物清单）：

- **文件名必须等于 `AssemblyName`**（`DeckOverview.json` ↔ `DeckOverview.dll`）。
- `version` 必须是三段语义化版本（`0.1.0`）；本机既有清单里 `1.7.4` 与 `v2.0.0` 都被接受，但**别试 `0.1`**。
- `affects_gameplay: false` → 进「不影响玩法」名单，联机不参与 mod 比对（`sts2.xml:95368-95377`）；只读 UI mod 必须是 false。
- **未知字段会被保留、不会解析失败**（`Modelib.Runtime.AlphaDefect.json` 带自造字段仍加载）。
- 清单只放「元数据」。**本地化 JSON 不放这里**（见 §6）。

---

## 3. 编译 + 部署 + 确认「游戏真的加载了」

```powershell
./tools/build.ps1 -Configuration Release
# 期望：mods/DeckOverview/{DeckOverview.dll, DeckOverview.json}
# 直接 dotnet build 会在 restore 阶段失败（见 §0.1）
Get-ChildItem "D:/steam/steamapps/common/Slay the Spire 2/mods/DeckOverview"
```

确认加载的三条独立证据（缺一条都别宣称「装好了」）：

1. `.../AppData/Roaming/SlayTheSpire2/steam/<steamid>/settings.save` 里出现 `"id": "DeckOverview"` 且旁边 `"source": "mods_directory"`；
2. 游戏内 mod 列表 / 设置页能看到它，且没有报错条；
3. `godot.log` 里没有 `Failed to load mod` / `DeckOverview` 相关 exception。

> 反证法：加 `--nomods` 启动，mod 应当消失。消失不了说明你看的不是这个安装目录。

---

## 4. 启动与调试

```powershell
# 从 Steam 启动最省事。命令行直启时 Steam 初始化会失败，需要在游戏根放 steam_appid.txt
"2868840" | Set-Content "D:/steam/steamapps/common/Slay the Spire 2/steam_appid.txt" -Encoding ascii
& "D:/steam/steamapps/common/Slay the Spire 2/SlayTheSpire2.exe"
# 或绕过 Steam：  --force-steam=off
```

游戏内：

- `~` 开控制台（**只有加载了 mod 才有**）。
- `open logs` 直接打开日志目录；`open root` / `open saves` / `open loc-override` 同理。
- `log <类型> <级别>`（`verydebug`/`debug`/`info`/`warn`/`error`）调输出。
- `dump` 把所有 model id 打到控制台 + 日志（查 id 用）。
- `instant` 跳过动画延迟（测 UI 反复开关很省时间）。

### 热重载边界（别对外承诺错）

- 代码热重载 **只**来自 IDE 的 .NET Debug Hot Reload（VSCode `Csharp › Experimental › Debug: Hot Reload`；Rider `Debug` 模式 + 🔥）。
- **不能增删函数/字段**，只适合改方法体。
- **PCK 资源不支持热重载**；本工程无 PCK，所以改 `src/**` 就能热重载，改清单 JSON 必须重启游戏。
- 断点调试需要 `.pdb` 一起拷进 mods（csproj 已处理），且 Debug 配置 `Optimize=false` + `DebugType=portable`。

---

## 4.5 开发环：自动到哪一步（先看这张表再动手）

| 环节 | 谁做 | 怎么做 |
|---|---|---|
| 编译 | **自动** | `./tools/build.ps1`（已处理 `MSBuildExtensionsPath`） |
| 部署 | **自动** | csproj 的 `DeployMod` Target 写进 `<游戏根>/mods/DeckOverview/` |
| 启动游戏 | **自动** | `./tools/dev.ps1`（自动补 `steam_appid.txt=2868840`，或 `-ForceSteamOff`） |
| 抓日志 | **自动** | `./tools/dev.ps1 -Tail 60` 只打印含 `DeckOverview` / `Exception` 的行 |
| 进一局 | **人**（或 dev 模式用假牌组绕过） | 点「继续游戏」；布局验证可用 `ModelDb.AllCards` 在主菜单渲卡 |
| 看观感/手感 | **人** | 侧栏挡不挡手牌、折叠顺不顺、战斗中掉不掉帧 |

一句话：**不用手动拷 mod，也不用手动开游戏**；人只需要「点进一局」和「最后看一眼」。

---

## 5. 日志读法（最快的排错入口）

```powershell
$log = "C:/Users/xuwenjie/AppData/Roaming/SlayTheSpire2/logs/godot.log"
Select-String -Path $log -Pattern "DeckOverview|Exception|Failed to load" | Select-Object -Last 40
```

- 游戏自身日志与 mod 自建日志**分开放**：参考工程把 mod 日志写到 `OS.GetUserDataDir()/logs/<ModId>/`（`CombatSolver/src/Runtime/Entry.cs:43`）。本工程照此办。
- `godot.log` 只在进程退出/轮转时完整落盘，排查时优先看 mod 自己的日志。

---

## 6. 本地化（本工程走「嵌入资源」）

本机没有任何 PCK 模板，且 `skeleton-build.md` 明确「本地化是资源文件，必须 Publish 才生效」。所以：

- **不学** `<ModId>/localization/<lang>/x.json` 这套（那套要 PCK 挂载）。
- **学** `CombatSolver.csproj:51` 的做法：`<EmbeddedResource Include="src/Ui/Loc.zhs.json" LogicalName="DeckOverview.Loc.zhs.json" />`，运行时用 `Assembly.GetManifestResourceStream` 读。
- 语言码是**三字母**：`zhs`（简中）、`eng`（英）——不是 `zh-CN`/`en`。本机游戏语言实测 `"language": "zhs"`。
- 想跟游戏语言同步：读 `LocManager.Instance?.Language`（参考工程 `Entry.cs:146`）。

---

## 7. 坑（按踩到概率排序）

| 症状 | 原因 | 处理 |
|---|---|---|
| `dotnet build` 报找不到 sts2 / MSB3243 | `refs/` 空 | 按 §1.4 拷 3 个 dll；`Private=false` 防止被拷进输出 |
| restore 报 `Missing required property 'OutputPath'` | 机器上的 `MSBuildExtensionsPath` | 见 §0.1，清掉环境变量或用 `tools/build.ps1` |
| 找不到产物 dll | 用了 `Godot.NET.Sdk`，输出不在 `bin/` | 去 `.godot/mono/temp/bin/<Config>/` 找 |
| 编译过、游戏里没有 | 清单名 ≠ dll 名 / 放错目录 / `has_dll:false` | 三处对齐；放 `<游戏根>/mods/<Id>/` |
| 启动就闪退或 mod 全不加载 | 直接命令行启动、没有 `steam_appid.txt` | 放 `2868840` 或 `--force-steam=off` |
| `~` 打不开控制台 | 没有加载任何 mod（控制台随 mod 加载启用） | 先修加载 |
| 改了代码没变化 | 只 Build 没重启 / 拷贝目标没触发 / 开了两个安装目录 | 看 `Target` 输出与文件时间戳 |
| 断点不命中 | 没拷 pdb / Release 配置 | Debug + `DebugType=portable` + 拷贝 pdb |
| 打包给别人后本地化不生效 | 本地化走了 PCK 但只给 dll | 改嵌入资源，或补 pck（本工程不用 pck） |

---

## 8. 收工自检（逐条打勾才回复「完成」）

- [ ] `dotnet build -c Release` 零 error（warn 记录在案）
- [ ] 部署目录里 dll + json 时间戳是刚刚
- [ ] 实机启动过，mod 列表可见、无报错
- [ ] `godot.log` 无 `DeckOverview` 相关 exception
- [ ] 未提交 `refs/*.dll`、`bin/`、`obj/`、`local.props`、`*.pdb`
- [ ] 若改了清单：`version` 已 bump 且三段式
