using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Data;
using NexusClash.MapEvents;
using NexusClash.MapEvents.Contests;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Views;

namespace NexusClash.World.MapEvents;

/// <summary>What stands in open country while an event is on: the <see cref="FieldContestDefinition.Looks"/> of its contest, each where its part is and as its state says, and the way that something takes.</summary>
public sealed partial class FieldProp : MapEventProp
{
    [Export] private WayLine _way = null!;

    /// <summary>How fast a thing catches up with where it is by the last view.</summary>
    private const float CatchUp = 10f;

    /// <summary>How far from one another things along the way lie, in metres.</summary>
    private const float WayStep = 1f;

    /// <summary>What is further than this from there is put there at once, in metres.</summary>
    private const float Jump = 4f;

    private readonly Dictionary<(int Look, int Part), Node3D> _shown = [];
    private readonly Dictionary<Node3D, Vector3> _goals = [];
    private FieldContestDefinition? _words;
    private FieldView? _view;
    private SideId _viewer;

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
        _viewer = match.LocalSide;
        for (int i = 0; i < _words.Looks.Length; i++)
        {
            FieldLookDefinition look = _words.Looks[i];
            if (look.Part == FieldLookDefinition.Middle)
            {
                Place(i, look, FieldLookDefinition.Middle, GlobalPosition, view.Phase, null, match);
                continue;
            }

            if (look.Part == FieldLookDefinition.AlongWay)
            {
                LayAlong(i, look, view, match);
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

    /// <summary>One at every <see cref="WayStep"/> metres of the way. What lies there no longer goes.</summary>
    private void LayAlong(int number, FieldLookDefinition look, FieldView view, MatchController match)
    {
        int laid = 0;
        for (int i = 0; i < view.Way.Count; i++)
        {
            Vector3 from = view.Way[i].ToGodot();
            int steps = i + 1 < view.Way.Count ? Mathf.Max(1, Mathf.RoundToInt(from.DistanceTo(view.Way[i + 1].ToGodot()) / WayStep)) : 1;
            for (int step = 0; step < steps; step++, laid++)
            {
                Place(number, look, laid, i + 1 < view.Way.Count ? from.Lerp(view.Way[i + 1].ToGodot(), (float)step / steps) : from, view.Phase, null, match);
            }
        }

        for (; _shown.TryGetValue((number, laid), out Node3D? old); laid++)
        {
            old.Visible = false;
        }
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
        if (look.FacesWay && _view is { Way.Count: > 1 } view)
        {
            Vector3 way = view.Way[1].ToGodot() - view.Way[0].ToGodot();
            thing.Rotation = new Vector3(0f, Mathf.Atan2(-way.X, -way.Z), 0f);
        }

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

        int own = Enumerable.Range(0, view.Parts.Count).FirstOrDefault(part => _words.FetchesAt(view.Parts[part], part, _viewer), -1);
        if (own >= 0)
        {
            return new FetchWork(own, view.Parts[own].Good!.Value);
        }

        int nearest = Enumerable.Range(0, view.Parts.Count).Where(part => (!_words.TakesGoods && (_words.Does.Length == 0 || _words.DoesAt(part))) || (_words.TakesAt(part) && (view.Parts[part].Good == null || view.Parts[part].Most == 0 || view.Parts[part].Count < view.Parts[part].Most)))
            .OrderBy(part => view.Parts[part].Place.ToGodot().DistanceSquaredTo(point)).FirstOrDefault(-1);
        return nearest < 0 ? null
            : _words.TakesAt(nearest) && view.Parts[nearest].Good is DefinitionId good ? new BringWork(good)
            : _words.DoesAt(nearest) ? new AttendWork(nearest, _words.Does, TakesFighters: true) : null;
    }
}
