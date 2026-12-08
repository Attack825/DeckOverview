---
name: sts2-api-verify
description: 写代码前核实杀戮尖塔 2 游戏 API 是否真实存在及其确切签名：sts2.xml 正向索引、tools/api-dump.ps1 反射核对（含 private/未文档成员）、本机参考工程的运行证据；末附静态检查清单与高频「记忆幻觉」对照表。当任务是「这个 API 存在吗」「方法签名对不对」「编译报缺少成员」「版本升级后哪些 API 变了」时使用。
whenToUse: 任何要新引入一个游戏类型/成员之前；编译报 CS0117/CS1061 时；游戏版本升级后；从文档或别的 mod 抄代码前。
---

# API 真伪核实（写代码前的 30 秒）

> 红线：**不凭训练记忆写游戏 API**。这个游戏迭代很快（本机 v0.114.0），记忆里的签名八成是错的或不存在。

---

## 0. 三级证据，按可信度排

| 级别 | 手段 | 能回答 | 不能回答 |
|---|---|---|---|
| ★★★ | `tools/api-dump.ps1` 反射 `sts2.dll` | 类型/成员**是否真实存在**、方法签名、private 字段 | 语义；**可访问性**（反射能列出 internal，但代码里用不了——最终以编译为准） |
| ★★ | 本机参考工程源码（`spire-advisor`、`sts2-cli/Sts2Headless`、`CombatSolver`） | 真实调用点、调用时机、上下文 | 是否覆盖你这一版 |
| ★ | `<游戏根>/data_sts2_windows_x86_64/sts2.xml` grep | 该成员**有 XML 注释**、官方一句话语义 | 未文档化的成员（**查不到 ≠ 不存在**） |

---

## 1. 反射核对（主力手段）

```powershell
# 精确类型名；默认只看 public
& tools/api-dump.ps1 -Type NDeckViewScreen

# 只看方法（含完整签名）
& tools/api-dump.ps1 -Type NCardGrid -Members M

# 连 private / internal 一起看（查 patch 目标、私有字段）
& tools/api-dump.ps1 -Type NDeckViewScreen -NonPublic

# 名字记不准时模糊搜
& tools/api-dump.ps1 -Type CardGrid -Fuzzy

# 换程序集（默认取本机游戏目录）
& tools/api-dump.ps1 -Type Player -Assembly "D:/.../sts2.dll"
```

判读规则：

- 输出里**没有**这个成员 → 它不存在，别写。
- 输出了但签名不同（参数个数/类型/返回类型）→ 按输出写，不按记忆写。
- 只出现在 `-NonPublic` 输出里 → 只能通过 Harmony patch 用，不能直接调。
- 类型是 `CardEnergyCost`/`LocString` 这类复合类型 → **再 dump 一次它本身**，不要猜内部属性。

### 想看方法体/调用链（无 ILSpy 时）

`Assembly.LoadFrom` + `MethodBody.GetILAsByteArray()` 手写解码可用（`deck-api` 调查就是这么确认 `NDeckViewScreen.ShowScreen` 走 `NCapstoneContainer.Open` 的）。
但如果只是确认「存在 + 签名」，**不要**上这套：反射够用，成本低一个数量级。

---

## 2. XML 文档（只做正向确认）

```powershell
$xml = "D:/steam/steamapps/common/Slay the Spire 2/data_sts2_windows_x86_64/sts2.xml"
Select-String -Path $xml -Pattern "NDeckViewScreen|ShowScreen" | Select-Object -First 20
```

- 命中 → 可以顺带读一段 `<summary>`，比反射多了「语义」。
- **不命中 → 不能推断不存在**。本机确认：`Player.Deck`、`CardPile.Get`、`CardModel.EnergyCost` 都没 XML 注释，但都真实存在。

---

## 3. 参考工程（语义与时机的证据）

| 想查什么 | 去哪看 |
|---|---|
| UI 挂载、逐帧、热键、顶栏 | `D:/Project/CompetitionProject/SpireAgent/Slay the Spire 2/spire-advisor/mod/src/` |
| 无头模拟里怎么取牌组/牌堆 | `.../Slay the Spire 2/sts2-cli/src/Sts2Headless/RunSimulator.cs` |
| 一个成熟 UI 工具 mod 的完整形态 | `.../Slay the Spire 2/CombatSolver/` |
| 技能文档库 | `.../ModProject/slay-the-spire-2-mod-skill/references/`（先读 `xx.md` 导航页） |
| 中文教程 | `.../ModProject/SlayTheSpire2ModdingTutorials/` |

---

## 4. 高频「记忆幻觉」对照表（本机实测纠正）

| 容易写错 | 实际 |
|---|---|
| `NCard.Create(card)` | `NCard.Create(CardModel card, ModelVisibility visibility)`，且**必须先 `NCard.InitPool()`**（`NodePool.Init("res://scenes/cards/card.tscn", 30)`） |
| `grid.SetCards(cards)` | `NCardGrid.SetCards(IReadOnlyList<CardModel>, PileType, List<CardModel>, Task)` 四参，第三个排序表传 `null` 即可 |
| `card.EnergyCost` 当 int | 是 `CardEnergyCost` 对象；基础费用用 `CanonicalEnergyCost`（`int`） |
| `player.GetDeck()` | 是属性 `player.Deck`（`CardPile`） |
| `PileType.Deck.GetPile(player)` 是实例方法 | `GetPile` 是 `PileTypeExtensions` 的扩展方法；另有 `CardPile.Get(PileType, Player)` 静态方法 |
| `NDeckViewScreen.ShowScreen()` 是实例方法 | **public static**，返回 `NDeckViewScreen` |
| `card.UpgradeLevel` | `CurrentUpgradeLevel` / `MaxUpgradeLevel` / `IsUpgraded` |
| `card.Name` | `Title`（已本地化，string）；`TitelLocString` 是 `TitleLocString` |
| `CardPile.ContentsChanged` 是带参委托 | `Action`（无参）；`CardAdded`/`CardRemoved` 才是 `Action<CardModel>` |
| `PlayerCombatState` 随时可用 | 战斗外为 `null`，必须 `?.` |
| `card.CanonicalEnergyCost` 可用 | **internal，编译报 CS0122**（XML 文档里却有它）→ 公开替代：`card.EnergyCost.Canonical`（基础费用）/ `card.EnergyCost.GetResolved()`（当前费用） |
| `ModelVisibility` 在 `Models` 命名空间 | 实际在 `MegaCrit.Sts2.Core.Entities.UI` |

### 4.1 已用真实编译确认可用的签名（截至 2026-12-08，v0.114.0）

这些不只是「反射看得到」，而是**在 `tools/spike-godot-sdk/` 里真的编译通过**：

```csharp
NCard NCard.Create(CardModel card, ModelVisibility visibility);   // public
void NCard.InitPool();                                            // public（对局中池已初始化，一般不用调）
void NCard.UpdateVisuals(PileType pileType, CardPreviewMode previewMode);

void NCardGrid.SetCards(IReadOnlyList<CardModel> cardsToDisplay, PileType pileType, List<CardModel> sortingPriority, Task taskToWaitOn);
void NCardGrid.ClearGrid();
NCard NCardGrid.GetCardNode(CardModel model);

NCardsViewScreen NSimpleCardsViewScreen.ShowScreen(List<CardModel> cards, LocString infoText);  // public static
NDeckViewScreen NDeckViewScreen.ShowScreen(Player player);                                    // public static

RunState? RunManager.Instance.DebugOnlyGetState();
CardPile.Cards / CardPile.Get(PileType, Player) / player.Deck

// 无对局时造假牌组（dev 模式验布局用）
IEnumerable<CardModel> ModelDb.AllCards;
```

> 想碰 internal（如 `CanonicalEnergyCost`）：得用 publicized 过的 `sts2.dll` 编译 + 运行期 `IgnoresAccessChecksTo` shim（SpireAdvisor 就是这么做的，见其 `mod/Shim/IgnoresAccessChecksTo.cs`）。**本项目默认不走这条路**，除非确实绕不开。

---

## 5. 静态检查清单（提代码前逐条过）

- [ ] 每个新引入的游戏类型/成员都在 `api-dump.ps1` 输出里**亲眼见过**
- [ ] 命名空间正确（`MegaCrit.Sts2.Core.<Area>.<Type>`，不是凭记忆拼）
- [ ] 参数个数与类型逐一对上（尤其 `Task` 这类容易漏的尾参）
- [ ] 可空性标注与运行期一致（`RunManager.Instance`、`PlayerCombatState`、`run.Players` 都可能 null）
- [ ] 调用的成员不是 `internal`/`private`（是的话必须走 Harmony）
- [ ] patch 目标存在且 patch 体有 try-catch；找不到目标时 Warn 跳过
- [ ] `TestMode.IsOn` 短路路径已知（`NCard.Create`、`NDeckViewScreen.ShowScreen` 都会返回 null）
- [ ] 没有把 `res://` 资源路径写死成自己猜的名字（本机没有 PCK，也不打包资源）
- [ ] 单 DLL 前提下，没有新增 `Node`/`Control` 子类并依赖 `_Ready`/`_Process`

---

## 6. 不做什么

- 不因为「文档里没写」就断定 API 不存在，也不因为「文档里写了」就直接用——都以反射为准。
- 不复制外部 mod 的二进制/源码当依赖。
- 不在没跑过 `dotnet build` 的情况下把 API 结论写进文档：**文档里的签名必须来自本仓库 `api-dump.ps1` 的输出**。
