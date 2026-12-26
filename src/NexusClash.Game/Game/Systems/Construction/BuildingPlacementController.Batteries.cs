using System.Collections.Generic;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Hud.SelectionPanel;
using NexusClash.World;
using NexusClash.World.Depots;

namespace NexusClash.Systems.Construction;

/// <summary>
/// How far from a place to charge a low Robot still gets there, as a ring round each of the Side's while a building or a road is placed, and
/// round a Charging Station in hand. Sites count as if they stood. For a Faction with batteries only.
/// </summary>
public sealed partial class BuildingPlacementController
{
    private const string ChargeCirclePath = "res://Game/World/Depots/charge_circle.tscn";

    private readonly List<DepotCircle> _chargeCircles = [];
    private DepotCircle? _ownChargeCircle;

    /// <summary>For the placing hint: that Robots working there couldn't get back to charge; empty when they could.</summary>
    public string ChargeHint { get; private set; } = string.Empty;

    /// <summary>The rings round what stands or is being built.</summary>
    public IReadOnlyList<DepotCircle> ChargeCircles => _chargeCircles;

    /// <summary>The ring round the Charging Station in hand; null or hidden without one.</summary>
    public DepotCircle? OwnChargeCircle => _ownChargeCircle;

    private void ShowChargeReach(MatchController? match, SideId side, Vector3 at)
    {
        if (match is not { LastView: MatchView view, Definitions: MatchDefinitions definitions }
            || definitions.ChargeReachOf(match.Config.PlayedFactionOf(side), definitions.ModeOrDefault(match.Config.Mode)) is not (> 0f and float reach))
        {
            ClearChargeReach();
            return;
        }

        int shown = 0;
        bool isNear = false;
        foreach (BuildingView building in view.Buildings)
        {
            if (building.Side != side || definitions.GetBuilding(building.Definition).Charging == null)
            {
                continue;
            }

            Vector3 middle = building.Position.ToGodot();
            isNear |= new Vector2(middle.X - at.X, middle.Z - at.Z).Length() <= reach;
            if (shown == _chargeCircles.Count)
            {
                _chargeCircles.Add(CreateChargeCircle());
            }

            ShowRing(_chargeCircles[shown++], middle, reach, match);
        }

        for (int i = shown; i < _chargeCircles.Count; i++)
        {
            _chargeCircles[i].Visible = false;
        }

        bool charges = !_isRoadTool && definitions.GetBuilding(_activeBuildingType).Charging != null;
        if (charges)
        {
            ShowRing(_ownChargeCircle ??= CreateChargeCircle(), at, reach, match);
        }
        else if (_ownChargeCircle != null)
        {
            _ownChargeCircle.Visible = false;
        }

        ChargeHint = isNear || charges ? string.Empty : BatteryText.OutOfReach;
    }

    private void ClearChargeReach()
    {
        ChargeHint = string.Empty;
        foreach (DepotCircle circle in _chargeCircles)
        {
            circle.Visible = false;
        }

        if (_ownChargeCircle != null)
        {
            _ownChargeCircle.Visible = false;
        }
    }

    private DepotCircle CreateChargeCircle()
    {
        DepotCircle circle = ResourceCache.Load<PackedScene>(ChargeCirclePath).Instantiate<DepotCircle>();
        AddChild(circle);
        return circle;
    }

    /// <summary>Draws it again only where it moved: a ring this wide is made of hundreds of pieces.</summary>
    private static void ShowRing(DepotCircle circle, Vector3 middle, float reach, MatchController match)
    {
        if (!circle.IsRingAt(middle, reach))
        {
            circle.Show(middle, reach, [], match.Map?.Terrain);
        }

        circle.Visible = true;
    }
}
