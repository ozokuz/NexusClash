using System;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Economy;

namespace NexusClash.World.Traders;

/// <summary>A place where a Trader's skyship lands: the pier always stands there, the ship comes down on it when it is time, and a sign says what it deals in.</summary>
public sealed partial class TraderLanding : Node3D
{
    [Export] private Node3D _ship = null!;
    [Export] private Label3D _sign = null!;
    /// <summary>How long before it lands the ship is in sight, in seconds.</summary>
    [Export] private float _descentSeconds = 12f;
    /// <summary>How fast it comes down, in metres a second.</summary>
    [Export] private float _descentSpeed = 1.5f;

    /// <summary>The Trader that is on its way here or here; null when none is.</summary>
    public TraderVisit? Shown { get; private set; }

    public bool HasShip => _ship.Visible;

    public string SignText => _sign.Visible ? _sign.Text : string.Empty;

    public void Begin(Landing landing)
    {
        Position = landing.Position.ToGodot();
        ShowVisit(null, 0, string.Empty);
    }

    /// <summary>Shows <paramref name="visit"/> as it is in tick <paramref name="tick"/>; null when no Trader comes here now.</summary>
    /// <param name="offer">What the sign says of it.</param>
    public void ShowVisit(TraderVisit? visit, long tick, string offer)
    {
        Shown = visit;
        _sign.Visible = visit != null;
        _sign.Text = offer;
        float wait = visit == null ? float.MaxValue : TickRate.SecondsOf(Math.Max(0, visit.LandsAt - tick));
        _ship.Visible = wait <= _descentSeconds;
        _ship.Position = Vector3.Up * (_ship.Visible ? wait * _descentSpeed : 0f);
    }
}
