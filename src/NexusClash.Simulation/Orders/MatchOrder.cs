using System;
using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Offers;
using NexusClash.Simulation.Roads;

namespace NexusClash.Simulation.Orders;

/// <summary>
/// One order a Side gives, by entity ids so it can be applied again to the same match played anew
/// (a Replay, ADR 0009). <see cref="Target"/> is the station, site, factory or attack target
/// (<see cref="EntityId.None"/> for none); <see cref="Definition"/> is the building or Unit
/// definition a PlaceBuilding, SetStake, EnqueueUnit or Retrain order names, what a Choose order takes, the recipe a SwitchRecipe order names, or the Good a trade, a NameGood, a LookIntoNews, a Carry or a DebugAddGoods order is about, the card a ChooseBuilding order is for, by its stable id; <see cref="Placement"/>
/// is the Build grid cells and quarter turn a PlaceBuilding, SetStake or MoveBuilding order names; <see cref="Value"/> is
/// the waiting index, the on/off flag, the amount traded, the price of a building, the Side and the holder of a Share, who gets how much, the building a Carry order fetches from, the size of trays, where a road ends and its kind, or the ability slot and choice, by <see cref="Kind"/>. An order for Units given with Shift
/// carries <see cref="QueuedFlag"/> in <see cref="Value"/>: it joins each Unit's Order queue instead
/// of replacing its current Order.
/// </summary>
public sealed partial record MatchOrder(
    MatchOrderKind Kind,
    SideId Side,
    IReadOnlyList<EntityId> Units,
    EntityId Target = default,
    Vector3 Point = default,
    float Spacing = 0f,
    float StoppingDistance = 0f,
    int Value = 0,
    DefinitionId? Definition = null,
    BuildPlacement Placement = default)
{
    /// <summary>The <see cref="Value"/> bit of an order for Units that joins their Order queues.</summary>
    public const int QueuedFlag = 1 << 30;

    /// <summary>The <see cref="Value"/> bit of a Clear order for painted ground, which comes with a <see cref="Stroke"/>. No Order from before there were any has it.</summary>
    public const int StrokeFlag = 1 << 29;

    /// <summary>The highest number a choice of an ability can have.</summary>
    public const int MaxChoice = byte.MaxValue;

    private const int ChoiceShift = 8;
    private const int HolderShift = 8;
    private const int StoryAmountShift = 16;

    /// <summary>Bits for one coordinate of a cell: no Map is 4096 cells wide.</summary>
    private const int RoadCellBits = 12;
    private const int RoadCellMask = (1 << RoadCellBits) - 1;

    /// <summary>The price an Order of a kind that <see cref="MatchOrderKinds.HasPrice"/> names; 0 for any other.</summary>
    public Credits Price { get; init; }

    /// <summary>What a MakeOffer order offers; null for any other.</summary>
    public OfferTerms? Offer { get; init; }

    /// <summary>The ground a Clear order with <see cref="StrokeFlag"/> is for; null for any other.</summary>
    public ClearStroke? Stroke { get; init; }

    /// <summary>True for a Clear order for painted ground.</summary>
    public bool HasStroke => Kind == MatchOrderKind.Clear && (Value & StrokeFlag) != 0;

    /// <summary>The Side a MuteOffers order is about, and whether it is muted from now on.</summary>
    public SideId OffersFrom => (SideId)(Value & ((1 << HolderShift) - 1));
    public bool IsMuting => Value >> HolderShift != 0;

    /// <summary>Whose ear a TellEar order is about, and what it is to say.</summary>
    public SideId EarOwner => (SideId)(Value & ((1 << HolderShift) - 1));
    public Statecraft.EarStory Story => new((Statecraft.EarStoryKind)((Value >> HolderShift) & byte.MaxValue), Definition, Value >> StoryAmountShift);

    /// <summary>The Side that the law of a CallAssembly order is against; null for none.</summary>
    public SideId? Named => Value > 0 ? (SideId)(Value - 1) : null;

    /// <summary>The ground a Clear order without a Target is for: Point is its middle, Spacing and StoppingDistance are half its width and depth, and Value is its turn, or it is its <see cref="Stroke"/>.</summary>
    public ClearArea Area => HasStroke && Stroke != null ? ClearArea.Of(Stroke)
        : new(Point, SimMath.Abs(Spacing), SimMath.Abs(StoppingDistance), (Value & ~(QueuedFlag | StrokeFlag)) % ClearArea.FullTurn);

    /// <summary>The building a Carry order fetches from; none for the nearest that has something.</summary>
    public EntityId CarryFrom => new(Value & ~QueuedFlag);

    /// <summary>True for an order that joins its Units' Order queues.</summary>
    public bool IsQueued => (Value & QueuedFlag) != 0;

    /// <summary>The cell where the road of a PlaceRoad or TearUpRoad order ends; it starts at its <see cref="Placement"/>.</summary>
    public (int X, int Z) RoadEnd => (Value & RoadCellMask, (Value >> RoadCellBits) & RoadCellMask);

    /// <summary>True when that road goes along X first and then along Z; else the other way round.</summary>
    public bool RoadGoesAlongXFirst => ((Value >> (2 * RoadCellBits)) & 1) != 0;

    /// <summary>The kind of road a PlaceRoad order lays.</summary>
    public RoadKind Road => (RoadKind)((Value >> ((2 * RoadCellBits) + 1)) & 7);

    /// <summary>The way that goes first over the crossing of a SetRightOfWay order; none takes the sign down.</summary>
    public RoadSides RightOfWay => Value switch
    {
        1 => RoadSides.North | RoadSides.South,
        2 => RoadSides.East | RoadSides.West,
        _ => RoadSides.None,
    };

    /// <summary>The slot of the ability a CastAbility order uses.</summary>
    public AbilitySlot Slot => (AbilitySlot)(Value & ((1 << ChoiceShift) - 1));

    /// <summary>The number of the choice a CastAbility order comes with, from 1; 0 for none.</summary>
    public int Choice => Value >> ChoiceShift;

    /// <summary>The Side a BuyShare or SellShare order is about a Share of.</summary>
    public SideId ShareOf => (SideId)(Value & ((1 << HolderShift) - 1));

    /// <summary>Who a BuyShare order takes the Share from; null for the open pile.</summary>
    public SideId? ShareHolder => Value >> HolderShift is > 0 and int holder ? (SideId)(holder - 1) : null;

    /// <summary>The tick of the news a LookIntoNews order is about.</summary>
    public long NewsTick => Value >> HolderShift;

    /// <summary>What that news is about.</summary>
    public CardTarget NewsSubject => new(Side: (Value & ((1 << HolderShift) - 1)) is > 0 and int about ? (SideId)(about - 1) : null, Good: Definition);

    /// <summary>The partner a SendGoods or SendCredits order is for, or the rival an OfferLicence order is for.</summary>
    public SideId Receiver => (SideId)(Value & ((1 << HolderShift) - 1));

    /// <summary>How many of its Good a SendGoods order sends.</summary>
    public int SentAmount => Value >> HolderShift;

    /// <summary>An order for <paramref name="units"/> of <paramref name="side"/> on <paramref name="target"/> (none by default).</summary>
    public static MatchOrder ForUnits(MatchOrderKind kind, SideId side, IReadOnlyList<EntityId> units, EntityId target = default) =>
        new(kind, side, units, target);

    /// <summary>A Move or Attack-move of <paramref name="units"/> to <paramref name="point"/>.</summary>
    public static MatchOrder GroupMove(
        MatchOrderKind kind, SideId side, IReadOnlyList<EntityId> units, Vector3 point, float spacing, float stoppingDistance) =>
        new(kind, side, units, EntityId.None, point, spacing, stoppingDistance);

    /// <summary>The Auto-rearm toggle for <paramref name="units"/>: <see cref="Value"/> is 1 for on, 0 for off.</summary>
    public static MatchOrder SetAutoRearm(SideId side, IReadOnlyList<EntityId> units, bool enabled) =>
        new(MatchOrderKind.SetAutoRearm, side, units, Value: enabled ? 1 : 0);

    /// <summary><paramref name="units"/> go to <paramref name="building"/> and become Units of definition <paramref name="to"/> there.</summary>
    public static MatchOrder Retrain(SideId side, IReadOnlyList<EntityId> units, EntityId building, DefinitionId to) =>
        new(MatchOrderKind.Retrain, side, units, building, Definition: to);

    /// <summary><paramref name="units"/> come out of <paramref name="building"/>, which they crew; everyone inside when it names none.</summary>
    public static MatchOrder ReleaseCrew(SideId side, EntityId building, IReadOnlyList<EntityId> units) =>
        new(MatchOrderKind.ReleaseCrew, side, units, building);

    /// <summary><paramref name="hero"/> uses its ability in <paramref name="slot"/> on what that takes: a point, a target or nothing, and its choice when it offers any.</summary>
    /// <param name="choice">The number of the choice, from 1; 0 for none.</param>
    public static MatchOrder CastAbility(SideId side, EntityId hero, AbilitySlot slot, Vector3 point = default, EntityId target = default, int choice = 0)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(choice);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(choice, MaxChoice);
        return new(MatchOrderKind.CastAbility, side, [hero], target, point, Value: (int)slot | (choice << ChoiceShift));
    }

    /// <summary>A Construction site of building definition <paramref name="building"/> at <paramref name="placement"/> on the Build grid.</summary>
    public static MatchOrder PlaceBuilding(SideId side, DefinitionId building, BuildPlacement placement) =>
        new(MatchOrderKind.PlaceBuilding, side, Array.Empty<EntityId>(), Definition: building, Placement: placement);

    /// <summary>The nearest of <paramref name="units"/> that can build stakes <paramref name="placement"/> for building definition <paramref name="building"/>.</summary>
    public static MatchOrder SetStake(SideId side, IReadOnlyList<EntityId> units, DefinitionId building, BuildPlacement placement) =>
        new(MatchOrderKind.SetStake, side, units, Definition: building, Placement: placement);

    /// <summary><paramref name="side"/> raises its next Charter.</summary>
    public static MatchOrder RaiseCharter(SideId side) => new(MatchOrderKind.RaiseCharter, side, Array.Empty<EntityId>());

    /// <summary><paramref name="side"/> offers its <paramref name="building"/> for <paramref name="price"/> Credits; 0 takes it off sale.</summary>
    public static MatchOrder OfferBuilding(SideId side, EntityId building, int price) => ForBuilding(MatchOrderKind.OfferBuilding, side, building, price);

    /// <summary><paramref name="side"/> buys <paramref name="building"/> for the <paramref name="price"/> it is offered at.</summary>
    public static MatchOrder BuyBuilding(SideId side, EntityId building, int price) => ForBuilding(MatchOrderKind.BuyBuilding, side, building, price);

    /// <summary>A line of <paramref name="side"/> that brings <paramref name="good"/> from its building <paramref name="from"/> to <paramref name="to"/>.</summary>
    public static MatchOrder DrawLine(SideId side, EntityId from, EntityId to, DefinitionId good) =>
        new(MatchOrderKind.DrawLine, side, [], from, Value: to.Value, Definition: good);

    /// <summary>The Carts of <paramref name="line"/> bring <paramref name="good"/> back, or nothing.</summary>
    public static MatchOrder SetLineReturn(SideId side, EntityId line, DefinitionId? good) =>
        new(MatchOrderKind.SetLineReturn, side, [], line, Definition: good);

    /// <summary>The Carts of <paramref name="line"/> bring <paramref name="good"/> there from now on.</summary>
    public static MatchOrder SetLineGood(SideId side, EntityId line, DefinitionId good) =>
        new(MatchOrderKind.SetLineGood, side, [], line, Definition: good);

    /// <summary>The HQ or Depot <paramref name="depot"/> keeps <paramref name="amount"/> of <paramref name="good"/>.</summary>
    public static MatchOrder SetKeep(SideId side, EntityId depot, DefinitionId good, int amount) =>
        new(MatchOrderKind.SetKeep, side, [], depot, Value: amount, Definition: good);

    /// <summary>A sign at the crossing at <paramref name="cell"/> that lets those along X go first, or those along Z; for null it comes down.</summary>
    public static MatchOrder SetRightOfWay(SideId side, BuildPlacement cell, bool? alongX) =>
        new(MatchOrderKind.SetRightOfWay, side, [], Value: alongX switch { null => 0, false => 1, true => 2 }, Placement: cell);

    /// <summary>An order of <paramref name="kind"/> on building <paramref name="building"/>.</summary>
    public static MatchOrder ForBuilding(MatchOrderKind kind, SideId side, EntityId building, int value = 0) =>
        new(kind, side, Array.Empty<EntityId>(), building, Value: value);

    /// <summary>Turns the Crank of <paramref name="side"/>'s <paramref name="building"/> on or off: <see cref="Value"/> is 1 for on, 0 for off.</summary>
    public static MatchOrder SetCranked(SideId side, EntityId building, bool cranked) =>
        ForBuilding(MatchOrderKind.SetCranked, side, building, cranked ? 1 : 0);

    /// <summary>Has <paramref name="side"/>'s <paramref name="building"/> pay for its arrivals by itself or not: <see cref="Value"/> is 1 for on, 0 for off.</summary>
    public static MatchOrder SetPaidArrivals(SideId side, EntityId building, bool pays) =>
        ForBuilding(MatchOrderKind.SetPaidArrivals, side, building, pays ? 1 : 0);

    /// <summary><paramref name="side"/> takes <paramref name="choice"/>, one of those its Rule state offers.</summary>
    public static MatchOrder Choose(SideId side, DefinitionId choice) =>
        new(MatchOrderKind.Choose, side, Array.Empty<EntityId>(), Definition: choice);

    /// <summary><paramref name="side"/> buys <paramref name="amount"/> of <paramref name="good"/> at the Exchange, for no more than <paramref name="most"/> in all; 0 for whatever they cost.</summary>
    public static MatchOrder BuyGood(SideId side, DefinitionId good, int amount, Credits most = default) =>
        new(MatchOrderKind.BuyGood, side, Array.Empty<EntityId>(), Value: amount, Definition: good) { Price = most };

    /// <summary><paramref name="side"/> sells <paramref name="amount"/> of <paramref name="good"/> at the Exchange, for no less than <paramref name="least"/> in all.</summary>
    public static MatchOrder SellGood(SideId side, DefinitionId good, int amount, Credits least = default) =>
        new(MatchOrderKind.SellGood, side, Array.Empty<EntityId>(), Value: amount, Definition: good) { Price = least };

    /// <summary><paramref name="side"/> keeps <paramref name="keep"/> of <paramref name="good"/> and sells the rest while its price is above <paramref name="above"/>.</summary>
    public static MatchOrder SetSellLine(SideId side, DefinitionId good, int keep, Credits above) =>
        new(MatchOrderKind.SetSellLine, side, Array.Empty<EntityId>(), Value: keep, Definition: good) { Price = above };

    /// <summary><paramref name="side"/> buys <paramref name="good"/> until it has <paramref name="upTo"/>, while its price is below <paramref name="below"/>.</summary>
    public static MatchOrder SetBuyLine(SideId side, DefinitionId good, int upTo, Credits below) =>
        new(MatchOrderKind.SetBuyLine, side, Array.Empty<EntityId>(), Value: upTo, Definition: good) { Price = below };

    /// <summary><paramref name="side"/> signs <paramref name="contract"/> on the board.</summary>
    public static MatchOrder SignContract(SideId side, EntityId contract) => ForBuilding(MatchOrderKind.SignContract, side, contract);

    /// <summary><paramref name="side"/> borrows <paramref name="good"/> from the Exchange.</summary>
    public static MatchOrder BorrowGood(SideId side, DefinitionId good) => new(MatchOrderKind.BorrowGood, side, [], Definition: good);

    /// <summary><paramref name="side"/> brings back what it borrowed.</summary>
    public static MatchOrder ReturnLoan(SideId side) => new(MatchOrderKind.ReturnLoan, side, []);

    /// <summary><paramref name="side"/> reads the automatic lines of <paramref name="rival"/>.</summary>
    public static MatchOrder WatchRival(SideId side, SideId rival) => new(MatchOrderKind.WatchRival, side, [], Value: (int)rival);

    /// <summary><paramref name="units"/> go to <paramref name="place"/>, such as an announced Trader, and wait their turn.</summary>
    public static MatchOrder JoinRace(SideId side, IReadOnlyList<EntityId> units, EntityId place) => ForUnits(MatchOrderKind.JoinRace, side, units, place);

    /// <summary><paramref name="side"/> hands over what its contract asks for.</summary>
    public static MatchOrder DeliverContract(SideId side) => new(MatchOrderKind.DeliverContract, side, Array.Empty<EntityId>());

    /// <summary><paramref name="side"/> buys a Share of <paramref name="of"/> from <paramref name="holder"/>, null for an open one, at the price of then if that is at <paramref name="most"/> this.</summary>
    public static MatchOrder BuyShare(SideId side, SideId of, SideId? holder, Credits most) =>
        new(MatchOrderKind.BuyShare, side, Array.Empty<EntityId>(), Value: (int)of | (((int?)holder + 1 ?? 0) << HolderShift)) { Price = most };

    /// <summary><paramref name="side"/> sends <paramref name="amount"/> of <paramref name="good"/> to its partner <paramref name="to"/>.</summary>
    public static MatchOrder SendGoods(SideId side, SideId to, DefinitionId good, int amount) =>
        new(MatchOrderKind.SendGoods, side, Array.Empty<EntityId>(), Value: (int)to | (amount << HolderShift), Definition: good);

    /// <summary><paramref name="side"/> sends <paramref name="amount"/> to its partner <paramref name="to"/>, which gets it less the fee.</summary>
    public static MatchOrder SendCredits(SideId side, SideId to, Credits amount) =>
        new(MatchOrderKind.SendCredits, side, Array.Empty<EntityId>(), Value: (int)to) { Price = amount };

    /// <summary><paramref name="side"/> puts a Share of <paramref name="of"/> back on the open pile, at the price of then if that is at <paramref name="least"/> this.</summary>
    public static MatchOrder SellShare(SideId side, SideId of, Credits least) =>
        new(MatchOrderKind.SellShare, side, Array.Empty<EntityId>(), Value: (int)of) { Price = least };

    /// <summary><paramref name="side"/> buys what lies on the stall of the Back Market as <paramref name="offer"/>.</summary>
    public static MatchOrder BuyScheme(SideId side, EntityId offer) => ForBuilding(MatchOrderKind.BuyScheme, side, offer);

    /// <summary><paramref name="side"/> plays <paramref name="scheme"/>, which it holds, on <paramref name="building"/>, which may be a Construction site or a stake too.</summary>
    public static MatchOrder PlayScheme(SideId side, DefinitionId scheme, EntityId building) =>
        new(MatchOrderKind.PlayScheme, side, Array.Empty<EntityId>(), building, Definition: scheme);

    /// <summary><paramref name="side"/> uses up <paramref name="scheme"/> on the Good that is number <paramref name="good"/> on the Market, in its order.</summary>
    public static MatchOrder PlaySchemeOnGood(SideId side, DefinitionId scheme, int good) =>
        new(MatchOrderKind.PlayScheme, side, Array.Empty<EntityId>(), Value: good, Definition: scheme);

    /// <summary><paramref name="side"/> uses up <paramref name="scheme"/> on <paramref name="target"/>, a rival or itself.</summary>
    public static MatchOrder PlaySchemeOnSide(SideId side, DefinitionId scheme, SideId target) =>
        new(MatchOrderKind.PlayScheme, side, Array.Empty<EntityId>(), Value: (int)target, Definition: scheme);

    /// <summary><paramref name="side"/> uses up <paramref name="scheme"/> on <paramref name="ground"/>, a place on the Map.</summary>
    public static MatchOrder PlaySchemeOnGround(SideId side, DefinitionId scheme, Vector3 ground) =>
        new(MatchOrderKind.PlayScheme, side, Array.Empty<EntityId>(), Point: ground, Definition: scheme);

    /// <summary><paramref name="side"/> looks into the news of tick <paramref name="tick"/> about <paramref name="subject"/>, a Good or a Side (<see cref="TickerEntry.Subject"/>).</summary>
    public static MatchOrder LookIntoNews(SideId side, long tick, CardTarget subject) =>
        new(MatchOrderKind.LookIntoNews, side, Array.Empty<EntityId>(), Value: ((int)tick << HolderShift) | (subject.Side is SideId about ? (int)about + 1 : 0), Definition: subject.Good);

    /// <summary><paramref name="side"/> opens its Stockpile to everybody to end what a Scheme makes them believe.</summary>
    public static MatchOrder OpenBooks(SideId side) => new(MatchOrderKind.OpenBooks, side, Array.Empty<EntityId>());

    /// <summary><paramref name="side"/> pays to read how strong the coming shock will be.</summary>
    public static MatchOrder ReadForecast(SideId side) => new(MatchOrderKind.ReadForecast, side, Array.Empty<EntityId>());

    /// <summary><paramref name="side"/> covers its <paramref name="building"/> against a shock and pays in <paramref name="good"/>.</summary>
    public static MatchOrder CoverBuilding(SideId side, EntityId building, DefinitionId good) =>
        new(MatchOrderKind.CoverBuilding, side, Array.Empty<EntityId>(), building, Definition: good);

    /// <summary><paramref name="side"/> looks into <paramref name="tell"/>, the Tell of a Scheme that hit it.</summary>
    public static MatchOrder ExposeScheme(SideId side, EntityId tell) => ForBuilding(MatchOrderKind.ExposeScheme, side, tell);

    /// <summary><paramref name="side"/> pays to end what a Scheme does to its <paramref name="building"/>.</summary>
    public static MatchOrder BuyOffScheme(SideId side, EntityId building) => ForBuilding(MatchOrderKind.BuyOffScheme, side, building);

    /// <summary><paramref name="side"/> bids <paramref name="amount"/> in <paramref name="auction"/>.</summary>
    public static MatchOrder Bid(SideId side, EntityId auction, Credits amount) => ForBuilding(MatchOrderKind.Bid, side, auction) with { Price = amount };

    /// <summary><paramref name="side"/> offers <paramref name="rival"/> a licence for its <paramref name="patent"/>, for <paramref name="each"/> every time.</summary>
    public static MatchOrder OfferLicence(SideId side, DefinitionId patent, SideId rival, Credits each) =>
        new(MatchOrderKind.OfferLicence, side, Array.Empty<EntityId>(), Value: (int)rival, Definition: patent) { Price = each };

    /// <summary><paramref name="side"/> takes the licence for <paramref name="patent"/> it was offered for <paramref name="each"/> every time.</summary>
    public static MatchOrder TakeLicence(SideId side, DefinitionId patent, Credits each) =>
        new(MatchOrderKind.TakeLicence, side, Array.Empty<EntityId>(), Definition: patent) { Price = each };

    /// <summary><paramref name="side"/> ends the licence for <paramref name="patent"/> it gave or has, or the offer of one.</summary>
    public static MatchOrder EndLicence(SideId side, DefinitionId patent) =>
        new(MatchOrderKind.EndLicence, side, Array.Empty<EntityId>(), Definition: patent);

    /// <summary><paramref name="side"/> folds its <paramref name="building"/> and moves it to <paramref name="placement"/>.</summary>
    public static MatchOrder MoveBuilding(SideId side, EntityId building, BuildPlacement placement) =>
        new(MatchOrderKind.MoveBuilding, side, Array.Empty<EntityId>(), building, Placement: placement);

    /// <summary><paramref name="side"/> names <paramref name="good"/> for its card <paramref name="card"/>.</summary>
    public static MatchOrder NameGood(SideId side, EntityId card, DefinitionId good) =>
        new(MatchOrderKind.NameGood, side, Array.Empty<EntityId>(), card, Definition: good);

    /// <summary><paramref name="side"/> has the building <paramref name="building"/> run by <paramref name="card"/>, or no longer.</summary>
    public static MatchOrder ChooseBuilding(SideId side, DefinitionId card, EntityId building, bool isChosen) =>
        new(MatchOrderKind.ChooseBuilding, side, Array.Empty<EntityId>(), building, Value: isChosen ? 1 : 0, Definition: card);

    public static MatchOrder ClearSellLine(SideId side, DefinitionId good) =>
        new(MatchOrderKind.ClearSellLine, side, Array.Empty<EntityId>(), Definition: good);

    public static MatchOrder ClearBuyLine(SideId side, DefinitionId good) =>
        new(MatchOrderKind.ClearBuyLine, side, Array.Empty<EntityId>(), Definition: good);

    /// <summary><paramref name="side"/> offers that <paramref name="good"/> goes over the fence from <paramref name="maker"/> to <paramref name="user"/>, or says yes to that.</summary>
    public static MatchOrder AgreeFence(SideId side, EntityId maker, EntityId user, DefinitionId good) =>
        new(MatchOrderKind.AgreeFence, side, Array.Empty<EntityId>(), maker, Value: user.Value, Definition: good);

    /// <summary><paramref name="side"/> ends the trade of <paramref name="good"/> from <paramref name="maker"/> to <paramref name="user"/>, or the offer of it.</summary>
    public static MatchOrder EndFence(SideId side, EntityId maker, EntityId user, DefinitionId good) =>
        new(MatchOrderKind.EndFence, side, Array.Empty<EntityId>(), maker, Value: user.Value, Definition: good);

    /// <summary><paramref name="side"/> makes its <paramref name="building"/> Bigger.</summary>
    public static MatchOrder MakeBigger(SideId side, EntityId building) => ForBuilding(MatchOrderKind.MakeBigger, side, building);

    /// <summary><paramref name="side"/> pays to have <paramref name="building"/> made Cleaner.</summary>
    public static MatchOrder MakeCleaner(SideId side, EntityId building) => ForBuilding(MatchOrderKind.MakeCleaner, side, building);

    /// <summary>The crew of <paramref name="building"/> works a long shift from now on, or no longer.</summary>
    public static MatchOrder SetLongShift(SideId side, EntityId building, bool isLong) => ForBuilding(MatchOrderKind.SetLongShift, side, building, isLong ? 1 : 0);

    /// <summary><paramref name="building"/> gets Tools and works with them from now on, or no longer.</summary>
    public static MatchOrder SetTools(SideId side, EntityId building, bool usesTools) => ForBuilding(MatchOrderKind.SetTools, side, building, usesTools ? 1 : 0);

    /// <summary>Unit definition <paramref name="unit"/> joins Production building <paramref name="factory"/>'s queue.</summary>
    public static MatchOrder EnqueueUnit(SideId side, EntityId factory, DefinitionId unit) =>
        new(MatchOrderKind.EnqueueUnit, side, Array.Empty<EntityId>(), factory, Definition: unit);

    /// <summary>Automatic factory <paramref name="factory"/> gets ready for its recipe <paramref name="recipe"/>.</summary>
    public static MatchOrder SwitchRecipe(SideId side, EntityId factory, DefinitionId recipe) =>
        new(MatchOrderKind.SwitchRecipe, side, Array.Empty<EntityId>(), factory, Definition: recipe);

    /// <summary><paramref name="units"/> bring <paramref name="good"/>, or whatever is needed there when null, from <paramref name="from"/>, or the nearest place that has some when none, to <paramref name="to"/>.</summary>
    public static MatchOrder Carry(SideId side, IReadOnlyList<EntityId> units, EntityId to, EntityId from = default, DefinitionId? good = null) =>
        new(MatchOrderKind.Carry, side, units, to, Value: from.Value, Definition: good);

    /// <summary><paramref name="side"/>'s <paramref name="building"/> keeps trays of <paramref name="size"/>.</summary>
    public static MatchOrder SetTraySize(SideId side, EntityId building, TraySize size) => ForBuilding(MatchOrderKind.SetTraySize, side, building, (int)size);

    /// <summary><paramref name="count"/> Workers haul for <paramref name="side"/>'s HQ or Depot <paramref name="depot"/>.</summary>
    public static MatchOrder SetHaulers(SideId side, EntityId depot, int count) => ForBuilding(MatchOrderKind.SetHaulers, side, depot, count);

    /// <summary><paramref name="side"/>'s Depot <paramref name="depot"/> is at the front from now on, or no longer is.</summary>
    public static MatchOrder SetFront(SideId side, EntityId depot, bool isFront) => ForBuilding(MatchOrderKind.SetFront, side, depot, isFront ? 1 : 0);

    /// <summary><paramref name="side"/>'s <paramref name="building"/> gets First call, or loses it.</summary>
    public static MatchOrder SetFirstCall(SideId side, EntityId building, bool has) => ForBuilding(MatchOrderKind.SetFirstCall, side, building, has ? 1 : 0);

    /// <summary><paramref name="side"/>'s <paramref name="building"/> gets its power on <paramref name="circuit"/> from now on.</summary>
    public static MatchOrder SetCircuit(SideId side, EntityId building, Power.PowerCircuit circuit) => ForBuilding(MatchOrderKind.SetCircuit, side, building, (int)circuit);

    /// <summary><paramref name="side"/> draws a road of <paramref name="kind"/> from one cell to another, with one turn; <paramref name="units"/> go and lay it, if any.</summary>
    public static MatchOrder PlaceRoad(SideId side, RoadKind kind, (int X, int Z) from, (int X, int Z) to, bool alongXFirst = true, IReadOnlyList<EntityId>? units = null) =>
        ForRoad(MatchOrderKind.PlaceRoad, side, kind, from, to, alongXFirst, units);

    /// <summary><paramref name="side"/> tears up the roads from one cell to another and takes back what it planned there; <paramref name="units"/> go and do it, if any.</summary>
    public static MatchOrder TearUpRoad(SideId side, (int X, int Z) from, (int X, int Z) to, bool alongXFirst = true, IReadOnlyList<EntityId>? units = null) =>
        ForRoad(MatchOrderKind.TearUpRoad, side, RoadKind.None, from, to, alongXFirst, units);

    /// <summary><paramref name="units"/> lay and tear up what is planned near cell <paramref name="near"/>.</summary>
    public static MatchOrder WorkOnRoads(SideId side, IReadOnlyList<EntityId> units, (int X, int Z) near) =>
        new(MatchOrderKind.WorkOnRoads, side, units, Placement: new BuildPlacement(near.X, near.Z));

    /// <summary><paramref name="units"/> clear every piece of a fill that their Side finds in <paramref name="area"/>.</summary>
    public static MatchOrder Clear(SideId side, IReadOnlyList<EntityId> units, ClearArea area) => area.Stroke != null
        ? new(MatchOrderKind.Clear, side, units, Value: StrokeFlag) { Stroke = area.Stroke }
        : new(MatchOrderKind.Clear, side, units, Point: area.Center, Spacing: area.HalfWidth, StoppingDistance: area.HalfDepth, Value: ((area.Turn % ClearArea.FullTurn) + ClearArea.FullTurn) % ClearArea.FullTurn);

    private static MatchOrder ForRoad(MatchOrderKind order, SideId side, RoadKind kind, (int X, int Z) from, (int X, int Z) to, bool alongXFirst, IReadOnlyList<EntityId>? units) =>
        new(order, side, units ?? Array.Empty<EntityId>(), Placement: new BuildPlacement(from.X, from.Z), Value:
            (to.X & RoadCellMask) | ((to.Z & RoadCellMask) << RoadCellBits) | ((alongXFirst ? 1 : 0) << (2 * RoadCellBits)) | ((int)kind << ((2 * RoadCellBits) + 1)));

    /// <summary>Puts a row for <paramref name="comfort"/> on the shelf of <paramref name="commons"/>, or takes it off.</summary>
    public static MatchOrder SetShelf(SideId side, EntityId commons, DefinitionId comfort, bool isOn) =>
        ForBuilding(MatchOrderKind.SetShelf, side, commons, isOn ? 1 : 0) with { Definition = comfort };

    /// <summary>Hides the shelf of <paramref name="commons"/> from rivals behind a locked door, or shows it again.</summary>
    public static MatchOrder LockCommons(SideId side, EntityId commons, bool isLocked) => ForBuilding(MatchOrderKind.LockCommons, side, commons, isLocked ? 1 : 0);

    /// <summary>Has what those who walked out ask for brought to the HQ, or takes that back.</summary>
    public static MatchOrder AnswerWish(SideId side, bool isGranted) => new(MatchOrderKind.AnswerWish, side, Array.Empty<EntityId>()) { Value = isGranted ? 1 : 0 };

    /// <summary><paramref name="side"/> has the Goods to make <paramref name="home"/> a <paramref name="kind"/> brought there.</summary>
    public static MatchOrder UpgradeHome(SideId side, EntityId home, Buildings.UpgradeKind kind) => ForBuilding(MatchOrderKind.UpgradeHome, side, home, (int)kind);

    /// <summary><paramref name="side"/> calls the upgrade of <paramref name="home"/> off while its Goods are still being brought.</summary>
    public static MatchOrder CancelHomeUpgrade(SideId side, EntityId home) => ForBuilding(MatchOrderKind.CancelHomeUpgrade, side, home);

    /// <summary><paramref name="side"/> puts the Bill of its next Tier on its main <paramref name="hq"/>.</summary>
    public static MatchOrder StartUpgrade(SideId side, EntityId hq) => ForBuilding(MatchOrderKind.StartUpgrade, side, hq);

    /// <summary><paramref name="side"/> takes the Bill off its main <paramref name="hq"/> again.</summary>
    public static MatchOrder CancelUpgrade(SideId side, EntityId hq) => ForBuilding(MatchOrderKind.CancelUpgrade, side, hq);

    /// <summary><paramref name="side"/> pays line <paramref name="line"/> of the next Bill of its main <paramref name="hq"/> with <paramref name="good"/>.</summary>
    public static MatchOrder ChooseBillLine(SideId side, EntityId hq, int line, DefinitionId good) =>
        new(MatchOrderKind.ChooseBillLine, side, Array.Empty<EntityId>(), hq, Definition: good, Value: line);

    /// <summary><paramref name="side"/> rings its bell, or sounds the all-clear.</summary>
    public static MatchOrder Bell(SideId side, bool rings) => new(rings ? MatchOrderKind.RingBell : MatchOrderKind.SoundAllClear, side, Array.Empty<EntityId>());

    /// <summary><paramref name="side"/> switches all its power on or off.</summary>
    public static MatchOrder SwitchPower(SideId side, bool on) => new(MatchOrderKind.SwitchPower, side, Array.Empty<EntityId>(), Value: on ? 1 : 0);

    /// <summary><paramref name="side"/> makes an offer to another.</summary>
    public static MatchOrder MakeOffer(SideId side, OfferTerms offer) => new(MatchOrderKind.MakeOffer, side, Array.Empty<EntityId>()) { Offer = offer };

    /// <summary><paramref name="side"/> says yes or no to <paramref name="offer"/>.</summary>
    public static MatchOrder AnswerOffer(SideId side, EntityId offer, bool isYes) => ForBuilding(isYes ? MatchOrderKind.AcceptOffer : MatchOrderKind.RefuseOffer, side, offer);

    /// <summary><paramref name="side"/> takes back its <paramref name="offer"/>.</summary>
    public static MatchOrder WithdrawOffer(SideId side, EntityId offer) => ForBuilding(MatchOrderKind.WithdrawOffer, side, offer);

    /// <summary><paramref name="side"/> calls <paramref name="deal"/>, or a lodging, off.</summary>
    public static MatchOrder EndDeal(SideId side, EntityId deal) => ForBuilding(MatchOrderKind.EndDeal, side, deal);

    /// <summary><paramref name="side"/> takes no offers from <paramref name="other"/> any more, or does again.</summary>
    public static MatchOrder MuteOffers(SideId side, SideId other, bool isMuted) =>
        new(MatchOrderKind.MuteOffers, side, Array.Empty<EntityId>(), Value: (int)other | (isMuted ? 1 << HolderShift : 0));

    /// <summary><paramref name="units"/> go into <paramref name="building"/> until the Storm is over.</summary>
    public static MatchOrder TakeShelter(SideId side, IReadOnlyList<EntityId> units, EntityId building) => new(MatchOrderKind.TakeShelter, side, units, building);

    /// <summary>In <paramref name="building"/> the remedy goes to Workers first, or to fighters.</summary>
    public static MatchOrder TreatFirst(SideId side, EntityId building, bool workers) =>
        new(MatchOrderKind.SetTreatFirst, side, Array.Empty<EntityId>(), building, Value: workers ? 1 : 0);

    /// <summary>The lamp of <paramref name="tower"/> is lit from now on, or put out.</summary>
    public static MatchOrder LightLamp(SideId side, EntityId tower, bool lit) => ForBuilding(MatchOrderKind.LightLamp, side, tower, lit ? 1 : 0);

    /// <summary>Road Gate <paramref name="gate"/> stays open for everybody, or is shut for enemies while somebody is in it.</summary>
    public static MatchOrder HoldGate(SideId side, EntityId gate, bool open) => ForBuilding(MatchOrderKind.HoldGate, side, gate, open ? 1 : 0);

    /// <summary><paramref name="building"/> studies <paramref name="technology"/> from now on.</summary>
    public static MatchOrder Study(SideId side, EntityId building, DefinitionId technology) =>
        new(MatchOrderKind.Study, side, Array.Empty<EntityId>(), building, Definition: technology);

    /// <summary><paramref name="technology"/> comes last in the queue of <paramref name="side"/>.</summary>
    public static MatchOrder QueueStudy(SideId side, DefinitionId technology) => new(MatchOrderKind.QueueStudy, side, Array.Empty<EntityId>(), Definition: technology);

    /// <summary><paramref name="technology"/> leaves the queue of <paramref name="side"/>.</summary>
    public static MatchOrder UnqueueStudy(SideId side, DefinitionId technology) => new(MatchOrderKind.UnqueueStudy, side, Array.Empty<EntityId>(), Definition: technology);

    /// <summary><paramref name="technology"/> goes to <paramref name="place"/> in the queue of <paramref name="side"/>, 0 for the front.</summary>
    public static MatchOrder MoveStudy(SideId side, DefinitionId technology, int place) =>
        new(MatchOrderKind.MoveStudy, side, Array.Empty<EntityId>(), Value: place, Definition: technology);

    /// <summary><paramref name="building"/> stops with what it studies.</summary>
    public static MatchOrder StopStudy(SideId side, EntityId building) => ForBuilding(MatchOrderKind.StopStudy, side, building);

    /// <summary><paramref name="side"/> pays for an ear in <paramref name="building"/> of a rival.</summary>
    public static MatchOrder BuyEar(SideId side, EntityId building) => ForBuilding(MatchOrderKind.BuyEar, side, building);

    /// <summary><paramref name="side"/> pays no longer for its ear in <paramref name="building"/>.</summary>
    public static MatchOrder EndEar(SideId side, EntityId building) => ForBuilding(MatchOrderKind.EndEar, side, building);

    /// <summary><paramref name="side"/> has its own <paramref name="building"/> looked through for ears.</summary>
    public static MatchOrder SearchForEars(SideId side, EntityId building) => ForBuilding(MatchOrderKind.SearchForEars, side, building);

    /// <summary><paramref name="side"/> opens its Market Post <paramref name="building"/> to all, or closes it to them.</summary>
    public static MatchOrder SetPort(SideId side, EntityId building, bool opens) => ForBuilding(MatchOrderKind.SetPort, side, building, opens ? 1 : 0);

    /// <summary><paramref name="side"/> calls all to a vote on <paramref name="law"/> at its <paramref name="building"/>, against <paramref name="named"/> if the law is against somebody.</summary>
    public static MatchOrder CallAssembly(SideId side, EntityId building, DefinitionId law, SideId? named = null) =>
        ForBuilding(MatchOrderKind.CallAssembly, side, building, named is SideId against ? (int)against + 1 : 0) with { Definition = law };

    /// <summary><paramref name="side"/> votes on the law that is put to all.</summary>
    public static MatchOrder Vote(SideId side, bool isYes) => new(MatchOrderKind.Vote, side, Array.Empty<EntityId>(), Value: isYes ? 1 : 0);

    /// <summary>Makes <paramref name="hq"/>, a second one, a colony with a Tier of its own.</summary>
    /// <param name="open">The closed way of a fork that is open there; null for none.</param>
    public static MatchOrder FoundColony(SideId side, EntityId hq, DefinitionId? open = null) => ForBuilding(MatchOrderKind.FoundColony, side, hq) with { Definition = open };

    /// <summary>The ear that <paramref name="owner"/> has in <paramref name="building"/> of <paramref name="side"/> tells <paramref name="story"/> from now on.</summary>
    public static MatchOrder TellEar(SideId side, EntityId building, SideId owner, Statecraft.EarStory story) =>
        ForBuilding(MatchOrderKind.TellEar, side, building, (int)owner | ((int)story.Kind << HolderShift) | (story.Amount << StoryAmountShift)) with { Definition = story.What };

    /// <summary>Those who study in <paramref name="building"/> copy the paper on <paramref name="technology"/>, or with null stop copying.</summary>
    public static MatchOrder CopyPaper(SideId side, EntityId building, DefinitionId? technology) =>
        new(MatchOrderKind.CopyPaper, side, Array.Empty<EntityId>(), building, Definition: technology);

    /// <param name="place">Where, for a Relic that works on a place.</param>
    /// <param name="good">On which Good, for one that works on the Market.</param>
    public static MatchOrder UseRelic(SideId side, EntityId relic, Vector3? place = null, DefinitionId? good = null) => new(MatchOrderKind.UseRelic, side, [], relic, Point: place ?? default, Definition: good);

    public static MatchOrder OfferRelic(SideId side, EntityId relic, bool isForSale) => new(MatchOrderKind.OfferRelic, side, [], relic, Value: isForSale ? 1 : 0);

    public static MatchOrder BuyRelic(SideId side, EntityId relic) => new(MatchOrderKind.BuyRelic, side, [], relic);

    public static MatchOrder CallTruce(SideId side) => new(MatchOrderKind.CallTruce, side, []);

    /// <summary>The dome of <paramref name="building"/> opens, or shuts.</summary>
    public static MatchOrder SetDome(SideId side, EntityId building, bool isOpen) => ForBuilding(MatchOrderKind.SetDome, side, building, isOpen ? 1 : 0);

    /// <summary><paramref name="building"/> tests <paramref name="good"/> from now on.</summary>
    public static MatchOrder SetTest(SideId side, EntityId building, DefinitionId good) =>
        new(MatchOrderKind.SetTest, side, Array.Empty<EntityId>(), building, Definition: good);

    /// <summary>The crew of <paramref name="building"/> takes it to <paramref name="placement"/>.</summary>
    public static MatchOrder MoveLaboratory(SideId side, EntityId building, BuildPlacement placement) =>
        new(MatchOrderKind.MoveLaboratory, side, Array.Empty<EntityId>(), building, Placement: placement);

    /// <summary><paramref name="building"/> stops with <paramref name="technology"/>, and goes on with whatever else it studies.</summary>
    public static MatchOrder StopStudy(SideId side, EntityId building, DefinitionId technology) =>
        new(MatchOrderKind.StopStudy, side, Array.Empty<EntityId>(), building, Definition: technology);

    /// <summary><paramref name="building"/> shares one crew with <paramref name="partner"/>, or with none has its own again.</summary>
    public static MatchOrder ShareCrew(SideId side, EntityId building, EntityId partner) => ForBuilding(MatchOrderKind.ShareCrew, side, building, partner.Value);

    /// <summary>Locks the wheel <paramref name="building"/>, or lets it turn.</summary>
    public static MatchOrder LockDrive(SideId side, EntityId building, bool isLocked) => ForBuilding(MatchOrderKind.LockDrive, side, building, isLocked ? 1 : 0);

    /// <summary>Sets the pressure of <paramref name="building"/> to the red, or back to the green.</summary>
    public static MatchOrder SetPressure(SideId side, EntityId building, bool isRed) => ForBuilding(MatchOrderKind.SetPressure, side, building, isRed ? 1 : 0);

    /// <summary>Puts <paramref name="good"/> on the list of what lies on the shelf of <paramref name="building"/>, or takes it off.</summary>
    public static MatchOrder StockShelf(SideId side, EntityId building, DefinitionId good, bool isOn) =>
        ForBuilding(MatchOrderKind.StockShelf, side, building, isOn ? 1 : 0) with { Definition = good };

    /// <summary>The Carts of <paramref name="line"/> leave together every <paramref name="seconds"/>, or with 0 each as soon as it can.</summary>
    public static MatchOrder SetConvoy(SideId side, EntityId line, int seconds) => ForBuilding(MatchOrderKind.SetConvoy, side, line, seconds);

    /// <summary><paramref name="units"/> walk along with the convoy of <paramref name="lineOrCart"/> and fight whoever comes near.</summary>
    public static MatchOrder EscortConvoy(SideId side, IReadOnlyList<EntityId> units, EntityId lineOrCart) => new(MatchOrderKind.EscortConvoy, side, units, lineOrCart);

    /// <summary>Everybody who carries, pulls or has nothing to do serves <paramref name="building"/> alone for a while.</summary>
    public static MatchOrder Rush(SideId side, EntityId building) => ForBuilding(MatchOrderKind.Rush, side, building);

    /// <summary><paramref name="side"/> gives its people the rations of <paramref name="step"/> (<see cref="SetRations.Steps"/>).</summary>
    public static MatchOrder ChooseRations(SideId side, int step) => new(MatchOrderKind.ChooseRations, side, Array.Empty<EntityId>(), Value: step);

    /// <summary>People of <paramref name="side"/> dig a cellar under <paramref name="building"/>.</summary>
    public static MatchOrder DigCellar(SideId side, EntityId building) => ForBuilding(MatchOrderKind.DigCellar, side, building);

    /// <summary>Sends the nearest Worker with nothing to do to empty a catcher.</summary>
    public static MatchOrder EmptyCatcher(SideId side, EntityId catcher) => ForBuilding(MatchOrderKind.EmptyCatcher, side, catcher);

    /// <summary>Pulls <paramref name="lever"/> of the machine <paramref name="engine"/>.</summary>
    public static MatchOrder PullLever(SideId side, EntityId engine, Weather.WeatherLever lever) => ForBuilding(MatchOrderKind.PullLever, side, engine, (int)lever);

    /// <summary>Sends <paramref name="units"/>, or whoever is nearest and has nothing to do, for <paramref name="wounded"/>; for all that lie wounded when that is none.</summary>
    public static MatchOrder FetchWounded(SideId side, IReadOnlyList<EntityId> units, EntityId wounded) => new(MatchOrderKind.FetchWounded, side, units, wounded);

    /// <summary><paramref name="side"/> calls its Workers to arms.</summary>
    public static MatchOrder CallLevy(SideId side) => new(MatchOrderKind.CallLevy, side, Array.Empty<EntityId>());

    /// <summary>The crew of <paramref name="building"/> digs open what it heard in square <paramref name="cell"/>.</summary>
    public static MatchOrder DigUp(SideId side, EntityId building, int cell) => ForBuilding(MatchOrderKind.DigUp, side, building, cell);

    /// <summary>Names <paramref name="building"/> the Master's of its type, in place of any other, or takes the name away.</summary>
    public static MatchOrder NameMaster(SideId side, EntityId building, bool isNamed) => ForBuilding(MatchOrderKind.NameMaster, side, building, isNamed ? 1 : 0);

    public static MatchOrder Surrender(SideId side) => new(MatchOrderKind.Surrender, side, Array.Empty<EntityId>());

    /// <summary>Debug: a Unit of definition <paramref name="unit"/> appears beside <paramref name="side"/>'s building <paramref name="building"/>.</summary>
    public static MatchOrder DebugSpawnUnit(SideId side, EntityId building, DefinitionId unit) =>
        new(MatchOrderKind.DebugSpawnUnit, side, Array.Empty<EntityId>(), building, Definition: unit);

    /// <summary>Debug: <paramref name="side"/>'s own Unit or building <paramref name="entity"/> is destroyed, as a fatal hit destroys it.</summary>
    public static MatchOrder DebugDestroy(SideId side, EntityId entity) =>
        new(MatchOrderKind.DebugDestroy, side, Array.Empty<EntityId>(), entity);

    /// <summary>Debug: <paramref name="side"/>'s Team has explored the whole Map and found every Deposit.</summary>
    public static MatchOrder DebugExploreMap(SideId side) => new(MatchOrderKind.DebugExploreMap, side, Array.Empty<EntityId>());

    /// <summary>Debug: <paramref name="side"/> gains <paramref name="amount"/> of <paramref name="good"/>, or of every Good when it is null, side-wide.</summary>
    public static MatchOrder DebugAddGoods(SideId side, int amount, DefinitionId? good = null) =>
        new(MatchOrderKind.DebugAddGoods, side, Array.Empty<EntityId>(), Value: amount, Definition: good);
}

/// <summary>An order the match applied: after <see cref="Tick"/> ticks, in <see cref="Phase"/>. What a Replay logs.</summary>
/// <param name="OtherSeat">The Seat that gave it when that isn't the Side's own (<see cref="SideControl"/>); null when it is.</param>
public readonly record struct AppliedOrder(long Tick, MatchOrderPhase Phase, MatchOrder Order, SideId? OtherSeat = null)
{
    /// <summary>The Seat that gave it.</summary>
    public SideId Issuer => OtherSeat ?? Order.Side;
}
