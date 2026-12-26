using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Tests.Shared.Scenarios;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Research;

/// <summary>The Master's workshops (<see cref="MasterWorks"/>).</summary>
public sealed class MasterWorksTests
{
    private static readonly DefinitionId _wood = new("wood");

    /// <summary>Half as fast from when it is named, and twice the pieces out of the same Goods once somebody has learned it; waste is no more than before.</summary>
    [Fact]
    public void AMasterMakesTwiceThePiecesAtHalfTheSpeed()
    {
        Match match = Begin();
        EntityId mill = CrewedMill(match, 0f);
        FactoryRecipeRecord recipe = match.ActiveRecipeOf(match.GetBuilding(mill))!;
        float usual = match.WorkSpeedOf(match.GetBuilding(mill));
        Assert.Equal(OrderRejection.None, Name(match, mill, true));
        Assert.Equal(usual / 2f, match.WorkSpeedOf(match.GetBuilding(mill)), 3);
        Assert.Equal(recipe.Outputs, match.OutputsOf(match.GetBuilding(mill), recipe));

        match.StageGoods(mill, StoreRole.InTray, [new GoodAmount(_wood, 12)]);
        TestResearch.Run(match, 12);
        GoodAmounts masters = match.OutputsOf(match.GetBuilding(mill), recipe);
        foreach (GoodAmount output in recipe.Outputs)
        {
            Assert.Equal(output.Amount * (match.Definitions.GetGood(output.Good).IsWaste ? 1 : 2), masters[output.Good]);
        }

        Assert.True(TestMatches.RunUntil(match, () => TestColonies.In(match, mill, StoreRole.OutTray)[recipe.MainGood] >= recipe.Outputs[recipe.MainGood] * 2, 60f));
        Assert.Null(match.FindGoodsError());
    }

    /// <summary>The skill goes with the Worker who has it, once others have worked there for a while, and naming a second one of the type takes the name from the first.</summary>
    [Fact]
    public void TheSkillIsOneWorkers()
    {
        Match match = Begin();
        EntityId mill = CrewedMill(match, 0f);
        Name(match, mill, true);
        match.StageGoods(mill, StoreRole.InTray, [new GoodAmount(_wood, 16)]);
        TestResearch.Run(match, 12);
        KnowHowState state = match.GetBuilding(mill).KnowHow;
        EntityId master = state.Master;
        Assert.True(state.MastersNow);

        TestMatches.Order(match, SideId.Cyan, MatchOrder.ForUnits(MatchOrderKind.ReleaseCrew, SideId.Cyan, [master], mill));
        TestResearch.Run(match, 2);
        Assert.Equal(master, state.Master);
        Assert.False(state.MastersNow);
        match.StageGoods(mill, StoreRole.InTray, [new GoodAmount(_wood, 12)]);
        Assert.True(TestMatches.RunUntil(match, () => state.Master != master, 20f));
        Assert.True(state.MasterTicks < 10 * TickRate.TicksPerSecond);

        EntityId second = CrewedMill(match, 12f);
        Assert.Equal(OrderRejection.None, Name(match, second, true));
        Assert.False(state.IsMasters);
        Assert.Equal(OrderRejection.NoMastersPlace, Name(match, TestColonies.HqOf(match), true));
    }

    /// <summary>Everybody sees whose workshop it is, and only its own Side how far the skill has come.</summary>
    [Fact]
    public void ARivalIsNotToldHowFarTheSkillHasCome()
    {
        Match match = Begin();
        EntityId mill = CrewedMill(match, 0f);
        Name(match, mill, true);
        match.StageGoods(mill, StoreRole.InTray, [new GoodAmount(_wood, 16)]);
        TestResearch.Run(match, 7);
        Assert.InRange(PercentFor(SideId.Cyan), 1, 99);
        Assert.Equal(0, PercentFor(SideId.Orange));

        int PercentFor(SideId viewer) => Observer.Observe(match, Viewer.Of(viewer)).Buildings.Single(building => building.Id == mill).KnowHow!.MasterPercent!.Value;
    }

    private static Match Begin()
    {
        Match match = TestResearch.Begin([new() { Id = TestResearch.First, Knowledge = TestResearch.Knowledge, Effects = [new MasterWorks(SpeedPerMille: 500, Times: 2, LearnSeconds: 10, AwaySeconds: 5)] }], tier: LongTiers.Capital);
        match.StageTechnologies(SideId.Cyan, [TestResearch.First]);
        return match;
    }

    private static EntityId CrewedMill(Match match, float z)
    {
        EntityId mill = match.AddBuilding(SideId.Cyan, TestColonies.Sawmill, new Vector3(0f, 0f, z));
        TestColonies.Crew(match, mill);
        return mill;
    }

    private static OrderRejection Name(Match match, EntityId building, bool isNamed) => TestResearch.Give(match, MatchOrder.NameMaster(SideId.Cyan, building, isNamed));
}
