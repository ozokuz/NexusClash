using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;

namespace NexusClash.Simulation.Views;

/// <summary>The Glades as a viewer knows them; a match without any has none of this.</summary>
/// <param name="All">Every Glade of the Map, in entity-id order: where they are is no secret.</param>
/// <param name="Guests">Who lives on whose steps until there is one more home, as far as the viewer sees those steps.</param>
/// <param name="Grudges">The kinds of people that don't talk to the viewer's Side any more; empty for a Spectator.</param>
public sealed record GladesView(ValueList<GladeView> All, ValueList<GladeGuestView> Guests, ValueList<DefinitionId> Grudges)
{
    /// <summary>The way beside the plain one in which crews of the viewer's Side can deal with a Glade; null while they know none.</summary>
    public GladeWayView? Way { get; init; }

    /// <summary>True when Workers of the viewer's Side hear all that is inside a closed Glade.</summary>
    public bool HearsAll { get; init; }

    /// <summary>The guardians of Glades that the viewer's Team keeps; all of them for a Spectator.</summary>
    public ValueList<GuardianView> Guardians { get; init; } = [];

    /// <summary>What was taken out of a Glade and lies or is carried where the viewer knows of it.</summary>
    public ValueList<GladeBurdenView> Burdens { get; init; } = [];

    /// <summary>The Sides that did the viewer's harm which the court on the Map could judge, the worst first, each with how many Goods or hundredths of a Credit it was.</summary>
    public ValueList<CourtCaseView> Cases { get; init; } = [];

    /// <summary>Until the viewer's own one in the chair of a court may forbid all attacks again; null when it has nobody there.</summary>
    public float? ChairSeconds { get; init; }

    /// <summary>For how long all attacks are still forbidden; 0 when they aren't.</summary>
    public float TruceSeconds { get; init; }

    /// <summary>Where everything stands still; everybody sees that.</summary>
    public ValueList<StoppedTimeView> StoppedTimes { get; init; } = [];

    /// <summary>Every star, bound, loose or in a lantern; everybody sees those.</summary>
    public ValueList<StarView> Stars { get; init; } = [];

    /// <summary>The stretches between two lamps that burn, where everybody walks faster. Light is seen from far away.</summary>
    public ValueList<LitWayView> LitWays { get; init; } = [];

    /// <summary>Every giant that is up, and in open Glades those that sleep; everybody sees where they look.</summary>
    public ValueList<GiantView> Giants { get; init; } = [];

    public GladeView? Find(EntityId id)
    {
        foreach (GladeView glade in All)
        {
            if (glade.Id == id)
            {
                return glade;
            }
        }

        return null;
    }
}

/// <summary>What <paramref name="Technology"/> taught the crews of a Side (<see cref="AddGladeWay"/>).</summary>
public sealed record GladeWayView(DefinitionId Technology, int TimePercent, int Choices, int RewardPercent, bool IsFree, bool Wakes);

/// <summary>A guardian that <paramref name="Side"/> keeps.</summary>
/// <param name="Post">The building it holds.</param>
/// <param name="Meal">What it eats at a time; null for one that lives on power.</param>
/// <param name="Power">How much power it wants.</param>
/// <param name="SecondsLeft">Until it turns on its post if nobody feeds it; null while it isn't hungry.</param>
public readonly record struct GuardianView(EntityId Unit, DefinitionId Definition, SideId Side, EntityId Post, GoodAmount? Meal, int Power, float? SecondsLeft);

/// <summary>Somebody from a Glade on the steps of <paramref name="Side"/>'s HQ.</summary>
public readonly record struct GladeGuestView(SideId Side, DefinitionId Guest);

/// <summary>One Glade. What the viewer doesn't know is null.</summary>
/// <param name="Cells">How many Build grid cells it is wide and deep, with its Cover.</param>
/// <param name="Ring">How many cells thick its Cover is.</param>
/// <param name="Danger">How many white stones stand at its edge.</param>
/// <param name="Sign">The second sign.</param>
/// <param name="Content">What is inside, exactly.</param>
/// <param name="Gone">The cells of the Cover the viewer knows to be gone, as <see cref="CoverScreen"/> numbers them.</param>
/// <param name="IsOpen">True when the viewer knows a way in.</param>
public sealed record GladeView(EntityId Id, Vector3 Position, int Cells, int Ring, DefinitionId Cover, GladeDanger? Danger, DefinitionId? Sign, GladeContentView? Content, ValueList<int> Gone, bool IsOpen)
{
    /// <summary>What else one notices at the edge, for whoever knows the <see cref="Sign"/>: something about it is different. Null when nothing is.</summary>
    public DefinitionId? Hint { get; init; }

    /// <summary>True when one of the white stones lies in the grass, for whoever knows the <see cref="Danger"/>: one fewer stands.</summary>
    public bool HasFallenStone { get; init; }

    /// <summary>The lanes of the viewer's Team that aren't done.</summary>
    public ValueList<GladeLaneView> Lanes { get; init; } = [];

    /// <summary>The Camps in it, for whoever sees them now.</summary>
    public ValueList<GladeCampView> Camps { get; init; } = [];

    /// <summary>How the gate in its Cover is, as far as the viewer knows.</summary>
    public GladeGate Gate { get; init; }

    /// <summary>Its call for Survey parties; null while it isn't called and in a mode without them.</summary>
    public GladeCallView? Call { get; init; }

    /// <summary>How long nobody gets through its lanes at most; 0 while they are free.</summary>
    public float ShutSeconds { get; init; }

    /// <summary>The Sides that answer with force now, for whoever sees it.</summary>
    public ValueList<GladeForceView> Forces { get; init; } = [];

    public Vector2 Size => new(Cells * BuildGrid.CellSize);

    /// <summary>The Cover as the viewer knows it.</summary>
    public CoverScreen Screen()
    {
        CoverScreen screen = new(Position, Cells, Ring);
        foreach (int cell in Gone)
        {
            screen.Set(cell, false);
        }

        return screen;
    }
}

/// <summary>What is inside a Glade.</summary>
/// <param name="Answers">What was chosen, and by whom.</param>
/// <param name="SecondsLeft">Until its clock runs out; null without one.</param>
/// <param name="HasClockRun">True once it did.</param>
/// <param name="HasCentre">True while what stood in its middle still does.</param>
/// <param name="KeepsPerMille">What Choices still give here, in thousandths.</param>
/// <param name="IsOver">True once nothing is left to choose.</param>
public sealed record GladeContentView(
    DefinitionId Id, ValueList<GladeChoiceView> Choices, ValueList<GladeAnswer> Answers, float? SecondsLeft, bool HasClockRun, bool HasCentre, int KeepsPerMille, bool IsOver)
{
    /// <summary>What it is put together from, by id; none of it for a Glade that is whole.</summary>
    public GladeParts Parts { get; init; }

    /// <summary>The Glade that is one with it; none for most.</summary>
    public EntityId Twin { get; init; }

    /// <summary>Until its Cover closes again; null when it doesn't.</summary>
    public float? CloseSeconds { get; init; }

    /// <summary>The Perilous Glade that what is inside shows the way to; none when it shows none.</summary>
    public EntityId PointsTo { get; init; }

    /// <summary>True while it is open and doesn't know it: its clock stands until somebody is loud there.</summary>
    public bool IsAsleep { get; init; }

    /// <summary>How near to waking what sleeps there is, in thousandths; null when nothing does.</summary>
    public int? Unrest { get; init; }
}

/// <summary>A Choice as it is on this Map.</summary>
/// <param name="Price">What it costs for a Side alone.</param>
/// <param name="Blocked">Why the viewer's Side can't choose it whatever it brings; none when it can.</param>
public readonly record struct GladeChoiceView(DefinitionId Id, ValueList<GoodAmount> Price, OrderRejection Blocked)
{
    /// <summary>How long the crew it takes works for it here, in seconds.</summary>
    public int Seconds { get; init; }

    /// <summary>The same for the way its crews have learned (<see cref="GladesView.Way"/>).</summary>
    public OrderRejection BlockedByWay { get; init; }

    /// <summary>The technology it would teach the viewer's Side now, or make cheaper; null for none.</summary>
    public DefinitionId? Lesson { get; init; }

    /// <summary>Who put down how much for it so far, where Sides pay together (<see cref="GladeChoiceRecord.LeastShare"/>).</summary>
    public ValueList<GladePayment> Payments { get; init; } = [];
}

/// <summary>An answer by force that is being given.</summary>
/// <param name="FilledPerMille">How far it is.</param>
/// <param name="Fighters">How many stand there.</param>
public readonly record struct GladeForceView(SideId Side, DefinitionId Choice, int FilledPerMille, int Fighters);

/// <summary>Something out of a Glade that takes both arms to carry.</summary>
/// <param name="Side">Who has it or was the last to have it.</param>
/// <param name="Carrier">Who carries it now; none while it lies somewhere.</param>
/// <param name="At">The building it lies at; none when it lies anywhere else.</param>
/// <param name="HatchSeconds">Until it hatches; null when it doesn't.</param>
public readonly record struct GladeBurdenView(EntityId Id, DefinitionId Kind, EntityId Glade, SideId Side, EntityId Carrier, Vector3 Position, EntityId At, float? HatchSeconds)
{
    /// <summary>True while somebody of the viewer's own Team is on the way to pick it up.</summary>
    public bool IsFetched { get; init; }

    /// <summary>True for a Relic that works for its owner now.</summary>
    public bool IsAtWork { get; init; }

    /// <summary>True for a Relic that anybody may buy.</summary>
    public bool IsForSale { get; init; }

    /// <summary>Until a Relic can be used again; 0 when it can.</summary>
    public float RestSeconds { get; init; }

    /// <summary>True while somebody of another Side takes it out of its building.</summary>
    public bool IsBeingStolen { get; init; }

    /// <summary>True for a Relic that doesn't work as the viewer's Team wrapped it up. Its owner isn't told, so this never says so to them.</summary>
    public bool IsWrapped { get; init; }
}

/// <summary>A lane somebody is opening.</summary>
/// <param name="Cells">The cells left to take away, the next first.</param>
/// <param name="Done">How many are gone already.</param>
/// <param name="IsPaid">True once what it costs was brought.</param>
public readonly record struct GladeLaneView(SideId Side, DefinitionId Opening, ValueList<int> Cells, int Done, bool IsPaid);

/// <summary>The Camp of a Side.</summary>
/// <param name="FilledPerMille">How full its bar is.</param>
/// <param name="Crew">How many work there.</param>
/// <param name="Needs">What has to lie there for the rest of the bar.</param>
/// <param name="Partner">The Side it shares its Choice with.</param>
public readonly record struct GladeCampView(EntityId Building, SideId Side, DefinitionId? Choice, int FilledPerMille, int Crew, ValueList<GoodAmount> Needs, SideId? Partner)
{
    /// <summary>True when its crew works in the way it has learned.</summary>
    public bool IsByWay { get; init; }

    /// <summary>True when it works for something that the viewer's people can't make out. Then <see cref="Choice"/> is null.</summary>
    public bool IsPuzzling { get; init; }
}

/// <summary>A Glade that is called for Survey parties.</summary>
/// <param name="SecondsToCall">Until parties set off; 0 from then on.</param>
/// <param name="SecondsLeft">Until the last can arrive.</param>
/// <param name="OpenedPerMille">How far the first there is with opening it.</param>
/// <param name="Way">The shorter way a party the viewer sends now would take; null without one.</param>
/// <param name="Parties">Those on their way or there: who is there first, in the order they came.</param>
public sealed record GladeCallView(float SecondsToCall, float SecondsLeft, int OpenedPerMille, SurveyWayView? Way, ValueList<SurveyPartyView> Parties);

/// <summary>A way of <paramref name="Side"/> on which a Survey party goes <paramref name="PerMille"/> thousandths as fast, for <paramref name="Toll"/> Credits.</summary>
public sealed record SurveyWayView(SideId Side, int PerMille, int Toll);

/// <summary>A Survey party. Everybody sees what is on its cart.</summary>
/// <param name="TurnSeconds">How long it has left to choose; null while it isn't its turn.</param>
public readonly record struct SurveyPartyView(SideId Side, EntityId Unit, DefinitionId Good, int Load, bool HasArrived, float? TurnSeconds);

/// <summary>What <paramref name="By"/> did to the viewer's Side that a court could judge: so many Goods, or hundredths of a Credit where Goods can't be stolen.</summary>
public readonly record struct CourtCaseView(SideId By, int Amount);

/// <summary>A star, or a spark of one.</summary>
public readonly record struct StarView(Vector3 Position, StarKind Kind);

/// <summary>The straight way between two lamps that burn.</summary>
public readonly record struct LitWayView(Vector3 From, Vector3 To);

/// <summary>A giant at <paramref name="Position"/> that walks, or would walk, straight to <paramref name="End"/>, where the Map ends.</summary>
/// <param name="Seconds">Until it sets off; 0 while it walks and null while it sleeps.</param>
public readonly record struct GiantView(Vector3 Position, Vector3 End, float? Seconds);

/// <summary>A circle in which everything stands still for so long.</summary>
public readonly record struct StoppedTimeView(Vector3 Position, float Radius, float SecondsLeft);
