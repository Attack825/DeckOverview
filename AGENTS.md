# AGENTS.md — DeckOverview（杀戮尖塔 2 · 牌组预览 Mod）

> 本文件是本工作区的 **AI 总契约**。每次会话开始先读它。
> 与用户当次指令冲突时以用户为准，并在回复里显式写明「偏离了本文第 N 条」。

---

## 0. 一句话

做一个**只读**的杀戮尖塔 2（Slay the Spire 2）Mod：在对局中于**屏幕左侧浮动**一个可拖动的牌组面板，**每行 5 张小卡**、间距紧凑，战斗中也能直接看到**自己当前的牌组**，不必点进原生牌组界面。

**当前状态（2026-12-08 12:30）**：Spike 0 与 Spike 1 已在游戏内验证通过（见 §2.2）；`mod/src` 已有可编译可运行的探针面板（左侧、可拖动、5 列、0.22 倍卡面）。
**卡在部署**：游戏正在运行、dll 被占用 → 需要关掉游戏后 `./tools/dev.ps1`（或 `./tools/handoff.ps1` 等退出后自动部署）。

---

## 1. 技术事实基线（已核实，不要再猜）

| 项 | 值 |
|---|---|
| 游戏版本 | **v0.114.0**（`release_info.json`：commit `a7b9a9c0`，2026-11-25） |
| 游戏根 | `D:/steam/steamapps/common/Slay the Spire 2` |
| 托管 DLL 目录 | `<游戏根>/data_sts2_windows_x86_64` → `sts2.dll`(10.7 MB)、`0Harmony.dll`、`GodotSharp.dll` |
| API 文档（**正向**索引） | `<游戏根>/data_sts2_windows_x86_64/sts2.xml`（6.1 MB） |
| mods 目录 | `<游戏根>/mods/<ModId>/` → `<ModId>.dll` + `<ModId>.json`（可带任意子目录） |
| 已装 mod 活体样本 | `<游戏根>/mods/SpireAdvisor/`（v1.7.4，单 DLL、无 pck、带 vocab/ 与 server/ 子目录） |
| 本机最好的单 DLL UI mod 参考源码 | `D:/Project/CompetitionProject/SpireAgent/Slay the Spire 2/spire-advisor/mod/` |
| 技能文档库（24 模块） | `D:/Project/CompetitionProject/SpireAgent/ModProject/slay-the-spire-2-mod-skill/references/` |
| 教程库（中文，RitsuLib/BaseLib/Basics/Visuals） | `D:/Project/CompetitionProject/SpireAgent/ModProject/SlayTheSpire2ModdingTutorials/` |
| 工具链 | `dotnet` **10.0.303**（`C:/Program Files/dotnet/dotnet.exe`）；无 ILSpy CLI |
| **Godot 编辑器** | `D:/Godot_v4.5.1-stable_mono_win64/Godot_v4.5.1-stable_mono_win64.exe`（`4.5.1.stable.mono.official`，另有 `_console.exe`） |
| NuGet（已缓存可离线） | `godot.net.sdk` / `godot.sourcegenerators` / `godotsharp` / `godotsharpeditor` 全 **4.5.1** |
| ⚠️ **构建陷阱** | 本机 `MSBuildExtensionsPath` 指向 VS2022 BuildTools，会让**任何** `dotnet restore` 报 `Invalid restore input. Missing required property OutputPath`；构建前必须清掉（`tools/build.ps1` 已处理） |

> 路径在本文件里统一用正斜杠书写，PowerShell / MSBuild 都接受。

> ⚠️ `sts2.xml` 只收录**带 XML 注释的成员**。查不到 ≠ 不存在。
> 「代码里要用的 API 是否真实存在」一律走 §8 + `sts2-api-verify` 技能，不靠记忆、不靠猜。

---

## 2. 已核实的 API 锚点（可直接用）

| 类型 / 成员 | 用途 | 证据 |
|---|---|---|
| `MegaCrit.Sts2.Core.Nodes.Screens.NDeckViewScreen` | **原生牌组界面**（"the screen used to view the player`s deck"），自带按获得顺序/类型/费用/字母排序 | `sts2.xml:47609` |
| `MegaCrit.Sts2.Core.Nodes.Screens.NSimpleCardsViewScreen` | 原生只读卡牌列表界面（如潘多拉魔盒预览），带确认按钮 | `sts2.xml:48394` |
| `MegaCrit.Sts2.Core.Nodes.Screens.Capstones.NCapstoneContainer` | 全屏界面容器，`.InUse` / `.CurrentCapstoneScreen` | `sts2.xml:30279`；参考工程 `Scanner.cs:182`、`AutoPlay.cs:307` |
| `MegaCrit.Sts2.Core.Nodes.TopBar.NTopBarDeckButton` | 顶栏**牌组按钮**（最自然的唤出入口） | `sts2.xml:62185` |
| `MegaCrit.Sts2.Core.Nodes.CommonUi.NTopBar`（`.RightContainer` / `.Timer`） | 顶栏，可插自绘节点 | `sts2.xml:13858`；参考工程 `TopBarWinRate.cs:130-200` |
| `MegaCrit.Sts2.Core.Nodes.Cards.NCardGrid` / `NGridCardHolder` / `NPreviewCardHolder` / `NCard` | 卡牌网格 / 卡托 / 只读预览卡 / 卡节点 | `sts2.xml:2805 / 1418 / 1862 / 2147` |
| `RunManager.Instance.DebugOnlyGetState()` | 拿当前 `RunState`（战斗内外都可用） | `sts2.xml:107112`；参考工程 `Advisor.cs:202,380` |
| `CombatManager.DebugOnlyGetState()` | 拿当前 `CombatState`（牌堆/回合信息） | `sts2.xml:83765` |
| `FontManager.GetSubstituteFont(lang, FontType)` | 中文等字体替换（自绘 UI 必用） | `sts2.xml:94265`；`Entry.cs:169-170` |
| `ModInitializerAttribute` | mod 入口；**没有它**时游戏会自动 `Harmony.PatchAll` | `sts2.xml:95243` |
| `Player.Deck.Cards` / `PileType.Deck.GetPile(player).Cards` | 牌组卡列表（`IReadOnlyList<CardModel>`） | 参考工程 `Rooms.cs:346`、`CardSelect.cs:49` |

### 2.1 第二轮核实（反射实测，`tools/api-dump.ps1` 可复现）

数据层：

- `player.Deck.Cards` → `IReadOnlyList<CardModel>`；等价 `CardPile.Get(PileType.Deck, player)`（**static**）。`PileType` 顺序：`None, Draw, Hand, Discard, Exhaust, Play, Deck`（Deck = 6）。
- 战斗中其它堆：`player.PlayerCombatState.{Hand, DrawPile, DiscardPile, ExhaustPile, PlayPile}`（都是 `CardPile`）。
- **变化通知是事件，不用轮询**：`CardPile` 有 `ContentsChanged`、`CardAdded`、`CardRemoved`、`CardAddFinished`、`CardRemoveFinished`（`Action` / `Action<CardModel>`）。原生 `NDeckViewScreen._EnterTree` 就是这么订的。

`CardModel` 的显示字段（全部实测存在）：`Title`(string)、`Description`(LocString)、`Portrait`/`BigPortrait`(Texture2D)、`Type`(CardType)、`Rarity`(CardRarity)、`EnergyCost`(CardEnergyCost)、`CurrentStarCost`、`IsUpgraded`、`CurrentUpgradeLevel`、`MaxUpgradeLevel`、`Keywords`、`Tags`、`DynamicVars`。

渲染层（**M1 的关键**）：

- 单卡：`NCard.Create(CardModel card, ModelVisibility visibility)`（public），从 `NodePool` 取。`NCard.InitPool()` 也是 public，但**对局期间池已由游戏初始化**——先别自己调，Spike 1 里验一次「不调能否取到卡」。
- `ModelVisibility` 在 `MegaCrit.Sts2.Core.Entities.UI`（不是 Models）。
- 网格：`NCardGrid.SetCards(IReadOnlyList<CardModel>, PileType, List<CardModel> sortingPriority, Task taskToWaitOn)` + `ClearGrid()` + `GetCardNode(card)`。原生牌组界面就是 `_grid.SetCards(_cards, _pile.Type, _sortingPriority, null)`。
- 负号坑：`TestMode.IsOn` 为真时，`NCard.Create` 与 `NDeckViewScreen.ShowScreen` **都直接返回 null**。
- 只读交互：`NCard` 自身**没有**任何输入回调；点击/拖拽都在 `NCardHolder`（`SetClickable(false)` 即禁用，字段 `_isClickable`）。

原生界面可复用（省一大截 UI 工作量）：

- `NDeckViewScreen.ShowScreen(Player)` —— **public static**，内部 `PackedScene.Instantiate()` → `NCapstoneContainer.Instance.Open(screen)`。
- `NSimpleCardsViewScreen.ShowScreen(List<CardModel> cards, LocString infoText)` —— 传任意卡列表 + 标题，得到原生只读卡网格（潘多拉预览同款）。

入口与挂载：

- 顶栏：`NTopBar.Deck`（类型 `NTopBarDeckButton`），原生热键 action = `mega_view_deck_and_tab_left`；`OnRelease` 里是「开则关、关则开」。
- 顶层：`NGame.Instance`（`RootSceneContainer` / `CurrentRunNode` / `GameStartupComplete`）；`NRun.Instance.GlobalUi`（`TopBar` / `Overlays` / `CapstoneContainer`）。
- 自建层：挂 `SceneTree.Root` 下新建 `CanvasLayer`，本机既有先例 Layer = 89 / 90 / 95。

### 2.2 游戏内实测结论（2026-12-08，探针跑出来的，不是推断）

| 结论 | 证据 |
|---|---|
| **`Godot.NET.Sdk` 编出的 `Control` 子类，在游戏里 `_Ready` / `_Process` / `_GuiInput` 真的会被调用** | `spike0.log`：`>>> SpikePanel._Ready CALLED`、`_Process frame=1/30/120` |
| `NCard.Create(card, ModelVisibility.Visible)` 在主菜单就能用，**不必调 `InitPool`** | `NCard.Create -> NCard card=好勇斗狠 cost=1`，`TestMode.IsOn=False` |
| 卡面原始尺寸 `NCard.defaultSize = (300, 422)` | `_Ready` 日志 |
| **`NCard.Size` 设了不生效（恒为 0,0），`Scale` 才生效** | `GetCurrentSize()=(72,101.28)` @ `scale=0.24` → 缩卡只能用 `Scale` |
| **`NCardGrid.SetCards` 其实可以用，但 `sortingPriority` 不能为空** | IL：方法体直接 `sortingPriority[0]` 且**无 Count 检查** → 传 `null` 得 NRE、传空 list 得 IOOR。`[0]==9` 反转、`==8` 保持顺序、其它走比较器。不依赖 `NCardsViewScreen`（我之前的判断是错的） |
| `SetCards_Patch2` 不是第三方 mod | 那是 **Harmony 给被 patch 方法生成的替换体命名**（`原名_PatchN`）。对 `mods/` 全部 dll 做字节扫描，含 `"SetCards"` 的 0 个 |
| **`UpdateVisuals` 必须在「入树之后」调用** | IL：`UpdateVisuals` 开头 `if (!IsNodeReady()) return;` → 未 ready 时静默返回。不调/调早了，卡面文字永远是场景占位符 `If you can read this, there is a bug.`（`card.tscn` 第 302 行） |
| `NCardGrid.Columns` 是 internal | 编译报 `CS0122` |
| `ModelDb.AllCards` = 718 张（**只配调试用**，正式版必须用玩家牌组） | `ModelDb.AllCards count=718` |
| **子控件 `MouseFilter=Stop` 会吃掉父面板的 `_GuiInput`** → 整面板拖动失效 | 实测：外框 `PanelContainer` 是 `Stop`，父级收不到事件；改为**标题栏 `DragHandle` 拖动** |
| 面板高度不能自己拍公式 | 实测裁剪：`Header + rows*(ch+gap)` 漏掉 frame 边距/分隔线 → 用 `_frame.GetCombinedMinimumSize().Y + 12` 兜底 |
| **卡面「被压扁」的真正原因：`card.tscn` 的卡是「以节点原点为中心」画的** | 从 pck 提取的 `scenes/cards/card.tscn`：根 `Card` 与 `CardContainer` 都是 `anchors_preset=0` 且无 offsets（Size 恒为 0），子节点用绝对偏移 `-138..162 / -199..223`。**`Body=(0,0)` 是设计如此，不是 bug**；把卡摆到格子左上角会让画面整体偏 (-150,-211)，与邻卡重叠并被裁 → 看起来像压扁。正确做法：`Position = 格子中心`、`Scale=0.2`、**不需要卡托、不需要设 Size**；但**必须**在入树后调 `UpdateVisuals`（下一条），否则文字永远是占位符 |
| 排查工具链（这次绕远的真正原因） | 本机原本没有反编译器 → 装了 `dotnet tool install --global ilspycmd`（11.2.0），并用 `gdre_tools --extract --include=scenes/cards/card.tscn` 从 `SlayTheSpire2.pck` 取场景。**遇到节点内部布局问题，先反编译 + 取场景，不要靠日志猜** |
| 游戏运行中 mod dll 被锁定，部署报 `MSB3027` | 两次实测；必须关游戏再部署 |
| `ModLaunchManager` 会推迟其它 mod 初始化（`startup is suspended before ExecuteEssential`） | 启动后 10–40 秒才轮到我们 Init，等待窗口要放宽 |

截图：`%APPDATA%/SlayTheSpire2/deckoverview-panel-settled.png`。

---

## 3. 产品定义（先想清楚，再写代码）

### 3.1 用户的原始要求

> 「在界面能够直接预览当前牌组」

### 3.2 产品形态（2026-12-08 用户已定）

**左侧浮动牌组面板**（2026-12-08 用户两次确认后的最终形态）。

| 项 | 决定 |
|---|---|
| 数据 | **玩家当前牌组**（`RunManager.Instance.DebugOnlyGetState().Players[0].Deck.Cards`），不是全部卡池 |
| 位置 | 屏幕左侧浮动（初始约 `(16, 96)`），**拖标题栏（`牌组 N` 那一行）移动** |
| 网格 | **每行 5 张**（列数固定），行/列间距 4px |
| 缩放 | **拖右下角缩放面板，卡牌随宽度自适应**：`scale = (可用宽 - 4×gap) / (5 × 300)`，夹在 50/300–80/300（卡宽 50–80px）；拖拽时只重排不重建节点 |
| 常驻性 | 进入对局即显示；不需要按热键；全屏界面（capstone）打开时自动隐藏 |
| 内容 | 顶部 `牌组 N` 计数；下面是卡面网格；牌多了内部滚动 |
| 交互 | 只读：**不响应打出/拖拽卡牌**；面板内吃鼠标（可拖动），面板外完全透传 |
| 战斗中 | 必须显示——这是它相对原生 `NDeckViewScreen` 的核心价值 |
| 非对局 | 主菜单/无 run 时隐藏（`pile == null`） |

**与原生 `NDeckViewScreen` 的分工**：原生界面负责「细看 + 排序 + 悬停详情」（它全屏、会挡住战场）；本侧栏负责「一眼扫到牌组构成，不打断操作」。两者并存，不替代、不 patch。

**为什么不是浮层**：用户明确要「侧边一个窗口、常驻」。热键唤出的浮层方案已废弃，只在调试里保留（按 F9 强制显示/隐藏，用于截图验证）。

### 3.3 明确不做

- 不做卡牌修改/增删/升级（**只读**，`affects_gameplay: false`）；
- 不替代 `NDeckViewScreen`，不 patch 它的排序逻辑；
- 不碰存档、RNG、网络同步；
- 不在没有 Spike 结论前，先写一整套华丽 UI。

---

## 4. 硬约束（违反即返工）

1. **子类化 `Node`/`Control` 前，先确认工程用的是哪个 SDK。**
   - `Microsoft.NET.Sdk` 单 DLL：源生成器**不跑**，`_Ready`/`_Process` 不注册 → 只能内置节点 + 信号 + `Callable.From`（`overlay.md`「核心坑」；`Hud.cs:18-22` 同款注释）。
   - `Godot.NET.Sdk/4.5.1`：**已实测生成器会跑**（`tools/spike-godot-sdk/` 的 `generated/` 里能数到 `MethodName.@_Ready`），可正常子类化。
   当前默认后者（§5），但**运行期回调尚未在游戏内验证**（Spike 0）——没过之前不要在 `mod/src` 里堆子类。
2. **`ModInitializer` 在游戏启动早期、主线程调用一次。** 任何场景树相关工作必须 `Callable.From(...).CallDeferred()`，或等 `NGame.Instance` + `game.GameStartupComplete`。
3. **只读**：不写存档、不改 RNG、不改玩法判定。清单里 `affects_gameplay: false`。
4. **让位 capstone**：`NCapstoneContainer.Instance?.InUse == true` 时，本 Mod 浮层必须隐藏或让开输入，绝不和暂停/牌组/设置界面抢焦点。
5. **每帧不重建 UI、不分配列表**：一次构建，之后只在「牌组签名」变化时重建；逐帧只做轻量同步。
6. **所有 Harmony Patch 用 try-catch 包裹**；目标方法找不到 → `Warn` 后跳过，不允许让整个 mod 初始化抛异常。
7. **不吞异常**：`catch` 里必须写日志 + 保留可复现信息（哪个 hook、哪个类型）。
8. **不提交**：`bin/` `obj/`、`refs/*.dll`、游戏二进制、`*.pdb`、日志、缓存。

---

## 5. 技术路线

| | 方案 A′：`Godot.NET.Sdk` + 单 DLL（**当前默认**） | 方案 A：`Microsoft.NET.Sdk` 单 DLL（回退） | 方案 B：依赖 RitsuLib |
|---|---|---|---|
| 源生成器 | **跑** → 可子类化 `Node`/`Control`，能写 `_Ready`/`_Process`/`_GuiInput`/`_Draw` | 不跑 → 只能内置节点 + `Callable.From` | 跑（需 `EnsureGodotScriptsRegistered`） |
| 依赖 | `sts2.dll` + `0Harmony.dll`（GodotSharp 由 SDK 提供，`Private=false`） | 同左 + 手动引 `GodotSharp.dll` | 额外 `STS2.RitsuLib` |
| 顶栏按钮 | 自绘 `TextureButton` 插进 `NTopBar.RightContainer` | 同左（纯节点） | `[RegisterOwnedTopBarButton]` 一行 |
| 热键 | 逐帧 `Input.IsKeyPressed` + 边沿检测（或 `_UnhandledKeyInput`） | 同左 | `RuntimeHotkeyService.Register`（可改键、输入框自动屏蔽） |
| 自定义界面 | 子类 `Control`，`_Ready` 建面板、`_Draw` 画曲线 | 内置节点拼装 + `Callable.From` | `OpenCapstoneScreen`（需 `EnsureGodotScriptsRegistered`） |
| 输出路径 | `.godot/mono/temp/bin/<Config>/` | `bin/<Config>/net9.0/` | `bin/<Config>/net9.0/` |
| 已知风险 | 运行期脚本登记未验证（Spike 0） | 无节点回调（已由 SpireAdvisor 实证） | 库版本与游戏版本双耦合 |
| 工坊/联机 | 干净，无额外依赖 | 干净，无额外依赖 | 玩家必须装库 |

**决策：A′**。理由——① 本机已有 Godot 4.5.1 mono 编辑器与全套 4.5.1 NuGet 包，`Godot.NET.Sdk` 可离线构建；② 实测生成器会跑，意味着 UI 可以按 Godot 常识写（`_Ready` 里建面板、`_GuiInput` 吞键、`_Draw` 画费用曲线），比 `Callable.From` 全场硬拼省一半代码；③ 仍然只出 dll（`has_pck: false`），不加库依赖，不引入第二个版本变量。
**风险与回退**：生成器注册 ≠ 引擎运行期会调用（Godot 的 C# 脚本要在引擎侧登记，RitsuLib 的 `EnsureGodotScriptsRegistered` 正是补这一步）。**Spike 0 必须先验**；若 `_Ready` 不触发且补登记成本高，退回**方案 A**（`Microsoft.NET.Sdk`，SpireAdvisor 已验证能跑），代价是 UI 全用内置节点。
**再用 B 的条件**：需要可改键设置/通知提示/顶栏按钮注册等现成轮子，且愿意接受「玩家必须装库」。

---

## 6. 目录与产物约定

```
DeckOverview/                     # 工作区根 = git 仓库
  AGENTS.md                       # 本文件
  mod/                            # C# 工程（下一步创建）
    DeckOverview.csproj           # Godot.NET.Sdk/4.5.1，net9.0，Build 后拷到 mods/（输出在 .godot/mono/temp/bin）
    DeckOverview.json             # 清单（id/name/version/has_dll/affects_gameplay/min_game_version）
    refs/                         # 不提交：sts2.dll / 0Harmony.dll / GodotSharp.dll
    src/
      Entry.cs                    # [ModInitializer("Init")]，Harmony → 装配 → 启动
      Data/                       # 牌组读取、签名、缓存（纯逻辑，不碰 Godot 节点）
      Ui/                         # 浮层、网格、统计条、顶栏按钮（只用内置节点）
      Interop/                    # Harmony patch + 反射兜底（每 hook 独立 try-catch）
  tools/
    api-dump.ps1                  # 反射核对游戏 API（见 sts2-api-verify）
    build.ps1                     # 唯一构建入口（清环境变量 + 部署）
    spike-godot-sdk/              # SDK 探针与结论（证据，不是正式代码）
  .agents/
    plans/                        # NNN-slug.plan.md（可勾选清单，非散文）
    skills/                       # 5 个技能，见 §9
  docs/                           # 可选：实测截图、手记
  .gitignore                      # bin/obj/build、mod/local.props、mod/refs/
```

产物规则：

- 计划：`.agents/plans/NNN-slug.plan.md`，编号递增不复用，必须含 **目标 / 范围 / 步骤 / 验证 / 风险与回滚 / 验收标准**。
- 步骤粒度：一步 ≤ 一次提交，每步写清「怎么验证」。
- 文档里出现的 API 必须能被 `sts2-api-verify` 复核。

---

## 7. 工作流（5 阶段，小项目裁剪版）

| # | 阶段 | 产物 | 何时可跳 |
|---|---|---|---|
| 1 | **Spike**（技术验证） | 结论写回本文件 §2，或 `.agents/plans/*-spike.md` | 已经验证过的问题 |
| 2 | **需求确认** | `.agents/plans/001-deck-overview.plan.md` + **确认门** | 用户已明确到能直接写代码 |
| 3 | **实现**（骨架 → 数据 → UI → 交互 → 设置 → 本地化） | `mod/` | — |
| 4 | **实机验证** | 构建日志 + 截图 + 无异常日志 | 纯文档改动 |
| 5 | **提交 / 发布** | commit（`feat|fix|docs(scope): …`） + 可选工坊 | — |

**确认门**（物理位置：计划产出后、写第一行实现代码前）：
用 `ask_user_question` 提问，选项顺序固定：① 批准，按计划做 ② 批准，但先给最小原型（spike 时间盒） ③ 先改计划。
用户只回「可以 / ok / yes」而没明确选，**不要**默认开工，再问一次。

**例外**：Spike 阶段允许**不写计划**直接写一次性验证代码（放 `mod/spike/`，验证完删除或明确标注，不混进 `src/`）。

---

## 8. 验证（什么时候算「通过」）

```powershell
# 1) 编译（refs 目录里必须有 3 个 dll，见 sts2-mod-build 技能）
./tools/build.ps1 -Configuration Release   # 直接 dotnet build 会因 MSBuildExtensionsPath 失败

# 2) 部署（PostBuild 自动拷；手工兜底）
Copy-Item mod/.godot/mono/temp/bin/Release/DeckOverview.dll "<游戏根>/mods/DeckOverview/" -Force
Copy-Item mod/DeckOverview.json "<游戏根>/mods/DeckOverview/" -Force

# 3) 实机
& "<游戏根>/SlayTheSpire2.exe"
```

- 进游戏按 `~` 开控制台；`open logs` 直接打开日志目录；`log <类型> <级别>` 调级别。
- 自动化验证环（`tools/capture.ps1` / `click.ps1` / `auto.ps1`）：**AI 自己启动、截图、看图、点击、读日志**，详见 [docs/automation.md](docs/automation.md)。
- 「通过」的最低线：**mod 出现在游戏 mod 列表且未报错 → 进对局左侧面板自动出现 → 卡数与原生牌组界面一致（战斗中也要一致）→ 能拖动且不挡操作 → 日志无 exception**。
- 只有 `dotnet build` 绿 ≠ 通过；**没实机跑过，不许说「已修复 / 已完成」**。
- 本机不能复现的问题，写清「未验证 + 复现步骤交给用户」，不要含糊过去。

---

## 9. 技能清单（`.agents/skills/`）

| 技能 | 管的什么 | 触发说法 | 不触发 |
|---|---|---|---|
| `sts2-mod-build` | 工程骨架、csproj、清单、编译、部署、控制台/日志/热重载 | 「建工程」「编译不过」「怎么装进游戏」「看日志」 | 纯业务逻辑改动 |
| `sts2-in-game-ui` | 游戏内 UI：挂载点、内置节点、字体、鼠标、逐帧、开合、capstone 让位 | 「加个面板」「浮层不显示」「按钮没反应」 | 只改数据、不改界面 |
| `sts2-deck-data` | 牌组/牌堆数据：RunState、PileType、CardModel 字段、变化检测与缓存 | 「拿不到牌组」「卡的数量不对」「怎么知道卡变了」 | 界面布局 |
| `sts2-api-verify` | 写代码前查 API 真伪与签名；静态检查清单 | 「这个 API 存在吗」「签名对不对」「编译报缺少成员」 | 运行时 bug 排查 |
| `sts2-release` | 清单字段、工坊元数据、版本兼容、发布前自检 | 「打包」「上传工坊」「发布」「改版本号」 | 开发期构建 |

判断顺序：**先 api-verify 确认真实 API → 再按模块读技能 → 再写代码**。技能给的是模板与坑，不是免检通行证。

---

## 10. 红线

1. 不凭训练记忆写游戏 API——一律先 `sts2-api-verify`。
2. 不让一个失败的 patch 拖垮整个 mod（每 hook 独立 try-catch）。
3. 不为了「看起来能跑」而伪造截图、日志、测试结果。
4. 不在没确认产品定义（§3.2）前，先堆 UI。
5. 不提交游戏二进制、refs、构建产物、密钥。
6. 不静默修改原生 `NDeckViewScreen` 行为；要改先问。
7. **常驻侧栏必须"不碍事"**：占屏幕宽度 ≤ 25%；只在自绘区域 `MouseFilter.Stop`，其余透传；折叠态只剩一条窄边；不抢焦点、不挡顶栏/手牌/结束回合按钮。
8. 不把侧栏做成遮挡战场、掉帧的东西——可读性与性能优先于功能数量。

---

## 11. 里程碑与下一步

| # | 里程碑 | 内容 | 状态 |
|---|---|---|---|
| M0 | 契约与技能 | 本文件 + 5 个技能 + 计划 + `api-dump.ps1` + SDK 探针 | ✅ 2026-12-08 |
| M0.5 | **Spike 0：运行期回调** | 已实测：`_Ready`/`_Process`/`_GuiInput` 全部触发 → **方案 A′ 成立** | ✅ 2026-12-08 |
| M1 | **Spike 1：卡面渲染** | 已实测：`NCard.Create` + `Scale` 可行；`NCardGrid` 脱离原生界面不可用 → 走「手动摆放 `NCard`」这条 | ✅ 2026-12-08 |
| M2 | Spike 2：入口与输入 | 热键轮询 + 顶栏按钮自绘；开合不误触游戏快捷键；capstone 打开时让位 | ⬜ |
| M3 | 工程骨架 + 数据层 | csproj/manifest/mod 加载可见；牌组读取 + 签名 + 缓存 | ⬜ |
| M4 | MVP 左侧浮动面板 | 真实牌组、5 列、可拖动、可缩放（卡随窗变）、capstone 让位、牌数变化自动刷新 | ✅ 1.0.0（2026-12-08） |
| M5 | 可用性 | 顶栏按钮、分类/费用曲线、搜索、本地化 zh/en、设置（透明度/热键） | ⬜ |
| M6 | 发布 | 清单定稿、工坊元数据、兼容性说明 | ⬜ |

**下一次会话的起手式**：读本文件 → 读 `sts2-deck-data` + `sts2-in-game-ui` → 先做 **M0.5 Spike 0**（半天）→ 再做 M1 Spike 1（2 小时时间盒）→ 结论写回 §2。

---

## 12. 一句话版本

**先验 API（api-verify）→ 再验假设（Spike）→ 再确认产品（确认门）→ 小步实现（一次提交一件事）→ 实机跑过才算完成。**
