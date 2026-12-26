using System.Collections.Generic;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Simulation.Views;

namespace NexusClash.Entities.Buildings;

/// <summary>Figures of the people who work in a building, at the places its scene has for them. Only its own Team knows who is inside, so a rival sees none.</summary>
internal sealed class CrewFigures(Node3D[] places)
{
    private readonly List<Node3D> _shown = [];

    public int Count => _shown.Count;

    /// <summary>Shows as many of those inside <paramref name="building"/> as there are places for, or nobody unless they <paramref name="work"/>.</summary>
    public void Show(BuildingView building, MatchConfig? config, bool work = true)
    {
        InteriorView? inside = work ? building.Detail?.Interior : null;
        int count = Mathf.Min(places.Length, inside?.Units.Count ?? 0);
        while (_shown.Count > count)
        {
            _shown[^1].QueueFree();
            _shown.RemoveAt(_shown.Count - 1);
        }

        while (_shown.Count < count && config?.Units.Find(inside!.Units[_shown.Count].Definition) is UnitDefinition unit)
        {
            Node3D figure = Unit.MakeFigure(unit, building.Side);
            places[_shown.Count].AddChild(figure);
            _shown.Add(figure);
        }
    }
}
