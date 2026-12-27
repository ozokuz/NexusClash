using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Glades.Ruins;

namespace NexusClash.Simulation.Matches;

/// <summary>Ruins that Sides build on emptied Glades (<see cref="Rebuilt"/>): where they go, and who has one that is brought down. What each is good for is in its own record, as for any building.</summary>
public sealed partial class Match
{
    /// <summary>True when <paramref name="side"/> knows <paramref name="glade"/> to be a place for <paramref name="rebuilt"/>, and nobody has built there yet.</summary>
    private bool CanWakeIn(SideId side, GladeState glade, Rebuilt rebuilt) => (glade.IsOver || GladeSites.IsLeftTo(side, glade.Answers, ContentOf(glade))) && glade.Danger == rebuilt.Danger && KnowsOpen(side, glade) && KnowsContent(side, glade)
        && !_buildings.Exists(building => building.IsAlive && Definitions.GetBuilding(building.Definition).Ruin is Rebuilt && glade.Screen.CellAt(building.Position) >= 0 && (!Fog.Enabled || AreAllies(side, building.Side) || Fog.HasDiscovered(side, building.Id)));

    /// <summary>Whatever stood in the middle of the Glade makes way for it, and nobody chooses there any more.</summary>
    private void NoteWoken(BuildingState building)
    {
        if (Definitions.GetBuilding(building.Definition).Ruin is not Rebuilt)
        {
            return;
        }

        int index = _glades.FindIndex(glade => glade.Screen.CellAt(building.Position) >= 0);
        if (index >= 0 && _glades[index].HasCentre)
        {
            _glades[index].HasCentre = false;
            PushCover(index);
        }

        if (index >= 0 && !_glades[index].IsOver)
        {
            EndGlade(_glades[index]);
        }
    }

    /// <summary>True when <paramref name="by"/> takes <paramref name="building"/> instead of destroying it, with <paramref name="left"/> of its HP.</summary>
    private bool IsTakenBy(SideId? by, BuildingState building, out int left)
    {
        left = 0;
        if (building.IsUnderConstruction || by is not SideId taker || taker == SideId.Neutral || AreAllies(taker, building.Side) || Definitions.GetBuilding(building.Definition).Ruin is not Rebuilt rebuilt)
        {
            return false;
        }

        left = SimMath.Clamp(building.MaxHp * rebuilt.TakenPercent / 100, 1, building.Hp);
        return building.Hp > 0;
    }
}
