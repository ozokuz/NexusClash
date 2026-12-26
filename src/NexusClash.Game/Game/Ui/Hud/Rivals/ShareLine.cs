using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Hud.Market;
using NexusClash.Ui.Hud.Schemes;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.Rivals;

/// <summary>
/// The ten Shares of one Side in the rivals panel, authored in rival_row.tscn: a <see cref="ShareBox"/> each, the Side's own first, then those of the others in Seat
/// order and the grey ones that a gentleman holds, the open ones last. Behind them stands how long the player has to wait before the next one.
/// </summary>
public sealed partial class ShareLine : HBoxContainer
{
    [Export] private Container _list = null!;
    [Export] private Label _wait = null!;
    [Export] private PackedScene _boxScene = null!;

    /// <summary>What a price is in thousandths of itself while nothing moves it.</summary>
    private const int Usual = 1000;

    private readonly List<ShareBox> _boxes = [];
    private MatchView? _view;
    private EconomyRecord? _economy;
    private SideView? _side;
    private SideView? _player;
    private ShareRecord? _rules;
    private int _settlementSeconds;
    private int _closedFor;

    /// <summary>The player wants to buy a Share from this holder, null for an open one.</summary>
    public event Action<SideId?>? BuyAsked;

    /// <summary>The player wants to sell the Share this holder has.</summary>
    public event Action<SideId?>? SaleAsked;

    public IReadOnlyList<ShareBox> Boxes => _boxes;
    public string WaitText => _wait.Text;

    public override void _Ready()
    {
        for (int i = 0; i < SideShares.Total; i++)
        {
            ShareBox box = _boxScene.Instantiate<ShareBox>();
            _list.AddChild(box);
            box.Pressed += () => BuyAsked?.Invoke(box.Holder);
            box.RightClicked += () => SaleAsked?.Invoke(box.Holder);
            UiKit.AddTooltip(box, () => TooltipOf(box.Holder));
            _boxes.Add(box);
        }
    }

    /// <summary>Shows the Shares of <paramref name="side"/> to <paramref name="player"/>, null for a Spectator. Nobody can trade in them for <paramref name="closedFor"/> more seconds.</summary>
    public void ShowSide(MatchView view, SideView side, SideView? player, EconomyRecord? economy, int closedFor)
    {
        (_view, _economy) = (view, economy);
        _closedFor = closedFor;
        (_side, _player, _rules) = (side, player, economy?.Shares);
        _settlementSeconds = economy?.SettlementSeconds ?? 0;
        UiKit.SetActive(this, side.Shares != null);
        if (side.Shares is not SideSharesView shares)
        {
            return;
        }

        SideId?[] holders = [.. shares.Holders.OrderBy(holder => holder == side.Side ? -1 : (int?)holder ?? int.MaxValue)];
        for (int i = 0; i < _boxes.Count; i++)
        {
            _boxes[i].ShowHolder(holders[i]);
        }

        UiKit.SetText(_wait, closedFor > 0 ? $"Closed {closedFor} s" : player != null && shares.WaitTicks > 0 ? $"Wait {WaitSeconds(shares)} s" : string.Empty);
    }

    /// <summary>What a Share of this Side costs when <paramref name="holder"/> has it, null for an open one; what the player gets for its own.</summary>
    public TooltipContent TooltipOf(SideId? holder)
    {
        if (_side is not { Shares: SideSharesView shares } side || _rules is not ShareRecord rules)
        {
            return new TooltipContent();
        }

        bool isOwn = holder != null && holder == _player?.Side;
        string name = SideNames.Of(side.Side);
        string who = holder is SideId held ? isOwn ? "you" : SideNames.OfHolder(held) : "nobody";
        Credits price = SideCards.SharePriceFrom(_view!, _economy, shares.Prices, holder);
        string body = holder == null ? $"Open. It costs {CreditsText.Exact(price)} Credits."
            : isOwn ? $"Held by you. It sells for {CreditsText.Exact(shares.Prices.Sale)} Credits."
            : $"Held by {who}. Taking it costs {CreditsText.Exact(price)} Credits. {SchemesText.Sentence(who)} gets {CreditsText.Exact(new Credits(price.Hundredths * rules.HolderPerMille / 1000))} of them and can't refuse.";
        if (shares.PricePerMille != Usual)
        {
            body += $" That is {System.Math.Abs(shares.PricePerMille - Usual) / 10f:0.#}% {(shares.PricePerMille < Usual ? "less" : "more")} than its Worth makes it.";
        }

        if (holder != null && holder != side.Side)
        {
            body += $" A rival who holds it gets {rules.DividendPerMille / 10f:0.#}% of what {name} sells, every {_settlementSeconds} s.";
        }

        string action = _player == null || side.IsDefeated && !isOwn ? string.Empty : isOwn ? " Right-click to sell it." : " Click to buy it.";
        return new TooltipContent
        {
            Title = $"Share of {name}",
            Body = body + action,
            Warning = _closedFor > 0 ? $"Nobody can buy or sell these for {_closedFor} s"
                : _player == null || isOwn ? null
                : shares.WaitTicks > 0 ? $"You can buy the next one of {name} in {WaitSeconds(shares)} s"
                : _player.Books is SideBooksView books && books.SpendingRoom < price ? "You can't pay that, not even on Debt"
                : null,
        };
    }

    private static int WaitSeconds(SideSharesView shares) => Mathf.CeilToInt(shares.WaitTicks / (float)TickRate.TicksPerSecond);
}
