using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Cards;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Hud.Market;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.Schemes;

/// <summary>
/// The Back Market in the deals panel, authored in back_market_bar.tscn: what lies on the stall with what it costs the player now, and below it the Schemes the player holds,
/// each used with a click and then one on what it is for. Under them stands what the player has working that is at no building. A Spectator sees what every Side holds and buys nothing.
/// </summary>
public sealed partial class BackMarketBar : VBoxContainer
{
    [Export] private Container _stall = null!;
    [Export] private Control _pocketRow = null!;
    [Export] private Container _pocket = null!;
    [Export] private Label _working = null!;
    [Export] private PackedScene _buttonScene = null!;

    private readonly List<SchemeButton> _stallButtons = [];
    private readonly List<SchemeButton> _pocketButtons = [];

    /// <summary>Raised when the player clicks a Scheme they hold.</summary>
    public event Action<DefinitionId>? SchemePicked;

    /// <summary>The Scheme that waits for its target, which is lit; null when none does.</summary>
    public DefinitionId? Picked { get; set; }

    /// <summary>Whether another part of the HUD shows a card at work, so that it needs no line here.</summary>
    public Func<EntityId, bool>? IsListedElsewhere { get; set; }

    /// <summary>The places of the stall, in order.</summary>
    public IReadOnlyList<SchemeButton> StallButtons => _stallButtons;

    /// <summary>The Schemes held, as far as the viewer knows of them.</summary>
    public IReadOnlyList<SchemeButton> PocketButtons => [.. _pocketButtons.Where(button => button.Visible)];

    /// <summary>What to pick for the Scheme that waits, and the cards at work that are at no building.</summary>
    public string WorkingText => _working.Visible ? _working.Text : string.Empty;

    /// <summary>Shows the Back Market of <paramref name="view"/>, or nothing in a mode without one.</summary>
    public void Refresh(MatchController match, MatchView view)
    {
        UiKit.SetActive(this, view.BackMarket != null);
        if (view.BackMarket is not BackMarketView market)
        {
            return;
        }

        SideView? own = match.ControlledSeat is SideId seat ? view.SideOf(seat) : null;
        ShowStall(match, market, own);
        ShowPockets(match, view, own);
        ShowWorking(match, view, own);
    }

    /// <summary>A Side reads of its own cards. One that is there for it to find is a Tell on the Map, and saying it here would give that away.</summary>
    private void ShowWorking(MatchController match, MatchView view, SideView? own)
    {
        List<string> lines = [];
        if (Picked is DefinitionId picked && MatchConfig.FindCard(picked) is CardDefinition waiting)
        {
            lines.Add(waiting.Target switch
            {
                CardTargetKind.Good => "Click a Good in the Market",
                CardTargetKind.RivalSide => "Click a rival in the list on the right",
                CardTargetKind.AnySide => "Click a Side in the list on the right, or yourself",
                CardTargetKind.RivalPlace => "Click a rival's stake or Construction site",
                CardTargetKind.Ground => "Click a place that rivals' Freight passes",
                _ => "Click a building",
            });
        }

        foreach (CardView card in view.Cards.Where(card => card.Target.Building.IsNone && MatchConfig.FindScheme(card.Card) != null))
        {
            bool isFound = own != null && (view.Tells.Any(tell => tell.Id == card.Id) || (card.Target.Side is SideId on && match.Controls(on) && MatchConfig.FindCard(card.Card)?.Target == CardTargetKind.RivalSide));
            if (!isFound && IsListedElsewhere?.Invoke(card.Id) != true && MatchConfig.FindCard(card.Card) is CardDefinition definition)
            {
                lines.Add(SchemesText.Working(definition, card, match.Config.Goods,
                    own != null ? OwnerIfOther(match, definition, card) : view.Tells.FirstOrDefault(tell => tell.Id == card.Id)?.Sender ?? (definition.Target == CardTargetKind.OwnSide ? card.Target.Side : null)));
            }
        }

        UiKit.SetText(_working, string.Join('\n', lines));
        UiKit.SetActive(_working, lines.Count > 0);
    }

    /// <summary>Whose card it is when that is another Side that plays it openly on itself.</summary>
    private static SideId? OwnerIfOther(MatchController match, CardDefinition definition, CardView card) =>
        definition.Target == CardTargetKind.OwnSide && card.Target.Side is SideId side && !match.Controls(side) ? side : null;

    private void ShowStall(MatchController match, BackMarketView market, SideView? own)
    {
        bool hasRoom = own?.Pocket is PocketView pocket && pocket.Held.Count < match.Definitions?.ModeOrDefault(match.Config.Mode).Economy?.Schemes?.MostHeld;
        for (int i = 0; i < market.Slots.Count; i++)
        {
            StallSlotView slot = market.Slots[i];
            SchemeButton button = ButtonAt(_stallButtons, _stall, i);
            if (slot.Scheme is not DefinitionId id || MatchConfig.FindScheme(id) is not SchemeDefinition scheme)
            {
                button.ShowScheme(null, TickerText.Span(Mathf.CeilToInt(slot.SecondsToNext)), null, isPicked: false, asked: null);
                continue;
            }

            var price = new Credits(Credits.Of(scheme.Credits).Hundredths * (own?.Pocket?.PricePerMille ?? 1000) / 1000);
            bool canBuy = hasRoom && own?.Books is { } books && books.SpendingRoom >= price;
            button.ShowScheme(scheme, CreditsText.Whole(price), $"{CreditsText.Whole(price)} Credits", isPicked: false,
                canBuy ? () => HudOrders.Give(this, match, MatchOrder.BuyScheme(own!.Side, slot.Offer)) : null);
        }
    }

    private void ShowPockets(MatchController match, MatchView view, SideView? own)
    {
        int count = 0;
        foreach (SideView side in view.Sides.Where(side => own == null || side.Side == own.Side))
        {
            foreach (DefinitionId id in side.Pocket?.Held ?? [])
            {
                ButtonAt(_pocketButtons, _pocket, count++).ShowScheme(
                    MatchConfig.FindScheme(id), own == null ? SideNames.Of(side.Side) : "Use", null, isPicked: own != null && id == Picked,
                    own != null && !match.HasMatchEnded ? () => SchemePicked?.Invoke(id) : null);
            }
        }

        for (int i = 0; i < _pocketButtons.Count; i++)
        {
            UiKit.SetActive(_pocketButtons[i], i < count);
        }

        UiKit.SetActive(_pocketRow, count > 0);
    }

    private SchemeButton ButtonAt(List<SchemeButton> buttons, Container parent, int index)
    {
        while (buttons.Count <= index)
        {
            SchemeButton button = _buttonScene.Instantiate<SchemeButton>();
            parent.AddChild(button);
            buttons.Add(button);
        }

        return buttons[index];
    }
}
