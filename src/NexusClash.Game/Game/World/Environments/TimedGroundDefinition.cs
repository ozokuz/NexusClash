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
    };
}
