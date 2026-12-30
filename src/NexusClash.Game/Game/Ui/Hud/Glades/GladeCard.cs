using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Glades;
using NexusClash.Glades.Openings;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Kit;
using NexusClash.World;

namespace NexusClash.Ui.Hud.Glades;

/// <summary>
/// The card of one Glade in the panel "Glades", authored in glade_card.tscn: what the player's Side knows of it, and buttons to open it, to listen, to answer it from a Camp or to send a Survey party. It is for the Glade that was clicked, else that of the
/// selected Camp, else the one that is called now. Hidden without any.
/// </summary>
public sealed partial class GladeCard : PanelContainer
{
    private const int WideLane = 3;

    /// <summary>How much of the Choices is in sight at least, however little room there is.</summary>
    private const float LeastScroll = 90f;

    private const float ToolPadding = 16f;

    [Export] private Label _title = null!;
    [Export] private Label _clock = null!;
    [Export] private Label _stones = null!;
    [Export] private Label _sign = null!;
    [Export] private Label _story = null!;
    [Export] private Label _changes = null!;
    [Export] private Label _after = null!;
    [Export] private GladeBar _unrest = null!;
    [Export] private Container _tools = null!;
    [Export] private UiButton _width = null!;
    [Export] private UiButton _shut = null!;
    [Export] private UiButton _listen = null!;
    [Export] private UiButton _name = null!;
    [Export] private Label _campHint = null!;
    [Export] private ScrollContainer _scroll = null!;
    [Export] private Container _choices = null!;
    [Export] private SurveyBoard _survey = null!;
    [Export] private GladeBurdens _burdens = null!;
    [Export] private PackedScene _toolScene = null!;
    [Export] private PackedScene _choiceScene = null!;

    private readonly List<UiButton> _openings = [];
    private readonly List<GladeChoiceRow> _rows = [];
    private MatchController? _match;
    private HumanPlayerInput? _input;
    private MatchView? _shown;
    private DefinitionId _openingsOf;
    private bool _isWide;
    private (EntityId Glade, int Choices, int Answers, float Room) _tightAt;
    private int _framesTooTall;

    /// <summary>Raised when the camera shall go there.</summary>
    public event Action<Vector3>? LookAsked;

    /// <summary>The Glade it is about; null while hidden.</summary>
    public GladeView? Glade { get; private set; }

    /// <summary>True while the whole card would be taller than <see cref="Room"/>. The story is then only on the title's tooltip.</summary>
    public bool IsTight { get; private set; }

    /// <summary>How tall it may get, in pixels. What doesn't fit of the Choices is scrolled to.</summary>
    public float Room { get; set; } = float.MaxValue;

    public string Title => _title.Text;
    public string Clock => _clock.Text;
    public string StonesText => _stones.Visible ? _stones.Text : string.Empty;
    public string SignText => _sign.Visible ? _sign.Text : string.Empty;
    public string Story => _story.Visible ? _story.Text : string.Empty;
    /// <summary>What is different about it, for who knows what is inside.</summary>
    public string Changes => _changes.Visible ? _changes.Text : string.Empty;
    public string CampHint => _campHint.Visible ? _campHint.Text : string.Empty;
    public IReadOnlyList<UiButton> OpeningButtons => _openings;
    public UiButton ListenButton => _listen;
    public UiButton ShutButton => _shut;
    public UiButton NameButton => _name;
    public UiButton WidthButton => _width;
    public SurveyBoard Survey => _survey;
    public GladeBurdens Burdens => _burdens;
    public IEnumerable<GladeChoiceRow> Choices => _rows.Where(row => row.Visible);

    public void Bind(MatchController? match, HumanPlayerInput? input)
    {
        if (_input != null && IsInstanceValid(_input))
        {
            _input.GladePicked -= Refresh;
        }

        (_match, _input) = (match, input);
        if (input != null)
        {
            input.GladePicked += Refresh;
        }

        Refresh();
    }

    public override void _ExitTree() => Bind(null, null);

    public override void _Ready() => UiKit.AddTooltip(_title, () => new TooltipContent { Title = _title.Text, Body = Glade?.Content is GladeContentView known && _match?.Config.FindGlade(known.Id) is GladeDefinition inside ? inside.Description : _stones.Text });

    public override void _Process(double delta)
    {
        // In a closed panel nothing is laid out, so there is nothing to measure.
        if (IsVisibleInTree())
        {
            FindTightness();
        }
        else
        {
            (_tightAt, _framesTooTall) = (default, 0);
        }

        if (_match != null && IsInstanceValid(_match) && !ReferenceEquals(_match.LastView, _shown))
        {
            Refresh();
        }

        if (Visible)
        {
            Fit();
        }
    }

    /// <summary>Makes it as small as its texts allow, and no taller than its place.</summary>
    private void Fit()
    {
        float needed = _choices.GetCombinedMinimumSize().Y;
        float room = Mathf.Max(LeastScroll, RoomForChoices());
        _scroll.VerticalScrollMode = needed > room ? ScrollContainer.ScrollMode.Auto : ScrollContainer.ScrollMode.Disabled;
        _scroll.CustomMinimumSize = new Vector2(0f, Mathf.Min(needed, room));
        UiKit.SetActive(_scroll, needed > 0f);
    }

    private float RoomForChoices() => Room - (GetCombinedMinimumSize().Y - _scroll.GetCombinedMinimumSize().Y);

    /// <summary>Leaves the story out once the card was too tall for two frames, as texts wrap only a frame after they changed, and tries it whole again for another Glade, with other room, or once somebody can choose more or less there.</summary>
    private void FindTightness()
    {
        (EntityId, int, int, float) place = (Glade?.Id ?? EntityId.None, _rows.Count(row => row.Visible && row.ChooseButton.Visible), Glade?.Content?.Answers.Count ?? 0, Room);
        _framesTooTall = !IsTight && _choices.GetCombinedMinimumSize().Y > RoomForChoices() ? _framesTooTall + 1 : 0;
        if (IsTight ? place == _tightAt : _framesTooTall < 2)
        {
            return;
        }

        (IsTight, _tightAt, _framesTooTall) = (!IsTight, place, 0);
        Refresh();
    }

    /// <summary>Redraws everything from the newest view now.</summary>
    public void Refresh()
    {
        MatchController? match = _match != null && IsInstanceValid(_match) ? _match : null;
        _shown = match?.LastView;
        Glade = match?.LastView?.Glades is GladesView glades && match.Config.GladesPlayed != null ? GladeToShow(glades) : null;
        if (match != null && Glade is GladeView glade)
        {
            ShowGlade(match, match.Config.GladesPlayed!, glade);
        }

        UiKit.SetActive(this, Glade != null);
    }

    /// <summary>True in a match with Glades.</summary>
    public bool HasGlades => _match != null && IsInstanceValid(_match) && _match.LastView?.Glades != null && _match.Config.GladesPlayed != null;

    /// <summary>Whether a Camp in a Glade is selected.</summary>
    public bool HasCampSelected => _input?.Selection.SelectedBuildingId is EntityId selected && HasGlades && CampedAt(_match!.LastView!.Glades!, selected) != null;

    private GladeView? GladeToShow(GladesView glades)
    {
        EntityId picked = _input?.PickedGlade ?? EntityId.None;
        EntityId selected = _input?.Selection.SelectedBuildingId ?? EntityId.None;
        return (picked.IsNone ? null : glades.Find(picked))
            ?? CampedAt(glades, selected)
            ?? (selected.IsNone || glades.Burdens.All(burden => burden.At != selected) ? null : glades.Find(glades.Burdens.First(burden => burden.At == selected).Glade))
            // Where the player's party waits for an answer comes first.
            ?? glades.All.Where(glade => glade.Call != null && glade.Content is not { IsOver: true })
                .OrderByDescending(glade => glade.Call!.Parties.Any(party => party.Side == _match?.ControlledSeat && party.TurnSeconds != null)).FirstOrDefault();
    }

    private static GladeView? CampedAt(GladesView glades, EntityId camp) => camp.IsNone ? null : glades.All.FirstOrDefault(glade => glade.Camps.Any(each => each.Building == camp));

    private void ShowGlade(MatchController match, GladesDefinition rules, GladeView glade)
    {
        SideId? side = match.ControlledSeat;
        GladeDefinition? inside = glade.Content is GladeContentView known ? match.Config.FindGlade(known.Id) : null;
        UiKit.SetText(_title, GladeText.Title(glade, match.Config));
        UiKit.SetText(_clock, GladeText.Clock(glade));
        Say(_stones, inside == null ? glade.HasFallenStone ? GladeText.OneStoneDown : GladeText.Stones(glade.Danger, glade.Danger is { } danger ? rules.LeastOpenSecondsOf(danger) : 0) : string.Empty);
        Say(_sign, inside == null ? GladeText.Signs(glade, match.Config) : string.Empty);
        Say(_story, !IsTight && inside != null ? inside.Description : string.Empty);
        Say(_changes, inside != null ? GladeText.Changes(glade, match.LastView!, rules) : string.Empty);
        Say(_after, AfterText(glade, inside, match.LastView!.Glades!));

        bool sleeps = glade.Content is { IsOver: false, Unrest: not null };
        UiKit.SetActive(_unrest, sleeps);
        if (sleeps)
        {
            _unrest.ShowUnrest(glade.Content!.Unrest!.Value);
        }

        ShowTools(match, rules, glade, side != null && _input != null && rules.Survey == null);
        GladeCoverDefinition? cover = match.Config.FindGladeCover(glade.Cover);
        Say(_campHint, side != null && rules.Survey == null && !glade.IsOpen && cover?.CarriesPeople == true
            ? $"People can walk in over the {cover.DisplayName}. A Cart would fall through, so no road leads in" : side != null && rules.Camp != null && glade is { IsOpen: true, Content: not { IsOver: true } } && glade.Camps.All(camp => camp.Side != side)
            ? $"Build a {match.Config.Buildings.GetDisplayName(new DefinitionId(rules.Camp!.Building))} inside, with people and what a Choice costs, to answer" : string.Empty);
        ShowChoices(match, rules, glade);
        _survey.Show(glade, rules, match, side == null ? null : _input);
        _burdens.Show(glade, inside, match, side == null ? null : _input);
    }

    private static string AfterText(GladeView glade, GladeDefinition? inside, GladesView all)
    {
        if (inside == null || glade.Content is not GladeContentView content || content.IsOver)
        {
            return string.Empty;
        }

        string clock = content.HasClockRun ? string.Empty : inside.DescribeClock();
        string burnt = content.KeepsPerMille < 1000 ? $"The fire left {content.KeepsPerMille / 10} % of everything." : string.Empty;
        string way = all.Find(content.PointsTo) is GladeView peril ? $"It points {GladeText.WayTo(glade.Position, peril.Position)}, at a Perilous Glade." : string.Empty;
        string puzzle = string.Join(' ', glade.Camps.Where(camp => camp.IsPuzzling).Select(GladeText.Puzzle));
        return string.Join(' ', new[] { way, clock, burnt, puzzle }.Where(text => text.Length > 0));
    }

    private void ShowTools(MatchController match, GladesDefinition rules, GladeView glade, bool isPlaying)
    {
        GladeCoverDefinition? cover = match.Config.FindGladeCover(glade.Cover);
        if (_openingsOf != glade.Cover)
        {
            _openingsOf = glade.Cover;
            ListOpenings(cover?.Openings ?? [], match.Config);
        }

        bool hasCover = _openings.Count > 0 && (glade.Gone.Count == 0 || glade.Screen() is var screen && Enumerable.Range(0, screen.Count).Any(cell => screen[cell]));
        UiKit.SetActive(_shut, glade.Gate == GladeGate.Open);
        UiKit.SetActive(_tools, isPlaying && (hasCover || glade.Content == null || glade.Gate == GladeGate.Open));
        for (int i = 0; i < _openings.Count; i++)
        {
            UiKit.SetActive(_openings[i], hasCover && (cover!.Openings[i] is not OpenGateDefinition || glade.Gate == GladeGate.Shut));
        }

        UiKit.SetActive(_width, hasCover);
        _width.Text = _isWide ? "Lane: 3 wide" : "Lane: 1 wide";
        UiKit.SetActive(_listen, glade.Content == null && (glade.Sign == null || match.LastView?.Glades?.HearsAll == true) && rules.ListenSeconds > 0);
        UiKit.SetActive(_name, glade.Content == null && rules.NameAmount > 0);
        if (rules.NameAmount > 0)
        {
            _name.Text = $"Name ({rules.NameAmount} {match.Config.Goods.GetDisplayName(new DefinitionId(rules.NameGood))})";
            FitToText(_name);
        }
    }

    private static void FitToText(UiButton button)
    {
        float width = button.Label.GetMinimumSize().X + ToolPadding;
        if (width > button.CustomMinimumSize.X)
        {
            button.CustomMinimumSize = button.CustomMinimumSize with { X = width };
        }
    }

    private void ListOpenings(GladeOpeningDefinition[] openings, MatchConfig config)
    {
        _openings.ForEach(button => button.QueueFree());
        _openings.Clear();
        for (int i = 0; i < openings.Length; i++)
        {
            GladeOpeningDefinition opening = openings[i];
            UiButton button = _toolScene.Instantiate<UiButton>();
            _tools.AddChild(button);
            _tools.MoveChild(button, i);
            button.Text = opening.PriceAmount > 0 ? $"{opening.DisplayName} ({opening.PriceAmount} {config.Goods.GetDisplayName(new DefinitionId(opening.PriceGood))})" : opening.DisplayName;
            FitToText(button);
            button.Pressed += () => OnOpeningPressed(opening.Id);
            UiKit.AddTooltip(button, () => new TooltipContent { Title = opening.DisplayName, Body = $"{opening.Describe()}\n\nSends the selected Workers to the edge nearest them. A right-click on the Cover picks the place." });
            _openings.Add(button);
        }
    }

    private void ShowChoices(MatchController match, GladesDefinition rules, GladeView glade)
    {
        (GladeChoiceView View, GladeChoiceDefinition Definition)[] choices = glade.Content is not GladeContentView content ? []
            : [.. content.Choices.Select(choice => (choice, rules.FindChoice(content, choice.Id))).Where(choice => choice.Item2 != null).Select(choice => (choice.choice, choice.Item2!))];
        for (int i = 0; i < Math.Max(choices.Length, _rows.Count); i++)
        {
            if (i == _rows.Count)
            {
                GladeChoiceRow row = _choiceScene.Instantiate<GladeChoiceRow>();
                _choices.AddChild(row);
                _rows.Add(row);
            }

            UiKit.SetActive(_rows[i], i < choices.Length);
            if (i < choices.Length)
            {
                _rows[i].Show(glade, choices[i].View, choices[i].Definition, match, _input == null ? null : _input.ForceGlade);
            }
        }
    }

    private static void Say(Label line, string text)
    {
        UiKit.SetText(line, text);
        UiKit.SetActive(line, text.Length > 0);
    }

    private void OnOpeningPressed(string opening)
    {
        if (Glade is GladeView glade)
        {
            NexusClashAudio.PlayCue(this, AudioCue.UiClick);
            _input?.OpenGlade(glade.Id, opening, _isWide ? WideLane : 1);
        }
    }

    /// <summary>Connected in glade_card.tscn: the next lane is one cell wide, or three.</summary>
    public void OnWidthPressed()
    {
        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        _isWide = !_isWide;
        Refresh();
    }

    /// <summary>Connected in glade_card.tscn.</summary>
    public void OnShutPressed()
    {
        if (Glade is GladeView glade)
        {
            NexusClashAudio.PlayCue(this, AudioCue.UiClick);
            _input?.ShutGladeGate(glade.Id);
        }
    }

    /// <summary>Connected in glade_card.tscn, bound to false for listening and true for naming what is inside.</summary>
    public void OnListenPressed(bool names)
    {
        if (Glade is GladeView glade)
        {
            NexusClashAudio.PlayCue(this, AudioCue.UiClick);
            _input?.ListenAtGlade(glade.Id, names);
        }
    }

    /// <summary>Connected in glade_card.tscn.</summary>
    public void OnShowPressed()
    {
        if (Glade is GladeView glade)
        {
            NexusClashAudio.PlayCue(this, AudioCue.UiClick);
            LookAsked?.Invoke(glade.Position.ToGodot());
        }
    }
}
