# Deck Overview — 杀戮尖塔 2 牌组浮动面板

在对局中把**当前牌组**摆到屏幕上：左侧浮动面板，战斗中也能看，不打断操作。

## 功能

- 进入对局自动出现（主菜单 / 无对局时隐藏），默认 7 列、紧贴遗物行下方
- **拖动标题栏**移动面板，**拖动右下角**缩放面板
- 卡牌随面板宽度自适应：卡宽 50–80px，列数 3–12 自动切换，最后一行居中
- 牌多了在面板内滚动（独立滚动条）
- 牌组变化（买卡 / 删卡 / 升级）自动刷新
- **英雄让位**（标题栏右侧 `让位` 开关，默认开，仅单人）：面板变宽时自动把英雄右移，避免被挡住；可关掉
- 暂停、牌组、设置等全屏界面、以及**展开地图**时自动让位隐藏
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

## 许可

MIT
