using System;
using System.Linq;
using Godot;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Hud.Research;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.SelectionPanel;

/// <summary>What a Study Hall studies and how far it is, one line for each technology with a bar for the first, authored in study_bar.tscn, with a button that opens the tree to choose something else.</summary>
public sealed partial class StudyBar : VBoxContainer
{
    [Export] private Label _title = null!;
    [Export] private Control _progress = null!;
    [Export] private Control _progressFill = null!;
    [Export] private UiButton _button = null!;

    private EntityId _building;

    /// <summary>Raised with the hall whose player wants to see the tree.</summary>
    public event Action<EntityId>? TreeAsked;

    public string TitleText => IsVisibleInTree() ? _title.Text : string.Empty;
    public UiButton Button => _button;

    public override void _Ready() => UiKit.AddTooltip(_button, () => new TooltipContent
    {
        Title = "Research",
        Hotkey = ControlBindings.Current.Label(GameActions.ToggleResearch),
        Body = "Choose what this hall studies. What it leaves keeps its Knowledge, but all of it is lost with the building.",
    });

    /// <summary>Shows what goes on in <paramref name="building"/> to those who may read its Side's notes; hides for any other building.</summary>
    public void Refresh(BuildingView building, MatchController? match, bool controls)
    {
        if (building.IsRemembered || building.IsUnderConstruction == true || match?.Definitions?.GetBuilding(building.Definition).Study == null
            || match.TreeOf(building.Side) is not ResearchTree tree || match.LastView?.SideOf(building.Side)?.Research?.Notes is not ResearchNotesView notes)
        {
            Clear();
            return;
        }

        _building = building.Id;
        StudyView[] studies = [.. notes.Studies.Where(each => each.IsOpen && each.Building == building.Id)];
        StudyView? study = studies.FirstOrDefault();
        UiKit.SetText(_title, study == null && !controls ? "Nothing is being studied"
            : study == null ? ResearchText.OfHall(null, tree, notes, match.Config)
            : string.Join("\n", studies.Select(each => ResearchText.OfHall(each, tree, notes, match.Config))));
        UiKit.SetActive(_progress, study != null);
        _progressFill.AnchorRight = study == null ? 0f : Mathf.Clamp(study.Knowledge / Mathf.Max(1, notes.Of(tree, study.Technology).Price), 0f, 1f);
        UiKit.SetActive(_button, controls);
        UiKit.SetActive(this, true);
    }

    public void Clear() => UiKit.SetActive(this, false);

    /// <summary>Connected to the button in study_bar.tscn.</summary>
    public void OnPressed() => TreeAsked?.Invoke(_building);
}
