# Deck Overview — 杀戮尖塔 2 牌组浮动面板

在对局中把**当前牌组**摆到屏幕上：左侧浮动面板、每行 5 张小卡、战斗中也能看，不打断操作。

> 只读 Mod：不写存档、不改 RNG、不改玩法判定（`affects_gameplay: false`）。

## 功能

- 进入对局自动出现（主菜单/无对局时隐藏）
- **拖动标题栏**移动面板，**拖右下角**缩放面板，卡牌大小随宽度自适应
- 卡面网格：固定 5 列，牌多了内部滚动（独立滚动条）
- 牌组变化（买卡/删卡/升级）自动刷新
- 暂停/牌组/设置等全屏界面打开时自动让位隐藏
- 面板外完全透传鼠标，不挡战场操作

## 安装

1. 下载 release 里的 `DeckOverview.zip`
2. 解压到 `<游戏根>/mods/`，得到 `mods/DeckOverview/DeckOverview.dll` + `DeckOverview.json`
3. 启动游戏，进对局即可看到

仅支持 **v0.114.0**（`min_game_version: 0.114.0`）。

## 从源码构建

```powershell
./tools/build.ps1 -Configuration Release   # 构建 + 部署到 mods/
./tools/dev.ps1                            # 构建 + 部署 + 启动游戏 + 抓日志
```

> 构建前需要清掉 `MSBuildExtensionsPath` 环境变量（本机它指向 VS2022 BuildTools 会让 `dotnet restore` 失败），`tools/build.ps1` 已处理。

## 实现要点（给后来者）

- 工程用 `Godot.NET.Sdk/4.5.1` 单 DLL：只有这个 SDK 下 Godot 源生成器才会为 `Control` 子类生成 `_Ready`/`_Process`/`_GuiInput` 注册代码
- 卡面用 `NCard.Create(model, ModelVisibility.Visible)`；**卡是以节点原点为中心绘制的**（`card.tscn` 里子节点偏移 -138..162 / -199..223），所以 `Position` 要给格子中心，`Body.Size` 恒为 `(0,0)` 是正常的
- `UpdateVisuals(...)` 必须在**入树之后**调用（方法开头 `if (!IsNodeReady()) return;`），否则卡面文字停在场景占位符
- 详细踩坑与 API 证据见 [AGENTS.md](AGENTS.md) 与 `.agents/skills/`

## 许可

MIT
