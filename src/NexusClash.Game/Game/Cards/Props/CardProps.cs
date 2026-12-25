using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.World;

namespace NexusClash.Cards.Props;

/// <summary>Draws what the cards in play put by their buildings, for as long as the viewer sees the card or may look into its Tell.</summary>
public sealed partial class CardProps : Node3D
{
    [Export] private MatchController? _matchController;

    /// <summary>How far from the wall a prop stands, in metres.</summary>
    [Export] private float _gap = 0.3f;

    /// <summary>How deep the ground before the wall has to be free, in metres, or it stands on another side.</summary>
    [Export] private float _depth = 1f;

    private readonly Dictionary<EntityId, CardProp> _props = [];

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
            Show(view, gone, card.Id, card.Card, card.Target.Building, card.IsWorking);
        }

        // A Scheme that was ended early leaves its Tell behind.
        foreach (TellView tell in view.Tells.Where(tell => view.Cards.All(card => card.Id != tell.Id)))
        {
            Show(view, gone, tell.Id, tell.Scheme, tell.Building, isWorking: false);
        }

        foreach (EntityId id in gone)
        {
            _props[id].QueueFree();
            _props.Remove(id);
        }
    }

    private void Show(MatchView view, HashSet<EntityId> gone, EntityId id, Simulation.Definitions.DefinitionId card, EntityId building, bool isWorking)
    {
        if (!view.TryGetBuilding(building, out BuildingView at) || MatchConfig.FindCard(card)?.Prop is not PackedScene scene)
        {
            return;
        }

        if (!gone.Remove(id))
        {
            CardProp made = scene.Instantiate<CardProp>();
            AddChild(made);
            (made.Position, float yaw) = PlaceBeside(view, at);
            made.Rotation = new Vector3(0f, yaw, 0f);
            _props.Add(id, made);
        }

        _props[id].ShowState(isWorking, view.Tells.FirstOrDefault(tell => tell.Id == id));
    }

    /// <summary>Where a prop stands and which way it turns: before the front of <paramref name="building"/>, or on the next side round that has no other building right before it.</summary>
    private (Vector3 Position, float Yaw) PlaceBeside(MatchView view, BuildingView building)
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
            if (i == Sides - 1 || !view.Buildings.Any(other => other.Id != building.Id && Covers(other, middle)))
            {
                return (building.Position.ToGodot() + (away * (half + _gap)), yaw);
            }
        }

        throw new InvalidOperationException("The last side is always taken.");
    }

    private static bool Covers(BuildingView building, Vector3 point) =>
        MathF.Abs(point.X - building.Position.X) < building.Footprint.X / 2f && MathF.Abs(point.Z - building.Position.Z) < building.Footprint.Y / 2f;
}
