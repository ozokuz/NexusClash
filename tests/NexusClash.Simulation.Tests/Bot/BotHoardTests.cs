using System;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Bot;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Runner;
using NexusClash.Simulation.Tests.Shared;

namespace NexusClash.Simulation.Tests.Bot;

/// <summary>The Bot of a Faction whose unspent Goods strengthen it, on a staged base of the shipped Cinderhoard.</summary>
public sealed class BotHoardTests
{
    private static readonly Vector3 _hq = new(-30f, 0f, 0f);
    private static readonly HoardRecord _rule = ShippedDefinitions.Create().GetFaction(ShippedCinderhoard.Id).Hoard!;
    private static readonly BotTuningRecord _tuning = ShippedDefinitions.Create().BotTuning;
    private static readonly int _wanted = _tuning.HoardAttackLevel * _rule.WeightPerLevel;

    /// <summary>As many fighters as fill the Reserve and a wave.</summary>
    private static readonly int _enough = _tuning.ReserveCount + _tuning.AttackLaunchCount;

    [Fact]
    public void ItAttacksOnceItsHoardIsHighEnough()
    {
        Stage stage = Staged(Hoard(_wanted - 1), workers: 0, _enough);
        stage.Run(_tuning.HoardMaxWaitSeconds / 2f);
        Assert.Equal(0, stage.Bot.LaunchCount);

        TestMatches.SetGoods(stage.Match, SideId.Cyan, Hoard(_wanted));
        stage.Run(1f);
        Assert.Equal(1, stage.Bot.LaunchCount);
    }

    [Fact]
    public void ItAttacksAnywayWhenItsHoardWillNotGrow()
    {
        Stage stage = Staged([], workers: 0, _enough);

        stage.Run(_tuning.HoardMaxWaitSeconds + 2f);

        Assert.Equal(1, stage.Bot.LaunchCount);
    }

    [Theory]
    [InlineData(0, false, false)]
    [InlineData(-1, false, true)] // One fighter short.
    [InlineData(0, true, true)] // An enemy at its HQ.
    public void WithFightersEnoughItSpendsOnlyWhatItsHoardCanSpareUnlessItIsRaided(int extraFighters, bool isRaided, bool spends)
    {
        Stage stage = Staged(Hoard(_wanted), workers: 10, _enough + extraFighters);
        if (isRaided)
        {
            stage.Match.SpawnUnit(SideId.Orange, ShippedCinderhoard.Spearling, _hq + new Vector3(-6f, 0f, -6f));
        }

        bool bought = false;
        stage.Run(8f, () => bought |= stage.Match.Units.Any(unit => unit.Side == SideId.Cyan && unit.Retraining != null) || stage.Match.UnitsInside.Any(unit => unit.Retraining != null));

        Assert.Equal(spends, bought);
    }

    /// <summary>The fighters would use up the Metal its Hero building takes.</summary>
    [Fact]
    public void WithMoreThanAFullHoardItKeepsFewerWorkersAndMoreFightersOnceItsHeroBuildingStands()
    {
        int full = _rule.MaxLevel * _rule.WeightPerLevel;

        Assert.True(FightersFrom(full * 3, hasHeroBuilding: true) > FightersFrom(full, hasHeroBuilding: true));
        Assert.Equal(FightersFrom(full, hasHeroBuilding: false), FightersFrom(full * 3, hasHeroBuilding: false));

        static int FightersFrom(int weight, bool hasHeroBuilding)
        {
            // Without Crystal it can't build one itself.
            Stage stage = Staged(ShippedGoods.Of(wood: weight - 90, metal: 30), workers: 8, spearlings: 0);
            if (hasHeroBuilding)
            {
                stage.Match.AddBuilding(SideId.Cyan, new DefinitionId("volcano_nest"), _hq + new Vector3(20f, 0f, 16f));
            }

            stage.Run(30f);
            return stage.Match.Units.Count(unit => unit.Side == SideId.Cyan && unit.Definition != ShippedCinderhoard.Worker);
        }
    }

    [Fact]
    public void WhileItSavesForItsHeroItStillAddsTheFactoryOfTheMetalItLacks()
    {
        Stage stage = Staged(ShippedGoods.Of(wood: 200, ore: 200, crystal: 20), workers: 2, spearlings: 0);

        stage.Run(1f);

        Assert.Equal(2, stage.Match.Buildings.Count(building => building.Side == SideId.Cyan && building.Definition == ShippedCinderhoard.MeltingPit));
        Assert.DoesNotContain(stage.Match.Buildings, building => stage.Match.Definitions.GetBuilding(building.Definition).HeroHome != null);
    }

    /// <summary>A Stockpile of <paramref name="weight"/> that pays for any fighter.</summary>
    private static GoodAmounts Hoard(int weight) => ShippedGoods.Of(wood: weight - 60, metal: 10, crystal: 10);

    /// <summary>A Cinderhoard base with its opening done in the west, and a bare enemy HQ in the east.</summary>
    private static Stage Staged(GoodAmounts goods, int workers, int spearlings)
    {
        MatchStartSettings settings = new(MatchFormat.OneVsOne, 7) { FogOfWar = false, MapSize = new Vector2(80f, 64f), Factions = [ShippedCinderhoard.Id, ShippedCinderhoard.Id] };
        Match match = new(settings, ShippedDefinitions.For(ShippedCinderhoard.Id), TestMaps.FlatPathfinder(80, 64));
        match.AddBuilding(SideId.Cyan, ShippedCinderhoard.Hq, _hq);
        match.AddBuilding(SideId.Orange, ShippedCinderhoard.Hq, -_hq);
        match.AddBuilding(SideId.Cyan, ShippedCinderhoard.DrillCave, _hq + new Vector3(10f, 0f, 9f));
        match.AddBuilding(SideId.Cyan, ShippedCinderhoard.MeltingPit, _hq + new Vector3(4f, 0f, 14f));
        match.AddBuilding(SideId.Cyan, ShippedCinderhoard.EmberShrine, _hq + new Vector3(10f, 0f, -9f));
        for (int i = 0; i < 4; i++)
        {
            match.AddBuilding(SideId.Cyan, ShippedCinderhoard.WarrenHole, _hq + new Vector3(-7f, 0f, -12f + (i * 7f)));
        }

        for (int i = 0; i < workers + spearlings; i++)
        {
            match.SpawnUnit(SideId.Cyan, i < workers ? ShippedCinderhoard.Worker : ShippedCinderhoard.Spearling, _hq + new Vector3(4f + (i % 4), 0f, -3f + (i / 4)));
        }

        TestMatches.SetGoods(match, SideId.Cyan, goods);
        TestMatches.SetGoods(match, SideId.Orange, []);
        MatchBot bot = new(SideId.Cyan);
        return new Stage(match, bot, new MatchRunner(match, [bot], record: false));
    }

    private sealed record Stage(Match Match, MatchBot Bot, MatchRunner Runner)
    {
        public void Run(float seconds, Action? eachTick = null)
        {
            for (int tick = 0; tick < seconds * TickRate.TicksPerSecond; tick++)
            {
                Runner.Step();
                eachTick?.Invoke();
            }
        }
    }
}
