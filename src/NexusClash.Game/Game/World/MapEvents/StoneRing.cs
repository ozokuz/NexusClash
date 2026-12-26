using System;
using System.Collections.Generic;
using Godot;
using NexusClash.Data;
using NexusClash.Match;
using NexusClash.Simulation.Views;

namespace NexusClash.World.MapEvents;

/// <summary>The white stones round a place where nobody fights. Once their event is over they turn grey one by one.</summary>
public sealed partial class StoneRing : Node3D
{
    /// <summary>The stones, from which each takes one in turn.</summary>
    [Export] private PackedScene[] _stones = [];
    [Export] private Material _grey = null!;

    /// <summary>How far one stone is from the next, in metres.</summary>
    [Export] private float _spacing = 2.4f;

    /// <summary>For how long before the end they turn, in seconds.</summary>
    [Export] private float _greySeconds = 30f;

    private readonly List<Node3D> _shown = [];
    private int _turned;

    public void Show(RingView ring, MatchController match)
    {
        ArgumentNullException.ThrowIfNull(match);
        if (_shown.Count == 0)
        {
            int count = Mathf.CeilToInt(Mathf.Tau * ring.Radius / _spacing);
            for (int i = 0; i < count; i++)
            {
                Node3D stone = _stones[i % _stones.Length].Instantiate<Node3D>();
                AddChild(stone);
                float angle = Mathf.Tau * i / count;
                stone.GlobalPosition = match.OnGround(ring.Center.ToGodot() + (new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * ring.Radius));
                stone.RotationDegrees = new Vector3(0f, i * 77f, 0f);
                _shown.Add(stone);
            }
        }

        int grey = ring.SecondsLeft <= 0f ? 0 : Mathf.Clamp(Mathf.CeilToInt(_shown.Count * (1f - (ring.SecondsLeft / _greySeconds))), 0, _shown.Count);
        for (; _turned < grey; _turned++)
        {
            foreach (Node mesh in _shown[_turned].FindChildren("*", nameof(MeshInstance3D), owned: false))
            {
                ((MeshInstance3D)mesh).MaterialOverride = _grey;
            }
        }
    }
}
