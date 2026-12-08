# 001 · DeckOverview 实施计划（Spike → MVP）

> 状态：**待确认门**（见文末）。确认前不动 `mod/src`。
> 本计划回答用户的问题：「做一个在界面直接预览当前牌组的 mod，需要做哪些事情」。

---

## 1. 目标

在屏幕侧边**常驻**一条只读牌组栏：进入对局即出现，列出全部卡牌（可滚动）+ 构成统计，可折叠成窄条；战斗中同样可见；不挡操作、不改存档/RNG/玩法（`affects_gameplay: false`）。

**不目标**：替代原生牌组界面；做卡牌编辑；做联机同步。

---

## 2. 范围（改哪些文件）

```
新增  mod/DeckOverview.csproj
新增  mod/DeckOverview.json
新增  mod/local.props            (gitignore)
新增  mod/refs/*.dll             (gitignore)
新增  mod/src/Entry.cs
新增  mod/src/Data/DeckSnapshot.cs
新增  mod/src/Data/DeckStats.cs
新增  mod/src/Ui/DeckOverlay.cs
新增  mod/src/Ui/TopBarButton.cs   (M5 才做)
新增  mod/src/Interop/*.cs         (只在需要 patch 时)
改    .gitignore
改    AGENTS.md §2（把 spike 结论写回）
已有  tools/build.ps1              （唯一构建入口，已写好）
已有  tools/api-dump.ps1          （API 反射核对，已写好）
已有  tools/spike-godot-sdk/      （SDK 探针，已跑通编译）
```

---

## 3. 步骤（一步 ≤ 一次提交，每步都有验证）

### 阶段 A0：Spike 0（半天，先做）

- [ ] A0.1 用 `Godot.NET.Sdk/4.5.1` 建一个最小 mod：`Control` 子类挂进 `CanvasLayer`，`_Ready` / `_Process` / `_GuiInput` 各打一行日志。
      验证：游戏内 `godot.log` 能看到这三行；看不到说明引擎侧没登记脚本 → 试 `EnsureGodotScriptsRegistered`（引 RitsuLib）或退回 `Microsoft.NET.Sdk` + `Callable.From`。
- [ ] A0.2 顺手验 `NCard.Create(deck[0], ModelVisibility.Visible)` 在**不调** `NCard.InitPool()` 的情况下能拿到非 null 节点（对局中池应由游戏初始化）。
- [ ] A0.3 结论写进 `AGENTS.md` §2 / §5：走 A′ 还是 A。

### 阶段 A：Spike（时间盒 2 小时，允许脏代码，放 `mod/spike/`）

- [ ] A1 骨架最小闭环：空 mod（只有 `Entry.Init` 写一行日志）能编译、能在游戏 mod 列表出现。验证：游戏内看到日志 + `settings.save` 有 id。
- [ ] A2 自绘面板能出现：`CanvasLayer(90)` + `PanelContainer` + 一行 `Label`，热键开合。验证：游戏里按热键能开关。
- [ ] A3 卡面渲染（**关键**）：先试 `NCard.Create(card, ModelVisibility.Visible)`（**不自己调 `InitPool`**，对局中池已由游戏初始化）+ `NCardGrid.SetCards(deck, PileType.Deck, null, null)`；不行再试 `NSimpleCardsViewScreen.ShowScreen(deck, 标题)`；都不行退自绘卡图。验证：能看到 40 张只读卡、不崩。
- [ ] A4 输入隔离：面板打开时按数字键/空格不出牌、ESC 只关面板。验证：手测 6 个键。
- [ ] A5 结论写回：把 A3/A4 结果写进 `AGENTS.md` §2，失败的路线标注「已排除 + 原因」。

### 阶段 B：数据层

- [ ] B1 `DeckSnapshot`：从 `RunManager.Instance?.DebugOnlyGetState()?.Players` 取 `player.Deck.Cards`；空态安全。验证：控制台日志打印卡数，与原生牌组界面对齐。
- [ ] B2 `DeckWatcher`：订 `CardPile.ContentsChanged`，只置 dirty；换局/退出解订阅。验证：出牌/抽牌/商店买卡后面板刷新；连开 3 局无泄漏。
- [ ] B3 `DeckStats`：总数、升级数、攻击/技能/能力/其它、费用曲线（`card.EnergyCost.Canonical`；`CardModel.CanonicalEnergyCost` 是 internal）。验证：与手数一致（拿 10 张固定卡构造用例）。

### 阶段 C：MVP 浮层

- [ ] C1 侧栏布局：右侧锚定 `PanelContainer`（宽 = 屏宽 18%~22%）+ 折叠按钮 + `ScrollContainer` + 卡牌网格，40 张不卡。验证：满牌组滚动目测 ≥30fps；折叠后战场按钮点得动。
- [ ] C1b 让位与穿透：只有面板矩形内 `MouseFilter.Stop`；面板外全透传；capstone 打开自动隐藏。验证：面板外点击能正常出牌/结束回合。
- [ ] C2 统计条：总数/构成/曲线，置于面板顶部。验证：与 B3 输出一致。
- [ ] C3 开合状态：capstone 打开时让位、离开 run 自动隐藏。验证：暂停/牌组/设置三个界面各测一次。
- [ ] C4 字体与本地化：中文正常、zh/en 两套文案（嵌入资源）。验证：切语言重启后无方块。

### 阶段 D：可用性（可选，用户确认后再做）

- [ ] D1 顶栏按钮（自绘 `TextureButton` 插 `NTopBar.RightContainer`）。
- [ ] D2 分类筛选 / 搜索 / 费用曲线可点。
- [ ] D3 设置项（热键、透明度、是否战斗内显示）落 `user://mod_configs/DeckOverview/`。

---

## 4. 验证策略

| 层 | 手段 | 通过标准 |
|---|---|---|
| 编译 | `./tools/build.ps1 -Configuration Release`（直接 `dotnet build` 会挂在 restore） | 0 error |
| 加载 | 游戏 mod 列表 + `settings.save` | 出现且无报错 |
| 数据 | 与原生牌组界面比卡数 | 完全一致 |
| 交互 | 手测热键/数字键/空格/ESC/暂停 | 5 项全过 |
| 稳定性 | 连开 3 局、开合 10 次 | 不崩、不泄漏、不掉帧 |
| 日志 | `godot.log` + mod 日志 | 无 exception |

没有实机跑过的项，一律标「未验证」，不写「已完成」。

---

## 5. 风险与回滚

| 风险 | 概率 | 影响 | 缓解 | 回滚 |
|---|---|---|---|---|
| `NCardGrid` 脱离 `NCardsViewScreen` 不能独立排版 | 中 | 卡面方案降级 | A3 先验；降级到 `NSimpleCardsViewScreen` 或自绘 | 删 `mod/spike`，走自绘路线 |
| `TestMode.IsOn` 让 `NCard.Create`/`ShowScreen` 返回 null | 低-中 | 卡面全空 | A3 里先打印 `TestMode.IsOn` | 改自绘 |
| `Godot.NET.Sdk` 下生成器跑了，但引擎运行期不调用 `_Ready` | 中 | UI 全不刷新 | A0.1 先验；补 `EnsureGodotScriptsRegistered` 或退回 `Microsoft.NET.Sdk` | 换回方案 A，UI 改内置节点 + `Callable.From` |
| 机器 `MSBuildExtensionsPath` 让 restore 直接失败 | 高（已发生） | 构建不了 | 一律用 `tools/build.ps1`（已清环境变量） | 无 |
| 编译期 `internal` 成员用不了（如 `CanonicalEnergyCost`） | 中 | 编译失败 | 只用 public：`EnergyCost.Canonical` | 删该行逻辑 |
| 面板抢输入导致误出牌 | 中 | 影响玩法 | A4 先验；兜底 capstone 让位 | 默认关闭常驻，只热键开 |
| 每帧重建导致掉帧 | 中 | 体验差 | dirty 标志 + 节点池 | 降列数/关动画 |
| 游戏小版本改动破坏 API | 中 | 无法编译 | `api-dump.ps1` 逐个核 + 版本分档 | 回滚到上一版 zip |

**整体回滚**：删 `mods/DeckOverview/` 目录即可，本 mod 不写存档、不改玩法，删了游戏完全不受影响。

---

## 6. 验收标准（MVP）

1. 进入任意对局后侧栏自动出现（右侧、宽度 ≤25% 屏宽），卡面可滚动；折叠后只留窄条，再展开恢复。
2. 卡数、升级数、类型构成与原生牌组界面一致；买卡/删卡后立即刷新。
3. 战斗中开合不误触任何游戏操作。
4. 暂停/牌组/设置界面打开时浮层自动隐藏。
5. 连开 3 局、开合 10 次，无崩溃、无异常日志、无节点泄漏。
6. 卸载 = 删除目录，无残留（无存档写入）。

---

## 7. 确认门（写第一行实现代码前）

待用户选择（用 `ask_user_question`）：

1. **批准，按计划做**（A→B→C，D 可选）
2. **批准，但先只做 A + B**（先证明卡面能渲染、数据拿得到，再谈 UI）
3. **先改计划**（产品定义 §3.2 / 范围 / 里程碑要调整）

批准后在此追加一行：

```
- 批准：<日期时间> · 范围：<A+B 或 A+B+C> · 批准人：用户
```
