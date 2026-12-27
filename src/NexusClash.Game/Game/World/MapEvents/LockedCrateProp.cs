using Godot;
using NexusClash.MapEvents;
using NexusClash.MapEvents.Contests;
using NexusClash.Match;
using NexusClash.Simulation.Events.Contests;
using NexusClash.Simulation.Views;

namespace NexusClash.World.MapEvents;

/// <summary>The sealed crate on its crane, with a spot for each test in front. Once it is sold it stands open for a while.</summary>
public sealed partial class LockedCrateProp : MapEventProp
{
    [Export] private Node3D _crate = null!;
    [Export] private Node3D _opened = null!;
    /// <summary>How far and how fast the crate swings, in degrees and seconds.</summary>
    [Export] private float _swing = 4f;
    [Export] private float _swingSeconds = 3f;
    [Export] private float _staySeconds = 8f;

    private SealedBid? _rules;
    private SealedBidDefinition? _words;
    private float _time;

    public override void Show(MapEventView mapEvent, MatchController match)
    {
        if (_rules == null)
        {
            _words = MatchConfig.FindMapEvent(mapEvent.Event)?.Contest as SealedBidDefinition;
            _rules = _words?.ToRecord() as SealedBid;
        }
    }

    public override EventWork? WorkAt(Vector3 point)
    {
        if (_rules == null || _words == null)
        {
            return null;
        }

        Vector3 at = ToLocal(point);
        int nearest = 0;
        for (int test = 1; test < _rules.Tests; test++)
        {
            nearest = Mathf.Abs(at.X - _rules.SpotOf(test).X) < Mathf.Abs(at.X - _rules.SpotOf(nearest).X) ? test : nearest;
        }

        return new AttendWork(nearest, $"{_words.TestNames[nearest].ToLowerInvariant()} the crate");
    }

    public override void _Process(double delta)
    {
        _time += (float)delta;
        _crate.RotationDegrees = new Vector3(0f, 0f, _swing * Mathf.Sin(_time * Mathf.Tau / _swingSeconds));
    }

    public override void Leave()
    {
        _rules = null;
        (_crate.Visible, _opened.Visible) = (false, true);
        Tween tween = CreateTween();
        tween.TweenInterval(_staySeconds);
        tween.TweenCallback(Callable.From(QueueFree));
    }
}
