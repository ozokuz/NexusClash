using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Cover;

/// <summary>What cover each kind of building gives in one world: its own, and under a ceiling (<see cref="CeilingRecord"/>) that of something which holds it up. The match and a viewer ask alike.</summary>
internal sealed class BuildingCovers(EnvironmentRecord world)
{
    private readonly CeilingRecord? _ceiling = world.ComingDeposits?.Ceiling;
    private readonly Dictionary<DefinitionId, ValueList<CoverRecord>> _known = [];

    public ValueList<CoverRecord> Of(BuildingRecord building)
    {
        if (_ceiling == null)
        {
            return building.Covers;
        }

        if (!_known.TryGetValue(building.Id, out ValueList<CoverRecord>? covers))
        {
            covers = building.Covers.Any(cover => cover.Kind == _ceiling.Kind)
                ? building.Covers
                : [.. building.Covers, new CoverRecord { Kind = _ceiling.Kind, Shape = CoverShape.Around, Share = CoverMap.Full, Reach = building.IsHq ? _ceiling.HqReach : _ceiling.BuildingReach }];
            _known.Add(building.Id, covers);
        }

        return covers;
    }
}
