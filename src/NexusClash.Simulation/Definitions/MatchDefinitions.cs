using System;
using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Definitions;

/// <summary>
/// Every definition record a match uses: the match rules, the Bot tuning, and the Goods, Units,
/// buildings, factory recipes, Factions, Match modes and Environments keyed by id, each list in its authored order. All Factions
/// share the one catalogue. Construction checks that ids are unique, that every id a record names
/// exists and that all HQs share one footprint.
/// </summary>
public sealed partial class MatchDefinitions
{
    private readonly Dictionary<DefinitionId, GoodRecord> _goodsById;
    private readonly Dictionary<DefinitionId, UnitRecord> _unitsById;
    private readonly Dictionary<DefinitionId, BuildingRecord> _buildingsById;
    private readonly Dictionary<DefinitionId, FactionRecord> _factionsById;
    private readonly HashSet<DefinitionId> _factionsWithHousing = [];

    public MatchDefinitions(
        MatchRulesRecord rules,
        BotTuningRecord botTuning,
        IReadOnlyList<GoodRecord> goods,
        IReadOnlyList<UnitRecord> units,
        IReadOnlyList<BuildingRecord> buildings,
        IReadOnlyList<FactoryRecipeRecord> recipes,
        IReadOnlyList<FactionRecord> factions,
        IReadOnlyList<MatchModeRecord> modes,
        IReadOnlyList<EnvironmentRecord> environments)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(botTuning);
        Rules = rules;
        BotTuning = botTuning;
        Goods = ValueList.Create<GoodRecord>([.. goods]);
        Units = ValueList.Create<UnitRecord>([.. units]);
        Buildings = ValueList.Create<BuildingRecord>([.. buildings]);
        Recipes = ValueList.Create<FactoryRecipeRecord>([.. recipes]);
        Factions = ValueList.Create<FactionRecord>([.. factions]);
        Modes = ValueList.Create<MatchModeRecord>([.. modes]);
        Environments = ValueList.Create<EnvironmentRecord>([.. environments]);

        _goodsById = IndexById(Goods, g => g.Id, "Good");
        _unitsById = IndexById(Units, r => r.Id, "Unit");
        _buildingsById = IndexById(Buildings, b => b.Id, "building");
        _recipesById = IndexById(Recipes, r => r.Id, "factory recipe");
        _recipesByFactory = GroupByFactory(Recipes);
        _factionsById = IndexById(Factions, f => f.Id, "Faction");
        _modesById = IndexById(Modes, m => m.Id, "Match mode");
        _environmentsById = IndexById(Environments, e => e.Id, "Environment");
        _abilitiesById = IndexAbilities(Units);
        Validate();
        FindBuildingsWithoutCrew();
    }

    public MatchRulesRecord Rules { get; }
    public BotTuningRecord BotTuning { get; }
    public ValueList<GoodRecord> Goods { get; }
    public ValueList<UnitRecord> Units { get; }
    public ValueList<BuildingRecord> Buildings { get; }
    public ValueList<FactoryRecipeRecord> Recipes { get; }

    /// <summary>The Factions a Side may play; never empty. The first is the default.</summary>
    public ValueList<FactionRecord> Factions { get; }

    public GoodRecord GetGood(DefinitionId id) => Get(_goodsById, id, "Good");

    public UnitRecord GetUnit(DefinitionId id) => Get(_unitsById, id, "Unit");

    public BuildingRecord GetBuilding(DefinitionId id) => Get(_buildingsById, id, "building");

    /// <summary>How far a kind of building shares what it holds (<see cref="SharingRecord"/>); 0 for one that doesn't.</summary>
    public float SharesWithin(DefinitionId building) => GetBuilding(building).Sharing?.Reach ?? 0f;

    public FactionRecord GetFaction(DefinitionId id) => Get(_factionsById, id, "Faction");

    /// <summary>True when <paramref name="id"/> names one of the match's Factions.</summary>
    public bool HasFaction(DefinitionId id) => _factionsById.ContainsKey(id);

    /// <summary>True when the HQ or a building of <paramref name="faction"/> provides Housing, so that Housing sets its Sides' Unit cap.</summary>
    public bool HasHousing(FactionRecord faction)
    {
        ArgumentNullException.ThrowIfNull(faction);
        return _factionsWithHousing.Contains(faction.Id);
    }

    /// <summary>True when <paramref name="id"/> names one of the match's Unit definitions.</summary>
    public bool HasUnit(DefinitionId id) => _unitsById.ContainsKey(id);

    /// <summary>True when <paramref name="id"/> names one of the match's Goods.</summary>
    public bool HasGood(DefinitionId id) => _goodsById.ContainsKey(id);

    /// <summary>True when <paramref name="id"/> names one of the match's building definitions.</summary>
    public bool HasBuilding(DefinitionId id) => _buildingsById.ContainsKey(id);

    /// <summary>True when an ability with <paramref name="limits"/> may be cast on such a building, whoever owns it.</summary>
    public bool Allows(AbilityTargetLimits limits, DefinitionId building, bool isSite) =>
        !(limits.HasFlag(AbilityTargetLimits.NoHqs) && GetBuilding(building).IsHq)
        && !(limits.HasFlag(AbilityTargetLimits.OnlySites) && !isSite)
        && !(limits.HasFlag(AbilityTargetLimits.OnlyFinished) && isSite)
        && !(limits.HasFlag(AbilityTargetLimits.OnlyGoodsFactories) && !GetBuilding(building).IsAutomaticFactory);

    /// <summary>
    /// The Goods a Side of <paramref name="faction"/> can hold or needs, in the match's Good order: what
    /// it opens with, gathers, makes, pays with, fires or Rearms with, from its HQ, the buildings it may
    /// place, the Units those produce and the ones it opens with. What only a Hero's combat abilities
    /// name doesn't count when <paramref name="isCombatOff"/>.
    /// </summary>
    public ValueList<DefinitionId> GoodsUsedBy(FactionRecord faction, bool isCombatOff = false)
    {
        ArgumentNullException.ThrowIfNull(faction);
        HashSet<DefinitionId> used = [];
        AddGoods(used, faction.OpeningGoods);
        AddGood(used, faction.Wreckage?.Good);
        AddGood(used, faction.Oaths?.Good);
        AddGood(used, faction.UnusedGoodsBecome);
        foreach (OpeningUnits opening in faction.OpeningUnits)
        {
            AddGood(used, GetUnit(opening.Unit).Weapon?.Magazine?.Good);
        }

        AddGoodsOfUsing(used, GetBuilding(faction.Hq), isCombatOff);
        foreach (DefinitionId id in faction.Buildings)
        {
            BuildingRecord building = GetBuilding(id);
            AddGoods(used, building.Cost);
            AddGoodsOfUsing(used, building, isCombatOff);
        }

        List<DefinitionId> ordered = [];
        foreach (GoodRecord good in Goods)
        {
            if (used.Contains(good.Id))
            {
                ordered.Add(good.Id);
            }
        }

        return [.. ordered];
    }

    /// <summary>Adds the Goods a Side deals in once it has <paramref name="building"/>, its own cost aside.</summary>
    private void AddGoodsOfUsing(HashSet<DefinitionId> used, BuildingRecord building, bool isCombatOff)
    {
        AddGood(used, building.StationGood);
        AddGood(used, building.KnowHow?.Catcher?.Good);
        AddGood(used, building.KnowHow?.Crop?.Good);
        AddGood(used, building.DeliveryGood);
        AddGood(used, building.RearmGood);
        AddGood(used, building.WeaponGood);
        foreach (FactoryRecipeRecord recipe in RecipesOf(building.Id))
        {
            AddGoods(used, recipe.Outputs);
            AddGoods(used, recipe.Inputs);
        }

        if (building.Arrivals is ArrivalRecord arrivals)
        {
            AddGood(used, GetUnit(arrivals.Unit).Weapon?.Magazine?.Good);
            AddGood(used, arrivals.Price?.Cost.Good);
        }

        AddGoodsOfHeroHome(used, building, isCombatOff);
        foreach (DefinitionId id in building.Produces)
        {
            UnitRecord unit = GetUnit(id);
            AddGoods(used, unit.BuildCost);
            AddGood(used, unit.Weapon?.Magazine?.Good);
        }

        foreach (RetrainRecord change in building.Retrains)
        {
            AddGoods(used, change.Cost);
            AddGoods(used, change.Refund);
            AddGood(used, GetUnit(change.To).Weapon?.Magazine?.Good);
        }
    }

    private static void AddGood(HashSet<DefinitionId> used, DefinitionId? good)
    {
        if (good is { } known)
        {
            used.Add(known);
        }
    }

    private static void AddGoods(HashSet<DefinitionId> used, GoodAmounts amounts)
    {
        foreach (GoodAmount amount in amounts)
        {
            if (amount.Amount > 0)
            {
                used.Add(amount.Good);
            }
        }
    }

    private static Dictionary<DefinitionId, T> IndexById<T>(ValueList<T> records, Func<T, DefinitionId> idOf, string kind)
    {
        Dictionary<DefinitionId, T> byId = new(records.Count);
        foreach (T record in records)
        {
            ArgumentNullException.ThrowIfNull(record);
            if (!byId.TryAdd(idOf(record), record))
            {
                throw new ArgumentException($"More than one {kind} \"{idOf(record)}\".");
            }
        }

        return byId;
    }

    private static T Get<T>(Dictionary<DefinitionId, T> byId, DefinitionId id, string kind)
    {
        return byId.TryGetValue(id, out T? record)
            ? record
            : throw new KeyNotFoundException($"No {kind} \"{id}\".");
    }

    private void Validate()
    {
        foreach (UnitRecord unit in Units)
        {
            RequireGoods(unit.BuildCost, $"Unit \"{unit.Id}\"");
            RequireAbilities(unit);
            ValidateHero(unit);
            ValidateHalfPlaces(unit);
            ValidateAura(unit);
            ValidateStealing(unit);
            ValidateKillsUser(unit);
            ValidateHomeGround(unit);
            ValidateBattery(unit);
            ValidateBlast(unit.Weapon?.Blast, $"Unit \"{unit.Id}\"");
        }

        foreach (BuildingRecord building in Buildings)
        {
            RequireGoods(building.Cost, $"building \"{building.Id}\"");
            if (building.StationGood is DefinitionId stationGood)
            {
                RequireGood(stationGood, $"building \"{building.Id}\"");
            }

            if (building.RearmGood is DefinitionId rearmGood)
            {
                RequireGood(rearmGood, $"building \"{building.Id}\"");
            }

            RequireWeaponGood(building.WeaponGood, building.WeaponDamage > 0 && building.Magazine <= 0, $"building \"{building.Id}\"");
            foreach (DefinitionId unit in building.Produces)
            {
                RequireUnit(unit, $"building \"{building.Id}\"");
            }

            ValidateRetrains(building);
            ValidateCrew(building);
            ValidateHousing(building);
            ValidateHeroHome(building);
            ValidateCrankAndDelivery(building);
            ValidateGathersAroundDeposits(building);
            ValidateSmoke(building);
            ValidateField(building);
            ValidatePower(building);
            ValidateWeather(building);
            building.Thorns?.RequireSane($"building \"{building.Id}\"");
            ValidateAirSupply(building);
            ValidateHearth(building);
            ValidateCharging(building);
            ValidateCare(building);
            ValidateWatchAndGate(building);
            ValidateStudy(building);
            ValidateCovers($"building \"{building.Id}\"", building.Covers);
            ValidatePlanting(building);
            ValidateArrivalPrice(building);
            ValidateBlast(building.WeaponBlast, $"building \"{building.Id}\"");
        }

        ValidateRecipes();
        ValidateKnowHow();
        ValidateHqFootprints();
        ValidateGoodCovers();
        ValidateFactions();
        ValidateMarket();
        ValidateModes();
        ValidateEnvironments();
    }

    private void ValidateRetrains(BuildingRecord building)
    {
        string owner = $"building \"{building.Id}\"";
        if (building.Retrains.Count > 0 && building.Places <= 0)
        {
            throw new ArgumentException($"{owner} Retrains Units but has no place for one.");
        }

        HashSet<(DefinitionId From, DefinitionId To)> offered = [];
        foreach (RetrainRecord change in building.Retrains)
        {
            RequireUnit(change.From, owner);
            RequireUnit(change.To, owner);
            RequireGoods(change.Cost, owner);
            RequireGoods(change.Refund, owner);
            if (change.From == change.To || !offered.Add((change.From, change.To)))
            {
                throw new ArgumentException($"{owner} lists the change from \"{change.From}\" to \"{change.To}\", which is no change or listed already.");
            }
        }
    }

    private void ValidateCrew(BuildingRecord building)
    {
        if (building.Crew is not CrewRecord crew)
        {
            return;
        }

        string owner = $"building \"{building.Id}\"";
        if (building.Places <= 0 || crew.Members.Count == 0)
        {
            throw new ArgumentException($"{owner} takes a crew but has no place for one, or nobody who can join.");
        }

        if (building.Retrains.Count > 0)
        {
            throw new ArgumentException($"{owner} both Retrains Units and takes a crew, which would share its places.");
        }

        if (building is { IsAutomaticFactory: false, WeaponDamage: <= 0, ForecastSeconds: <= 0, Care: null, Watch: null, Gate: null, IsCamp: false, IsForLearning: false } && building.KnowHow?.Sounder == null)
        {
            throw new ArgumentException($"{owner} takes a crew but has no cycle or weapon, and no forecast, bed, watch, gate, Glade, study or ground to listen to, that needs one.");
        }

        HashSet<DefinitionId> members = [];
        foreach (CrewMemberRecord member in crew.Members)
        {
            RequireUnit(member.Unit, owner);
            if (!(member.Speed > 0f) || !members.Add(member.Unit))
            {
                throw new ArgumentException($"{owner} lists crew \"{member.Unit}\" twice, or without a speed.");
            }
        }

        if (!(crew.EmptySpeed >= 0f))
        {
            throw new ArgumentException($"{owner} has a negative speed without a crew.");
        }
    }

    /// <summary>The Map generator reserves HQ ground before it knows which Factions play, so every HQ must cover the same cells.</summary>
    private void ValidateHqFootprints()
    {
        BuildingRecord? first = null;
        foreach (BuildingRecord building in Buildings)
        {
            if (!building.IsHq)
            {
                continue;
            }

            first ??= building;
            if (building.WidthCells != first.WidthCells || building.DepthCells != first.DepthCells)
            {
                throw new ArgumentException($"HQs \"{first.Id}\" and \"{building.Id}\" have different footprints.");
            }
        }
    }

    private void ValidateFactions()
    {
        if (Factions.Count == 0)
        {
            throw new ArgumentException("The match has no Faction to play.");
        }

        foreach (FactionRecord faction in Factions)
        {
            string owner = $"Faction \"{faction.Id}\"";
            RequireBuilding(faction.Hq, owner);
            if (!GetBuilding(faction.Hq).IsHq)
            {
                throw new ArgumentException($"{owner} starts with \"{faction.Hq}\", which is not an HQ.");
            }

            foreach (DefinitionId building in faction.Buildings)
            {
                RequireBuilding(building, owner);
            }

            foreach (OpeningUnits opening in faction.OpeningUnits)
            {
                RequireUnit(opening.Unit, owner);
            }

            RequireGoods(faction.OpeningGoods, owner);
            ValidateHousing(faction);
            ValidateRoads(faction, owner);
            ValidatePower(faction, owner);
            ValidateBatteries(faction, owner);
            ValidateWreckage(faction);
            ValidateOaths(faction);
            ValidateStealing(faction);
            ValidateHoard(faction);
            ValidateNeighbours(faction);
            ValidateBotPlan(faction.BotPlan, $"the Bot plan of {owner}");
        }
    }

    private void ValidateHousing(BuildingRecord building)
    {
        if (building.Housing < 0)
        {
            throw new ArgumentException($"building \"{building.Id}\" has negative Housing.");
        }

        if (building.Arrivals is ArrivalRecord arrivals)
        {
            RequireUnit(arrivals.Unit, $"building \"{building.Id}\"");
            if (!(arrivals.Seconds > 0f))
            {
                throw new ArgumentException($"building \"{building.Id}\" brings a Unit every {arrivals.Seconds} seconds.");
            }
        }
    }

    /// <summary>Finds out whether <paramref name="faction"/> has Housing. If so its HQ must house and bring Units, so that a Side without any recovers.</summary>
    private void ValidateHousing(FactionRecord faction)
    {
        BuildingRecord hq = GetBuilding(faction.Hq);
        bool hasHousing = hq.Housing > 0;
        foreach (DefinitionId building in faction.Buildings)
        {
            hasHousing |= GetBuilding(building).Housing > 0;
        }

        if (!hasHousing)
        {
            return;
        }

        if (hq.Housing == 0 || hq.Arrivals == null)
        {
            throw new ArgumentException($"Faction \"{faction.Id}\" has Housing, but its HQ \"{hq.Id}\" does not both provide it and bring Units.");
        }

        _factionsWithHousing.Add(faction.Id);
    }

    /// <summary>The plan may name a building its Faction can't place, which the Bot skips, but not one the match lacks.</summary>
    private void ValidateBotPlan(BotPlanRecord plan, string owner)
    {
        foreach (DefinitionId building in plan.Opening)
        {
            RequireBuilding(building, owner);
        }

        foreach (BotExpansionRecord expansion in plan.Expansions)
        {
            RequireBuilding(expansion.Building, owner);
            RequireGoods(expansion.MinStockpile, owner);
        }

        foreach (DefinitionId good in plan.StaffFirst)
        {
            RequireGood(good, owner);
        }

        foreach (BotScarceGoodRecord scarce in plan.ScarceGoods)
        {
            RequireGood(scarce.Good, owner);
            if (scarce.ComparedTo is DefinitionId comparedTo)
            {
                RequireGood(comparedTo, owner);
            }
        }
    }

    private void RequireBuilding(DefinitionId building, string owner)
    {
        if (!HasBuilding(building))
        {
            throw new ArgumentException($"{owner} names unknown building \"{building}\".");
        }
    }

    private void RequireUnit(DefinitionId unit, string owner)
    {
        if (!HasUnit(unit))
        {
            throw new ArgumentException($"{owner} names unknown Unit \"{unit}\".");
        }
    }

    private void RequireGoods(GoodAmounts amounts, string owner)
    {
        foreach (GoodAmount amount in amounts)
        {
            RequireGood(amount.Good, owner);
        }
    }

    private void RequireAbilities(UnitRecord unit)
    {
        string owner = $"Unit \"{unit.Id}\"";
        if (unit.Gathering is GatheringRecord gathering)
        {
            if (gathering.Goods.Count == 0)
            {
                throw new ArgumentException($"{owner} gathers but names no Good it gathers.");
            }

            foreach (DefinitionId good in gathering.Goods)
            {
                RequireGood(good, owner);
            }
        }

        if (unit.Weapon?.Magazine is MagazineRecord magazine)
        {
            RequireGood(magazine.Good, owner);
        }

        if (unit.Weapon is { Charge: ChargeRecord charge } weapon)
        {
            if (!weapon.PicksTargets)
            {
                throw new ArgumentException($"{owner} has an engage range but picks no targets.");
            }

            if (charge.EngageRange <= weapon.Range || charge.Leash <= 0f)
            {
                throw new ArgumentException($"{owner} needs an engage range longer than its weapon range, and a leash.");
            }
        }
    }

    private void RequireWeaponGood(DefinitionId? weaponGood, bool firesGoods, string owner)
    {
        if (weaponGood is DefinitionId good)
        {
            RequireGood(good, owner);
        }
        else if (firesGoods)
        {
            throw new ArgumentException($"{owner} has a weapon but names no Good it fires.");
        }
    }

    private void RequireGood(DefinitionId good, string owner)
    {
        if (!_goodsById.ContainsKey(good))
        {
            throw new ArgumentException($"{owner} names unknown Good \"{good}\".");
        }
    }
}
