using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Cover;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Power;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Cover by area in the match (<see cref="CoverMap"/>): every building and grown Deposit with a <see cref="CoverRecord"/> is a source, in a world that
/// has cover of that kind. It is worked out from the state between two ticks and holds for the whole tick after, so it is no state itself:
/// a match that goes on from a Keyframe has the same.
/// </summary>
public sealed partial class Match
{
    private readonly CoverMap? _cover;
    private BuildingCovers? _buildingCovers;

    /// <summary>The Deposits that changed since <see cref="_cover"/> was told of them; null without it.</summary>
    private readonly DepositChanges? _coverChanges;

    /// <summary>Who has cover from what; null in a world without any.</summary>
    internal CoverMap? Cover => _cover;

    private CoverMap? CreateCover() => Environment.Covers.Count > 0 && (_weather != null || HasOtherCoverThanLee())
        ? new CoverMap(Map?.Size ?? Settings.MapSize, Map?.Terrain, Environment.Covers) : null;

    private bool HasOtherCoverThanLee()
    {
        foreach (CoverKindRecord kind in Environment.Covers)
        {
            if (kind.Direction != CoverDirection.StormWind)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Goes through all sources, and so works out what changed since the last time. Each tick begins with it, and so does whoever looks between two
    /// ticks. Within a tick it does nothing: a Bot that looks then must not change what the match does.
    /// </summary>
    internal void RefreshCover()
    {
        if (_inStep)
        {
            return;
        }

        RefreshLights();
        if (_cover == null)
        {
            return;
        }

        _buildingCovers ??= new BuildingCovers(Environment);
        _cover.Begin(_weather != null ? ComingStorm.WindYaw : null);
        foreach (BuildingState building in _buildings)
        {
            BuildingRecord record = Definitions.GetBuilding(building.Definition);
            if (_buildingCovers.Of(record) is { Count: > 0 } covers && building.IsAlive && !building.IsUnderConstruction)
            {
                _cover.Put(building.Id, CoversOf(building, record, covers), building.Position, building.Footprint, TeamOf(building.Side), GivesCoverByWork(building));
            }
        }

        _cover.End();
        RefreshDepositCover(_cover, _coverChanges!);
    }

    /// <summary>Deposits stand still, and there may be thousands: only those that changed are looked at. Each of them reports that itself (<see cref="DepositField"/>).</summary>
    private void RefreshDepositCover(CoverMap cover, DepositChanges changes)
    {
        if (changes.HasStartedOver)
        {
            cover.LeaveAll();
        }

        foreach (DepositState deposit in changes.Changed)
        {
            if (!deposit.IsDepleted && !deposit.IsYoung && Definitions.DepositCoversOf(deposit.Good, deposit.Fill) is { Count: > 0 } covers)
            {
                cover.Stand(deposit.Id, covers, deposit.Position, deposit.Footprint, TeamId.Neutral);
            }
            else
            {
                cover.Leave(deposit.Id);
            }
        }

        changes.Clear();
    }

    /// <summary>True while <paramref name="building"/> gives the cover that takes work (<see cref="CoverRecord.NeedsWork"/>). What else it may need, such as something to burn, is asked here.</summary>
    private bool GivesCoverByWork(BuildingState building)
    {
        BuildingRecord record = Definitions.GetBuilding(building.Definition);
        return IsManned(building) && (record.AirSupply == null || HasAirToGive(building)) && (record.Hearth == null || building.Warmth.FireTicks > 0) && (record.KnowHow?.Roof is not RoofRecord roof || (IsWhole(building, roof) && HasFullPower(building)));
    }

    /// <summary>The finished buildings of the Team of <paramref name="side"/> and the ground they give, for what stands only there.</summary>
    private IEnumerable<(ValueList<CoverRecord> Covers, Vector3 Position, Vector2 Footprint)> GroundGivers(SideId side) => _buildings
        .Where(giver => giver.IsAlive && !giver.IsUnderConstruction && AreAllies(giver.Side, side))
        .Select(giver => (Definitions.GetBuilding(giver.Definition).Covers, giver.Position, giver.Footprint));

    /// <summary>False for a building whose ground has lost what it needs to work (<see cref="BuildingGroundRecord.ToWork"/>): it stands in the dark.</summary>
    internal bool HasItsLight(BuildingState building)
    {
        foreach (BuildingGroundRecord ground in Environment.Grounds)
        {
            if (ground.ToWork && ground.Building == building.Definition)
            {
                return IsCovered(ground.Kind, building.Position, building.Side);
            }
        }

        return true;
    }

    /// <summary>False once the glass of a roof is broken.</summary>
    internal static bool IsWhole(BuildingState building, RoofRecord roof) => (long)building.Hp * 100 >= (long)building.MaxHp * roof.WholeFromPercent;

    /// <summary>True for a finished building with all the power it needs.</summary>
    internal bool HasFullPower(BuildingState building) => building.IsOperational && (Mode.Power == null || building.Power.Share >= PowerState.Full);

    /// <summary>True where <paramref name="side"/>'s people have cover of <paramref name="kind"/>. Nobody has any of a kind the world doesn't have.</summary>
    internal bool IsCovered(DefinitionId? kind, Vector3 place, SideId side) => kind is DefinitionId known && _cover?.IsCovered(known, place, TeamOf(side)) == true;

    /// <summary>True when enough of <paramref name="building"/> has cover of <paramref name="kind"/>.</summary>
    internal bool IsCovered(DefinitionId? kind, BuildingState building) =>
        kind is DefinitionId known && _cover?.IsCovered(known, building.Position, building.Footprint, TeamOf(building.Side)) == true;

    /// <summary>True where something keeps every Hazard of the Storm off the open ground, so that Carts go on there.</summary>
    /// <param name="forCart">True to leave out what harms only people, false to leave out a wind that hurts nobody.</param>
    internal bool IsSafeFromStorm(Vector3 place, SideId side, bool forCart = false)
    {
        if (IsStormTurned(place) || IsInOwnLight(place, side) || IsInShelteredTown(place, side) || IsAtShelterOf(side, place))
        {
            return true;
        }

        foreach (HazardRecord hazard in StormNow.Hazards)
        {
            if (!(forCart ? hazard.SparesCarts : hazard.OnlyPushes) && !IsCovered(hazard.CoveredBy, place, side))
            {
                return false;
            }
        }

        return true;
    }
}
