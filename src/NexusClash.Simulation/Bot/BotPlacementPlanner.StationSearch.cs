using System.Collections.Generic;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Bot;

/// <summary>Lets the search for a Station's site rest where Goods lie in stores. Without that, a scout would walk from Deposit to Deposit for good, and nothing that comes later in the plan would be built.</summary>
internal sealed partial class BotPlacementPlanner
{
    /// <summary>How long the Bot goes on with the rest of its plan before it looks at every Deposit again.</summary>
    private const int StationSearchRestSeconds = 120;

    /// <summary>How long a scout has to see enough of one Deposit: it may never get to where it is sent.</summary>
    private const int ScoutSeconds = 90;

    private readonly Dictionary<DefinitionId, long> _stationSearchRests = [];

    /// <summary>The Deposit that a scout is sent to now, and since when.</summary>
    private (EntityId Deposit, long Since) _scouting;

    /// <summary>True for a while after a search at every Deposit in reach found no site for <paramref name="station"/>.</summary>
    public bool IsStationSearchResting(BotWorld w, DefinitionId station) => w.Match.Tick < _stationSearchRests.GetValueOrDefault(station);

    private void RestStationSearch(BotWorld w, DefinitionId station)
    {
        if (w.Match.Stores != null)
        {
            _stationSearchRests[station] = w.Match.Tick + (StationSearchRestSeconds * TickRate.TicksPerSecond);
        }
    }

    /// <summary>True when the scout has been on its way to <paramref name="deposit"/> for too long.</summary>
    private bool IsScoutLate(BotWorld w, DepositState deposit)
    {
        if (_scouting.Deposit != deposit.Id)
        {
            _scouting = (deposit.Id, w.Match.Tick);
        }

        return w.Match.Stores != null && w.Match.Tick - _scouting.Since > ScoutSeconds * TickRate.TicksPerSecond;
    }

    /// <summary>True when the search for a Deposit to build on ended long enough ago to begin again: what was hidden then may be in sight now.</summary>
    private bool IsSiteScoutRested(BotWorld w) => w.Match.Stores != null && w.Match.Tick >= _siteScoutEnds + (StationSearchRestSeconds * TickRate.TicksPerSecond);
}
