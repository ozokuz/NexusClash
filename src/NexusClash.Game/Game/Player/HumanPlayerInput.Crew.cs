using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Piles;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Systems.Lan;
using NexusClash.Systems.Orders;
using NexusClash.World;
using NexusClash.World.Stakes;
using NexusClash.World.MapEvents;
using NexusClash.World.Traders;
using NexusClash.World.Wounded;

namespace NexusClash.Player;

/// <summary>
/// Crews from the local player: a right-click on an own finished building sends in the selected Units
/// that can crew it, or the Hero whose home it is, and the selection panel lets them out.
/// </summary>
public sealed partial class HumanPlayerInput
{
    public QueueOrderResult IssueCrewOrderForLocalPlayer(IReadOnlyList<Unit> units, Building building, bool queued = false)
    {
        if (units == null || units.Count == 0)
        {
            return new QueueOrderResult(0, 0, "No Units selected");
        }

        return RefusalToGiveOrders() is string refusal
            ? new QueueOrderResult(0, units.Count, refusal)
            : UnitCommandService.IssueCrewOrder(units, building, queued, ActiveMatch);
    }

    /// <summary>
    /// Lets <paramref name="units"/> out of the own <paramref name="building"/>, or its whole crew when none are named; of another Side's Shelter only people of the player come out.
    /// False when the player can't order that now.
    /// </summary>
    public bool ReleaseCrewForLocalPlayer(Building building, IReadOnlyList<EntityId> units)
    {
        if (RefusalToGiveOrders() != null || ActiveMatch is not MatchController match)
        {
            return false;
        }

        UnitCommandService.ReleaseCrew(LocalSide, building, units, match);
        return true;
    }

    /// <summary>What a right-click at <paramref name="screenPos"/> would do where that isn't plain: "Right-click to crew the Smelter (1/3)", a hurt Hero to heal, a Pile to gather, somebody wounded to carry to a bed, a stake to pull out, a planned road to work on, or a building to rob; empty anywhere else.</summary>
    public string RightClickHintAt(Vector2 screenPos)
    {
        if (!_selection.CanTakeOrders || _mainCamera == null || _isBoxDragging || PickedRetrainJob != null || IsClearing
            || _placementController is { IsPlacing: true } || RefusalToGiveOrders() != null)
        {
            return string.Empty;
        }

        if (!PlayerWorldPicking.TryRaycastWorld(_mainCamera, screenPos, out Node? hitNode, out Vector3 point))
        {
            return string.Empty;
        }

        return PlayerWorldPicking.FindAncestor<ClaimStake>(hitNode) is ClaimStake stake ? StakeHintFor(stake)
            : PlayerWorldPicking.FindAncestor<TraderLanding>(hitNode) is TraderLanding landing ? LandingHintFor(landing)
            : PlayerWorldPicking.FindAncestor<EventPlace>(hitNode) is EventPlace place && EventHintFor(place, point) is { Length: > 0 } wanted ? wanted
            : PlayerWorldPicking.FindAncestor<WoundedVisual>(hitNode) is WoundedVisual wounded ? WoundedHintFor(wounded)
            : PlayerWorldPicking.FindAncestor<Pile>(hitNode) is Pile pile ? PileHintFor(pile)
            : PlayerWorldPicking.FindAncestor<Entities.SideEntity>(hitNode) == null && GladeHintAt(point) is { Length: > 0 } glade ? glade
            : PlayerWorldPicking.FindAncestor<Entities.SideEntity>(hitNode) == null && RoadHintAt(point) is { Length: > 0 } road ? road
            : PlayerWorldPicking.FindAncestor<Unit>(hitNode) is Unit { Side: Simulation.SideId.Neutral } beast && BeastHintFor(beast) is { Length: > 0 } feed ? feed
            : PlayerWorldPicking.FindAncestor<Unit>(hitNode) is Unit robot ? RobotHintFor(robot)
            : HintFor(PlayerWorldPicking.FindAncestor<Building>(hitNode)) is { Length: > 0 } hint ? hint
            : RaidHintFor(hitNode, point);
    }

    private string HintFor(Building? building) => PeopleHintFor(building) is { Length: > 0 } people ? people
        : StealHintFor(building) is { Length: > 0 } steal ? steal
        : HandWorkHintFor(building) is { Length: > 0 } handWork ? handWork
        : ShelterHintFor(building) is { Length: > 0 } shelter ? shelter
        : ChargeHintFor(building) is { Length: > 0 } charge ? charge
        : CrewHintFor(building) is { Length: > 0 } crew ? crew : CarryHintFor(building);

    /// <summary>The hint of <see cref="RightClickHintAt"/> for <paramref name="building"/> under the cursor.</summary>
    public string CrewHintFor(Building? building)
    {
        if (building is not { IsAlive: true, Shown: BuildingView shown }
            || ActiveMatch is not { HasMatchEnded: false, LastView: MatchView view, Definitions: MatchDefinitions definitions }
            || shown.Detail?.Interior is not InteriorView interior
            || !CrewRules.HasPlaceFor(SelectedViews(view), LocalSide, ActiveMatch.Config.FactionOf(LocalSide), shown, definitions))
        {
            return string.Empty;
        }

        if (interior.CrewSpeed == null)
        {
            string hero = MatchConfig.DisplayNameOf(definitions.GetBuilding(building.Type).HeroHome?.Hero ?? default, ActiveMatch.Config);
            string what = SelectedViews(view).Any(CrewRules.IsOnFoot) ? "rebuild what {0} left behind" : "heal {0}";
            return $"Right-click to {string.Format(what, hero)} inside {building.DisplayName}";
        }

        return $"Right-click to crew the {building.DisplayName} ({interior.Units.Count}/{interior.Places})";
    }

    /// <summary>
    /// Takes a right-click on the own finished <paramref name="building"/> as a Crew Order for the selected Units
    /// that can crew it, or the Hero that heals there; those that Rearm there do so. False when nobody selected can go in, so the click means something else.
    /// </summary>
    private bool TryRightClickCrew(Building building, bool queued)
    {
        if (ActiveMatch is not { Definitions: MatchDefinitions definitions })
        {
            return false;
        }

        BuildingRecord record = definitions.GetBuilding(building.Type);
        List<Unit> able = [.. _selection.SelectedUnits.Where(unit => unit.Shown is UnitView shown
            && (CrewRules.CanJoin(shown, record, definitions, ActiveMatch.Config.FactionOf(LocalSide), queued) || CrewRules.IsHomeOf(shown, record)))];
        if (able.Count == 0)
        {
            return false;
        }

        SetRetrainJob(null);
        PingOrder(MatchOrderKind.Crew, building, building.GlobalPosition);
        IssueCrewOrderForLocalPlayer(able, building, queued);

        // The rest of a mixed selection keeps to what it does, except those the building supplies.
        List<Unit> rearming = record.RearmGood is DefinitionId good
            ? [.. _selection.SelectedUnits.Where(unit => !able.Contains(unit) && unit.Shown is UnitView shown
                && definitions.GetUnit(CrewRules.JobFor(shown, queued)).Weapon?.Magazine?.Good == good)]
            : [];
        if (rearming.Count > 0 && queued)
        {
            IssueQueuedOrderForLocalPlayer(rearming, MatchOrderKind.Rearm, building, building.GlobalPosition);
        }
        else if (rearming.Count > 0)
        {
            IssueRearmOrderForLocalPlayer(rearming, building);
        }

        return true;
    }

    /// <summary>Why the local player can give no Order now; null when they can.</summary>
    private string? RefusalToGiveOrders()
    {
        if (IsSpectating)
        {
            return SpectatingRefusal;
        }

        return LanSession.From(this) is { IsLanMatch: true, IsGameplayReady: false } ? "Match not ready" : null;
    }
}
