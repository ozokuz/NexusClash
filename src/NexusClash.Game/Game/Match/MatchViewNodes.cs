using System.Collections.Generic;
using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Entities;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Deposits;
using NexusClash.Entities.Units;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Views;

using NexusClash.World;

namespace NexusClash.Match;

/// <summary>
/// The nodes that draw one match: Unit, building and Deposit views by entity id, each Side's list
/// of its views, the scene's starting HQs, and the containers new views go under. The Host's (and a
/// Replay's) <see cref="HostViewSync"/> and a LAN Guest's <see cref="GuestViewSync"/> fill the same nodes.
/// </summary>
internal sealed class MatchViewNodes
{
    private const string ExchangeScenePath = "res://Game/World/Exchange/exchange.tscn";

    private readonly Node _owner;
    private ExchangeVisual? _exchange;

    public MatchViewNodes(Node owner)
    {
        _owner = owner;
    }

    /// <summary>The views by entity id.</summary>
    public EntityViews Entities { get; } = new();

    /// <summary>Each Side's Unit and building views, by Side, then those of what is neutral.</summary>
    public Dictionary<SideId, SideState> Sides { get; } = new();

    /// <summary>Every Deposit view, in the order they were made.</summary>
    public List<Deposit> Deposits { get; } = new();

    /// <summary>The HQ node the scene placed for each Side: it draws that Side's starting HQ.</summary>
    public Dictionary<SideId, Building> SceneHqs { get; } = new();

    public Node3D? BuildingsContainer { get; set; }
    public DepositBatches? DepositsContainer { get; set; }
    public Node3D? UnitsContainer { get; set; }

    /// <summary>Where a new Unit view goes: the Units container, or the match's node without one.</summary>
    public Node UnitParent => UnitsContainer ?? _owner;

    /// <summary>Where a new building view goes: the buildings container, or the match's node without one.</summary>
    public Node BuildingParent => BuildingsContainer ?? _owner;

    /// <summary>The Deposits container, made under the match's node the first time it is needed.</summary>
    public DepositBatches EnsureDepositsContainer()
    {
        if (DepositsContainer == null)
        {
            DepositsContainer = new DepositBatches { Name = "Deposits" };
            _owner.AddChild(DepositsContainer);
        }

        return DepositsContainer;
    }

    /// <summary>Lists <paramref name="deposit"/>, once, and has it drawn.</summary>
    public void List(Deposit deposit)
    {
        if (deposit.Batches != null)
        {
            return;
        }

        if (!deposit.Id.IsNone)
        {
            Entities.Add(deposit);
        }

        Deposits.Add(deposit);
        EnsureDepositsContainer().Add(deposit);
    }

    /// <summary>Stops listing and drawing the Deposit numbered <paramref name="number"/> in <see cref="Deposits"/>.</summary>
    public void UnlistDepositAt(int number)
    {
        Deposit deposit = Deposits[number];
        Deposits.RemoveAt(number);
        Entities.Remove(deposit);
        deposit.Batches?.Remove(deposit);
    }

    /// <summary>Stops listing and drawing every Deposit.</summary>
    public void ClearDeposits()
    {
        for (int i = Deposits.Count - 1; i >= 0; i--)
        {
            UnlistDepositAt(i);
        }
    }

    /// <summary>Stands the Exchange where <paramref name="view"/> has it, once: it never moves or goes away.</summary>
    public void ShowExchange(MatchView view)
    {
        if (_exchange == null && view.Market?.Exchange != null)
        {
            _exchange = ResourceCache.Load<PackedScene>(ExchangeScenePath).Instantiate<ExchangeVisual>();
            _exchange.Begin(view);
            BuildingParent.AddChild(_exchange);
        }
    }

    /// <summary>Starts empty lists for <paramref name="sides"/> and for what is neutral.</summary>
    public void StartSides(IReadOnlyList<SideId> sides)
    {
        foreach (SideId side in sides)
        {
            Sides[side] = new SideState(side);
        }

        Sides[SideId.Neutral] = new SideState(SideId.Neutral);
    }

    /// <summary>Lists a node that draws an entity of the match under its id.</summary>
    public void List(SideEntity entity)
    {
        if (entity is Unit unit && !unit.Id.IsNone)
        {
            Entities.Add(unit);
        }
        else if (entity is Building building && !building.Id.IsNone)
        {
            Entities.Add(building);
        }
    }

    /// <summary>Lists <paramref name="unit"/> by id and with its Side.</summary>
    public void Add(Unit unit)
    {
        Entities.Add(unit);
        Sides[unit.Side].RegisterUnit(unit);
    }

    /// <summary>Lists <paramref name="building"/> by id and with its Side.</summary>
    public void Add(Building building)
    {
        Entities.Add(building);
        Sides[building.Side].RegisterBuilding(building);
    }

    /// <summary>Stops listing <paramref name="unit"/> with its Side.</summary>
    public void Unregister(Unit unit)
    {
        if (Sides.TryGetValue(unit.Side, out SideState? side))
        {
            side.UnregisterUnit(unit);
        }
    }

    /// <summary>Stops listing <paramref name="building"/> with its Side.</summary>
    public void Unregister(Building building)
    {
        if (Sides.TryGetValue(building.Side, out SideState? side))
        {
            side.UnregisterBuilding(building);
        }
    }

    /// <summary>Every live Unit view, neutral ones too, the match's and remote ones alike.</summary>
    public IEnumerable<Unit> AllUnits()
    {
        foreach (SideState side in Sides.Values)
        {
            foreach (Unit unit in side.Units)
            {
                if (GodotObject.IsInstanceValid(unit))
                {
                    yield return unit;
                }
            }
        }
    }

    /// <summary>The live HQ views of <paramref name="side"/> (finished or not), in the order they were registered.</summary>
    public IEnumerable<Building> LiveHqsOf(SideId side)
    {
        if (!Sides.TryGetValue(side, out SideState? state))
        {
            yield break;
        }

        foreach (Building building in state.Buildings)
        {
            if (building.IsHq && GodotObject.IsInstanceValid(building) && building.IsAlive)
            {
                yield return building;
            }
        }
    }

    /// <summary>How many visible, undepleted Deposits of <paramref name="good"/> lie within <paramref name="range"/> of <paramref name="center"/>.</summary>
    public int CountDepositsInRange(Vector3 center, DefinitionId good, float range)
    {
        float rangeSqr = range * range;
        int count = 0;
        foreach (Deposit d in Deposits)
        {
            if (d.IsDepleted || d.IsShownDepleted || d.Good != good)
            {
                continue;
            }

            Vector3 delta = d.GlobalPosition - center;
            delta.Y = 0f;
            if (delta.LengthSquared() <= rangeSqr)
            {
                count++;
            }
        }

        return count;
    }

    /// <summary>Takes each Side's Unit cap and its reservations from <paramref name="view"/>: its Unit count less the live Units and those inside its buildings, where the view shows the count.</summary>
    public void ShowReservations(MatchView view)
    {
        foreach (SideView side in view.Sides)
        {
            if (!Sides.TryGetValue(side.Side, out SideState? state))
            {
                continue;
            }

            state.SetUnitCap(side.UnitCap);
            state.SetHalfPlacesUsed(side.HalfPlacesUsed);
            if (side.UnitCount is not int unitCount)
            {
                continue;
            }

            int inside = 0;
            foreach (BuildingView building in view.Buildings)
            {
                inside += building.Side == side.Side ? building.Detail?.Interior?.Units.Count ?? 0 : 0;
            }

            state.SetInsideUnitCount(inside);
            state.SetReplicatedReservedUnitSlots(Mathf.Max(0, unitCount - state.LiveUnitCount - inside));
        }
    }

    /// <summary>Puts <paramref name="node"/> at <paramref name="position"/> facing <paramref name="yaw"/>, in or out of the tree.</summary>
    public static void Place(Node3D node, Vector3 position, float yaw)
    {
        if (node.IsInsideTree())
        {
            node.GlobalPosition = position;
            node.GlobalRotation = new Vector3(0f, yaw, 0f);
        }
        else
        {
            node.Position = position;
            node.Rotation = new Vector3(0f, yaw, 0f);
        }
    }
}
