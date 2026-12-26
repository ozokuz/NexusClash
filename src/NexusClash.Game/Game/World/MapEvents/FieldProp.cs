using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Data;
using NexusClash.MapEvents;
using NexusClash.MapEvents.Contests;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Views;

namespace NexusClash.World.MapEvents;

/// <summary>What stands in open country while an event is on: the <see cref="FieldContestDefinition.Looks"/> of its contest, each where its part is and as its state says, and the way that something takes.</summary>
public sealed partial class FieldProp : MapEventProp
{
    [Export] private WayLine _way = null!;

    /// <summary>How fast a thing catches up with where it is by the last view.</summary>
    private const float CatchUp = 10f;

    /// <summary>What is further than this from there is put there at once, in metres.</summary>
    private const float Jump = 4f;

    private readonly Dictionary<(int Look, int Part), Node3D> _shown = [];
    private readonly Dictionary<Node3D, Vector3> _goals = [];
    private FieldContestDefinition? _words;
    private FieldView? _view;

    /// <summary>How many things stand there now.</summary>
    public int Standing => _shown.Values.Count(each => each.Visible);

    public override string Note => _view == null ? string.Empty : _words?.PhaseText(_view.Phase) ?? string.Empty;

    /// <summary>What goes somewhere glides there, and turns that way.</summary>
    public override void _Process(double delta)
    {
        foreach ((Node3D thing, Vector3 goal) in _goals)
        {
            Vector3 way = goal - thing.GlobalPosition;
            if (way.LengthSquared() < 0.0001f)
            {
                continue;
            }

            thing.GlobalPosition += way * Mathf.Min(1f, (float)delta * CatchUp);
            if (new Vector2(way.X, way.Z).Length() > 0.01f)
            {
                thing.Rotation = new Vector3(0f, Mathf.RotateToward(thing.Rotation.Y, Mathf.Atan2(-way.X, -way.Z), (float)delta * 3f), 0f);
            }
        }
    }

    public override void Show(MapEventView mapEvent, MatchController match)
    {
        ArgumentNullException.ThrowIfNull(mapEvent);
        ArgumentNullException.ThrowIfNull(match);
        _words ??= MatchConfig.FindMapEvent(mapEvent.Event)?.Contest as FieldContestDefinition;
        if (Number > 0 || _words == null || mapEvent.Contest is not FieldView view)
        {
            return;
        }

        _view = view;
        for (int i = 0; i < _words.Looks.Length; i++)
        {
            FieldLookDefinition look = _words.Looks[i];
            if (look.Part == FieldLookDefinition.Middle)
            {
                Place(i, look, FieldLookDefinition.Middle, GlobalPosition, view.Phase, null, match);
                continue;
            }

            for (int part = 0; part < view.Parts.Count; part++)
            {
                if (look.Part == part || look.Part == FieldLookDefinition.EveryPart)
                {
                    Place(i, look, part, view.Parts[part].Place.ToGodot(), view.Parts[part].State, view.Parts[part].Side, match);
                }
            }
        }

        _way.Draw(view.Way, match);
    }

    private void Place(int number, FieldLookDefinition look, int part, Vector3 at, int state, SideId? side, MatchController match)
    {
        bool isThere = look.States.Count == 0 || look.States.Contains(state);
        if (!_shown.TryGetValue((number, part), out Node3D? thing))
        {
            if (!isThere || look.Scene == null)
            {
                return;
            }

            thing = look.Scene.Instantiate<Node3D>();
            AddChild(thing);
            _shown.Add((number, part), thing);
        }

        thing.Visible = isThere;
        thing.ProcessMode = isThere ? ProcessModeEnum.Inherit : ProcessModeEnum.Disabled;
        Vector3 goal = match.OnGround(at + look.Offset);
        bool isNew = !_goals.TryGetValue(thing, out Vector3 before) || before.DistanceTo(goal) > Jump;
        thing.GlobalPosition = isNew ? goal : thing.GlobalPosition;
        _goals[thing] = goal;
        foreach ((string path, Godot.Collections.Array<int> states) in look.Nodes)
        {
            if (thing.GetNodeOrNull<Node3D>(path) is Node3D node)
            {
                node.Visible = states.Contains(state);
            }
        }

        foreach (MeshInstance3D cloth in thing.FindChildren("*SideColor", nameof(MeshInstance3D), owned: false).OfType<MeshInstance3D>())
        {
            cloth.MaterialOverride = side is SideId owner ? SidePaletteResource.Default.Of(owner).BuildingMaterial : null;
        }
    }

    /// <summary>The part nearest <paramref name="point"/> that something can be done at.</summary>
    public override EventWork? WorkAt(Vector3 point)
    {
        if (_view is not { Parts.Count: > 0 } view || _words == null)
        {
            return null;
        }

        int nearest = Enumerable.Range(0, view.Parts.Count).Where(part => !_words.TakesGoods || view.Parts[part].Good == null || view.Parts[part].Most == 0 || view.Parts[part].Count < view.Parts[part].Most)
            .OrderBy(part => view.Parts[part].Place.ToGodot().DistanceSquaredTo(point)).FirstOrDefault(-1);
        return nearest < 0 ? null
            : _words.TakesGoods && view.Parts[nearest].Good is Simulation.Definitions.DefinitionId good ? new BringWork(good)
            : _words.Does.Length > 0 ? new AttendWork(nearest, _words.Does, TakesFighters: true) : null;
    }
}
