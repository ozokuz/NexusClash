using System.Numerics;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Victory;

namespace NexusClash.Simulation.Matches;

/// <summary>Something that happened in a tick, for views to play: the tick, where it happened and whose it was.</summary>
public abstract record TickEvent(long Tick, SideId Side, Vector3 Position);

/// <summary>
/// <paramref name="Shooter"/> (a Combat unit or Turret of <paramref name="Side"/>) fired from its
/// muzzle at <paramref name="Position"/> at <paramref name="Target"/>, aiming at
/// <paramref name="TargetPoint"/>; <paramref name="Result"/> tells a hit from an uphill miss or a shield's block.
/// One that bursts there has the <paramref name="BlastRadius"/> it hurt in, 0 for any other.
/// </summary>
public sealed record ShotFired(long Tick, SideId Side, Vector3 Position, EntityId Shooter, EntityId Target, Vector3 TargetPoint, ShotResult Result, float BlastRadius = 0f)
    : TickEvent(Tick, Side, Position)
{
    public bool Hit => Result == ShotResult.Hit;
}

/// <summary>
/// A shot from a shooter the viewer did not see came in at <paramref name="Target"/> of
/// <paramref name="Side"/> (the target's Side), aimed at <paramref name="Position"/>;
/// <paramref name="Result"/> tells what became of it and <paramref name="BlastRadius"/> how wide it burst. The fog filter turns such a <see cref="ShotFired"/>
/// into this, so nothing of the shooter (who it is, where it stands, whose it is) reaches the viewer.
/// </summary>
public sealed record UnseenShot(long Tick, SideId Side, Vector3 Position, EntityId Target, ShotResult Result, float BlastRadius = 0f)
    : TickEvent(Tick, Side, Position)
{
    public bool Hit => Result == ShotResult.Hit;
}

/// <summary><paramref name="Target"/> of <paramref name="Side"/> took <paramref name="Amount"/> damage from <paramref name="Source"/>, leaving <paramref name="HpAfter"/>.</summary>
public sealed record EntityDamaged(long Tick, SideId Side, Vector3 Position, EntityId Target, EntityId Source, int Amount, int HpAfter)
    : TickEvent(Tick, Side, Position);

/// <summary>A dead Unit or building of <paramref name="Side"/> left the match at the tick's removal point; a Unit killed inside a building, when that was destroyed.</summary>
public sealed record EntityDestroyed(long Tick, SideId Side, Vector3 Position, EntityId Entity)
    : TickEvent(Tick, Side, Position);

/// <summary>The Workers of Construction site <paramref name="Site"/> stopped: as far as their Side knows, no way leads through the trees or rocks to it any more, and none can be cut.</summary>
public sealed record SiteWayLost(long Tick, SideId Side, Vector3 Position, EntityId Site)
    : TickEvent(Tick, Side, Position);

/// <summary>Combat unit <paramref name="Unit"/> stopped its Order and waits for a new one, for <paramref name="Reason"/>.</summary>
public sealed record CombatStopped(long Tick, SideId Side, Vector3 Position, EntityId Unit, CombatStop Reason)
    : TickEvent(Tick, Side, Position);

/// <summary>
/// <paramref name="Side"/> was Defeated with <paramref name="Placing"/> (1 is first place; Sides Defeated
/// together share it) for <paramref name="Reason"/>. Everything it had was destroyed just before, unless it was bought out or the match closed.
/// </summary>
public sealed record SideDefeated(long Tick, SideId Side, Vector3 Position, int Placing, MatchEndReason Reason)
    : TickEvent(Tick, Side, Position);

/// <summary>
/// The match ended with <paramref name="Outcome"/>. <paramref name="Side"/> is the winning Team's
/// first Side, or in a Draw the first Side of the last to fall.
/// </summary>
public sealed record MatchEnded(long Tick, SideId Side, Vector3 Position, MatchOutcome Outcome)
    : TickEvent(Tick, Side, Position);

/// <summary><paramref name="Buyer"/> holds enough Shares of <paramref name="Side"/>: a Final Call began that runs out at <paramref name="EndsAt"/>. Everybody hears it, so it names no place.</summary>
public sealed record FinalCallStarted(long Tick, SideId Side, Vector3 Position, SideId Buyer, long EndsAt)
    : TickEvent(Tick, Side, Position);

/// <summary><paramref name="Buyer"/> no longer holds enough Shares of <paramref name="Side"/>: its Final Call stopped.</summary>
public sealed record FinalCallStopped(long Tick, SideId Side, Vector3 Position, SideId Buyer)
    : TickEvent(Tick, Side, Position);

/// <summary>The Final Call on <paramref name="Side"/> ran out: it is a Branch of <paramref name="Buyer"/> now.</summary>
public sealed record SideBoughtOut(long Tick, SideId Side, Vector3 Position, SideId Buyer)
    : TickEvent(Tick, Side, Position);

/// <summary>
/// Someone took <paramref name="Amount"/> of <paramref name="Good"/> from <paramref name="Side"/>'s Stockpile or stores at its building <paramref name="From"/>, off its Cart <paramref name="From"/>, or with a hit on its Unit or building <paramref name="From"/>.
/// It is the victim's notice, so it says nothing of who did it: the victim sees the thief when it has it in sight.
/// </summary>
public sealed record GoodsStolen(long Tick, SideId Side, Vector3 Position, EntityId From, DefinitionId Good, int Amount)
    : TickEvent(Tick, Side, Position);

/// <summary>Somebody begins to rob <paramref name="Target"/>, a building or Cart of <paramref name="Side"/>: the alert its Team gets before anything is gone. It says nothing of who it is.</summary>
public sealed record RobberyStarted(long Tick, SideId Side, Vector3 Position, EntityId Target)
    : TickEvent(Tick, Side, Position);

/// <summary>
/// The batch of <paramref name="Amount"/> <paramref name="Good"/> that <paramref name="Side"/>'s <paramref name="Building"/> just finished was worth nothing: an enemy had
/// spoiled it. It is the victim's notice, and the first it hears of it.
/// </summary>
public sealed record BatchSpoiled(long Tick, SideId Side, Vector3 Position, EntityId Building, DefinitionId Good, int Amount)
    : TickEvent(Tick, Side, Position);

/// <summary>Card <paramref name="Card"/> begins to work on <paramref name="Side"/>'s <paramref name="Building"/>: the notice its own Team gets. It doesn't say who played it.</summary>
public sealed record CardStarted(long Tick, SideId Side, Vector3 Position, EntityId Building, DefinitionId Card)
    : TickEvent(Tick, Side, Position);

/// <summary><see cref="TickEvent.Side"/> was insured with <paramref name="Card"/> and got <paramref name="Paid"/> as somebody else closed its <paramref name="Building"/>. Only its Team is told.</summary>
public sealed record ClosingInsured(long Tick, SideId Side, Vector3 Position, EntityId Building, DefinitionId Card, Economy.Credits Paid)
    : TickEvent(Tick, Side, Position);

/// <summary>
/// <paramref name="Sender"/> was exposed: it played <paramref name="Scheme"/> on <paramref name="Side"/>, or that found out about one that was on nobody more than others, and pays it <paramref name="Paid"/>. Everybody hears it, so it names no place.
/// </summary>
/// <param name="WasCaught">True when a guard caught it and it did nothing.</param>
public sealed record SchemeExposed(long Tick, SideId Side, Vector3 Position, SideId Sender, DefinitionId Scheme, Economy.Credits Paid, bool WasCaught)
    : TickEvent(Tick, Side, Position);

/// <summary>The bell rings: an auction for a Claim, or for <paramref name="Patent"/>, begins. It is nobody's, and everybody hears it.</summary>
public sealed record AuctionOpened(long Tick, SideId Side, Vector3 Position, LotKind Lot, DefinitionId? Patent)
    : TickEvent(Tick, Side, Position);

/// <summary>The horn sounds: Map event <paramref name="Event"/> opens, or is over. It is nobody's, and everybody hears it.</summary>
public sealed record MapEventTurned(long Tick, SideId Side, Vector3 Position, DefinitionId Event, bool IsOver)
    : TickEvent(Tick, Side, Position);

/// <summary>One can walk into <paramref name="Glade"/>, which <paramref name="Side"/> opened. Whoever sees it hears it.</summary>
/// <param name="IsLoud">True when everybody does.</param>
public sealed record GladeOpened(long Tick, SideId Side, Vector3 Position, EntityId Glade, bool IsLoud)
    : TickEvent(Tick, Side, Position);

/// <summary><paramref name="Side"/> gave the answer <paramref name="Choice"/> in <paramref name="Glade"/>. Whoever sees it hears it.</summary>
/// <param name="IsLoud">True when everybody does.</param>
public sealed record GladeAnswered(long Tick, SideId Side, Vector3 Position, EntityId Glade, DefinitionId Choice, bool IsLoud)
    : TickEvent(Tick, Side, Position);

/// <summary>Somebody in <paramref name="Glade"/> asked <paramref name="Side"/> for Goods, and <paramref name="IsPaid"/> or not. Only its Team hears it.</summary>
public sealed record GladeAsked(long Tick, SideId Side, Vector3 Position, EntityId Glade, DefinitionId Good, int Amount, bool IsPaid)
    : TickEvent(Tick, Side, Position);

/// <summary>The bell among the Relics rings: <paramref name="Side"/> hears it, and with its Team learns that somebody is at <paramref name="Position"/>. It sits with <paramref name="Owner"/>, whose own fighter that is when another Side hears it.</summary>
public sealed record RelicRang(long Tick, SideId Side, Vector3 Position, DefinitionId Relic, SideId Owner)
    : TickEvent(Tick, Side, Position);

/// <summary><paramref name="By"/> has just carried <paramref name="Relic"/> out of a building of <paramref name="Side"/>. Only that one's Team hears it.</summary>
public sealed record RelicStolen(long Tick, SideId Side, Vector3 Position, DefinitionId Relic, SideId By)
    : TickEvent(Tick, Side, Position);

/// <summary><paramref name="Side"/> blew a lane into the Cover of a Glade, or something burst in one by itself, for Neutral. Everybody hears where.</summary>
public sealed record GladeBlasted(long Tick, SideId Side, Vector3 Position)
    : TickEvent(Tick, Side, Position);

/// <summary><paramref name="Glade"/> is called: Survey parties load for it now. It is nobody's, and everybody hears it.</summary>
public sealed record GladeCalled(long Tick, SideId Side, Vector3 Position, EntityId Glade)
    : TickEvent(Tick, Side, Position);

/// <summary><paramref name="Side"/> paid <paramref name="Paid"/> for a Claim, or for <paramref name="Patent"/>, and each of its rivals got <paramref name="Share"/>. Everybody hears it.</summary>
public sealed record AuctionClosed(long Tick, SideId Side, Vector3 Position, LotKind Lot, DefinitionId? Patent, Economy.Credits Paid, Economy.Credits Share)
    : TickEvent(Tick, Side, Position);

/// <summary><paramref name="Side"/> has learned a technology of <paramref name="Branch"/> and <paramref name="Tier"/>. Everybody hears that; only the Side hears where and which, unless everybody is to know.</summary>
/// <param name="Technology">Which; null for whoever isn't told.</param>
/// <param name="IsAnnounced">True for one that everybody hears of by name (<see cref="ResearchTree.Announced"/>).</param>
public sealed record TechnologyFinished(long Tick, SideId Side, Vector3 Position, DefinitionId? Technology, ResearchBranch Branch, int Tier, bool IsAnnounced)
    : TickEvent(Tick, Side, Position);

/// <summary><paramref name="Side"/> begins to study <paramref name="Technology"/>, one that everybody hears of. Only the Side hears where.</summary>
public sealed record StudyBegan(long Tick, SideId Side, Vector3 Position, DefinitionId Technology)
    : TickEvent(Tick, Side, Position);

/// <summary><paramref name="Side"/> lost a building, and with it all the Knowledge it had there of <paramref name="Count"/> technologies it hasn't finished. Only its own Team is told.</summary>
public sealed record StudiesLost(long Tick, SideId Side, Vector3 Position, int Count)
    : TickEvent(Tick, Side, Position);

/// <summary><paramref name="Side"/> has its Breakthrough for <paramref name="Technology"/>, which costs it less from now on. Nobody but the Side is told.</summary>
public sealed record BreakthroughMade(long Tick, SideId Side, Vector3 Position, DefinitionId Technology)
    : TickEvent(Tick, Side, Position);

/// <summary><paramref name="Side"/> has watched <paramref name="From"/> use <paramref name="Technology"/> for long enough to pay less for it. Nobody but the Side is told.</summary>
public sealed record HearsayGained(long Tick, SideId Side, Vector3 Position, DefinitionId Technology, SideId From)
    : TickEvent(Tick, Side, Position);

/// <summary><paramref name="Side"/> has something new to learn from, or has learned from it. Nobody but the Side is told.</summary>
/// <param name="Source">What it was.</param>
/// <param name="Technology">What that is about; null for what is about none.</param>
/// <param name="Amount">How many, or how much Knowledge it gave.</param>
public sealed record KnowledgeGained(long Tick, SideId Side, Vector3 Position, KnowledgeSource Source, DefinitionId? Technology, int Amount)
    : TickEvent(Tick, Side, Position);

/// <summary><paramref name="Side"/> tests something so loudly that everybody hears where.</summary>
/// <param name="Good">What it tests, which only who sees it is told.</param>
public sealed record TestHeard(long Tick, SideId Side, Vector3 Position, EntityId Range, DefinitionId? Good)
    : TickEvent(Tick, Side, Position);

/// <summary><paramref name="By"/> took <paramref name="Cart"/> from <paramref name="Side"/> and drives it home (<see cref="Definitions.TakeCarts"/>).</summary>
public sealed record CartTaken(long Tick, SideId Side, Vector3 Position, EntityId Cart, SideId By)
    : TickEvent(Tick, Side, Position);

/// <summary>What a <see cref="StatecraftNews"/> tells of. On the wire: append only.</summary>
public enum StatecraftNewsKind : byte
{
    /// <summary>A Market Post of the Side is a port for all now.</summary>
    PortOpened = 0,

    /// <summary>It is none any more: closed, taken or gone.</summary>
    PortClosed = 1,

    /// <summary>The Side calls all to a vote on a law.</summary>
    VoteCalled = 2,

    /// <summary>What it called them for is law now.</summary>
    LawPassed = 3,

    /// <summary>There weren't enough votes for it, or the vote came to nothing.</summary>
    LawRefused = 4,

    /// <summary>The law holds no longer.</summary>
    LawEnded = 5,

    /// <summary>The Side broke the law that is in force.</summary>
    LawBroken = 6,

    /// <summary>A second HQ of the Side is a colony now, which grows for itself.</summary>
    ColonyFounded = 7,

    /// <summary>That colony is gone.</summary>
    ColonyLost = 8,
}

/// <summary>Something that <paramref name="Side"/> did about all the others (Match.Ports.cs, Match.Assembly.cs, Match.Colonies.cs). Everybody hears of it, and where only who knows the place.</summary>
/// <param name="Other">The Side it is about; null for none.</param>
/// <param name="About">What it is about, by id; null for nothing.</param>
public sealed record StatecraftNews(long Tick, SideId Side, Vector3 Position, StatecraftNewsKind What, SideId? Other, DefinitionId? About)
    : TickEvent(Tick, Side, Position);

/// <summary>What an <see cref="EarNews"/> tells of. On the wire: append only.</summary>
public enum EarNewsKind : byte
{
    /// <summary>The Side found somebody else's ear in a building it had looked through.</summary>
    Found = 0,

    /// <summary>It had one looked through and there was no new ear in it.</summary>
    NothingFound = 1,

    /// <summary>Its own ear left, as it couldn't pay.</summary>
    Unpaid = 2,

    /// <summary>The building its own ear was in is gone, or no rival's any more.</summary>
    BuildingLost = 3,
}

/// <summary>Something about an ear in <paramref name="Building"/> (<see cref="Definitions.BuyEars"/>). Only the Side it is about learns of it, not even an ally.</summary>
public sealed record EarNews(long Tick, SideId Side, Vector3 Position, EntityId Building, EarNewsKind What)
    : TickEvent(Tick, Side, Position);

/// <summary>What a <see cref="KnowledgeGained"/> tells of. On the wire: append only.</summary>
public enum KnowledgeSource : byte
{
    /// <summary>A copy of a paper is finished and lies in the Out-tray.</summary>
    PaperCopied = 0,

    /// <summary>A paper of somebody else was read, which is worth as much as Hearsay from one Side.</summary>
    PaperRead = 1,

    /// <summary>An expedition has found samples. They lie where it stands.</summary>
    SamplesFound = 2,

    /// <summary>An Observatory has watched an Omen.</summary>
    Omen = 3,

    /// <summary>An Observatory has watched a Storm.</summary>
    Storm = 4,

    /// <summary>A building where people studied is lost, and what was begun there goes on from the copies in the Archive Vault.</summary>
    SavedByCopy = 5,

    /// <summary>Something at a Map event explained the technology.</summary>
    Explained = 6,

    /// <summary>Something that was found gave Knowledge for whatever is studied.</summary>
    Found = 7,
}

/// <summary><paramref name="Side"/>'s <paramref name="Pit"/> had nothing to hold its roof up and fell in; when it <paramref name="WentCold"/>, it was a furnace without fuel, and cracked. Its own Team is told, and who sees it.</summary>
public sealed record PitFellIn(long Tick, SideId Side, Vector3 Position, EntityId Pit, bool WentCold = false)
    : TickEvent(Tick, Side, Position);

/// <summary><paramref name="Side"/> blew up the rock that stood at <paramref name="Position"/>. The whole Map hears it.</summary>
public sealed record RockBlownUp(long Tick, SideId Side, Vector3 Position)
    : TickEvent(Tick, Side, Position);

/// <summary>
/// The crew of <paramref name="Side"/>'s <paramref name="Building"/> struck the ground for the time number <paramref name="Strike"/>. Everybody hears it, but only its own Team hears whose it is and
/// exactly where: for others the place is good to <paramref name="Within"/> metres.
/// </summary>
public sealed record GroundStruck(long Tick, SideId Side, Vector3 Position, EntityId Building, int Strike, float Within)
    : TickEvent(Tick, Side, Position);

/// <summary><paramref name="Side"/> called <paramref name="Count"/> of its Workers to arms. Everybody hears that bell, and where only who knows its HQ.</summary>
public sealed record LevyCalled(long Tick, SideId Side, Vector3 Position, int Count)
    : TickEvent(Tick, Side, Position);

/// <summary>
/// <paramref name="Side"/> saw somebody of <paramref name="By"/> cross its border. With <paramref name="IsFirst"/> those were fighters, and the first of either to cross a border of the other.
/// Only its own Team is told.
/// </summary>
public sealed record BorderCrossed(long Tick, SideId Side, Vector3 Position, SideId By, bool IsArmed, bool IsFirst)
    : TickEvent(Tick, Side, Position);

/// <summary><paramref name="Side"/>'s <paramref name="Building"/>, which drives others, runs wild in a Storm or has cracked and is about to blow up. Its own Team is told, and who sees it.</summary>
public sealed record DriveInDanger(long Tick, SideId Side, Vector3 Position, EntityId Building, bool HasCracked)
    : TickEvent(Tick, Side, Position);

/// <summary>Fighters of <paramref name="By"/> took <paramref name="Side"/>'s <paramref name="Post"/> by the road, with all that lies in it. Both Teams are told, and who sees it.</summary>
public sealed record PostTaken(long Tick, SideId Side, Vector3 Position, EntityId Post, SideId By)
    : TickEvent(Tick, Side, Position);

/// <summary>The Bill on <paramref name="Side"/>'s main HQ <paramref name="Hq"/> is paid: it is closed until tick <paramref name="EndsAt"/> and has Tier number <paramref name="Tier"/> then. Everybody hears it and sees where. Of a colony only who knows it is told where.</summary>
public sealed record TierUpgradeBegan(long Tick, SideId Side, Vector3 Position, EntityId Hq, int Tier, long EndsAt)
    : TickEvent(Tick, Side, Position);

/// <summary><paramref name="Side"/>'s main HQ <paramref name="Hq"/> is open again and has Tier number <paramref name="Tier"/>. Everybody hears it. Of a colony only who knows it is told where.</summary>
public sealed record TierReached(long Tick, SideId Side, Vector3 Position, EntityId Hq, int Tier)
    : TickEvent(Tick, Side, Position);

/// <summary><paramref name="Side"/> lost its main HQ, and <paramref name="Hq"/> took over at Tier number <paramref name="Tier"/>. Only its own Team is told.</summary>
public sealed record TierTakenOver(long Tick, SideId Side, Vector3 Position, EntityId Hq, int Tier)
    : TickEvent(Tick, Side, Position);

/// <summary>
/// A strike of the Storm came down at <paramref name="Position"/> and hit building or Deposit <paramref name="Target"/>, which is <paramref name="Side"/>'s when it is a building,
/// or nothing at all. Something <paramref name="IsGrounded"/> took no harm. Whoever sees the place sees it, and the owner's Team.
/// </summary>
public sealed record LightningStruck(long Tick, SideId Side, Vector3 Position, EntityId Target, bool IsGrounded)
    : TickEvent(Tick, Side, Position);

/// <summary>
/// A Deposit of fill <paramref name="Fill"/> came down in its ring at <paramref name="Position"/> and stands there as <paramref name="Deposit"/>; none when it broke up, or burned up over an HQ. Everybody hears it, as everybody saw the ring.
/// </summary>
public sealed record DepositCame(long Tick, SideId Side, Vector3 Position, EntityId Deposit, DefinitionId Fill)
    : TickEvent(Tick, Side, Position);

/// <summary>In <paramref name="Seconds"/> the ground with the marks in <paramref name="Marks"/> closes (<see cref="Definitions.TimedGroundRecord"/>). Everybody hears it.</summary>
public sealed record GroundCloses(long Tick, SideId Side, Vector3 Position, int Marks, float Seconds)
    : TickEvent(Tick, Side, Position);

/// <summary>Somebody of <paramref name="Side"/> shut or opened the gate of the channel with <paramref name="Mark"/>. Everybody sees it.</summary>
public sealed record GateMoved(long Tick, SideId Side, Vector3 Position, int Mark, bool IsShut)
    : TickEvent(Tick, Side, Position);

/// <summary>The patience all Sides share sank to <paramref name="Mark"/>; at 0 the worst comes at once. For everybody.</summary>
public sealed record PatienceSank(long Tick, SideId Side, Vector3 Position, int Mark)
    : TickEvent(Tick, Side, Position);

/// <summary><paramref name="Side"/> gave <paramref name="Amount"/> of <paramref name="Good"/> for it. For everybody.</summary>
public sealed record PatienceGiven(long Tick, SideId Side, Vector3 Position, DefinitionId Good, int Amount)
    : TickEvent(Tick, Side, Position);

/// <summary><paramref name="Count"/> Units of <paramref name="Side"/> were out on ground that closed, the first of them at <paramref name="Position"/>, and lost what they carried. Its own Team hears it.</summary>
public sealed record UnitsWashedAshore(long Tick, SideId Side, Vector3 Position, int Count)
    : TickEvent(Tick, Side, Position);

/// <summary>The island with <paramref name="Mark"/> and its middle at <paramref name="Position"/> has so little left that holds it up that it takes no new buildings (<see cref="Definitions.KeelRecord"/>). Everybody hears it.</summary>
public sealed record IslandLeans(long Tick, SideId Side, Vector3 Position, int Mark)
    : TickEvent(Tick, Side, Position);

/// <summary>Nothing holds that island up any more: it falls in the next Storm that has its whole Omen ahead. Everybody hears it.</summary>
public sealed record IslandWillFall(long Tick, SideId Side, Vector3 Position, int Mark)
    : TickEvent(Tick, Side, Position);

/// <summary>That island fell, with everything on it. Everybody hears it.</summary>
public sealed record IslandFell(long Tick, SideId Side, Vector3 Position, int Mark)
    : TickEvent(Tick, Side, Position);

/// <summary>A piece of a fill that moves (<see cref="Definitions.MovingFillRecord"/>) came to lie on <paramref name="Side"/>'s <paramref name="Building"/>. Its own Team hears it.</summary>
public sealed record BuildingBuried(long Tick, SideId Side, Vector3 Position, EntityId Building)
    : TickEvent(Tick, Side, Position);

/// <summary><paramref name="Side"/> rang its bell. Its own Team hears it.</summary>
public sealed record BellRung(long Tick, SideId Side, Vector3 Position)
    : TickEvent(Tick, Side, Position);

/// <summary>A hit by <paramref name="By"/> drove the people out of <paramref name="Side"/>'s <paramref name="Building"/> in a Storm or its Omen, or killed them in it. Everybody hears it, sees where, and who did it.</summary>
public sealed record ShelterBroken(long Tick, SideId Side, Vector3 Position, EntityId Building, SideId By)
    : TickEvent(Tick, Side, Position);

/// <summary>Storm number <paramref name="Number"/> is over and caught <paramref name="Caught"/> Units of <paramref name="Side"/> in the open. Only its own Team is told.</summary>
/// <param name="CouldHarm">False when nothing in it could have harmed anybody of the Side: then no Tier counts it.</param>
public sealed record StormPassed(long Tick, SideId Side, Vector3 Position, int Number, int Caught, bool CouldHarm)
    : TickEvent(Tick, Side, Position);

/// <summary><paramref name="Side"/>'s <paramref name="Watchtower"/> saw <paramref name="Count"/> enemies come, the first at <paramref name="Position"/> and facing <paramref name="Yaw"/>. Only its own Team is told.</summary>
public sealed record EnemySighted(long Tick, SideId Side, Vector3 Position, EntityId Watchtower, int Count, float Yaw)
    : TickEvent(Tick, Side, Position);

/// <summary>Construction site <paramref name="Building"/> of <paramref name="Side"/> finished and became its building.</summary>
public sealed record ConstructionFinished(long Tick, SideId Side, Vector3 Position, EntityId Building)
    : TickEvent(Tick, Side, Position);

/// <summary>
/// HQ <paramref name="Hq"/> of <paramref name="Side"/> took <paramref name="Amount"/> damage: the alert
/// its own Team gets whether or not it sees the attacker.
/// </summary>
public sealed record HqDamaged(long Tick, SideId Side, Vector3 Position, EntityId Hq, int Amount)
    : TickEvent(Tick, Side, Position);

/// <summary>
/// Hero <paramref name="Caster"/> of <paramref name="Side"/>, standing at <paramref name="Position"/>, used
/// <paramref name="Ability"/>. <paramref name="Point"/> is where its line ends, building <paramref name="Target"/>, or where the Hero stands.
/// </summary>
/// <param name="IsSecret">Only its Team learns of it, even if others see the Hero: it laid a trap, or spoiled what a building makes.</param>
public sealed record AbilityCast(long Tick, SideId Side, Vector3 Position, EntityId Caster, DefinitionId Ability, Vector3 Point, EntityId Target, bool IsSecret = false)
    : TickEvent(Tick, Side, Position);

/// <summary>
/// Something an ability of <paramref name="Side"/>'s Hero <paramref name="Caster"/> threw or left blew up at <paramref name="Position"/> and hurt enemies within
/// <paramref name="Radius"/>; each it hit has an <see cref="EntityDamaged"/> event of its own. <paramref name="From"/> is where it came flying from, the same place when it didn't.
/// Everyone who sees the place sees the blast, and with <paramref name="IsKnownToTeam"/> the Hero's Team wherever it is; the Hero and where it stood only show to those who see it too.
/// </summary>
public sealed record AbilityBlast(long Tick, SideId Side, Vector3 Position, EntityId Caster, Vector3 From, float Radius, bool IsKnownToTeam = true)
    : TickEvent(Tick, Side, Position);

/// <summary><paramref name="Unit"/> of <paramref name="Side"/> joined the match and stands beside <paramref name="Factory"/>: the Production building that finished it, or the building it arrived at.</summary>
public sealed record UnitProduced(long Tick, SideId Side, Vector3 Position, EntityId Factory, EntityId Unit)
    : TickEvent(Tick, Side, Position);

/// <summary><paramref name="Side"/>'s Cranked <paramref name="Building"/> reached 0 HP and exploded at <paramref name="Position"/>; what the blast hit has <see cref="EntityDamaged"/> events of its own.</summary>
public sealed record BuildingExploded(long Tick, SideId Side, Vector3 Position, EntityId Building)
    : TickEvent(Tick, Side, Position);

/// <summary>The battery of <paramref name="Side"/>'s <paramref name="Unit"/> is low, and it goes flat before it can charge, for the reason in <paramref name="Trouble"/>. Only its Team learns of it.</summary>
public sealed record BatteryLow(long Tick, SideId Side, Vector3 Position, EntityId Unit, Units.ChargeTrouble Trouble)
    : TickEvent(Tick, Side, Position);

/// <summary><paramref name="Side"/>'s <paramref name="Unit"/> is flat, and stands where it is. Only its Team learns of it as it happens; everybody who sees it sees that it is flat.</summary>
public sealed record RobotFlat(long Tick, SideId Side, Vector3 Position, EntityId Unit)
    : TickEvent(Tick, Side, Position);

/// <summary>Something is wrong with the way of <paramref name="Side"/>'s <paramref name="Unit"/> back to where it can breathe (<paramref name="Trouble"/>). Only its Team learns of it.</summary>
public sealed record AirLow(long Tick, SideId Side, Vector3 Position, EntityId Unit, Units.AirTrouble Trouble)
    : TickEvent(Tick, Side, Position);

/// <summary>Somebody whom <paramref name="Side"/> met in a Glade brought <paramref name="Amount"/> of <paramref name="Good"/> to its HQ. Only its Team learns of it.</summary>
public sealed record GladeGoodsBrought(long Tick, SideId Side, Vector3 Position, DefinitionId Good, int Amount)
    : TickEvent(Tick, Side, Position);

/// <summary>The tank of <paramref name="Side"/>'s <paramref name="Unit"/> is empty: it loses HP from now on until it breathes again. Only its Team learns of it.</summary>
public sealed record OutOfAir(long Tick, SideId Side, Vector3 Position, EntityId Unit)
    : TickEvent(Tick, Side, Position);

/// <summary>A Storm overloaded a running power network of <paramref name="Side"/>, which burned out at <paramref name="Building"/>. Its Team learns of it, and whoever sees the building.</summary>
public sealed record NetworkBurnedOut(long Tick, SideId Side, Vector3 Position, EntityId Building)
    : TickEvent(Tick, Side, Position);

/// <summary><paramref name="Side"/>'s Accumulator <paramref name="Building"/> was destroyed with power in it, which hurt everything within <paramref name="Radius"/> of its edge; each it hit has an <see cref="EntityDamaged"/> event of its own.</summary>
public sealed record AccumulatorBurst(long Tick, SideId Side, Vector3 Position, EntityId Building, float Radius)
    : TickEvent(Tick, Side, Position);

/// <summary>What lay in <paramref name="Side"/>'s <paramref name="Building"/> went up in flames when it was destroyed, which hurt everything within <paramref name="Radius"/> of its edge; each it hit has an <see cref="EntityDamaged"/> event of its own.</summary>
public sealed record BuildingBurned(long Tick, SideId Side, Vector3 Position, EntityId Building, float Radius)
    : TickEvent(Tick, Side, Position);

/// <summary><paramref name="Count"/> people of a Side left their work and stand at its HQ. They ask for <paramref name="Amount"/> of <paramref name="Good"/>, null when there is nothing they could.</summary>
public sealed record PeopleWalkedOut(long Tick, SideId Side, Vector3 Position, int Count, DefinitionId? Good, int Amount)
    : TickEvent(Tick, Side, Position);

/// <summary>What <paramref name="Count"/> people who walked out asked for was brought to them, and they went back to work.</summary>
public sealed record WishGranted(long Tick, SideId Side, Vector3 Position, int Count)
    : TickEvent(Tick, Side, Position);

/// <summary><paramref name="Count"/> people who walked out left their Side for good, and <paramref name="Joined"/> of them went to rivals.</summary>
public sealed record PeopleLeft(long Tick, SideId Side, Vector3 Position, int Count, int Joined)
    : TickEvent(Tick, Side, Position);

/// <summary><paramref name="Count"/> people who left <paramref name="From"/> arrived at this Side.</summary>
public sealed record PeopleJoined(long Tick, SideId Side, Vector3 Position, SideId From, int Count)
    : TickEvent(Tick, Side, Position);

/// <summary><paramref name="Count"/> Units of a Side stopped where they stood, as it was at the lowest step for a whole cycle.</summary>
public sealed record UnitsSeized(long Tick, SideId Side, Vector3 Position, int Count)
    : TickEvent(Tick, Side, Position);

/// <summary>The Side is off the lowest step, and <paramref name="Count"/> Units that had seized go on.</summary>
public sealed record UnitsGoOn(long Tick, SideId Side, Vector3 Position, int Count)
    : TickEvent(Tick, Side, Position);

/// <summary><paramref name="From"/> made offer <paramref name="Offer"/> to this Side. An event that makes one names nobody.</summary>
public sealed record OfferMade(long Tick, SideId Side, Vector3 Position, EntityId Offer, SideId? From)
    : TickEvent(Tick, Side, Position);

/// <summary>Offer <paramref name="Offer"/> between this Side and <paramref name="Other"/> isn't open any more. Whoever ended it with an answer isn't told again.</summary>
public sealed record OfferEnded(long Tick, SideId Side, Vector3 Position, EntityId Offer, SideId Other, Offers.OfferEnd End)
    : TickEvent(Tick, Side, Position);

/// <summary>The deal or lodging <paramref name="Deal"/> between this Side and <paramref name="Other"/> is over. Both sides of it get one, each with its own HQ as the place.</summary>
/// <param name="By">Whose doing that was; null for nobody's.</param>
public sealed record DealEnded(long Tick, SideId Side, Vector3 Position, EntityId Deal, SideId Other, Offers.DealEnd End, SideId? By)
    : TickEvent(Tick, Side, Position);

/// <summary>What everybody hears of a neutral people. Sent and saved: append only.</summary>
public enum PeopleNews
{
    /// <summary>The Side flies its flag from now on.</summary>
    FlagRaised = 0,

    /// <summary>The Side doesn't any more.</summary>
    FlagLowered = 1,

    /// <summary>It bears the Side a grudge.</summary>
    Grudge = 2,

    /// <summary>The Side attacked it.</summary>
    Attacked = 3,

    /// <summary>Its river came back.</summary>
    RiverBack = 4,

    /// <summary>Somebody complained of the Side: only that Side hears of it, as with all that follows about complaints.</summary>
    Accused = 5,

    /// <summary>The Side was right to complain, and will be paid.</summary>
    CaseWon = 6,

    /// <summary>The Side has to pay for what it did.</summary>
    CaseLost = 7,

    /// <summary>Whoever the Side complained of has paid before the verdict.</summary>
    Settled = 8,

    /// <summary>Whoever complained of the Side took it back.</summary>
    Withdrawn = 9,

    /// <summary>The Side attacked first in a fight near a people that wants quiet.</summary>
    Disturbed = 10,

    /// <summary>It sets out for the place, to sit down between two armies there for the Side.</summary>
    StoodUp = 11,

    /// <summary>It moved into the Side's town.</summary>
    MovedIn = 12,

    /// <summary>It left the Side's town.</summary>
    MovedOut = 13,

    /// <summary>An envoy of the Side stays there now.</summary>
    EnvoyCame = 14,

    /// <summary>The envoy of the Side goes home, as somebody brought a richer gift.</summary>
    EnvoyOutdone = 15,

    /// <summary>The Side attacked them or their friends, and has no envoy there any more.</summary>
    EnvoyThrownOut = 16,

    /// <summary>The envoy of the Side came too late: one is there who brought as much.</summary>
    EnvoyRefused = 17,

    /// <summary>The envoy of the Side goes home, as a law says so.</summary>
    EnvoyRecalled = 18,

    /// <summary>Its gate is shut to the Side.</summary>
    GateShut = 19,
}

/// <summary>The Side is about to win by Renown, or no longer.</summary>
/// <param name="Cycles">At the end of how many Weather cycles it wins, the one that is on counted; 0 when it lost its lead.</param>
public sealed record RenownStretch(long Tick, SideId Side, Vector3 Position, int Cycles) : TickEvent(Tick, Side, Position);

/// <summary>Something happened between neutral people <paramref name="People"/> and a Side, or to that people alone.</summary>
public sealed record PeopleTurned(long Tick, SideId Side, Vector3 Position, DefinitionId People, PeopleNews News)
    : TickEvent(Tick, Side, Position);

/// <summary>A Side changed the next Storm for everybody with its machine <paramref name="Engine"/>, which everybody hears.</summary>
public sealed record LeverPulled(long Tick, SideId Side, Vector3 Position, EntityId Engine, Weather.WeatherLever Lever)
    : TickEvent(Tick, Side, Position);
