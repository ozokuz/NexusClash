using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Bot;

/// <summary>
/// Finds Deposits for the buildings that have a recipe for one (<see cref="FactoryRecipeRecord.OnDeposit"/>). They go there
/// when the Bot sees a free one near its HQ. For its opening it sends one Worker to look, for a short while.
/// </summary>
internal sealed partial class BotPlacementPlanner
{
    /// <summary>The tick at which the Bot stops looking for a Deposit to build on; null until it starts.</summary>
    private long? _siteScoutEnds;

    /// <summary>The Deposit to build on that the station scout looks at; none while it looks for a Station site.</summary>
    private EntityId _siteScoutTarget;

    /// <summary>Deposits that the scout went to in this search, and saw no site at.</summary>
    private readonly HashSet<EntityId> _sitesPassed = [];

    /// <summary>True when <paramref name="type"/> has somewhere to run: anywhere, or on a Deposit the Bot can build on now or still looks for.</summary>
    public bool HasSiteFor(BotWorld w, DefinitionId type)
    {
        if (!w.RunsOnlyOnDeposits(type))
        {
            return true;
        }

        foreach (FactoryRecipeRecord recipe in w.Match.Definitions.RecipesOf(type))
        {
            if (HasSiteFor(w, recipe, mayScout: true))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>True when <paramref name="recipe"/> runs anywhere, or a building for it fits on a Deposit in sight; with <paramref name="mayScout"/> also on one the Bot can still look for.</summary>
    public bool HasSiteFor(BotWorld w, FactoryRecipeRecord recipe, bool mayScout = false)
    {
        if (recipe.OnDeposit is not DefinitionId good)
        {
            return true;
        }

        foreach (DepositState deposit in w.DepositsToBuildOn(good))
        {
            if (TryFindSpotOver(w, recipe.Factory, deposit, out _, out bool isFogged) || (isFogged && mayScout && !IsSiteScoutOver(w)))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Places <paramref name="type"/> on the nearest Deposit it has a recipe for. True when that settles this decision: it
    /// was placed, as <paramref name="placed"/> tells, a scout is on its way to one, or it runs nowhere else.
    /// </summary>
    private bool TryPlaceOnDeposit(BotWorld w, DefinitionId type, BuildingState hq, bool mayScout, out bool placed)
    {
        placed = false;
        DepositState? fogged = null;
        bool looksAtEach = w.Match.Stores != null && w.RunsOnlyOnDeposits(type);
        foreach (FactoryRecipeRecord recipe in w.Match.Definitions.RecipesOf(type))
        {
            if (recipe.OnDeposit is not DefinitionId good)
            {
                continue;
            }

            foreach (DepositState deposit in w.DepositsToBuildOn(good))
            {
                if (IsCutOffAt(w, recipe, deposit.Position, hq))
                {
                    continue;
                }

                if (TryFindSpotOver(w, type, deposit, out BuildPlacement spot, out bool isFogged))
                {
                    EndSiteScout();
                    placed = w.PlaceBuilding(type, spot).Applied;
                    return true;
                }

                if (isFogged && !(looksAtEach && _sitesPassed.Contains(deposit.Id)))
                {
                    fogged ??= deposit;
                }
            }
        }

        if (looksAtEach && mayScout && !IsSiteScoutOver(w))
        {
            return LookAtNextSite(w, fogged, hq);
        }

        if (fogged != null && mayScout && !IsSiteScoutOver(w))
        {
            _siteScoutEnds = IsSiteScoutRested(w) ? null : _siteScoutEnds;
            _siteScoutEnds ??= w.Match.Tick + (long)(w.Tuning.DepositScoutSeconds * TickRate.TicksPerSecond);
            _siteScoutTarget = fogged.Id;
            if (HasScoutNothingLeftToSee(w, fogged))
            {
                _siteScoutEnds = w.Match.Tick;
            }
            else
            {
                DispatchStationScout(w, fogged, hq.Position);
            }

            return true;
        }

        EndSiteScout();
        return w.RunsOnlyOnDeposits(type);
    }

    /// <summary>
    /// Sends the scout on to <paramref name="fogged"/>, the nearest Deposit it has not been to, and lets the search rest once
    /// there is none. A building that runs on Deposits alone is worth the way to each: the nearest may lie where nobody gets.
    /// </summary>
    private bool LookAtNextSite(BotWorld w, DepositState? fogged, BuildingState hq)
    {
        if (fogged == null)
        {
            _siteScoutEnds = w.Match.Tick;
            _sitesPassed.Clear();
            EndSiteScout();
            return true;
        }

        _siteScoutTarget = fogged.Id;
        if (IsScoutLate(w, fogged) || HasScoutNothingLeftToSee(w, fogged))
        {
            // The scout stays for now: the next look may find pieces to clear while it sees them.
            _sitesPassed.Add(fogged.Id);
            _scouting = default;
        }
        else
        {
            DispatchStationScout(w, fogged, hq.Position);
        }

        return true;
    }

    /// <summary>A valid, safe placement of <paramref name="type"/> that covers <paramref name="deposit"/>, the middle one first.</summary>
    private bool TryFindSpotOver(BotWorld w, DefinitionId type, DepositState deposit, out BuildPlacement spot, out bool isFogged)
    {
        spot = default;
        isFogged = false;
        if (IsSpotThreatenedByVisibleEnemy(w, deposit.Position, w.Tuning.PlacementThreatRadius))
        {
            return false;
        }

        for (int pass = 0; pass < (w.Match.HasFills ? 2 : 1); pass++)
        {
            // Open ground that is only out of sight is worth a look before anybody clears the pieces beside it.
            if (pass == 1 && isFogged && !IsSiteScoutOver(w) && !_sitesPassed.Contains(deposit.Id))
            {
                return false;
            }

            foreach (int x in _cellSteps)
            {
                foreach (int z in _cellSteps)
                {
                    PlacementCheck check = w.CheckPlacement(type, w.GridPlacementNear(type, deposit.Position + (new Vector3(x, 0f, z) * BuildGrid.CellSize)), mayClear: pass == 1);
                    if (check.IsValid)
                    {
                        spot = check.Placement;
                        return true;
                    }

                    isFogged |= check.Rejection == PlacementRejection.InFogOfWar;
                }
            }
        }

        return false;
    }

    private bool IsSiteScoutOver(BotWorld w) => w.Match.Tick >= _siteScoutEnds && !IsSiteScoutRested(w);

    /// <summary>Lets the Worker that looks for a Deposit to build on go back to work.</summary>
    private void EndSiteScout()
    {
        if (!_siteScoutTarget.IsNone && _stationScoutTargetDeposit == _siteScoutTarget)
        {
            ClearStationScout();
        }

        _siteScoutTarget = EntityId.None;
    }
}
