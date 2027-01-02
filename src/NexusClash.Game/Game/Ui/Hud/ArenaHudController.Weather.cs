using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Simulation.Matches;
using NexusClash.Ui.Hud.Weather;
using NexusClash.World;

namespace NexusClash.Ui.Hud;

/// <summary>The Weather in the HUD: the ring and the panel, the sound of the bell and of the all-clear, and the places on the Minimap where a Shelter was broken open, where a Watchtower saw enemies, where somebody strikes the ground and where a Weather Engine stands that was used.</summary>
public sealed partial class ArenaHudController
{
    [Export] private WeatherPanel _weather = null!;

    private MatchController? _weatherOf;

    public WeatherPanel Weather => _weather;

    private void BindWeather(MatchController? match)
    {
        if (_weatherOf != null && IsInstanceValid(_weatherOf))
        {
            _weatherOf.WeatherNews -= HearWeather;
            _weatherOf.EnemySightedSeen -= MarkSighting;
            _weatherOf.ResearchNews -= MarkStrike;
        }

        _weatherOf = match;
        _weather.Bind(match);
        if (match != null)
        {
            match.WeatherNews += HearWeather;
            match.EnemySightedSeen += MarkSighting;
            match.ResearchNews += MarkStrike;
        }
    }

    /// <summary>The arrow says which way they go.</summary>
    private void MarkSighting(EnemySighted sighted) => _minimapView.Ping(sighted.Position.ToGodot(), Vector3.Back.Rotated(Vector3.Up, sighted.Yaw));

    /// <summary>Everybody hears where somebody strikes the ground, more or less, a Side where its border is crossed, and everybody where a lever was pulled.</summary>
    private void MarkStrike(TickEvent news)
    {
        if (news is GroundStruck or BorderCrossed or LeverPulled)
        {
            _minimapView.Ping(news.Position.ToGodot());
        }
    }

    private void HearWeather(TickEvent news)
    {
        switch (news)
        {
            case BellRung:
                NexusClashAudio.PlayCue(this, AudioCue.StormBell);
                break;
            case StormPassed:
                NexusClashAudio.PlayCue(this, AudioCue.AllClear);
                break;
            case DepositCame came:
                NexusClashAudio.PlayCue(this, AudioCue.Thunder);
                _minimapView.Ping(came.Position.ToGodot());
                break;
            case ShelterBroken or GateMoved or UnitsInTheWay or UnitsWashedAshore or BuildingBuried:
                _minimapView.Ping(news.Position.ToGodot());
                break;
        }
    }
}
