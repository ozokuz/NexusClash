using System.Collections.Generic;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Peoples.Gifts;

/// <summary>
/// <paramref name="Count"/> <paramref name="Lighter"/> of the people serve every line of the Side whose two ends lie on different banks of the dry river, whether or not a road or a Cart is there. Each takes up to
/// <paramref name="Load"/> at once.
/// </summary>
public sealed record HaulAcross(DefinitionId Lighter, int Count, int Load) : PeopleGift
{
    internal override IEnumerable<DefinitionId> Units => [Lighter];

    internal override void RequireSane(string owner, MatchModeRecord mode, NeutralPeopleRecord people) => Require(Count >= 1 && Load >= 1 && people.River != null && mode.Carts != null, owner);
}
