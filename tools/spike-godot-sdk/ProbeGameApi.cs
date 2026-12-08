using System.Collections.Generic;
using Godot;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.UI;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Runs;

namespace DeckOverview.Spike;

/// 探针 C：在 Godot.NET.Sdk 工程里直接引用游戏程序集，并只用【public】成员编译。
public static class ProbeGameApi
{
    public static int DeckCount()
    {
        RunState? run = RunManager.Instance?.DebugOnlyGetState();
        Player? me = run?.Players is { Count: > 0 } players ? players[0] : null;
        CardPile? deck = me?.Deck;
        IReadOnlyList<CardModel> cards = deck is null ? (IReadOnlyList<CardModel>)[] : deck.Cards;
        return cards.Count;
    }

    /// 费用：CardModel.CanonicalEnergyCost 是 internal（编译不过），公开路径是 EnergyCost.Canonical。
    public static string Describe(CardModel c)
        => $"{c.Title} [{c.Type}/{c.Rarity}] base={c.EnergyCost.Canonical} now={c.EnergyCost.GetResolved()} up={c.CurrentUpgradeLevel}/{c.MaxUpgradeLevel}";

    /// 只读卡面：从对象池取。池由游戏自身在对局前 Init（见 NCard.InitPool），mod 不需要再初始化。
    public static NCard? MakeCardNode(CardModel c) => NCard.Create(c, ModelVisibility.Visible);
}