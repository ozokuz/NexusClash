using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Production;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Victory;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Net;

/// <summary>
/// Writes and reads a <see cref="MatchView"/> for a LAN Guest. The Team's fog grid is not sent
/// (story 48): a decoded view's <see cref="MatchView.Fog"/> is null and the Guest works its fog out
/// from the sight of the entities in the view.
/// </summary>
public static partial class MatchViewCodec
{
    public static void Write(PacketWriter writer, MatchView view)
    {
        System.ArgumentNullException.ThrowIfNull(writer);
        System.ArgumentNullException.ThrowIfNull(view);
        writer.Write(view.Tick);
        writer.Write(view.Epoch);
        writer.Write(view.Viewer.Side);

        writer.WriteCount(view.Sides.Count);
        foreach (SideView side in view.Sides)
        {
            WriteSide(writer, side);
        }

        writer.WriteCount(view.Units.Count);
        foreach (UnitView unit in view.Units)
        {
            WriteUnit(writer, unit);
        }

        writer.WriteCount(view.Buildings.Count);
        foreach (BuildingView building in view.Buildings)
        {
            WriteBuilding(writer, building);
        }

        writer.WriteCount(view.Deposits.Count);
        foreach (DepositView deposit in view.Deposits)
        {
            writer.Write(deposit.Id);
            writer.Write(deposit.Good);
            writer.Write(deposit.Position);
            writer.Write(deposit.MaxYield);
            writer.Write(deposit.Yield);
            writer.Write(deposit.IsVisible);
            writer.Write((byte)deposit.Kind);
            writer.Write((byte)deposit.Youth);
        }

        WriteOutcome(writer, view.Outcome);
        WriteAreas(writer, view.Areas);
        WritePiles(writer, view.Piles);
        WriteMarket(writer, view.Market);
        WriteLand(writer, view.Land);
        WriteControlled(writer, view);
        WriteBuyouts(writer, view.Buyouts);
        WriteFences(writer, view.Fences);
        WriteBackMarket(writer, view.BackMarket);
        WriteCards(writer, view.Cards);
        WriteTells(writer, view.Tells);
        WriteAuctionHouse(writer, view.AuctionHouse);
        WriteShocks(writer, view.Shocks);
        WriteRoads(writer, view.Roads);
        WriteCarts(writer, view.Carts);
        WriteSmokes(writer, view.Smokes);
        WriteBeams(writer, view.BrokenBeams);
        WriteWeather(writer, view.Weather);
    }

    /// <summary>Reads a view written by <see cref="Write"/>; throws <see cref="System.IO.InvalidDataException"/> on a bad packet.</summary>
    public static MatchView Read(PacketReader reader)
    {
        System.ArgumentNullException.ThrowIfNull(reader);
        long tick = reader.ReadInt64();
        int epoch = reader.ReadInt32();
        SideId? viewerSide = reader.ReadOptionalSide();
        Viewer viewer = viewerSide is SideId side ? Viewer.Of(side) : Viewer.Spectator;

        var sides = new SideView[reader.ReadCount()];
        for (int i = 0; i < sides.Length; i++)
        {
            sides[i] = ReadSide(reader);
        }

        var units = new UnitView[reader.ReadCount()];
        for (int i = 0; i < units.Length; i++)
        {
            units[i] = ReadUnit(reader);
        }

        var buildings = new BuildingView[reader.ReadCount()];
        for (int i = 0; i < buildings.Length; i++)
        {
            buildings[i] = ReadBuilding(reader);
        }

        var deposits = new DepositView[reader.ReadCount()];
        for (int i = 0; i < deposits.Length; i++)
        {
            deposits[i] = new DepositView(
                reader.ReadEntityId(),
                reader.ReadDefinitionId(),
                reader.ReadVector3(),
                reader.ReadInt32(),
                reader.ReadInt32(),
                reader.ReadBool(),
                reader.ReadEnum<DepositKind>())
            { Youth = reader.ReadEnum<DepositYouth>() };
        }

        MatchOutcome outcome = ReadOutcome(reader);
        return new MatchView(tick, epoch, viewer, [.. sides], [.. units], [.. buildings], [.. deposits], null, outcome)
        {
            Areas = ReadAreas(reader),
            Piles = ReadPiles(reader),
            Market = ReadMarket(reader),
            Land = ReadLand(reader),
            Controlled = [.. ReadControlled(reader)],
            Buyouts = ReadBuyouts(reader),
            Fences = ReadFences(reader),
            BackMarket = ReadBackMarket(reader),
            Cards = ReadCards(reader),
            Tells = ReadTells(reader),
            AuctionHouse = ReadAuctionHouse(reader),
            Shocks = ReadShocks(reader),
            Roads = ReadRoads(reader),
            Carts = ReadCarts(reader),
            Smokes = ReadSmokes(reader),
            BrokenBeams = ReadBeams(reader),
            Weather = ReadWeather(reader),
        };
    }

    public static void WriteOutcome(PacketWriter writer, MatchOutcome outcome)
    {
        System.ArgumentNullException.ThrowIfNull(writer);
        System.ArgumentNullException.ThrowIfNull(outcome);
        writer.Write(outcome.IsOver);
        WriteOptional(writer, outcome.WinningTeam?.Index);
        writer.Write(outcome.IsDraw);
        writer.Write((byte)outcome.EndReason);
        writer.WriteCount(outcome.DefeatGroups.Count);
        foreach (ValueList<SideId> group in outcome.DefeatGroups)
        {
            writer.WriteCount(group.Count);
            foreach (SideId side in group)
            {
                writer.Write(side);
            }
        }

        writer.Write(outcome.FinalTick);
    }

    public static MatchOutcome ReadOutcome(PacketReader reader)
    {
        System.ArgumentNullException.ThrowIfNull(reader);
        bool isOver = reader.ReadBool();
        int? winner = ReadOptionalInt(reader);
        bool isDraw = reader.ReadBool();
        MatchEndReason reason = reader.ReadEnum<MatchEndReason>();
        var groups = new ValueList<SideId>[reader.ReadCount()];
        for (int i = 0; i < groups.Length; i++)
        {
            var group = new SideId[reader.ReadCount()];
            for (int j = 0; j < group.Length; j++)
            {
                group[j] = reader.ReadSide();
            }

            groups[i] = [.. group];
        }

        long finalTick = reader.ReadInt64();
        return new MatchOutcome(isOver, winner is int team ? new TeamId(team) : null, isDraw, reason, [.. groups], finalTick);
    }

    private static void WriteSide(PacketWriter writer, SideView side)
    {
        writer.Write(side.Side);
        writer.Write(side.Team.Index);
        writer.Write(side.Faction);
        writer.Write(side.IsDefeated);
        writer.Write(side.Owner);
        writer.Write(side.Goods.HasValue);
        if (side.Goods is GoodAmounts goods)
        {
            WriteGoods(writer, goods);
        }

        WriteOptional(writer, side.UnitCount);
        writer.Write(side.UnitCap);
        WriteHero(writer, side.Hero);
        WriteOptional(writer, side.HalfPlacesUsed);
        WriteRuleStates(writer, side.RuleStates);
        WriteBooks(writer, side.Books);
        WriteWorth(writer, side.Worth);
        WriteShares(writer, side.Shares);
        WriteSideLand(writer, side.Land);
        WriteBroker(writer, side.Broker);
        WriteLines(writer, side.MarketLines);
        WritePocket(writer, side.Pocket);
        WriteTotals(writer, side.Power);
        WriteTier(writer, side.Tier);
        WriteResearch(writer, side.Research);
        WriteFood(writer, side.Food);
        WriteMood(writer, side.Mood);
        WriteShelter(writer, side.Shelter);
        WriteOffers(writer, side.Offers);
    }

    private static SideView ReadSide(PacketReader reader)
    {
        SideId side = reader.ReadSide();
        TeamId team = new(reader.ReadInt32());
        DefinitionId faction = reader.ReadDefinitionId();
        bool defeated = reader.ReadBool();
        SideId? owner = reader.ReadOptionalSide();
        GoodAmounts? goods = reader.ReadBool() ? ReadGoods(reader) : null;
        return new SideView(side, team, faction, defeated, goods, ReadOptionalInt(reader), reader.ReadInt32(), ReadHero(reader), ReadOptionalInt(reader))
        {
            Owner = owner,
            RuleStates = ReadRuleStates(reader),
            Books = ReadBooks(reader),
            Worth = ReadWorth(reader),
            Shares = ReadShares(reader),
            Land = ReadSideLand(reader),
            Broker = ReadBroker(reader),
            MarketLines = ReadLines(reader),
            Pocket = ReadPocket(reader),
            Power = ReadTotals(reader),
            Tier = ReadTier(reader),
            Research = ReadResearch(reader),
            Food = ReadFood(reader),
            Mood = ReadMood(reader),
            Shelter = ReadShelter(reader),
            Offers = ReadOffers(reader),
        };
    }

    private static void WriteUnit(PacketWriter writer, UnitView unit)
    {
        writer.Write(unit.Id);
        writer.Write(unit.Side);
        writer.Write(unit.Definition);
        writer.Write(unit.Position);
        writer.Write(unit.Yaw);
        writer.Write(unit.Hp);
        writer.Write(unit.MaxHp);
        writer.Write(unit.IsMoving);
        writer.Write((ulong)unit.Conditions);
        writer.Write(unit.Armour);
        WriteOptionalByte(writer, unit.Goal is NeutralGoalKind goal ? (byte)goal : null);
        if (unit.Conditions.HasFlag(UnitConditionFlags.SeesLess))
        {
            writer.Write(unit.SightLimit ?? 0f);
        }

        WriteLoad(writer, unit.Load);
        writer.Write(unit.Detail != null);
        if (unit.Detail is not UnitDetail detail)
        {
            return;
        }

        WriteOptionalByte(writer, detail.Gathering is GatheringPhase gathering ? (byte)gathering : null);
        WriteOptionalDefinition(writer, detail.Cargo);
        writer.Write(detail.CargoAmount);
        writer.Write(detail.CargoCapacity);
        WriteOptionalByte(writer, detail.Building is BuilderPhase building ? (byte)building : null);
        WriteOptionalByte(writer, detail.CombatOrder is CombatOrder order ? (byte)order : null);
        writer.Write((byte)detail.Stop);
        WriteOptional(writer, detail.Ammo);
        writer.Write(detail.MagazineCapacity);
        writer.Write(detail.AutoRearm);
        writer.Write(detail.QueuedOrders);
        writer.Write((byte)detail.Activity.Kind);
        WriteOptionalDefinition(writer, detail.Activity.Subject);
        WriteOptionalDefinition(writer, detail.Activity.Good);
        WriteOptionalDefinition(writer, detail.Activity.Job);
        writer.Write(detail.Targets.Station);
        writer.Write(detail.Targets.Deposit);
        writer.Write(detail.Targets.ConstructionSite);
        writer.Write(detail.Targets.Attack);
        writer.Write(detail.Targets.RearmStation);
        writer.Write(detail.IsIdle);
        writer.Write(detail.EndsWithLoopingOrder);
        writer.Write(detail.IsOneTimeDelivery);
        writer.Write(detail.IsBuildingInReach);
        writer.Write(detail.HaulsFor);
        WriteBattery(writer, detail.Battery);
        WriteAir(writer, detail.Air);
        WriteSupply(writer, detail);
        WriteOptionalDefinition(writer, detail.JobAfterOrders);
        WriteHeroPart(writer, detail.Hero);
        writer.Write(detail.Route != null);
        if (detail.Route is RouteView route)
        {
            WriteOptionalPoint(writer, route.Current);
            writer.Write(route.Destination.HasValue);
            if (route.Destination is Vector3 destination)
            {
                writer.Write(destination);
            }

            writer.WriteCount(route.Path.Count);
            foreach (Vector3 point in route.Path)
            {
                writer.Write(point);
            }

            writer.WriteCount(route.Queued.Count);
            foreach (RoutePoint point in route.Queued)
            {
                writer.Write((ushort)point.Kind);
                writer.Write(point.Point);
            }
        }
    }

    private static UnitView ReadUnit(PacketReader reader)
    {
        EntityId id = reader.ReadEntityId();
        SideId side = reader.ReadOwner();
        DefinitionId definition = reader.ReadDefinitionId();
        Vector3 position = reader.ReadVector3();
        float yaw = reader.ReadSingle();
        int hp = reader.ReadInt32();
        int maxHp = reader.ReadInt32();
        bool moving = reader.ReadBool();
        var conditions = (UnitConditionFlags)reader.ReadUInt64();
        int armour = reader.ReadInt32();
        NeutralGoalKind? goal = reader.ReadBool() ? reader.ReadEnum<NeutralGoalKind>() : null;
        float? sightLimit = conditions.HasFlag(UnitConditionFlags.SeesLess) ? reader.ReadSingle() : null;
        GoodAmount? load = ReadLoad(reader);
        UnitDetail? detail = null;
        if (reader.ReadBool())
        {
            GatheringPhase? gathering = reader.ReadBool() ? reader.ReadEnum<GatheringPhase>() : null;
            DefinitionId? cargo = ReadOptionalDefinition(reader);
            int cargoAmount = reader.ReadInt32();
            int cargoCapacity = reader.ReadInt32();
            BuilderPhase? building = reader.ReadBool() ? reader.ReadEnum<BuilderPhase>() : null;
            CombatOrder? combatOrder = reader.ReadBool() ? reader.ReadEnum<CombatOrder>() : null;
            CombatStop stop = reader.ReadEnum<CombatStop>();
            int? ammo = ReadOptionalInt(reader);
            int magazine = reader.ReadInt32();
            bool autoRearm = reader.ReadBool();
            int queued = reader.ReadInt32();
            var activity = new UnitActivity(
                reader.ReadEnum<UnitActivityKind>(),
                ReadOptionalDefinition(reader),
                ReadOptionalDefinition(reader),
                ReadOptionalDefinition(reader));
            var targets = new OrderTargets(
                reader.ReadEntityId(), reader.ReadEntityId(), reader.ReadEntityId(), reader.ReadEntityId(), reader.ReadEntityId());
            bool isIdle = reader.ReadBool();
            bool endsWithLoopingOrder = reader.ReadBool();
            bool oneTimeDelivery = reader.ReadBool();
            bool buildingInReach = reader.ReadBool();
            EntityId haulsFor = reader.ReadEntityId();
            BatteryView? battery = ReadBattery(reader);
            AirView? air = ReadAir(reader);
            (bool canRearm, SupplyView? supply) = ReadSupply(reader);
            DefinitionId? jobAfterOrders = ReadOptionalDefinition(reader);
            HeroUnitView? hero = ReadHeroPart(reader);
            RouteView? route = null;
            if (reader.ReadBool())
            {
                RoutePoint? current = ReadOptionalPoint(reader);
                Vector3? destination = reader.ReadBool() ? reader.ReadVector3() : null;
                var path = new Vector3[reader.ReadCount()];
                for (int i = 0; i < path.Length; i++)
                {
                    path[i] = reader.ReadVector3();
                }

                var queuedPoints = new RoutePoint[reader.ReadCount()];
                for (int i = 0; i < queuedPoints.Length; i++)
                {
                    queuedPoints[i] = new RoutePoint(reader.ReadWideEnum<MatchOrderKind>(), reader.ReadVector3());
                }

                route = new RouteView(current, destination, [.. path], [.. queuedPoints]);
            }

            detail = new UnitDetail(gathering, cargo, cargoAmount, cargoCapacity, building, combatOrder, stop, ammo, magazine, autoRearm, queued, route, activity,
                targets, isIdle, endsWithLoopingOrder, oneTimeDelivery, buildingInReach, jobAfterOrders, hero)
            {
                HaulsFor = haulsFor,
                Battery = battery,
                Air = air,
                CanRearm = canRearm,
                Supply = supply,
            };
        }

        return new UnitView(id, side, definition, position, yaw, hp, maxHp, moving, detail, conditions, armour, sightLimit) { Goal = goal, Load = load };
    }

    private static void WriteBuilding(PacketWriter writer, BuildingView building)
    {
        writer.Write(building.Id);
        writer.Write(building.Side);
        writer.Write(building.Definition);
        writer.Write(building.Position);
        writer.Write(building.Yaw);
        writer.Write(building.Footprint);
        writer.Write(building.IsRemembered);
        WriteOptional(writer, building.Hp);
        writer.Write(building.MaxHp);
        WriteOptionalBool(writer, building.IsUnderConstruction);
        WriteOptional(writer, building.ConstructionProgress);
        WriteOptionalBool(writer, building.IsDeconstructing);
        WriteOptional(writer, building.DeconstructProgress);
        writer.Write((uint)building.Conditions);
        WriteSwitch(writer, building.Switching);
        WriteUpgrade(writer, building.Upgrade);
        WriteFolding(writer, building.Folding);
        WriteStores(writer, building.Stores);
        WritePower(writer, building.Power);
        WriteCommons(writer, building.Commons);
        WriteGuests(writer, building.Guests);
        writer.Write((byte)(building.Tier is int tier ? tier + 1 : 0));
        WritePost(writer, building.Post);
        WriteKnowHow(writer, building.KnowHow);
        writer.Write(building.Detail != null);
        if (building.Detail is BuildingDetail detail)
        {
            writer.Write(detail.Builders);
            writer.Write(detail.ConstructionSecondsLeft);
            WriteFactory(writer, detail.ProductionBuilding);
            WriteFactory(writer, detail.AutomaticFactory);
            writer.Write(detail.Turret != null);
            if (detail.Turret is TurretView turret)
            {
                writer.Write(turret.OutOfAmmo);
                WriteOptional(writer, turret.StockpileAmmo);
                WriteOptionalDefinition(writer, turret.Target);
                writer.Write(turret.TargetId);
                WriteOptional(writer, turret.ShotsLeft);
            }

            writer.Write(detail.UnderAttackSeconds);
            ArrivalViewCodec.Write(writer, detail.Arrivals);
            WriteInterior(writer, detail.Interior);
            WriteHeroHome(writer, detail.HeroHome);
            WriteOptional(writer, detail.SecondsLeft);
            WriteNeighbours(writer, detail.Neighbours);
            writer.Write(detail.RetrainDiscount);
            WriteNeighbourhood(writer, detail.Neighbourhood);
            WriteStoresDetail(writer, detail);
            WriteWorkshop(writer, detail.Workshop);
            WriteCharging(writer, detail.Charging);
            WriteCare(writer, detail.Care);
            WriteOptionalBool(writer, detail.PostSwitch);
        }
    }

    private static BuildingView ReadBuilding(PacketReader reader)
    {
        EntityId id = reader.ReadEntityId();
        SideId side = reader.ReadOwner();
        DefinitionId definition = reader.ReadDefinitionId();
        Vector3 position = reader.ReadVector3();
        float yaw = reader.ReadSingle();
        Vector2 footprint = reader.ReadVector2();
        bool remembered = reader.ReadBool();
        int? hp = ReadOptionalInt(reader);
        int maxHp = reader.ReadInt32();
        bool? underConstruction = ReadOptionalBool(reader);
        float? constructionProgress = ReadOptionalFloat(reader);
        bool? deconstructing = ReadOptionalBool(reader);
        float? deconstructProgress = ReadOptionalFloat(reader);
        var conditions = (BuildingConditionFlags)reader.ReadUInt32();
        RecipeSwitchView? switching = ReadSwitch(reader);
        UpgradeView? upgrade = ReadUpgrade(reader);
        FoldingView? folding = ReadFolding(reader);
        ValueList<StoreView> stores = ReadStores(reader);
        BuildingPowerView? power = ReadPower(reader);
        CommonsView? commons = ReadCommons(reader);
        ValueList<SideId> guests = ReadGuests(reader);
        int tier = reader.ReadByte() - 1;
        PostView? post = ReadPost(reader);
        KnowHowView? knowHow = ReadKnowHow(reader);
        BuildingDetail? detail = null;
        if (reader.ReadBool())
        {
            int builders = reader.ReadInt32();
            float secondsLeft = reader.ReadSingle();
            FactoryView? productionBuilding = ReadFactory(reader);
            FactoryView? automaticFactory = ReadFactory(reader);
            TurretView? turret = reader.ReadBool()
                ? new TurretView(reader.ReadBool(), ReadOptionalInt(reader), ReadOptionalDefinition(reader), reader.ReadEntityId(), ReadOptionalInt(reader))
                : null;
            detail = new BuildingDetail(
                builders, secondsLeft, productionBuilding, automaticFactory, turret, reader.ReadSingle(), ArrivalViewCodec.Read(reader), ReadInterior(reader),
                ReadHeroHome(reader), ReadOptionalFloat(reader), ReadNeighbours(reader), reader.ReadSingle(), ReadNeighbourhood(reader));
            detail = ReadStoresDetail(reader, detail) with { Workshop = ReadWorkshop(reader), Charging = ReadCharging(reader), Care = ReadCare(reader), PostSwitch = ReadOptionalBool(reader) };
        }

        return new BuildingView(
            id, side, definition, position, yaw, footprint, remembered, hp, maxHp,
            underConstruction, constructionProgress, deconstructing, deconstructProgress, detail, conditions, switching, upgrade, folding)
        {
            Stores = stores,
            Power = power,
            Commons = commons,
            Guests = guests,
            Tier = tier < 0 ? null : tier,
            Post = post,
            KnowHow = knowHow,
        };
    }

    private static void WriteFactory(PacketWriter writer, FactoryView? factory)
    {
        writer.Write(factory != null);
        if (factory == null)
        {
            return;
        }

        writer.WriteCount(factory.Waiting.Count);
        foreach (DefinitionId waiting in factory.Waiting)
        {
            writer.Write(waiting);
        }

        writer.Write(factory.Active.HasValue);
        if (factory.Active is DefinitionId active)
        {
            writer.Write(active);
        }

        writer.Write(factory.IsProducing);
        writer.Write(factory.Progress);
        writer.Write(factory.RemainingSeconds);
        writer.Write(factory.IsPaused);
        writer.Write((byte)factory.Block);
        WriteGoods(writer, factory.Missing);
        WriteOptionalDefinition(writer, factory.Recipe);
        WriteOptional(writer, factory.Tiredness);
    }

    private static FactoryView? ReadFactory(PacketReader reader)
    {
        if (!reader.ReadBool())
        {
            return null;
        }

        var waiting = new DefinitionId[reader.ReadCount()];
        for (int i = 0; i < waiting.Length; i++)
        {
            waiting[i] = reader.ReadDefinitionId();
        }

        DefinitionId? active = reader.ReadBool() ? reader.ReadDefinitionId() : null;
        return new FactoryView(
            [.. waiting],
            active,
            reader.ReadBool(),
            reader.ReadSingle(),
            reader.ReadSingle(),
            reader.ReadBool(),
            reader.ReadEnum<ProductionBlock>(),
            ReadGoods(reader),
            ReadOptionalDefinition(reader),
            ReadOptionalFloat(reader));
    }

    private static void WriteGoods(PacketWriter writer, GoodAmounts goods)
    {
        writer.WriteCount(goods.Count);
        foreach (GoodAmount amount in goods)
        {
            writer.Write(amount.Good);
            writer.Write(amount.Amount);
        }
    }

    private static GoodAmounts ReadGoods(PacketReader reader)
    {
        var goods = new GoodAmount[reader.ReadCount()];
        for (int i = 0; i < goods.Length; i++)
        {
            goods[i] = new GoodAmount(reader.ReadDefinitionId(), reader.ReadInt32());
        }

        return [.. goods];
    }
}
