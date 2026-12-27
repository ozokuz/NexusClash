using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Peoples.Wishes;

namespace NexusClash.Simulation.Peoples.Gifts;

/// <summary>
/// No Storm does anything to the people and Carts of the Side in the light of its own burning lamps (<see cref="LightCrossings"/>), and they go on with their work. Whoever the people like at least
/// <paramref name="SeesFrom"/> sees what moves in the light of anybody's lamps, flag or not.
/// </summary>
public sealed record WorkInLight(int SeesFrom) : PeopleGift
{
    internal override void RequireSane(string owner, MatchModeRecord mode, NeutralPeopleRecord people) => Require(SeesFrom >= 1 && people.Wishes.Any(wish => wish is LightCrossings), owner);
}
