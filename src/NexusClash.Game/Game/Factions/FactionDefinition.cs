using System.Collections.Generic;
using Godot;
using NexusClash.Data;
using NexusClash.Simulation.Definitions;
using NexusClash.Systems.Goods;

namespace NexusClash.Factions;

/// <summary>
/// Editor-authored definition of a Faction: its HQ, the buildings its Sides may place, what they open
/// with and their Unit cap. It names Goods, Units and buildings by definition id; what a Unit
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

    /// <summary>How many of each Unit a Side opens with, by Unit id.</summary>
    [Export] public Godot.Collections.Dictionary<string, int> OpeningUnits { get; set; } = new();

    /// <summary>The amount of each Good a Side opens with, by Good id, before the Starting resources Match setting.</summary>
    [Export] public Godot.Collections.Dictionary<string, int> OpeningGoods { get; set; } = new();

    /// <summary>The most Units a Side may have. When its HQ or buildings provide Housing, the Side's cap is its Housing and this is the maximum.</summary>
    [Export] public int UnitCap { get; set; }

    /// <summary>How a Bot plays it; without one a Bot builds nothing.</summary>
    [Export] public BotPlanDefinition? BotPlan { get; set; }

    public FactionRecord ToRecord()
    {
        List<OpeningUnits> units = new(OpeningUnits.Count);
        foreach ((string unit, int count) in OpeningUnits)
        {
            units.Add(new OpeningUnits(new DefinitionId(unit), count));
        }

        return new FactionRecord
        {
            Id = new DefinitionId(Id),
            Hq = new DefinitionId(Hq),
            Buildings = AuthoredIds.ToIds(Buildings),
            OpeningUnits = [.. units],
            OpeningGoods = AuthoredGoods.ToAmounts(OpeningGoods),
            UnitCap = UnitCap,
            BotPlan = BotPlan?.ToRecord() ?? new BotPlanRecord(),
        };
    }
}
