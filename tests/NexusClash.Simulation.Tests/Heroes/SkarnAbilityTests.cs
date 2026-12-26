using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Factions;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using Xunit;

namespace NexusClash.Simulation.Tests.Heroes;

/// <summary>What Skarn One-Drum does, on the definitions the game ships.</summary>
public sealed class SkarnAbilityTests
{
    private const AbilitySlot WarBeat = AbilitySlot.FirstCombat;
    private const AbilitySlot BreakTheBeat = AbilitySlot.SecondCombat;
    private const AbilitySlot SoundTheMoot = AbilitySlot.Support;

    private static readonly Rhythm _rhythm = ShippedDefinitions.Effect<Rhythm>(ShippedHeroes.Skarn);
    private static readonly DrumBeat _drumBeat = ShippedDefinitions.Effect<DrumBeat>(ShippedHeroes.Skarn);
    private static readonly AffectUnits _break = ShippedDefinitions.Effect<AffectUnits>(ShippedHeroes.Skarn);
    private static readonly float _silence = _break.Conditions.Single(condition => condition.Kind == UnitConditionKind.Silenced).Seconds;
    private static readonly float _mootFactor = ShippedDefinitions.Effect<CallCombatUnits>(ShippedHeroes.Skarn).MoveFactor;
    private static readonly float _drumCooldown = ShippedDefinitions.Ability(ShippedHeroes.Skarn, WarBeat).CooldownSeconds;

    /// <summary>A speed factor that is <paramref name="bonus"/> stronger.</summary>
    private static float Stronger(float factor, float bonus) => 1f + ((factor - 1f) * (1f + bonus));

    private static Match WithSkarn(out UnitState skarn)
    {
        Match match = GorrakaiStage.OnFlatGround();
        skarn = match.GetUnit(GorrakaiStage.Unit(match, ShippedHeroes.Skarn, 0f));
        return match;
    }

    // --- Rhythm -------------------------------------------------------------------------------

    [Fact]
    public void RhythmMakesEachDifferentCastStrongerUpToItsMost()
    {
        Match match = WithSkarn(out UnitState skarn);
        UnitState friend = match.GetUnit(GorrakaiStage.Unit(match, ShippedGorrakai.Cleaver, -3f));
        TestHeroes.MustCast(match, skarn.Id, WarBeat);
        GorrakaiStage.Seconds(match, 1f);
        Assert.Equal(_drumBeat.AttackFactor, friend.Conditions.AttackFactor, 0.001f);

        EntityId enemy = GorrakaiStage.Unit(match, ShippedGorrakai.Drummer, 3f, side: SideId.Orange);
        (float pushed, float silent) = BreakBeat(match, skarn, enemy);
        Assert.Equal(_break.PushMetres * (1f + _rhythm.StepBonus), pushed, 0.1f);
        Assert.Equal(_silence * (1f + _rhythm.StepBonus), silent, 0.1f);

        TestHeroes.MustCast(match, skarn.Id, SoundTheMoot);
        Assert.Equal(Stronger(_mootFactor, _rhythm.StepBonus * 2f), friend.Conditions.MoveFactor, 0.001f);
        TestHeroes.MustCast(match, skarn.Id, WarBeat); // Off, which is no cast.
        GorrakaiStage.Seconds(match, _drumCooldown + 0.1f);
        TestHeroes.MustCast(match, skarn.Id, WarBeat);
        GorrakaiStage.Seconds(match, 0.2f);
        Assert.Equal(Stronger(_drumBeat.AttackFactor, _rhythm.MaxBonus), friend.Conditions.AttackFactor, 0.001f);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RhythmStartsAgainAfterARepeatOrAWait(bool repeats)
    {
        Match match = WithSkarn(out UnitState skarn);
        UnitState friend = match.GetUnit(GorrakaiStage.Unit(match, ShippedGorrakai.Cleaver, -3f));
        TestHeroes.MustCast(match, skarn.Id, repeats ? WarBeat : SoundTheMoot);
        if (repeats)
        {
            TestHeroes.MustCast(match, skarn.Id, WarBeat);
        }

        GorrakaiStage.Seconds(match, (repeats ? _drumCooldown : _rhythm.WindowSeconds) + 0.1f);
        TestHeroes.MustCast(match, skarn.Id, WarBeat);
        GorrakaiStage.Seconds(match, 0.2f);

        Assert.Equal(_drumBeat.AttackFactor, friend.Conditions.AttackFactor, 0.001f);
    }

    [Fact]
    public void ARefusedCastDoesNotCountForRhythm()
    {
        Match match = WithSkarn(out UnitState skarn);
        Assert.Equal(OrderRejection.NothingToAffect, TestHeroes.Cast(match, skarn.Id, BreakTheBeat).Rejection);

        Assert.Null(skarn.Hero!.RhythmSlot);
    }

    // --- War Beat -----------------------------------------------------------------------------

    [Fact]
    public void WarBeatMakesOrcsNearHimStrikeFasterWhileHeCannotAttackButCanWalk()
    {
        Match match = WithSkarn(out UnitState skarn);
        EntityId near = GorrakaiStage.Unit(match, ShippedGorrakai.Cleaver, 6f);
        EntityId far = GorrakaiStage.Unit(match, ShippedGorrakai.Cleaver, 16f);
        EntityId his = GorrakaiStage.Building(match, ShippedGorrakai.Forge, 0f, 4f, SideId.Orange);
        EntityId nearHall = GorrakaiStage.Building(match, ShippedGorrakai.Forge, 6f, 4f, SideId.Orange);
        EntityId farHall = GorrakaiStage.Building(match, ShippedGorrakai.Forge, 16f, 4f, SideId.Orange);
        Assert.True(TestOrders.For(match, MatchOrderKind.Attack, [skarn.Id], his).Succeeded);
        TestOrders.For(match, MatchOrderKind.Attack, [near], nearHall);
        TestOrders.For(match, MatchOrderKind.Attack, [far], farHall);
        TestHeroes.MustCast(match, skarn.Id, WarBeat);

        Assert.Equal(OrderRejection.Drumming, TestOrders.For(match, MatchOrderKind.Attack, [skarn.Id], his).Rejection);
        Assert.Equal(OrderRejection.Drumming, TestOrders.Queue(match, MatchOrderKind.Attack, [skarn.Id], his).Rejection);
        List<EntityDamaged> hits = [.. GorrakaiStage.Events(match, 14f).OfType<EntityDamaged>()];
        int quick = hits.Count(hit => hit.Source == near);
        int usual = hits.Count(hit => hit.Source == far);
        Assert.Equal(_drumBeat.AttackFactor, quick / (float)usual, 0.15f);
        Assert.DoesNotContain(hits, hit => hit.Source == skarn.Id);

        // An Attack-move is a walk past the enemy.
        Assert.True(TestOrders.Move(match, [skarn.Id], new Vector3(-10f, 0f, 0f), MatchOrderKind.AttackMove).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => skarn.Position.X < -9f, 6f));
    }

    [Fact]
    public void WarBeatIsReadyAWhileAfterItEndsAndMeanwhileHeFightsAgain()
    {
        Match match = WithSkarn(out UnitState skarn);
        EntityId enemy = GorrakaiStage.Building(match, ShippedGorrakai.Forge, 0f, 4f, SideId.Orange);
        TestHeroes.MustCast(match, skarn.Id, WarBeat);
        GorrakaiStage.Seconds(match, 3f);
        TestHeroes.MustCast(match, skarn.Id, WarBeat);

        Assert.Equal(OrderRejection.AbilityNotReady, TestHeroes.Cast(match, skarn.Id, WarBeat).Rejection);
        Assert.True(TestOrders.For(match, MatchOrderKind.Attack, [skarn.Id], enemy).Succeeded);
        Assert.Contains(GorrakaiStage.Events(match, 3f).OfType<EntityDamaged>(), hit => hit.Source == skarn.Id);
        GorrakaiStage.Seconds(match, _drumCooldown - 3f);
        TestHeroes.MustCast(match, skarn.Id, WarBeat);
    }

    [Fact]
    public void WarBeatEndsWhenHeGoesInside()
    {
        Match match = WithSkarn(out UnitState skarn);
        EntityId drum = GorrakaiStage.Building(match, ShippedHeroes.GreatDrum, 0f, 5f);
        UnitState friend = match.GetUnit(GorrakaiStage.Unit(match, ShippedGorrakai.Cleaver, -3f));
        TestDamage.Deal(match, skarn.Id, 100);
        TestHeroes.MustCast(match, skarn.Id, WarBeat);
        Assert.True(TestOrders.For(match, MatchOrderKind.Crew, [skarn.Id], drum).Succeeded);

        GorrakaiStage.SecondsUntil(match, () => match.UnitsInside.Count > 0, 4f);
        GorrakaiStage.Seconds(match, 0.2f);

        Assert.False(skarn.Hero!.IsDrumming);
        Assert.InRange(skarn.Hero.CooldownOf(WarBeat), _drumCooldown - 1f, _drumCooldown);
        Assert.Equal(1f, friend.Conditions.AttackFactor);
    }

    // --- Break the Beat -----------------------------------------------------------------------

    [Fact]
    public void BreakTheBeatPushesAndSilencesOnlyEnemiesAroundHim()
    {
        Match match = WithSkarn(out UnitState skarn);
        EntityId rival = GorrakaiStage.Unit(match, ShippedHeroes.Ursha, 3f, side: SideId.Orange);
        EntityId far = GorrakaiStage.Unit(match, ShippedGorrakai.Drummer, 0f, 7f, SideId.Orange);
        EntityId friend = GorrakaiStage.Unit(match, ShippedGorrakai.Drummer, -3f);

        (float pushed, float silent) = BreakBeat(match, skarn, rival, () =>
            Assert.Equal(OrderRejection.Silenced, TestHeroes.Cast(match, rival, AbilitySlot.SecondCombat).Rejection));

        Assert.Equal(_break.PushMetres, pushed, 0.1f);
        Assert.Equal(_silence, silent, 0.1f);
        Assert.InRange(Vector3.Distance(match.GetUnit(far).Position, new Vector3(0f, 0f, 7f)), 0f, 0.1f);
        Assert.InRange(Vector3.Distance(match.GetUnit(friend).Position, new Vector3(-3f, 0f, 0f)), 0f, 0.1f);
        Assert.False(match.GetUnit(friend).Conditions.IsSilenced);
    }

    /// <summary>Casts Break the Beat, and says how far <paramref name="enemy"/> was pushed and how long it stayed silent.</summary>
    private static (float Metres, float Seconds) BreakBeat(Match match, UnitState skarn, EntityId enemy, System.Action? meanwhile = null)
    {
        UnitState pushed = match.GetUnit(enemy);
        Vector3 from = pushed.Position;
        long start = match.Tick;
        TestHeroes.MustCast(match, skarn.Id, BreakTheBeat);
        meanwhile?.Invoke();
        Assert.True(TestMatches.RunUntil(match, () => pushed.Forced.Kind == default, 2f));
        float metres = Vector3.Distance(pushed.Position, from);
        Assert.True(TestMatches.RunUntil(match, () => !pushed.Conditions.IsSilenced, 6f));
        return (metres, (match.Tick - start) / (float)TickRate.TicksPerSecond);
    }

    // --- Work Song ----------------------------------------------------------------------------

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void WorkSongMakesWorkersNearHimGatherAndBuildFaster(bool builds)
    {
        float alone = SecondsOfWork(builds, skarnAt: 20f);
        float sung = SecondsOfWork(builds, skarnAt: 5f);

        Assert.Equal(ShippedDefinitions.Effect<WorkerSpeedAura>(ShippedHeroes.Skarn).Factor, alone / sung, 0.03f);
    }

    private static float SecondsOfWork(bool builds, float skarnAt)
    {
        Match match = GorrakaiStage.OnFlatGround();
        GorrakaiStage.Unit(match, ShippedHeroes.Skarn, 0f, skarnAt);
        UnitState worker = match.GetUnit(GorrakaiStage.Unit(match, ShippedGorrakai.Worker, 0f));
        if (builds)
        {
            TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(wood: 200, ore: 200));
            Assert.True(TestMatches.Place(match, SideId.Cyan, ShippedGorrakai.HideTent, new Vector3(-3f, 0f, 0f)).Succeeded);
            BuildingState site = match.Buildings.Single(building => building.Definition == ShippedGorrakai.HideTent);
            if (worker.Builder!.Phase == BuilderPhase.Idle)
            {
                Assert.True(TestOrders.For(match, MatchOrderKind.Build, [worker.Id], site.Id).Succeeded);
            }

            GorrakaiStage.SecondsUntil(match, () => worker.Builder!.Phase == BuilderPhase.Building, 5f);
            return GorrakaiStage.SecondsUntil(match, () => site.IsOperational, 60f);
        }

        EntityId station = GorrakaiStage.Building(match, ShippedGorrakai.WoodStation, -4f);
        match.AddDeposit(ShippedGoods.Wood, new Vector3(3f, 0f, 0f), 100);
        Assert.True(TestOrders.For(match, MatchOrderKind.AssignWorker, [worker.Id], station).Succeeded);
        GorrakaiStage.SecondsUntil(match, () => worker.Gathering!.Phase == GatheringPhase.Gathering, 5f);
        return GorrakaiStage.SecondsUntil(match, () => worker.Gathering!.Phase != GatheringPhase.Gathering, 20f);
    }

    // --- Sound the Moot -----------------------------------------------------------------------

    [Fact]
    public void SoundTheMootBringsEveryFighterToHimInsteadOfWhatItDid()
    {
        Match match = WithSkarn(out UnitState skarn);
        UnitState attacker = match.GetUnit(GorrakaiStage.Unit(match, ShippedGorrakai.Cleaver, 26f, -20f));
        UnitState drummer = match.GetUnit(GorrakaiStage.Unit(match, ShippedGorrakai.Drummer, -26f, 20f));
        UnitState worker = match.GetUnit(GorrakaiStage.Unit(match, ShippedGorrakai.Worker, 10f));
        UnitState enemy = match.GetUnit(GorrakaiStage.Unit(match, ShippedGorrakai.Drummer, 10f, 10f, SideId.Orange));
        EntityId target = GorrakaiStage.Building(match, ShippedGorrakai.Forge, 26f, -24f, SideId.Orange);
        TestOrders.For(match, MatchOrderKind.Attack, [attacker.Id], target);
        TestOrders.Move(match, [drummer.Id], new Vector3(-26f, 0f, 26f));

        TestHeroes.MustCast(match, skarn.Id, SoundTheMoot);
        Assert.Equal(CombatOrder.Moving, attacker.Weapon!.Order);
        Assert.Equal(_mootFactor, attacker.Conditions.MoveFactor, 0.001f);
        TestOrders.Move(match, [skarn.Id], new Vector3(0f, 0f, -20f)); // They come to where he stood.
        GorrakaiStage.Seconds(match, ShippedDefinitions.Effect<CallCombatUnits>(ShippedHeroes.Skarn).Seconds);

        float drummed = ShippedDefinitions.Unit(ShippedGorrakai.Drummer).Aura!.Effects.Single(effect => effect.Kind == UnitConditionKind.MoveSpeed).Strength;
        Assert.Equal(drummed, attacker.Conditions.MoveFactor, 0.001f); // Only the Drummer beside it still helps.
        Assert.InRange(attacker.Position.Length(), 0f, 4f);
        Assert.InRange(drummer.Position.Length(), 0f, 4f);
        Assert.InRange(Vector3.Distance(worker.Position, new Vector3(10f, 0f, 0f)), 0f, 0.1f);
        Assert.InRange(Vector3.Distance(enemy.Position, new Vector3(10f, 0f, 10f)), 0f, 0.1f);
    }

    [Fact]
    public void SoundTheMootNeedsAFighterToCall()
    {
        Match match = WithSkarn(out UnitState skarn);
        GorrakaiStage.Unit(match, ShippedGorrakai.Worker, 5f);

        Assert.Equal(OrderRejection.NothingToAffect, TestHeroes.Cast(match, skarn.Id, SoundTheMoot).Rejection);
        Assert.Equal(0f, skarn.Hero!.CooldownOf(SoundTheMoot));
    }
}
