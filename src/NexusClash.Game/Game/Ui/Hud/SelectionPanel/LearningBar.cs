using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Hud.Research;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.SelectionPanel;

/// <summary>
/// What goes on in a building to learn in, authored in learning_bar.tscn, and what its player can do about it: write a paper, open the dome, choose what to test, and have a Field Laboratory carried somewhere
/// else. What a hall studies is in <see cref="StudyBar"/>.
/// </summary>
public sealed partial class LearningBar : VBoxContainer
{
    [Export] private Label _status = null!;
    [Export] private OptionButton _paper = null!;
    [Export] private OptionButton _test = null!;
    [Export] private UiButton _domeButton = null!;
    [Export] private UiButton _moveButton = null!;

    /// <summary>What the list of papers offers, by number, below its first line, which is for none.</summary>
    private readonly List<int> _papers = [];
    private DefinitionId? _testsOf;
    private BuildingView? _building;
    private MatchController? _match;

    /// <summary>Raised with the laboratory whose player wants to pick where it goes.</summary>
    public event Action<BuildingView>? MoveAsked;

    public string StatusText => Visible && _status.Visible ? _status.Text : string.Empty;
    public OptionButton Paper => _paper;
    public OptionButton Test => _test;
    public UiButton DomeButton => _domeButton;
    public UiButton MoveButton => _moveButton;

    public override void _Ready()
    {
        UiKit.AddTooltip(_paper, () => new TooltipContent
        {
            Title = "Write a paper",
            Body = "They copy what you know, or what lies here half studied, instead of studying. Another Side learns from it as from Hearsay: sell it, keep it in an Archive Vault, or have it stolen.",
        });
        UiKit.AddTooltip(_test, () => new TooltipContent
        {
            Title = "What to test",
            Body = "Haulers bring it, and it is used up. Everybody hears where you test. Another choice breaks off the test that is on.",
        });
        UiKit.AddTooltip(_domeButton, () => new TooltipContent
        {
            Title = IsDomeOpen ? "Shut the dome" : "Open the dome",
            Body = $"With an open dome its crew learns from each Omen, and more from a Storm. Halfway through a Storm lightning may hit an open dome{(Record?.Sky is SkyRecord sky ? $", {sky.HitPerMille / 10f:0.#} times in a hundred" : string.Empty)}: that breaks the building and hurts who is inside.",
        });
        UiKit.AddTooltip(_moveButton, () => new TooltipContent
        {
            Title = "Carry it elsewhere",
            Body = $"Both of its crew pack it, take the samples along and set it up where you click, within {Record?.Expedition?.Reach:0} m of a strange place.",
            Warning = HasWholeCrew ? null : "Needs both of its crew inside",
        });
    }

    /// <summary>Says what goes on in <paramref name="building"/>, and shows what the player can do about it when they <paramref name="controls"/> it. Hides for any other building.</summary>
    public void Refresh(BuildingView building, MatchController? match, bool controls)
    {
        if (building.IsRemembered || match == null)
        {
            Clear();
            return;
        }

        (_building, _match) = (building, match);
        string status = LearningText.Of(building, match);
        UiKit.SetActive(_status, status.Length > 0);
        UiKit.SetText(_status, status);
        LearningDetail? own = controls ? building.Detail?.Learning : null;
        ShowPapers(own);
        ShowTests(own);
        UiKit.SetActive(_domeButton, own != null && Record?.Sky != null);
        _domeButton.Text = IsDomeOpen ? "Shut the dome" : "Open the dome";
        _domeButton.ThemeTypeVariation = IsDomeOpen ? UiStyles.HudSmallAmberButton : UiStyles.HudSmallButton;
        UiKit.SetActive(_moveButton, own is { PackedPercent: null } && Record?.Expedition != null);
        _moveButton.Interactable = HasWholeCrew;
        UiKit.SetActive(this, status.Length > 0 || _paper.Visible || _test.Visible || _domeButton.Visible || _moveButton.Visible);
    }

    /// <summary>Hides the bar and forgets the building.</summary>
    public void Clear()
    {
        (_building, _match) = (null, null);
        UiKit.SetActive(this, false);
    }

    /// <summary>Connected to the list of papers: its first line is for none.</summary>
    public void OnPaperSelected(int index)
    {
        if (_building is BuildingView building && _match?.TreeOf(building.Side) is ResearchTree tree)
        {
            HudOrders.Give(this, _match, MatchOrder.CopyPaper(building.Side, building.Id, index == 0 ? null : tree[_papers[index - 1]].Id));
        }
    }

    /// <summary>Connected to the list of tests.</summary>
    public void OnTestSelected(int index)
    {
        if (_building is BuildingView building && Record?.Study?.Tests is { } tests)
        {
            HudOrders.Give(this, _match, MatchOrder.SetTest(building.Side, building.Id, tests[index].Good));
        }
    }

    /// <summary>Connected to the dome button.</summary>
    public void OnDomePressed()
    {
        if (_building is BuildingView building)
        {
            HudOrders.Give(this, _match, MatchOrder.SetDome(building.Side, building.Id, !IsDomeOpen));
        }
    }

    /// <summary>Connected to the button that has the laboratory carried.</summary>
    public void OnMovePressed()
    {
        if (_building is BuildingView building)
        {
            NexusClashAudio.PlayCue(this, AudioCue.UiClick);
            MoveAsked?.Invoke(building);
        }
    }

    private bool IsDomeOpen => _building?.Learning?.IsDomeOpen == true;
    private bool HasWholeCrew => _building?.Detail?.Interior is InteriorView inside && inside.Units.Count >= 2;
    private BuildingRecord? Record => _building is BuildingView building ? _match?.Definitions?.GetBuilding(building.Definition) : null;

    /// <summary>What can be written down there: all its Side knows, and what lies there half studied. The match has the last word.</summary>
    private void ShowPapers(LearningDetail? own)
    {
        bool isShown = own != null && Record is { Study.Tests.Count: 0 } && _match!.Config.Research?.CopySeconds > 0;
        List<int> found = [];
        if (isShown && _match!.TreeOf(_building!.Side) is ResearchTree tree && _match.LastView?.SideOf(_building.Side)?.Research?.Notes is ResearchNotesView notes)
        {
            found.AddRange(ResearchText.Numbers(notes.Known).Union(notes.Studies.Where(study => study.Building == _building.Id && study.Knowledge > 0f).Select(study => study.Technology)).Order());
            if (!found.SequenceEqual(_papers) && !_paper.GetPopup().Visible)
            {
                _papers.Clear();
                _papers.AddRange(found);
                _paper.Clear();
                _paper.AddItem("Write no paper");
                _papers.ForEach(number => _paper.AddItem($"Paper on {_match.Config.TechnologyNameOf(tree[number].Id)}"));
            }
        }

        UiKit.SetActive(_paper, isShown && _papers.Count > 0);
        Choose(_paper, own?.Copying is int copied ? _papers.IndexOf(copied) + 1 : 0);
    }

    private void ShowTests(LearningDetail? own)
    {
        ValueList<TestRecord> tests = own == null ? [] : Record?.Study?.Tests ?? [];
        UiKit.SetActive(_test, tests.Count > 0);
        if (tests.Count == 0)
        {
            return;
        }

        if (_testsOf != _building!.Definition)
        {
            _testsOf = _building.Definition;
            _test.Clear();
            foreach (TestRecord test in tests)
            {
                _test.AddItem(LearningText.OfTest(test, _match!.Config));
            }
        }

        Choose(_test, own!.Test);
    }

    /// <summary>Shows what the match says, but not under the hand of who is choosing.</summary>
    private static void Choose(OptionButton list, int index)
    {
        if (index < list.ItemCount && list.Selected != index && !list.GetPopup().Visible)
        {
            list.Selected = index;
        }
    }
}
