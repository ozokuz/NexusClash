using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Heroes;

/// <summary>What each viewer sees of Skarn One-Drum's abilities, on the Host and over LAN.</summary>
public sealed class SkarnViewTests
{
    private static readonly Viewer _cyan = Viewer.Of(SideId.Cyan);
    private static readonly Viewer _orange = Viewer.Of(SideId.Orange);

    /// <summary>What <paramref name="viewer"/> is told; a Guest gets just the same.</summary>
    private static MatchView SeenBy(Match match, Viewer viewer)
    {
        MatchView view = Observer.Observe(match, viewer);
        MatchView sent = MatchSnapshot.Decode(MatchSnapshot.Encode(view, [])).View;
        Assert.Equal(view with { Fog = null }, sent);
        return sent;
    }

    private static UnitView? UnitSeenBy(Match match, Viewer viewer, EntityId unit) => SeenBy(match, viewer).TryGetUnit(unit, out UnitView view) ? view : null;

    [Fact]
    public void EveryoneInSightSeesTheDrumAndWhomItHelpsAndOnlyHisTeamHisRhythm()
    {
        Match match = TestHeroes.Match(ShippedGorrakai.Id);
        EntityId skarn = match.SpawnUnit(SideId.Cyan, ShippedHeroes.Skarn, Vector3.Zero);
        EntityId friend = match.SpawnUnit(SideId.Cyan, ShippedGorrakai.Cleaver, new Vector3(3f, 0f, 0f));
        TestHeroes.MustCast(match, skarn, AbilitySlot.FirstCombat);
        TestHeroes.RunSeconds(match, 0.2f);

        foreach (Viewer viewer in new[] { _cyan, _orange, Viewer.Spectator })
        {
            Assert.True(UnitSeenBy(match, viewer, skarn)!.Conditions.HasFlag(UnitConditionFlags.Drumming));
            Assert.True(UnitSeenBy(match, viewer, friend)!.Conditions.HasFlag(UnitConditionFlags.AttacksFaster));
        }

        Rhythm rhythm = ShippedDefinitions.Effect<Rhythm>(ShippedHeroes.Skarn);
        HeroUnitView mine = UnitSeenBy(match, _cyan, skarn)!.Detail!.Hero!;
        Assert.Equal((0f, rhythm.StepBonus), (mine.BonusOf(AbilitySlot.FirstCombat), mine.BonusOf(AbilitySlot.SecondCombat)));
        Assert.InRange(mine.RhythmSeconds, rhythm.WindowSeconds - 0.5f, rhythm.WindowSeconds);
        Assert.Null(UnitSeenBy(match, _orange, skarn)!.Detail);
    }

    [Fact]
    public void TheHornShowsToHisSideAndToWhoSeesTheGroundItStandsOn()
    {
        Match match = TestHeroes.Match(ShippedGorrakai.Id, fogOfWar: true);
        EntityId skarn = match.SpawnUnit(SideId.Cyan, ShippedHeroes.Skarn, Vector3.Zero);
        EntityId friend = match.SpawnUnit(SideId.Cyan, ShippedGorrakai.Cleaver, new Vector3(-20f, 0f, 0f));
        EntityId scout = match.SpawnUnit(SideId.Orange, ShippedGorrakai.Worker, new Vector3(20f, 0f, 0f));
        TestHeroes.RunSeconds(match, 0.2f);
        TestHeroes.MustCast(match, skarn, AbilitySlot.Support);
        TestHeroes.RunSeconds(match, 0.2f);

        Assert.Equal(new DefinitionId("sound_the_moot"), Assert.Single(SeenBy(match, _cyan).Areas).Ability);
        Assert.Empty(SeenBy(match, _orange).Areas);
        Assert.Null(UnitSeenBy(match, _orange, friend));

        TestOrders.Move(match, [scout], new Vector3(6f, 0f, 0f));
        TestHeroes.RunSeconds(match, 5f);
        Assert.Single(SeenBy(match, _orange).Areas);

        TestHeroes.RunSeconds(match, ShippedDefinitions.Effect<CallCombatUnits>(ShippedHeroes.Skarn).Seconds - 5f);
        Assert.Empty(SeenBy(match, _cyan).Areas);
    }

    [Fact]
    public void AWorkerAtWorkShowsTheWorkSong()
    {
        Match match = TestHeroes.Match(ShippedGorrakai.Id);
        match.SpawnUnit(SideId.Cyan, ShippedHeroes.Skarn, new Vector3(0f, 0f, 4f));
        EntityId station = match.AddBuilding(SideId.Cyan, ShippedGorrakai.WoodStation, new Vector3(-4f, 0f, 0f));
        match.AddDeposit(ShippedGoods.Wood, new Vector3(3f, 0f, 0f), 100);
        EntityId worker = match.SpawnUnit(SideId.Cyan, ShippedGorrakai.Worker, Vector3.Zero);
        EntityId idle = match.SpawnUnit(SideId.Cyan, ShippedGorrakai.Worker, new Vector3(0f, 0f, 7f));
        TestOrders.For(match, MatchOrderKind.AssignWorker, [worker], station);
        TestHeroes.RunSeconds(match, 3f);

        Assert.Equal(UnitConditionFlags.WorksFaster, UnitSeenBy(match, _orange, worker)!.Conditions);
        Assert.Equal(UnitConditionFlags.None, UnitSeenBy(match, _orange, idle)!.Conditions);
    }
}
