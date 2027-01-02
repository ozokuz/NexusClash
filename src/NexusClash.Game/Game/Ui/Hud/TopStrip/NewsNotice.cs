using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Hud.Mood;
using NexusClash.Ui.Hud.Research;
using NexusClash.Ui.Hud.Trade;
using NexusClash.Ui.Hud.Weather;
using NexusClash.Ui.Kit;
using NexusClash.World;

namespace NexusClash.Ui.Hud.TopStrip;

/// <summary>
/// Tells everybody, each with a sound of its own, when an HQ closes for its next Tier or opens with it, tells a Side whose other HQ took over and how a Storm went for its people, when they walk out and what became of its offers and deals, what everybody learns, and everybody who drove people out of a
/// Shelter. Authored in news_notice.tscn. A click takes the camera there; the newest news replaces the one before, but how a Storm went stays beside the Breakthrough that came of it.
/// </summary>
public sealed partial class NewsNotice : Node
{
    public const float DurationSeconds = 10f;

    private const float SidePadding = 18f;

    [Export] private UiButton _button = null!;

    private MatchController? _match;
    private Vector3 _at;
    private bool _hasPlace;
    private float _top;
    private float _remainingSeconds;
    private StormPassed? _storm;
    private string _stormText = string.Empty;

    public UiButton Button => _button;
    public bool IsVisible => _button.Visible;

    public override void _Ready()
    {
        _top = _button.OffsetTop;
        _button.Pressed += GoThere;
    }

    public override void _ExitTree() => Bind(null);

    public void Bind(MatchController? match)
    {
        if (_match != null && IsInstanceValid(_match))
        {
            _match.TierNews -= Tell;
            _match.WeatherNews -= Tell;
            _match.PeopleNews -= Tell;
            _match.OfferNews -= Tell;
            _match.ResearchNews -= Tell;
            _match.EffectsCleared -= Hide;
        }

        _match = match;
        Hide();
        if (_match != null)
        {
            _match.TierNews += Tell;
            _match.WeatherNews += Tell;
            _match.PeopleNews += Tell;
            _match.OfferNews += Tell;
            _match.ResearchNews += Tell;
            _match.EffectsCleared += Hide;
        }
    }

    /// <summary>Keeps the notice below the alerts, which stand <paramref name="down"/> lower under the placement hint, below the lines <paramref name="beside"/> it where it is too wide for the space they leave, and above <paramref name="end"/>.</summary>
    public void PlaceUnderAlerts(float down, Rect2 beside, float end)
    {
        float top = _top + down;
        if (_button.GetGlobalRect().End.X > beside.Position.X)
        {
            top = Mathf.Max(top, beside.End.Y);
        }

        _button.OffsetTop = Mathf.Min(top, end - _button.GetCombinedMinimumSize().Y);
    }

    public override void _Process(double delta)
    {
        if (!IsVisible)
        {
            return;
        }

        _remainingSeconds -= (float)delta;
        if (_remainingSeconds <= 0f)
        {
            Hide();
        }
    }

    private void Tell(TickEvent news)
    {
        MatchConfig config = _match!.Config;
        (SideId side, System.Numerics.Vector3 at, string text) = news switch
        {
            TierUpgradeBegan began => (began.Side, began.Position, IsMine(began.Side)
                ? $"Your {HqOr(began.Hq)} is closed for {SecondsOf(began)}s, then it is a {config.TierNameOf(began.Side, began.Tier)}"
                : $"The HQ of {SideNames.Of(began.Side)} is closed for {SecondsOf(began)}s while it grows to a {config.TierNameOf(began.Side, began.Tier)}"),
            TierReached reached => (reached.Side, reached.Position, $"{(IsMine(reached.Side) ? $"Your {HqOr(reached.Hq)}" : $"The HQ of {SideNames.Of(reached.Side)}")} is a {config.TierNameOf(reached.Side, reached.Tier)} now"),
            TierTakenOver taken => (taken.Side, taken.Position, $"{(IsMine(taken.Side) ? "Your" : $"{SideNames.Of(taken.Side)}'s")} other HQ takes over, as a {config.TierNameOf(taken.Side, taken.Tier)}"),
            StormPassed passed when IsMine(passed.Side) => (passed.Side, passed.Position, WeatherText.Passed(passed, config.TierNameOf(passed.Side, 0).Length > 0)),
            GroundCloses closes => (SideId.Neutral, default, GroundText.Warning(closes, config.PlayedGround)),
            GateMoved moved => (moved.Side, moved.Position, GroundText.Gate(moved, config.PlayedGround, IsMine(moved.Side) ? "You" : SideNames.Of(moved.Side))),
            PatienceSank sank => (SideId.Neutral, default, PatienceText.Sank(sank, config.PlayedPatience)),
            PatienceGiven given => (given.Side, given.Position, PatienceText.Given(given, config, IsMine(given.Side) ? "You" : SideNames.Of(given.Side))),
            BuildingBuried buried when IsMine(buried.Side) => (buried.Side, buried.Position, GroundText.Buried(_match.LastView?.TryGetBuilding(buried.Building, out BuildingView under) == true ? config.Buildings.Find(under.Definition)?.DisplayName ?? "building" : "building", config.PlayedMovingFill)),
            UnitsWashedAshore washed when IsMine(washed.Side) => (washed.Side, washed.Position, GroundText.Washed(washed, config.PlayedGround)),
            IslandLeans or IslandWillFall or IslandFell => (SideId.Neutral, news.Position, GroundText.Island(news, config.PlayedGround)),
            ShelterBroken broken => (broken.Side, broken.Position, WeatherText.Broken(broken, _match)),
            OfferMade or OfferEnded or DealEnded => (news.Side, news.Position, IsMine(news.Side) ? OffersText.News(news) : string.Empty),
            TechnologyFinished or StudyBegan or StudiesLost or BreakthroughMade or HearsayGained or PitFellIn or GroundStruck or BorderCrossed or LevyCalled or DriveInDanger or PostTaken or TestHeard or KnowledgeGained or RockBlownUp or EarNews or CartTaken or StatecraftNews => (news.Side, news.Position, ResearchText.News(news, config, IsMine(news.Side))),
            LeverPulled pulled => (pulled.Side, pulled.Position, $"{(IsMine(pulled.Side) ? "Your" : $"{SideNames.Of(pulled.Side)}'s")} Weather Engine {WeatherText.Pulled(pulled.Lever, _match)}"),
            _ when IsMine(news.Side) => (news.Side, news.Position, MoodText.News(news, config)),
            _ => (SideId.Neutral, default, string.Empty),
        };
        if (text.Length == 0)
        {
            return;
        }

        if (news is not StormPassed)
        {
            NexusClashAudio.PlayCue(this, CueOf(news, IsMine(side)));
        }

        if (HasLine(news))
        {
            return;
        }

        if (news is BreakthroughMade && IsVisible && _storm is { } storm && news.Tick - storm.Tick <= TickRate.TicksPerSecond)
        {
            text = $"{_stormText}  •  {text}";
        }

        (_storm, _stormText) = (news as StormPassed, text);

        // Of a rival's news only that it happened is known.
        _hasPlace = at != default;
        _at = at.ToGodot();
        _remainingSeconds = DurationSeconds;
        _button.Text = text;
        float half = (_button.Label.GetMinimumSize().X * 0.5f) + SidePadding;
        _button.OffsetLeft = -half;
        _button.OffsetRight = half;
        _button.Visible = true;
    }

    /// <summary>Whether a line under the clock tells of it for as long as it goes on, so that it is only heard here.</summary>
    private static bool HasLine(TickEvent news) => news is OfferMade or PeopleWalkedOut or StatecraftNews { What: StatecraftNewsKind.VoteCalled };

    private static AudioCue CueOf(TickEvent news, bool isMine) => news switch
    {
        TierUpgradeBegan or TierReached when !isMine => AudioCue.RivalTier,
        TierReached => AudioCue.TierGrown,
        TestHeard => AudioCue.TestBang,
        TierTakenOver or ShelterBroken or StudiesLost or UnitsWashedAshore or BuildingBuried or IslandWillFall or IslandFell or PitFellIn or DriveInDanger or PostTaken or PeopleWalkedOut or PeopleLeft or UnitsSeized or DealEnded { End: not Simulation.Offers.DealEnd.Kept } => AudioCue.Alert,
        GroundStruck => AudioCue.GroundStrike,
        PatienceSank { Mark: 0 } => AudioCue.Alert,
        LeverPulled or PatienceSank => AudioCue.Omen,
        BorderCrossed { IsArmed: true } => AudioCue.Alert,
        _ => AudioCue.Bell,
    };

    private bool IsMine(SideId side) => _match!.Controls(side);

    /// <summary>What the player calls their own <paramref name="hq"/>.</summary>
    private string HqOr(EntityId hq) => _match!.LastView?.TryGetBuilding(hq, out BuildingView building) == true && building.KnowHow is { IsColony: true } ? "colony" : "HQ";

    private static int SecondsOf(TierUpgradeBegan began) => Mathf.CeilToInt((began.EndsAt - began.Tick) / (float)TickRate.TicksPerSecond);

    private void Hide() => _button.Visible = false;

    private void GoThere()
    {
        if (_hasPlace && GetViewport()?.GetCamera3D() is RtsCameraController camera)
        {
            camera.CenterOn(_at);
        }
    }
}
