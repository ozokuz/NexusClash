using Godot;
using NexusClash.Match;
using NexusClash.Research;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.Research;

/// <summary>The picked technology in full, authored in technology_details.tscn: what it does, what it needs and what it takes, how far it is, and the buttons of its player.</summary>
public sealed partial class TechnologyDetails : HBoxContainer
{
    private static readonly Color _unavailable = new(1f, 1f, 1f, 0.35f);

    [Export] private TextureRect _icon = null!;
    [Export] private Label _name = null!;
    [Export] private Label _place = null!;
    [Export] private Label _state = null!;
    [Export] private Label _does = null!;
    [Export] private Label _needs = null!;
    [Export] private Label _knowledge = null!;
    [Export] private UiCostRow _goods = null!;
    [Export] private Control _buttons = null!;
    [Export] private UiButton _studyButton = null!;
    [Export] private UiButton _queueButton = null!;

    public string NameText => _name.Text;
    public string StateText => _state.Text;
    public string DoesText => _does.Text;
    public string NeedsText => _needs.Text;
    public UiButton StudyButton => _studyButton;
    public UiButton QueueButton => _queueButton;

    /// <summary>True when what it does is longer than there is room for.</summary>
    public bool IsCut => _does.GetLineCount() > _does.GetVisibleLineCount();

    /// <summary>Shows technology <paramref name="number"/> of <paramref name="side"/>.</summary>
    /// <param name="hall">The hall where its player would study it; null for whoever isn't its player, or has none.</param>
    /// <param name="isPlayer">Whether the viewer gives the Orders of the Side.</param>
    public void ShowTechnology(MatchConfig config, ResearchTree tree, SideView side, int number, BuildingView? hall, bool isPlayer)
    {
        TechnologyRecord technology = tree[number];
        TechnologyDefinition? authored = config.TechnologyOf(technology.Id);
        ResearchNotesView? notes = side.Research!.Notes;
        _icon.Texture = authored?.Icon;
        UiKit.SetText(_name, authored?.DisplayName ?? technology.Id.Value);
        UiKit.SetText(_place, $"{technology.Branch}, {config.TierNameOf(side.Side, technology.Tier)}");
        UiKit.SetText(_does, authored?.Describe());
        UiKit.SetText(_knowledge, $"{technology.Knowledge} Knowledge");
        _goods.SetCost(technology.Goods, goods: config.Goods);
        TechnologySet needs = notes == null ? default : tree.NeedsOf(number, notes.Shown);
        UiKit.SetText(_needs, needs.IsEmpty ? "Needs no other" : $"Needs {ResearchText.Names(tree, ResearchText.Numbers(needs), config)}");
        UiKit.SetActive(_buttons, isPlayer);
        if (notes == null)
        {
            UiKit.SetText(_state, "Everybody has heard of this");
            _state.ThemeTypeVariation = UiTextStyle.SmallMuted.Variation;
            return;
        }

        TechnologyStatus status = TechnologyStatus.Of(tree, notes, side.Progress.Tier, number);
        bool mayStudy = status.State is TechnologyState.Open or TechnologyState.Begun or TechnologyState.Studied;
        UiKit.SetText(_state, isPlayer && mayStudy && hall == null ? "Build a Study Hall to study it" : ResearchText.Of(status, technology, notes, tree, side.Side, config));
        _state.ThemeTypeVariation = (status.State switch
        {
            TechnologyState.Known => UiTextStyle.SmallBoldGood,
            TechnologyState.NeedsTier or TechnologyState.NeedsOther => UiTextStyle.SmallBoldBad,
            _ => UiTextStyle.SmallBoldAmber,
        }).Variation;
        _studyButton.Text = status.State == TechnologyState.Studied ? "Stop" : "Study now";
        _studyButton.Interactable = mayStudy && hall != null;
        _studyButton.Modulate = _studyButton.Interactable ? Colors.White : _unavailable;
        _queueButton.Text = status.Place > 0 ? "Out of the queue" : "Queue";
        _queueButton.Interactable = status.Place > 0 || status.State is TechnologyState.Open or TechnologyState.Begun or TechnologyState.NeedsOther;
        _queueButton.Modulate = _queueButton.Interactable ? Colors.White : _unavailable;
    }
}
