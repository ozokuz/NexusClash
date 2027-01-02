using Godot;
using NexusClash.Glades.Ruins;
using NexusClash.Data;
using NexusClash.Simulation;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;
using NexusClash.Research;
using NexusClash.Simulation.Definitions;
using NexusClash.World.Environments;

namespace NexusClash.Entities.Buildings;

/// <summary>Editor-authored definition of a building: its id, costs, HP, build time, sight, footprint, combat/station stats, preview icon, and optional scene.</summary>
[GlobalClass]
public sealed partial class BuildingDefinition : Resource
{
    private string _id = string.Empty;
    private DefinitionId? _definitionId;

    /// <summary>The building's stable id in lowercase snake_case, unique in its catalogue. Orders, Replays and LAN name the building by it.</summary>
    [Export]
    public string Id
    {
        get => _id;
        set
        {
            _id = value;
            _definitionId = null;
        }
    }

    /// <summary><see cref="Id"/> as the simulation keys it.</summary>
    public DefinitionId DefinitionId => _definitionId ??= new DefinitionId(_id);
    [Export] public string DisplayName { get; set; } = string.Empty;

    /// <summary>What it is and does; its numbers go in as <see cref="DataText"/> says (<see cref="Describe"/>).</summary>
    [Export] public string Description { get; set; } = string.Empty;
    [Export] public bool Buildable { get; set; }
    /// <summary>How many of this building (Construction sites included) a Side may have at once; 0 means no limit.</summary>
    [Export] public int MaxPerSide { get; set; }
    /// <summary>How many of this heap a Side may have with nothing on them; 0 means no limit.</summary>
    [Export] public int MaxEmpty { get; set; }
    /// <summary>The amount of each Good, by Good id.</summary>
    [Export] public Godot.Collections.Dictionary<string, int> Cost { get; set; } = new();
    [Export] public float ConstructionSeconds { get; set; }
    [Export] public int MaxHp { get; set; }
    [Export] public float SightRange { get; set; }
    /// <summary>The footprint before any turn, in whole 1 m Build grid cells (ADR 0014): X along x, Y along z.</summary>
    [Export] public Vector2I FootprintCells { get; set; }

    /// <summary>The footprint before any turn, X by Z in metres: <see cref="FootprintCells"/> of 1 m cells.</summary>
    public Vector2 FootprintSize => new(FootprintCells.X, FootprintCells.Y);

    /// <summary>True for the building each Side starts with, and loses the match without.</summary>
    [Export] public bool IsHq { get; set; }
    [Export] public bool IsResourceStation { get; set; }
    /// <summary>The id of the Good a Resource Station collects; empty for any other building.</summary>
    [Export] public string StationGood { get; set; } = string.Empty;

    /// <summary>The Good a Resource Station collects; null for any other building.</summary>
    public DefinitionId? StationGoodId => IsResourceStation ? AuthoredGoods.ToOptionalId(StationGood) : null;

    /// <summary>True for a Resource Station whose Workers get its Good beside a Deposit of any Raw resource, which loses nothing by it.</summary>
    [Export] public bool GathersAroundDeposits { get; set; }

    /// <summary>The most a Worker carries here from one visit to a Deposit; 0 for its full load.</summary>
    [Export] public int StationLoad { get; set; }

    /// <summary>The id of the Good Workers bring here from Piles; empty when they bring none.</summary>
    [Export] public string DeliveryGood { get; set; } = string.Empty;

    /// <summary>True when Units bring the Goods they stole here; they always bring them to an HQ too.</summary>
    [Export] public bool TakesStolenGoods { get; set; }

    [Export] public bool IsAutomaticFactory { get; set; }
    /// <summary>What kind of building it is in the build bar; <see cref="BuildGroup.Base"/> leaves that to what the building does (<see cref="Group"/>).</summary>
    [Export] public BuildGroup BuildGroup { get; set; }
    /// <summary>True when its smoke slows buildings beside it that mind smoke, in a Match mode with that rule.</summary>
    [Export] public bool HasChimney { get; set; }
    /// <summary>True for a factory of food, cloth or medicine, which smoke slows.</summary>
    [Export] public bool MindsSmoke { get; set; }
    /// <summary>On for an automatic factory that only has to be filled and lit: neither hands, Tools nor power make it faster.</summary>
    [Export] public bool BurnsByItself { get; set; }
    /// <summary>The field an automatic factory's cycles tire; null when they tire nothing.</summary>
    [Export] public FieldDefinition? Field { get; set; }
    /// <summary>The ids of the Units this building manufactures, in display order; empty when it is no Production building.</summary>
    [Export] public string[] Produces { get; set; } = [];
    public bool IsProductionBuilding => Produces.Length > 0;
    /// <summary>How many Units fit inside at once; 0 for a building nobody enters.</summary>
    [Export] public int Places { get; set; }
    /// <summary>The changes of job Units can Retrain through here, in display order; they need <see cref="Places"/>.</summary>
    [Export] public RetrainDefinition[] Retrains { get; set; } = [];
    /// <summary>The Units that can crew this building, which needs <see cref="Places"/>; empty when it takes no crew.</summary>
    [Export] public CrewMemberDefinition[] CrewMembers { get; set; } = [];
    /// <summary>The Units that can crew it besides <see cref="CrewMembers"/>, for a building all Factions share; null for any other.</summary>
    [Export] public CrewListDefinition? SharedCrew { get; set; }

    /// <summary>Every Unit that can crew it, whoever's it is.</summary>
    public CrewMemberDefinition[] AllCrewMembers => [.. CrewMembers, .. SharedCrew?.Members ?? []];

    /// <summary>The share of full speed it works at with nobody inside; 0 stops it. Unused without <see cref="AllCrewMembers"/>.</summary>
    [Export] public float EmptyCrewSpeed { get; set; }
    /// <summary>How many Units of its Side's Unit cap it has room for once finished; 0 when it houses nobody.</summary>
    [Export] public int Housing { get; set; }
    /// <summary>How much more of every Good its Side's Stockpile holds once it is finished, where Stockpiles have limited room; such a building is a Warehouse.</summary>
    [Export] public int StockpileRoom { get; set; }
    /// <summary>How many Goods it holds as a Depot, whatever they are, in a Match mode where Goods lie in trays and Depots; 0 for all but a Depot.</summary>
    [Export] public int DepotRoom { get; set; }
    /// <summary>On for a Depot that is at the front from the start, in a Match mode where fighters have Packs.</summary>
    [Export] public bool FrontDepot { get; set; }
    /// <summary>How much waste of one kind it holds as a heap; 0 for all but a marked cell.</summary>
    [Export] public int HeapRoom { get; set; }
    /// <summary>How much food it holds for people to eat from; 0 for all but a Granary.</summary>
    [Export] public int FoodRoom { get; set; }

    /// <summary>The shelf of a post by the road; null for all but one.</summary>
    [Export] public ShelfDefinition? Shelf { get; set; }

    /// <summary>How a Depot shares what it holds with all that stands close around it; null for all but a Common Store.</summary>
    [Export] public SharingDefinition? Sharing { get; set; }

    /// <summary>How many kinds of comfort have a row on its shelf at once, in a Match mode with people; 0 for all but a Commons.</summary>
    [Export] public int ShelfRows { get; set; }
    /// <summary>How many of each kind it keeps for each batch its trays are sized for.</summary>
    [Export] public int ShelfBatch { get; set; }

    /// <summary>For how many people it is a comfort that never runs out.</summary>
    [Export] public int BathPlaces { get; set; }
    /// <summary>How many of what is used on its Side's Units, such as Maintenance Kits, it keeps for each batch its tray is sized for; 0 for none.</summary>
    [Export] public int CareBatch { get; set; }
    /// <summary>On for a Cart Yard, which makes and mends Carts in a Match mode that has them.</summary>
    [Export] public bool IsCartYard { get; set; }
    /// <summary>On for a Camp, whose crew answers a Glade in a Match mode that has them.</summary>
    [Export] public bool IsCamp { get; set; }

    /// <summary>True for a Market Post, where Sides trade Goods with each other.</summary>
    [Export] public bool IsMarketPost { get; set; }
    /// <summary>On for the Broker's Office, which does for its Side what the Match mode says once it is finished.</summary>
    [Export] public bool IsBrokersOffice { get; set; }
    /// <summary>How much earlier than everybody its Side gets the forecast of a shock while it has its crew, in seconds; 0 for any but a Weather Vane.</summary>
    [Export] public int ForecastSeconds { get; set; }
    /// <summary>On for a building everybody sees on the Map wherever they are.</summary>
    [Export] public bool ShinesForAll { get; set; }
    /// <summary>On for a building without a chimney that gives light all the same, such as a lamp.</summary>
    [Export] public bool GivesLight { get; set; }
    /// <summary>What it changes where it stands, as a Ruin out of a Glade; null for any other building.</summary>
    [Export] public RuinDefinition? Ruin { get; set; }

    /// <summary>The HP that each hit from close by costs whoever dealt it; 0 for a building without thorns.</summary>
    [ExportGroup("Thorns")]
    [Export] public int ThornDamage { get; set; }

    /// <summary>How close that is, in metres.</summary>
    [Export] public float ThornReach { get; set; }
    [ExportGroup("")]
    /// <summary>The id of the Unit that arrives here for free every <see cref="ArrivalSeconds"/>; empty when none does.</summary>
    [Export] public string ArrivingUnit { get; set; } = string.Empty;
    [Export] public float ArrivalSeconds { get; set; }
    /// <summary>What it takes to bring the next one sooner; null when nothing does. Unused without <see cref="ArrivingUnit"/>.</summary>
    [Export] public ArrivalPriceDefinition? ArrivalPrice { get; set; }
    /// <summary>The id of the Hero this building is home to, which needs <see cref="Places"/>; empty for any other building.</summary>
    [Export] public string Hero { get; set; } = string.Empty;
    /// <summary>What reviving that Hero costs with the whole respawn time left, by Good id; less as it runs down.</summary>
    [Export] public Godot.Collections.Dictionary<string, int> ReviveCost { get; set; } = new();
    /// <summary>The id of the Good Combat units Rearm here with; empty when none do.</summary>
    [Export] public string RearmGood { get; set; } = string.Empty;
    /// <summary>What Cranking it does; null when nobody can.</summary>
    [Export] public CrankDefinition? Crank { get; set; }
    [Export] public int WeaponDamage { get; set; }
    [Export] public float ShotInterval { get; set; }
    [Export] public float WeaponRange { get; set; }
    /// <summary>How far around where it lands each shot also hurts, in metres; 0 when a shot hurts only what it hits.</summary>
    [Export] public float WeaponBlastRadius { get; set; }
    /// <summary>The id of the Good each shot takes one of; empty without a weapon and with a <see cref="Magazine"/>.</summary>
    [Export] public string WeaponGood { get; set; } = string.Empty;
    /// <summary>The shots it stands with, after which it leaves; 0 when it fires the Side's Goods.</summary>
    [Export] public int Magazine { get; set; }

    /// <summary>Its part in a power network, where the Match mode has those; null when it only uses power, if that.</summary>
    [Export] public BuildingPowerDefinition? Power { get; set; }

    /// <summary>The places it has for people in a Storm, in a Match mode with a Weather cycle; null for none. An HQ has those the mode says.</summary>
    [Export] public ShelterDefinition? Shelter { get; set; }

    /// <summary>The cover it gives, such as the lee behind a hall.</summary>
    [Export] public CoverDefinition[] Covers { get; set; } = [];

    /// <summary>On when it stands for that cover alone: nobody builds it in a world without any of those kinds.</summary>
    [Export] public bool IsForCover { get; set; }

    /// <summary>What it makes air of in a world without any; null for one that makes none.</summary>
    [Export] public AirSupplyDefinition? AirSupply { get; set; }

    /// <summary>The fire it keeps in a world with cold; null for none.</summary>
    [Export] public HearthDefinition? Hearth { get; set; }

    /// <summary>The id of the Good a young Deposit of which takes its place once it is finished; empty for a building that stays.</summary>
    [Export] public string PlantedGood { get; set; } = string.Empty;
    /// <summary>What that Deposit gives once it is full, as a share of one of the Map. Unused without a <see cref="PlantedGood"/>.</summary>
    [Export] public float PlantedYieldShare { get; set; }

    /// <summary>How high it reaches over the ground, in metres, for Lightning; 0 for a building that is never struck.</summary>
    [Export] public float Height { get; set; }
    /// <summary>On when Lightning hits it before what isn't metal. Unused without a <see cref="Height"/>.</summary>
    [Export] public bool IsMetal { get; set; }
    /// <summary>On when Lightning does it no harm. Unused without a <see cref="Height"/>.</summary>
    [Export] public bool IsGrounded { get; set; }
    /// <summary>The pads where its Side's Units charge, in a Match mode with batteries; null without any.</summary>
    [Export] public ChargingDefinition? Charging { get; set; }
    /// <summary>Its beds for the hurt, in a Match mode where people get hurt; null without any.</summary>
    [Export] public CareDefinition? Care { get; set; }
    /// <summary>What its crew learns there in a minute, in a Match mode with research; 0 for a building nobody studies in.</summary>
    [Export] public float KnowledgePerMinute { get; set; }
    /// <summary>What it can be made in place; null when it stays as it is.</summary>
    [Export] public GreatStudyDefinition? GreatStudy { get; set; }
    /// <summary>What can be tested there. With those, all that its crew learns comes from tests.</summary>
    [Export] public TestDefinition[] Tests { get; set; } = [];
    /// <summary>What its crew learns from the Weather; null for any but an Observatory.</summary>
    [Export] public SkyDefinition? Sky { get; set; }
    /// <summary>How much Knowledge it keeps besides its copies; 0 for any but an Archive Vault.</summary>
    [Export] public int ArchiveKnowledge { get; set; }
    /// <summary>How it gets to strange places; null for any but a Field Laboratory.</summary>
    [Export] public ExpeditionDefinition? Expedition { get; set; }
    /// <summary>On when it stands only on High ground, on a Map that has some.</summary>
    [Export] public bool NeedsHighGround { get; set; }
    /// <summary>What makes it work in a way of its own, such as a pit under an empty Deposit; null for most buildings.</summary>
    [Export] public KnowHowDefinition? KnowHow { get; set; }
    /// <summary>What somebody who keeps watch there does; null for any other building.</summary>
    [Export] public WatchDefinition? Watch { get; set; }
    /// <summary>The gate in it; null when there is no way through.</summary>
    [Export] public GateDefinition? Gate { get; set; }

    /// <summary>True when the building has a weapon.</summary>
    public bool IsTurret => WeaponDamage > 0;

    /// <summary>True for a Hero building.</summary>
    public bool IsHeroHome => Hero.Length > 0;

    /// <summary>What kind of building it is in the build bar.</summary>
    public BuildGroup Group => BuildGroup != BuildGroup.Base ? BuildGroup
        : StationGoodId != null ? BuildGroup.Stations
        : IsAutomaticFactory ? BuildGroup.Industry
        : BuildGroup.Base;

    public bool IsFactory => IsAutomaticFactory || IsProductionBuilding;
    [Export] public Texture2D? PreviewIcon { get; set; }
    [Export] public PackedScene? Scene { get; set; }

    public GoodAmounts GetCost()
    {
        return AuthoredGoods.ToAmounts(Cost);
    }

    /// <summary>The <see cref="Description"/> with its numbers.</summary>
    public string Describe() => DataText.Fill(Description, this);

    public BuildingRecord ToRecord() => new()
    {
        Id = DefinitionId,
        Buildable = Buildable,
        MaxPerSide = MaxPerSide,
        MaxEmpty = MaxEmpty,
        Cost = GetCost(),
        ConstructionSeconds = ConstructionSeconds,
        MaxHp = MaxHp,
        SightRange = SightRange,
        WidthCells = FootprintCells.X,
        DepthCells = FootprintCells.Y,
        StationGood = StationGoodId,
        GathersAroundDeposits = GathersAroundDeposits,
        StationLoad = StationLoad,
        DeliveryGood = AuthoredGoods.ToOptionalId(DeliveryGood),
        TakesStolenGoods = TakesStolenGoods,
        IsAutomaticFactory = IsAutomaticFactory,
        HasChimney = HasChimney,
        MindsSmoke = MindsSmoke,
        BurnsByItself = BurnsByItself,
        Field = Field?.ToRecord(),
        IsHq = IsHq,
        Produces = AuthoredIds.ToIds(Produces),
        Places = Places,
        Retrains = [.. System.Array.ConvertAll(Retrains, change => change.ToRecord())],
        Crew = AllCrewMembers is { Length: > 0 } crew
            ? new CrewRecord { Members = [.. System.Array.ConvertAll(crew, member => member.ToRecord())], EmptySpeed = EmptyCrewSpeed }
            : null,
        Housing = Housing,
        StockpileRoom = StockpileRoom,
        DepotRoom = DepotRoom,
        IsFrontDepot = FrontDepot,
        HeapRoom = HeapRoom,
        FoodRoom = FoodRoom,
        Shelf = Shelf?.ToRecord(),
        Sharing = Sharing?.ToRecord(),
        ShelfRows = ShelfRows,
        BathPlaces = BathPlaces,
        ShelfBatch = ShelfBatch,
        CareBatch = CareBatch,
        IsCartYard = IsCartYard,
        IsCamp = IsCamp,
        IsMarketPost = IsMarketPost,
        IsBrokersOffice = IsBrokersOffice,
        ForecastSeconds = ForecastSeconds,
        ShinesForAll = ShinesForAll,
        GivesLight = GivesLight,
        Ruin = Ruin?.ToRecord(),
        Thorns = ThornDamage > 0 ? new ThornsRecord(ThornDamage, ThornReach) : null,
        Arrivals = ArrivingUnit.Length > 0 ? new ArrivalRecord(new DefinitionId(ArrivingUnit), ArrivalSeconds) { Price = ArrivalPrice?.ToRecord() } : null,
        HeroHome = IsHeroHome ? new HeroHomeRecord(new DefinitionId(Hero), AuthoredGoods.ToAmounts(ReviveCost)) : null,
        RearmGood = AuthoredGoods.ToOptionalId(RearmGood),
        Crank = Crank?.ToRecord(),
        WeaponDamage = WeaponDamage,
        ShotInterval = ShotInterval,
        WeaponRange = WeaponRange,
        WeaponBlast = WeaponBlastRadius > 0f ? new BlastRecord(WeaponBlastRadius) : null,
        WeaponGood = AuthoredGoods.ToOptionalId(WeaponGood),
        Magazine = Magazine,
        Power = Power?.ToRecord(),
        Shelter = Shelter?.ToRecord(),
        Covers = CoverDefinition.ToRecords(Covers),
        IsForCover = IsForCover,
        AirSupply = AirSupply?.ToRecord(),
        Hearth = Hearth?.ToRecord(),
        Plants = PlantedGood.Length > 0 ? new PlantingRecord(new DefinitionId(PlantedGood), PlantedYieldShare) : null,
        Exposure = Height > 0f ? new ExposureRecord(Height, IsMetal, IsGrounded) : null,
        Charging = Charging?.ToRecord(),
        Care = Care?.ToRecord(),
        KnowHow = KnowHow?.ToRecord(),
        Watch = Watch?.ToRecord(),
        Study = KnowledgePerMinute > 0f || Tests.Length > 0
            ? new StudyRecord(KnowledgePerMinute) { Greater = GreatStudy?.ToRecord(), Tests = [.. System.Array.ConvertAll(Tests, test => test.ToRecord())] }
            : null,
        Sky = Sky?.ToRecord(),
        Archive = ArchiveKnowledge > 0 ? new ArchiveRecord(ArchiveKnowledge) : null,
        Expedition = Expedition?.ToRecord(),
        NeedsHighGround = NeedsHighGround,
        Gate = Gate?.ToRecord(),
    };
}
