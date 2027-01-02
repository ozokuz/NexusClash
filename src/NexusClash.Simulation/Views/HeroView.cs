using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Heroes;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Views;

/// <summary>What is done to a Unit now, for everyone who sees it.</summary>
[System.Flags]
public enum UnitConditionFlags : ulong
{
    None = 0,
    MovesFaster = 1,
    MovesSlower = 1 << 1,

    /// <summary>It blocks every shot.</summary>
    Blocking = 1 << 2,

    /// <summary>It has another job for a while.</summary>
    Mustered = 1 << 3,

    /// <summary>A Hero that stands as a wall.</summary>
    Wall = 1 << 4,

    /// <summary>Another Unit drags it.</summary>
    Pulled = 1 << 5,
    AttacksFaster = 1 << 6,
    AttacksSlower = 1 << 7,
    DealsMoreDamage = 1 << 8,
    DealsLessDamage = 1 << 9,
    TakesLessDamage = 1 << 10,
    TakesMoreDamage = 1 << 11,

    /// <summary>It can't move, attack, work or cast.</summary>
    Stunned = 1 << 12,

    /// <summary>It can't cast.</summary>
    Silenced = 1 << 13,

    /// <summary>One Side deals more damage to it.</summary>
    Marked = 1 << 14,

    /// <summary>It has armour left, as much as its view says.</summary>
    Armoured = 1 << 15,

    /// <summary>It is being pushed.</summary>
    Pushed = 1 << 16,

    /// <summary>It is in the air and can't act until it lands.</summary>
    Leaping = 1 << 17,

    /// <summary>It can't fall below 1 HP.</summary>
    Undying = 1 << 18,

    /// <summary>It and one enemy can only attack each other.</summary>
    Challenged = 1 << 19,

    /// <summary>It gathers or builds faster.</summary>
    WorksFaster = 1 << 20,

    /// <summary>A Hero that drums and can't attack meanwhile.</summary>
    Drumming = 1 << 21,

    /// <summary>It carries Goods it stole.</summary>
    CarriesStolenGoods = 1 << 22,

    /// <summary>It fights better, as a building of its Side is near. Only its own Team is told: an enemy may not know of that building.</summary>
    OnHomeGround = 1 << 23,

    /// <summary>It sees no further than its view says.</summary>
    SeesLess = 1 << 24,

    /// <summary>It lives through its next strike, which would kill it.</summary>
    SurvivesStrike = 1 << 25,

    /// <summary>It is drawn larger.</summary>
    Enlarged = 1 << 26,

    /// <summary>The next hit on it does nothing.</summary>
    IgnoresNextHit = 1 << 27,

    /// <summary>It must attack a Hero near it, and its Orders wait.</summary>
    Taunted = 1 << 28,

    /// <summary>A Hero that turns the next hit away.</summary>
    OnGuard = 1 << 29,

    /// <summary>Its battery is empty: it stands where it stopped until somebody helps it.</summary>
    Flat = 1 << 30,

    /// <summary>It went without its meal for too long and works slower. Only its own Team is told.</summary>
    Hungry = 1u << 31,

    /// <summary>It is hurt: it walks slowly and does no work until it has rested.</summary>
    Hurt = 1ul << 32,

    /// <summary>It stopped for lack of care, not for its battery, and goes on once its Side does better.</summary>
    Seized = 1ul << 33,

    /// <summary>It is in the air above woods and rock fields, and sees over them.</summary>
    Aloft = 1ul << 34,

    /// <summary>It has a post at a building and comes back to it.</summary>
    Posted = 1ul << 41,

    /// <summary>It is one of the boats of a people and has Goods aboard.</summary>
    Laden = 1ul << 50,

    /// <summary>It is an animal somebody has shorn, and its coat hasn't grown back.</summary>
    Shorn = 1ul << 51,
}

/// <summary>What goes on at a building now for everyone who sees it: what Heroes' abilities do to it, its Crank and its field.</summary>
[System.Flags]
public enum BuildingConditionFlags : uint
{
    None = 0,

    /// <summary>It works faster.</summary>
    Bursting = 1,

    /// <summary>It rests after having worked faster.</summary>
    Resting = 2,

    /// <summary>It loses no HP and does no work.</summary>
    Braced = 4,

    /// <summary>Its player has its Crank on.</summary>
    Cranked = 8,

    /// <summary>A Hero Cranked it for a while: it works faster without wearing down.</summary>
    Kicked = 16,

    /// <summary>An enemy Hero takes this building or Construction site apart.</summary>
    Stripped = 32,

    /// <summary>It counts as touching more neighbours than it does.</summary>
    ExtraNeighbours = 64,

    /// <summary>An enemy Hero broke it: it does nothing until it is back at full HP.</summary>
    Broken = 128,

    /// <summary>The next batch it finishes gives nothing. Only the Team that saw to that is told, never its owner.</summary>
    Spoiled = 256,

    /// <summary>Its field is tired and gives less until it has rested.</summary>
    TiredField = 512,

    /// <summary>It smokes, for all to see: a Charcoal clamp that burns.</summary>
    Smokes = 1024,

    /// <summary>An HQ that is closed until it has its next Tier: it stores nothing, heals nobody and shelters nobody.</summary>
    ClosedForTier = 2048,

    /// <summary>It makes air to breathe or keeps a fire, and has nothing left for that.</summary>
    NoAir = 1 << 19,

    /// <summary>Somebody learns something in there: its lamps are lit.</summary>
    Studies = 1 << 20,

    /// <summary>Something out of a Glade keeps it from working for a while.</summary>
    HeldUp = 1 << 24,

    /// <summary>It is a lamp that a people wanted, and it burns.</summary>
    Shines = 1 << 27,

    /// <summary>Its fire won't burn double in a Storm, and then warms less ground. Another Team sees that only while it does.</summary>
    FireLow = 1 << 28,

    /// <summary>It stands in the cold and works slower.</summary>
    Cold = 1 << 29,

    /// <summary>It is frozen shut until it has thawed.</summary>
    Frozen = 1 << 30,

    /// <summary>It stands on stilts and works while its ground is closed.</summary>
    OnStilts = 1 << 12,

    /// <summary>Its ground is closed, and it does nothing until that opens.</summary>
    OnClosedGround = 1u << 31,
}

/// <summary>A Side's Hero as the Side itself (or a spectator) knows it.</summary>
/// <param name="Unit">The live Hero; none while it is dead or the Side never had one.</param>
/// <param name="Definition">Which Hero it is, on foot too; null without one.</param>
/// <param name="Inside">The building it is inside; none while it stands on the ground or is away.</param>
/// <param name="RespawnSeconds">Seconds until a finished Hero building brings one for free.</param>
public sealed record SideHeroView(EntityId Unit, DefinitionId? Definition, EntityId Inside, float RespawnSeconds)
{
    /// <summary>Seconds until it is back from the Deposit it flew to (<see cref="FetchFromDeposit"/>); 0 while it isn't away.</summary>
    public float AwaySeconds { get; init; }

    public bool IsAlive => !Unit.IsNone;
}

/// <summary>The Hero part of a Unit: the seconds until each of its abilities can be used again, in the order of <see cref="AbilitySlot"/>.</summary>
/// <param name="Hero">The Hero whose abilities they are, which on foot is another definition than the Unit's.</param>
/// <param name="GoodsToRebuild">How many Goods it still needs to get the body it left back; 0 while it has it.</param>
public sealed record HeroUnitView(ValueList<float> Cooldowns, DefinitionId Hero, int GoodsToRebuild = 0)
{
    /// <summary>
    /// What the choices of its ability stand for now, in order, where the match decides that (<see cref="ChangeOath"/>). Only for its own
    /// Side and Spectators; empty when there is nothing to choose now.
    /// </summary>
    public ValueList<DefinitionId> Choices { get; init; } = [];

    /// <summary>What it cast last, while another cast is still stronger for it (<see cref="Simulation.Definitions.Rhythm"/>); null otherwise.</summary>
    public AbilitySlot? RhythmSlot { get; init; }

    /// <summary>How long that still goes for.</summary>
    public float RhythmSeconds { get; init; }

    /// <summary>How much stronger any other cast would be now, 0.2 for 20%.</summary>
    public float RhythmBonus { get; init; }

    /// <summary>What it smelled last (<see cref="DeliveryScent"/>), in Seat order of the Sides. Only for its own Side and Spectators.</summary>
    public ValueList<ScentView> Scents { get; init; } = [];

    /// <summary>How much more its next hit on the enemy it hit last does (<see cref="GrowingHits"/>); 0 once it starts anew.</summary>
    public int HitBonus { get; init; }

    /// <summary>How much stronger a cast of <paramref name="slot"/> would be now, 0.2 for 20%.</summary>
    public float BonusOf(AbilitySlot slot) => RhythmSlot is AbilitySlot last && last != slot ? RhythmBonus : 0f;

    public float CooldownOf(AbilitySlot slot) => (int)slot >= 0 && (int)slot < Cooldowns.Count ? Cooldowns[(int)slot] : 0f;
}

/// <summary>
/// What a Hero building's Team knows of its Side's Hero: whether it lives, the seconds until it
/// comes for free, and what reviving it now costs (null to an ally: a Side's Goods are its own).
/// </summary>
public sealed record HeroHomeView(bool IsHeroAlive, float RespawnSeconds, GoodAmounts? ReviveCost);

/// <summary>Where the most Goods went of an enemy <paramref name="Side"/>, and which Good that was. Which building stands there and how much it was stays hidden.</summary>
public sealed record ScentView(SideId Side, Vector3 Position, DefinitionId Good);

/// <summary>A storm, a portal's mouth, a barrel or burning ground (<see cref="AbilityArea"/>) the viewer's Team made or sees, a trap it laid, or a bomb or swarm it sees.</summary>
/// <param name="Carrier">The Unit a bomb sticks to or a swarm follows; none for one that lies on the ground, and for any other.</param>
public sealed record AbilityAreaView(EntityId Id, SideId Side, DefinitionId Ability, Vector3 Position, float SecondsLeft, EntityId Carrier = default)
{
    /// <summary>Which way a long area lies, as a Unit's yaw; 0 for a round one.</summary>
    public float Yaw { get; init; }

    /// <summary>How long nothing sets off a trap yet; 0 for any other.</summary>
    public float SecondsUntilReady { get; init; }

    /// <summary>How long it is, with <see cref="Position"/> in its middle; 0 for a round one.</summary>
    public float Length { get; init; }
}
