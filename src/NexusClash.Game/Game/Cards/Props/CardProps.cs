using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.World;

namespace NexusClash.Cards.Props;

/// <summary>Draws what the cards in play put by their buildings and before the Exchange, for as long as the viewer sees the card or may look into its Tell.</summary>
public sealed partial class CardProps : Node3D
{
    [Export] private MatchController? _matchController;

    /// <summary>How far from the wall a prop stands, in metres.</summary>
    [Export] private float _gap = 0.3f;

    /// <summary>How deep the ground before the wall has to be free, in metres, or it stands on another side.</summary>
    [Export] private float _depth = 1f;

    /// <summary>How far from the middle of a stake a second one stands, in metres.</summary>
    [Export] private Vector3 _besideStake = new(0.95f, 0f, 0.35f);

    private readonly Dictionary<EntityId, CardProp> _props = [];

    /// <summary>Where the building of each prop was when that was put beside it: one that folds up moves.</summary>
    private readonly Dictionary<EntityId, (System.Numerics.Vector3 Position, float Yaw)> _besides = [];

    /// <summary>The props drawn now, by the id of the card.</summary>
    public IReadOnlyDictionary<EntityId, CardProp> Props => _props;

    public override void _EnterTree()
    {
        if (_matchController != null)
        {
            _matchController.ViewUpdated += Draw;
        }
    }

    public override void _ExitTree()
    {
        if (_matchController != null)
        {
            _matchController.ViewUpdated -= Draw;
        }
    }

    private void Draw(MatchView view)
    {
        if (view.Cards.Count == 0 && view.Tells.Count == 0 && _props.Count == 0)
        {
            return;
        }

        HashSet<EntityId> gone = [.. _props.Keys];
        foreach (CardView card in view.Cards)
        {
            // What a Side has working for itself puts nothing on the steps of the Exchange but its Tell.
            if (card.Target.Building.IsNone && card.Target.Good == null && PlaceOf(card.Card) == TellPlace.Exchange)
            {
                continue;
            }

            Show(view, gone, card.Id, card.Card, card.Target.Side is SideId side ? HqOf(view, side) : card.Target.Building, GroundOf(view, card.Target), card.IsWorking, card.StartsInSeconds);
        }

        // A Scheme that was ended early leaves its Tell behind, and a gentleman only that.
        foreach (TellView tell in view.Tells.Where(tell => tell.Place == TellPlace.Exchange || view.Cards.All(card => card.Id != tell.Id)))
        {
            Show(view, gone, tell.Id, tell.Scheme, tell.Building, tell.Ground?.ToGodot(), isWorking: false);
        }

        foreach (EntityId id in gone)
        {
            _props[id].QueueFree();
            _props.Remove(id);
            _besides.Remove(id);
        }
    }

    private void Show(MatchView view, HashSet<EntityId> gone, EntityId id, DefinitionId card, EntityId building, Vector3? ground, bool isWorking, float startsInSeconds = 0f)
    {
        if (MatchConfig.FindCard(card)?.Prop is not PackedScene scene)
        {
            return;
        }

        if (_props.TryGetValue(id, out CardProp? shown))
        {
            gone.Remove(id);
            if (_besides.TryGetValue(id, out (System.Numerics.Vector3, float) before) && view.TryGetBuilding(building, out BuildingView now) && before != (now.Position, now.Yaw))
            {
                StandBeside(id, shown, view, now);
            }
        }
        else if (view.TryGetBuilding(building, out BuildingView at))
        {
            CardProp made = Add(id, scene);
            if (made.StandsAtExchange && view.Market?.Exchange is { } market)
            {
                made.StandAt(market.Position.ToGodot(), CountOf(scene) - 1);
            }
            else
            {
                StandBeside(id, made, view, at);
            }
        }
        else if (ground is Vector3 place)
        {
            CardProp made = Add(id, scene);
            made.Position = place;
            made.Rotation = new Vector3(0f, YawAcross(view, place), 0f);
        }
        else if (building.IsNone && PlaceOf(card) == TellPlace.Exchange && view.Market?.Exchange is { } exchange)
        {
            int before = CountOf(scene);
            Add(id, scene).StandAt(exchange.Position.ToGodot(), before);
        }
        else
        {
            return;
        }

        _props[id].ShowState(isWorking, view.Tells.FirstOrDefault(tell => tell.Id == id), startsInSeconds);
    }

    private void StandBeside(EntityId id, CardProp made, MatchView view, BuildingView at)
    {
        _besides[id] = (at.Position, at.Yaw);
        (made.Position, float yaw) = PlaceBeside(view, at, made);
        made.Rotation = new Vector3(0f, yaw, 0f);
    }

    private int CountOf(PackedScene scene) => _props.Values.Count(prop => prop.SceneFilePath == scene.ResourcePath);

    /// <summary>The place on the ground <paramref name="target"/> names, or of its stake, beside which a second one stands; null for a target of another kind.</summary>
    private Vector3? GroundOf(MatchView view, CardTarget target) => target.Ground?.ToGodot()
        ?? view.Land?.Stakes.FirstOrDefault(stake => !target.Stake.IsNone && stake.Id == target.Stake)?.Position.ToGodot() + _besideStake;

    /// <summary>Which way something turns that stands across a way: towards the nearest HQ the viewer sees, where most ways lead.</summary>
    private float YawAcross(MatchView view, Vector3 place)
    {
        Vector3 towards = view.Buildings.Where(building => _matchController!.Config.Buildings.Find(building.Definition)?.IsHq == true)
            .Select(building => building.Position.ToGodot() - place).OrderBy(away => away.LengthSquared()).FirstOrDefault(Vector3.Back);
        return Mathf.Atan2(towards.X, towards.Z);
    }

    private CardProp Add(EntityId id, PackedScene scene)
    {
        CardProp made = scene.Instantiate<CardProp>();
        AddChild(made);
        _props.Add(id, made);
        return made;
    }

    private static TellPlace? PlaceOf(DefinitionId card) => MatchConfig.FindScheme(card)?.Tell;

    /// <summary>The HQ of <paramref name="side"/>, as far as the viewer sees it; none when it doesn't.</summary>
    private EntityId HqOf(MatchView view, SideId side) =>
        view.Buildings.FirstOrDefault(building => building.Side == side && _matchController!.Config.Buildings.Find(building.Definition)?.IsHq == true)?.Id ?? EntityId.None;

    /// <summary>Where <paramref name="made"/> stands and which way it turns: before the front of <paramref name="building"/>, or on the next side round that has no other building right before it and no other prop.</summary>
    private (Vector3 Position, float Yaw) PlaceBeside(MatchView view, BuildingView building, CardProp made)
    {
        const int Sides = 4;
        // A building's front is along -Z, a prop's along +Z.
        float front = building.Yaw + Mathf.Pi;
        for (int i = 0; i < Sides; i++)
        {
            float yaw = front + (i * Mathf.Pi / 2f);
            Vector3 away = new(MathF.Sin(yaw), 0f, MathF.Cos(yaw));
            float half = (MathF.Abs(away.X) * building.Footprint.X + MathF.Abs(away.Z) * building.Footprint.Y) / 2f;
            Vector3 middle = building.Position.ToGodot() + (away * (half + (_depth / 2f)));
            Vector3 spot = building.Position.ToGodot() + (away * (half + _gap));
            if (i == Sides - 1 || (!view.Buildings.Any(other => other.Id != building.Id && Covers(other, middle)) && _props.Values.All(other => other == made || other.Position.DistanceTo(spot) > _depth)))
            {
                return (spot, yaw);
            }
        }

        throw new InvalidOperationException("The last side is always taken.");
    }

    private static bool Covers(BuildingView building, Vector3 point) =>
        MathF.Abs(point.X - building.Position.X) < building.Footprint.X / 2f && MathF.Abs(point.Z - building.Position.Z) < building.Footprint.Y / 2f;
}
