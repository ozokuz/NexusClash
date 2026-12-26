using System.Collections.Generic;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Research;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// The Archive Vault (<see cref="ArchiveRecord"/>): it wants one copy of the notes on whatever its Side has begun, and the later one in place of an earlier. When the building with the notes is lost,
/// they go on from there. It also keeps some of what is learned while nobody has chosen what to study.
/// </summary>
public sealed partial class Match
{
    /// <summary>The one Archive Vault of <paramref name="side"/> that counts, its first; null without one.</summary>
    private BuildingState? ArchiveOf(SideId side)
    {
        foreach (BuildingState building in _buildings)
        {
            if (building.Side == side && !building.IsUnderConstruction && Definitions.GetBuilding(building.Definition).Archive != null)
            {
                return building;
            }
        }

        return null;
    }

    /// <summary>The most Knowledge the Archive Vault of <paramref name="side"/> keeps; 0 without one.</summary>
    internal int BankOf(SideId side) => ArchiveOf(side) is { IsStanding: true } vault ? Definitions.GetBuilding(vault.Definition).Archive!.Knowledge : 0;

    /// <summary>How much more Knowledge the Archive Vault of <paramref name="side"/> takes; 0 without one.</summary>
    private float RoomInBank(SideId side, SideResearch research) =>
        SimMath.Max(0f, BankOf(side) - research.Banked);

    private void Bank(SideId side, SideResearch research, float knowledge)
    {
        if (knowledge > 0f)
        {
            research.Banked += SimMath.Min(knowledge, RoomInBank(side, research));
        }
    }

    /// <summary>The copies <paramref name="vault"/> wants: of what is begun and written down, and one more while there is a later one than it has.</summary>
    private IEnumerable<GoodAmount> CopiesWantedAt(BuildingState vault)
    {
        if (ArchiveOf(vault.Side) != vault || ResearchOf(vault.Side) is not SideResearch research)
        {
            yield break;
        }

        foreach (Study study in research.Studies)
        {
            if (research.Written.Contains(study.Technology))
            {
                bool isLater = research.KeptOf(study.Technology) > 0f && research.HasLaterCopy(study.Technology);
                yield return new GoodAmount(MatchDefinitions.PaperOn(research.Tree[study.Technology].Id), isLater ? 2 : 1);
            }
        }
    }

    /// <summary>Looks at what lies in <paramref name="vault"/>. A copy that was carried off keeps nothing.</summary>
    private void TickArchive(BuildingState vault, SideResearch research)
    {
        if (!HasPapers || ArchiveOf(vault.Side) != vault || _stores?.At(vault.Id)?.InTray is not GoodsStore tray)
        {
            return;
        }

        for (int number = 0; number < research.Tree.Technologies.Count; number++)
        {
            if (!research.Written.Contains(number))
            {
                continue;
            }

            DefinitionId paper = MatchDefinitions.PaperOn(research.Tree[number].Id);
            int held = tray.Usable(_stores.IndexOf(paper));
            if (held == 0 || research.KeptOf(number) <= 0f)
            {
                research.Keep(number, held > 0);
            }
            else if (held > 1 && _stores.TryUse(vault.Id, paper, GoodsFlow.Replaced))
            {
                research.Keep(number, isThere: true);
                SizeTrays(vault);
            }
        }
    }
}
