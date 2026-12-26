using Godot;
using NexusClash.Entities.Buildings;
using NexusClash.Simulation.Orders;
using NexusClash.Systems.Construction;

namespace NexusClash.Systems.Orders;

/// <summary>
/// The UI text of each <see cref="OrderRejection"/>, worded for the order it refused: the cursor and
/// notice messages, the Bot's notes and a LAN Guest's feedback all read it from the outcome.
/// </summary>
public static class OrderRejectionText
{
    public const string HqNeedsAnotherHq = "An HQ can be Deconstructed only while you have another finished HQ";
    public const string CannotDemolishHq = "An HQ can't be Demolished";
    public const string NotDeconstructing = "Not being Deconstructed";
    public const string AlreadyDeconstructing = "Already being Deconstructed";
    public const string BuildingGone = "That building is gone";
    public const string QueueAfterLoopingOrder = "Nothing can follow Assign to Station or Crew";
    public const string NotQueueable = "That order can't be queued";
    public const string CannotGather = "Needs a Unit that gathers";
    public const string CannotCarry = "Only Workers carry Goods";
    public const string CannotBuild = "Needs a Unit that builds";
    public const string CannotAttack = "Needs a Unit with a weapon";
    public const string CannotRearm = "Needs a Unit with a Magazine";
    public const string CannotSteal = "Needs a Unit that steals";

    public const string PileGone = "That pile is gone";

    public const string OutOfCastRange = "Out of range";
    public const string TargetNotVisible = "Target not visible";
    public const string NothingToSwingTo = "Aim at a building in sight or a Cliff edge";
    public const string HeroNotAllowed = "That ability doesn't work on a Hero";
    public const string NoOathToChange = "You have sworn no Oath to change";
    public const string OathAlreadyChanged = "This Oath was already changed once";

    /// <summary>What a text calls the building a Unit Rearms at when its Faction has none for its weapon.</summary>
    public const string UnnamedRearmBuilding = "building to Rearm at";

    /// <summary>The text for <paramref name="outcome"/>'s rejection; empty when it has none.</summary>
    public static string Format(OrderOutcome outcome, Building? target = null, bool queued = false, string? cargo = null, string? stationGood = null, string? rearmBuilding = null) =>
        Format(outcome.Kind, outcome.Rejection, target, queued, cargo, stationGood, rearmBuilding);

    /// <summary>The text for <paramref name="rejection"/> of an order of <paramref name="kind"/> on <paramref name="target"/>.</summary>
    /// <remarks><paramref name="cargo"/> and <paramref name="stationGood"/> name the Goods in the cargo refusals when known,
    /// and <paramref name="rearmBuilding"/> the building the ordered Units Rearm at in the Rearm refusals.</remarks>
    public static string Format(
        MatchOrderKind kind, OrderRejection rejection, Building? target = null, bool queued = false, string? cargo = null, string? stationGood = null,
        string? rearmBuilding = null) => rejection switch
        {
            OrderRejection.None => string.Empty,
            OrderRejection.MatchEnded => "Match has ended",
            OrderRejection.SideDefeated => "You have been Defeated",
            OrderRejection.NotOwned => NotOwned(kind),
            OrderRejection.NoUnits when kind == MatchOrderKind.EmptyCatcher => "No Worker is free to empty it",
            OrderRejection.NoUnits when kind == MatchOrderKind.CallLevy => "No Worker at home is free to fight",
            OrderRejection.NoUnits when kind == MatchOrderKind.TakePost => "No fighter without a post has nothing to do",
            OrderRejection.NoUnits when kind == MatchOrderKind.LeavePost => "Nobody has a post there",
            OrderRejection.CrewFull when kind == MatchOrderKind.TakePost => "All posts there are taken",
            OrderRejection.CannotAttack when kind == MatchOrderKind.TakePost => "Only fighters can have a post, and no Heroes",
            OrderRejection.NoUnits when kind == MatchOrderKind.SetStake => CannotBuild,
            OrderRejection.NoUnits => "No valid Units selected",
            OrderRejection.InvalidTarget => kind switch
            {
                MatchOrderKind.CastAbility => "Pick a friendly building",
                MatchOrderKind.Deconstruct or MatchOrderKind.CancelDeconstruct or MatchOrderKind.Demolish or MatchOrderKind.SetCranked or MatchOrderKind.SetPaidArrivals or MatchOrderKind.MakeBigger or MatchOrderKind.MoveBuilding or MatchOrderKind.ChooseBuilding
                    or MatchOrderKind.SetTraySize or MatchOrderKind.SetHaulers or MatchOrderKind.SetFirstCall or MatchOrderKind.SetCartQueue or MatchOrderKind.SetKeep or MatchOrderKind.DrawLine or MatchOrderKind.SetCircuit or MatchOrderKind.StartGenerator or MatchOrderKind.EmptyCatcher or MatchOrderKind.DigUp
                    or MatchOrderKind.MakeCleaner or MatchOrderKind.SetLongShift or MatchOrderKind.SetTools or MatchOrderKind.SetPort
                    or MatchOrderKind.StartUpgrade or MatchOrderKind.CancelUpgrade or MatchOrderKind.ChooseBillLine => BuildingGone,
                MatchOrderKind.EnqueueUnit or MatchOrderKind.CancelWaitingUnit or MatchOrderKind.PauseProductionBuilding
                    or MatchOrderKind.PauseAutomaticFactory or MatchOrderKind.SwitchRecipe => "Invalid Factory",
                MatchOrderKind.PullStake => "That stake is gone",
                MatchOrderKind.PullCart or MatchOrderKind.TakeCart => "That Cart is gone",
                _ => "Invalid target",
            },
            OrderRejection.FriendlyTarget when kind is MatchOrderKind.Steal or MatchOrderKind.TakeCart => "Can't steal from your own Team",
            OrderRejection.FriendlyTarget when kind == MatchOrderKind.CarryOff => "Only an enemy's Robot can be carried off",
            OrderRejection.FriendlyTarget when kind == MatchOrderKind.PlayScheme => "Pick a rival, not your own Team",
            OrderRejection.FriendlyTarget => "Cannot attack friendly entity",
            OrderRejection.StakeStillHeld => "That stake hasn't expired yet",
            OrderRejection.NeedsHq => "Needs a finished HQ",
            OrderRejection.NoMoreCharters => "You have raised every Charter",
            OrderRejection.CannotBeSold => "That building can't be sold",
            OrderRejection.NotForSale => "Not for sale any more",
            OrderRejection.PriceChanged => "Its price has changed",
            OrderRejection.PriceTooHigh => "A rival may pay no more than it counts for in your Worth",
            OrderRejection.NothingOverTheFence => "Nothing to trade over that fence any more",
            OrderRejection.CannotBeBigger => "That building can't be made Bigger",
            OrderRejection.AlreadyBigger => "Already made Bigger",
            OrderRejection.CannotBeCleaner => "That building can't be made Cleaner",
            OrderRejection.AlreadyCleaner => "Already made Cleaner",
            OrderRejection.NoCrewToOverwork => "Nobody works in that building",
            OrderRejection.UsesNoTools => "Tools don't make that building faster",
            OrderRejection.HeapNotEmpty => "Waste still lies on that heap",
            OrderRejection.ShareNotHeld => "That Share has just changed hands",
            OrderRejection.ShareWait => "Wait before you buy another Share of that Side",
            OrderRejection.TargetNotVisible when kind == MatchOrderKind.GatherPile => PileGone,
            OrderRejection.TargetNotVisible => TargetNotVisible,
            OrderRejection.TargetUnreachable => "Target unreachable",
            OrderRejection.DestinationUnreachable => "Destination unreachable",
            // A point off the map (or no number at all) is invalid; to the player a Move there just can't be reached.
            OrderRejection.InvalidOrder when kind is MatchOrderKind.Move or MatchOrderKind.AttackMove => "Destination unreachable",
            OrderRejection.CannotGather => CannotGather,
            OrderRejection.CannotGatherGood => stationGood != null ? $"Needs a Unit that gathers {stationGood}" : CannotGather,
            OrderRejection.CannotBuild => CannotBuild,
            OrderRejection.CannotSteal => CannotSteal,
            OrderRejection.NothingToSteal => "Nothing to steal there",
            OrderRejection.CannotAttack => CannotAttack,
            OrderRejection.CannotRearm => CannotRearm,
            OrderRejection.NotAStation => "Not a Resource Station",
            OrderRejection.StationUnderConstruction => "Station under construction",
            OrderRejection.NoCargo => stationGood != null ? $"No {stationGood} cargo to deliver" : "No cargo to deliver",
            OrderRejection.CargoMismatch => target != null ? $"Cargo does not match {target.DisplayName}" : "Cargo does not match the Station",
            OrderRejection.StationUnreachable => "Station unreachable",
            OrderRejection.NoCargoStation when kind == MatchOrderKind.GatherPile => "No reachable building to bring it to",
            OrderRejection.NoCargoStation => cargo != null ? $"No reachable {cargo} Station for cargo" : "No reachable Station for cargo",
            OrderRejection.NoReachableDeposit => "No reachable Deposit in range",
            OrderRejection.InvalidConstructionSite => "Invalid Construction site",
            OrderRejection.AlreadyComplete => "Building already complete",
            OrderRejection.ConstructionSiteUnreachable => "Construction site unreachable",
            OrderRejection.MagazineEmpty => "Magazine empty",
            OrderRejection.MagazineFull => "Magazine already full",
            OrderRejection.NotAMunitionsFactory => $"Not {WithArticle(rearmBuilding ?? UnnamedRearmBuilding)}",
            OrderRejection.MunitionsFactoryUnderConstruction => $"{rearmBuilding ?? "Building"} under construction",
            OrderRejection.MunitionsFactoryUnreachable => $"{rearmBuilding ?? "Building"} unreachable",
            OrderRejection.NoReachableMunitionsFactory => $"No reachable {rearmBuilding ?? UnnamedRearmBuilding}",
            OrderRejection.NotQueueable => NotQueueable,
            OrderRejection.AfterLoopingOrder => QueueAfterLoopingOrder,
            OrderRejection.NotAFactory => "Invalid Factory",
            OrderRejection.NotAProductionBuilding => "Invalid Production building",
            OrderRejection.JobNotTrainedHere => "Nobody can Retrain for that job here",
            OrderRejection.CannotRetrain => "These Units can't Retrain for that job here",
            OrderRejection.TakesNoCrew => "That building takes no crew",
            OrderRejection.CannotCrew => "These Units can't crew that building",
            OrderRejection.CrewFull => "Its crew is full",
            OrderRejection.CrewClosed => "Evacuated: nobody can go in yet",
            OrderRejection.NotInCrew => "Not in its crew",
            OrderRejection.NotOperational when kind is MatchOrderKind.Retrain or MatchOrderKind.Crew or MatchOrderKind.ReleaseCrew or MatchOrderKind.ReviveHero
                or MatchOrderKind.SetCranked or MatchOrderKind.SetPaidArrivals or MatchOrderKind.MakeBigger or MatchOrderKind.MoveBuilding
                or MatchOrderKind.StartUpgrade => "Building not operational",
            OrderRejection.NotOperational when kind == MatchOrderKind.Steal => "Still under construction",
            OrderRejection.NotOperational => "Factory not operational",
            OrderRejection.CannotCrank => "That building can't be Cranked",
            OrderRejection.NoPaidArrivals => "That building takes nothing to bring its Units sooner",
            OrderRejection.InvalidUnitType => "Invalid Unit type",
            OrderRejection.UnitNotProducedHere => "This Factory cannot make that Unit",
            OrderRejection.BuildingNotInFaction => "Your Faction cannot build that",
            OrderRejection.InvalidWaitingIndex => "Nothing waiting there",
            OrderRejection.QueueFull => "Production queue is full",
            OrderRejection.AlreadySet when kind == MatchOrderKind.PlayScheme => "One like it works there already",
            OrderRejection.AlreadySet when kind == MatchOrderKind.CoverBuilding => "It is Covered already",
            OrderRejection.AlreadySet => string.Empty,
            OrderRejection.AlreadyDeconstructing => AlreadyDeconstructing,
            OrderRejection.NotDeconstructing => NotDeconstructing,
            OrderRejection.UnderAttack => target != null && GodotObject.IsInstanceValid(target)
                ? $"Under attack: wait {Mathf.CeilToInt(target.UnderAttackSecondsRemaining)} s"
                : "Under attack",
            OrderRejection.HqNeedsAnotherHq => HqNeedsAnotherHq,
            OrderRejection.CannotDemolishHq => CannotDemolishHq,
            OrderRejection.NotAffordable => "Not enough goods",
            OrderRejection.DepositNotFree => "Only from a Deposit that no rival uses and that runs out",
            OrderRejection.OtherHeroAlive => PlacementRejectionText.AnotherHeroAlive,
            OrderRejection.NotCastable => "That ability can't be used",
            OrderRejection.AbilityNotReady => "That ability isn't ready",
            OrderRejection.OutOfCastRange => OutOfCastRange,
            OrderRejection.HeroNotAllowed => HeroNotAllowed,
            OrderRejection.InvalidChoice => "That ability doesn't offer that choice",
            OrderRejection.NothingToAffect when kind == MatchOrderKind.OpenBooks => "Nobody writes anything bad about you now",
            OrderRejection.NothingToAffect when kind == MatchOrderKind.PlayScheme => "Nothing here for that Scheme",
            OrderRejection.NothingToAffect when kind == MatchOrderKind.CoverBuilding => "The shock does nothing to that building",
            OrderRejection.NothingToAffect => "Nothing here for that ability",
            OrderRejection.NothingToSwingTo => NothingToSwingTo,
            OrderRejection.TargetInFlight => "Nothing can hit it in the air",
            OrderRejection.HeroNotDead => "Your Hero is alive",
            OrderRejection.NotAHeroBuilding => "Not a Hero building",
            OrderRejection.StandsAsWall => "Turn Lockdown off first",
            OrderRejection.HeroUnhurt => "Your Hero has all its HP",
            OrderRejection.Stunned => "Your Hero is stunned",
            OrderRejection.Silenced => "Your Hero is silenced",
            OrderRejection.NotOffered => "That isn't on offer now",
            OrderRejection.NeedsRuleBuilding => "Needs its building, finished",
            OrderRejection.NoOathToChange => NoOathToChange,
            OrderRejection.OathAlreadyChanged => OathAlreadyChanged,
            OrderRejection.Challenged => "Challenged: can only attack its opponent",
            OrderRejection.Drumming => "Stop drumming first",
            OrderRejection.RecipeNotRunHere => "This Factory doesn't know that recipe",
            OrderRejection.RecipeNeedsDeposit => "That recipe needs a building on the right Deposit",
            OrderRejection.NoSpawnRoom => "No room to spawn",
            OrderRejection.NotOnMarket => "The Exchange doesn't trade that",
            OrderRejection.ShelfTooEmpty => "The Exchange doesn't have that many",
            OrderRejection.NotEnoughCredits => "Not enough Credits",
            OrderRejection.DebtLimitReached => "That would take you past your Debt limit",
            OrderRejection.NotEnoughGoods => "You don't have that many",
            OrderRejection.StockpileFull => "No room for that many in your Stockpile",
            OrderRejection.ContractGone => "That contract is gone",
            OrderRejection.HasContract => "One contract at a time: keep yours first",
            OrderRejection.NoContract => "You have signed no contract",
            OrderRejection.CannotRace => "Only Workers carry bills to a Trader",
            OrderRejection.NeedsBrokersOffice => "Needs a finished Broker's Office",
            OrderRejection.HasLoan => "One loan at a time: bring yours back first",
            OrderRejection.NoLoan => "You have borrowed nothing",
            OrderRejection.IsBranch => "A Branch can't do that",
            OrderRejection.NoPartner => "No partner to send that to",
            OrderRejection.CannotSendInFinalCall => "A Side in a Final Call can't send anything away",
            OrderRejection.SchemeGone => "Somebody else was faster: that Scheme is sold",
            OrderRejection.PocketFull => "You can't hold more Schemes: use one first",
            OrderRejection.SchemeNotHeld => "You don't have that Scheme any more",
            OrderRejection.BuildingHitLately => "That building was hit a short time ago",
            OrderRejection.SideHitLately => "That Side got the same Scheme a short time ago",
            OrderRejection.TellGone => "Nothing to find there any more",
            OrderRejection.GoodHitLately => "Somebody moved the price of that Good a short time ago",
            OrderRejection.NewsHolds => "You find nothing wrong with that news",
            OrderRejection.GroundTaken => "Too close to another gate, or to one of a short time ago",
            OrderRejection.NotOnAWay => "Nobody can walk there",
            OrderRejection.SharesClosed => "Nobody can trade in Shares of that Side now",
            OrderRejection.CrewHeld => "Nobody of the crew leaves while the work has stopped",
            OrderRejection.AuctionOver => "That auction is over",
            OrderRejection.Outbid => "Somebody else was faster: look at the bid now",
            OrderRejection.AlreadyLeading => "Your Team leads already",
            OrderRejection.NotYourPatent => "That Patent isn't yours any more",
            OrderRejection.PatentLicensed => "That Patent has a licence: end it first",
            OrderRejection.LicenceForRivalsOnly => "That Side can't have a licence from you",
            OrderRejection.LicenceTooDear => "A licence can't cost that much",
            OrderRejection.LicenceGone => "That licence isn't there any more",
            OrderRejection.NoForecast => "There is no forecast to go by",
            OrderRejection.AlreadyRead => "You have read it already",
            OrderRejection.NoSuchPatent => "None of your Patents lets you do that",
            OrderRejection.AlreadyNamed => "The Good is named, for good",
            OrderRejection.NamingWait => "Wait before you name another one",
            OrderRejection.NotARawResource => "Name a Raw resource",
            OrderRejection.NoMoreBuildings => "That Patent runs no more factories: choose another one out first",
            OrderRejection.RunsByItself => "Nobody works there: it runs by itself",
            OrderRejection.CannotFold => "That building can't be folded",
            OrderRejection.CombatIsOff => "Nobody can fight in this Match mode",
            OrderRejection.CannotCarry => CannotCarry,
            OrderRejection.NothingToCarry => "Nothing to fetch for it",
            OrderRejection.TakesNoGoods => "Goods can't be brought there",
            OrderRejection.NoRoomForGoods => "It has all it needs",
            OrderRejection.NoRoomForCargo => "Nowhere has room for what they carry",
            OrderRejection.NoRoad => "No road joins the two buildings",
            OrderRejection.NoRoomForRoad => "No room for a road there",
            OrderRejection.RoadOutOfSight => "In fog of war",
            OrderRejection.RoadIsThere => "There is a road already",
            OrderRejection.RailShutsIn => "Would shut a building or a Deposit in: leave a gap, or draw a road across",
            OrderRejection.NoRoadThere => "No road to tear up there",
            OrderRejection.NoDepotForRoad => "Nobody can walk there from a Depot with the Goods for it",
            OrderRejection.NoRoadWork => "No road to work on there",
            OrderRejection.HasNoTrays => "That building has no trays",
            OrderRejection.NotADepot when kind == MatchOrderKind.CarryOff => "You have no HQ or Depot they could carry it to",
            OrderRejection.NotADepot => kind == MatchOrderKind.SetHaulers ? "Only an HQ or a Depot has haulers" : "Only at a finished HQ or Depot",
            OrderRejection.SameLineEnds => "A line needs two buildings",
            OrderRejection.LineIsThere => "There is a line for that Good already",
            OrderRejection.TooManyLines => "You have as many lines as you can",
            OrderRejection.NoSuchLine => "That line is gone",
            OrderRejection.NoCrossingThere => "Only where roads cross",
            OrderRejection.NotACartYard => "Only a finished Cart Yard makes Carts",
            OrderRejection.TooManyCarts => "You have as many Carts as you can",
            OrderRejection.CannotPull => "Needs a Worker",
            OrderRejection.NotTheMainHq => "Only your main HQ grows",
            OrderRejection.HighestTier => "Your HQ can't grow any further",
            OrderRejection.AlreadyUpgrading => "Its Bill is there already",
            OrderRejection.NotUpgrading => "No Bill to take back",
            OrderRejection.HqIsClosed => "Your HQ is closed until it has grown",
            OrderRejection.NoSuchHomeUpgrade => "Only a finished House can get that",
            OrderRejection.HomeAlreadyUpgraded => "A House gets one upgrade",
            OrderRejection.NoHomeUpgradePlanned => "Nothing to call off",
            OrderRejection.NoStormComes => "No Storm is coming yet",
            OrderRejection.BellIsOn => "The bell has rung already",
            OrderRejection.BellIsOff => "Everyone is out already",
            OrderRejection.NoShelter => "That building shelters nobody",
            OrderRejection.ShelterFull => "No place left in there",
            OrderRejection.WalkedOut => "They walked out, and take no Orders before they get what they asked for",
            OrderRejection.NobodyWishes => "Nobody asks for anything",
            OrderRejection.NotAComfort => "Your people don't want that on a shelf",
            OrderRejection.ShelfIsFull => "Every row of the shelf is taken",
            OrderRejection.HasNoShelf => "That building has no shelf",
            OrderRejection.NotOnTheBill => "The Bill doesn't take that",
            OrderRejection.UsesNoPower => "That building uses no power",
            OrderRejection.PackFull => "Pack already full",
            OrderRejection.NoSupplyInReach => "Nothing for its Pack within reach",
            OrderRejection.NoSupplyThere => "Nothing for its Pack there",
            OrderRejection.HasSeized => "It has stopped for lack of care, and goes on by itself once your mood is better",
            OrderRejection.IsFlat => "It is flat: it needs some charge from another first",
            OrderRejection.HasNoBattery => "It has no battery",
            OrderRejection.BatteryFull => "Its battery is full",
            OrderRejection.NoStationInReach => "Nowhere to charge that it can reach",
            OrderRejection.NotAChargingStation => "Nobody can charge there",
            OrderRejection.NotFlat => "It isn't flat",
            OrderRejection.NeedsTwoCarriers => "It takes two to carry a Robot",
            OrderRejection.NotInTheWay => "It is in nobody's way there",
            OrderRejection.TooLittleCharge => "Has too little charge to give any away",
            OrderRejection.IsHurt => "Hurt: it has to rest first",
            OrderRejection.TreatsNobody => "Nobody is treated there",
            OrderRejection.NeedsNoLamp => "It has no lamp to light",
            OrderRejection.NothingSurges => "No Storm harms power networks in this world",
            OrderRejection.IsNoGate => "That is no gate",
            OrderRejection.NothingCaught => "There is nothing in it to take out",
            OrderRejection.NeedsNoColdStart => "Nobody has to turn its wheel now",
            OrderRejection.OfferIsGone => "That offer is over",
            OrderRejection.TakesNoOffers => "It takes no offers from you",
            OrderRejection.OfferIsOpen => "It hasn't answered your last offer yet",
            OrderRejection.TooManyDeals => "You have as many deals running as you can",
            OrderRejection.NeedsMarketPost => "Goods for Goods needs a Market Post of one of you",
            OrderRejection.CannotBeKept => "The other can't keep that offer any more",
            OrderRejection.WordIsBroken => "It pays you nothing in advance: you broke more deals with it than you kept",
            OrderRejection.LacksOffered => "You don't have that much to give",
            OrderRejection.NoRoadBetween => "No road leads there from an HQ or Depot of yours",
            OrderRejection.HasNoCart => "You have no Cart to bring it with",
            OrderRejection.OnlyInOmen => "Places in a Shelter are given only while an Omen is on",
            OrderRejection.TooFewPlaces => "You haven't that many free places",
            OrderRejection.HoldsGuestGoods => "Goods of guests lie there. Their Carts have to fetch them first",
            OrderRejection.HasGuests => "It has places for guests until the Storm is over",
            OrderRejection.UnknownTechnology => "There is nothing like that to learn here",
            OrderRejection.TechnologyKnown => "You know that already",
            OrderRejection.NeedsOtherTechnology => "It needs another technology first",
            OrderRejection.OtherWayTaken => "You went the other way at that fork",
            OrderRejection.OtherWayQueued => "The other way at that fork is in your queue",
            OrderRejection.NotAStudyBuilding => "Nobody can study there",
            OrderRejection.QueueUnchanged => "That changes nothing in the queue",
            OrderRejection.CannotJoin => "Nothing can go between those two: they are too far apart, or a pipe lies there already",
            OrderRejection.NoMastersPlace => "Only a workshop that makes Goods of other Goods can be the Master's",
            OrderRejection.CannotShareCrew => "One crew can't serve both: they must stand close together and make things, both with people or both without",
            OrderRejection.NothingToSet => "That building has nothing to lock and no pressure to set",
            OrderRejection.NothingToCopy => "You neither know that nor have notes on it there",
            OrderRejection.HasNoDome => "That building has no dome",
            OrderRejection.NotTestedThere => "Nobody can test that there",
            OrderRejection.NotALaboratory => "That building can't be carried",
            OrderRejection.NeedsWholeCrew => "It takes both of its crew to carry it: wait until they are inside",
            OrderRejection.NotAConvoy => "Only a convoy can be escorted: have the Carts of its line leave together first",
            OrderRejection.ConvoyTooLong => "That many Carts can't go as one convoy: take some off the line first",
            OrderRejection.AlreadyRushed when kind == MatchOrderKind.CallLevy => "They have fought once already: ring again after the next Storm",
            OrderRejection.AlreadyRushed => "You have had your Rush Order: ring again after the next Storm",
            OrderRejection.NeedsTechnology => "You need to study something first for that",
            OrderRejection.OnlyInTheCalm => "That can only be changed in the Calm",
            OrderRejection.NothingToHear => "Nobody there could tell you anything",
            OrderRejection.InFreePort => "It is in a free port, or your people are: nobody does harm there",
            OrderRejection.FightersAtPort => "Not while other Sides' fighters are in the circle or it was just shot at",
            OrderRejection.CannotTakeCart => "Broken: nobody can drive it away",
            OrderRejection.TooManyEars => "You pay for as many ears as you can",
            OrderRejection.HatchShut => "The hatch stays shut until the Storm is over: nobody gets out",
            OrderRejection.CannotHaveCellar => "Nobody goes in there, so nobody digs a cellar",
            OrderRejection.NothingBuried => "The crew hears nothing there any more",
            OrderRejection.BuiltOver => "A building stands on it",
            OrderRejection.HasCellar => "There is a cellar under it already",
            OrderRejection.ShelfFull => "The shelf holds as many Goods as it can: take one off first",
            OrderRejection.DealIsOver => "That deal is over",
            OrderRejection.PaysForPlaces => "It is binding: the places are kept until the Storm is over, and the Goods for them are owed",
            _ => PlacementRejectionText.OfGround(OrderRejections.ToPlacement(rejection)) ?? "Can't do that",
        };

    private static string WithArticle(string name) => $"{("AEIOUaeiou".Contains(name[0]) ? "an" : "a")} {name}";

    private static string NotOwned(MatchOrderKind kind) => kind switch
    {
        MatchOrderKind.AssignWorker => "Cannot assign to enemy building",
        MatchOrderKind.DeliverCargo => "Cannot deliver to enemy building",
        MatchOrderKind.Build => "Cannot build enemy building",
        MatchOrderKind.Carry => "Cannot carry to or from an enemy building",
        MatchOrderKind.Rearm => "Cannot rearm at enemy building",
        MatchOrderKind.Retrain => "Cannot Retrain at enemy building",
        MatchOrderKind.Crew => "Cannot crew an enemy building",
        MatchOrderKind.EnqueueUnit or MatchOrderKind.CancelWaitingUnit or MatchOrderKind.PauseProductionBuilding
            or MatchOrderKind.PauseAutomaticFactory or MatchOrderKind.SwitchRecipe => "Cannot control enemy Factory",
        MatchOrderKind.Deconstruct or MatchOrderKind.CancelDeconstruct or MatchOrderKind.Demolish or MatchOrderKind.ReleaseCrew or MatchOrderKind.ReviveHero
            or MatchOrderKind.SetCranked or MatchOrderKind.SetPaidArrivals or MatchOrderKind.OfferBuilding or MatchOrderKind.MakeBigger or MatchOrderKind.MoveBuilding or MatchOrderKind.ChooseBuilding
            or MatchOrderKind.SetTraySize or MatchOrderKind.SetHaulers or MatchOrderKind.SetFirstCall or MatchOrderKind.SetCartQueue or MatchOrderKind.SetKeep or MatchOrderKind.DrawLine
            or MatchOrderKind.SetTreatFirst or MatchOrderKind.LightLamp or MatchOrderKind.HoldGate or MatchOrderKind.Study or MatchOrderKind.StopStudy or MatchOrderKind.ShareCrew
            or MatchOrderKind.LockDrive or MatchOrderKind.SetPressure or MatchOrderKind.StockShelf
            or MatchOrderKind.CopyPaper or MatchOrderKind.SetDome or MatchOrderKind.SetTest or MatchOrderKind.MoveLaboratory
            or MatchOrderKind.NameMaster or MatchOrderKind.Rush or MatchOrderKind.DigCellar or MatchOrderKind.EmptyCatcher or MatchOrderKind.DigUp
            or MatchOrderKind.SearchForEars or MatchOrderKind.TellEar => "Cannot control an enemy building",
        MatchOrderKind.PullCart => "Cannot pull a rival's Cart",
        MatchOrderKind.GoCharge => "Cannot charge at a building of another Side",
        MatchOrderKind.GiveCharge => "Only a friend gets charge",
        _ => "Cannot command enemy Units",
    };
}
