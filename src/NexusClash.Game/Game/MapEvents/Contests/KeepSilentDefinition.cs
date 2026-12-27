using System;
using System.Linq;
using Godot;
using NexusClash.Cards;
using NexusClash.Match;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Contests;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Hud.Market;

namespace NexusClash.MapEvents.Contests;

/// <summary>Nobody may sell one Good. <see cref="KeepSilent"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class KeepSilentDefinition : ContestDefinition
{
    /// <summary>The Good is one that Sides sold in this many seconds before the Call.</summary>
    [Export] public int LatelySeconds { get; set; }

    /// <summary>For how long a sale still does no harm, in seconds.</summary>
    [Export] public int GraceSeconds { get; set; }

    /// <summary>How long after one step the next comes, in seconds.</summary>
    [Export] public int StepSeconds { get; set; }

    /// <summary>The cards that make the Good dearer while all are quiet, one after the other.</summary>
    [Export] public CardDefinition[] Steps { get; set; } = [];

    public override System.Collections.Generic.IEnumerable<CardDefinition> Cards => Steps;

    public override ContestRules ToRecord() => new KeepSilent(LatelySeconds, GraceSeconds, StepSeconds, [.. Array.ConvertAll(Steps, step => step.ToRecord())]);

    public override string EndText(ContestView contest, MatchConfig config) => contest is not KeepSilentView { Good: { } good } view ? string.Empty
        : view.Sellers.Count == 0 ? $"Nobody sold {config.Goods.GetDisplayName(good)}."
        : $"{string.Join(" and ", view.Sellers.Select(SideNames.Of))} sold {config.Goods.GetDisplayName(good)}, and the bell rang.";
}
