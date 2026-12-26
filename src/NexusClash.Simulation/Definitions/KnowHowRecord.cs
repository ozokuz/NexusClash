using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Definitions;

/// <summary>
/// What makes a building work in a way of its own, such as a pit under an empty Deposit. It belongs to the building and not to the technology that opens it, so a Faction can have
/// such a building without any research. Each part is null for a building without it.
/// </summary>
public sealed record KnowHowRecord
{
    public PitRecord? Pit { get; init; }
    public CatcherRecord? Catcher { get; init; }
    public SounderRecord? Sounder { get; init; }
    public BorderRecord? Border { get; init; }
    public FurnaceRecord? Furnace { get; init; }
    public RockChargeRecord? RockCharge { get; init; }
    public LinkRecord? Link { get; init; }
    public WeatherEngineRecord? Engine { get; init; }
    public RoofRecord? Roof { get; init; }
    public CropRecord? Crop { get; init; }

    /// <summary>How many fighters can have a post there (<see cref="PostFighters"/>); 0 for any other building.</summary>
    public int PostPlaces { get; init; }

    /// <summary>True for a table where a Side calls all others to a vote (<see cref="CallAssembly"/>).</summary>
    public bool HoldsAssembly { get; init; }

    /// <summary>True for a tent and the like: whoever takes it apart gets back all it cost.</summary>
    public bool PacksUp { get; init; }
}

/// <summary>
/// A pit goes on where a Deposit is used up: it stands over an empty one, and each of its recipes is for one Good of those (<see cref="FactoryRecipeRecord.OnDeposit"/>).
/// It needs props in its In-tray or in use from the first that came on. Without any it shakes, and then it falls in and nobody can dig there again.
/// </summary>
/// <param name="Props">The Good that holds the roof up, which each of its recipes takes some of.</param>
/// <param name="FallsInAfterSeconds">How long it stands without any.</param>
public sealed record PitRecord(DefinitionId Props, int FallsInAfterSeconds);

/// <summary>
/// A furnace that may never go cold. From its first batch on it needs the fuel of its recipe in its In-tray or in use. Without any it cracks and is lost. A fire with fuel but nothing to melt waits,
/// and burns none.
/// </summary>
/// <param name="CracksAfterSeconds">How long it stays warm without any.</param>
public sealed record FurnaceRecord(int CracksAfterSeconds);

/// <summary>
/// A charge is set beside a rock and goes off as soon as it is finished: the rock is gone for good, and where it stood lies a pile. A rock is an Obstacle no longer than
/// <paramref name="LargestRock"/>; the ridges that part a Map are longer, and nothing moves them or a Cliff.
/// </summary>
/// <param name="Reach">How far from the rock it may lie, in metres.</param>
/// <param name="LargestRock">The longest side of what it can blow up, in metres.</param>
/// <param name="Powders">What it is made of: one of these, the first that the Side has enough of (<see cref="Buildings.BuildBill"/>). A match has those whose Good it has.</param>
/// <param name="Leaves">What the pile is made of. It is left out of a match without that Good.</param>
public sealed record RockChargeRecord(float Reach, float LargestRock, GoodAmounts Powders, GoodAmount Leaves);

/// <summary>
/// Buildings of this kind mark a border: a line runs from each to the next of its Side, in the order they were placed, and everybody knows of it. A Side is told when a rival crosses its line
/// where it can see that.
/// </summary>
/// <param name="Reach">How far apart two of them can stand with a line between them, in metres.</param>
/// <param name="QuietSeconds">For how long after a warning the same rival causes no other.</param>
public sealed record BorderRecord(float Reach, int QuietSeconds);

/// <summary>
/// A machine that meddles with the next Storm, for everybody (<see cref="Weather.WeatherLever"/>). A Side pulls one lever for each Storm, before it breaks, and the machine needs all its power for that.
/// </summary>
/// <param name="DelaySeconds">How much later a Storm comes that is held back.</param>
/// <param name="WorsePercent">How much stronger it is in the half of the Map that somebody chose.</param>
public sealed record WeatherEngineRecord(int DelaySeconds, int WorsePercent);

/// <summary>
/// A roof of glass on posts: it stands over whatever is there, so people, roads and other buildings have the ground under it, and no other roof does. What it covers is its
/// <see cref="BuildingRecord.Covers"/>; that takes work, so it lasts while the building has all its power and its glass is whole.
/// </summary>
/// <param name="WholeFromPercent">How many of its HP it needs for whole glass, in percent. Below that it covers nothing until somebody mends it.</param>
public sealed record RoofRecord(int WholeFromPercent);

/// <summary>
/// A field of something that grows only while a Storm is on, and only where the Storm gets to it. All of it is ripe when the Storm is over: it lies in the building's Out-tray, where
/// anybody can fetch it, and rots there. It comes up again by itself with the next Storm.
/// </summary>
/// <param name="Good">What it bears.</param>
/// <param name="Yield">How much of it after a whole Storm; after part of one it is less.</param>
/// <param name="KeepsSeconds">How long the ripe crop lies there before it rots. What reached a store by then keeps.</param>
public sealed record CropRecord(DefinitionId Good, int Yield, int KeepsSeconds);

/// <summary>
/// A catcher keeps some of what a Storm brings: the power of Lightning and Flares, or a Good out of rain. It keeps no more than fits, and only as long as the Storm lasts. Before that somebody
/// has to empty it by hand, into the building's store of power or its Out-tray.
/// </summary>
public sealed record CatcherRecord
{
    /// <summary>What it keeps of the rain; null for one that keeps power.</summary>
    public DefinitionId? Good { get; init; }

    /// <summary>How much fits in it until somebody empties it: pieces of its Good, or power for one second.</summary>
    public int Room { get; init; }

    /// <summary>What one strike brings in a full Storm.</summary>
    public int PerStrike { get; init; }

    /// <summary>What a minute of a full Storm brings that overloads power networks (<see cref="HazardRecord.Surge"/>).</summary>
    public int PerSurgeMinute { get; init; }

    /// <summary>What a minute of full rain brings (<see cref="HazardRecord.WetHarmPerMinute"/>).</summary>
    public int PerRainMinute { get; init; }

    /// <summary>From how far it draws strikes, in metres. A full one draws them too, but they hit what stands around it.</summary>
    public float DrawsFrom { get; init; }

    /// <summary>How long somebody takes to empty it.</summary>
    public int EmptySeconds { get; init; }

    /// <summary>True where the Storms of a world bring anything it keeps.</summary>
    public bool CatchesIn(StormRecord? storm)
    {
        foreach (HazardRecord hazard in storm?.Hazards ?? [])
        {
            if ((PerStrike > 0 && hazard.Strikes != null) || (PerSurgeMinute > 0 && hazard.Surge != null) || (PerRainMinute > 0 && hazard.WetHarmPerMinute > 0))
            {
                return true;
            }
        }

        return false;
    }
}
