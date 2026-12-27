using System.Linq;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Glades.Ruins;
using NexusClash.Simulation.MapGeneration;

namespace NexusClash.Simulation.Definitions;

/// <summary>The Side may tie two buildings that make things together with one crew, which works wherever there are Goods to work on (Match.SharedCrews.cs).</summary>
/// <param name="ReachCells">How far apart the two may stand, edge to edge, in cells.</param>
/// <param name="WaitSeconds">How long the crew has nothing to do before it walks over.</param>
public sealed record ShareCrews(int ReachCells, int WaitSeconds) : CardEffect
{
    internal override void RequireSane(string owner, CardTargetKind target) => Require(target == CardTargetKind.OwnSide && ReachCells > 0 && WaitSeconds > 0, owner);
}

/// <summary>
/// The Side may build or make each of <paramref name="Content"/>: buildings, Units, recipes, kinds of road and ways to improve a building, as a Tier names them (<see cref="TierRecord.Opens"/>).
/// Where the mode has research nobody may without it, whatever the Tiers say (<see cref="BuildRights"/>).
/// </summary>
public sealed record OpenContent(ValueList<DefinitionId> Content) : CardEffect
{
    /// <summary>Of use to a Faction that can place one of them, or that has the building where it is made, on a Map with a place for it. A match without any of them names none.</summary>
    internal override bool IsOfUse(MatchFacts match) => match.Factions.Any(faction => Content.Any(id => IsFor(faction, id, match)));

    internal override void RequireSane(string owner, CardTargetKind target) => Require(target == CardTargetKind.OwnSide, owner);

    private static bool IsFor(FactionRecord faction, DefinitionId id, MatchFacts match) =>
        match.Definitions.HasBuilding(id) ? faction.CanPlace(id) && HasPlaceFor(match.Definitions.GetBuilding(id), match)
        : match.Definitions.TryGetRecipe(id, out FactoryRecipeRecord? recipe) ? faction.CanPlace(recipe.Factory)
        : !match.Definitions.HasUnit(id) || match.Definitions.Buildings.Any(building => (faction.CanPlace(building.Id) || faction.Hq == building.Id)
            && (building.Produces.Contains(id) || building.Retrains.Any(change => change.To == id)));

    private static bool HasPlaceFor(BuildingRecord building, MatchFacts match) =>
        (building.KnowHow?.RockCharge is not RockChargeRecord charge || Rocks.HasAny(charge, match.Map)) && (building.KnowHow?.Link?.Foot == null || HoistSites.HasAny(match.Map?.Terrain))
        && (building.Ruin is not Rebuilt || match.HasGlades);
}

/// <summary>The Side's Workers take a load along on any walk that leads them past it (Match.CarryAlong.cs). Heavy Goods stay (<see cref="GoodRecord.IsHeavy"/>).</summary>
/// <param name="Load">How much one takes at most.</param>
/// <param name="DetourMetres">How much longer its way may get.</param>
public sealed record CarryAlong(int Load, float DetourMetres) : CardEffect
{
    internal override void RequireSane(string owner, CardTargetKind target) => Require(target == CardTargetKind.OwnSide && Load > 0 && DetourMetres > 0f, owner);
}

/// <summary>
/// Once the Side has <paramref name="Copies"/> finished buildings of a type, more of it cost only plain materials and come as a kit. From the first of those on, a fault in one of the type is a
/// fault in all of it (Match.Patterns.cs).
/// </summary>
/// <param name="Materials">What copies are paid in (<see cref="Buildings.BuildBill"/>).</param>
/// <param name="KitBuilders">As how many builders one alone counts at a kit.</param>
/// <param name="FaultPerMille">Below how much of its HP a building has a fault, in thousandths.</param>
public sealed record StandardPatterns(ValueList<DefinitionId> Materials, int Copies, int KitBuilders, int FaultPerMille) : CardEffect
{
    internal override void RequireSane(string owner, CardTargetKind target) =>
        Require(target == CardTargetKind.OwnSide && Materials.Count > 0 && Copies > 0 && KitBuilders > 0 && FaultPerMille is > 0 and < 1000, owner);
}

/// <summary>The Side may name one workshop of each type the Master's (Match.Masters.cs).</summary>
/// <param name="SpeedPerMille">How fast it works from then on, in thousandths.</param>
/// <param name="Times">How many pieces a master makes of what others make one of.</param>
/// <param name="LearnSeconds">How long somebody works there until they are the master.</param>
/// <param name="AwaySeconds">For how long others can work there without the master before the skill is gone.</param>
public sealed record MasterWorks(int SpeedPerMille, int Times, int LearnSeconds, int AwaySeconds) : CardEffect
{
    internal override void RequireSane(string owner, CardTargetKind target) =>
        Require(target == CardTargetKind.OwnSide && SpeedPerMille > 0 && Times > 1 && LearnSeconds >= 0 && AwaySeconds > 0, owner);
}

/// <summary>No more than <paramref name="Most"/> Carts of the Side may be on the road at once: the others wait in their yards.</summary>
public sealed record LimitCarts(int Most) : CardEffect
{
    internal override void RequireSane(string owner, CardTargetKind target) => Require(target == CardTargetKind.OwnSide && Most > 0, owner);
}

/// <summary>Once in each Weather cycle the Side may have everybody who carries, pulls or has nothing to do serve one building alone (Match.Rush.cs).</summary>
/// <param name="Seconds">For how long.</param>
/// <param name="CycleSeconds">How long a cycle counts where there is no Weather.</param>
public sealed record RushOrders(int Seconds, int CycleSeconds) : CardEffect
{
    internal override void RequireSane(string owner, CardTargetKind target) => Require(target == CardTargetKind.OwnSide && Seconds > 0 && CycleSeconds >= Seconds, owner);
}
