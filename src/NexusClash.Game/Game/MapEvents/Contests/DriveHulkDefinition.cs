using System.Linq;
using Godot;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Contests;
using NexusClash.Systems.Goods;

namespace NexusClash.MapEvents.Contests;

/// <summary>A machine to fire together and drive alone. <see cref="DriveHulk"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class DriveHulkDefinition : FieldContestDefinition
{
    /// <summary>What it burns, by the ids of the Goods.</summary>
    [Export] public string[] Fuels { get; set; } = [];

    /// <summary>How much of them, whichever it is, fills its boiler.</summary>
    [Export] public int Fuel { get; set; }
    [Export] public int PerTrip { get; set; }

    /// <summary>How long its driver has to say where it goes.</summary>
    [Export] public int DrawSeconds { get; set; }

    /// <summary>How many places it goes to at most.</summary>
    [Export] public int MostLegs { get; set; }
    [Export] public int WalkSeconds { get; set; }

    /// <summary>In metres a second.</summary>
    [Export] public float Speed { get; set; }

    /// <summary>How near its way a building is in it, in metres.</summary>
    [Export] public float Tread { get; set; }

    /// <summary>The damage it does to each building there every second.</summary>
    [Export] public int Stamp { get; set; }

    /// <summary>What it leaves where it falls, by the ids of the Goods.</summary>
    [Export] public Godot.Collections.Dictionary<string, int> Wreck { get; set; } = new();

    /// <summary>How much fuel earns a Side that doesn't drive its Renown.</summary>
    [Export] public int LeastHelp { get; set; }
    [Export] public int HelpRenown { get; set; }

    public override ContestRules ToRecord() =>
        new DriveHulk([.. Fuels.Select(fuel => new DefinitionId(fuel))], Fuel, PerTrip, DrawSeconds, MostLegs, WalkSeconds, Speed, Tread, Stamp, AuthoredGoods.ToAmounts(Wreck), LeastHelp, HelpRenown);
}
