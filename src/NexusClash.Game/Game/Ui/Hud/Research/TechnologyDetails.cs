using Godot;
using NexusClash.Match;
using NexusClash.Research;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.Research;

/// <summary>
/// The picked technology in full, authored in technology_details.tscn: what it does, what it needs, what it takes and what makes it cheaper, how far it is, and the
/// buttons of its player. Before a fork closes, it says what would be lost and the buttons are the yes and the no.
/// </summary>
public sealed partial class TechnologyDetails : HBoxContainer
{
    private static readonly Color _unavailable = new(1f, 1f, 1f, 0.35f);

    [Export] private TextureRect _icon = null!;
    [Export] private Label _name = null!;
    [Export] private Label _place = null!;
    [Export] private Label _state = null!;
    [Export] private Label _does = null!;
    [Export] private Label _needs = null!;
    [Export] private Label _cheaper = null!;
    [Export] private Label _knowledge = null!;
    [Export] private UiCostRow _goods = null!;
    [Export] private Control _buttons = null!;
    [Export] private UiButton _studyButton = null!;
    [Export] private UiButton _queueButton = null!;

    public string NameText => _name.Text;
    public string StateText => _state.Text;
    public string DoesText => _does.Text;
    public string NeedsText => _needs.Text;
    public string CheaperText => _cheaper.Text;
    public string PriceText => _knowledge.Text;
    public UiButton StudyButton => _studyButton;
    public UiButton QueueButton => _queueButton;

    /// <summary>True when what it does is longer than there is room for.</summary>
    public bool IsCut => _does.GetLineCount() > _does.GetVisibleLineCount();

    /// <summary>Shows technology <paramref name="number"/> of <paramref name="side"/>.</summary>
    /// <param name="hall">The hall where its player would study it; null for whoever isn't its player, or has none.</param>
    /// <param name="isPlayer">Whether the viewer gives the Orders of the Side.</param>
    /// <param name="closes">What the player is asked to give up for it; empty while nobody asks.</param>
    public void ShowTechnology(MatchConfig config, ResearchTree tree, SideView side, int number, BuildingView? hall, bool isPlayer, TechnologySet closes)
    {
        TechnologyRecord technology = tree[number];
        TechnologyDefinition? authored = config.TechnologyOf(technology.Id);
        ResearchNotesView? notes = side.Research!.Notes;
        _icon.Texture = authored?.Icon;
        UiKit.SetText(_name, authored?.DisplayName ?? technology.Id.Value);
        UiKit.SetText(_place, $"{technology.Branch}, {config.TierNameOf(side.Side, technology.Tier)}");
        UiKit.SetText(_does, authored?.Describe());
        UiKit.SetText(_knowledge, $"{technology.Knowledge} Knowledge");
        _knowledge.ThemeTypeVariation = UiTextStyle.SmallBold.Variation;
        _goods.SetCost(technology.Goods, goods: config.Goods);
        TechnologySet needs = notes == null ? default : tree.NeedsOf(number, notes.Shown);
        UiKit.SetText(_needs, (needs.IsEmpty ? "Needs no other" : $"Needs {ResearchText.Names(tree, ResearchText.Numbers(needs), config)}")
            + (notes != null ? ResearchText.ForkOf(tree, notes, number, config) : string.Empty));
        UiKit.SetActive(_buttons, isPlayer);
        if (notes == null)
        {
            UiKit.SetText(_state, side.Research.Heard.Contains(number) ? "Everybody has heard of this" : "You have seen them use this");
            _state.ThemeTypeVariation = UiTextStyle.SmallMuted.Variation;
            UiKit.SetText(_cheaper, string.Empty);
            UiKit.SetActive(_cheaper, false);
            return;
        }

        var status = TechnologyStatus.Of(tree, notes, side.Progress.Tier, number);
        string cheaper = ResearchText.CheaperBy(status, technology, authored, side.Progress.Tier, isPlayer, config);
        cheaper += notes.Kept.Contains(number) && status.State != TechnologyState.Known ? $"{(cheaper.Length > 0 ? "\n" : string.Empty)}{(isPlayer ? "Your" : "The")} Archive Vault keeps a copy: these notes are safe" : string.Empty;
        UiKit.SetText(_cheaper, cheaper);
        UiKit.SetActive(_cheaper, cheaper.Length > 0);
        UiKit.SetText(_knowledge, status.Price < technology.Knowledge ? $"{status.Price} Knowledge, not {technology.Knowledge}" : $"{status.Price} Knowledge");
        _knowledge.ThemeTypeVariation = (status.Price < technology.Knowledge ? UiTextStyle.SmallBoldGood : UiTextStyle.SmallBold).Variation;
        bool mayStudy = status.State is TechnologyState.Open or TechnologyState.Begun or TechnologyState.Studied;
        UiKit.SetText(_state, isPlayer && mayStudy && hall == null ? "Build a Study Hall to study it" : ResearchText.Of(status, technology, notes, tree, side.Side, isPlayer, config));
        _state.ThemeTypeVariation = (status.State switch
        {
            TechnologyState.Known => UiTextStyle.SmallBoldGood,
            TechnologyState.NeedsTier or TechnologyState.NeedsOther or TechnologyState.Closed => UiTextStyle.SmallBoldBad,
            _ => UiTextStyle.SmallBoldAmber,
        }).Variation;
        if (!closes.IsEmpty)
        {
            UiKit.SetText(_state, $"This closes {ResearchText.Names(tree, ResearchText.Numbers(closes), config)} to you for good");
            _state.ThemeTypeVariation = UiTextStyle.SmallBoldBad.Variation;
            (_studyButton.Text, _queueButton.Text) = ("Yes, for good", "No");
            (_studyButton.Interactable, _queueButton.Interactable) = (true, true);
            (_studyButton.Modulate, _queueButton.Modulate) = (Colors.White, Colors.White);
            return;
        }

        _studyButton.Text = status.State == TechnologyState.Studied ? "Stop" : "Study now";
        _studyButton.Interactable = mayStudy && hall != null;
        _studyButton.Modulate = _studyButton.Interactable ? Colors.White : _unavailable;
        _queueButton.Text = status.Place > 0 ? "Out of the queue" : "Queue";
        _queueButton.Interactable = status.Place > 0 || status.State is TechnologyState.Open or TechnologyState.Begun or TechnologyState.NeedsOther;
        _queueButton.Modulate = _queueButton.Interactable ? Colors.White : _unavailable;
    }
}
