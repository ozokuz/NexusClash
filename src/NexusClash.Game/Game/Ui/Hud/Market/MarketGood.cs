using System.Collections.Generic;
using System.Linq;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Views;
using NexusClash.Systems.Goods;

namespace NexusClash.Ui.Hud.Market;

/// <summary>One Good on the Market as the newest view has it, with the Sides whose Goods the viewer may see.</summary>
/// <param name="Shown">Its price, Shelf and past prices.</param>
/// <param name="Good">Its normal price and Shelf.</param>
/// <param name="Look">Its name and icon.</param>
/// <param name="Sides">The player's own Side, or for a Spectator every Side.</param>
/// <param name="IsOwn">True when the one Side is the player's own, who can trade for it.</param>
public sealed record MarketGood(MarketGoodView Shown, GoodRecord Good, GoodDefinition? Look, EconomyRecord Economy, IReadOnlyList<SideView> Sides, bool IsOwn)
{
    /// <summary>A price that moved by less than this share of it counts as unchanged.</summary>
    private const float SteadyShare = 0.02f;

    /// <summary>The rivals of the player's own Side, in Seat order; empty for a Spectator.</summary>
    public IReadOnlyList<SideView> Rivals { get; init; } = [];

    /// <summary>The Map events of the mode, whose medals change what a Good brings; null without any.</summary>
    public MapEventsRecord? Events { get; init; }

    /// <summary>What the viewer knew when this was made.</summary>
    public MatchView? View { get; init; }

    /// <summary>The partner the player can send some of it to; null for none.</summary>
    public SideId? Partner { get; init; }

    /// <summary>The rivals whose lines the player reads, through a Broker's Office or their books.</summary>
    public IReadOnlyList<SideView> Read => [.. Rivals.Where(rival => rival.MarketLines != null)];

    public DefinitionId Id => Shown.Good;

    public string Name => Look?.DisplayName ?? Shown.Good.Value;

    /// <summary>1 when it costs more than at the start of its history, -1 when it costs less, 0 when about the same.</summary>
    public int Trend
    {
        get
        {
            long before = Shown.History.Count > 0 ? Shown.History[0].Hundredths : Shown.Price.Hundredths;
            long change = Shown.Price.Hundredths - before;
            return System.Math.Abs(change) <= before * SteadyShare ? 0 : System.Math.Sign(change);
        }
    }

    public int StockOf(SideView side) => side.Goods?[Id] ?? 0;

    /// <summary>The lines <paramref name="side"/> has on it; null for none.</summary>
    public GoodLines? LinesOf(SideView side) => side.MarketLines?.FirstOrDefault(lines => lines.Good == Id);

    /// <summary>What the player pays for its purchases, in thousandths of the price.</summary>
    public int PurchasePerMille { get; init; } = 1000;

    public Credits CostOf(int amount) => new(PlainCostOf(amount).Hundredths * PurchasePerMille / 1000);

    /// <summary>What anybody would pay whom no card makes it cheaper or dearer.</summary>
    public Credits PlainCostOf(int amount) => MarketPrices.CostOf(Good, Shown.PricedShelf, amount);

    /// <summary>What the player gets for selling <paramref name="amount"/>, with what the Patents of everybody change about it. A Spectator reads what anybody without one would.</summary>
    public Credits EarnedBy(int amount) => IsOwn && View is MatchView view && Sides.Count > 0
        ? SideCards.EarnedBy(view, Economy, Sides[0].Side, Good, Shown.PricedShelf, amount, Events)
        : MarketPrices.EarnedBy(Good, Shown.PricedShelf, amount, Economy.SaleFeePerMille);

    /// <summary>Whether <paramref name="side"/> could buy <paramref name="amount"/> now, on Debt if need be.</summary>
    public bool CanBuy(SideView side, int amount) =>
        amount <= Shown.Shelf && amount + StockOf(side) <= (side.Land?.StockpileRoom ?? Economy.StockpileRoom) && CostOf(amount) <= side.Books?.SpendingRoom;

    /// <summary>Every Good on the Market of <paramref name="match"/>, in its order; empty when it has none.</summary>
    public static IReadOnlyList<MarketGood> AllOf(MatchController match)
    {
        if (match.Definitions is not MatchDefinitions definitions || match.LastView is not { Market: MarketView market } view
            || definitions.ModeOrDefault(match.Config.Mode) is not { Economy: EconomyRecord economy } mode)
        {
            return [];
        }

        bool isOwn = !match.IsSpectating;
        SideView[] sides = [.. view.Sides.Where(side => isOwn ? side.Side == match.LocalSide : side.Goods != null)];
        TeamId? team = isOwn && sides.Length > 0 ? sides[0].Team : null;
        SideView[] rivals = [.. view.Sides.Where(side => team != null && side.Team != team && !side.IsDefeated)];
        int perMille = isOwn && sides.Length > 0 ? SideCards.CostPerMilleOf(view, mode, sides[0].Side, LoweredCost.Purchases) : 1000;
        return [.. market.Goods.Select(good => new MarketGood(good, definitions.GetGood(good.Good), match.Config.GetGoodDefinition(good.Good), economy, sides, isOwn) { View = view, PurchasePerMille = perMille, Events = mode.Events, Rivals = rivals, Partner = match.PartnerToSendTo })];
    }
}
