using System.Collections.Generic;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// The levy (<see cref="ArmWorkers"/>): all Workers at home are basic fighters for a while, right where they stand, as with a Hero's <see cref="TemporaryJob"/>. Whoever is in a crew comes out,
/// so everything stops meanwhile. Those who are hurt, shelter, walked out, see to themselves, carry a laboratory or sit under a shut hatch stay out of it.
/// </summary>
public sealed partial class Match
{
    /// <summary>For how much longer the Workers of <paramref name="side"/> fight, in seconds; null while they don't.</summary>
    internal int? SecondsOfLevy(SideId side) => CustomsOf(side) is { LevyTicks: > 0 } customs ? (int)SimMath.Ceiling(TickRate.SecondsOf(customs.LevyTicks)) : null;

    /// <summary>True when <paramref name="side"/> has called its Workers to arms in this Weather cycle.</summary>
    internal bool HasLevied(SideId side) => LearnedEffect<ArmWorkers>(side) is ArmWorkers rule && CustomsOf(side)!.LevyCycle == CycleNow(rule.CycleSeconds);

    /// <summary>
    /// What a <paramref name="worker"/> of <paramref name="side"/> fights as: the first fighter that a building of its Faction Retrains one into, or where none does the first that one builds.
    /// Every Faction has one or the other, so none has to name it.
    /// </summary>
    internal DefinitionId? BasicFighterOf(SideId side, DefinitionId worker)
    {
        FactionRecord faction = FactionOf(side);
        foreach (DefinitionId building in faction.Buildings)
        {
            foreach (RetrainRecord change in Definitions.GetBuilding(building).Retrains)
            {
                if (change.From == worker && IsBasicFighter(change.To))
                {
                    return change.To;
                }
            }
        }

        foreach (DefinitionId building in faction.Buildings)
        {
            foreach (DefinitionId unit in Definitions.GetBuilding(building).Produces)
            {
                if (IsBasicFighter(unit))
                {
                    return unit;
                }
            }
        }

        return null;
    }

    /// <summary>A thief by trade, who brings back what it stole by itself, is none; every fighter can rob in a mode with raids.</summary>
    private bool IsBasicFighter(DefinitionId unit) => Definitions.GetUnit(unit) is { Weapon.PicksTargets: true, Gathering: null, Hero: null, Stealing: null or { GoesBack: false } };

    private OrderRejection CallLevy(SideId issuer)
    {
        if (LearnedEffect<ArmWorkers>(issuer) is not ArmWorkers rule || _stores is not LocalStores stores)
        {
            return OrderRejection.NeedsTechnology;
        }

        if (HasLevied(issuer))
        {
            return OrderRejection.AlreadyThisCycle;
        }

        List<(UnitState Unit, DefinitionId To)> called = [];
        foreach (UnitState unit in EveryUnit())
        {
            if (unit.Side == issuer && unit is { IsAlive: true, IsFlat: false, Gathering: not null, Hero: null, Retraining: null, Muster: null, Refuge: null, Protest: null, Hurt: null, Forced.IsLeap: false }
                && !IsAwayForItself(unit) && !IsOffItsFeet(unit) && !IsShutIn(unit) && stores.DepotServing(issuer, unit.Position) != null && BasicFighterOf(issuer, unit.Definition) is DefinitionId to)
            {
                called.Add((unit, to));
            }
        }

        if (called.Count == 0)
        {
            return OrderRejection.NoUnits;
        }

        foreach ((UnitState unit, DefinitionId to) in called)
        {
            Muster(unit, to, rule.Seconds, CallOut(unit));
        }

        CustomsState customs = CustomsOf(issuer)!;
        (customs.LevyCycle, customs.LevyTicks) = (CycleNow(rule.CycleSeconds), (int)TicksOf(rule.Seconds));
        _tickEvents.Add(new LevyCalled(_tick, issuer, HqPlaceOf(issuer), called.Count));
        return OrderRejection.None;
    }

    private void TickLevy(SideId side)
    {
        if (CustomsOf(side) is { LevyTicks: > 0 } customs)
        {
            customs.LevyTicks--;
        }
    }
}
