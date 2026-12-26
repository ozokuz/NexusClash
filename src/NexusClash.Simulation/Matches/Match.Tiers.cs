using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Tiers;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// The Tiers of a Match mode that has them (<see cref="TiersRecord"/>). A Side grows by paying the Bill on its main HQ, which haulers bring there; the HQ then closes for a
/// while and has the next Tier. Any other HQ is a large Depot, until the main one is lost: the oldest takes over, one Tier lower. What a Tier opens is only asked when something is
/// started (<see cref="MayMake"/>), so what stands already goes on. In any other mode none of this does anything.
/// </summary>
public sealed partial class Match
{
    /// <summary>One for each Seat; null in a mode without Tiers.</summary>
    private readonly SideTier[]? _tiers;

    private SideTier[]? CreateTiers() => Mode.Tiers == null ? null : [.. _sides.Select(_ => new SideTier())];

    internal SideTier? TierStateOf(SideId side) => side == SideId.Neutral ? null : _tiers?[(int)side];

    /// <summary>What a Side of <paramref name="side"/>'s Faction may build and make at which Tier, and what each Tier is for it.</summary>
    public BuildRights RightsOf(SideId side) => Definitions.RightsOf(FactionOf(side).Id, Mode.Id);

    /// <summary>How far <paramref name="side"/> has come at <paramref name="place"/>: everywhere the same, until something counts for more only where it stands.</summary>
    public SideProgress ProgressOf(SideId side, Vector3? place = null)
    {
        _ = place;
        return new(TierStateOf(side)?.Tier ?? 0, ResearchOf(side)?.Known ?? default);
    }

    /// <summary>Whether <paramref name="side"/> may build or make <paramref name="id"/> at <paramref name="place"/> now, and what it lacks when not (<see cref="BuildRights.Of"/>).</summary>
    public Permission MayMake(SideId side, DefinitionId id, bool isBuilding = false, Vector3? place = null) =>
        side == SideId.Neutral ? new Permission(LockReason.None) : RightsOf(side).Of(id, ProgressOf(side, place), isBuilding);

    /// <summary>The Tier of <paramref name="side"/> with what it is for its Faction; null in a mode without Tiers.</summary>
    internal TierRecord? TierOf(SideId side) => TierStateOf(side) is SideTier state ? RightsOf(side).Tiers[state.Tier] : null;

    /// <summary>What <paramref name="side"/> grows to next; null at the last Tier and in a mode without any.</summary>
    internal TierRecord? NextTierOf(SideId side) =>
        TierStateOf(side) is SideTier state && RightsOf(side).Tiers is { } tiers && state.Tier + 1 < tiers.Count ? tiers[state.Tier + 1] : null;

    /// <summary>The Tier <paramref name="building"/> looks like: that of its Side for the main HQ, the first for any other; null for anything but an HQ and in a mode without Tiers.</summary>
    internal int? TierShownAt(BuildingState building) =>
        TierStateOf(building.Side) is not SideTier state || !IsHq(building) ? null : state.Hq == building.Id ? state.Tier : 0;

    /// <summary>Puts <paramref name="side"/> at Tier number <paramref name="tier"/> at once, without a Bill and without anybody hearing of it: how a test, a Scenario or a screenshot stages a colony.</summary>
    public void StageTier(SideId side, int tier)
    {
        if (TierStateOf(side) is not SideTier state || tier < 0 || tier >= RightsOf(side).Tiers.Count)
        {
            throw new System.ArgumentOutOfRangeException(nameof(tier), tier, "The Match mode has no such Tier.");
        }

        CancelUpgradeOf(state);
        state.Tier = state.Heard = tier;
    }

    /// <summary>One tick of the upgrade of <paramref name="side"/>'s HQ: it closes once its Bill is paid and the needs of the next Tier are met, and opens again with that Tier.</summary>
    private void TickTier(SideId side)
    {
        if (TierStateOf(side) is not { IsUpgrading: true } state || !_buildingsById.TryGetValue(state.Hq, out BuildingState? hq))
        {
            return;
        }

        if (state.IsClosed)
        {
            state.TicksClosed--;
            if (!state.IsClosed)
            {
                ReachTier(state, hq);
            }

            return;
        }

        if (hq.IsStanding && !IsHatchShut(hq) && PromisedWishOf(side) == null && _stores!.IsBillPaid(hq.Id) && NextTierOf(side) is TierRecord next && MeetsNeeds(side, next))
        {
            _stores.UseBill(hq.Id);
            DropFirstCall(hq);
            state.TicksClosed = SimMath.Max(1, (int)(Mode.Tiers!.UpgradeSeconds * TickRate.TicksPerSecond));
            Evacuate(hq);
            SetShut(hq, true);
            _tickEvents.Add(new TierUpgradeBegan(_tick, side, hq.Position, hq.Id, state.Tier + 1, _tick + state.TicksClosed));
        }
    }

    private void ReachTier(SideTier state, BuildingState hq)
    {
        SetShut(hq, false);
        state.EndUpgrade();
        state.Tier++;
        state.Heard = state.Tier;
        Fog.NoteNewTier(hq);
        _tickEvents.Add(new TierReached(_tick, hq.Side, hq.Position, hq.Id, state.Tier));
    }

    private void SetShut(BuildingState hq, bool isShut)
    {
        hq.IsShut = isShut;
        _stores!.SetShut(hq.Id, isShut);
    }

    /// <summary>What <paramref name="side"/> chose to pay for the next Tier with; nothing at the last.</summary>
    internal GoodAmounts DueFor(SideId side)
    {
        SideTier? state = TierStateOf(side);
        List<GoodAmount> due = [];
        for (int line = 0; state != null && NextTierOf(side) is TierRecord next && line < next.Bill.Count; line++)
        {
            due.Add(next.Bill[line].Choices[state.ChoiceOf(line)]);
        }

        return [.. due];
    }

    /// <summary>Calls off an upgrade whose HQ isn't closed yet: everything on the Bill goes back.</summary>
    private void CancelUpgradeOf(SideTier state)
    {
        if (state.IsUpgrading && _buildingsById.TryGetValue(state.Hq, out BuildingState? hq))
        {
            SetShut(hq, false);
            if (_stores!.At(hq.Id)?.Bill != null)
            {
                Spill(_stores.DropBill(hq.Id), hq.Position);
            }
        }

        state.EndUpgrade();
    }

    /// <summary>A finished HQ stands: it is the main one when its Side has none.</summary>
    private void NoteHqStands(BuildingState hq)
    {
        if (TierStateOf(hq.Side) is SideTier { Hq.IsNone: true } state && IsHq(hq) && !hq.IsUnderConstruction)
        {
            state.Hq = hq.Id;
        }
    }

    /// <summary>
    /// <paramref name="building"/> is leaving the match. When it was the main HQ, its Side falls back one Tier, an upgrade that was under way is lost, and
    /// its oldest other HQ takes over. Whatever it has built of the higher Tier keeps working.
    /// </summary>
    private void NoteTierLost(BuildingState building)
    {
        if (TierStateOf(building.Side) is not SideTier state || state.Hq != building.Id)
        {
            return;
        }

        if (TierOf(building.Side)!.IsSeenThroughFog)
        {
            Fog.Forget(building.Id);
        }

        building.IsShut = false;
        state.EndUpgrade();
        state.Tier = SimMath.Max(0, state.Tier - 1);
        BuildingState? heir = _buildings.Find(other => other != building && other.Side == building.Side && other.IsAlive && !other.IsUnderConstruction && IsHq(other));
        state.Hq = heir?.Id ?? EntityId.None;
        if (heir != null && !IsDefeated(building.Side))
        {
            _tickEvents.Add(new TierTakenOver(_tick, building.Side, heir.Position, heir.Id, state.Tier));
        }
    }

    /// <summary><paramref name="building"/> is about to go to another Side. A main HQ opens and lets go of its Bill first, which goes into its Depot and along with it, and its old Side falls back as if it was lost.</summary>
    private void LeaveTier(BuildingState building)
    {
        if (TierStateOf(building.Side) is SideTier state && state.Hq == building.Id)
        {
            CancelUpgradeOf(state);
            NoteTierLost(building);
        }
    }

    /// <summary>The main HQs that everyone sees through the Fog of war.</summary>
    internal IEnumerable<BuildingState> LandmarkHqs()
    {
        foreach (SideId side in _tiers == null ? [] : _sides)
        {
            if (TierOf(side)!.IsSeenThroughFog && _buildingsById.TryGetValue(TierStateOf(side)!.Hq, out BuildingState? hq) && hq.IsAlive)
            {
                yield return hq;
            }
        }
    }

    private void WalkTiers(IStateWalker walker)
    {
        foreach (SideTier state in _tiers ?? [])
        {
            state.Walk(walker);
        }

        if (!walker.IsReading || _tiers == null)
        {
            return;
        }

        foreach (BuildingState building in _buildings)
        {
            building.IsShut = _stores?.At(building.Id)?.IsShut == true;
        }
    }
}
