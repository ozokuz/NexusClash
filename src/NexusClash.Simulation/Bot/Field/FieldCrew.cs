using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;

namespace NexusClash.Simulation.Bot.Field;

/// <summary>Workers of a Bot that do one thing far from home and nothing else until it lets them go. They put up a building there themselves, as no hauler comes this far.</summary>
internal sealed class FieldCrew
{
    /// <summary>More than these don't get a building up any sooner, as most of that time goes on the way.</summary>
    private const int MostBuilders = 2;

    /// <summary>Who is in it, in the order they were taken on.</summary>
    public List<EntityId> Units { get; } = [];

    /// <summary>Forgets the dead, and lets those go that can't work: whoever looks after the hurt does so better when nobody has a claim on them.</summary>
    public void Count(FieldDesk desk)
    {
        Units.RemoveAll(unit => desk.Unit(unit) is not { IsAlive: true } && !desk.IsIndoors(unit));
        foreach (EntityId unit in Units.FindAll(desk.IsUnfit))
        {
            LetGo(desk, unit);
        }
    }

    public void LetGo(FieldDesk desk, EntityId unit)
    {
        Units.Remove(unit);
        desk.LetGo(unit);
    }

    /// <summary>Lets those go that are outside. The bell takes care of them, and whoever is inside stays under a roof.</summary>
    public void LetGoOutside(FieldDesk desk)
    {
        foreach (EntityId unit in Units.FindAll(unit => !desk.IsIndoors(unit)))
        {
            LetGo(desk, unit);
        }
    }

    /// <summary>Sends all of them home.</summary>
    public void Release(FieldDesk desk)
    {
        desk.SendHome(Units);
        foreach (EntityId unit in Units)
        {
            desk.LetGo(unit);
        }

        Units.Clear();
    }

    /// <summary>Takes on Workers until it has <paramref name="count"/>.</summary>
    public void Hire(FieldDesk desk, int count, Vector3 place)
    {
        if (Units.Count < count)
        {
            List<EntityId> hands = desk.PickHands(count - Units.Count, place);
            Units.AddRange(hands);
            desk.Keep(hands);
        }
    }

    /// <summary>Plans <paramref name="building"/> as near to <paramref name="place"/> as it can stand, <paramref name="cells"/> away at most. Nobody plans on ground they don't see, so somebody goes there first and has a look.</summary>
    /// <param name="isReached">True when one of them has to get to its very middle; false where something still stands there that makes way.</param>
    public void Plan(FieldDesk desk, DefinitionId building, Vector3 place, int cells, bool isReached)
    {
        if (Units.Count > 0 && desk.FindPlace(building, place, cells, isReached ? Units[0] : EntityId.None) is BuildPlacement placement && desk.Does(MatchOrder.PlaceBuilding(desk.Side, building, placement)))
        {
            return;
        }

        Hire(desk, 1, place);
        List<EntityId> idle = Units.FindAll(unit => desk.Unit(unit) is { Mover.IsMoving: false } && !desk.IsOccupied(unit));
        if (idle.Count > 0)
        {
            desk.Does(MatchOrder.GroupMove(MatchOrderKind.Move, desk.Side, [.. idle], place, -1f, 1.5f));
        }
    }

    /// <summary>Brings <paramref name="site"/> what it is built of and builds it, with <paramref name="count"/> of them at most.</summary>
    public void Raise(FieldDesk desk, BuildingState site, int count)
    {
        Hire(desk, SimMath.Max(1, SimMath.Min(count, MostBuilders)), site.Position);
        if (!Units.Exists(unit => desk.IsCarryingTo(unit, site.Id)) && Supply(desk, site.Id))
        {
            return;
        }

        List<EntityId> free = Units.FindAll(unit => !desk.IsCarryingTo(unit, site.Id) && desk.Unit(unit)?.Builder is { ConstructionSite.IsNone: true } && !desk.IsOccupied(unit));
        if (free.Count > 0)
        {
            desk.Does(MatchOrder.ForUnits(MatchOrderKind.Build, desk.Side, free, site.Id));
        }
    }

    /// <summary>Has one of them bring what <paramref name="site"/> is built of. True when somebody goes.</summary>
    private bool Supply(FieldDesk desk, EntityId site)
    {
        List<EntityId> free = Units.FindAll(unit => !desk.IsOccupied(unit));
        if (free.Exists(unit => desk.CanBring(unit, site) && desk.Does(MatchOrder.Carry(desk.Side, [unit], site))))
        {
            return true;
        }

        if (desk.WaitsForHands(site))
        {
            // Those with their hands full of something else, such as what the Cover was made of, are no use here. Others take their place.
            foreach (EntityId unit in free.FindAll(unit => desk.Unit(unit)?.Gathering is { HasCargo: true } && !desk.CanBring(unit, site)))
            {
                LetGo(desk, unit);
            }
        }

        return false;
    }
}
