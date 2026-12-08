---
name: sts2-deck-data
description: 读杀戮尖塔 2 当前牌组/牌堆数据：RunState 与 Player 取法、player.Deck 与 CardPile.Get、CardModel 显示字段、用 CardPile 事件做变化检测、快照与缓存、费用曲线/类型构成统计口径。当任务是「拿不到牌组」「卡数量不对」「怎么知道牌变了」「统计牌组构成」时使用。
whenToUse: 需要读当前牌组、要在战斗中读手牌/抽牌堆/弃牌堆、要做实时更新的牌组面板、或要算费用曲线与构成统计时。
---

# 牌组数据（只读）

前提：所有成员都用 `tools/api-dump.ps1` 反射核对过（命令见 `sts2-api-verify`）。下面的类型名在 `MegaCrit.Sts2.Core.*` 下。

---

## 0. 三级取数入口

```csharp
// ① 全局 run 状态（战斗内外都可用）
RunState? run = RunManager.Instance?.DebugOnlyGetState();
RunState? run2 = RunManager.Instance?.State;              // 同一个东西的另一个入口

// ② 本地玩家（单机 = 唯一；联机要挑自己）
Player? me = run?.Players?.FirstOrDefault();

// ③ 牌组（两种等价写法，deck 是 CardPile）
CardPile? deck = me?.Deck;
CardPile? deck2 = me == null ? null : CardPile.Get(PileType.Deck, me);
IReadOnlyList<CardModel> cards = deck?.Cards ?? Array.Empty<CardModel>();
```

> `DebugOnlyGetState` 的 `DebugOnly` 只是命名，**它不是测试专用**——本机参考工程在正常对局里一直这么取（`Advisor.cs:202`、`Rooms.cs`、`AutoPlay.cs:157`）。

战斗中其余堆在 `PlayerCombatState`（**战斗外为 null**，必须 `?.`）：

```csharp
PlayerCombatState? cs = me?.PlayerCombatState;
if (cs != null)
{
    IReadOnlyList<CardModel> hand    = cs.Hand.Cards;
    IReadOnlyList<CardModel> draw    = cs.DrawPile.Cards;
    IReadOnlyList<CardModel> discard = cs.DiscardPile.Cards;
    IReadOnlyList<CardModel> exhaust = cs.ExhaustPile.Cards;
}
```

`PileType` 枚举顺序：`None, Draw, Hand, Discard, Exhaust, Play, Deck`（`Deck` = 6）。别自己写 `(PileType)6`，用枚举名。

---

## 1. CardModel 的显示字段（全部实测存在）

| 用途 | 成员 | 类型 / 备注 |
|---|---|---|
| 名称 | `Title` | `string`，**已本地化**；空则回退 `Id.Entry`（参考工程 `Labels.cs:197`） |
| 描述 | `Description` | `LocString`，需要格式化动态变量再取文本 |
| 卡图 | `Portrait` / `BigPortrait` | `Texture2D`，已加载好的资源 |
| 卡图路径 | `PortraitPath` / `BetaPortraitPath` | `string`，需要自己 `ResourceLoader.Load` 时用 |
| 类型 | `Type` | `CardType`（攻击/技能/能力/…，另有 `Quest` 等特殊值） |
| 稀有度 | `Rarity` | `CardRarity` |
| 基础费用 | `CanonicalEnergyCost` | `int` —— **费用曲线用它** |
| 当前费用 | `EnergyCost` | `CardEnergyCost`（复合对象，先用 api-dump 看 `CardEnergyCost` 成员再取数值） |
| 辉星费用 | `CurrentStarCost` / `CanonicalStarCost` / `BaseStarCost` | `int` |
| 是否已升级 | `IsUpgraded` | `bool` |
| 升级等级 | `CurrentUpgradeLevel` / `MaxUpgradeLevel` | `int`（支持多重升级） |
| 关键词 | `Keywords` / `CanonicalKeywords` | `IReadOnlySet<CardKeyword>` / `IEnumerable<...>` |
| 标签 | `Tags` | `IEnumerable<CardTag>` |
| 动态变量 | `DynamicVars` | `DynamicVarSet`（描述里的 `{Damage:diff()}` 靠它格式化） |
| 归属 | `Owner` / `Pile` | `Player` / `CardPile`，卡当前在哪个堆 |

> ⚠️ `EnergyCost` 不是 `int`。想显示「当前费用」先 dump `CardEnergyCost`，不要想当然写 `card.EnergyCost.Value`。

---

## 2. 变化检测：先订事件，别轮询

`CardPile` 提供四个事件（`Action` / `Action<CardModel>`）：

`ContentsChanged`、`CardAdded`、`CardRemoved`、`CardAddFinished`、`CardRemoveFinished`。

原生 `NDeckViewScreen._EnterTree` 就是：取 `PileType.Deck` 的 pile → `pile.ContentsChanged += OnPileContentsChanged`。照抄这个思路。

```csharp
public sealed class DeckWatcher
{
    private CardPile? _pile;
    private bool _dirty = true;

    public IReadOnlyList<CardModel> Cards => _pile?.Cards ?? Array.Empty<CardModel>();

    /// 每帧调，便宜：只在玩家/牌组对象换掉时才动事件订阅。
    public void SyncPile(Player? player)
    {
        CardPile? pile = player?.Deck;
        if (ReferenceEquals(pile, _pile)) return;
        Detach();
        _pile = pile;
        if (pile != null) { pile.ContentsChanged += MarkDirty; _dirty = true; }
    }

    public bool ConsumeDirty() { if (!_dirty) return false; _dirty = false; return true; }

    private void MarkDirty() => _dirty = true;               // 回调里只置位，不碰 UI
    private void Detach() { if (_pile != null) _pile.ContentsChanged -= MarkDirty; _pile = null; }
}
```

三条纪律：

1. **事件回调里只置 dirty 标志**，重建放到 `ProcessFrame` 里做（回调可能在一帧内触发多次，也可能在非 UI 时机触发）。
2. **换局/退出必须解订阅**（`TreeExiting` 或检测到 `_pile` 变化时 `Detach`），否则旧 run 的 pile 会一直抓着你的委托。
3. **兜底轮询**：牌组长度 + 版本号各取一次，变了也标记 dirty（事件漏订时仍能工作），每帧开销 O(1)。

---

## 3. 统计口径（面板上的数字要对得上）

```csharp
int total      = cards.Count;
int upgraded   = cards.Count(c => c.IsUpgraded);
int attacks    = cards.Count(c => c.Type == CardType.Attack);
int skills     = cards.Count(c => c.Type == CardType.Skill);
int powers     = cards.Count(c => c.Type == CardType.Power);

// 费用曲线：用 CanonicalEnergyCost（int），0..3 与 4+ 分桶
var curve = new int[5];
foreach (CardModel c in cards)
{
    int cost = c.CanonicalEnergyCost;
    if (cost >= 0) curve[Math.Min(cost, 4)]++;
}
```

口径坑：

- **别数 `Pile`**：牌组里的卡 `Pile` 可能指向其它堆（战斗中被借走）。用 `deck.Cards` 的集合，不要按 `card.Pile == ...` 过滤。
- **升级卡算一张**，不是两张；`CurrentUpgradeLevel` 可能 > 1（多重升级 mod / 特殊卡）。
- **诅咒/状态卡**也在 `Deck` 里，类型不是 Attack/Skill/Power，会被 `attacks+skills+powers != total` 暴露出来——这是特性不是 bug，统计条上要留「其它」。
- 对照基准：**同一时刻和原生牌组界面（顶栏牌组按钮）的卡数比**。不一致先怀疑自己取错堆。

---

## 4. 多人与边界

- 联机时 `run.Players` 可能多人。只读 UI 默认看**本地玩家**；拿本地玩家身份不要靠 `Players[0]` 想当然，先确认游戏提供的本地玩家入口（`RunState` 有 `GetPlayer(netId)` / `GetPlayerSlotIndex(player)`）。
- 观战/回放/主菜单：`RunManager.Instance` 或 `DebugOnlyGetState()` 可能为 null → 所有入口先判空，面板直接隐藏。
- 战斗结束瞬间 pile 可能被清空 → 面板不要假设非空。

---

## 5. 收工自检

- [ ] 卡数与原生牌组界面一致（战场/地图各测一次）
- [ ] 战斗中切手牌、出牌、抽牌，面板数字实时变（不是等一回合）
- [ ] 换一局后仍正确（没有抓着上一局的 pile）
- [ ] 战斗外不崩（`PlayerCombatState == null`）
- [ ] 主菜单不显示、不报错
- [ ] 升级卡、诅咒卡、多重升级卡各放一张进牌组，统计不炸
