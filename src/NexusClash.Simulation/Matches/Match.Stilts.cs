using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Orders;

namespace NexusClash.Simulation.Matches;

/// <summary>Stilts, which keep a building at work while its ground is closed (<see cref="StiltsRecord"/>). They are no <see cref="UpgradeKind"/>: a building may be Bigger and stand on stilts.</summary>
public sealed partial class Match
{
    /// <summary>True when <paramref name="building"/> stands on ground that stilts help with and has none yet.</summary>
    internal bool CanHaveStilts(BuildingState building) => HasTimedGround && Environment.TimedGround!.Stilts is StiltsRecord stilts && !building.Works.IsOnStilts
        && Map!.Terrain.MarkAt(building.Position) is > 0 and int mark && (stilts.Withstands & (1 << (mark - 1))) != 0;

    private OrderRejection PutOnStilts(SideId side, EntityId target)
    {
        if (ValidateOwnBuilding(side, target, out BuildingState? building) is not OrderRejection.None and OrderRejection refused)
        {
            return refused;
        }

        if (building!.Works.IsOnStilts)
        {
            return OrderRejection.AlreadyOnStilts;
        }

        if (!CanHaveStilts(building))
        {
            return OrderRejection.NeedsNoStilts;
        }

        if (building.IsOnClosedGround)
        {
            return OrderRejection.GroundClosed;
        }

        if (!building.IsOperational || building.Works.IsClosed)
        {
            return OrderRejection.NotOperational;
        }

        StiltsRecord stilts = Environment.TimedGround!.Stilts!;
        GoodsContext at = new(building.Id, building.Position);
        if (!Goods.Available(side, at).Covers(stilts.Cost))
        {
            return OrderRejection.NotAffordable;
        }

        ChargeForBuilding(side, at, stilts.Cost);
        NoteBuiltIn(side, building.Id, stilts.Cost);
        building.Works.IsOnStilts = true;
        CloseFor(building, works => works.Close(stilts.Seconds * TickRate.TicksPerSecond));
        return OrderRejection.None;
    }
}
