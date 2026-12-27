using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Events.Effects;

/// <summary><paramref name="Count"/> things to carry lie in the Glade, and the crew brings them to the HQ of <paramref name="To"/>, one each.</summary>
public sealed record HandOut(BurdenRecord Burden, int Count, Whose To) : EventEffect
{
    internal override IEnumerable<BurdenRecord> Burdens => [Burden];

    internal override IEnumerable<GoodAmount> Goods => Burden.Gives;

    internal override IEnumerable<DefinitionId> Units => Burden.Hatches is DefinitionId hatched ? [hatched] : [];

    internal override IEnumerable<DefinitionId> Buildings => Burden.Becomes is DefinitionId building ? [building] : [];

    internal override EventEffect Broken(int percent) => this with { Count = PartOf(Count, percent) };

    internal override void Apply(IEventHost host, ContestResult result) => host.HandOut(result, Burden, Count, To);

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(mode.Glades != null && (mode.Glades.Camp != null || Burden.Relic != null) && Burden.IsSane && Count >= 1 && System.Enum.IsDefined(To), owner);
}
