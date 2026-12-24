using System.Collections.Generic;
using System;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Units;
using NexusClash.Simulation;

namespace NexusClash.Match;

/// <summary>Reason a Production building cannot start the next queued Unit build.</summary>
public enum UnitProductionBlockReason
{
    None = 0,
    FactoryNotOperational = 1,
    UnitCapReached = 2,
    InsufficientResources = 3
}

/// <summary>
/// Per-side match state: the Side's Unit and building views. Its reserved Unit cap slots are the
/// match's (running Unit builds); a LAN Guest, whose match runs no production, shows the Host's.
/// </summary>
public sealed class SideState
{
    private readonly List<Unit> _units = new();
    private readonly List<Building> _buildings = new();
    private int _replicatedReservedUnitSlots;
    private int _notifiedReservedUnitSlots;

    /// <summary>Raised when the Unit cap or what counts against it changed.</summary>
    public event Action<SideState>? UnitCapChanged;

    public SideState(SideId side)
    {
        Side = side;
    }

    public SideId Side { get; }
    public Building? HQ { get; private set; }
    public IReadOnlyList<Unit> Units => _units;
    public IReadOnlyList<Building> Buildings => _buildings;
    /// <summary>Unit cap slots held by builds under way, from the match view (its Unit count less the live Units and those inside buildings); 0 to another Side.</summary>
    public int ReservedUnitSlots => _replicatedReservedUnitSlots;
    public int LiveUnitCount => CountLiveUnits();

    /// <summary>The Side's Units inside buildings, which have no node, from the match view; 0 to another Side.</summary>
    public int InsideUnitCount { get; private set; }

    /// <summary>Every living Unit, on the Map or inside a building.</summary>
    public int AliveUnitCount => LiveUnitCount + InsideUnitCount;

    /// <summary>The most Units the Side may have, from the match view; 0 before the first view.</summary>
    public int UnitCap { get; private set; }
    public int UsedUnitCap => AliveUnitCount + ReservedUnitSlots;

    public void RegisterBuilding(Building building)
    {
        if (building == null || _buildings.Contains(building))
        {
            return;
        }

        _buildings.Add(building);
        if (building.IsHq && (HQ == null || !GodotObject.IsInstanceValid(HQ) || !HQ.IsAlive))
        {
            HQ = building;
        }
    }

    public void UnregisterBuilding(Building building)
    {
        if (building == null)
        {
            return;
        }

        _buildings.Remove(building);
        if (HQ == building)
        {
            HQ = _buildings.Find(static b => b.IsHq && !b.IsUnderConstruction)
                ?? _buildings.Find(static b => b.IsHq);
        }
    }

    public void RegisterUnit(Unit unit)
    {
        if (unit == null || _units.Contains(unit))
        {
            return;
        }

        _units.Add(unit);
        NotifyUnitCapChanged();
    }

    public void UnregisterUnit(Unit unit)
    {
        if (unit == null)
        {
            return;
        }

        if (_units.Remove(unit))
        {
            NotifyUnitCapChanged();
        }
    }

    /// <summary>Stops listing <paramref name="entity"/>'s node, without the Unit cap event: a restore takes it away.</summary>
    internal void Unlist(Entities.SideEntity entity)
    {
        if (entity is Unit unit)
        {
            _units.Remove(unit);
        }
        else if (entity is Building building)
        {
            UnregisterBuilding(building);
        }
    }

    /// <summary>
    /// Lists the Units and buildings by entity id, the order the match ticks them, after a restore
    /// added nodes; raises <see cref="UnitCapChanged"/> as the cap may have moved.
    /// </summary>
    internal void SortById()
    {
        _units.Sort(static (a, b) => a.Id.CompareTo(b.Id));
        _buildings.Sort(static (a, b) => a.Id.CompareTo(b.Id));
        HQ = _buildings.Find(static b => b.IsHq);
        NotifyUnitCapChanged();
    }

    /// <summary>Raises <see cref="UnitCapChanged"/> when a Unit build started or ended since the last time.</summary>
    internal void NotifyIfReservationsMoved()
    {
        if (ReservedUnitSlots != _notifiedReservedUnitSlots)
        {
            NotifyUnitCapChanged();
        }
    }

    /// <summary>Shows the Unit cap the match view gives the Side.</summary>
    internal void SetUnitCap(int cap)
    {
        if (UnitCap != cap)
        {
            UnitCap = cap;
            NotifyUnitCapChanged();
        }
    }

    /// <summary>Shows how many of the Side's Units the match view has inside buildings.</summary>
    internal void SetInsideUnitCount(int count)
    {
        if (InsideUnitCount != count)
        {
            InsideUnitCount = count;
            NotifyUnitCapChanged();
        }
    }

    public void SetReplicatedReservedUnitSlots(int count)
    {
        int clamped = count < 0 ? 0 : count;
        if (_replicatedReservedUnitSlots == clamped)
        {
            return;
        }

        _replicatedReservedUnitSlots = clamped;
        NotifyUnitCapChanged();
    }

    private void NotifyUnitCapChanged()
    {
        _notifiedReservedUnitSlots = ReservedUnitSlots;
        UnitCapChanged?.Invoke(this);
    }

    private int CountLiveUnits()
    {
        int count = 0;
        for (int i = _units.Count - 1; i >= 0; i--)
        {
            Unit r = _units[i];
            if (r == null || !GodotObject.IsInstanceValid(r) || !r.IsAlive)
            {
                _units.RemoveAt(i);
                continue;
            }

            count++;
        }

        return count;
    }
}
