---
name: sts2-release
description: 杀戮尖塔 2 Mod 的发布收尾：清单字段定稿、版本号与 min_game_version、无 PCK 的打包形态、官方 ModUploader 工坊上传与更新流程、版本兼容与回滚。当任务是「打包」「上传工坊」「发布」「改版本号」「更新已发布 mod」时使用。
whenToUse: MVP 实机验证通过、准备给别人用时；或已发布、要发新版/修兼容时。
---

# 发布（单 DLL、无 PCK）

本工程**默认不打 PCK**：发布物就是 `DeckOverview.dll` + `DeckOverview.json`（`has_pck: false`）。

> 本机**有** Godot 编辑器（`D:/Godot_v4.5.1-stable_mono_win64/Godot_v4.5.1-stable_mono_win64.exe`），所以真要带自定义资源时 PCK 是可选项，不是必需项。
> 什么时候才需要 PCK：要随 mod 分发**自定义图片/音效/`.tscn` 场景**，或要把本地化 JSON 当 `res://` 资源加载。本工程的卡面来自游戏本体，不需要。

---

## 1. 清单定稿（`DeckOverview.json`）

```json
{
  "id": "DeckOverview",
  "name": "Deck Overview",
  "author": "<作者>",
  "description": "<一句话说清差异：不用点进原生牌组界面，热键唤出只读浮层 + 统计>",
  "version": "1.0.0",
  "has_pck": false,
  "has_dll": true,
  "dependencies": [],
  "affects_gameplay": false,
  "min_game_version": "0.114.0"
}
```

发布前逐条确认：

- [ ] `id` = 目录名 = dll 名（三者一致，否则加载不到）
- [ ] `version` 三段式，每次发布**必须递增**
- [ ] `has_pck: false`（我们没 pck）
- [ ] `affects_gameplay: false`（只读 UI，联机不参与 mod 比对）
- [ ] `min_game_version` 与实测版本对齐（本机 v0.114.0）
- [ ] `dependencies: []`（不依赖 BaseLib/RitsuLib；若将来加了，写**mod id + min_version** 并同步带宽说明）
- [ ] `description` 不吹牛：说清「只读、不改存档、不改 RNG」

---

## 2. 打包

```powershell
$out = "build/DeckOverview-1.0.0"
New-Item -ItemType Directory -Force $out | Out-Null
Copy-Item mod/bin/Release/net9.0/DeckOverview.dll $out/
Copy-Item mod/DeckOverview.json $out/
Compress-Archive -Path "$out/*" -DestinationPath "build/DeckOverview-1.0.0.zip" -Force
```

- **不要**把 `*.pdb` 放进发布包（含源码路径）。
- **不要**把 `refs/sts2.dll` / `0Harmony.dll` 打进包（那是游戏自带的，打进去反而会冲突）。
- 目录结构就是 `<ModId>/<ModId>.dll + <ModId>.json`，玩家解压到 `<游戏根>/mods/` 即可。

---

## 2.5 如果将来要带资源（PCK，可选）

```powershell
# 需要：project.godot（project/assembly_name 必须等于 AssemblyName）+ export_presets.cfg（binary_format/architecture="msil"）
& "D:/Godot_v4.5.1-stable_mono_win64/Godot_v4.5.1-stable_mono_win64_console.exe" --headless --path mod --export-pack "Windows" "../build/DeckOverview.pck"
```

- 清单改成 `has_pck: true`，发布目录变成 `<ModId>/<ModId>.dll + <ModId>.json + <ModId>.pck`。
- **PCK 不支持热重载**，改资源必须重启游戏/重打包。
- 本地化走资源时，构建必须 `Publish` 而不是 `Build`（`references/setup/skeleton-build.md` 的坑）。

---

## 3. 工坊上传（官方 ModUploader）

1. 下载 <https://github.com/megacrit/sts2-mod-uploader> 的 `ModUploader.exe`。
2. 首次运行会生成 `NewModWorkspace/`，重命名成 `DeckOverview/`。
3. 把发布文件放进 `Content/`（不压缩，直接放 dll + json）。
4. `workspace.json`：**只保留 `tags` 字段**，其余删掉（上传器会覆盖工坊上已填的内容；`tags` 在工坊无法修改，所以必须在这里写）。常用 tag：`QoL`、`English`、`schinese`。
5. 替换 `image.jpg`（**< 1MB**，否则上传失败）。
6. 在工作区目录执行 `ModUploader.exe upload -w DeckOverview`。

更新版：换 `Content/` 里的文件 →（可选）填 `workspace.json` 的 `changeNotes` → 再跑同一条命令（mod id 从 `mod_id.txt` 读）。

> 建议把上传命令固化成 `release.ps1`，别每次手敲。
> ⚠️ 上传器的 `dependencies` 写**工坊 ID 而不是 mod id**（与游戏清单里的 `dependencies` 语义不同），本工程为空，暂不涉及。

---

## 4. 版本兼容

- 本机基线：游戏 **v0.114.0**（`release_info.json`，commit `a7b9a9c0`）。
- 游戏有 `ModManager.HandleAssemblyResolveFailure`：mod 编译时用的 sts2.dll 版本不一致，运行期会被强制解析到当前版本。**这不是兼容保证**——只是不会因为版本号字符串不匹配而直接崩。
- 换游戏版本后必做：`dotnet build` → 实机 → 重点看 `NDeckViewScreen` / `NCardGrid` / `NCard` 相关调用是否还在（`tools/api-dump.ps1` 逐个核）。
- 兼容声明写在描述里，写清「适配 v0.114.0」，别写「全版本通用」。

---

## 5. 发布前自检（一条不过就别发）

- [ ] 实机：新开局 → 牌组面板卡数与原生牌组界面一致
- [ ] 实机：战斗中开合 10 次不崩、不掉帧、不误触出牌
- [ ] 实机：暂停/牌组/设置界面打开时让位
- [ ] 实机：`godot.log` 无 `DeckOverview` 相关 exception
- [ ] 干净环境验证：把 `mods/DeckOverview` 删掉重装一次（模拟别人第一次装）
- [ ] 发布包里没有 pdb / refs / 密钥 / 本机路径
- [ ] 版本号已递增，`changeNotes` 已写
- [ ] 上一版 zip 留档（回滚用）

---

## 6. 回滚

- 工坊：把上一版 `Content/` 放回、`version` 回退会不被允许 → 正确做法是**发一个新的更高版本号**，内容用旧版文件。
- 本地：`mods/DeckOverview/` 整个目录换回旧包即可（无存档依赖，回滚零风险）。
