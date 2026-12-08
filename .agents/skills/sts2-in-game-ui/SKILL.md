---
name: sts2-in-game-ui
description: 在杀戮尖塔 2 游戏内挂只读 UI（常驻侧栏/浮层/顶栏控件/卡牌网格）：挂载点、内置节点与 Control 子类两种写法、字体、鼠标穿透、逐帧同步、输入隔离、capstone 让位、侧栏布局、卡面渲染路线与截图/假牌组快速验证。当任务是「加个面板」「浮层不显示」「按钮没反应」「界面挡住鼠标」「怎么在游戏里画东西」时使用。
whenToUse: 需要往游戏画面里加任何自绘控件、要显示卡牌/文字面板、要接热键或顶栏按钮、或已有浮层出现不显示/不刷新/抢输入问题时。
---

# 游戏内只读 UI（单 DLL 路线）

前提：工程是 `Microsoft.NET.Sdk` 单 DLL，**没有 Godot 脚本胶水**。这决定了下面所有写法。

---

## 0. 第一条硬规则

**先看你用的是哪个 SDK**：

| 工程 SDK | 能不能子类化 | 写法 |
|---|---|---|
| `Microsoft.NET.Sdk`（单 DLL 老路线） | **不能**：源生成器不跑，`_Ready`/`_Process` 不注册，节点「活着但不动」 | 只用内置节点 + 连信号 + `Callable.From`，逐帧挂 `SceneTree.ProcessFrame`（见 §0.2） |
| `Godot.NET.Sdk/4.5.1`（**本项目默认**） | **能**（生成器实测会跑） | 正常 Godot 写法：`_Ready` 建面板、`_Process` 同步、`_GuiInput` 吞键、`_Draw` 画曲线（见 §0.1） |

> 出处：`references/overlay/overlay.md`「核心坑」（针对 `Microsoft.NET.Sdk`）；`tools/spike-godot-sdk/` 是 `Godot.NET.Sdk` 会跑生成器的实证。

### 0.1 `Godot.NET.Sdk` 路线（默认，推荐）

```csharp
public partial class DeckOverlayPanel : Control   // 必须 partial：生成器要补方法表
{
    private CardPile? _pile;
    private GridContainer _grid = null!;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        // 面板一次建完，之后只改内容
    }

    public override void _Process(double delta)
    {
        if (NCapstoneContainer.Instance?.InUse == true) { Visible = false; return; }
        // 轻量同步：只判脏，不重建
    }

    public override void _GuiInput(InputEvent e)
    {
        if (e is InputEventKey k && k.Pressed)
        {
            if (k.Keycode == Key.Escape) { Hide(); }
            AcceptEvent();          // 吞掉，别传给游戏
        }
    }

    public override void _Draw()
    {
        // 费用曲线、分隔线等直接画，不用拼节点
    }
}
```

在 `Entry` 里正常 `new DeckOverlayPanel()` 挂到 `CanvasLayer` 即可（初始化时机仍按 §1 走 `CallDeferred` + `GameStartupComplete`）。

⚠️ **未验证的那一步（Spike 0）**：生成器把回调登记进元数据 ≠ 引擎运行期会调用它。
Godot 的 C# 脚本还要在引擎侧登记，这正是 RitsuLib `EnsureGodotScriptsRegistered(assembly, logger)` 存在的原因。
**先在游戏里跑一个最小 `Control` 子类**、确认 `_Ready` 会打印日志，再往 `src` 里堆子类；不行就退回 §0.2（或加 RitsuLib 依赖）。

### 0.2 `Microsoft.NET.Sdk` 路线（回退）

**不要子类化 `Node`/`Control`**：源生成器不跑，回调不注册。
替代手法：**只用内置节点类型 + 连信号 + `Callable.From`**，逐帧逻辑挂 `SceneTree.ProcessFrame`。

---

## 1. 生命周期（错过时机 = 白写）

`[ModInitializer]` 在游戏启动早期、主线程调用一次，此时**场景树还没准备好**。

```csharp
[ModInitializer("Init")]
public static class Entry
{
    public const string ModId = "DeckOverview";

    public static void Init()
    {
        try
        {
            Harmony h = new Harmony("deckoverview");
            TryInstallPatch("DeckButton", () => DeckButtonPatch.Install(h));
            // 关键：场景树相关一律延后
            Callable.From(() => { _ = Start(); }).CallDeferred();
        }
        catch (Exception e) { Log.Error("init failed: " + e); }
    }

    private static async Task Start()
    {
        SceneTree? tree = null;
        try
        {
            tree = Engine.GetMainLoop() as SceneTree;
            for (int i = 0; NGame.Instance == null && i < 60 && tree != null; i++)
                await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
            NGame game = NGame.Instance ?? throw new InvalidOperationException("NGame missing");
            await game.GameStartupComplete;          // 等启动完成再碰 UI
            var overlay = new DeckOverlay(tree!.Root);
            tree.Connect(SceneTree.SignalName.ProcessFrame, Callable.From(overlay.OnFrame));
            tree.Root.TreeExiting += () => overlay.Dispose();
        }
        catch (Exception e) { Log.Error("start failed: " + e); }
    }
}
```

> 上面这段的每一行都能在参考工程 `spire-advisor/mod/src/Entry.cs:25-160` 找到对应（含 `TryInstallPatch` 单 hook 兜底、`ShowStartupErrorBanner` 兜底 UI）。照抄结构，不要照抄业务。

---

## 2. 挂载点怎么选

| 需求 | 挂载点 | 写法 |
|---|---|---|
| 全屏浮层（本项目 MVP） | `SceneTree.Root` 下新建 `CanvasLayer` | `new CanvasLayer { Layer = 90 }` → `tree.Root.AddChild(layer)` |
| 顶栏图标/数值 | 运行中 `NRun.Instance?.GlobalUi?.TopBar` 的 `RightContainer` | 建 `MarginContainer` → `right.AddChild(...)` → `right.MoveChild(node, timer.GetIndex())` |
| 战斗内跟随某个战斗节点 | `NCombatRoom` / 手牌容器 | 需要按场景找；先 `FindChild`/`GetNodeOrNull` 验证路径 |

顶栏插入的真实写法（`TopBarWinRate.cs:121-206`）：**先清同名残留 → 建容器 → 插到 `Timer` 前**，并且每次 `Sync()` 校验 `GodotObject.IsInstanceValid(node)`，因为换场景/重开一局节点会被释放。

```csharp
NTopBar? bar = NRun.Instance?.GlobalUi?.TopBar;
if (bar == null || !GodotObject.IsInstanceValid(bar)) { Detach(); return; }
Control? timer = bar.Timer;
bar.RightContainer.AddChild(wrap);
if (timer != null && timer.GetParent() == bar.RightContainer)
    bar.RightContainer.MoveChild(wrap, timer.GetIndex());
```

---

## 3. 浮层骨架（只读、全屏、居中、可滚动）

```csharp
public sealed class DeckOverlay
{
    private readonly CanvasLayer _layer;
    private readonly Control _root;          // 全屏接收器：只在需要时吃鼠标
    private readonly PanelContainer _panel;  // 真正的面板
    private readonly ScrollContainer _scroll;
    private readonly GridContainer _grid;

    public DeckOverlay(Node parent)
    {
        _layer = new CanvasLayer { Layer = 90, Name = "DeckOverviewLayer" };
        parent.AddChild(_layer);

        _root = new Control { Name = "Root", MouseFilter = Control.MouseFilterEnum.Ignore };
        _root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _layer.AddChild(_root);

        _panel = new PanelContainer { Name = "Panel", MouseFilter = Control.MouseFilterEnum.Stop };
        var box = new StyleBoxFlat { BgColor = new Color(0.055f, 0.067f, 0.086f, 0.92f) };
        box.SetBorderWidthAll(2);
        box.SetCornerRadiusAll(10);
        box.SetContentMarginAll(12);
        _panel.AddThemeStyleboxOverride("panel", box);
        _root.AddChild(_panel);

        _scroll = new ScrollContainer { MouseFilter = Control.MouseFilterEnum.Stop };
        _scroll.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _panel.AddChild(_scroll);

        _grid = new GridContainer { Columns = 8, MouseFilter = Control.MouseFilterEnum.Ignore };
        _grid.AddThemeConstantOverride("h_separation", 6);
        _grid.AddThemeConstantOverride("v_separation", 6);
        _scroll.AddChild(_grid);

        _layer.Visible = false;
    }

    public void OnFrame() { /* 见 §6：只做轻量同步 */ }
    public void Dispose() { /* 先 SetProcess(false) 语义：解信号 + QueueFree */ }
}
```

要点：

- **`MouseFilter`**：只给真正要接鼠标的节点 `Stop`，其余 `Ignore`。否则全屏 `Control` 会吃掉所有点击（这是 UI mod 最常见的「游戏点不动了」）。
- **全屏 `Control` 若必须存在**，初始就设 `MouseFilter = Ignore`；需要拖拽/滚轮时才切 `Stop`。
- **`CanvasLayer.Layer`** 取 90（参考工程同值）。别用 >100，会盖住系统级提示与 capstone。
- 缩放：游戏有内容缩放，直接写死像素在高 DPI 下会偏小。先读实际缩放再乘（Spike 2 要确认入口，参考工程是外部传 `scale` 进来）。

---

## 3.5 常驻侧栏（本项目形态：右侧贴边，可折叠）

```csharp
public partial class DeckSidebar : Control
{
    private const float WidthRatio = 0.19f;   // 屏宽 19%，硬上限 25%

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;          // 容器本身不吃鼠标
        SetAnchorsPreset(LayoutPreset.RightWide);     // 贴右边
        // 只让「面板」吃鼠标，容器透传，游戏照常点得动
    }
}
```

布局要点：

| 项 | 做法 |
|---|---|
| 锚定 | 右侧：`SetAnchorsPreset(Control.LayoutPreset.RightWide)`，宽度用 `Size.X = 屏宽 * ratio`，跟随窗口缩放（`_Notification` 里按 `GetViewportRect().Size` 重算或直接用 `AnchorLeft/AnchorRight` 比例） |
| 高度 | 占满但不盖顶栏：`OffsetTop` 留出顶栏高度（先观测量一次，别写死猜） |
| 鼠标 | **外层 `Ignore`、面板 `Stop`**。这是「不碍事」的核心：玩家点战场、点手牌都不该被侧栏拦 |
| 折叠 | 宽度切到 ~40px 的窄条；折叠状态只留一个竖排按钮；展开恢复原宽 |
| 滚动 | 卡太多时 `ScrollContainer` 竖向滚动；滚动条宽度别压到卡面 |
| 让位 | `NCapstoneContainer.Instance?.InUse == true` → `Visible = false`（暂停/牌组/设置/选卡都算） |
| 战斗中 | **保持显示**，这是产品价值所在；但不要盖住手牌区与结束回合按钮 |
| 记忆 | 折叠状态、宽度可存 `user://mod_configs/DeckOverview/config.cfg`（M5 再做） |

反例（都踩过或必然踩）：

- 用一个全屏 `Control`（`MouseFilter=Stop`）当容器 → 整局游戏点不动。
- 侧栏宽度按像素写死 → 换分辨率/窗口化后跑到屏幕外。
- 折叠只改 `Visible=false` → 展开时位置错乱；要改的是**宽度/子节点可见性**。

---

## 4. 字体（中文必踩）

```csharp
string lang = LocManager.Instance?.Language ?? "";
if (lang == "zhs" || FontManager.NeedsFontSubstitution(lang))
{
    Font body = FontManager.GetSubstituteFont("zhs", FontType.Regular);
    Font bold = FontManager.GetSubstituteFont("zhs", FontType.Bold);
    label.AddThemeFontOverride("font", body);
}
```

- 游戏默认字体**不含中文**：不替换就是一堆方块/空白。
- 也可直接 `ResourceLoader.Load<Font>("res://themes/fonts/zhs/source_han_serif_sc_medium_shared.tres")`（参考工程 `Entry.cs:169`）。
- 想贴合原版观感：从同屏原版 `Label` 上取 `GetThemeFont("font")` 再复用（`TopBarWinRate.cs:144-149`）。

---

## 5. 开合、输入隔离、capstone 让位

```csharp
// 热键：逐帧轮询 + 手动边沿检测（单 DLL 下没有 InputMap 编辑能力，也最省事）
private bool _wasDown;
private void PollHotkey()
{
    bool down = Input.IsKeyPressed(Key.F2);
    if (down && !_wasDown) Toggle();
    _wasDown = down;
}
```

输入隔离清单（Spike 2 的验收项）：

- [ ] 浮层打开时按数字键，**不会**打出/使用手牌；
- [ ] 浮层打开时按空格/E，**不会**结束回合；
- [ ] 浮层打开时 ESC 只关浮层，不弹暂停；
- [ ] 浮层关闭后所有按键立即恢复；
- [ ] `NCapstoneContainer.Instance?.InUse == true`（暂停/牌组/设置/选卡界面打开）时，浮层自动隐藏且不吃按键。

实现抓手（按可靠性排序）：

1. **让位**：`InUse` 为真直接 `Visible=false` —— 最稳，先做这个。
2. **吞键**：`Godot.NET.Sdk` 路线直接在 `_GuiInput` 里 `AcceptEvent()`；`Microsoft.NET.Sdk` 路线给 `Control` 连 `GuiInput` 信号，在处理里 `GetViewport().SetInputAsHandled()` 并 `GrabFocus()`。
3. **兜底**：若 2 不稳（无焦点控件时键盘事件仍下传），改为在 `ProcessFrame` 里对打开期间的敏感键做「屏蔽 + 撤销」——需要 spike 验证，不要直接上线。

> 这一类问题不要靠猜。写 20 行 spike 代码、开一局战斗、按一遍键，再决定用哪种。

---

## 6. 逐帧只做「轻量同步」，绝不重建

```csharp
public void OnFrame()
{
    if (!Enabled) return;
    try
    {
        if (NCapstoneContainer.Instance?.InUse == true) { Hide(); return; }
        PollHotkey();
        if (!Visible) return;
        _watcher.SyncPile(Player());                   // 便宜：只在玩家/牌组换掉时改订阅
        if (_watcher.ConsumeDirty()) Rebuild();        // 贵：CardPile.ContentsChanged 触发过才做
        else UpdateCountersOnly();                     // 更便宜：只改数字文案
    }
    catch (Exception e) { Log.Warn("frame failed: " + e.Message); }
}
```

- 每帧禁止：`new` 节点、`GetNodesInGroup` 全扫、拼字符串做 key、LINQ 分配。
- 40 张卡 × 每卡 3 个节点 = 120 个节点，**一次**建完可接受；每帧重建必掉帧。
- 节点复用池写法参考 `Hud.cs` 的 `RowNodes`（预建 N 行，之后只改文本/可见性）。

---

## 7. 卡面渲染：三条候选（**必须先 Spike，不要直接选**）

本项目唯一未验证的核心假设。按优先级试，任何一条验证通过就停。

### 候选 A（首选）：原生 `NCardGrid` + `NGridCardHolder`

- 原生牌组界面（`NDeckViewScreen`）就是用它排卡（`sts2.xml:2805`/`1418`）；`NCardGrid` 有 `HolderPressed` 信号、`NGridCardHolder` 是卡托。
- 实测签名：`NCardGrid.SetCards(IReadOnlyList<CardModel> cardsToDisplay, PileType pileType, List<CardModel> sortingPriority, Task taskToWaitOn)`，另有 `ClearGrid()` / `GetCardNode(card)` / `HolderPressed` 信号。
- 原生牌组界面的写法就是：`_grid.YOffset = 100; _grid.SetCards(_cards, _pile.Type, _sortingPriority, null);`
- **待验证（Spike 1 的第一问）**：`NCardGrid` 单独 AddChild 到一个自建 `PanelContainer` 里、且**没有** `NCardsViewScreen` 父级时，是否仍能正常排版与取池；`YOffset`/`Columns` 是否要手动给。

### 候选 B：`NPreviewCardHolder` / `NCard.Create(card)`

- 实测签名：`NCard.Create(CardModel card, ModelVisibility visibility)`，**从 `NodePool` 取，不是 new**。
- **前置条件**：必须先 `NCard.InitPool()`（内部 `NodePool.Init("res://scenes/cards/card.tscn", 30)`），否则池是空的。
- `ModelVisibility`：`None=0 / Visible=1 / NotSeen=2 / Locked=3`。
- `NCard` 自身**没有任何输入回调**（无 `_GuiInput`），点击/拖拽全在 `NCardHolder`；只读就 `SetClickable(false)`。
- 待验证：脱离 holder 单独摆放时卡面尺寸（`NCard.defaultSize`）与悬停提示是否自动生效。

### 已验证的「零风险」捷径（先试这个）

`NSimpleCardsViewScreen.ShowScreen(List<CardModel> cards, LocString infoText)` —— **public static**，传任意卡列表 + 标题，直接得到原生只读卡网格（潘多拉魔盒预览同款），走 `NCapstoneContainer.Open`。

- 优点：**不写一行 UI 代码**就有原生观感、排序、悬停；一天内能出可玩版本。
- 缺点：是全屏 capstone，会挡住战场、不能常驻、不能加统计条 —— 只能当「MVP 验证数据链路」或「双击打开详情」的副入口。
- 同理 `NDeckViewScreen.ShowScreen(Player)` 可直接开原生牌组界面。

### 候选 C（保底）：自绘卡图 + 文本

- 卡图纹理走 `CardModel` 的肖像/资源路径（`BigPortrait`、`RunAssetPaths`，`sts2.xml:98051`/`98659`），或 `ResourceLoader.Load<Texture2D>(...)`。
- 自己叠 `Label`：名称、费用、类型、升级标记。
- 优点：完全不依赖卡节点的内部约定，最不容易随版本碎；缺点：观感不如原版。

### Spike 1 的最小验收（2 小时时间盒）

1. 空 `CanvasLayer` 里放一个 `PanelContainer`，能显示（证明挂载与节点链没问题）；
2. 放**一张**卡的卡面（A 或 B），位置/尺寸可控；
3. 放**40 张**卡，滚动不卡（目测 30fps 以上）；
4. 悬停一张卡能出提示或至少不崩；
5. 关闭浮层后 `QueueFree` 干净，重开不泄漏（连开合 10 次不涨节点数）。

任何一步失败 → 降级到候选 C，并把结论写回 `AGENTS.md` §2。

---

## 7.6 快速验证环（把「改一行」到「看到结果」压到 1 分钟）

```powershell
./tools/dev.ps1 -Tail 60      # 构建 + 部署 + 启动游戏 + 抓 godot.log 里跟本 mod 有关的行
./tools/dev.ps1 -NoLaunch     # 游戏已开着：只构建/部署，配合 IDE 热重载
```

**不需要手动拷 mod**：csproj 的 `DeployMod` Target + `tools/build.ps1` 会自动写到 `<游戏根>/mods/DeckOverview/`。
**需要人做的只有两件**：点「继续游戏」进一局；以及最后肉眼判断观感/手感。

把这三样写进 mod，能省掉 80% 的来回：

1. **日志打点**（我读文件就能判断，不需要你看屏幕）：
   `_Ready` 打了、`_Process` 第 N 帧、`Deck.Cards.Count`、`NCard.Create` 是否 null、侧栏 `Size`/`GlobalPosition`、每帧耗时。
2. **截图键**（我直接看图）：
   ```csharp
   private void SaveShot(string name)
   {
       // 等一帧再抓，否则拿到的是上一帧（RenderingServer 的 FramePostDraw 信号；
       // 若 C# 签名对不上，就用 await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame) 等两帧）
       Image img = GetViewport().GetTexture().GetImage();
       img.SavePng(ProjectSettings.GlobalizePath($"user://deckoverview/{name}.png"));
   }
   ```
   `user://` = `C:/Users/xuwenjie/AppData/Roaming/SlayTheSpire2/`，落地即读。
3. **假牌组 dev 模式**（没开局也能验布局）：
   ```csharp
   // ModelDb.AllCards 是真卡模型列表（public，已核实存在）
   var sample = ModelDb.AllCards.Take(40).ToList();
   ```
   主菜单就能渲出 40 张真卡面，用来调宽度/列数/滚动，不必每轮都进对局。
   ⚠️ 这些卡没有 `Owner`/`Pile`，若某些视觉依赖它们会报错——这正是要提前发现的。

---

## 8. 坑（都是真实会遇到的）

| 症状 | 原因 | 处理 |
|---|---|---|
| 节点加了但屏幕上没有 | `_Ready` 没被调用 / 尺寸为 0 / `Visible=false` / `CanvasLayer` 没加进树 | 先确认挂载链；给 `CustomMinimumSize`；`layer.Visible = true` |
| 界面在，但一直不刷新 | 覆写了 `_Process` | 改 `ProcessFrame` 信号 |
| 全游戏点不动 | 全屏 `Control` 的 `MouseFilter=Stop` | 全屏层 `Ignore`，只让面板 `Stop` |
| 中文全是方块 | 没换字体 | §4 |
| 换局/重开后 UI 消失或报 `ObjectDisposed` | 场景切换释放了节点 | 每次 `Sync` 校验 `IsInstanceValid`，失效就重建 |
| 打开浮层时仍在出牌 | 键盘事件没被吞 | §5 |
| 和别的 UI mod 打架 | 都挂 90 层、都抢全屏 | 让位 capstone、只用局部 `Stop`、避免改动原生界面 |
| 退出游戏时报异常 | 没在 `TreeExiting` 里解信号 | 统一 `Dispose()` |

---

## 9. 收工自检

- [ ] 没有新增 `Node`/`Control` 子类
- [ ] 初始化走 `CallDeferred` + `GameStartupComplete`
- [ ] 全屏层 `MouseFilter=Ignore`，面板才有 `Stop`
- [ ] 中文渲染正常（不是方块）
- [ ] capstone 打开时让位（实测暂停、牌组、设置三种界面）
- [ ] 连开合 10 次不泄漏、不掉帧
- [ ] 换一局后仍能正常开合
