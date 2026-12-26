using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Carts;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Tests.Shared.Scenarios;
using Xunit;

namespace NexusClash.Simulation.Tests.Carts;

/// <summary>The stages with Carts that are measured and shown: their Carts bring something, and only in the jammed one they queue.</summary>
public sealed class CartColonyTests
{
    [Fact]
    public void EveryStagedColonyHasItsCartsAtWork()
    {
        string[] stages = ["SmallCartColony", "JammedCartColony", "LargeLongMatch"];
        (int Delivered, int Queued, string State)[] played = ParallelWork.Run(stages, name =>
        {
            StagedMatch staged = StageScenarios.All.Single(stage => stage.Name == name).Declare().Build();
            staged.RunFor(90f);
            IReadOnlyList<CartState> carts = staged.Match.Fleet!.Carts;
            return (TestCarts.DeliveredBy(staged.Match), carts.Count(cart => cart.Activity == CartActivity.InQueue),
                string.Join(", ", carts.GroupBy(cart => (cart.Side, cart.Place, cart.Activity)).Select(group => $"{group.Count()} {group.Key}")));
        });

        Assert.All(played, each => Assert.True(each.Delivered > 0, each.State));
        Assert.True(played[0].Queued < 3 && played[1].Queued > 20, string.Join(" / ", played));
    }
}
