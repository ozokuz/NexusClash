using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Hud.Auctions;
using NexusClash.Ui.Hud.Panels;
using NexusClash.Ui.Hud.Schemes;
using NexusClash.Ui.Hud.Shocks;
using NexusClash.Ui.Kit;
using NexusClash.World;

namespace NexusClash.Ui.Hud.Deals;

/// <summary>
/// The deals that run against the clock, in three panels that a match has when its mode has what is in them: the Trader that is on its way or here, the player's loan, the contract board and
/// the Auction House in deals_panel.tscn, the Back Market in schemes_panel.tscn, and the shocks in forecasts_panel.tscn. A Spectator sees every Side's loan and signs nothing.
/// </summary>
public sealed partial class DealsPanelView : Node
{
    [Export] private HudPanel _panel = null!;
    [Export] private HudPanel _schemesPanel = null!;
    [Export] private HudPanel _forecastsPanel = null!;
    [Export] private Container _urgent = null!;
    [Export] private Label _head = null!;
    [Export] private Container _board = null!;
    [Export] private PackedScene _rowScene = null!;
    [Export] private BackMarketBar _backMarket = null!;
    [Export] private AuctionBar _auctionBar = null!;
    [Export] private ForecastBar _forecast = null!;
    /// <summary>What the panel says while no shock is on or coming.</summary>
    [Export] private Label _noForecast = null!;

    private readonly List<DealRow> _urgentRows = [];
    private readonly List<DealRow> _contractRows = [];
    private MatchController? _match;
    private MatchView? _shown;

    public HudPanel Panel => _panel;
    public HudPanel SchemesPanel => _schemesPanel;
    public HudPanel ForecastsPanel => _forecastsPanel;
    public BackMarketBar BackMarket => _backMarket;
    public AuctionBar AuctionBar => _auctionBar;
    public ForecastBar Forecast => _forecast;

    /// <summary>The Trader's line and those of the loans the viewer may see.</summary>
    public IReadOnlyList<DealRow> UrgentRows => [.. _urgentRows.Where(row => row.Visible)];

    /// <summary>The contracts, the player's own first, and after them those the player hears of before they come.</summary>
    public IReadOnlyList<DealRow> ContractRows => [.. _contractRows.Where(row => row.Visible)];

    public override void _Ready() => UiKit.AddTooltip(_head, new TooltipContent
    {
        Title = "Contract board",
        Body = "You can have one at a time. When it is due the Goods are taken from your Stockpile and paid for, or you pay the penalty. Everyone sees who signed what.",
    });

    /// <summary>Shows the deals of <paramref name="match"/> from now on.</summary>
    public void Bind(MatchController? match)
    {
        _match = match;
        Refresh();
    }

    public override void _Process(double delta)
    {
        if (_match != null && GodotObject.IsInstanceValid(_match) && !ReferenceEquals(_match.LastView, _shown))
        {
            Refresh();
        }
    }

    /// <summary>Redraws everything from the newest view now.</summary>
    public void Refresh()
    {
        MatchController? match = _match != null && GodotObject.IsInstanceValid(_match) ? _match : null;
        _shown = match?.LastView;
        if (match == null || _shown is not { Market: MarketView market } view)
        {
            (_panel.IsAvailable, _schemesPanel.IsAvailable, _forecastsPanel.IsAvailable) = (false, false, false);
            return;
        }

        SideId? reader = match.ControlledSeat;
        int urgent = ShowTrader(match, view, market) + ShowLoans(match, view, reader);
        Keep(_urgentRows, _urgent, urgent);
        EconomyRecord? rules = match.Definitions?.ModeOrDefault(match.Config.Mode).Economy;
        bool hasBoard = rules?.Contracts != null;
        UiKit.SetActive(_head, hasBoard);
        UiKit.SetActive(_urgent, urgent > 0);
        UiKit.SetActive(_board, hasBoard && ShowContracts(match, view, market, reader) > 0);
        _backMarket.Refresh(match, view);
        _auctionBar.Refresh(match, view);
        _forecast.Refresh(match, view);
        UiKit.SetActive(_noForecast, !_forecast.Visible);
        _panel.IsAvailable = hasBoard || urgent > 0 || view.AuctionHouse != null;
        _schemesPanel.IsAvailable = view.BackMarket != null;
        _forecastsPanel.IsAvailable = rules?.Shocks != null;
    }

    private int ShowTrader(MatchController match, MatchView view, MarketView market)
    {
        if (market.Trader is not TraderVisit visit)
        {
            return 0;
        }

        Vector3 place = market.Landings[visit.Landing].Position.ToGodot();
        RowAt(_urgentRows, _urgent, 0).ShowDeal(
            string.Empty, Colors.White, IconOf(match, visit.Good), DealsText.Trader(visit, view.Tick, match.Config.Goods), DealsText.Sent(market.SentToTrader), "Show", () => LookAt(place));
        return 1;
    }

    private int ShowLoans(MatchController match, MatchView view, SideId? reader)
    {
        int first = view.Market!.Trader == null ? 0 : 1;
        int count = 0;
        foreach (SideView side in view.Sides)
        {
            if (side.Broker?.Loan is not Loan loan)
            {
                continue;
            }

            bool isOwn = side.Side == reader;
            int stock = side.Goods?[loan.Good] ?? 0;
            RowAt(_urgentRows, _urgent, first + count).ShowDeal(
                isOwn ? "Loan" : $"{SideNames.Of(side.Side)}'s loan",
                isOwn ? Colors.White : UiTheme.SideInk(SidePaletteResource.Default.Of(side.Side).Colour),
                IconOf(match, loan.Good),
                DealsText.Loan(loan, match.Config.Goods, stock),
                $"deposit {Market.CreditsText.Whole(loan.Deposit)}",
                isOwn ? "Return" : string.Empty,
                isOwn && stock >= loan.Amount ? () => Give(MatchOrder.ReturnLoan) : null);
            count++;
        }

        return count;
    }

    /// <summary>Shows the contracts.</summary>
    /// <returns>How many have a row.</returns>
    private int ShowContracts(MatchController match, MatchView view, MarketView market, SideId? reader)
    {
        // The own one first, then those of others, then those still open.
        Contract[] contracts = [.. market.Contracts.OrderBy(contract => contract.Side == null ? 2 : contract.Side == reader ? 0 : 1)];
        bool canSign = reader != null && !contracts.Any(contract => contract.Side == reader) && view.SideOf(reader.Value) is { IsDefeated: false };
        for (int i = 0; i < contracts.Length; i++)
        {
            Contract contract = contracts[i];
            bool isOwn = contract.Side != null && contract.Side == reader;
            // Of a rival's too, while the player reads its Stockpile.
            int? stock = reader != null && contract.Side is SideId signer ? view.SideOf(signer)?.Goods?[contract.Good] : null;
            Action? asked = isOwn ? (stock >= contract.Amount ? () => Give(MatchOrder.DeliverContract) : null)
                : canSign ? () => Give(side => MatchOrder.SignContract(side, contract.Id)) : null;
            RowAt(_contractRows, _board, i).ShowDeal(
                contract.Side is SideId signed ? isOwn ? "You" : SideNames.Of(signed) : string.Empty,
                contract.Side is SideId by ? UiTheme.SideInk(SidePaletteResource.Default.Of(by).Colour) : Colors.White,
                IconOf(match, contract.Good),
                DealsText.Contract(contract, match.Config.Goods, stock),
                DealsText.Pay(contract),
                isOwn ? "Deliver" : contract.Side == null && reader != null ? "Sign" : string.Empty,
                asked);
        }

        for (int i = 0; i < market.ComingContracts.Count; i++)
        {
            ComingContract soon = market.ComingContracts[i];
            RowAt(_contractRows, _board, contracts.Length + i).ShowDeal(
                "Soon", Colors.White, IconOf(match, soon.Good), DealsText.Coming(soon, view.Tick, match.Config.Goods), DealsText.Pay(soon), string.Empty, null);
        }

        int count = contracts.Length + market.ComingContracts.Count;
        Keep(_contractRows, _board, count);
        int open = contracts.Count(contract => contract.Side == null);
        UiKit.SetText(_head, $"Contracts: {(open == 0 ? "none" : open)} open");
        return count;
    }

    private static Texture2D? IconOf(MatchController match, DefinitionId good) => match.Config.GetGoodDefinition(good)?.Icon;

    private DealRow RowAt(List<DealRow> rows, Container parent, int index)
    {
        while (rows.Count <= index)
        {
            DealRow row = _rowScene.Instantiate<DealRow>();
            parent.AddChild(row);
            rows.Add(row);
        }

        return rows[index];
    }

    /// <summary>Hides the rows after the first <paramref name="count"/>.</summary>
    private void Keep(List<DealRow> rows, Container parent, int count)
    {
        if (count > 0)
        {
            RowAt(rows, parent, count - 1);
        }

        for (int i = 0; i < rows.Count; i++)
        {
            UiKit.SetActive(rows[i], i < count);
        }
    }

    private void LookAt(Vector3 place)
    {
        if (GetViewport()?.GetCamera3D() is RtsCameraController camera)
        {
            camera.CenterOn(place);
        }
    }

    private void Give(Func<SideId, MatchOrder> order)
    {
        if (_match?.ControlledSeat is SideId player)
        {
            HudOrders.Give(this, _match, order(player), HearOutcome);
        }
    }

    private void HearOutcome(OrderOutcome outcome)
    {
        if (outcome is { Succeeded: true, Kind: MatchOrderKind.DeliverContract })
        {
            NexusClashAudio.PlayCue(this, AudioCue.Sale);
        }
    }
}
