using System.Collections.Generic;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Production;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// The Master's workshops of a Side that knows <see cref="MasterWorks"/>, one of each type. From when it is named on it works slowly, and one of its crew learns; once they are the master each batch makes
/// more pieces of the same Goods. The skill is that Worker's: it is gone when they die, or when others have worked there without them for a while. A meal or a Storm loses nothing, as nobody works
/// there meanwhile. Where buildings run without people the machine itself learns.
/// </summary>
public sealed partial class Match
{
    private OrderRejection NameMaster(SideId issuer, MatchOrder order)
    {
        OrderRejection rejection = ValidateOwnBuilding(issuer, order.Target, out BuildingState? building);
        if (rejection != OrderRejection.None)
        {
            return rejection;
        }

        bool isNamed = order.Value != 0;
        if (isNamed && ResearchOf(issuer)?.Masters == null)
        {
            return OrderRejection.NeedsTechnology;
        }

        if (!Definitions.IsWorkshop(building!.Definition))
        {
            return OrderRejection.NoMastersPlace;
        }

        if (building.KnowHow.IsMasters == isNamed)
        {
            return OrderRejection.AlreadySet;
        }

        foreach (BuildingState other in _buildings)
        {
            if (other.Side == issuer && other.Definition == building.Definition && other.KnowHow.IsMasters)
            {
                DropMaster(other);
            }
        }

        building.KnowHow.IsMasters = isNamed;
        return OrderRejection.None;
    }

    /// <summary>What the Master's workshop in <paramref name="building"/> works by; null for any other building.</summary>
    internal MasterWorks? MasterRuleOf(BuildingState building) => building.KnowHow.IsMasters ? ResearchOf(building.Side)?.Masters : null;

    private float MasterSpeedOf(BuildingState building) => MasterRuleOf(building) is MasterWorks rule ? rule.SpeedPerMille / 1000f : 1f;

    /// <summary>True while the one with the skill is at work there.</summary>
    internal bool HasMaster(BuildingState building, MasterWorks rule) => building.KnowHow.MasterTicks >= TicksOf(rule.LearnSeconds) && (CrewOf(building) == null || IsMasterIn(building));

    /// <summary>What a batch of <paramref name="outputs"/> becomes under a master's hands.</summary>
    private GoodAmounts AsMasterMakes(BuildingState building, GoodAmounts outputs) =>
        MasterRuleOf(building) is MasterWorks rule && HasMaster(building, rule) ? Definitions.MoreOf(outputs, rule.Times) : outputs;

    internal int MasterPercentOf(BuildingState building, MasterWorks rule) => rule.LearnSeconds == 0 ? 100 : (int)(building.KnowHow.MasterTicks * 100L / TicksOf(rule.LearnSeconds));

    private bool IsMasterIn(BuildingState building) => InsideAs(building.KnowHow.Master) is { IsOfCrew: true } master && master.Inside == building.Id;

    /// <summary>The Unit <paramref name="id"/> if it is in some building; those outside are in another list.</summary>
    private UnitState? InsideAs(EntityId id)
    {
        foreach (UnitState unit in _unitsInside)
        {
            if (unit.Id == id)
            {
                return unit.IsAlive ? unit : null;
            }
        }

        return null;
    }

    private void TickMaster(BuildingState building)
    {
        KnowHowState state = building.KnowHow;
        if (MasterRuleOf(building) is not MasterWorks rule)
        {
            return;
        }

        bool hadMaster = state.MastersNow;
        if (CrewOf(building) != null && !IsMasterIn(building))
        {
            bool isGone = (InsideAs(state.Master) ?? _unitsById.GetValueOrDefault(state.Master)) is not { IsAlive: true } master || master.Side != building.Side;
            state.MasterAwayTicks += building.Works.HasWorked ? 1 : 0;
            if (isGone || state.MasterAwayTicks > TicksOf(rule.AwaySeconds))
            {
                (state.Master, state.MasterTicks, state.MasterAwayTicks) = (FirstOfCrew(building), 0, 0);
            }
        }
        else
        {
            state.MasterAwayTicks = 0;
            state.MasterTicks = (int)SimMath.Min(TicksOf(rule.LearnSeconds), state.MasterTicks + (building.Works.HasWorked ? 1 : 0));
        }

        state.MastersNow = HasMaster(building, rule);
        if (state.MastersNow != hadMaster)
        {
            SizeTrays(building);
        }
    }

    private EntityId FirstOfCrew(BuildingState building)
    {
        foreach (UnitState unit in _unitsInside)
        {
            if (unit.Inside == building.Id && unit.IsOfCrew)
            {
                return unit.Id;
            }
        }

        return EntityId.None;
    }

    private void DropMaster(BuildingState building)
    {
        KnowHowState state = building.KnowHow;
        if (state.IsMasters)
        {
            (state.IsMasters, state.Master, state.MasterTicks, state.MasterAwayTicks, state.MastersNow) = (false, EntityId.None, 0, 0, false);
            SizeTrays(building);
        }
    }
}
