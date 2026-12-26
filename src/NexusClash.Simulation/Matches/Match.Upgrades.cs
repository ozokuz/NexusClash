using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Orders;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// The one upgrade a building can get in a Match mode that says how: Bigger (<see cref="BiggerRecord"/>), which takes in and puts out more for
/// each batch or load, or Cleaner (<see cref="CleanerRecord"/>), which leaves no waste and saves fuel. It is closed for a while for that. Its
/// owner, its crew and its recipe may change meanwhile.
/// </summary>
public sealed partial class Match
{
    private OrderOutcome SubmitUpgrade(SideId issuer, MatchOrder order, OrderTag tag, UpgradeKind upgrade)
    {
        OrderRejection rejection = ValidateOwnBuilding(issuer, order.Target, out BuildingState? building);
        return OrderOutcome.Of(tag, order.Kind, rejection != OrderRejection.None || building == null ? rejection : MakeUpgrade(building, upgrade));
    }

    /// <summary>What it costs besides Goods to make <paramref name="building"/> what <paramref name="upgrade"/> says, and for how long that closes it; null when it can't be that here.</summary>
    private (int Credits, int Seconds)? TermsOf(BuildingState building, UpgradeKind upgrade) => upgrade switch
    {
        UpgradeKind.Bigger when Definitions.GetBuilding(building.Definition).Shelter is ShelterRecord shelter && Definitions.CanBeBigger(building.Definition, Mode) => (0, shelter.BiggerSeconds),
        UpgradeKind.Bigger when GreaterOf(building) is GreatStudyRecord greater => (0, greater.Seconds),
        UpgradeKind.Bigger when Mode.Bigger is BiggerRecord bigger && Definitions.CanBeBigger(building.Definition, Mode) => (bigger.Credits, bigger.Seconds),
        UpgradeKind.Cleaner when Mode.Workshops?.Cleaner is CleanerRecord cleaner && Definitions.CanBeCleaner(building.Definition, Mode) => (0, cleaner.Seconds),
        _ => null,
    };

    private OrderRejection MakeUpgrade(BuildingState building, UpgradeKind upgrade)
    {
        if (TermsOf(building, upgrade) is not (int credits, int seconds))
        {
            return upgrade == UpgradeKind.Bigger ? OrderRejection.CannotBeBigger : OrderRejection.CannotBeCleaner;
        }

        if (building.Works.Upgrade != UpgradeKind.None)
        {
            return building.Works.IsEnlarged ? OrderRejection.AlreadyBigger : OrderRejection.AlreadyCleaner;
        }

        ShelterRecord? shelter = Definitions.GetBuilding(building.Definition).Shelter;
        if (shelter == null && MayMake(building.Side, GreaterOf(building) != null ? BuildRights.GreatStudyHall : BuildRights.IdOf(upgrade), place: building.Position) is { IsAllowed: false } locked)
        {
            return OrderRejections.Of(locked);
        }

        if (!building.IsOperational || building.Works.IsClosed)
        {
            return OrderRejection.NotOperational;
        }

        GoodAmounts cost = GoodsToMake(upgrade, building);
        GoodsContext at = new(building.Id, building.Position);
        if (!Goods.Available(building.Side, at).Covers(cost))
        {
            return OrderRejection.NotAffordable;
        }

        OrderRejection payment = Pay(building.Side, Economy.Credits.Of(credits), cost);
        if (payment != OrderRejection.None)
        {
            return payment;
        }

        ChargeForBuilding(building.Side, at, cost);
        NoteBuiltIn(building.Side, building.Id, cost);
        CloseFor(building, works => works.Begin(upgrade, seconds));
        return OrderRejection.None;
    }

    /// <summary>Stops everything in <paramref name="building"/> for what <paramref name="work"/> does to it.</summary>
    private static void CloseFor(BuildingState building, System.Action<WorksState> work)
    {
        building.StopCrank();
        building.AutomaticFactory?.Close();
        work(building.Works);
    }

    /// <summary>One tick of what <paramref name="building"/> is closed for, which waits while it is being taken down. A home whose upgrade is paid closes for it first.</summary>
    private void TickClosed(BuildingState building)
    {
        TickHomeUpgrade(building);
        if (building.Works.IsClosed && building.IsOperational && (!building.Works.IsAboutToOpen || TryUnfold(building)))
        {
            bool usedNone = PowerUseOf(building).Amount == 0;
            building.Works.Tick();
            if (!building.Works.IsClosed)
            {
                building.AutomaticFactory?.SetBlock(Production.ProductionBlock.None, default);
                ForgetPowerUse(building, usedNone);
                SizeTrays(building);
            }
        }
    }

    /// <summary>What the input and output of <paramref name="building"/> are multiplied by: 1 unless it is a Bigger one that has opened again.</summary>
    internal int TimesOf(BuildingState building) => building.Works.IsBigger ? Mode.Bigger?.Times ?? 1 : 1;

    /// <summary>How many <paramref name="building"/> has room for inside.</summary>
    internal int PlacesOf(BuildingState building) => GreatNow(building) is GreatStudyRecord great && CrewOf(building) != null ? great.Places : Definitions.GetBuilding(building.Definition).Places * CrewTimesOf(building);

    private int CrewTimesOf(BuildingState building) => building.Works.IsBigger && GreaterOf(building) == null ? Mode.Bigger?.CrewTimes ?? 1 : 1;

    private int PowerTimesOf(BuildingState building) => building.Works.IsBigger && Mode.Bigger is { PowerTimes: > 0 } rules ? rules.PowerTimes : 1;

    /// <summary>True when what <paramref name="building"/> runs on can't be done by hand: its recipe says so, or its second machine does.</summary>
    private bool HasMachinesOnPower(BuildingState building) => HasPoweredUpgrade(building) || ActiveRecipeOf(building) is { NeedsPower: true };

    private bool HasPoweredUpgrade(BuildingState building) => GreatNow(building) != null || building.Works.IsBigger && Mode.Bigger is { PowerTimes: > 0 } && Definitions.GetBuilding(building.Definition).Shelter == null;

    /// <summary>What <paramref name="recipe"/> makes in <paramref name="building"/> a batch: a Bigger one more of it, a Cleaner one no waste.</summary>
    internal GoodAmounts OutputsOf(BuildingState building, FactoryRecipeRecord? recipe)
    {
        GoodAmounts outputs = recipe == null ? [] : AsMasterMakes(building, building.Works is { Upgrade: not UpgradeKind.None, IsClosed: false } works ? Definitions.OutputsOf(recipe, works.Upgrade, Mode) : recipe.Outputs);
        foreach (CardInPlay card in _cards)
        {
            outputs = WorksFor(card, building.Side) ? CardRecordOf(card.Card).OutputsWith(building.Definition, outputs) : outputs;
        }

        return outputs;
    }

    /// <summary>What it costs to make <paramref name="building"/> what <paramref name="upgrade"/> says.</summary>
    internal GoodAmounts GoodsToMake(UpgradeKind upgrade, BuildingState building)
    {
        BuildingRecord record = Definitions.GetBuilding(building.Definition);
        return upgrade switch
        {
            UpgradeKind.Bigger when record.Shelter is ShelterRecord shelter => shelter.BiggerCost,
            UpgradeKind.Bigger when record.Study?.Greater is GreatStudyRecord greater => greater.Cost,
            UpgradeKind.Bigger => Mode.Bigger?.GoodsFor(record) ?? default,
            UpgradeKind.Cleaner => Mode.Workshops?.Cleaner?.GoodsFor(record) ?? default,
            _ => Mode.People?.HomeUpgradeOf(upgrade)?.Cost ?? default,
        };
    }

    private GoodAmounts PaidToUpgrade(BuildingState building) => GoodsToMake(building.Works.Upgrade, building);
}
