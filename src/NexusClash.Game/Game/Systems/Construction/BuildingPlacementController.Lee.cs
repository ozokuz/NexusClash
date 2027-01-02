using NexusClash.Match;
using NexusClash.Simulation.Cover;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Navigation;
using NexusClash.World;

namespace NexusClash.Systems.Construction;

/// <summary>For the placing hint: whether the building would stand in the lee of the coming Storm. What it would cover itself is drawn on the ground.</summary>
public sealed partial class BuildingPlacementController
{
    /// <summary>For people who carry their air: that nobody can breathe where the building would stand; empty where they can, and in a world with air.</summary>
    public string AirText { get; private set; } = string.Empty;

    /// <summary>For a building that freezes shut in the cold: whether the ground there is warm. Empty for any other, and in a world where nothing freezes.</summary>
    public string WarmthText { get; private set; } = string.Empty;

    /// <summary>"In the lee: this Storm spares it"; empty while nobody knows the wind of the next Storm.</summary>
    public string LeeText { get; private set; } = string.Empty;

    /// <summary>The ground the ghost stands on.</summary>
    public NavFootprint PlannedFootprint
    {
        get
        {
            BuildingRecord? record = ActiveMatch?.Definitions?.GetBuilding(_activeBuildingType);
            return record == null ? default : new NavFootprint(_lastValidation.PlacementPosition.ToNumerics(), Simulation.Buildings.BuildGrid.FootprintOf(record, _lastValidation.Placement.Rotation));
        }
    }

    private void ShowLee(MatchController? match)
    {
        LeeText = string.Empty;
        AirText = _previewState != Entities.Buildings.PlacementPreviewState.Invalid && match is { AirCover: KnownCover air, Definitions: MatchDefinitions known }
            && known.GetBuilding(_activeBuildingType).AirSupply == null && !air.IsCovered(PlannedFootprint.Center, PlannedFootprint.Size) ? "Nobody can breathe there: people use up the air they carry" : string.Empty;
        WarmthText = _previewState == Entities.Buildings.PlacementPreviewState.Invalid || match is not { WarmGround: KnownCover warm, Definitions: MatchDefinitions all } || !all.FreezesInTheCold(_activeBuildingType) ? string.Empty
            : warm.IsCovered(PlannedFootprint.Center, PlannedFootprint.Size) ? "Warm there" : "Cold there: it freezes shut without a fire, unless it touches a warm building at work";
        if (_previewState == Entities.Buildings.PlacementPreviewState.Invalid || match is not { Cover: KnownCover cover, Definitions: MatchDefinitions definitions })
        {
            return;
        }

        if (definitions.GetBuilding(_activeBuildingType).Plants != null)
        {
            LeeText = cover.IsKnown ? "Once grown, covers the marked ground in a wind like this one" : "The Omen of a Storm shows which way its wind blows";
        }
        else if (cover.IsKnown && match.LastView?.Weather is { } weather && match.Config.PlayedEnvironment.CoverIn(weather.KnownNumber) is { } kind)
        {
            NavFootprint place = PlannedFootprint;
            LeeText = cover.IsCovered(place.Center, place.Size) ? kind.CoveredText : kind.UncoveredText;
        }
    }
}
