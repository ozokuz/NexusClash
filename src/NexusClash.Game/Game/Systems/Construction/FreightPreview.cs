using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Hud.Market;

namespace NexusClash.Systems.Construction;

/// <summary>
/// The Freight of a place, in words for the HUD. It takes a search over the ground, so the answer is kept while the place stays the same
/// and looked up again once a second, as buildings come and go.
/// </summary>
public sealed class FreightPreview
{
    private (EntityId Building, DefinitionId Type, BuildPlacement Placement, int Second)? _asked;
    private string _text = string.Empty;

    /// <summary>What <paramref name="side"/> would pay to bring in Goods from a <paramref name="type"/> at <paramref name="placement"/>; empty where that costs nothing or nothing comes from it.</summary>
    public string TextAt(MatchController? match, SideId side, DefinitionId type, BuildPlacement placement) =>
        match?.LastView is MatchView view && match.Definitions is MatchDefinitions definitions && PaysFreight(definitions, type)
            ? Keep((EntityId.None, type, placement, SecondOf(view)), () => LandPreview.FreightAt(view, definitions, match.StartSettings(), side, type, placement))
            : string.Empty;

    /// <summary>What its Side pays to bring in Goods from <paramref name="building"/>.</summary>
    public string TextAt(MatchController? match, BuildingView building) =>
        match?.LastView is MatchView view && match.Definitions is MatchDefinitions definitions && PaysFreight(definitions, building.Definition)
            ? Keep((building.Id, building.Definition, default, SecondOf(view)), () => LandPreview.FreightAt(view, definitions, match.StartSettings(), building.Side, building))
            : string.Empty;

    private static bool PaysFreight(MatchDefinitions definitions, DefinitionId type) =>
        definitions.HasBuilding(type) && definitions.GetBuilding(type) is { NeedsClaim: true, IsStore: false };

    private static int SecondOf(MatchView view) => (int)(view.Tick / TickRate.TicksPerSecond);

    private string Keep((EntityId, DefinitionId, BuildPlacement, int) asked, System.Func<Credits?> search)
    {
        if (_asked != asked)
        {
            _asked = asked;
            _text = search() is Credits freight ? $"Freight {CreditsText.Fine(freight)} Credits for each Good" : string.Empty;
        }

        return _text;
    }
}
