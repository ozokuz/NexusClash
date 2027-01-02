using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Glades.Ruins;
using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Definitions;

/// <summary>A building's gameplay values: cost, construction, HP, sight, footprint and the roles it plays.</summary>
public sealed record BuildingRecord
{
    public required DefinitionId Id { get; init; }
    public bool Buildable { get; init; }

    /// <summary>How many of this building (Construction sites included) a Side may have at once; 0 means no limit.</summary>
    public int MaxPerSide { get; init; }

    /// <summary>How many of this heap a Side may have with nothing on them: a mark is free, and more would do as walls and lookouts. 0 means no limit.</summary>
    public int MaxEmpty { get; init; }
    public GoodAmounts Cost { get; init; } = [];

    /// <summary>What it costs in Credits as well; 0 for all but a Hero building in a Match mode that says so (<see cref="HeroRulesRecord"/>).</summary>
    public int Credits { get; init; }
    public float ConstructionSeconds { get; init; }
    public int MaxHp { get; init; }
    public float SightRange { get; init; }

    /// <summary>Footprint size along x before any turn, in Build grid cells (ADR 0014).</summary>
    public int WidthCells { get; init; }

    /// <summary>Footprint size along z before any turn, in Build grid cells (ADR 0014).</summary>
    public int DepthCells { get; init; }

    /// <summary>The Good this building gathers as a Resource Station; null when it is not one.</summary>
    public DefinitionId? StationGood { get; init; }

    /// <summary>
    /// True for a Station whose Workers get its <see cref="StationGood"/> beside a Deposit of any Raw resource, as long as
    /// that lasts. The Deposit loses nothing by it, and any number of Stations can share it.
    /// </summary>
    public bool GathersAroundDeposits { get; init; }

    /// <summary>The most a Worker carries here from one visit to a Deposit, in the time its own full load takes; 0 for its full load.</summary>
    public int StationLoad { get; init; }

    /// <summary>The Good from Piles that Workers bring here; null when they bring none. A Station takes its <see cref="StationGood"/> without this.</summary>
    public DefinitionId? DeliveryGood { get; init; }

    /// <summary>True when its Side's Units bring the Goods they stole here; they always bring them to an HQ too.</summary>
    public bool TakesStolenGoods { get; init; }

    /// <summary>What it does while Cranked; null when it can't be.</summary>
    public CrankRecord? Crank { get; init; }

    /// <summary>True for the HQ: each Side starts with one where the Map puts it, and loses when it has no finished HQ.</summary>
    public bool IsHq { get; init; }
    public bool IsAutomaticFactory { get; init; }

    /// <summary>True when it smokes: where the Match mode says so, it slows every building beside it that <see cref="MindsSmoke"/>.</summary>
    public bool HasChimney { get; init; }

    /// <summary>True for a factory that makes food, cloth or medicine, which a chimney beside it slows.</summary>
    public bool MindsSmoke { get; init; }

    /// <summary>True for an automatic factory that only has to be filled and lit: neither hands, Tools nor power make it faster.</summary>
    public bool BurnsByItself { get; init; }

    /// <summary>The field its cycles tire, for an automatic factory; null when they tire nothing.</summary>
    public FieldRecord? Field { get; init; }

    /// <summary>The Units this building manufactures as a Production building, in the order the UI shows them; empty when it is not one.</summary>
    public ValueList<DefinitionId> Produces { get; init; } = [];
    public bool IsProductionBuilding => Produces.Count > 0;

    /// <summary>True when machines run in it, which power can drive. A field or a pen needs hands and time.</summary>
    public bool HasMachines => (IsAutomaticFactory && Field == null && !BurnsByItself) || IsProductionBuilding;

    /// <summary>How many Units fit inside at once; 0 when none can go in.</summary>
    public int Places { get; init; }

    /// <summary>The changes of job Units Retrain for inside, in the order the UI shows them; empty when it offers none.</summary>
    public ValueList<RetrainRecord> Retrains { get; init; } = [];

    /// <summary>Who can work inside it and how fast it goes then; null when it works by itself. It takes the <see cref="Places"/>.</summary>
    public CrewRecord? Crew { get; init; }

    /// <summary>How many Units of its Side's Unit cap it has room for once finished; 0 when it houses nobody.</summary>
    public int Housing { get; init; }

    /// <summary>How many more of each Good its Side's Stockpile holds once it is finished; 0 for all but a Warehouse. Freight is measured to it too.</summary>
    public int StockpileRoom { get; init; }

    /// <summary>How many Goods it holds as a Depot, whatever they are; 0 for all but a Depot. It counts only where the Match mode has trays (<see cref="LocalStoresRecord"/>).</summary>
    public int DepotRoom { get; init; }

    /// <summary>True for a Depot that is at the front from the start: its haulers fill it with what fighters need before anything else.</summary>
    public bool IsFrontDepot { get; init; }

    /// <summary>How much waste of one kind it holds as a heap; 0 for all but a marked cell. A mark is there at once and costs no work.</summary>
    public int HeapRoom { get; init; }

    /// <summary>How much food it holds for people to eat from, whatever they eat; 0 for all but a Granary.</summary>
    public int FoodRoom { get; init; }

    /// <summary>The shelf of a post by the road; null for all but one.</summary>
    public ShelfRecord? Shelf { get; init; }

    /// <summary>How a Depot shares what it holds with all that stands close around it; null for all but a Common Store.</summary>
    public SharingRecord? Sharing { get; init; }

    /// <summary>How many kinds of comfort have a row on its shelf at once; 0 for all but a Commons. It counts only where the Match mode has people (<see cref="PeopleRecord"/>).</summary>
    public int ShelfRows { get; init; }

    /// <summary>How many of each kind it keeps for each batch its trays are sized for.</summary>
    public int ShelfBatch { get; init; }

    /// <summary>For how many people it is a comfort that never runs out, for as long as it stands; 0 for none.</summary>
    public int BathPlaces { get; init; }

    /// <summary>How many of what is used on its Side's Units (<see cref="NeedKind.Care"/>) it keeps for each batch its In-tray is sized for; 0 for all but such as a Charging Station.</summary>
    public int CareBatch { get; init; }

    /// <summary>What it makes air of in a world without any (<see cref="AirRecord"/>); null for one that makes none.</summary>
    public AirSupplyRecord? AirSupply { get; init; }

    /// <summary>The fire it keeps in a world with cold (<see cref="WarmthRecord"/>); null for one that has none.</summary>
    public HearthRecord? Hearth { get; init; }

    /// <summary>True for a Market Post, where a Side trades Goods with others where the Match mode has offers (<see cref="OffersRecord"/>).</summary>
    public bool IsMarketPost { get; init; }

    /// <summary>True for a Cart Yard, which makes and mends its Side's Carts where the Match mode has those (<see cref="CartsRecord"/>).</summary>
    public bool IsCartYard { get; init; }

    /// <summary>True for a Camp, whose crew answers a Glade where the Match mode has those (<see cref="GladeCampRecord"/>).</summary>
    public bool IsCamp { get; init; }

    /// <summary>True for the Broker's Office, which does for its Side what the mode's <see cref="BrokerageRecord"/> says once it is finished.</summary>
    public bool IsBrokersOffice { get; init; }

    /// <summary>How much earlier than everybody its Side gets the forecast of a shock while it is finished and has its crew, in seconds; 0 for all but a Weather Vane.</summary>
    public int ForecastSeconds { get; init; }

    /// <summary>True for a building everybody sees on the Map wherever they are, through every Fog.</summary>
    public bool ShinesForAll { get; init; }

    /// <summary>True for a building without a chimney that gives light all the same, such as a lamp.</summary>
    public bool GivesLight { get; init; }

    /// <summary>True for whatever one sees from afar at night: something burns in it, or it shines.</summary>
    public bool IsBright => HasChimney || BurnsByItself || GivesLight || ShinesForAll;

    /// <summary>What it changes where it stands, as a Ruin out of a Glade; null for any other building.</summary>
    public RuinRecord? Ruin { get; init; }

    /// <summary>What it does to whoever hits it from close by; null for a building without thorns.</summary>
    public ThornsRecord? Thorns { get; init; }

    /// <summary>True when it stands on a Claim where the Match mode has those: anything that makes, stores or studies, but no HQ, home or Hero building.</summary>
    public bool NeedsClaim => !IsHq && Housing == 0 && HeroHome == null;

    /// <summary>True when it takes in or puts out Goods, so that it can be made Bigger.</summary>
    public bool CanBeBigger => IsAutomaticFactory || StationGood != null;

    /// <summary>True for an HQ or a Warehouse: Freight is measured to the nearest one.</summary>
    public bool IsStore => IsHq || StockpileRoom > 0;

    /// <summary>The Units it brings over time once finished; null when it brings none.</summary>
    public ArrivalRecord? Arrivals { get; init; }

    /// <summary>The Hero it is home to; null for any other building. Its Hero heals in its one of the <see cref="Places"/>.</summary>
    public HeroHomeRecord? HeroHome { get; init; }

    /// <summary>The Good Combat units Rearm here with, out of the Side's Goods; null when none do. Only Units whose weapon fires it come.</summary>
    public DefinitionId? RearmGood { get; init; }
    public int WeaponDamage { get; init; }
    public float ShotInterval { get; init; }
    public float WeaponRange { get; init; }

    /// <summary>The Good each shot takes one of from the Side's Goods; needed by a building with a weapon and no <see cref="Magazine"/>.</summary>
    public DefinitionId? WeaponGood { get; init; }

    /// <summary>How its shots burst where they land; null when a shot hurts only what it hits.</summary>
    public BlastRecord? WeaponBlast { get; init; }

    /// <summary>The shots it stands with, all it ever fires: it leaves once they are gone; 0 when it fires the Side's Goods.</summary>
    public int Magazine { get; init; }

    /// <summary>What it does in a power network where the Match mode has those (<see cref="PowerRecord"/>); null when it only uses power, if that.</summary>
    public BuildingPowerRecord? Power { get; init; }

    /// <summary>The places it has for people in a Storm; null when it has none. It counts only where the Match mode has a Weather cycle (<see cref="WeatherRecord"/>).</summary>
    public ShelterRecord? Shelter { get; init; }

    /// <summary>The cover it gives, in a world with cover of that kind (<see cref="EnvironmentRecord.Covers"/>).</summary>
    public ValueList<CoverRecord> Covers { get; init; } = [];

    /// <summary>True for one that stands for its <see cref="Covers"/> alone. Nobody builds it in a world without cover of any of those kinds.</summary>
    public bool IsForCover { get; init; }

    /// <summary>What grows in its place as soon as it is finished; null for one that stays. It has the footprint of a Deposit.</summary>
    public PlantingRecord? Plants { get; init; }

    /// <summary>How it stands in the open; null when nothing out of the sky ever hits it.</summary>
    public ExposureRecord? Exposure { get; init; }

    /// <summary>How its Side's Units charge there, in a Match mode with batteries; null when they can't.</summary>
    public ChargingRecord? Charging { get; init; }

    /// <summary>What makes it work in a way of its own; null for most buildings.</summary>
    public KnowHowRecord? KnowHow { get; init; }

    /// <summary>Its beds for the hurt, in a Match mode where people get hurt; null when it has none.</summary>
    public CareRecord? Care { get; init; }

    /// <summary>What its crew learns there, in a Match mode with research; null for a building nobody studies in.</summary>
    public StudyRecord? Study { get; init; }

    /// <summary>What its crew learns from the Weather, in a Match mode with research; null for any but an Observatory.</summary>
    public SkyRecord? Sky { get; init; }

    /// <summary>What an Archive Vault keeps, in a Match mode with research; null for any other building.</summary>
    public ArchiveRecord? Archive { get; init; }

    /// <summary>How it looks for samples at strange places, in a Match mode with research; null for any but a Field Laboratory.</summary>
    public ExpeditionRecord? Expedition { get; init; }

    /// <summary>True when somebody learns, looks for something to learn from, or keeps what was learned in it.</summary>
    public bool IsForLearning => Study != null || Sky != null || Archive != null || Expedition != null;

    /// <summary>True when it stands only on High ground, above the lowest level of the Map.</summary>
    public bool NeedsHighGround { get; init; }

    /// <summary>What somebody who keeps watch there does; null for any other building.</summary>
    public WatchRecord? Watch { get; init; }

    /// <summary>The gate in it; null when there is no way through.</summary>
    public GateRecord? Gate { get; init; }

    /// <summary>True for a Station whose Workers gather at a Deposit of <paramref name="depositGood"/>.</summary>
    public bool GathersAt(DefinitionId depositGood) => StationGood is DefinitionId good && (GathersAroundDeposits || good == depositGood);

    /// <summary>The change from <paramref name="from"/> to <paramref name="to"/> it offers; null when it offers none.</summary>
    public RetrainRecord? RetrainOf(DefinitionId from, DefinitionId to)
    {
        foreach (RetrainRecord change in Retrains)
        {
            if (change.From == from && change.To == to)
            {
                return change;
            }
        }

        return null;
    }

    /// <summary>True when some Unit can Retrain into a <paramref name="to"/> here.</summary>
    public bool TrainsFor(DefinitionId to)
    {
        foreach (RetrainRecord change in Retrains)
        {
            if (change.To == to)
            {
                return true;
            }
        }

        return false;
    }
}
