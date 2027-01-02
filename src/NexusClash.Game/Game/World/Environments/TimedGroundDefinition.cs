using System.Linq;
using Godot;
using NexusClash.Simulation.Definitions;
using NexusClash.Systems.Goods;

namespace NexusClash.World.Environments;

/// <summary>Editor-authored: ground that opens and closes by a clock, such as mud under a tide. <see cref="TimedGroundRecord"/> has the rules in full. A mask has the bit <c>mark - 1</c> for each mark that is closed.</summary>
[GlobalClass]
public sealed partial class TimedGroundDefinition : Resource
{
    /// <summary>How long each turn of the clock lasts, in seconds.</summary>
    [Export] public int[] TurnSeconds { get; set; } = [];

    /// <summary>The marks that are closed in each turn, as masks.</summary>
    [Export] public int[] TurnClosed { get; set; } = [];

    /// <summary>How long before ground closes everybody is told, in seconds.</summary>
    [Export] public int WarnSeconds { get; set; }

    /// <summary>How much of the HP it has left whoever is out there loses, in percent.</summary>
    [Export(PropertyHint.Range, "0,100,1")] public int HarmPercent { get; set; }

    /// <summary>With how much time to spare people at work are back, in seconds.</summary>
    [Export] public int SpareSeconds { get; set; }

    /// <summary>The Maps for it.</summary>
    [Export] public TimedLandDefinition? Land { get; set; }

    [ExportGroup("Stilts")]
    /// <summary>What stilts under a building cost, by Good id; empty where there are none.</summary>
    [Export] public Godot.Collections.Dictionary<string, int> StiltsCost { get; set; } = [];

    /// <summary>How long a building is closed for them, in seconds.</summary>
    [Export] public int StiltsSeconds { get; set; }

    /// <summary>The marks that may close under a building on stilts, as a mask.</summary>
    [Export] public int StiltsWithstand { get; set; }

    [ExportGroup("Keel")]
    /// <summary>The id of the Good whose Deposits hold an island up; empty where none falls.</summary>
    [Export] public string KeelGood { get; set; } = string.Empty;

    /// <summary>With less than how much of it left nobody builds on the island any more, in percent.</summary>
    [Export(PropertyHint.Range, "0,100,1")] public int LeansBelowPercent { get; set; }

    [ExportGroup("Burning")]
    /// <summary>True for ground that burns when it closes: what stands there is lost (<see cref="BurnRecord"/>).</summary>
    [Export] public bool Burns { get; set; }

    /// <summary>For how long lava runs along its channel until all of it is full, and how long before that each Side is told of its people there, in seconds.</summary>
    [Export] public int FlowSeconds { get; set; }
    [Export] public int AlarmSeconds { get; set; }

    /// <summary>What its Deposits hold once it has cooled, in percent of their usual Yield; 0 for what was left in them.</summary>
    [Export] public int RenewPercent { get; set; }

    /// <summary>How far beside it nothing needs fuel, in metres.</summary>
    [Export] public float HeatReach { get; set; }

    /// <summary>What it costs to shut the gate of a channel, by Good id, how long somebody has to stand there, in seconds, and how near, in metres; no gates without a time.</summary>
    [Export] public Godot.Collections.Dictionary<string, int> GateCost { get; set; } = [];
    [Export] public int GateSeconds { get; set; }
    [Export] public float GateReach { get; set; }

    /// <summary>What stands at a gate; its child "Shut" only shows while the gate is shut.</summary>
    [Export] public PackedScene? GateScene { get; set; }

    [ExportGroup("Words")]
    /// <summary>What the clock is called, such as "Tide".</summary>
    [Export] public string ClockName { get; set; } = string.Empty;

    /// <summary>What it says while the clock has all its ground open, and while some of it is closed.</summary>
    [Export] public string OpenText { get; set; } = string.Empty;
    [Export] public string ClosedText { get; set; } = string.Empty;

    /// <summary>What the next change is called when ground closes and when it opens, and what a Storm does to it.</summary>
    [Export] public string ClosesText { get; set; } = string.Empty;
    [Export] public string OpensText { get; set; } = string.Empty;
    [Export] public string StormText { get; set; } = string.Empty;

    /// <summary>What happened to those who were out there: "3 of your people were washed ashore".</summary>
    [Export] public string CaughtText { get; set; } = "washed ashore";

    /// <summary>What the ground with each mark is called where several close at different times, such as "the middle channel"; empty where that needs no name. Those after the last are called like it.</summary>
    [Export] public string[] MarkNames { get; set; } = [];

    /// <summary>What it does and how to live with it, in a few sentences.</summary>
    [Export(PropertyHint.MultilineText)] public string Description { get; set; } = string.Empty;

    [ExportGroup("Look")]
    /// <summary>What lies on ground that closes, and what covers it while it is closed.</summary>
    [Export] public Material? OpenLook { get; set; }
    [Export] public Material? ClosedLook { get; set; }

    public TimedGroundRecord ToRecord() => new()
    {
        Turns = [.. TurnSeconds.Zip(TurnClosed, (seconds, closed) => new GroundTurn(seconds, closed))],
        WarnSeconds = WarnSeconds,
        HarmPercent = HarmPercent,
        SpareSeconds = SpareSeconds,
        Land = Land?.ToRecord(),
        Stilts = StiltsCost.Count > 0 ? new StiltsRecord(AuthoredGoods.ToAmounts(StiltsCost), StiltsSeconds, StiltsWithstand) : null,
        Keel = KeelGood.Length > 0 ? new KeelRecord(new DefinitionId(KeelGood), LeansBelowPercent) : null,
        Burn = Burns ? new BurnRecord(RenewPercent, HeatReach, FlowSeconds, AlarmSeconds, GateSeconds > 0 ? new GroundGatesRecord(AuthoredGoods.ToAmounts(GateCost), GateSeconds, GateReach) : null) : null,
    };
}
