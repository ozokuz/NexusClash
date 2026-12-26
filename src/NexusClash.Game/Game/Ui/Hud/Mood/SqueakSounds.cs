using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Views;
using NexusClash.World;

namespace NexusClash.Ui.Hud.Mood;

/// <summary>Lets the player hear a low mood: while its step has Units squeak (<see cref="MoodStepDefinition.Squeaks"/>), one that goes by near the middle of the picture does now and then. Only with the camera close.</summary>
public sealed partial class SqueakSounds : Node
{
    /// <summary>From how far away the camera hears nothing, in metres.</summary>
    [Export] public float HearingDistance { get; set; } = 26f;

    /// <summary>How far round the middle of the picture it listens, in metres.</summary>
    [Export] public float Reach { get; set; } = 9f;

    [Export] public float EverySeconds { get; set; } = 1.1f;

    private MatchController? _match;
    private SideId? _side;
    private float _wait;

    public void Bind(MatchController? match, SideId? side) => (_match, _side) = (match, side);

    public override void _Process(double delta)
    {
        _wait -= (float)delta;
        if (_wait > 0f)
        {
            return;
        }

        _wait = EverySeconds;
        if (_side is SideId side && _match != null && IsInstanceValid(_match) && _match.LastView is MatchView view && view.SideOf(side)?.Mood is MoodView mood
            && _match.Config.MoodOf(side)?.Steps[(int)mood.Step].Squeaks == true
            && GetViewport()?.GetCamera3D() is RtsCameraController camera && camera.CurrentZoomDistance < HearingDistance && IsAnyNear(view, side, camera.FocusPoint))
        {
            NexusClashAudio.PlayCue(this, AudioCue.Squeak, 1f - (camera.CurrentZoomDistance / HearingDistance * 0.7f));
        }
    }

    private bool IsAnyNear(MatchView view, SideId side, Vector3 focus)
    {
        foreach (UnitView unit in view.Units)
        {
            if (unit.Side == side && unit.IsMoving && unit.Position.ToGodot().DistanceSquaredTo(focus) < Reach * Reach)
            {
                return true;
            }
        }

        return false;
    }
}
