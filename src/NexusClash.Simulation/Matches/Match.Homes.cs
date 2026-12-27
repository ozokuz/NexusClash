using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Orders;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// The one upgrade each home can get in a Match mode with people (<see cref="HomeUpgradeRecord"/>). Its Goods are brought to it as a Bill, by haulers, Carts or a Carry
/// Order. Until the last of them is there its Side can call it off and gets back what was brought. People live on in it and new ones arrive while it is being built.
/// </summary>
public sealed partial class Match
{
    /// <summary>For how many Units <paramref name="building"/> has room, once it is finished.</summary>
    internal int HousingOf(BuildingState building) =>
        Definitions.GetBuilding(building.Definition).Housing + (HomeUpgradeOf(building) is HomeUpgradeRecord upgrade ? upgrade.Housing : 0);

    /// <summary>What <paramref name="building"/> was made as a home; null for any other and until that is done.</summary>
    internal HomeUpgradeRecord? HomeUpgradeOf(BuildingState building) => building.Works.IsClosed ? null : Mode.People?.HomeUpgradeOf(building.Works.Upgrade);

    /// <summary>What is being brought to <paramref name="building"/> for its upgrade; nothing for one that waits for none.</summary>
    internal GoodAmounts DueForHome(BuildingState building) => Mode.People?.HomeUpgradeOf(building.Works.Planned)?.Cost ?? [];

    private OrderOutcome SubmitHomeOrder(SideId issuer, MatchOrder order, OrderTag tag)
    {
        OrderRejection rejection = ValidateOwnBuilding(issuer, order.Target, out BuildingState? home);
        if (rejection == OrderRejection.None)
        {
            rejection = order.Kind == MatchOrderKind.UpgradeHome ? PlanHomeUpgrade(home!, (UpgradeKind)order.Value) : DropHomeUpgrade(home!);
        }

        return OrderOutcome.Of(tag, order.Kind, rejection);
    }

    private OrderRejection PlanHomeUpgrade(BuildingState home, UpgradeKind kind)
    {
        if (!Definitions.CanUpgradeHome(home.Definition, Mode) || Mode.People!.HomeUpgradeOf(kind) is not HomeUpgradeRecord upgrade)
        {
            return OrderRejection.NoSuchHomeUpgrade;
        }

        if (home.Works is not { Upgrade: UpgradeKind.None, Planned: UpgradeKind.None })
        {
            return OrderRejection.HomeAlreadyUpgraded;
        }

        if (MayMake(home.Side, BuildRights.IdOf(kind), place: home.Position) is { IsAllowed: false } locked)
        {
            return OrderRejections.Of(locked);
        }

        if (!home.IsOperational || home.Works.IsClosed)
        {
            return OrderRejection.NotOperational;
        }

        home.Works.Planned = kind;
        _stores!.Open(home.Id, home.Side, home.Position);
        _ = _stores.SetBill(home.Id, upgrade.Cost);
        return OrderRejection.None;
    }

    private OrderRejection DropHomeUpgrade(BuildingState home)
    {
        if (home.Works.Planned == UpgradeKind.None)
        {
            return OrderRejection.NoHomeUpgradePlanned;
        }

        Spill(_stores!.DropBill(home.Id), home.Position);
        EndHomeBill(home);
        return OrderRejection.None;
    }

    /// <summary>Starts to build once everything is there; from then on it goes as any other upgrade (<see cref="TickUpgrade"/>).</summary>
    private void TickHomeUpgrade(BuildingState home)
    {
        if (home.Works.Planned is not UpgradeKind.None and UpgradeKind kind && home is { IsOperational: true, Works.IsClosed: false } && _stores!.IsBillPaid(home.Id))
        {
            _stores.UseBill(home.Id);
            EndHomeBill(home);
            home.Works.Begin(kind, Mode.People!.HomeUpgradeOf(kind)!.Seconds);
        }
    }

    private void EndHomeBill(BuildingState home)
    {
        home.Works.Planned = UpgradeKind.None;
        DropFirstCall(home);

        // A home holds nothing else, so that nobody hauls for it any more.
        _stores!.Close(home.Id);
    }

    /// <summary>The finished homes of <paramref name="side"/>, and how many of them were made something.</summary>
    private (int All, int Upgraded) CountHomes(SideId side)
    {
        int all = 0;
        int upgraded = 0;
        foreach (BuildingState building in _buildings)
        {
            if (building.Side == side && building is { IsAlive: true, IsUnderConstruction: false } && Definitions.CanUpgradeHome(building.Definition, Mode))
            {
                all++;
                upgraded += HomeUpgradeOf(building) != null ? 1 : 0;
            }
        }

        return (all, upgraded);
    }
}
