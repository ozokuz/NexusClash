using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Oaths;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using Xunit;

namespace NexusClash.Simulation.Tests.Bot;

/// <summary>When the Bot casts what Warmother Ursha can.</summary>
public sealed class UrshaBotTests
{
    private static BotHeroStage Ursha(MatchDefinitions? definitions = null) => new(ShippedGorrakai.Id, ShippedHeroes.TuskHall, definitions);

    [Fact]
    public void SheChallengesTheEnemyThatHurtsMostWhenItWouldHurtOthers()
    {
        BotHeroStage stage = Ursha();
        stage.Spawn(SideId.Orange, ShippedGorrakai.Cleaver, new Vector3(4f, 0f, -1f));
        EntityId worst = stage.Spawn(SideId.Orange, ShippedGorrakai.EliteCleaver, new Vector3(5f, 0f, 1f));
        stage.Run(0.5f);
        Assert.DoesNotContain("challenge", stage.Casts);

        stage.Spawn(SideId.Cyan, ShippedGorrakai.Cleaver, new Vector3(-2f, 0f, 0f));
        stage.Run(0.5f);

        Assert.Contains("challenge", stage.Casts);
        Assert.Equal(worst, stage.Hero.Conditions.Opponent);
    }

    [Fact]
    public void SheRoarsWhenOrcsNearHerAreAboutToDie()
    {
        BotHeroStage stage = Ursha();
        EntityId[] band = [.. Enumerable.Range(0, 2).Select(i => stage.Spawn(SideId.Cyan, ShippedGorrakai.Cleaver, new Vector3(2f, 0f, i)))];
        TestDamage.Deal(stage.Match, band[0], 40);
        stage.Run(0.5f);
        Assert.DoesNotContain("bloodroar", stage.Casts);

        TestDamage.Deal(stage.Match, band[1], 40);
        TestDamage.DealAll(stage.Match, (band[0], 60), (band[1], 60)); // Both were hit just now.
        stage.Run(0.5f);

        Assert.Contains("bloodroar", stage.Casts);
    }

    [Fact]
    public void SheChangesAnOathThatFallsBehindForOneTheSideCanKeep()
    {
        BotHeroStage stage = Ursha(OnlyTearDownOrRaise());
        Match match = stage.Match;
        TestMatches.SetGoods(match, SideId.Cyan, []);
        match.AddBuilding(SideId.Cyan, ShippedGorrakai.MootStone, BotHeroStage.Origin + new Vector3(8f, 0f, -8f));
        TestMatches.RunTicks(match, 1);
        TestSwearers.Swear(match, ShippedGorrakai.TearItDown);
        stage.Run((match.FactionOf(SideId.Cyan).Oaths!.OathOf(ShippedGorrakai.TearItDown)!.Seconds / 2f) - 10f);
        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(wood: 200, ore: 200));
        match.SpawnUnit(SideId.Cyan, ShippedGorrakai.Worker, BotHeroStage.Origin);
        stage.Run(5f);
        Assert.Equal(ShippedGorrakai.TearItDown, match.OathsOf(SideId.Cyan)!.Sworn); // Less than half its time is gone.

        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(wood: 200, ore: 200));
        stage.Run(8f);

        Assert.Contains("swear_it_loud", stage.Casts);
        Assert.Equal(ShippedGorrakai.RaiseTheHall, match.OathsOf(SideId.Cyan)!.Sworn);
    }

    private static MatchDefinitions OnlyTearDownOrRaise()
    {
        MatchDefinitions shipped = ShippedDefinitions.Create();
        FactionRecord faction = shipped.GetFaction(ShippedGorrakai.Id);
        OathsRecord rule = faction.Oaths!;
        return shipped.With(factions:
        [
            .. shipped.Factions.Where(other => other.Id != faction.Id),
            faction with { Oaths = rule with { Oaths = [.. rule.Oaths.Where(oath => oath.Id == ShippedGorrakai.TearItDown || oath.Id == ShippedGorrakai.RaiseTheHall)] } },
        ]);
    }
}
