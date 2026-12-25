using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Oaths;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Heroes;

/// <summary>What Warmother Ursha does with the Oaths of her Side, and what each viewer sees of her abilities, on the Host and over LAN.</summary>
public sealed class UrshaOathTests
{
    // In 2v2 Cyan and Orange are one Team; Lime and Magenta the other.
    private const SideId Cyan = SideId.Cyan;
    private static readonly Viewer _owner = Viewer.Of(Cyan);
    private static readonly Viewer _ally = Viewer.Of(SideId.Orange);
    private static readonly Viewer _enemy = Viewer.Of(SideId.Lime);

    private static Match SworeOnFlatGround(out EntityId hero, out DefinitionId[] offers)
    {
        MatchStartSettings settings = new(MatchFormat.TwoVsTwo, 7)
        {
            FogOfWar = false,
            MapSize = new Vector2(64f, 64f),
            Factions = [.. Enumerable.Repeat(ShippedGorrakai.Id, 4)],
        };
        Match match = new(settings, TestDamage.WithAttackers(ShippedDefinitions.For(ShippedGorrakai.Id, TestFactions.Clankers)), TestMaps.FlatPathfinder(64, 64));
        match.AddBuilding(Cyan, ShippedGorrakai.Hq, new Vector3(-28f, 0f, -28f));
        match.AddBuilding(SideId.Lime, ShippedGorrakai.Hq, new Vector3(28f, 0f, 28f));
        match.AddBuilding(Cyan, ShippedGorrakai.MootStone, new Vector3(-20f, 0f, -28f));
        hero = match.SpawnUnit(Cyan, ShippedHeroes.Ursha, Vector3.Zero);
        TestMatches.RunTicks(match, 1);
        offers = [.. match.OathsOf(Cyan)!.Offers];
        TestSwearers.Swear(match, offers[1]);
        return match;
    }

    private static OrderRejection SwearItLoud(Match match, EntityId hero, int choice) =>
        TestMatches.Order(match, Cyan, MatchOrder.CastAbility(Cyan, hero, AbilitySlot.Support, choice: choice)).Rejection;

    private static RuleStateView OathSeenBy(Match match, Viewer viewer, int index = 0) => Observer.Observe(match, viewer).SideOf(Cyan)!.RuleStates[index];

    [Fact]
    public void SwearItLoudChangesTheOathOnceForAnotherOfItsOffersWithItsFullTime()
    {
        Match match = SworeOnFlatGround(out EntityId hero, out DefinitionId[] offers);
        OathsRecord rule = match.FactionOf(Cyan).Oaths!;
        TestHeroes.RunSeconds(match, 10f);
        DefinitionId[] others = [offers[0], offers[2]];
        int longest = rule.OathOf(others[0])!.Seconds > rule.OathOf(others[1])!.Seconds ? 0 : 1; // It outlasts the cooldown.

        Assert.Equal(OrderRejection.InvalidChoice, SwearItLoud(match, hero, 3));
        Assert.Equal(OrderRejection.None, SwearItLoud(match, hero, longest + 1));

        foreach (Viewer viewer in new[] { _owner, _ally, _enemy, Viewer.Spectator })
        {
            RuleStateView state = OathSeenBy(match, viewer);
            Assert.Equal((OathStatus.Sworn, others[longest]), (state.Status, state.Subject));
            Assert.Equal(rule.OathOf(others[longest])!.Seconds, state.SecondsLeft!.Value, 0.1f);
        }

        Assert.Equal(0f, match.OathsOf(Cyan)!.WeakTicks);
        TestHeroes.RunSeconds(match, ShippedDefinitions.Ability(ShippedHeroes.Ursha, AbilitySlot.Support).CooldownSeconds + 1f);
        Assert.Equal(OrderRejection.OathAlreadyChanged, SwearItLoud(match, hero, 1));
    }

    [Fact]
    public void SwearItLoudNeedsASwornOath()
    {
        Match match = TestHeroes.Match(ShippedGorrakai.Id);
        EntityId hero = match.SpawnUnit(Cyan, ShippedHeroes.Ursha, Vector3.Zero);

        Assert.Equal(OrderRejection.NoOathToChange, SwearItLoud(match, hero, 1));
    }

    [Fact]
    public void OnlyHerSideAndSpectatorsLearnWhatTheOathCanBeChangedFor()
    {
        Match match = SworeOnFlatGround(out EntityId hero, out DefinitionId[] offers);

        Assert.Equal([offers[0], offers[2]], ChoicesSeenBy(match, _owner, hero));
        Assert.Equal([offers[0], offers[2]], ChoicesSeenBy(match, Viewer.Spectator, hero));
        Assert.Empty(ChoicesSeenBy(match, _ally, hero));
        Assert.Empty(ChoicesSeenBy(match, _enemy, hero));

        SwearItLoud(match, hero, 1);
        Assert.Empty(ChoicesSeenBy(match, _owner, hero));
    }

    /// <summary>What <paramref name="viewer"/> is told; a Guest gets just the same.</summary>
    private static DefinitionId[] ChoicesSeenBy(Match match, Viewer viewer, EntityId hero)
    {
        MatchView view = Observer.Observe(match, viewer);
        Assert.Equal(view with { Fog = null }, MatchSnapshot.Decode(MatchSnapshot.Encode(view, [])).View);
        Assert.True(view.TryGetUnit(hero, out UnitView unit));
        return unit.Detail?.Hero is HeroUnitView seen ? [.. seen.Choices] : [];
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void OathKeeperShortensTheWeaknessOfABrokenOathWhileSheLives(bool lives)
    {
        Match match = SworeOnFlatGround(out EntityId hero, out _);
        OathsRecord rule = match.FactionOf(Cyan).Oaths!;
        float seconds = rule.BrokenSeconds * (lives ? ShippedDefinitions.Effect<ShorterOathPenalty>(ShippedHeroes.Ursha).TimeFactor : 1f);
        if (!lives)
        {
            TestHeroes.Kill(match, hero);
        }

        Assert.True(TestMatches.RunUntil(match, () => match.OathsOf(Cyan)!.WeakTicks > 0f, rule.Oaths.Max(oath => oath.Seconds) + 5f));
        RuleStateView weakness = OathSeenBy(match, _enemy, 1);
        Assert.Equal(OathStatus.Weakened, weakness.Status);
        Assert.Equal(seconds, weakness.SecondsLeft!.Value, 0.01f);

        TestHeroes.RunSeconds(match, seconds - 0.1f);
        Assert.True(match.OathsOf(Cyan)!.WeakTicks > 0f);
        TestHeroes.RunSeconds(match, 0.2f);
        Assert.False(match.OathsOf(Cyan)!.WeakTicks > 0f);
    }

    [Fact]
    public void EveryoneInSightSeesAChallengeAndTheRoar()
    {
        Match match = SworeOnFlatGround(out EntityId hero, out _);
        EntityId rival = match.SpawnUnit(SideId.Lime, ShippedGorrakai.Worker, new Vector3(4f, 0f, 0f));
        TestHeroes.MustCast(match, hero, AbilitySlot.FirstCombat, target: rival);
        TestHeroes.MustCast(match, hero, AbilitySlot.SecondCombat);

        foreach (Viewer viewer in new[] { _owner, _ally, _enemy, Viewer.Spectator })
        {
            MatchView view = MatchSnapshot.Decode(MatchSnapshot.Encode(Observer.Observe(match, viewer), [])).View;
            Assert.True(view.TryGetUnit(hero, out UnitView seenHero));
            Assert.True(view.TryGetUnit(rival, out UnitView seenRival));
            Assert.Equal(UnitConditionFlags.Challenged | UnitConditionFlags.Undying, seenHero.Conditions);
            Assert.Equal(UnitConditionFlags.Challenged, seenRival.Conditions);
        }
    }
}
