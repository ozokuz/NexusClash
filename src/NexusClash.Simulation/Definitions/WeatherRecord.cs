using System.Linq;
using NexusClash.Simulation.Roads;

namespace NexusClash.Simulation.Definitions;

/// <summary>
/// The Weather cycle of a Match mode that has one: the time of its Calm, its Omen and its Storm, and what a Weather Vane does. What a Storm
/// brings is up to the world (<see cref="StormRecord"/>); in one without Storms there is no cycle either.
/// </summary>
public sealed record WeatherRecord
{
    /// <summary>How long each of the three lasts, in seconds. They follow each other in turn.</summary>
    public int CalmSeconds { get; init; }
    public int OmenSeconds { get; init; }
    public int StormSeconds { get; init; }

    /// <summary>After how many Storms no other comes, and the match has no Weather any more; 0 when they never end.</summary>
    public int Storms { get; init; }

    /// <summary>How many people an HQ shelters, whatever its Tier.</summary>
    public int HqPlaces { get; init; }

    /// <summary>With less than this share of its HP left, in percent, a Worker in a Storm runs for a free place inside by itself; 0 when nobody does.</summary>
    public int FleePercent { get; init; }

    /// <summary>How many of the strikes to come the Omen shows.</summary>
    public int StrikesShown { get; init; }

    /// <summary>How long before the Omen its Vane shows the strikes to come near itself, in seconds, and how near, in metres.</summary>
    public int VaneMarkSeconds { get; init; }
    public float VaneMarkRadius { get; init; }

    /// <summary>How far from the edge of a Weather Vane that doesn't stand on High ground nothing tall may grow, in metres.</summary>
    public float VaneOpenRadius { get; init; }

    /// <summary>How much longer than the straight line a way inside is taken to be, when somebody goes on until the last moment.</summary>
    public float DetourFactor { get; init; } = 1f;
}

/// <summary>What the Storms of a world are like: how strong the first is, how much each later one adds, and which Hazards they bring.</summary>
public sealed record StormRecord
{
    /// <summary>The strength of the first Storm, what each one after it adds, and the most it gets to, in percent of what the Hazards say.</summary>
    public int FirstPercent { get; init; }
    public int StepPercent { get; init; }
    public int MostPercent { get; init; }

    public ValueList<HazardRecord> Hazards { get; init; } = [];

    /// <summary>After how many Storms the turns of its Hazards begin again (<see cref="HazardRecord.Turns"/>).</summary>
    public int Round { get; init; } = 1;

    /// <summary>True when its Omen doesn't say which Hazards come: only who knows Storms ahead hears that before it breaks.</summary>
    public bool IsSilent { get; init; }

    /// <summary>How much of its ground a fire still warms in it unless it burns double, in percent.</summary>
    public int HearthPercent => Hazards.Count == 0 ? 100 : Hazards.Min(hazard => hazard.HearthPercent);

    /// <summary>Storm number <paramref name="number"/>, from 1, with only the Hazards whose turn it is.</summary>
    public StormRecord OfNumber(int number) =>
        this with { Hazards = [.. Hazards.Where(hazard => hazard.Turns.Count == 0 || hazard.Turns.Contains(((SimMath.Max(1, number) - 1) % SimMath.Max(1, Round)) + 1))] };

    /// <summary>The strength of Storm number <paramref name="number"/>, from 1, in percent.</summary>
    public int StrengthOf(int number) => SimMath.Min(MostPercent, FirstPercent + (StepPercent * (SimMath.Max(1, number) - 1)));
}

/// <summary>
/// A Hazard: something a Storm does to places, with the answer to it. Each part is one effect, and a part a Hazard doesn't have is null or 0.
/// Being inside answers every harm. Another kind of effect is another part here and a rule of its own in the match.
/// </summary>
public sealed record HazardRecord
{
    public required DefinitionId Id { get; init; }

    /// <summary>The kind of cover that keeps it off a place (<see cref="CoverKindRecord"/>); null when only being inside helps.</summary>
    public DefinitionId? CoveredBy { get; init; }

    /// <summary>What a minute in the open takes off a Unit in a full Storm, in percent of its full HP. The answer is to be inside.</summary>
    public int HarmPerMinute { get; init; }

    /// <summary>When in the Storm it begins to harm and to slow, in percent of its time, as what it does to people may come behind something else.</summary>
    public int FromPercent { get; init; }

    /// <summary>How fast the living (<see cref="LivingHarmPerMinute"/>) still walk in the open, in percent.</summary>
    public int LivingWalkPercent { get; init; } = 100;

    /// <summary>In which Storms of a round it comes, from 1 (<see cref="StormRecord.Round"/>); empty for in all of them.</summary>
    public ValueList<int> Turns { get; init; } = [];

    /// <summary>What a minute takes off, on top of that, somebody who carries air (<see cref="NeedKind.Air"/>) or minds the cold (<see cref="NeedKind.Warmth"/>): the living, but no machine.</summary>
    public int LivingHarmPerMinute { get; init; }

    /// <summary>What a minute takes off, on top of that, somebody who wants a dry place (<see cref="NeedKind.DryPlace"/>), in percent of its full HP.</summary>
    public int WetHarmPerMinute { get; init; }

    /// <summary>For how long at a time such a one stands still in the open, and how often, in seconds; 0 when it doesn't.</summary>
    public int ShortSeconds { get; init; }
    public int ShortEverySeconds { get; init; }

    /// <summary>How far a building that keeps watch without a lit lamp still sees in it (<see cref="WatchRecord"/>), in percent.</summary>
    public int WatchPercent { get; init; } = 100;

    /// <summary>How far everybody still sees in it, in percent; a lit lamp shines through.</summary>
    public int SightPercent { get; init; } = 100;

    /// <summary>How much of its ground a fire (<see cref="BuildingRecord.Hearth"/>) still warms in it unless it burns double, in percent.</summary>
    public int HearthPercent { get; init; } = 100;

    /// <summary>True when Carts drive on in it: it only harms people.</summary>
    public bool SparesCarts { get; init; }

    /// <summary>What its wind does; null for no wind to speak of.</summary>
    public GaleRecord? Gale { get; init; }

    /// <summary>The ground it closes and opens, where some does (<see cref="TimedGroundRecord"/>); null for none.</summary>
    public FloodRecord? Flood { get; init; }

    /// <summary>True for a wind that hurts nobody and strikes nothing: a place in it is as safe for people as any.</summary>
    public bool OnlyPushes => Gale != null && LivingWalkPercent == 100 && HarmPerMinute == 0 && LivingHarmPerMinute == 0 && WetHarmPerMinute == 0 && Surge == null && Strikes == null && Edge == null;

    /// <summary>What it does to power networks; null for nothing.</summary>
    public SurgeRecord? Surge { get; init; }

    /// <summary>True when it only hides the land or slows the roads: nobody and nothing is better off inside.</summary>
    public bool IsHarmless => Gale == null && HarmPerMinute == 0 && LivingHarmPerMinute == 0 && WetHarmPerMinute == 0 && HearthPercent == 100 && LivingWalkPercent == 100 && Surge == null && Strikes == null && Flood == null && Edge == null;

    /// <summary>What it does to roads; null for nothing.</summary>
    public MudRecord? Mud { get; init; }

    /// <summary>What strikes out of the sky; null for nothing.</summary>
    public StrikesRecord? Strikes { get; init; }

    /// <summary>What it does to buildings near the edge of the Map; null for nothing.</summary>
    public EdgeHarmRecord? Edge { get; init; }
}

/// <summary>A minute of it takes <paramref name="HarmPerMinute"/> percent of its full HP off each building within <paramref name="Reach"/> metres of the edge of the Map, in a full Storm. The answer is to build further in.</summary>
public sealed record EdgeHarmRecord(float Reach, int HarmPerMinute);

/// <summary>
/// What a wind does to whatever isn't in the cover from it: a Unit walks up to <paramref name="WalkPercent"/> percent slower against it and as much faster with it, ranged weapons reach only
/// <paramref name="RangePercent"/> percent as far, and of each pile of loose Goods <paramref name="LoosePercent"/> percent a minute blow away. Whatever flies stays down, covered or not.
/// </summary>
public sealed record GaleRecord(int WalkPercent, int RangePercent, int LoosePercent);

/// <summary>Every so many seconds each power network that runs burns out at its weakest point, which loses <paramref name="Harm"/> percent of its full HP in a full Storm and does no work until it has all of it again. The answer is to switch the power off.</summary>
public sealed record SurgeRecord(int EverySeconds, int Harm);

/// <summary>A kind of road that turns to mud, on which Carts go at <paramref name="CartSpeed"/> of their speed until it dried for <paramref name="DrySeconds"/> after the Storm. The answer is any other kind of road.</summary>
public sealed record MudRecord(RoadKind Road, float CartSpeed, int DrySeconds);

/// <summary>
/// Strikes from the sky. Each comes down somewhere on the Map and hits the tallest thing around that stands alone (<see cref="ExposureRecord"/>), metal
/// before anything else. The answer is something taller close by that takes no harm, or less.
/// </summary>
public sealed record StrikesRecord
{
    /// <summary>The time from one to the next, in seconds.</summary>
    public float EverySeconds { get; init; }

    /// <summary>How far from where it comes down it finds something to hit, in metres.</summary>
    public float Reach { get; init; }

    /// <summary>How close something taller has to stand for a thing not to stand alone, in metres.</summary>
    public float LoneRadius { get; init; }

    /// <summary>What it takes off a building in a full Storm, in percent of its full HP. The building does no work until it has all of it again.</summary>
    public int BuildingHarm { get; init; }

    /// <summary>What burns of the Deposit it hits in a full Storm, in percent of its full Yield.</summary>
    public int DepositHarm { get; init; }

    /// <summary>How far fire goes from a burning Deposit to the next one that stands tall, in metres.</summary>
    public float FireReach { get; init; }

    /// <summary>How often fire goes over to each of those, in percent. It goes on from there in the same way.</summary>
    public int FirePercent { get; init; }

    /// <summary>In a world with a fill: how many Deposits one strike sets on fire at most, the one it hits among them.</summary>
    public int FireMost { get; init; }

    /// <summary>There too: how long each of them burns, in seconds. Halfway through, the fire goes over to others.</summary>
    public float FireSeconds { get; init; }
}

/// <summary>How a building stands in the open, for what strikes out of the sky.</summary>
/// <param name="Height">How high it reaches over the ground, in metres.</param>
/// <param name="IsMetal">True when it is hit before what isn't.</param>
/// <param name="IsGrounded">True when a strike does it no harm.</param>
public sealed record ExposureRecord(float Height, bool IsMetal = false, bool IsGrounded = false);

/// <summary>The places of a building for people who come in from a Storm, besides those for its crew.</summary>
public sealed record ShelterRecord
{
    public int Places { get; init; }

    /// <summary>How many places it has once it is Bigger; 0 when it can't be.</summary>
    public int BiggerPlaces { get; init; }

    /// <summary>What making it Bigger costs, and how long that takes in seconds. It stays open meanwhile.</summary>
    public Goods.GoodAmounts BiggerCost { get; init; } = [];
    public int BiggerSeconds { get; init; }
}
