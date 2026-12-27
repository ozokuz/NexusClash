using System.Linq;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Contests;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Hud.Market;

namespace NexusClash.MapEvents.Contests;

/// <summary>Everybody shows one crate under a cloth. <see cref="ShowInSecret"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class ShowInSecretDefinition : ContestDefinition
{
    /// <summary>How many of a Good are in a crate.</summary>
    [Export] public int Amount { get; set; }

    public override ContestRules ToRecord() => new ShowInSecret(Amount);

    public override string EndText(ContestView contest, MatchConfig config) => contest is not ShowInSecretView { Crates.Count: > 0 } view ? string.Empty
        : $"{string.Join(", ", view.Crates.Select(crate => $"{SideNames.Of(crate.Side)} showed {(crate.Good is { } good ? config.Goods.GetDisplayName(good) : "something")}"))}. {(view.Finest is { } finest ? $"The medal goes to {SideNames.Of(finest)}." : "Nobody gets the medal.")}";
}
