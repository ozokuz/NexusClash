using System;
using System.Linq;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation.Views;

namespace NexusClash.World.Glades;

/// <summary>The round steel door: it shakes with each knock until somebody answers, stands open once somebody or something opened it, and stays shut for good once it is welded.</summary>
public sealed partial class KnockingDoorProp : GladeProp
{
    [Export] private Node3D _door = null!;
    [Export] private Node3D _weld = null!;

    /// <summary>The red lamps, one for each lock.</summary>
    [Export] private Node3D[] _locks = [];

    /// <summary>After which Choices the door stands open, and after which it never will.</summary>
    [Export] private string[] _openChoices = [];
    [Export] private string _weldChoice = string.Empty;

    /// <summary>The Choice of which each opens one lock; empty where one opens them all.</summary>
    [Export] private string _lockChoice = string.Empty;

    /// <summary>When it knocks, in seconds from the first knock, and after how many it starts again.</summary>
    [Export] private float[] _knocks = [0f, 0.35f, 0.7f];
    [Export] private float _pause = 3f;

    private const float OpenAngle = -1.9f;
    private const float KnockLength = 0.15f;
    private float _time;
    private Vector3 _rest;

    public override void _Ready() => _rest = _door.Position;

    public override void Show(GladeView glade, MatchController match)
    {
        if (glade.Content is not GladeContentView content)
        {
            return;
        }

        bool isWelded = content.Answers.Any(answer => answer.Choice.Value == _weldChoice);
        int unlocked = _lockChoice.Length > 0 ? content.Answers.Count(answer => answer.Choice.Value == _lockChoice) : 0;
        bool isOpen = !isWelded && (content.HasClockRun || unlocked >= _locks.Length || content.Answers.Any(answer => Array.IndexOf(_openChoices, answer.Choice.Value) >= 0));
        _weld.Visible = isWelded;
        _door.Rotation = new Vector3(0f, isOpen ? OpenAngle : 0f, 0f);
        for (int i = 0; i < _locks.Length; i++)
        {
            _locks[i].Visible = !isOpen && i >= unlocked;
        }

        SetProcess(!isOpen && !isWelded);
        _door.Position = _rest;
    }

    public override void _Process(double delta)
    {
        _time = (_time + (float)delta) % _pause;
        bool knocks = Array.Exists(_knocks, at => _time >= at && _time < at + KnockLength);
        _door.Position = _rest + new Vector3(0f, 0f, knocks ? 0.05f : 0f);
    }
}
