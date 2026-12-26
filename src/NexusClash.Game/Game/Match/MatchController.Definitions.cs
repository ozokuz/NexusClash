using System.Collections.Generic;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Match;

public sealed partial class MatchController
{
    /// <summary>The definition records converted from this match's Resources when it started; null before that.</summary>
    public MatchDefinitions? Definitions { get; private set; }

    /// <summary>True in a Match mode where Goods lie in trays and Depots and not in one Stockpile.</summary>
    public bool GoodsLieInStores => Definitions is MatchDefinitions definitions && definitions.ModeOrDefault(Config.Mode).Stores != null;

    /// <summary>The Goods <paramref name="side"/>'s Faction uses in this match (<see cref="MatchDefinitions.GoodsUsedBy"/>); none before it starts.</summary>
    public IReadOnlyCollection<DefinitionId> GoodsUsedBy(SideId side) =>
        Definitions is MatchDefinitions definitions ? definitions.GoodsUsedBy(definitions.GetFaction(Config.FactionOf(side).Id), Config.IsCombatOff) : [];
}
