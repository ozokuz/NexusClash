using Godot;
using NexusClash.Match;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Hud.Market;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.Rivals;

/// <summary>
/// One Side in the rivals panel, authored in rival_row.tscn: its name, Worth and Debt. Where the viewer may know what the Worth is made
/// of, a click opens the lines below.
/// </summary>
public sealed partial class RivalRow : VBoxContainer
{
    [Export] private Button _head = null!;
    [Export] private Label _name = null!;
    [Export] private Label _worth = null!;
    [Export] private Label _debt = null!;
    [Export] private Label _mark = null!;
    [Export] private Control _parts = null!;
    [Export] private Label _credits = null!;
    [Export] private Label _stockpile = null!;
    [Export] private Label _claims = null!;
    [Export] private Label _buildings = null!;
    [Export] private Label _debtTaken = null!;
    [Export] private Label _schemes = null!;
    [Export] private Label _share = null!;
    [Export] private ShareLine _shares = null!;

    private bool _canOpen;

    public Button Head => _head;
    public string NameText => _name.Text;
    public string WorthText => _worth.Text;
    public string DebtText => _debt.Text;
    public string ShareText => _share.Text;

    /// <summary>The Side's ten Shares.</summary>
    public ShareLine Shares => _shares;

    /// <summary>True while the lines of the Worth are shown.</summary>
    public bool IsOpen => _parts.Visible;

    public string StockpileText => _stockpile.Text;
    public string DebtTakenText => _debtTaken.Text;

    public override void _Ready()
    {
        UiKit.AddTooltip(_head, Tooltip);
        ReadyBuyouts();
        ReadySends();
        ReadyBooks();
    }

    /// <summary>Shows <paramref name="side"/>, played by the Bot <paramref name="character"/> unless that is empty, with the lines of its Worth when they are <paramref name="open"/> and known.</summary>
    public void ShowSide(SideView side, string character, bool isOwn, bool open)
    {
        if (side.Worth is not SideWorthView worth)
        {
            return;
        }

        UiKit.SetText(_name, $"{SideNames.Of(side.Side)}{(isOwn ? " (you)" : character.Length > 0 ? $", {character}" : string.Empty)}");
        _name.SelfModulate = UiTheme.SideInk(SidePaletteResource.Default.Of(side.Side).Colour);
        UiKit.SetText(_worth, CreditsText.Whole(worth.Worth));
        UiKit.SetText(_share, side.Shares is SideSharesView shares ? CreditsText.Whole(shares.Prices.Open) : "-");
        bool inDebt = worth.Debt > default(Credits);
        UiKit.SetText(_debt, inDebt ? CreditsText.Whole(worth.Debt) : "-");
        string variation = (inDebt ? UiTextStyle.SmallBoldAmber : UiTextStyle.SmallMuted).Variation;
        if (_debt.ThemeTypeVariation != variation)
        {
            _debt.ThemeTypeVariation = variation;
        }

        Modulate = side.IsDefeated ? new Color(1f, 1f, 1f, 0.5f) : Colors.White;
        _canOpen = worth.Parts != null;
        UiKit.SetText(_mark, !_canOpen ? string.Empty : open ? "-" : "+");
        _head.MouseDefaultCursorShape = _canOpen ? CursorShape.PointingHand : CursorShape.Arrow;
        UiKit.SetActive(_parts, open && _canOpen);
        if (worth.Parts is WorthBreakdown parts)
        {
            UiKit.SetText(_credits, CreditsText.Whole(parts.Credits));
            UiKit.SetText(_stockpile, CreditsText.Whole(parts.Stockpile));
            UiKit.SetText(_claims, CreditsText.Whole(parts.Claims));
            UiKit.SetText(_buildings, CreditsText.Whole(parts.Buildings));
            UiKit.SetText(_schemes, CreditsText.Whole(parts.Schemes));
            UiKit.SetText(_debtTaken, CreditsText.Whole(default(Credits) - parts.DebtTaken));
        }
    }

    private TooltipContent Tooltip() => new()
    {
        Title = "Worth, Debt and Share price",
        Body = "What a Side would be worth if it were sold now: its Credits, Goods, Claims and part of its buildings' cost. Debt comes off more than once. A Share costs a part of the Worth, and more for each one sold."
            + (_canOpen ? " Click to see how it adds up." : string.Empty),
    };
}
