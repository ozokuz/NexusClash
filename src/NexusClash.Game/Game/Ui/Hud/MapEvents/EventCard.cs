using System;
using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.MapEvents;
using NexusClash.MapEvents.Stories;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Kit;
using NexusClash.Ui.MapEvents;
using NexusClash.World;

namespace NexusClash.Ui.Hud.MapEvents;

/// <summary>
/// The card of the Map event the viewer has heard of, authored in event_card.tscn: what goes round before the Call, then what to do, what that brings, what happens if nobody does and the time left, with the
/// <see cref="ContestBoard"/> of its contest below. Once it is over it says for a while how it ended, and between two steps of a chain of events how that stands. A click on its head folds it to the head and the board. Hidden while there is nothing to say.
/// </summary>
public sealed partial class EventCard : PanelContainer
{
    [Export] private Button _head = null!;
    [Export] private TextureRect _icon = null!;
    [Export] private Label _title = null!;
    [Export] private Label _clock = null!;
    [Export] private UiButton _showButton = null!;
    [Export] private Container _lines = null!;
    /// <summary>What was done at the steps before, for an event that is one of a chain.</summary>
    [Export] private Label _history = null!;
    [Export] private Label _task = null!;
    [Export] private Label _prize = null!;
    [Export] private Label _nobody = null!;
    [Export] private ScrollContainer _scroll = null!;
    [Export] private Container _boardRoot = null!;
    /// <summary>How long it says how an event ended, in seconds.</summary>
    [Export] private float _endSeconds = 15f;

    private MatchController? _match;
    private HumanPlayerInput? _input;
    private MatchView? _shown;
    private MapEventDefinition? _definition;
    private ContestBoard? _board;
    private EntityId _shownEvent;
    private bool _isFolded;
    private bool _hasRoom = true;
    private bool _isLeftOpen;
    private int _nextPlace;

    /// <summary>Raised once for each event when the viewer first hears of it before its Call.</summary>
    public event Action<MapEventView>? RumourHeard;

    /// <summary>Raised when the camera shall go to the place of the event with this number among its places.</summary>
    public event Action<Vector3>? LookAsked;

    public string Title => _title.Text;
    public string Clock => _clock.Text;
    public string History => _history.Visible ? _history.Text : string.Empty;
    public string Task => _task.Visible ? _task.Text : string.Empty;
    public string Prize => _prize.Visible ? _prize.Text : string.Empty;
    public string Nobody => _nobody.Visible ? _nobody.Text : string.Empty;
    public UiButton ShowButton => _showButton;
    public Button Head => _head;
    public ContestBoard? Board => _board;

    /// <summary>False while something else needs the room of its lines: it is as if it were folded.</summary>
    public bool HasRoom
    {
        get => _hasRoom;
        set
        {
            _hasRoom = value;
            Fold();
        }
    }

    /// <summary>How low it may reach on the screen, in pixels; what is longer scrolls.</summary>
    public float Lowest { get; set; } = float.MaxValue;

    /// <summary>Takes the height that what it shows needs, up to <see cref="Lowest"/>.</summary>
    public void Fit()
    {
        float needed = _boardRoot.GetCombinedMinimumSize().Y;
        float room = Lowest - GlobalPosition.Y - (GetCombinedMinimumSize().Y - _scroll.GetCombinedMinimumSize().Y);
        _scroll.VerticalScrollMode = needed > room ? ScrollContainer.ScrollMode.Auto : ScrollContainer.ScrollMode.Disabled;
        _scroll.CustomMinimumSize = new Vector2(0f, Mathf.Max(0f, Mathf.Min(needed, room)));
        UiKit.SetActive(_scroll, _boardRoot.Visible && needed > 0f);
        ResetSize();
    }

    public override void _Ready() => UiKit.AddTooltip(_head, () => new TooltipContent
    {
        Title = _title.Text,
        Body = $"{string.Join("\n", new[] { History, Task, Prize, Nobody }.Where(line => line.Length > 0))}\n\nClick to {(_isFolded ? "read" : "fold")} it.".Trim(),
    });

    public void Bind(MatchController? match, HumanPlayerInput? input)
    {
        (_match, _input) = (match, input);
        _shownEvent = default;
        Refresh();
    }

    public override void _Process(double delta)
    {
        if (_match != null && IsInstanceValid(_match) && !ReferenceEquals(_match.LastView, _shown))
        {
            Refresh();
        }

        if (Visible)
        {
            Fit();
        }
    }

    /// <summary>Redraws everything from the newest view now.</summary>
    public void Refresh()
    {
        MatchController? match = _match != null && IsInstanceValid(_match) ? _match : null;
        _shown = match?.LastView;
        if (match == null || _shown?.Events is not MapEventsView events)
        {
            Visible = false;
        }
        else if (events.Current is MapEventView current)
        {
            ShowEvent(match, current);
        }
        else if (events.Last is MapEventEnd last && TickRate.SecondsOf(_shown.Tick - last.ClosedAt) < _endSeconds)
        {
            ShowEnd(match, last);
        }
        else if (events.LeftOpen is MapEventView left)
        {
            ShowEvent(match, left);
        }
        else if (events.Story is StoryView story && MatchConfig.FindStory(story.Id) is StoryDefinition words && words.StateText(story) is { Length: > 0 } state)
        {
            ShowStory(story, words, state);
        }
        else
        {
            Visible = false;
        }
    }

    /// <summary>What goes on in a chain of events while no event does: its head, which unfolds to what was done.</summary>
    private void ShowStory(StoryView story, StoryDefinition words, string state)
    {
        if (_definition != null || !Visible)
        {
            Begin(story.Steps[0]);
            _definition = null;
            (_shownEvent, _isFolded, _isLeftOpen) = (default, true, false);
            Fold();
        }

        UiKit.SetText(_title, words.DisplayName);
        UiKit.SetText(_clock, string.Empty);
        UiKit.SetActive(_showButton, false);
        Say(_history, string.Join(" ", story.Notes.Select(words.TextOf)));
        Say(_task, state);
        Say(_prize, string.Empty);
        Say(_nobody, string.Empty);
        Visible = true;
    }

    private void ShowEvent(MatchController match, MapEventView current)
    {
        if (current.Id != _shownEvent)
        {
            // What is over but goes on is out of the way until somebody asks for it.
            _isLeftOpen = _shown!.Events!.LeftOpen?.Id == current.Id;
            (_shownEvent, _isFolded, _nextPlace) = (current.Id, _isLeftOpen, 0);
            Fold();
            Begin(current.Event);
            if (!current.IsOpen)
            {
                RumourHeard?.Invoke(current);
            }
        }

        UiKit.SetText(_clock, MapEventText.Clock(current));
        _clock.ThemeTypeVariation = (current.IsOpen ? UiTextStyle.SmallBoldAmber : UiTextStyle.SmallBold).Variation;
        UiKit.SetActive(_showButton, current.Grounds.Count > 0);
        bool isOpen = current.IsOpen;
        Say(_history, MapEventText.History(_shown!.Events!.Story, current.Event));
        Say(_task, _definition == null ? string.Empty : _definition.FillAsPlayed(isOpen ? _definition.TaskText : _definition.RumourText, match.Config.PrizePerMille));
        Say(_prize, _definition == null || !isOpen ? string.Empty : MapEventText.PrizeOf(_definition, match.Config.PrizePerMille));
        Say(_nobody, _definition == null || !isOpen ? string.Empty : MapEventText.IfNobody(_definition));
        if (isOpen && _board == null && _definition?.Contest?.Board is PackedScene scene)
        {
            _board = scene.Instantiate<ContestBoard>();
            _boardRoot.AddChild(_board);
        }

        if (isOpen && match.Definitions?.ModeOrDefault(match.Config.Mode).Events?.Get(current.Event) is MapEventRecord rules)
        {
            _board?.Show(current, rules, match, match.ControlledSeat == null ? null : _input);
        }

        Visible = true;
    }

    private void ShowEnd(MatchController match, MapEventEnd last)
    {
        if (_definition?.Id != last.Event.Value || _board != null)
        {
            Begin(last.Event);
        }

        _shownEvent = default;
        _lines.Visible = true;
        _boardRoot.Visible = true;
        UiKit.SetText(_clock, "over");
        _clock.ThemeTypeVariation = UiTextStyle.SmallMuted.Variation;
        UiKit.SetActive(_showButton, false);
        Say(_history, MapEventText.History(_shown?.Events?.Story, last.Event));
        Say(_task, MapEventText.End(last, _definition));
        Say(_prize, last.Contest == null ? string.Empty : _definition?.Contest?.EndText(last.Contest, match.Config) ?? string.Empty);
        Say(_nobody, last.Sides.Count == 0 && _definition != null ? _definition.Fill(_definition.NobodyText) : string.Empty);
        Visible = true;
    }

    /// <summary>Starts over with the event <paramref name="id"/>.</summary>
    private void Begin(DefinitionId id)
    {
        _board?.QueueFree();
        _board = null;
        _definition = MatchConfig.FindMapEvent(id);
        _icon.Texture = _definition?.Icon;
        UiKit.SetText(_title, MatchConfig.GetMapEventDisplayName(id));
    }

    private void Fold()
    {
        _lines.Visible = _hasRoom && !_isFolded;
        _boardRoot.Visible = !(_isLeftOpen && _isFolded);
    }

    private static void Say(Label line, string text)
    {
        UiKit.SetText(line, text);
        UiKit.SetActive(line, text.Length > 0);
    }

    private void OnHeadPressed()
    {
        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        _isFolded = !_isFolded;
        Fold();
    }

    /// <summary>Shows one place after the other, where it has several.</summary>
    private void OnShowPressed()
    {
        if (_shown?.Events is MapEventsView events && (events.Current ?? events.LeftOpen) is { Grounds.Count: > 0 } current)
        {
            NexusClashAudio.PlayCue(this, AudioCue.UiClick);
            LookAsked?.Invoke(events.Grounds[current.Grounds[_nextPlace % current.Grounds.Count]].Position.ToGodot());
            _nextPlace++;
        }
    }
}
