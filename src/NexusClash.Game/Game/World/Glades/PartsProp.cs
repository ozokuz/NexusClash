using System;
using System.Linq;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation.Views;

namespace NexusClash.World.Glades;

/// <summary>What stands in the middle of a Glade and only changes with its answer or its clock: which parts are there then is data (<see cref="PropPart"/>).</summary>
public sealed partial class PartsProp : GladeProp
{
    [Export] private PropPart[] _parts = [];

    /// <summary>What lies along the way through the Glade; null when nothing does.</summary>
    [Export] private WayTurn? _way;

    /// <summary>What turns to the other Glade that this one shows the way to; null when nothing does.</summary>
    [Export] private Node3D? _pointer;

    public override void Show(GladeView glade, MatchController match)
    {
        if (glade.Content is not GladeContentView content)
        {
            return;
        }

        _way?.Show(glade);
        if (_pointer != null && match.LastView?.Glades?.Find(content.PointsTo) is GladeView peril)
        {
            Vector3 way = peril.Position.ToGodot() - glade.Position.ToGodot();
            _pointer.GlobalRotation = new Vector3(0f, Mathf.Atan2(way.X, way.Z), 0f);
        }

        foreach (PropPart part in _parts)
        {
            GetNode<Node3D>(part.Path).Visible = (part.From.Length == 0 || IsAny(content, part.From)) && !IsAny(content, part.Until);
        }
    }

    private static bool IsAny(GladeContentView content, string[] names) => Array.Exists(names, name => name switch
    {
        PropPart.ClockName => content.HasClockRun,
        PropPart.AnswerName => content.Answers.Count > 0,
        _ => Times(name) is (string choice, int times) && content.Answers.Count(answer => answer.Choice.Value == choice) >= times,
    });

    /// <summary>"feed:2" is the Choice "feed" given twice.</summary>
    private static (string Choice, int Times) Times(string name) => name.Split(':') is [string choice, string times] ? (choice, times.ToInt()) : (name, 1);
}
