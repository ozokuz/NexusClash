using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.Research;

/// <summary>
/// The research of a Side, authored in research_screen.tscn as the content of a panel over the whole screen: the tree, and below it the picked technology with what its player can do. The match goes on behind it.
/// A player also looks up what is known of the others, and a Spectator reads the notes of all. It has the keyboard while it is open (ResearchScreen.Keys.cs).
/// </summary>
public sealed partial class ResearchScreen : PanelContainer
{
    [Export] private TechnologyBoard _board = null!;
    [Export] private TechnologyDetails _details = null!;
    [Export] private Label _now = null!;
    [Export] private Container _tabsRoot = null!;
    [Export] private PackedScene _tabScene = null!;
    [Export] private UiButton _hallButton = null!;
    [Export] private UiKeyedText _keys = null!;

    /// <summary>What the keys do for whoever only reads this tree; the scene has what they do for its player.</summary>
    private const string ReadersKeys = "Arrows: pick    {key:research_next_side}: next Side    Esc: close";

    private readonly List<UiButton> _tabs = [];
    private string _playersKeys = string.Empty;
    private MatchController? _match;
    private MatchView? _shown;
    private bool _isOpen;
    private SideId? _side;
    private DefinitionId? _picked;
    private EntityId _hall;

    /// <summary>Whether its panel shows it, and so whether it has the keyboard.</summary>
    public bool IsOpen => _isOpen;
    public TechnologyBoard Board => _board;
    public TechnologyDetails Details => _details;
    public string NowText => _now.Text;
    public UiButton HallButton => _hallButton;
    public IReadOnlyList<UiButton> Tabs => [.. _tabs.Where(tab => tab.Visible)];
    public DefinitionId? Picked => _picked;

    /// <summary>The Side whose tree shows.</summary>
    public SideId? ShownSide => _side;

    /// <summary>Whether anybody learns anything in this match, so that there is something to open.</summary>
    public bool HasResearch => Researching.Length > 0 && !_match!.HasMatchEnded;

    private bool HasMatch => _match != null && IsInstanceValid(_match) && _match.Config != null;

    /// <summary>The Sides with research, the player's own first.</summary>
    private SideId[] Researching => !HasMatch ? [] :
        [.. (_match!.LastView?.Sides ?? []).Where(side => side.Research != null).Select(side => side.Side).OrderBy(side => side != _match.ControlledSide)];

    /// <summary>The halls where the player could study, in the order they were built.</summary>
    private BuildingView[] Halls => [.. _match!.LastView!.Buildings.Where(building => building.Side == _match.ControlledSide && !building.IsRemembered
        && building.IsUnderConstruction != true && _match.Definitions?.GetBuilding(building.Definition).Study != null)];

    public override void _Ready()
    {
        _playersKeys = _keys.Source;
        _board.Picked += number => Pick(number);
        _board.Resized += ShowAgain;
        VisibilityChanged += FollowPanel;
        FollowPanel();
        UiKit.AddTooltip(_details.QueueButton, () => new TooltipContent
        {
            Title = "What comes next",
            Hotkey = ControlBindings.Current.Label(GameActions.QueueTechnology),
            Body = KeyText.Fill("Every hall that has finished takes the first of the queue. Move one with {key:modifier_add} and the left and right arrow keys."),
        });
    }

    public void Bind(MatchController? match)
    {
        (_match, _shown, _side, _picked, _hall, _question) = (match, null, null, null, EntityId.None, null);
        Refresh();
    }

    public override void _Process(double delta)
    {
        if (_isOpen && (!HasMatch || !ReferenceEquals(_shown, _match!.LastView)))
        {
            Refresh();
        }
    }

    /// <summary>Begins with the player's own tree each time the panel shows it, and lets go of the keyboard and of a question when it no longer does.</summary>
    private void FollowPanel()
    {
        if (_isOpen == IsVisibleInTree())
        {
            return;
        }

        _isOpen = !_isOpen;
        HoldKeyboard(_isOpen);
        if (_isOpen)
        {
            AddToGroup(UiGroups.OpenResearch);
            _side = (HasMatch ? _match!.ControlledSide : null) ?? _side;
            Refresh();
        }
        else
        {
            RemoveFromGroup(UiGroups.OpenResearch);
            (_question, _hall) = (null, EntityId.None);
        }
    }

    /// <summary>Studies in <paramref name="hall"/> from now on, until the panel closes.</summary>
    public void ChooseHall(EntityId hall)
    {
        _hall = hall;
        Refresh();
    }

    /// <summary>Shows the research of <paramref name="side"/>.</summary>
    public void ShowSide(SideId side)
    {
        _side = side;
        _question = null;
        Refresh();
    }

    /// <summary>Picks <paramref name="technology"/>, if the tree on screen has it.</summary>
    public void PickTechnology(DefinitionId technology)
    {
        if (_side is SideId side && _match?.TreeOf(side)?.NumberOf(technology) is int number)
        {
            Pick(number);
        }
    }

    /// <summary>Shows what the last view says.</summary>
    public void Refresh()
    {
        SideId[] sides = Researching;
        if (!_isOpen || sides.Length == 0 || _match!.HasMatchEnded)
        {
            return;
        }

        _shown = _match.LastView;
        _side = _side is SideId wanted && sides.Contains(wanted) ? wanted : sides[0];
        ShowTabs(sides);
        SideView side = _shown!.SideOf(_side.Value)!;
        ResearchTree tree = _match.TreeOf(_side.Value)!;
        bool isPlayer = _match.ControlledSide == _side;
        int? picked = PickedIn(tree, side.Research!);
        _board.ShowTree(_match.Config, tree, side, _match.Definitions!.RightsOf(_match.Config.FactionOf(_side.Value).Id, _match.Config.Mode).Tiers.Count, picked);
        BuildingView[] halls = isPlayer ? Halls : [];
        BuildingView? hall = HallFor(picked, side.Research!.Notes, halls);
        UiKit.SetActive(_details, picked != null);
        if (picked is int number)
        {
            _details.ShowTechnology(_match.Config, tree, side, number, hall, isPlayer, AskedAbout(tree, side.Research.Notes, number));
        }

        UiKit.SetActive(_hallButton, halls.Length > 1);
        _hallButton.Text = $"Hall {Array.FindIndex(halls, each => each.Id == hall?.Id) + 1} of {halls.Length}";
        UiKit.SetText(_now, NowOf(tree, side.Research.Notes));
        _keys.Source = isPlayer ? _playersKeys : ReadersKeys;
    }

    /// <summary>Connected in research_screen.tscn: the next hall is the one that the player's Orders go to.</summary>
    public void OnHallPressed()
    {
        BuildingView[] halls = Halls;
        if (halls.Length > 0 && _match!.TreeOf(_side!.Value) is ResearchTree tree && _shown!.SideOf(_side.Value)?.Research is ResearchView research)
        {
            EntityId now = HallFor(PickedIn(tree, research), research.Notes, halls)?.Id ?? EntityId.None;
            _hall = halls[(Array.FindIndex(halls, hall => hall.Id == now) + 1) % halls.Length].Id;
            Refresh();
        }
    }

    /// <summary>Connected in research_screen.tscn: studies the picked technology in the hall that is chosen, or stops with it. While the screen asks, it is the yes.</summary>
    public void OnStudyPressed()
    {
        if (!SayYes())
        {
            StudyPick();
        }
    }

    /// <summary>Connected in research_screen.tscn: puts the picked technology last in the queue, after all it still needs, or takes it out. While the screen asks, it is the no.</summary>
    public void OnQueuePressed()
    {
        if (!SayNo())
        {
            QueuePick();
        }
    }

    private void StudyPick()
    {
        if (PlayerPick() is not (SideId side, int number, ResearchTree tree, ResearchNotesView notes) || !_details.StudyButton.Interactable)
        {
            return;
        }

        var status = TechnologyStatus.Of(tree, notes, _shown!.SideOf(side)!.Progress.Tier, number);
        if (status.State == TechnologyState.Studied)
        {
            Give(MatchOrder.StopStudy(side, status.Building));
        }
        else if (HallFor(number, notes, Halls) is BuildingView hall && MayClose([number], number, isForQueue: false, tree, notes))
        {
            Give(MatchOrder.Study(side, hall.Id, tree[number].Id));
        }
    }

    private void QueuePick()
    {
        // The answer to the question comes while the buttons stand for yes and no.
        if (PlayerPick() is not (SideId side, int number, ResearchTree tree, ResearchNotesView notes) || !(IsAsking || _details.QueueButton.Interactable))
        {
            return;
        }

        if (notes.Queue.Contains(number))
        {
            Give(MatchOrder.UnqueueStudy(side, tree[number].Id));
            return;
        }

        List<int> order = WithNeeds(tree, notes, number);
        if (MayClose(order, number, isForQueue: true, tree, notes))
        {
            order.ForEach(each => Give(MatchOrder.QueueStudy(side, tree[each].Id)));
        }
    }

    /// <summary>Moves the picked technology by <paramref name="step"/> places in the queue.</summary>
    private void MoveInQueue(int step)
    {
        if (PlayerPick() is (SideId side, int number, ResearchTree tree, ResearchNotesView notes) && notes.Queue.ToList().IndexOf(number) is >= 0 and int at
            && at + step >= 0 && at + step < notes.Queue.Count)
        {
            Give(MatchOrder.MoveStudy(side, tree[number].Id, at + step));
        }
    }

    /// <summary>What has to be queued to learn <paramref name="number"/>, in order: all it needs that is neither known, studied nor queued, and then itself.</summary>
    private static List<int> WithNeeds(ResearchTree tree, ResearchNotesView notes, int number)
    {
        TechnologySet done = notes.Known;
        foreach (int queued in notes.Queue)
        {
            done = done.With(queued);
        }

        foreach (StudyView study in notes.Studies)
        {
            done = study.IsOpen ? done.With(study.Technology) : done;
        }

        List<int> order = [];
        Add(number);
        return order;

        void Add(int each)
        {
            if (done.Contains(each))
            {
                return;
            }

            done = done.With(each);
            foreach (int need in ResearchText.Numbers(tree.NeedsOf(each, notes.Shown)))
            {
                Add(need);
            }

            order.Add(each);
        }
    }

    private (SideId Side, int Number, ResearchTree Tree, ResearchNotesView Notes)? PlayerPick() =>
        _isOpen && HasMatch && _side is SideId side && _match!.ControlledSide == side && _match.TreeOf(side) is ResearchTree tree
            && _shown?.SideOf(side)?.Research is { Notes: ResearchNotesView notes } research && PickedIn(tree, research) is int number
            ? (side, number, tree, notes) : null;

    private void Give(MatchOrder order) => HudOrders.Give(this, _match, order, _ => ShowAgain());

    /// <summary>Shows it anew with the next frame.</summary>
    private void ShowAgain() => _shown = null;

    private void Pick(int number)
    {
        if (_side is SideId side && _match?.TreeOf(side) is ResearchTree tree)
        {
            _picked = tree[number].Id;
            _question = null;
            Refresh();
        }
    }

    /// <summary>The number of the picked technology in <paramref name="tree"/>; at first what is studied now, or the first that shows.</summary>
    private int? PickedIn(ResearchTree tree, ResearchView research)
    {
        TechnologySet shown = research.Notes?.Shown ?? research.Named;
        if (_picked is DefinitionId id && tree.NumberOf(id) is int number && shown.Contains(number))
        {
            return number;
        }

        int? first = research.Notes?.Studies.Where(study => study.IsOpen).Select(study => (int?)study.Technology).FirstOrDefault()
            ?? ResearchText.Numbers(shown).Select(each => (int?)each).FirstOrDefault();
        _picked = first is int found ? tree[found].Id : _picked;
        return first;
    }

    /// <summary>Where the player's Orders go: to the hall chosen, else to where the technology is studied, to one with a desk free, or to the first.</summary>
    private BuildingView? HallFor(int? technology, ResearchNotesView? notes, BuildingView[] halls)
    {
        return halls.FirstOrDefault(hall => hall.Id == _hall)
            ?? halls.FirstOrDefault(hall => technology != null && notes?.Studies.Any(study => study.IsOpen && study.Building == hall.Id && study.Technology == technology) == true)
            ?? halls.FirstOrDefault(hall => notes?.Studies.Count(study => study.IsOpen && study.Building == hall.Id) < (hall.Detail?.Learning?.Desks ?? 1))
            ?? halls.FirstOrDefault();
    }

    private string NowOf(ResearchTree tree, ResearchNotesView? notes)
    {
        if (notes == null)
        {
            return $"You hear how much {SideNames.Of(_side!.Value)} learns, and of some things what";
        }

        string[] now = [.. notes.Studies.Where(study => study.IsOpen).Select(study => ResearchText.OfHall(study, tree, notes, _match!.Config))];
        string queue = notes.Queue.Count == 0 ? string.Empty : $". Next: {string.Join(", ", notes.Queue.Select(each => _match!.Config.TechnologyNameOf(tree[each].Id)))}";
        return (now.Length == 0 ? "Nothing is being studied" : string.Join("; ", now)) + queue;
    }

    private void ShowTabs(SideId[] sides)
    {
        while (_tabs.Count < sides.Length)
        {
            UiButton added = _tabScene.Instantiate<UiButton>();
            int index = _tabs.Count;
            _tabsRoot.AddChild(added);
            added.Pressed += () => ShowSide(Researching[index]);
            _tabs.Add(added);
        }

        for (int i = 0; i < _tabs.Count; i++)
        {
            UiKit.SetActive(_tabs[i], i < sides.Length && sides.Length > 1);
            if (i < sides.Length)
            {
                bool isShown = sides[i] == _side;
                _tabs[i].Text = sides[i] == _match!.ControlledSide ? "You" : SideNames.Of(sides[i]);
                _tabs[i].Label.SelfModulate = isShown ? Colors.White : SidePaletteResource.Default.Of(sides[i]).Colour;
                _tabs[i].ThemeTypeVariation = isShown ? UiStyles.SegmentSelectedButton : UiStyles.SegmentButton;
            }
        }
    }
}
