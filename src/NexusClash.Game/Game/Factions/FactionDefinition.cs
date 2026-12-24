using System.Collections.Generic;
using Godot;
using NexusClash.Data;
using NexusClash.Simulation.Definitions;
using NexusClash.Systems.Goods;

namespace NexusClash.Factions;

/// <summary>
/// Editor-authored definition of a Faction: its HQ, the buildings its Sides may place, what they open
/// with and their Robot cap. It names Goods, Robots and buildings by definition id; what a Robot
/// Factory makes is authored on that building.
/// </summary>
[GlobalClass]
public sealed partial class FactionDefinition : Resource
{
    /// <summary>The stable definition id, in lowercase snake_case.</summary>
    [Export] public string Id { get; set; } = string.Empty;
    [Export] public string DisplayName { get; set; } = string.Empty;

    /// <summary>The id of the HQ its Sides start with.</summary>
    [Export] public string Hq { get; set; } = string.Empty;

    /// <summary>The ids of the buildings its Sides may place, in display order; list the HQ to allow a second one.</summary>
    [Export] public string[] Buildings { get; set; } = [];

    /// <summary>How many of each Robot a Side opens with, by Robot id.</summary>
    [Export] public Godot.Collections.Dictionary<string, int> OpeningRobots { get; set; } = new();

    /// <summary>The amount of each Good a Side opens with, by Good id, before the Starting resources Match setting.</summary>
    [Export] public Godot.Collections.Dictionary<string, int> OpeningGoods { get; set; } = new();

    /// <summary>The most Robots a Side may have.</summary>
    [Export] public int RobotCap { get; set; }

    /// <summary>How a Bot plays it; without one a Bot builds nothing.</summary>
    [Export] public BotPlanDefinition? BotPlan { get; set; }

    public FactionRecord ToRecord()
    {
        List<OpeningRobots> robots = new(OpeningRobots.Count);
        foreach ((string robot, int count) in OpeningRobots)
        {
            robots.Add(new OpeningRobots(new DefinitionId(robot), count));
        }

        return new FactionRecord
        {
            Id = new DefinitionId(Id),
            Hq = new DefinitionId(Hq),
            Buildings = AuthoredIds.ToIds(Buildings),
            OpeningRobots = [.. robots],
            OpeningGoods = AuthoredGoods.ToAmounts(OpeningGoods),
            RobotCap = RobotCap,
            BotPlan = BotPlan?.ToRecord() ?? new BotPlanRecord(),
        };
    }
}
