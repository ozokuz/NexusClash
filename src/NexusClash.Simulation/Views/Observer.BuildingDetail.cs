using System.Collections.Generic;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Production;
using NexusClash.Simulation.Reasons;

namespace NexusClash.Simulation.Views;

/// <summary>What a building's own Team sees of it.</summary>
public static partial class Observer
{
    /// <summary>How long work of <paramref name="seconds"/> at full speed takes at <paramref name="speed"/>; unchanged while it stands still.</summary>
    private static float SecondsLeftAt(float speed, float seconds) => speed > 0f ? seconds / speed : seconds;

    private static RecipeSwitchView? SwitchOf(BuildingState building) =>
        building.AutomaticFactory is { IsSwitching: true, Recipe: DefinitionId recipe } cycle ? new RecipeSwitchView(recipe, cycle.SwitchSecondsLeft) : null;

    /// <param name="ownGoods">False for an ally's building: it shows no amounts of that Side's Goods.</param>
    private static BuildingDetail DetailOf(Match match, BuildingState building, bool ownGoods, SideId? viewer)
    {
        FactoryView? productionBuilding = null;
        if (building.ProductionBuilding is ProductionBuildingState queue)
        {
            productionBuilding = new FactoryView(
                [.. queue.Waiting],
                queue.HasActiveBuild ? queue.ActiveUnit : null,
                queue.HasActiveBuild,
                queue.Progress,
                SecondsLeftAt(match.WorkSpeedOf(building), queue.RemainingSeconds),
                queue.IsPaused,
                queue.Block,
                ownGoods ? queue.Missing : default);
        }

        FactoryView? automatic = null;
        if (building.AutomaticFactory is AutomaticFactoryState cycle)
        {
            automatic = new FactoryView(
                [],
                null,
                cycle.IsProducing,
                cycle.Progress,
                SecondsLeftAt(match.WorkSpeedOf(building), cycle.RemainingSeconds),
                cycle.IsPaused,
                cycle.Block,
                ownGoods ? cycle.Missing : default,
                cycle.Recipe,
                match.Definitions.GetBuilding(building.Definition).Field is FieldRecord field ? cycle.TirednessOf(field) : null);
        }

        TurretView? turret = null;
        if (building.Turret is TurretState weapon)
        {
            // TryLocate finds only a live Unit the viewer sees, so neither its id nor its kind leaks.
            bool aiming = TryLocate(match, weapon.Target, viewer, out _);
            turret = new TurretView(
                weapon.OutOfAmmo,
                ownGoods && match.Definitions.GetBuilding(building.Definition).WeaponGood is DefinitionId good
                    ? match.Goods.Available(building.Side, new GoodsContext(building.Id, building.Position) { Reach = GoodsReach.InTray }, good)
                    : null,
                aiming ? DefinitionOf(match, weapon.Target) : null,
                aiming ? weapon.Target : EntityId.None,
                match.Definitions.GetBuilding(building.Definition).Magazine > 0 ? weapon.ShotsLeft : null);
        }

        int builders = match.CountActiveBuilders(building.Id);
        float speed = BuildingState.ConstructionSpeedMultiplier(builders, match.Definitions.Rules);
        float secondsLeft = building.IsUnderConstruction && speed > 0f
            ? SimMath.Max(0f, building.ConstructionDuration - building.ConstructionElapsed) / speed
            : 0f;
        return new BuildingDetail(
            builders,
            secondsLeft,
            productionBuilding,
            automatic,
            turret,
            building.UnderAttackRemaining,
            building.Side == SideId.Neutral ? null : ArrivalView.Of(match, building),
            InteriorView.Of(match, building),
            HeroHomeOf(match, building, ownGoods),
            building.Conditions.IsTemporary ? building.Conditions.SecondsLeft : null,
            match.NeighbourBonusOf(building),
            match.RetrainDiscountOf(building),
            NeighbourhoodOf(match, building))
        {
            TraySize = match.Stores?.At(building.Id) is { Depot: null, Site: null, Bill: null, Larder: null, OnShelf: null } trays ? trays.Size : null,
            Haulers = HaulersOf(match, building.Id),
            Hauling = match.HaulingAt(building) is (EntityId depot, HaulingState state) ? new HaulingView(depot, state) : null,
            HasFirstCall = match.Stores?.FirstCallOf(building.Side) == building.Id,
            IsFront = match.Mode.Supply != null && !match.Definitions.GetBuilding(building.Definition).IsHq && match.Stores?.At(building.Id) is { Depot: not null } depotAt ? depotAt.IsFront : null,
            Workshop = WorkshopOf(match, building),
            CartYard = CartYardOf(match, building),
            Home = building.Side != SideId.Neutral && match.Definitions.CanUpgradeHome(building.Definition, match.Mode) ? new HomeView(match.HousingOf(building), building.Works.Planned) : null,
            Charging = ChargingOf(match, building),
            Care = CareOf(match, building),
            PostSwitch = PostSwitchOf(match, building),
            Learning = LearningDetailOf(match, building),
            Standstill = StandstillOf(match, building, ownGoods),
        };
    }

    /// <summary>The Orders that would help are for who may give them.</summary>
    private static Standstill? StandstillOf(Match match, BuildingState building, bool isOwn) =>
        match.ShownReasonOf(building) is Standstill why ? (isOwn ? why : why with { Helps = [] }) : null;

    /// <summary>What lies at <paramref name="building"/>, and for its own <paramref name="team"/> how much fits. Others see what was brought for a Bill, but not that one waits there with nothing on it yet, and nothing of a shelf behind a locked door.</summary>
    private static ValueList<StoreView> StoresOf(Match match, BuildingState building, bool team)
    {
        if (match.Stores is not LocalStores stores || stores.At(building.Id) is not BuildingStores at)
        {
            return [];
        }

        List<StoreView> views = [];
        foreach (GoodsStore store in at.All)
        {
            bool isLocked = store.Role == StoreRole.InTray && match.CommonsOf(building) is { IsLocked: true };
            if (!team && (isLocked || (store.Role == StoreRole.Bill && store.TotalHeld() == 0)))
            {
                continue;
            }

            views.Add(new StoreView(store.Role, stores.HeldIn(store), team ? stores.LimitsOf(store) : default, team ? store.Room : 0)
            {
                Coming = team ? stores.ComingTo(store) : [],
                Keeps = team && store.Role == StoreRole.Depot ? KeepsOf(stores, at) : [],
            });
        }

        return [.. views];
    }

    private static HaulersView? HaulersOf(Match match, EntityId building)
    {
        if (match.Stores?.At(building) is not { Depot: not null } depot || match.Definitions.GetBuilding(match.GetBuilding(building).Definition).Sharing != null)
        {
            return null;
        }

        List<EntityId> haulers = match.Stores.HaulersOf(building);
        return new HaulersView(depot.Haulers, haulers.Count, haulers.FindAll(hauler => match.Stores.HaulOf(hauler) != null).Count);
    }
}
