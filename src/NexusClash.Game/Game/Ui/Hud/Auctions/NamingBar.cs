using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.Auctions;

/// <summary>
/// The Good the player names for an opened Patent that asks for one, authored in naming_bar.tscn. A click on a Good only picks it, and the button below says what naming it means, as some Patents take
/// the first name for good.
/// </summary>
public sealed partial class NamingBar : VBoxContainer
{
    [Export] private Container _goods = null!;
    [Export] private UiButton _nameButton = null!;
    [Export] private PackedScene _goodScene = null!;

    private readonly List<Button> _buttons = [];
    private DefinitionId[] _choices = [];
    private MatchController? _match;
    private CardView? _card;
    private DefinitionId? _picked;

    public UiButton NameButton => _nameButton;

    /// <summary>The Goods to pick from; empty while the bar is hidden.</summary>
    public IReadOnlyList<DefinitionId> Choices => Visible ? _choices : [];

    /// <summary>Shows the Goods the player may name for <paramref name="patent"/>, or nothing when it asks for none or has its name for good.</summary>
    public void Refresh(MatchController match, MatchView view, DefinitionId? patent)
    {
        CardView? card = match.ControlledSeat is SideId player && !match.HasMatchEnded
            ? view.Cards.FirstOrDefault(each => each.Card == patent && each.IsWorking && each.Target.Side == player) : null;
        CardRecord? rules = card != null ? match.Definitions?.ModeOrDefault(match.Config.Mode).Economy?.FindCard(card.Card) : null;
        bool isForGood = rules?.EffectOf<BrandGood>() != null;
        ReplaceRawGoods? replaces = rules?.EffectOf<ReplaceRawGoods>();
        bool isShown = view.Market != null && (isForGood ? card!.Named == null : replaces != null);
        UiKit.SetActive(this, isShown);
        if (!isShown)
        {
            _card = null;
            return;
        }

        if (_card?.Id != card!.Id)
        {
            _picked = null;
        }

        _match = match;
        _card = card;
        _choices = [.. view.Market!.Goods.Select(good => good.Good).Where(good => isForGood || ReplaceRawGoods.IsRaw(good, match.Definitions!))];
        for (int i = 0; i < _choices.Length; i++)
        {
            Button button = ButtonAt(i);
            button.Icon = match.Config.GetGoodDefinition(_choices[i])?.Icon;
            button.TooltipText = match.Config.Goods.GetDisplayName(_choices[i]);
            button.ThemeTypeVariation = _choices[i] == (_picked ?? card.Named) ? UiStyles.HudSmallAmberButton : UiStyles.HudSmallButton;
        }

        for (int i = 0; i < _buttons.Count; i++)
        {
            UiKit.SetActive(_buttons[i], i < _choices.Length);
        }

        string name = _picked is DefinitionId picked ? match.Config.Goods.GetDisplayName(picked) : string.Empty;
        bool waits = card.SecondsToNaming > 0f;
        _nameButton.Text = waits ? $"Another one in {Mathf.CeilToInt(card.SecondsToNaming)} s" : name.Length == 0 ? "Pick a Good" : isForGood ? $"Name {name}, for good" : $"{name} stands in for others";
        _nameButton.Interactable = !waits && _picked != null && _picked != card.Named;
    }

    /// <summary>Picks the Good at <paramref name="index"/> of <see cref="Choices"/>, as a click on its button does.</summary>
    public void Pick(int index)
    {
        _picked = _choices[index];
        if (_match is { LastView: MatchView view } match)
        {
            Refresh(match, view, _card?.Card);
        }
    }

    /// <summary>Connected to the button that names the picked Good.</summary>
    public void OnNamePressed()
    {
        if (_match?.ControlledSeat is SideId player && _card is CardView card && _picked is DefinitionId good)
        {
            HudOrders.Give(this, _match, MatchOrder.NameGood(player, card.Id, good));
        }
    }

    private Button ButtonAt(int index)
    {
        if (index == _buttons.Count)
        {
            Button added = _goodScene.Instantiate<Button>();
            added.Pressed += () => Pick(index);
            _goods.AddChild(added);
            _buttons.Add(added);
        }

        return _buttons[index];
    }
}
