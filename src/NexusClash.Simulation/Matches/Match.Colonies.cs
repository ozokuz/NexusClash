using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Research;
using NexusClash.Simulation.Tiers;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// A second HQ that is a colony (<see cref="FoundColony"/>). It grows by Bills and needs of its own, just as the main HQ does (Match.Tiers.cs), and what stands nearer to it than to any other HQ of its Side
/// may be built and made as far as the colony has come, with all the Side knows and the one closed way it was founded with. The Unit cap stays that of the main HQ. A Side has one at a time.
/// </summary>
public sealed partial class Match
{
    private readonly List<ColonyState> _colonies = [];

    internal ColonyState? ColonyOf(SideId side) => _colonies.Find(colony => colony.Side == side);

    /// <summary>What <paramref name="hq"/> grows by: that of its Side for the main HQ, its own for a colony, null for any other building.</summary>
    internal SideTier? GrowthAt(BuildingState hq) =>
        TierStateOf(hq.Side) is not SideTier main ? null : main.Hq == hq.Id ? main : ColonyOf(hq.Side)?.Growth is SideTier own && own.Hq == hq.Id ? own : null;

    /// <summary>The colony of <paramref name="side"/> when <paramref name="place"/> is nearer to it than to any other HQ of its own; null otherwise.</summary>
    internal ColonyState? ColonyAt(SideId side, Vector3 place) => ColonyOf(side) is ColonyState colony && IsNearest(place, HqPlacesOf(side, colony)) ? colony : null;

    /// <summary>Where the finished HQs of <paramref name="side"/> stand, its colony first.</summary>
    private List<Vector3> HqPlacesOf(SideId side, ColonyState colony)
    {
        List<Vector3> places = [];
        foreach (BuildingState building in _buildings)
        {
            if (building.Side == side && building is { IsAlive: true, IsUnderConstruction: false } && IsHq(building))
            {
                places.Insert(building.Id == colony.Growth.Hq ? 0 : places.Count, building.Position);
            }
        }

        return places;
    }

    /// <summary>True when the first of <paramref name="hqs"/> is the nearest to <paramref name="place"/>.</summary>
    private static bool IsNearest(Vector3 place, List<Vector3> hqs)
    {
        for (int i = 1; i < hqs.Count; i++)
        {
            if (UnitMover.FlatDistance(hqs[i], place) <= UnitMover.FlatDistance(hqs[0], place))
            {
                return false;
            }
        }

        return hqs.Count > 0;
    }

    /// <summary>Everything around <paramref name="colony"/> that a need can ask for.</summary>
    internal ColonyLife LifeAt(ColonyState colony)
    {
        List<Vector3> hqs = HqPlacesOf(colony.Side, colony);
        int least = LearnedEffect<FoundColony>(colony.Side)?.People ?? 1;
        (int halves, int people, int beds, int meals, int homes, int upgraded) = (0, 0, 0, 0, 0, 0);
        foreach (UnitState unit in EveryUnit())
        {
            if (unit.Side == colony.Side && unit is { IsAlive: true, Hero: null } && IsNearest(unit.Position, hqs))
            {
                halves += HalfPlacesOf(unit);
                people++;
            }
        }

        foreach (BuildingState building in _buildings)
        {
            if (building.Side == colony.Side && building is { IsAlive: true, IsUnderConstruction: false } && IsNearest(building.Position, hqs))
            {
                beds += HousingOf(building);
                meals += _stores?.At(building.Id) is BuildingStores at && KeepsFood(at) ? _stores.MealsAt(at) : 0;
                bool isHome = Definitions.CanUpgradeHome(building.Definition, Mode);
                homes += isHome ? 1 : 0;
                upgraded += isHome && HomeUpgradeOf(building) != null ? 1 : 0;
            }
        }

        return new ColonyLife(colony.Growth.Hq, SimMath.Max(halves, least * UnitRecord.WholePlace), SimMath.Max(people, least), beds, meals, homes, upgraded);
    }

    private OrderRejection SubmitFoundColony(SideId issuer, MatchOrder order)
    {
        OrderRejection rejection = ValidateOwnBuilding(issuer, order.Target, out BuildingState? hq);
        if (rejection != OrderRejection.None)
        {
            return rejection;
        }

        if (LearnedEffect<FoundColony>(issuer) == null || ResearchOf(issuer) is not SideResearch research || TierStateOf(issuer) is not SideTier main)
        {
            return OrderRejection.NeedsTechnology;
        }

        if (!hq!.IsStanding || !IsHq(hq) || main.Hq == hq.Id || ColonyOf(issuer) != null)
        {
            return OrderRejection.NeedsSecondHq;
        }

        int? open = order.Definition is DefinitionId way ? research.Tree.NumberOf(way) : null;
        if (order.Definition != null && (open is not int number || !research.Tree.WaysForColony(research.Known, ShownTo(issuer)).Contains(number)))
        {
            return OrderRejection.InvalidOrder;
        }

        ColonyState colony = new() { Side = issuer, Open = open };
        colony.Growth.Hq = hq.Id;
        _colonies.Add(colony);
        Fog.NoteNewTier(hq);
        NoteStatecraft(issuer, hq.Position, StatecraftNewsKind.ColonyFounded);
        return OrderRejection.None;
    }

    /// <summary><paramref name="hq"/> of <paramref name="colony"/> is gone, and so is the colony. What was built there goes on.</summary>
    private void EndColony(ColonyState colony, BuildingState hq)
    {
        if (TierAt(colony.Side, colony.Growth).IsSeenThroughFog)
        {
            Fog.Forget(hq.Id);
        }

        hq.IsShut = false;
        _colonies.Remove(colony);
        if (!IsDefeated(colony.Side))
        {
            NoteStatecraft(colony.Side, hq.Position, StatecraftNewsKind.ColonyLost);
        }
    }

    /// <summary>The colony of <paramref name="side"/> becomes its main HQ. It keeps its Tier when that is the higher one: the Side has lost one of its own with the main HQ before this. What was on its Bill lies there again.</summary>
    private BuildingState? InheritFromColony(SideId side, SideTier main)
    {
        if (ColonyOf(side) is not ColonyState colony || !_buildingsById.TryGetValue(colony.Growth.Hq, out BuildingState? hq) || !hq.IsAlive)
        {
            return null;
        }

        CancelUpgradeOf(colony.Growth);
        _colonies.Remove(colony);
        main.Tier = SimMath.Max(main.Tier, colony.Growth.Tier);
        main.Heard = SimMath.Max(main.Heard, main.Tier);
        return hq;
    }

    private void WalkColonies(IStateWalker walker) => WalkList(walker, _colonies, colony => ColonyState.Walked(walker, colony));

    /// <summary>Counts the people of <paramref name="side"/> who are as far away from its HQ as the deed asks for.</summary>
    private void LookFarAway(SideId side)
    {
        if (ResearchOf(side)?.WantedDeed(DeedKind.StayFarAway) is not DeedRecord deed)
        {
            return;
        }

        Vector3 home = HqPlaceOf(side);
        Vector2 size = Map?.Size ?? Settings.MapSize;
        float far = SimMath.Max(size.X, size.Y) * deed.AwayPercent / 100f;
        int away = 0;
        foreach (UnitState unit in EveryUnit())
        {
            away += unit.Side == side && unit.IsAlive && UnitMover.FlatDistance(home, unit.Position) > far ? 1 : 0;
        }

        NoteDeed(side, DeedKind.StayFarAway, away);
    }
}
