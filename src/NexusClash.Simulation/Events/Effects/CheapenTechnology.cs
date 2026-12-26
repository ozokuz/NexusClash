using System.Linq;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Events.Effects;

/// <summary>One of <paramref name="Technologies"/> costs the winner less from now on, as after its Breakthrough: the first of the highest Tier it has that it can still learn and has no Breakthrough for.</summary>
/// <param name="PerMille">What it still pays of what is left, in thousandths.</param>
public sealed record CheapenTechnology(ValueList<DefinitionId> Technologies, int PerMille) : EventEffect
{
    internal override DefinitionId? LessonFor(IEventHost host, SideId side) => host.CheaperOf(side, Technologies);

    internal override void Apply(IEventHost host, ContestResult result) => host.CheapenTechnology(result, Technologies, PerMille);

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(
        mode.Research != null && Technologies.Count > 0 && Technologies.All(each => mode.Research.Technologies.Any(technology => technology.Id == each)) && PerMille is >= 1 and < 1000, owner);
}
