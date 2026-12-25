using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;
using Xunit;

namespace NexusClash.Simulation.Tests.Shared;

/// <summary>Stages Heroes by the shipped definitions, on flat ground where each Side has its HQ in a far corner.</summary>
internal static class TestHeroes
{
    public static readonly DefinitionId Clankers = new("clankers");

    /// <summary>The Worker of a Side that plays the Clankers.</summary>
    public static readonly DefinitionId OrangeWorker = new("worker");

    /// <summary>A 1v1 on 64 m of flat ground: Cyan plays <paramref name="faction"/>, Orange <paramref name="enemy"/> (the Clankers by default).</summary>
    public static Match Match(DefinitionId faction, DefinitionId? enemy = null, bool fogOfWar = false, MatchDefinitions? definitions = null)
    {
        MatchStartSettings settings = new(MatchFormat.OneVsOne, 7)
        {
            FogOfWar = fogOfWar,
            MapSize = new Vector2(64f, 64f),
            Factions = [faction, enemy ?? Clankers],
        };
        Match match = new(settings, TestDamage.WithAttackers(definitions ?? ShippedDefinitions.Create()), TestMaps.FlatPathfinder(64, 64));
        match.AddBuilding(SideId.Cyan, match.FactionOf(SideId.Cyan).Hq, new Vector3(-28f, 0f, -28f));
        match.AddBuilding(SideId.Orange, match.FactionOf(SideId.Orange).Hq, new Vector3(28f, 0f, 28f));
        return match;
    }

    /// <summary>The Side's live Hero, inside its building too; null when it has none.</summary>
    public static UnitState? HeroOf(Match match, SideId side = SideId.Cyan) =>
        match.Units.Concat(match.UnitsInside).SingleOrDefault(unit => unit.Side == side && unit.IsAlive && unit.Hero != null);

    /// <summary>True for a Hero, and for what one is on foot, which has no Hero part of its own.</summary>
    public static bool IsHeroBody(MatchDefinitions definitions, UnitRecord unit) =>
        unit.Hero != null || definitions.Units.Any(hero => hero.Hero?.EffectOf<LeaveBody>()?.OnFoot == unit.Id);

    /// <summary>Casts the ability in <paramref name="slot"/> of <paramref name="hero"/>.</summary>
    public static OrderOutcome Cast(Match match, EntityId hero, AbilitySlot slot, Vector3 point = default, EntityId target = default)
    {
        SideId side = match.GetUnit(hero).Side;
        return TestMatches.Order(match, side, MatchOrder.CastAbility(side, hero, slot, point, target));
    }

    /// <summary>Casts the ability in <paramref name="slot"/> and requires it to go off.</summary>
    public static void MustCast(Match match, EntityId hero, AbilitySlot slot, Vector3 point = default, EntityId target = default)
    {
        OrderOutcome outcome = Cast(match, hero, slot, point, target);
        Assert.True(outcome.Succeeded, $"{slot} was refused: {outcome.Rejection}.");
    }

    public static void RunSeconds(Match match, float seconds) => TestMatches.RunTicks(match, (int)System.MathF.Round(seconds * TickRate.TicksPerSecond));

    /// <summary>How long a new Worker of the Side trains to be a Guard in its <paramref name="barracks"/>.</summary>
    public static float TrainingSeconds(Match match, EntityId barracks)
    {
        SideId side = match.GetBuilding(barracks).Side;
        EntityId worker = match.SpawnUnit(side, ShippedElarans.Worker, match.GetBuilding(barracks).Position + new Vector3(0f, 0f, 3f));
        Assert.True(TestMatches.Order(match, side, MatchOrder.Retrain(side, [worker], barracks, ShippedElarans.Guard)).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => match.UnitsInside.Count > 0, 5f));
        long start = match.Tick;
        Assert.True(TestMatches.RunUntil(match, () => match.UnitsInside.Count == 0, 20f));
        return (match.Tick - start) * TickRate.TickSeconds;
    }

    /// <summary>Kills <paramref name="unit"/> through its owner's debug order.</summary>
    public static void Kill(Match match, EntityId unit, SideId side = SideId.Cyan) =>
        Assert.True(TestMatches.Order(match, side, MatchOrder.DebugDestroy(side, unit)).Succeeded);
}
