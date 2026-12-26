using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Data;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Offers;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.Trade;

/// <summary>One side of an offer the player puts together, authored in trade_item_row.tscn: a Good, places in a Shelter while an Omen is on, or help at a Map event that asks for it, and how much.</summary>
public sealed partial class TradeItemRow : HBoxContainer
{
    private const int IconWidth = 18;
    private const int FirstAmount = 10;

    [Export] private Label _caption = null!;
    [Export] private OptionButton _choice = null!;
    [Export] private Label _amountLabel = null!;
    [Export] private UiButton _fewerButton = null!;
    [Export] private UiButton _moreButton = null!;
    [Export] private string _captionText = string.Empty;

    private readonly List<DefinitionId> _goods = [];
    private bool _hasPlaces;
    private MapEventView? _asker;
    private int _amount = FirstAmount;
    private int _most = FirstAmount;

    /// <summary>Raised when the player chose something else.</summary>
    public event Action? Changed;

    public OptionButton Choice => _choice;
    public UiButton MoreButton => _moreButton;
    public string AmountText => _amountLabel.Text;

    /// <summary>What is chosen; nothing for the first line of the list.</summary>
    public ValueList<OfferItem> Items => _choice.Selected <= 0 ? [] : IsHelp ? [OfferItem.HelpAt(_asker!.Id)] : IsPlaces ? [OfferItem.Places(_amount)] : [OfferItem.Of(_goods[_choice.Selected - 1], _amount)];

    private bool IsHelp => _asker != null && _choice.Selected == _choice.ItemCount - 1;

    private bool IsPlaces => _choice.Selected > _goods.Count && !IsHelp;

    /// <summary>True for places and for papers, of which nobody needs five.</summary>
    private bool IsOneByOne => IsPlaces || (_choice.Selected > 0 && MatchDefinitions.TechnologyOn(_goods[_choice.Selected - 1]) != null);

    public override void _Ready() => UiKit.SetText(_caption, _captionText);

    /// <summary>Lists <paramref name="offered"/>, and places in a Shelter while anybody may offer those. Keeps what is chosen.</summary>
    /// <param name="goods">What they are called and look like.</param>
    /// <param name="offered">What there is to choose from.</param>
    /// <param name="hasPlaces">Whether places are.</param>
    /// <param name="most">The most of a Good in one round.</param>
    /// <param name="asker">The Map event that asks for help now; null when none does.</param>
    public void Bind(MatchGoods goods, IReadOnlyList<DefinitionId> offered, bool hasPlaces, int most, MapEventView? asker = null)
    {
        _most = most;
        if (_goods.SequenceEqual(offered) && _hasPlaces == hasPlaces && _asker?.Id == asker?.Id && _choice.ItemCount > 0)
        {
            return;
        }

        // A paper comes and goes with the last of it.
        bool isHelp = IsHelp;
        int chosen = _choice.Selected <= 0 || isHelp ? 0 : IsPlaces ? (hasPlaces ? offered.Count + 1 : 0) : offered.ToList().IndexOf(_goods[_choice.Selected - 1]) + 1;
        _goods.Clear();
        _goods.AddRange(offered);
        (_hasPlaces, _asker) = (hasPlaces, asker);
        _choice.Clear();
        _choice.AddItem("Nothing");
        foreach (DefinitionId good in _goods)
        {
            _choice.AddIconItem(goods.GetIcon(good), goods.GetDisplayName(good));
            _choice.GetPopup().SetItemIconMaxWidth(_choice.ItemCount - 1, IconWidth);
        }

        if (hasPlaces)
        {
            _choice.AddItem("Places in a Shelter");
        }

        if (asker != null)
        {
            _choice.AddItem($"Help at {MatchConfig.GetMapEventDisplayName(asker.Event)}");
        }

        _choice.Selected = isHelp && asker != null ? _choice.ItemCount - 1 : chosen;
        ShowAmount();
    }

    /// <summary>Chooses <paramref name="amount"/> of <paramref name="good"/>, or places without one.</summary>
    public void Choose(DefinitionId? good, int amount)
    {
        _choice.Selected = good is DefinitionId named ? _goods.IndexOf(named) + 1 : _goods.Count + 1;
        _amount = amount;
        ShowAmount();
        Changed?.Invoke();
    }

    /// <summary>Chooses help at the event that asks for it.</summary>
    public void ChooseHelp()
    {
        _choice.Selected = _choice.ItemCount - 1;
        ShowAmount();
        Changed?.Invoke();
    }

    /// <summary>Connected to the list in trade_item_row.tscn.</summary>
    public void OnChosen(int index)
    {
        _amount = IsOneByOne ? 1 : Mathf.Max(FirstAmount, _amount);
        ShowAmount();
        Changed?.Invoke();
    }

    /// <summary>Connected to the buttons round the amount, bound to -1 and 1.</summary>
    public void OnAmountPressed(int by)
    {
        int step = IsOneByOne ? 1 : (by > 0 ? _amount < 50 : _amount <= 50) ? 5 : 25;
        _amount = Mathf.Clamp(_amount + (by * step), IsOneByOne ? 1 : 5, IsPlaces ? byte.MaxValue : _most);
        ShowAmount();
        Changed?.Invoke();
    }

    private void ShowAmount()
    {
        bool isAny = _choice.Selected > 0 && !IsHelp;
        UiKit.SetText(_amountLabel, isAny ? _amount.ToString() : "–");
        _fewerButton.Interactable = isAny;
        _moreButton.Interactable = isAny;
    }
}
