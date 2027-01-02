using Godot;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Roads;

namespace NexusClash.World.Environments;

/// <summary>Editor-authored Hazard of a Storm. <see cref="HazardRecord"/> has the rules in full; an effect whose numbers are 0 isn't there.</summary>
[GlobalClass]
public sealed partial class HazardDefinition : Resource
{
    /// <summary>The stable id it is known by, in lowercase snake_case.</summary>
    [Export] public string Id { get; set; } = string.Empty;
    [Export] public string DisplayName { get; set; } = string.Empty;

    /// <summary>What it does and what helps against it, in a sentence or two.</summary>
    [Export(PropertyHint.MultilineText)] public string Description { get; set; } = string.Empty;

    /// <summary>The id of the kind of cover that keeps it off a place; empty when only being inside helps.</summary>
    [Export] public string CoveredBy { get; set; } = string.Empty;

    /// <summary>What a minute in the open takes off a Unit in a full Storm, in percent of its full HP.</summary>
    [Export] public int HarmPerMinute { get; set; }

    /// <summary>When in the Storm it begins to harm and to slow, in percent of its time.</summary>
    [Export(PropertyHint.Range, "0,99,1")] public int FromPercent { get; set; }

    /// <summary>How fast the living still walk in the open, in percent.</summary>
    [Export(PropertyHint.Range, "1,100,1")] public int LivingWalkPercent { get; set; } = 100;

    /// <summary>In which Storms of a round it comes, from 1; empty for in all of them.</summary>
    [Export] public int[] Turns { get; set; } = [];

    /// <summary>What a minute takes off, on top of that, the living in a world where they carry air or mind the cold.</summary>
    [Export] public int LivingHarmPerMinute { get; set; }

    /// <summary>How far everybody still sees in it, in percent.</summary>
    [Export(PropertyHint.Range, "1,100,1")] public int SightPercent { get; set; } = 100;

    /// <summary>How much of its ground a fire still warms in it unless it burns double, in percent.</summary>
    [Export(PropertyHint.Range, "1,100,1")] public int HearthPercent { get; set; } = 100;

    /// <summary>On when Carts drive on in it, as it only harms people.</summary>
    [Export] public bool SparesCarts { get; set; }

    [ExportGroup("Wind")]
    /// <summary>How much slower a Unit in the open walks against its wind, and faster with it, in percent; 0 for no wind at all.</summary>
    [Export(PropertyHint.Range, "0,90,1")] public int WindWalkPercent { get; set; }
    /// <summary>How far ranged weapons in the open still reach, in percent.</summary>
    [Export(PropertyHint.Range, "1,100,1")] public int WindRangePercent { get; set; } = 100;
    /// <summary>How much of a pile of loose Goods in the open blows away in a minute, in percent.</summary>
    [Export(PropertyHint.Range, "0,100,1")] public int WindLoosePercent { get; set; }

    [ExportGroup("Flood")]
    /// <summary>The marks of timed ground that are closed in its Omen, and those closed while the Storm is on, as masks (<see cref="TimedGroundDefinition"/>). No Flood when the second is 0.</summary>
    [Export] public int FloodOmenClosed { get; set; }
    [Export] public int FloodClosed { get; set; }

    /// <summary>For how long after the Storm they stay closed, in seconds.</summary>
    [Export] public int FloodLingerSeconds { get; set; }

    [ExportGroup("Edge")]
    /// <summary>How near the edge of the Map buildings are harmed, in metres, and what a minute takes off one in a full Storm, in percent of its full HP; 0 for none.</summary>
    [Export] public float EdgeReach { get; set; }
    [Export] public int EdgeHarmPerMinute { get; set; }

    [ExportGroup("Look")]
    /// <summary>What the light and the air are like in an Omen and a Storm that it gives its name to; without one they are the Storm's own.</summary>
    [Export] public ShockLook? OmenLook { get; set; }
    [Export] public ShockLook? StormLook { get; set; }
    /// <summary>Its sign in the ring beside the match clock, when a Storm is called after it.</summary>
    [Export] public StormSign Sign { get; set; }
    [Export] public StormSound Sound { get; set; }

    [ExportGroup("Surge")]
    /// <summary>The time between two overloads of every running power network, in seconds; 0 for none.</summary>
    [Export] public int SurgeEverySeconds { get; set; }
    /// <summary>What one takes off the weakest point of a network in a full Storm, in percent of its full HP.</summary>
    [Export] public int SurgeHarm { get; set; }

    [ExportGroup("Wet")]
    /// <summary>What it does to somebody who wants a dry place; shown only to those who do.</summary>
    [Export(PropertyHint.MultilineText)] public string WetDescription { get; set; } = string.Empty;
    /// <summary>What a minute takes off, on top of that, somebody who wants a dry place.</summary>
    [Export] public int WetHarmPerMinute { get; set; }
    /// <summary>For how long at a time such a one stands still, and how often, in seconds; 0 for never.</summary>
    [Export] public int ShortSeconds { get; set; }
    [Export] public int ShortEverySeconds { get; set; }

    /// <summary>How far a Watchtower without a lit lamp still sees in it, in percent.</summary>
    [Export(PropertyHint.Range, "0,100,1")] public int WatchPercent { get; set; } = 100;

    [ExportGroup("Mud")]
    /// <summary>The kind of road that turns to mud; None for no mud.</summary>
    [Export] public RoadKind MudRoad { get; set; }
    /// <summary>What it leaves of the speed of a Cart.</summary>
    [Export] public float MudCartSpeed { get; set; }
    /// <summary>How long after the Storm it is dry again, in seconds.</summary>
    [Export] public int MudDrySeconds { get; set; }
    /// <summary>What the Weather panel says while such roads are slow.</summary>
    [Export] public string MudText { get; set; } = string.Empty;
    /// <summary>What such roads look like then.</summary>
    [Export] public Material? MudLook { get; set; }
    /// <summary>What marks such roads in the Omen; null for nothing.</summary>
    [Export] public Material? MudOmenLook { get; set; }

    [ExportGroup("Strikes")]
    /// <summary>The time between two strikes, in seconds; 0 for no strikes.</summary>
    [Export] public float StrikeEverySeconds { get; set; }
    /// <summary>How far from where it comes down a strike finds something to hit, in metres.</summary>
    [Export] public float StrikeReach { get; set; }
    /// <summary>How close something taller has to stand to take the strike, in metres.</summary>
    [Export] public float StrikeLoneRadius { get; set; }
    /// <summary>What a strike takes off a building in a full Storm, in percent of its full HP.</summary>
    [Export] public int StrikeBuildingHarm { get; set; }
    /// <summary>What burns of a Deposit it hits in a full Storm, in percent of its full Yield.</summary>
    [Export] public int StrikeDepositHarm { get; set; }
    /// <summary>How far fire goes from a burning Deposit to the next tall one, in metres.</summary>
    [Export] public float FireReach { get; set; }
    /// <summary>How often it goes over to each of those, in percent.</summary>
    [Export] public int FirePercent { get; set; }
    /// <summary>In a world with a fill: how many Deposits burn from one strike at most.</summary>
    [Export] public int FireMost { get; set; }
    /// <summary>There too: how long each of them burns, in seconds.</summary>
    [Export] public float FireSeconds { get; set; }

    public HazardRecord ToRecord() => new()
    {
        Id = new DefinitionId(Id),
        CoveredBy = CoveredBy.Length > 0 ? new DefinitionId(CoveredBy) : null,
        HarmPerMinute = HarmPerMinute,
        WetHarmPerMinute = WetHarmPerMinute,
        FromPercent = FromPercent,
        LivingWalkPercent = LivingWalkPercent,
        Turns = [.. Turns],
        LivingHarmPerMinute = LivingHarmPerMinute,
        SightPercent = SightPercent,
        HearthPercent = HearthPercent,
        SparesCarts = SparesCarts,
        Gale = WindWalkPercent > 0 ? new GaleRecord(WindWalkPercent, WindRangePercent, WindLoosePercent) : null,
        Flood = FloodClosed > 0 ? new FloodRecord(FloodOmenClosed, FloodClosed, FloodLingerSeconds) : null,
        Edge = EdgeReach > 0f ? new EdgeHarmRecord(EdgeReach, EdgeHarmPerMinute) : null,
        Surge = SurgeEverySeconds > 0 ? new SurgeRecord(SurgeEverySeconds, SurgeHarm) : null,
        ShortSeconds = ShortSeconds,
        ShortEverySeconds = ShortEverySeconds,
        WatchPercent = WatchPercent,
        Mud = MudRoad != RoadKind.None ? new MudRecord(MudRoad, MudCartSpeed, MudDrySeconds) : null,
        Strikes = StrikeEverySeconds > 0f
            ? new StrikesRecord { EverySeconds = StrikeEverySeconds, Reach = StrikeReach, LoneRadius = StrikeLoneRadius, BuildingHarm = StrikeBuildingHarm, DepositHarm = StrikeDepositHarm, FireReach = FireReach, FirePercent = FirePercent, FireMost = FireMost, FireSeconds = FireSeconds }
            : null,
    };
}

/// <summary>What a Storm looks like in the ring of the HUD.</summary>
public enum StormSign
{
    /// <summary>A cloud, with lightning once it is on.</summary>
    Cloud = 0,

    /// <summary>The sun with a ring of fire.</summary>
    Sun = 1,

    /// <summary>Lines of dust in the wind.</summary>
    Dust = 2,
}

/// <summary>What a Hazard sounds like while its Storm is on, as it breaks and in its Omen.</summary>
public enum StormSound
{
    None = 0,
    Rain = 1,
    Wind = 2,

    /// <summary>Clicks in the Omen, faster and faster, and a hum in the light.</summary>
    Flare = 3,
}
